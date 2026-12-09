// Tipos que descrevem os JSON devolvidos pela API (veja backend/NeuroGuard.Api/Contracts).

/** Código do estágio do sono no padrão AASM. */
export type StageCode = 'W' | 'N1' | 'N2' | 'N3' | 'R';

/** Situação de uma sessão de monitoramento. */
export type SessionStatus = 'Running' | 'Completed' | 'Stopped' | 'Interrupted' | 'Failed';

/** Gravação de EEG disponível para monitoramento. */
export interface Recording {
  code: string;
  dataset: string;
  channel: string;
  sourceSamplingRateHz: number;
  epochCount: number;
}

/** Uma sessão: a reprodução de uma gravação como se fosse ao vivo. */
export interface Session {
  id: number;
  recordingCode: string;
  dataset: string;
  status: SessionStatus;
  speedFactor: number;
  totalEpochs: number;
  processedEpochs: number;
  startedAtUtc: string;
  finishedAtUtc: string | null;
  modelDescription: string;
  error: string | null;
}

/** Potência relativa (0 a 1) em cada banda de frequência. */
export interface BandPowers {
  delta: number;
  theta: number;
  alpha: number;
  sigma: number;
  beta: number;
}

/** Resultado do processamento de uma época de 30 s. */
export interface EpochResult {
  epochIndex: number;
  trueStage: StageCode;
  predictedStage: StageCode;
  confidence: number;
  bands: BandPowers;
  totalPower: number;
  probabilities: Record<StageCode, number>;
}

/** Sinal da época mais recente, reduzido para exibição. */
export interface LiveSignal {
  epochIndex: number;
  samplingRateHz: number;
  samples: number[];
}

/** Métricas de um estágio. */
export interface StageMetrics {
  stage: StageCode;
  support: number;
  precision: number;
  recall: number;
  f1: number;
}

/** Quanto o sistema acertou: métricas gerais, por estágio e matriz de confusão. */
export interface ClassificationReport {
  epochs: number;
  accuracy: number;
  kappa: number;
  macroF1: number;
  stages: StageMetrics[];
  /** Linhas = estágio segundo o especialista; colunas = previsto. Ordem: W, N1, N2, N3, R. */
  matrix: number[][];
}

/** Pedido para iniciar uma sessão. */
export interface StartSessionRequest {
  recordingCode: string;
  speedFactor: number;
}
