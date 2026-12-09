import { TestBed } from '@angular/core/testing';
import { ClassificationReport } from '../core/models';
import { SummaryPanel, kappaMeaning } from './summary-panel';

/** Relatório de exemplo: 100 épocas, 70% de acerto, kappa 0,4. */
const REPORT: ClassificationReport = {
  epochs: 100,
  accuracy: 0.7,
  kappa: 0.4,
  macroF1: 0.65,
  stages: [
    { stage: 'W', support: 40, precision: 0.8, recall: 0.75, f1: 0.77 },
    { stage: 'N1', support: 10, precision: 0.3, recall: 0.5, f1: 0.38 },
    { stage: 'N2', support: 30, precision: 0.9, recall: 0.7, f1: 0.79 },
    { stage: 'N3', support: 10, precision: 0.7, recall: 0.8, f1: 0.75 },
    { stage: 'R', support: 10, precision: 0.5, recall: 0.6, f1: 0.55 },
  ],
  matrix: [
    [30, 5, 3, 1, 1],
    [2, 5, 1, 1, 1],
    [4, 6, 21, 1, 2],
    [0, 0, 2, 8, 0],
    [1, 2, 1, 0, 6],
  ],
};

describe('kappaMeaning', () => {
  it('segue a escala de Landis e Koch', () => {
    expect(kappaMeaning(0.1)).toBe('fraca');
    expect(kappaMeaning(0.3)).toBe('razoável');
    expect(kappaMeaning(0.5)).toBe('moderada');
    expect(kappaMeaning(0.7)).toBe('substancial');
    expect(kappaMeaning(0.9)).toBe('quase perfeita');
  });

  it('o limite superior de cada faixa pertence à faixa de baixo', () => {
    expect(kappaMeaning(0.2)).toBe('fraca');
    expect(kappaMeaning(0.4)).toBe('razoável');
    expect(kappaMeaning(0.6)).toBe('moderada');
    expect(kappaMeaning(0.8)).toBe('substancial');
    expect(kappaMeaning(0.81)).toBe('quase perfeita');
  });

  it('trata kappa negativo como fraco', () => {
    expect(kappaMeaning(-0.2)).toBe('fraca');
  });
});

describe('SummaryPanel', () => {
  function render(report: ClassificationReport | null): HTMLElement {
    const fixture = TestBed.createComponent(SummaryPanel);
    fixture.componentRef.setInput('report', report);
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  it('avisa que aguarda resultados quando não há relatório', () => {
    expect(render(null).textContent).toContain('Aguardando resultados');
  });

  it('avisa que aguarda resultados quando o relatório não tem épocas', () => {
    expect(render({ ...REPORT, epochs: 0 }).textContent).toContain('Aguardando resultados');
  });

  it('mostra acurácia, kappa e número de épocas', () => {
    const text = render(REPORT).textContent ?? '';

    expect(text).toContain('70,0%');
    expect(text).toContain('0,400');
    expect(text).toContain('razoável');
    expect(text).toContain('100');
  });

  it('desenha uma linha por estágio e a matriz 5×5', () => {
    const root = render(REPORT);

    const tables = root.querySelectorAll('table');
    expect(tables).toHaveLength(2);
    expect(tables[0].querySelectorAll('tbody tr')).toHaveLength(5);
    expect(tables[1].querySelectorAll('tbody tr')).toHaveLength(5);
    expect(tables[1].querySelectorAll('tbody td')).toHaveLength(25);
  });

  it('destaca a diagonal da matriz (os acertos)', () => {
    const root = render(REPORT);

    const matrixRows = root.querySelectorAll('table.matrix tbody tr');
    matrixRows.forEach((row, rowIndex) => {
      row.querySelectorAll('td').forEach((cell, colIndex) => {
        expect(cell.classList.contains('diagonal')).toBe(rowIndex === colIndex);
      });
    });
  });

  it('mostra as contagens da matriz de confusão', () => {
    const cells = Array.from(render(REPORT).querySelectorAll('table.matrix tbody td')).map((c) =>
      Number(c.textContent?.trim()),
    );

    expect(cells.slice(0, 5)).toEqual([30, 5, 3, 1, 1]);
    expect(cells.slice(20)).toEqual([1, 2, 1, 0, 6]);
  });
});
