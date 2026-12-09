import { Component, DestroyRef, OnInit, computed, inject } from '@angular/core';
import { MonitoringStore } from './core/monitoring-store';
import { statusLabel } from './core/stages';
import { Panel } from './ui/panel';
import { ChartView } from './ui/chart-view';
import { bandChartConfig, hypnogramChartConfig, signalChartConfig } from './ui/chart-configs';
import { SessionPanel } from './ui/session-panel';
import { StageCard } from './ui/stage-card';
import { SummaryPanel } from './ui/summary-panel';

/** Componente raiz: monta o painel e liga o estado (MonitoringStore) aos componentes de exibição. */
@Component({
  selector: 'app-root',
  imports: [Panel, ChartView, SessionPanel, StageCard, SummaryPanel],
  templateUrl: './app.html',
  styleUrl: './app.css',
})
export class App implements OnInit {
  protected readonly store = inject(MonitoringStore);
  private readonly destroyRef = inject(DestroyRef);

  // Configuração dos gráficos: recalculada automaticamente quando os dados mudam.
  protected readonly signalConfig = computed(() => signalChartConfig(this.store.live()));
  protected readonly bandConfig = computed(() => bandChartConfig(this.store.latestEpoch()));
  protected readonly hypnogramConfig = computed(() => hypnogramChartConfig(this.store.epochs()));

  protected readonly statusLabel = statusLabel;

  ngOnInit(): void {
    this.store.start();
    this.destroyRef.onDestroy(() => this.store.stop());
  }
}
