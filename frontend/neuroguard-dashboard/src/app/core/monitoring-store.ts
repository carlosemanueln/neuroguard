import { Injectable, computed, inject, signal } from '@angular/core';
import { EMPTY, Observable, Subject, Subscription, catchError, exhaustMap, forkJoin, map, merge, of, switchMap, tap, timer } from 'rxjs';
import { ClassificationReport, EpochResult, LiveSignal, Recording, Session } from './models';
import { NeuroGuardApi } from './neuroguard-api';

/** De quanto em quanto tempo o painel consulta a API, em milissegundos. */
const POLL_INTERVAL_MS = 1000;

/**
 * Estado do painel: gravações, sessões e os resultados da sessão selecionada.
 *
 * Como funciona a atualização "ao vivo": a cada segundo o painel pergunta à API (polling)
 * (1) a lista de sessões e, se há uma sessão selecionada, (2) só as épocas NOVAS (depois da última
 * recebida), (3) o sinal mais recente e (4) o resumo de acertos. Todo o estado fica em "signals":
 * quando um valor muda, apenas os componentes que o usam são redesenhados.
 */
@Injectable({ providedIn: 'root' })
export class MonitoringStore {
  private readonly api = inject(NeuroGuardApi);

  // --- Estado -------------------------------------------------------------

  readonly recordings = signal<Recording[]>([]);
  readonly sessions = signal<Session[]>([]);
  readonly selectedId = signal<number | null>(null);
  readonly epochs = signal<EpochResult[]>([]);
  readonly live = signal<LiveSignal | null>(null);
  readonly summary = signal<ClassificationReport | null>(null);
  readonly error = signal<string | null>(null);

  // --- Valores derivados --------------------------------------------------

  /** Sessão selecionada, com os dados mais recentes da lista. */
  readonly selected = computed(() => this.sessions().find((s) => s.id === this.selectedId()) ?? null);

  /** Última época recebida (a "situação atual" do paciente). */
  readonly latestEpoch = computed(() => this.epochs().at(-1) ?? null);

  // --- Ciclo de vida do polling ------------------------------------------

  private subscription: Subscription | null = null;
  private readonly refreshRequests = new Subject<void>();

  /** Começa a consultar a API periodicamente. Chamar mais de uma vez não tem efeito. */
  start(): void {
    if (this.subscription) {
      return;
    }

    this.api.getRecordings().subscribe({
      next: (recordings) => this.recordings.set(recordings),
      error: () => this.error.set(CONNECTION_ERROR),
    });

    // exhaustMap: se uma consulta ainda não terminou quando o próximo "tique" chega,
    // o tique é ignorado. Assim as consultas nunca se acumulam.
    this.subscription = merge(timer(0, POLL_INTERVAL_MS), this.refreshRequests)
      .pipe(exhaustMap(() => this.poll()))
      .subscribe();
  }

  /** Para o polling (usado ao destruir o componente raiz). */
  stop(): void {
    this.subscription?.unsubscribe();
    this.subscription = null;
  }

  // --- Ações do usuário ---------------------------------------------------

  /** Seleciona uma sessão e recomeça a carregar seus resultados do zero. */
  select(id: number | null): void {
    this.selectedId.set(id);
    this.epochs.set([]);
    this.live.set(null);
    this.summary.set(null);
    this.refreshRequests.next();
  }

  /** Inicia uma nova sessão e já a seleciona. */
  startSession(recordingCode: string, speedFactor: number): void {
    this.api.startSession({ recordingCode, speedFactor }).subscribe({
      next: (session) => {
        this.sessions.update((list) => [session, ...list]);
        this.select(session.id);
      },
      error: (problem) => this.error.set(problemMessage(problem)),
    });
  }

  stopSession(id: number): void {
    this.api.stopSession(id).subscribe({
      next: () => this.refreshRequests.next(),
      error: (problem) => this.error.set(problemMessage(problem)),
    });
  }

  deleteSession(id: number): void {
    this.api.deleteSession(id).subscribe({
      next: () => {
        if (this.selectedId() === id) {
          this.select(null);
        } else {
          this.refreshRequests.next();
        }
      },
      error: (problem) => this.error.set(problemMessage(problem)),
    });
  }

  // --- Consulta periódica -------------------------------------------------

  private poll(): Observable<unknown> {
    return this.api.getSessions().pipe(
      tap((sessions) => {
        this.sessions.set(sessions);
        this.error.set(null);
        // A sessão selecionada foi apagada (por outro lugar): limpa a seleção.
        const id = this.selectedId();
        if (id !== null && !sessions.some((s) => s.id === id)) {
          this.selectedId.set(null);
          this.epochs.set([]);
          this.live.set(null);
          this.summary.set(null);
        }
      }),
      switchMap((sessions) => {
        const selected = sessions.find((s) => s.id === this.selectedId());
        return selected ? this.pollSelected(selected) : of(null);
      }),
      catchError(() => {
        this.error.set(CONNECTION_ERROR);
        return EMPTY; // O próximo tique tenta de novo.
      }),
    );
  }

  /** Busca as novidades da sessão selecionada. */
  private pollSelected(session: Session): Observable<unknown> {
    const received = this.epochs().length;
    const upToDate = session.status !== 'Running' && received >= session.processedEpochs && this.summary() !== null;
    if (upToDate) {
      return of(null); // Sessão terminada e totalmente carregada: nada a buscar.
    }

    const lastIndex = this.latestEpoch()?.epochIndex ?? -1;
    return forkJoin({
      epochs: this.api.getEpochs(session.id, lastIndex),
      live: this.api.getLive(session.id),
    }).pipe(
      switchMap(({ epochs, live }) => {
        // O usuário pode ter trocado de sessão enquanto a resposta vinha: descarta.
        if (this.selectedId() !== session.id) {
          return of(null);
        }
        if (live) {
          this.live.set(live);
        }
        if (epochs.length > 0) {
          this.epochs.update((current) => [...current, ...epochs]);
        }
        // O resumo só precisa ser refeito quando há épocas novas (ou ainda não existe).
        return epochs.length > 0 || this.summary() === null
          ? this.api.getSummary(session.id).pipe(
              tap((summary) => this.selectedId() === session.id && this.summary.set(summary)),
              map(() => null),
            )
          : of(null);
      }),
    );
  }
}

const CONNECTION_ERROR =
  'Não foi possível falar com a API. Confira se ela está em execução em http://localhost:5077.';

/** Extrai uma mensagem legível de uma resposta de erro da API (formato "problem details"). */
function problemMessage(problem: unknown): string {
  const detail = (problem as { error?: { detail?: string } })?.error?.detail;
  return detail ?? CONNECTION_ERROR;
}
