# data/

Dados de EEG do NeuroGuard e o script que os prepara.

Os arquivos de dados **não são versionados** (são grandes e podem ser gerados de novo).
Só o script e esta documentação ficam no repositório.

## Fontes

Todas são bases abertas do [PhysioNet](https://physionet.org/) e não exigem cadastro.

| Pasta em `raw/` | Base | Pessoas | Papel |
|---|---|---|---|
| `sleep-edf/dev/` | [Sleep-EDF Expanded](https://physionet.org/content/sleep-edfx/1.0.0/) (cassette) | SC4001, SC4011, SC4021, SC4031 | **Desenvolvimento:** treino do modelo e escolha de configurações |
| `sleep-edf/test/` | Sleep-EDF Expanded (cassette) | SC4041, SC4051, SC4061, SC4071 | **Teste:** outras pessoas, mesma fonte |
| `hmc-external/` | [Haaglanden Medisch Centrum](https://physionet.org/content/hmc-sleep-staging/1.1/) | SN001, SN002, SN003 | **Teste externo:** outro hospital e outro equipamento |

A citação oficial de cada base está na seção *Citations* da respectiva página.

**Regra de ouro:** as pessoas de teste nunca são usadas para treinar o modelo nem para escolher configurações.
Só se avalia nelas depois que o modelo está fixado, e uma única vez.

### Como baixar

Arquivos de cada pessoa do Sleep-EDF (em `https://physionet.org/files/sleep-edfx/1.0.0/sleep-cassette/`):
`<id>E0-PSG.edf` (sinal) e `<id>E?-Hypnogram.edf` (rótulos; a letra `?` varia por pessoa).

Arquivos de cada pessoa do Haaglanden (em `https://physionet.org/files/hmc-sleep-staging/1.1/recordings/`):
`<id>.edf` (sinal) e `<id>_sleepscoring.edf` (rótulos).

As integridades podem ser conferidas com o `SHA256SUMS.txt` na raiz de cada base.

## Como preparar

```powershell
pip install -r data/requirements.txt
python data/prepare_dataset.py
```

O script lê `data/raw/` e grava `data/processed/`.

## Formato de saída (`processed/`)

Para cada gravação `<id>`, em `processed/<conjunto>/`:

- **`<id>.signal.csv`**: uma coluna, `eeg_uv` (microvolts), uma linha por amostra, a 100 Hz. O bloco de número `k` (começando em 0) ocupa as linhas `k*3000` a `k*3000 + 2999`, sem contar o cabeçalho.
- **`<id>.labels.csv`**: uma linha por bloco de 30 s, na mesma ordem do sinal. Colunas: `epoch` (número do bloco), `stage` (W, N1, N2, N3 ou R), `source_stage` (rótulo original) e `original_start_s` (início do bloco na gravação original).
- **`manifest.csv`** (na raiz de `processed/`): resumo de todas as gravações, com a contagem de blocos por estágio.

## Decisões de preparação

- **Um canal por gravação.** Sleep-EDF: `Fpz-Cz`. Haaglanden: `F4-M1`, o canal frontal mais parecido. Os canais não são idênticos, e isso é uma limitação da avaliação externa.
- **Padrão AASM.** O Sleep-EDF usa o manual antigo (Rechtschaffen & Kales, 1968). Convertemos: 1 → N1, 2 → N2, 3 e 4 → N3, R → R, W → W. Isto é uma conversão de nomes, não uma nova rotulagem feita por especialistas. O Haaglanden já usa AASM.
- **Blocos descartados.** Blocos "não rotulado" (`?`), "movimento" e os marcadores "Lights off/on" saem do conjunto. Por isso os números de bloco nos arquivos podem ter pequenos saltos em relação ao tempo original (veja `original_start_s`).
- **Recorte da vigília.** Mantemos o período de sono e 30 minutos de vigília antes e depois. Sem isso, a vigília (muitas horas no Sleep-EDF) dominaria os dados.
- **Reamostragem.** O Haaglanden (256 Hz) é reamostrado para 100 Hz, com filtro anti-aliasing, sobre o trecho contínuo inteiro e antes de cortar os blocos.

## Limitações conhecidas

- O sinal não tem remoção de artefatos (piscadas, movimento muscular).
- O Sleep-EDF é de voluntários saudáveis; o Haaglanden é de pacientes de uma clínica de sono.
- N1 é raro e é o estágio mais difícil, até para especialistas.
