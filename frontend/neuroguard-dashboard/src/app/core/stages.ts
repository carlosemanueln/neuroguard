import { SessionStatus, StageCode } from './models';

/** Estágios na ordem usada pela API (W, N1, N2, N3, R). Define a ordem da matriz de confusão. */
export const STAGE_ORDER: readonly StageCode[] = ['W', 'N1', 'N2', 'N3', 'R'];

interface StageInfo {
  /** Nome curto, para legendas. */
  short: string;
  /** Nome completo, em português. */
  name: string;
  /** Cor de fundo. */
  color: string;
  /** Cor do texto com contraste adequado sobre `color`. */
  textColor: string;
  /** Altura no hipnograma: o sono profundo fica embaixo e a vigília no alto (convenção clínica). */
  hypnogramLevel: number;
}

export const STAGES: Readonly<Record<StageCode, StageInfo>> = {
  W: { short: 'Vigília', name: 'Vigília (acordado)', color: '#fbbf24', textColor: '#1f2937', hypnogramLevel: 4 },
  N1: { short: 'N1', name: 'N1 · sono muito leve', color: '#7dd3fc', textColor: '#1f2937', hypnogramLevel: 2 },
  N2: { short: 'N2', name: 'N2 · sono leve', color: '#3b82f6', textColor: '#ffffff', hypnogramLevel: 1 },
  N3: { short: 'N3', name: 'N3 · sono profundo', color: '#1e3a8a', textColor: '#ffffff', hypnogramLevel: 0 },
  R: { short: 'REM', name: 'REM · sono dos sonhos', color: '#a855f7', textColor: '#ffffff', hypnogramLevel: 3 },
};

/** Rótulo de cada altura do hipnograma (de baixo para cima). */
export const HYPNOGRAM_LEVEL_LABELS: readonly string[] = ['N3', 'N2', 'N1', 'REM', 'Vigília'];

const STATUS_LABELS: Readonly<Record<SessionStatus, string>> = {
  Running: 'Em andamento',
  Completed: 'Concluída',
  Stopped: 'Encerrada',
  Interrupted: 'Interrompida',
  Failed: 'Falhou',
};

/** Texto em português para a situação de uma sessão. */
export function statusLabel(status: SessionStatus): string {
  return STATUS_LABELS[status];
}

/** Formata uma fração (0 a 1) como porcentagem em português, ex.: 0,674 → "67,4%". */
export function formatPercent(fraction: number): string {
  return (
    (fraction * 100).toLocaleString('pt-BR', { minimumFractionDigits: 1, maximumFractionDigits: 1 }) + '%'
  );
}

/** Formata um número com 3 casas decimais, em português, ex.: 0.565 → "0,565". */
export function formatNumber(value: number): string {
  return value.toLocaleString('pt-BR', { minimumFractionDigits: 3, maximumFractionDigits: 3 });
}
