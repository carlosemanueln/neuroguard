import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, InjectionToken, inject } from '@angular/core';
import { Observable, map } from 'rxjs';
import {
  ClassificationReport,
  EpochResult,
  LiveSignal,
  Recording,
  Session,
  StartSessionRequest,
} from './models';

/** Endereço base da API. Pode ser trocado (por exemplo, nos testes) fornecendo outro valor. */
export const API_BASE_URL = new InjectionToken<string>('API_BASE_URL', {
  providedIn: 'root',
  factory: () => 'http://localhost:5077/api',
});

/** Quantidade máxima de épocas pedidas por chamada (é o limite da API). */
const EPOCH_PAGE_SIZE = 2000;

/**
 * Cliente da API do NeuroGuard. Cada método corresponde a um endpoint e devolve um Observable.
 */
@Injectable({ providedIn: 'root' })
export class NeuroGuardApi {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = inject(API_BASE_URL);

  getRecordings(): Observable<Recording[]> {
    return this.http.get<Recording[]>(`${this.baseUrl}/recordings`);
  }

  getSessions(): Observable<Session[]> {
    return this.http.get<Session[]>(`${this.baseUrl}/sessions`);
  }

  startSession(request: StartSessionRequest): Observable<Session> {
    return this.http.post<Session>(`${this.baseUrl}/sessions`, request);
  }

  stopSession(id: number): Observable<void> {
    return this.http.post<void>(`${this.baseUrl}/sessions/${id}/stop`, null);
  }

  deleteSession(id: number): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/sessions/${id}`);
  }

  /** Épocas processadas depois da época `after` (use -1 para buscar desde o início). */
  getEpochs(id: number, after: number): Observable<EpochResult[]> {
    const params = new HttpParams().set('after', after).set('limit', EPOCH_PAGE_SIZE);
    return this.http.get<EpochResult[]>(`${this.baseUrl}/sessions/${id}/epochs`, { params });
  }

  /** Sinal da época mais recente. Devolve null enquanto nenhuma época foi processada (HTTP 204). */
  getLive(id: number): Observable<LiveSignal | null> {
    return this.http
      .get<LiveSignal>(`${this.baseUrl}/sessions/${id}/live`, { observe: 'response' })
      .pipe(map((response) => response.body));
  }

  getSummary(id: number): Observable<ClassificationReport> {
    return this.http.get<ClassificationReport>(`${this.baseUrl}/sessions/${id}/summary`);
  }
}
