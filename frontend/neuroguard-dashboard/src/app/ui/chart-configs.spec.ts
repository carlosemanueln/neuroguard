import { EpochResult, LiveSignal } from '../core/models';
import { STAGES } from '../core/stages';
import { bandChartConfig, hypnogramChartConfig, signalChartConfig } from './chart-configs';

/** Cria uma época de teste; só os campos relevantes precisam ser informados. */
function epoch(index: number, trueStage: EpochResult['trueStage'], predictedStage: EpochResult['predictedStage']): EpochResult {
  return {
    epochIndex: index,
    trueStage,
    predictedStage,
    confidence: 0.8,
    bands: { delta: 0.5, theta: 0.2, alpha: 0.1, sigma: 0.1, beta: 0.1 },
    totalPower: 100,
    probabilities: { W: 0.1, N1: 0.1, N2: 0.6, N3: 0.1, R: 0.1 },
  };
}

describe('signalChartConfig', () => {
  it('converte as amostras em pontos (segundo, microvolts)', () => {
    const live: LiveSignal = { epochIndex: 3, samplingRateHz: 25, samples: [10, 20, 30] };

    const config = signalChartConfig(live);

    expect(config.data.datasets[0].data).toEqual([
      { x: 0, y: 10 },
      { x: 1 / 25, y: 20 },
      { x: 2 / 25, y: 30 },
    ]);
  });

  it('fica vazio enquanto não há sinal', () => {
    expect(signalChartConfig(null).data.datasets[0].data).toEqual([]);
  });
});

describe('bandChartConfig', () => {
  it('mostra a energia de cada banda em porcentagem, na ordem Delta a Beta', () => {
    const config = bandChartConfig(epoch(0, 'N2', 'N2'));

    const values = config.data.datasets[0].data as number[];
    expect(values.map((v) => Math.round(v))).toEqual([50, 20, 10, 10, 10]);
    expect(config.data.labels).toHaveLength(5);
  });

  it('zera as barras enquanto não há época', () => {
    expect(bandChartConfig(null).data.datasets[0].data).toEqual([0, 0, 0, 0, 0]);
  });
});

describe('hypnogramChartConfig', () => {
  it('desenha duas linhas: especialista e sistema', () => {
    const config = hypnogramChartConfig([epoch(0, 'W', 'W')]);

    expect(config.data.datasets.map((d: { label: string }) => d.label)).toEqual(['Especialista', 'Sistema']);
  });

  it('posiciona cada época no tempo (30 s = 0,5 min) e na altura do estágio', () => {
    const config = hypnogramChartConfig([epoch(0, 'W', 'N1'), epoch(4, 'N3', 'N3')]);

    const [expert, system] = config.data.datasets;
    expect(expert.data).toEqual([
      { x: 0, y: STAGES.W.hypnogramLevel },
      { x: 2, y: STAGES.N3.hypnogramLevel },
    ]);
    expect(system.data).toEqual([
      { x: 0, y: STAGES.N1.hypnogramLevel },
      { x: 2, y: STAGES.N3.hypnogramLevel },
    ]);
  });

  it('as duas linhas coincidem quando o sistema acerta tudo', () => {
    const epochs = [epoch(0, 'N1', 'N1'), epoch(1, 'N2', 'N2'), epoch(2, 'R', 'R')];

    const [expert, system] = hypnogramChartConfig(epochs).data.datasets;

    expect(system.data).toEqual(expert.data);
  });

  it('o eixo vertical tem uma marca com nome para cada um dos cinco estágios', () => {
    const y = hypnogramChartConfig([]).options.scales.y;
    const axis = { ticks: [{ value: -0.3 }, { value: 4.3 }] };

    y.afterBuildTicks(axis);

    expect(axis.ticks.map((t: { value: number }) => t.value)).toEqual([0, 1, 2, 3, 4]);
    expect(axis.ticks.map((t: { value: number }) => y.ticks.callback(t.value))).toEqual([
      'N3',
      'N2',
      'N1',
      'REM',
      'Vigília',
    ]);
  });
});
