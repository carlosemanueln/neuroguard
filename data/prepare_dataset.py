"""Preparação dos dados do NeuroGuard.

Converte as gravações brutas de sono (arquivos EDF do PhysioNet) em um formato
simples e uniforme, que o back-end em C# lê sem nenhuma biblioteca especial.

Este script é executado UMA vez, antes do sistema. Ele não faz parte da
aplicação em tempo de execução.

Para cada gravação, o script:
  1. escolhe um canal de EEG;
  2. lê os rótulos de estágio do sono de cada bloco de 30 segundos;
  3. converte os rótulos para o padrão AASM (W, N1, N2, N3, R);
  4. descarta os blocos sem rótulo válido;
  5. recorta a gravação, mantendo apenas o período de sono mais uma margem de
     vigília antes e depois (gravações inteiras têm horas de vigília);
  6. reamostra o sinal para 100 Hz, se necessário;
  7. grava dois arquivos CSV: o sinal e os rótulos.

Uso (a partir da raiz do repositório):
    python data/prepare_dataset.py
"""

from __future__ import annotations

import argparse
import csv
import logging
import warnings
from collections import Counter
from dataclasses import dataclass
from math import gcd
from pathlib import Path
from typing import Callable

import mne
import numpy as np
from scipy.signal import resample_poly

# ---------------------------------------------------------------------------
# Constantes do formato de saída
# ---------------------------------------------------------------------------

EPOCH_SECONDS = 30  # Duração de um bloco ("época") rotulado pelos especialistas.
TARGET_FS = 100  # Taxa de amostragem de saída, em Hz (amostras por segundo).
SAMPLES_PER_EPOCH = EPOCH_SECONDS * TARGET_FS  # 3000 amostras por época.

# Quantas épocas de vigília mantemos antes do primeiro sono e depois do último.
# 60 épocas x 30 s = 30 minutos. Sem esse recorte, a vigília (que dura muitas
# horas nas gravações do Sleep-EDF) dominaria o conjunto de dados.
WAKE_MARGIN_EPOCHS = 60

# Estágios do padrão AASM usados em todo o projeto.
SLEEP_STAGES = ("N1", "N2", "N3", "R")
ALL_STAGES = ("W",) + SLEEP_STAGES

# O Sleep-EDF foi rotulado com o manual antigo (Rechtschaffen & Kales, 1968).
# Conversão para o padrão AASM: os estágios 3 e 4 se fundem em N3.
# Rótulos fora desta tabela ("?" = não rotulado, "Movement time" = movimento)
# são descartados.
RK_TO_AASM = {
    "Sleep stage W": "W",
    "Sleep stage 1": "N1",
    "Sleep stage 2": "N2",
    "Sleep stage 3": "N3",
    "Sleep stage 4": "N3",
    "Sleep stage R": "R",
}

# O Haaglanden (HMC) já usa o padrão AASM; apenas ignoramos marcadores como
# "Lights off" e "Lights on", que não são estágios.
AASM_NATIVE = {
    "Sleep stage W": "W",
    "Sleep stage N1": "N1",
    "Sleep stage N2": "N2",
    "Sleep stage N3": "N3",
    "Sleep stage R": "R",
}

log = logging.getLogger("prepare_dataset")


# ---------------------------------------------------------------------------
# Estruturas de dados
# ---------------------------------------------------------------------------


@dataclass(frozen=True)
class Recording:
    """Uma gravação: o arquivo de sinal e o arquivo com os rótulos."""

    recording_id: str  # Ex.: "SC4001" ou "SN001".
    signal_path: Path  # Arquivo EDF com o sinal.
    scoring_path: Path  # Arquivo EDF com os rótulos de estágio.


@dataclass(frozen=True)
class DatasetSpec:
    """Descreve um conjunto de dados e como lê-lo."""

    name: str  # Nome da pasta de saída. Ex.: "sleep-edf-dev".
    raw_dir: Path  # Pasta com os arquivos brutos.
    channel: str  # Canal de EEG a usar.
    label_map: dict[str, str]  # Tradução dos rótulos originais para AASM.
    find_recordings: Callable[[Path], list[Recording]]  # Localiza os pares.


@dataclass(frozen=True)
class Epoch:
    """Um bloco de 30 segundos com seu estágio."""

    start_s: float  # Início do bloco, em segundos desde o começo da gravação.
    stage: str  # Estágio AASM: W, N1, N2, N3 ou R.
    source_stage: str  # Rótulo original (ex.: "Sleep stage 4"), para rastreio.


# ---------------------------------------------------------------------------
# Localização dos arquivos de cada base de dados
# ---------------------------------------------------------------------------


def find_sleep_edf(directory: Path) -> list[Recording]:
    """Localiza os pares sinal/rótulos do Sleep-EDF.

    O sinal se chama ``SC4001E0-PSG.edf`` e o rótulo ``SC4001EC-Hypnogram.edf``.
    A última letra antes de "-Hypnogram" muda conforme o técnico que rotulou,
    por isso procuramos com um curinga.
    """
    recordings = []
    for signal_path in sorted(directory.glob("*-PSG.edf")):
        recording_id = signal_path.name[:6]  # "SC4001"
        matches = list(directory.glob(f"{recording_id}E?-Hypnogram.edf"))
        if len(matches) != 1:
            raise FileNotFoundError(
                f"Esperava exatamente 1 arquivo de rótulos para {recording_id}, "
                f"encontrei {len(matches)}."
            )
        recordings.append(Recording(recording_id, signal_path, matches[0]))
    return recordings


