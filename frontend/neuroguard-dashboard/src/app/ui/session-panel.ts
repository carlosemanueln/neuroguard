import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { MonitoringStore } from '../core/monitoring-store';
import { Recording } from '../core/models';
import { statusLabel } from '../core/stages';
import { Panel } from './panel';

/** Nomes amigáveis dos conjuntos de dados. */
const DATASET_LABELS: Readonly<Record<string, string>> = {
  'sleep-edf-dev': 'Sleep-EDF · desenvolvimento',
  'sleep-edf-test': 'Sleep-EDF · teste (pessoas novas)',
  'hmc-external': 'Haaglanden · externo (outro hospital)',
};

/** Velocidades de reprodução. A API aceita de 1 a 1000. */
const SPEEDS = [
  { value: 1, label: '1× (tempo real)' },
  { value: 10, label: '10×' },
  { value: 30, label: '30× (1 época por segundo)' },
  { value: 60, label: '60×' },
  { value: 300, label: '300×' },
];

/** Formulário para iniciar uma sessão e lista das sessões existentes. */
@Component({
  selector: 'app-session-panel',
  imports: [Panel, FormsModule],
  template: `
    <app-panel title="Nova sessão" hint="Reproduz uma gravação de EEG como se chegasse ao vivo de um sensor.">
      <form (ngSubmit)="start()">
        <label for="recording">Gravação</label>
        <select id="recording" name="recording" [(ngModel)]="recordingCode" required>
          <option value="" disabled>Escolha uma gravação…</option>
          @for (group of groups(); track group.dataset) {
            <optgroup [label]="group.label">
              @for (r of group.recordings; track r.code) {
                <option [value]="r.code">{{ r.code }} · {{ r.epochCount }} épocas</option>
              }
            </optgroup>
          }
        </select>

        <label for="speed">Velocidade</label>
        <select id="speed" name="speed" [(ngModel)]="speed">
          @for (s of speeds; track s.value) {
            <option [ngValue]="s.value">{{ s.label }}</option>
          }
        </select>

        <button type="submit" class="primary" [disabled]="!recordingCode()">Iniciar monitoramento</button>
      </form>
    </app-panel>

    <app-panel title="Sessões">
      @if (store.sessions().length === 0) {
        <p class="empty">Nenhuma sessão ainda.</p>
      }
      <ul>
        @for (s of store.sessions(); track s.id) {
          <li [class.selected]="s.id === store.selectedId()">
            <button
              type="button"
              class="row"
              (click)="store.select(s.id)"
              [attr.aria-pressed]="s.id === store.selectedId()"
            >
              <span class="title">#{{ s.id }} · {{ s.recordingCode }}</span>
              <span class="status" [attr.data-status]="s.status">{{ label(s.status) }}</span>
              <progress [value]="s.processedEpochs" [max]="s.totalEpochs" [attr.aria-label]="'Progresso da sessão ' + s.id"></progress>
              <span class="count">{{ s.processedEpochs }} / {{ s.totalEpochs }} épocas</span>
            </button>
            @if (s.status === 'Running') {
              <button type="button" (click)="store.stopSession(s.id)">Parar</button>
            } @else {
              <button type="button" class="danger" (click)="store.deleteSession(s.id)" [attr.aria-label]="'Apagar sessão ' + s.id">
                Apagar
              </button>
            }
          </li>
        }
      </ul>
    </app-panel>
  `,
  styles: `
    :host {
      display: flex;
      flex-direction: column;
      gap: 16px;
    }
    form {
      display: grid;
      gap: 6px;
    }
    label {
      font-size: 0.8rem;
      color: var(--muted);
      margin-top: 6px;
    }
    select,
    button {
      font: inherit;
      padding: 8px 10px;
      border-radius: 8px;
      border: 1px solid var(--border);
      background: var(--surface);
      color: var(--text);
      cursor: pointer;
    }
    select {
      cursor: auto;
    }
    button:focus-visible,
    select:focus-visible {
      outline: 3px solid #93c5fd;
      outline-offset: 1px;
    }
    button.primary {
      margin-top: 12px;
      background: var(--accent);
      border-color: var(--accent);
      color: #ffffff;
      font-weight: 600;
    }
    button:disabled {
      opacity: 0.5;
      cursor: not-allowed;
    }
    button.danger {
      color: #b91c1c;
    }
    ul {
      list-style: none;
      margin: 0;
      padding: 0;
      display: grid;
      gap: 8px;
    }
    li {
      display: flex;
      gap: 6px;
      align-items: stretch;
    }
    li.selected .row {
      border-color: var(--accent);
      background: #eff6ff;
    }
    .row {
      flex: 1;
      display: grid;
      grid-template-columns: 1fr auto;
      gap: 2px 8px;
      text-align: left;
    }
    .title {
      font-weight: 600;
    }
    .status {
      font-size: 0.75rem;
      justify-self: end;
      color: var(--muted);
    }
    .status[data-status='Running'] {
      color: #15803d;
      font-weight: 600;
    }
    .status[data-status='Failed'] {
      color: #b91c1c;
    }
    progress {
      grid-column: 1 / -1;
      width: 100%;
      height: 6px;
    }
    .count {
      grid-column: 1 / -1;
      font-size: 0.75rem;
      color: var(--muted);
    }
    .empty {
      color: var(--muted);
      margin: 0;
    }
  `,
})
export class SessionPanel {
  protected readonly store = inject(MonitoringStore);

  protected readonly speeds = SPEEDS;
  protected readonly recordingCode = signal('');
  protected readonly speed = signal(30);

  /** Gravações agrupadas por conjunto de dados, para o menu de seleção. */
  protected readonly groups = computed(() => {
    const byDataset = new Map<string, Recording[]>();
    for (const recording of this.store.recordings()) {
      byDataset.set(recording.dataset, [...(byDataset.get(recording.dataset) ?? []), recording]);
    }
    return [...byDataset].map(([dataset, recordings]) => ({
      dataset,
      label: DATASET_LABELS[dataset] ?? dataset,
      recordings,
    }));
  });

  protected label = statusLabel;

  protected start(): void {
    if (this.recordingCode()) {
      this.store.startSession(this.recordingCode(), this.speed());
    }
  }
}
