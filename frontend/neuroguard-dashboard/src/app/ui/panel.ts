import { Component, input } from '@angular/core';

/** Cartão com título, usado para agrupar cada parte do painel. O conteúdo é projetado por `<ng-content>`. */
@Component({
  selector: 'app-panel',
  template: `
    <section class="panel">
      <header>
        <h2>{{ title() }}</h2>
        @if (hint()) {
          <p class="hint">{{ hint() }}</p>
        }
      </header>
      <ng-content />
    </section>
  `,
  styles: `
    :host {
      display: block;
    }
    .panel {
      background: var(--surface);
      border: 1px solid var(--border);
      border-radius: 12px;
      padding: 16px 18px;
      height: 100%;
      box-sizing: border-box;
    }
    header {
      margin-bottom: 12px;
    }
    h2 {
      margin: 0;
      font-size: 1rem;
      font-weight: 600;
      color: var(--text);
    }
    .hint {
      margin: 2px 0 0;
      font-size: 0.8rem;
      color: var(--muted);
    }
  `,
})
export class Panel {
  readonly title = input.required<string>();
  /** Explicação curta exibida abaixo do título. */
  readonly hint = input<string>('');
}