def find_hmc(directory: Path) -> list[Recording]:
    """Localiza os pares sinal/rótulos do Haaglanden (HMC).

    O sinal se chama ``SN001.edf`` e o rótulo ``SN001_sleepscoring.edf``.
    """
    recordings = []
    for signal_path in sorted(directory.glob("SN???.edf")):
        recording_id = signal_path.stem  # "SN001"
        scoring_path = directory / f"{recording_id}_sleepscoring.edf"
        if not scoring_path.exists():
            raise FileNotFoundError(f"Falta o arquivo de rótulos: {scoring_path}")
        recordings.append(Recording(recording_id, signal_path, scoring_path))
    return recordings


def build_dataset_specs(raw_root: Path) -> list[DatasetSpec]:
    """Define os três conjuntos de dados do projeto."""
    return [
        # Desenvolvimento: onde escolhemos bandas e limiares.
        DatasetSpec("sleep-edf-dev", raw_root / "sleep-edf" / "dev",
                    "EEG Fpz-Cz", RK_TO_AASM, find_sleep_edf),
        # Teste: outras pessoas, mesma fonte. Só avaliamos nele no final.
        DatasetSpec("sleep-edf-test", raw_root / "sleep-edf" / "test",
                    "EEG Fpz-Cz", RK_TO_AASM, find_sleep_edf),
        # Externo: outro hospital e outro equipamento. O canal frontal F4-M1 é o
        # mais parecido com o Fpz-Cz do Sleep-EDF.
        DatasetSpec("hmc-external", raw_root / "hmc-external",
                    "EEG F4-M1", AASM_NATIVE, find_hmc),
    ]


# ---------------------------------------------------------------------------
# Leitura dos rótulos
# ---------------------------------------------------------------------------


def read_epochs(raw: mne.io.BaseRaw, scoring_path: Path,
                label_map: dict[str, str]) -> list[Epoch]:
    """Lê os rótulos e devolve uma lista de blocos de 30 s, em ordem de tempo.

    Uma anotação pode cobrir várias épocas (por exemplo, 5 horas seguidas de
    vigília). Aqui cada anotação é expandida em blocos de 30 segundos.
    Anotações com rótulo desconhecido são ignoradas.
    """
    # set_annotations alinha o relógio do arquivo de rótulos ao do sinal.
    raw.set_annotations(mne.read_annotations(scoring_path))

    epochs: list[Epoch] = []
    for onset, duration, description in zip(
        raw.annotations.onset, raw.annotations.duration, raw.annotations.description
    ):
        stage = label_map.get(description)
        if stage is None:
            continue  # "?", movimento, "Lights off" etc.
        start = onset - raw.first_time  # Segundos desde o início do sinal.
        for k in range(int(round(duration / EPOCH_SECONDS))):
            epochs.append(Epoch(start + k * EPOCH_SECONDS, stage, description))

    epochs.sort(key=lambda e: e.start_s)
    return epochs


def select_sleep_window(epochs: list[Epoch]) -> list[Epoch]:
    """Mantém só o período de sono mais a margem de vigília nos dois lados.

    O período de sono vai do primeiro ao último bloco que não é vigília.
    """
    sleep_starts = [e.start_s for e in epochs if e.stage in SLEEP_STAGES]
    if not sleep_starts:
        raise ValueError("A gravação não tem nenhum bloco de sono.")

    margin_s = WAKE_MARGIN_EPOCHS * EPOCH_SECONDS
    window_start = min(sleep_starts) - margin_s
    window_end = max(sleep_starts) + EPOCH_SECONDS + margin_s
    return [e for e in epochs if window_start <= e.start_s < window_end]


# ---------------------------------------------------------------------------
# Extração do sinal
# ---------------------------------------------------------------------------


