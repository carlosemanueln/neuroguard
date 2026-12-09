import { Component, computed, input } from '@angular/core';
import { EpochResult } from '../core/models';
import { STAGES, formatPercent } from '../core/stages';
import { Panel } from './panel';

/** Mostra o estágio do sono previsto para a época mais recente e o compara com o do especialista. */
@Component({
  selector: 'app-stage-card',
  imports: [Panel],
  template: `
    <app-panel title="Estágio atual" hint="Previsão do sistema para a época mais recente (30 s).">
      @if (epoch(); as e) {
        <div class="stage" [style.background]="predicted().color" [style.color]="predicted().textColor">
          <span class="name">{{ predicted().name }}</span>
          <span class="confidence">confiança {{ confidence() }}</span>
        </div>

        <dl>
          <div>
            <dt>Especialista</dt>
            <dd>{{ truth().name }}</dd>
          </div>
          <div>
            <dt>Resultado</dt>
            <dd [class.hit]="hit()" [class.miss]="!hit()">{{ hit() ? '✔ acertou' : '✘ divergiu' }}</dd>
          </div>
          <div>
            <dt>Época</dt>
            <dd>{{ e.epochIndex + 1 }} (minuto {{ minute() }})</dd>
          </div>
        </dl>
      } @else {
        <p class="empty">Aguardando a primeira época…</p>
      }
    </app-panel>
  `,
  styles: `
    .stage {
      display: flex;
      flex-direction: column;
      gap: 4px;
      padding: 18px;
      border-radius: 10px;
    }
    .name {
      font-size: 1.4rem;
      font-weight: 700;
    }
    .confidence {
      font-size: 0.85rem;
      opacity: 0.9;
    }
    dl {
      margin: 14px 0 0;
      display: grid;
      gap: 8px;
    }
    dl > div {
      display: flex;
      justify-content: space-between;
      gap: 12px;
      font-size: 0.9rem;
    }
    dt {
      color: var(--muted);
    }
    dd {
      margin: 0;
      font-weight: 600;
    }
    .hit {
      color: #15803d;
    }
    .miss {
      color: #b91c1c;
    }
    .empty {
      color: var(--muted);
      margin: 0;
    }
  `,
})
export class StageCard {
  readonly epoch = input<EpochResult | null>(null);

  protected readonly predicted = computed(() => STAGES[this.epoch()?.predictedStage ?? 'W']);
  protected readonly truth = computed(() => STAGES[this.epoch()?.trueStage ?? 'W']);
  protected readonly hit = computed(() => this.epoch()?.predictedStage === this.epoch()?.trueStage);
  protected readonly confidence = computed(() => formatPercent(this.epoch()?.confidence ?? 0));
  protected readonly minute = computed(() => Math.floor(((this.epoch()?.epochIndex ?? 0) * 30) / 60));
}
