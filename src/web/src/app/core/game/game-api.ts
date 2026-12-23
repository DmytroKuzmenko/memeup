import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import {
  LeaderboardEntry,
  LeaderboardPeriod,
  LevelIntro,
  LevelSummary,
  ExplanationLanguage,
  ReportMemeRequest,
  SubmitAnswerRequest,
  SubmitAnswerResponse,
  TaskDelivery,
  TaskExplanationDto,
  ThemeSummary,
} from '../api/models';

/** Typed access to /api/game. Paths mirror the API; shapes come from the generated contract. */
@Injectable({ providedIn: 'root' })
export class GameApi {
  private readonly http = inject(HttpClient);

  themes(): Observable<ThemeSummary[]> {
    return this.http.get<ThemeSummary[]>('/api/game/themes');
  }

  levels(themeId: string): Observable<LevelSummary[]> {
    return this.http.get<LevelSummary[]>(`/api/game/themes/${themeId}/levels`);
  }

  intro(levelId: string): Observable<LevelIntro> {
    return this.http.get<LevelIntro>(`/api/game/levels/${levelId}/intro`);
  }

  start(levelId: string): Observable<TaskDelivery> {
    return this.http.post<TaskDelivery>(`/api/game/levels/${levelId}/start`, null);
  }

  next(levelId: string): Observable<TaskDelivery> {
    return this.http.get<TaskDelivery>(`/api/game/levels/${levelId}/next`);
  }

  replay(levelId: string): Observable<TaskDelivery> {
    return this.http.post<TaskDelivery>(`/api/game/levels/${levelId}/replay`, null);
  }

  /** "Melden / Entfernen": hides the Meme at once until a Curator decides. */
  report(memeId: string, request: ReportMemeRequest): Observable<void> {
    return this.http.post<void>(`/api/memes/${memeId}/takedown`, request);
  }

  submit(taskId: string, request: SubmitAnswerRequest): Observable<SubmitAnswerResponse> {
    return this.http.post<SubmitAnswerResponse>(`/api/game/tasks/${taskId}/submit`, request);
  }

  /** A settled Task's explanation in another language ("Erklär's auf Deutsch"). */
  explanation(taskId: string, language: ExplanationLanguage): Observable<TaskExplanationDto> {
    return this.http.get<TaskExplanationDto>(`/api/game/tasks/${taskId}/explanation`, {
      params: { language },
    });
  }

  leaderboard(period: LeaderboardPeriod, themeId?: string): Observable<LeaderboardEntry[]> {
    let params = new HttpParams().set('period', period);
    if (themeId) {
      params = params.set('themeId', themeId);
    }
    return this.http.get<LeaderboardEntry[]>('/api/game/leaderboard', { params });
  }
}