def extract_signal(raw: mne.io.BaseRaw, channel: str,
                   epochs: list[Epoch]) -> np.ndarray:
    """Devolve o sinal (em microvolts, 100 Hz) dos blocos selecionados.

    O resultado tem exatamente ``SAMPLES_PER_EPOCH`` amostras por bloco, na
    mesma ordem de ``epochs``.

    A reamostragem é feita sobre o trecho contínuo inteiro, e só depois
    cortamos os blocos. Reamostrar bloco a bloco criaria distorções nas bordas
    de cada bloco de 30 s.
    """
    fs = raw.info["sfreq"]
    if fs != int(fs):
        raise ValueError(f"Taxa de amostragem não inteira: {fs}")
    fs = int(fs)

    window_start = epochs[0].start_s
    window_end = epochs[-1].start_s + EPOCH_SECONDS

    # O MNE entrega o sinal em volts; convertemos para microvolts.
    start_sample = int(round(window_start * fs))
    stop_sample = int(round(window_end * fs))
    signal = raw.get_data(picks=[channel], start=start_sample, stop=stop_sample)[0] * 1e6

    if fs != TARGET_FS:
        divisor = gcd(TARGET_FS, fs)
        # resample_poly aplica um filtro anti-aliasing antes de reduzir a taxa.
        signal = resample_poly(signal, TARGET_FS // divisor, fs // divisor)

    # Corta cada bloco da sequência contínua, descartando os que ficaram fora
    # da lista (blocos sem rótulo válido no meio da gravação).
    blocks = []
    for e in epochs:
        position = (e.start_s - window_start) / EPOCH_SECONDS
        index = int(round(position))
        if abs(position - index) > 0.01:
            raise ValueError(f"Bloco fora da grade de {EPOCH_SECONDS} s: {e}")
        block = signal[index * SAMPLES_PER_EPOCH:(index + 1) * SAMPLES_PER_EPOCH]
        if len(block) != SAMPLES_PER_EPOCH:
            raise ValueError(f"Bloco incompleto em {e.start_s} s.")
        blocks.append(block)
    return np.concatenate(blocks)


# ---------------------------------------------------------------------------
# Gravação dos arquivos de saída
# ---------------------------------------------------------------------------


def write_outputs(out_dir: Path, recording_id: str, signal: np.ndarray,
                  epochs: list[Epoch]) -> None:
    """Grava ``<id>.signal.csv`` e ``<id>.labels.csv``.

    signal.csv: uma coluna (eeg_uv), uma linha por amostra. O bloco número k
        ocupa as linhas de k*3000 a k*3000 + 2999 (sem contar o cabeçalho).
    labels.csv: uma linha por bloco, na mesma ordem do sinal.
    """
    out_dir.mkdir(parents=True, exist_ok=True)

    np.savetxt(out_dir / f"{recording_id}.signal.csv", signal,
               fmt="%.2f", header="eeg_uv", comments="")

    with open(out_dir / f"{recording_id}.labels.csv", "w", newline="",
              encoding="utf-8") as handle:
        writer = csv.writer(handle)
        writer.writerow(["epoch", "stage", "source_stage", "original_start_s"])
        for index, e in enumerate(epochs):
            writer.writerow([index, e.stage, e.source_stage, f"{e.start_s:.0f}"])


def process_recording(spec: DatasetSpec, recording: Recording,
                      out_root: Path) -> dict[str, object]:
    """Processa uma gravação e devolve uma linha para o manifesto."""
    raw = mne.io.read_raw_edf(recording.signal_path, preload=False)
    if spec.channel not in raw.ch_names:
        raise ValueError(f"{recording.recording_id}: canal {spec.channel} não existe.")

    all_epochs = read_epochs(raw, recording.scoring_path, spec.label_map)
    epochs = select_sleep_window(all_epochs)
    signal = extract_signal(raw, spec.channel, epochs)

    if len(signal) != len(epochs) * SAMPLES_PER_EPOCH:
        raise AssertionError("O tamanho do sinal não bate com o número de blocos.")

    write_outputs(out_root / spec.name, recording.recording_id, signal, epochs)

    counts = Counter(e.stage for e in epochs)
    first_sleep = min(e.start_s for e in epochs if e.stage in SLEEP_STAGES)
    row: dict[str, object] = {
        "dataset": spec.name,
        "recording": recording.recording_id,
        "channel": spec.channel,
        "source_fs_hz": int(raw.info["sfreq"]),
        "epochs": len(epochs),
        "first_sleep_s": f"{first_sleep:.0f}",
    }
    row.update({stage: counts.get(stage, 0) for stage in ALL_STAGES})
    return row


# ---------------------------------------------------------------------------
# Programa principal
# ---------------------------------------------------------------------------


def main() -> None:
    repo_data = Path(__file__).resolve().parent
    parser = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    parser.add_argument("--raw-dir", type=Path, default=repo_data / "raw",
                        help="Pasta com os arquivos brutos (padrão: data/raw).")
    parser.add_argument("--out-dir", type=Path, default=repo_data / "processed",
                        help="Pasta de saída (padrão: data/processed).")
    args = parser.parse_args()

    logging.basicConfig(level=logging.INFO, format="%(message)s")
    mne.set_log_level("ERROR")
    # O MNE avisa sobre anotações fora do intervalo (ex.: "Lights on"); esperado.
    warnings.filterwarnings("ignore", category=RuntimeWarning)

    manifest: list[dict[str, object]] = []
    for spec in build_dataset_specs(args.raw_dir):
        for recording in spec.find_recordings(spec.raw_dir):
            log.info("Processando %s / %s ...", spec.name, recording.recording_id)
            manifest.append(process_recording(spec, recording, args.out_dir))

    manifest_path = args.out_dir / "manifest.csv"
    with open(manifest_path, "w", newline="", encoding="utf-8") as handle:
        writer = csv.DictWriter(handle, fieldnames=list(manifest[0].keys()))
        writer.writeheader()
        writer.writerows(manifest)
    log.info("Pronto. %d gravações. Manifesto: %s", len(manifest), manifest_path)


if __name__ == "__main__":
    main()
