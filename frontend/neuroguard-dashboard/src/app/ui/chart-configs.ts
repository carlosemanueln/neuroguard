import { ChartConfiguration } from 'chart.js';
import { EpochResult, LiveSignal } from '../core/models';
import { HYPNOGRAM_LEVEL_LABELS, STAGES } from '../core/stages';

/** Configuração de gráfico do Chart.js (tipos genéricos relaxados: cada gráfico define o seu). */
// eslint-disable-next-line @typescript-eslint/no-explicit-any
export type AnyChartConfig = ChartConfiguration<any, any, any>;

/** Duração de uma época, em minutos (usada no eixo do tempo do hipnograma). */
const EPOCH_MINUTES = 0.5;

/** Nomes das bandas, na ordem em que a API as devolve. */
const BAND_LABELS: string[][] = [
  ['Delta', '0,5–4 Hz'],
  ['Theta', '4–8 Hz'],
  ['Alfa', '8–12 Hz'],
  ['Sigma', '12–15 Hz'],
  ['Beta', '15–30 Hz'],
];

/** Gráfico do sinal de EEG da época mais recente. */
export function signalChartConfig(live: LiveSignal | null): AnyChartConfig {
  const points = live ? live.samples.map((y, i) => ({ x: i / live.samplingRateHz, y })) : [];
  return {
    type: 'line',
    data: {
      datasets: [{ label: 'EEG (µV)', data: points, borderColor: '#2563eb', borderWidth: 1, pointRadius: 0 }],
    },
    options: {
      responsive: true,
      maintainAspectRatio: false,
      animation: false,
      parsing: false,
      normalized: true,
      plugins: { legend: { display: false } },
      scales: {
        x: { type: 'linear', min: 0, max: 30, title: { display: true, text: 'Tempo dentro da época (s)' } },
        y: { title: { display: true, text: 'Tensão (µV)' } },
      },
    },
  };
}

/** Gráfico de barras com a energia relativa de cada banda na época mais recente. */
export function bandChartConfig(epoch: EpochResult | null): AnyChartConfig {
  const b = epoch?.bands;
  const percentages = b ? [b.delta, b.theta, b.alpha, b.sigma, b.beta].map((v) => v * 100) : [0, 0, 0, 0, 0];
  return {
    type: 'bar',
    data: {
      labels: BAND_LABELS,
      datasets: [{ label: 'Energia relativa (%)', data: percentages, backgroundColor: '#3b82f6' }],
    },
    options: {
      responsive: true,
      maintainAspectRatio: false,
      animation: false,
      plugins: { legend: { display: false } },
      scales: {
        y: { min: 0, max: 100, title: { display: true, text: '% da energia (0,5–30 Hz)' } },
      },
    },
  };
}

/**
 * Hipnograma: o estágio do sono ao longo do tempo. Mostra duas linhas em degraus:
 * o que o especialista marcou e o que o sistema previu. Onde elas coincidem, o sistema acertou.
 */
export function hypnogramChartConfig(epochs: readonly EpochResult[]): AnyChartConfig {
  const toPoints = (stageOf: (e: EpochResult) => EpochResult['trueStage']) =>
    epochs.map((e) => ({ x: e.epochIndex * EPOCH_MINUTES, y: STAGES[stageOf(e)].hypnogramLevel }));

  return {
    type: 'line',
    data: {
      datasets: [
        {
          label: 'Especialista',
          data: toPoints((e) => e.trueStage),
          borderColor: '#111827',
          borderWidth: 3,
          pointRadius: 0,
          stepped: 'after',
        },
        {
          label: 'Sistema',
          data: toPoints((e) => e.predictedStage),
          borderColor: '#ef4444',
          borderWidth: 2,
          borderDash: [6, 3],
          pointRadius: 0,
          stepped: 'after',
        },
      ],
    },
    options: {
      responsive: true,
      maintainAspectRatio: false,
      animation: false,
      parsing: false,
      normalized: true,
      plugins: { legend: { position: 'top' } },
      scales: {
        x: { type: 'linear', min: 0, title: { display: true, text: 'Tempo (minutos)' } },
        y: {
          min: -0.3,
          max: 4.3,
          // Uma marca por estágio, exatamente nos níveis 0 a 4. Sem isto, o Chart.js coloca marcas nas
          // bordas (-0,3 e 4,3) no lugar de 0 e 4, e os rótulos "N3" e "Vigília" somem.
          afterBuildTicks: (axis: { ticks: { value: number }[] }) => {
            axis.ticks = HYPNOGRAM_LEVEL_LABELS.map((_, value) => ({ value }));
          },
          ticks: {
            callback: (value: number | string) => HYPNOGRAM_LEVEL_LABELS[Number(value)] ?? '',
          },
        },
      },
    },
  };
}
