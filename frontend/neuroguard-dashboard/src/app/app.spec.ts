import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { App } from './app';
import { MonitoringStore } from './core/monitoring-store';
import { Session } from './core/models';

const BASE = 'http://localhost:5077/api';

/** Sessão de exemplo, no formato devolvido pela API. */
function session(id: number, status: Session['status'] = 'Completed'): Session {
  return {
    id,
    recordingCode: 'SC4041',
    dataset: 'sleep-edf-test',
    status,
    speedFactor: 30,
    totalEpochs: 10,
    processedEpochs: 10,
    startedAtUtc: '2026-11-24T10:00:00Z',
    finishedAtUtc: null,
    modelDescription: 'modelo de teste',
    error: null,
  };
}

describe('App', () => {
  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
  });

  afterEach(() => TestBed.inject(MonitoringStore).stop());

  it('mostra o título e a tela de boas-vindas quando não há sessão selecionada', async () => {
    const fixture = TestBed.createComponent(App);
    await fixture.whenStable();
    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';

    expect(text).toContain('NeuroGuard');
    expect(text).toContain('Bem-vindo ao NeuroGuard');
  });
});

describe('MonitoringStore', () => {
  let http: HttpTestingController;
  let store: MonitoringStore;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
    store = TestBed.inject(MonitoringStore);
  });

  afterEach(() => store.stop());

  /** O polling começa de forma assíncrona (timer); espera um instante antes de olhar as requisições. */
  const tick = () => new Promise((resolve) => setTimeout(resolve, 20));

  it('ao iniciar, carrega as gravações e a lista de sessões', async () => {
    store.start();
    await tick();

    http.expectOne(`${BASE}/recordings`).flush([
      { code: 'SC4041', dataset: 'sleep-edf-test', channel: 'EEG Fpz-Cz', sourceSamplingRateHz: 100, epochCount: 1235 },
    ]);
    http.expectOne(`${BASE}/sessions`).flush([session(1)]);

    expect(store.recordings()).toHaveLength(1);
    expect(store.sessions().map((s) => s.id)).toEqual([1]);
    expect(store.error()).toBeNull();
  });

  it('mostra um erro claro quando a API não responde', async () => {
    store.start();
    await tick();

    http.expectOne(`${BASE}/recordings`).error(new ProgressEvent('error'));
    http.expectOne(`${BASE}/sessions`).error(new ProgressEvent('error'));

    expect(store.error()).toContain('http://localhost:5077');
  });

  it('chamar start() duas vezes não duplica as consultas', async () => {
    store.start();
    store.start();
    await tick();

    expect(http.match(`${BASE}/sessions`)).toHaveLength(1);
    http.match(`${BASE}/recordings`);
  });

  it('ao selecionar outra sessão, limpa os resultados da anterior', () => {
    store.epochs.set([
      {
        epochIndex: 0,
        trueStage: 'W',
        predictedStage: 'W',
        confidence: 1,
        bands: { delta: 1, theta: 0, alpha: 0, sigma: 0, beta: 0 },
        totalPower: 1,
        probabilities: { W: 1, N1: 0, N2: 0, N3: 0, R: 0 },
      },
    ]);

    store.select(2);

    expect(store.selectedId()).toBe(2);
    expect(store.epochs()).toEqual([]);
    expect(store.summary()).toBeNull();
    expect(store.live()).toBeNull();
  });

  it('a sessão selecionada vem da lista mais recente', () => {
    store.sessions.set([session(1), session(2, 'Running')]);
    store.selectedId.set(2);

    expect(store.selected()?.status).toBe('Running');
  });
});
