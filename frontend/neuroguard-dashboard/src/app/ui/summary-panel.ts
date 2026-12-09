import { Component, computed, input } from '@angular/core';
import { ClassificationReport } from '../core/models';
import { STAGES, STAGE_ORDER, formatNumber, formatPercent } from '../core/stages';
import { Panel } from './panel';

/**
 * Interpretação do kappa de Cohen, na escala usada na literatura (Landis e Koch, 1977):
 * até 0,20 fraca · até 0,40 razoável · até 0,60 moderada · até 0,80 substancial · acima, quase perfeita.
 * Os limites superiores pertencem à faixa de baixo (por isso `<=`).
 */
export function kappaMeaning(kappa: number): string {
  if (kappa <= 0.2) return 'fraca';
  if (kappa <= 0.4) return 'razoável';
  if (kappa <= 0.6) return 'moderada';
  if (kappa <= 0.8) return 'substancial';
  return 'quase perfeita';
}

/**
 * Quanto o sistema acertou: acurácia, kappa, métricas por estágio e matriz de confusão.
 *
 * Na matriz, cada linha é o estágio segundo o especialista e cada coluna, o previsto pelo sistema.
 * A cor de cada célula mostra a fração da linha (quanto mais escura, maior a fração). A diagonal
 * são os acertos.
 */
@Component({
  selector: 'app-summary-panel',
  imports: [Panel],
  template: `
    <app-panel
      title="Desempenho do sistema nesta sessão"
      hint="Comparação entre o estágio previsto e o rotulado pelo especialista."
    >
      @if (report(); as r) {
        @if (r.epochs === 0) {
          <p class="empty">Aguardando resultados…</p>
        } @else {
          <div class="metrics">
            <div class="metric">
              <span class="value">{{ accuracy() }}</span>
              <span class="label">acurácia</span>
            </div>
            <div class="metric">
              <span class="value">{{ kappa() }}</span>
              <span class="label">kappa de Cohen ({{ meaning() }})</span>
            </div>
            <div class="metric">
              <span class="value">{{ macroF1() }}</span>
              <span class="label">F1 médio</span>
            </div>
            <div class="metric">
              <span class="value">{{ r.epochs }}</span>
              <span class="label">épocas avaliadas</span>
            </div>
          </div>

          <div class="tables">
            <table aria-label="Métricas por estágio">
              <caption>Por estágio</caption>
              <thead>
                <tr>
                  <th scope="col">Estágio</th>
                  <th scope="col">Épocas</th>
                  <th scope="col">Precisão</th>
                  <th scope="col">Revocação</th>
                  <th scope="col">F1</th>
                </tr>
              </thead>
              <tbody>
                @for (s of r.stages; track s.stage) {
                  <tr>
                    <th scope="row">{{ stageName(s.stage) }}</th>
                    <td>{{ s.support }}</td>
                    <td>{{ percent(s.precision) }}</td>
                    <td>{{ percent(s.recall) }}</td>
                    <td>{{ number(s.f1) }}</td>
                  </tr>
                }
              </tbody>
            </table>

            <table class="matrix" aria-label="Matriz de confusão">
              <caption>Matriz de confusão (linhas: especialista · colunas: sistema)</caption>
              <thead>
                <tr>
                  <td></td>
                  @for (code of order; track code) {
                    <th scope="col">{{ stageName(code) }}</th>
                  }
                </tr>
              </thead>
              <tbody>
                @for (row of r.matrix; track $index; let rowIndex = $index) {
                  <tr>
                    <th scope="row">{{ stageName(order[rowIndex]) }}</th>
                    @for (count of row; track $index; let colIndex = $index) {
                      <td
                        [style.background]="cellColor(count, row)"
                        [style.color]="cellTextColor(count, row)"
                        [class.diagonal]="colIndex === rowIndex"
                      >
                        {{ count }}
                      </td>
                    }
                  </tr>
                }
              </tbody>
            </table>
          </div>
        }
      } @else {
        <p class="empty">Aguardando resultados…</p>
      }
    </app-panel>
  `,
  styles: `
    .metrics {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(130px, 1fr));
      gap: 12px;
      margin-bottom: 18px;
    }
    .metric {
      background: var(--background);
      border-radius: 10px;
      padding: 12px 14px;
      display: flex;
      flex-direction: column;
    }
    .value {
      font-size: 1.5rem;
      font-weight: 700;
    }
    .label {
      font-size: 0.78rem;
      color: var(--muted);
    }
    .tables {
      display: grid;
      grid-template-columns: repeat(auto-fit, minmax(300px, 1fr));
      gap: 24px;
    }
    table {
      border-collapse: collapse;
      width: 100%;
      font-size: 0.85rem;
    }
    caption {
      text-align: left;
      font-weight: 600;
      margin-bottom: 6px;
    }
    th,
    td {
      padding: 6px 8px;
      text-align: right;
      border-bottom: 1px solid var(--border);
    }
    th[scope='row'],
    thead th:first-child {
      text-align: left;
    }
    .matrix td {
      text-align: center;
      font-variant-numeric: tabular-nums;
    }
    .matrix td.diagonal {
      font-weight: 700;
    }
    .empty {
      color: var(--muted);
      margin: 0;
    }
  `,
})
export class SummaryPanel {
  readonly report = input<ClassificationReport | null>(null);

  protected readonly order = STAGE_ORDER;
  protected readonly accuracy = computed(() => formatPercent(this.report()?.accuracy ?? 0));
  protected readonly kappa = computed(() => formatNumber(this.report()?.kappa ?? 0));
  protected readonly macroF1 = computed(() => formatNumber(this.report()?.macroF1 ?? 0));
  protected readonly meaning = computed(() => kappaMeaning(this.report()?.kappa ?? 0));

  protected stageName(code: string): string {
    return STAGES[code as keyof typeof STAGES].short;
  }

  protected percent(value: number): string {
    return formatPercent(value);
  }

  protected number(value: number): string {
    return formatNumber(value);
  }

  /** Fração da linha que esta célula representa (0 a 1). Linhas vazias valem 0. */
  private fraction(count: number, row: readonly number[]): number {
    const total = row.reduce((sum, value) => sum + value, 0);
    return total === 0 ? 0 : count / total;
  }

  /** Quanto maior a fração da linha, mais escuro o azul da célula. */
  protected cellColor(count: number, row: readonly number[]): string {
    return `rgba(37, 99, 235, ${this.fraction(count, row).toFixed(2)})`;
  }

  /** Texto branco sobre células escuras, para manter o contraste. */
  protected cellTextColor(count: number, row: readonly number[]): string {
    return this.fraction(count, row) > 0.45 ? '#ffffff' : 'inherit';
  }
}
