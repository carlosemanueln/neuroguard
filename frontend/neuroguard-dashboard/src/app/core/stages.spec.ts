import { STAGES, STAGE_ORDER, formatNumber, formatPercent, statusLabel } from './stages';

describe('stages', () => {
  it('mantém a ordem W, N1, N2, N3, R usada pela API', () => {
    expect(STAGE_ORDER).toEqual(['W', 'N1', 'N2', 'N3', 'R']);
  });

  it('define nome, cor e altura no hipnograma para todos os estágios', () => {
    for (const code of STAGE_ORDER) {
      const info = STAGES[code];
      expect(info.name.length).toBeGreaterThan(0);
      expect(info.color).toMatch(/^#[0-9a-f]{6}$/i);
    }
  });

  it('coloca o sono profundo embaixo e a vigília no alto do hipnograma', () => {
    expect(STAGES.N3.hypnogramLevel).toBeLessThan(STAGES.N2.hypnogramLevel);
    expect(STAGES.N2.hypnogramLevel).toBeLessThan(STAGES.N1.hypnogramLevel);
    expect(STAGES.W.hypnogramLevel).toBeGreaterThan(STAGES.R.hypnogramLevel);
  });

  it('usa um nível diferente para cada estágio', () => {
    const levels = STAGE_ORDER.map((code) => STAGES[code].hypnogramLevel);
    expect(new Set(levels).size).toBe(STAGE_ORDER.length);
  });
});

describe('formatadores', () => {
  it('formata porcentagem em português, com vírgula', () => {
    expect(formatPercent(0.674)).toBe('67,4%');
    expect(formatPercent(0)).toBe('0,0%');
    expect(formatPercent(1)).toBe('100,0%');
  });

  it('formata números com 3 casas decimais, com vírgula', () => {
    expect(formatNumber(0.565)).toBe('0,565');
    expect(formatNumber(1)).toBe('1,000');
  });

  it('traduz a situação da sessão', () => {
    expect(statusLabel('Running')).toBe('Em andamento');
    expect(statusLabel('Completed')).toBe('Concluída');
    expect(statusLabel('Stopped')).toBe('Encerrada');
    expect(statusLabel('Interrupted')).toBe('Interrompida');
    expect(statusLabel('Failed')).toBe('Falhou');
  });
});
