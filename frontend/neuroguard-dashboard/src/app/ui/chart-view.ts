import { Component, DestroyRef, ElementRef, effect, inject, input, viewChild } from '@angular/core';
import { Chart } from 'chart.js/auto';
import { AnyChartConfig } from './chart-configs';

/**
 * Desenha um gráfico do Chart.js dentro de um componente Angular.
 *
 * Recebe a configuração do gráfico por `config`. Sempre que a configuração muda, o gráfico existente
 * é atualizado (sem recriá-lo e sem animação, para a atualização ao vivo ficar fluida).
 */
@Component({
  selector: 'app-chart-view',
  template: `<canvas #canvas role="img" [attr.aria-label]="ariaLabel()"></canvas>`,
  styles: `
    :host {
      display: block;
      position: relative;
      width: 100%;
      height: 100%;
    }
  `,
})
export class ChartView {
  /** Configuração do Chart.js (tipo, dados e opções). */
  readonly config = input.required<AnyChartConfig>();

  /** Descrição do gráfico para leitores de tela. */
  readonly ariaLabel = input.required<string>();

  private readonly canvas = viewChild<ElementRef<HTMLCanvasElement>>('canvas');
  private chart: Chart | undefined;

  constructor() {
    effect(() => {
      const config = this.config();
      const canvas = this.canvas()?.nativeElement;
      if (!canvas) {
        return; // A tela ainda não existe; o efeito roda de novo quando ela aparecer.
      }

      if (this.chart) {
        this.chart.data = config.data;
        this.chart.options = config.options ?? {};
        this.chart.update('none');
      } else {
        this.chart = new Chart(canvas, config);
      }
    });

    inject(DestroyRef).onDestroy(() => this.chart?.destroy());
  }
}
