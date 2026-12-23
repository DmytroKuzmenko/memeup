import { HttpClient, HttpParams } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import type {
  ApproveMemeRequest,
  ApprovedMemeDto,
  CreateFallbackRequest,
  FallbackIllustrationDto,
  EditDraftRequest,
  LevelDto,
  LevelRequest,
  MediaDto,
  MemeDetailDto,
  MemeStatus,
  MemeSummaryDto,
  ResolvedTakedownDto,
  ResolveTakedownRequest,
  SubmitMemeRequest,
  TakedownDto,
  ThemeDto,
  ThemeRequest,
} from '../api/generated';

/** Typed access to /api/curator (Curator role only). */
@Injectable({ providedIn: 'root' })
export class CuratorApi {
  private readonly http = inject(HttpClient);

  memes(status?: MemeStatus): Observable<MemeSummaryDto[]> {
    const params = status ? new HttpParams().set('status', status) : undefined;
    return this.http.get<MemeSummaryDto[]>('/api/curator/memes', { params });
  }

  meme(id: string): Observable<MemeDetailDto> {
    return this.http.get<MemeDetailDto>(`/api/curator/memes/${id}`);
  }

  submit(request: SubmitMemeRequest): Observable<MemeSummaryDto> {
    return this.http.post<MemeSummaryDto>('/api/curator/memes', request);
  }

  retry(id: string): Observable<MemeSummaryDto> {
    return this.http.post<MemeSummaryDto>(`/api/curator/memes/${id}/retry`, null);
  }

  saveDraft(id: string, request: EditDraftRequest): Observable<MemeDetailDto> {
    return this.http.put<MemeDetailDto>(`/api/curator/memes/${id}/draft`, request);
  }

  approve(id: string, request: ApproveMemeRequest): Observable<ApprovedMemeDto> {
    return this.http.post<ApprovedMemeDto>(`/api/curator/memes/${id}/approve`, request);
  }

  reject(id: string, note: string | null, version: number): Observable<MemeDetailDto> {
    return this.http.post<MemeDetailDto>(`/api/curator/memes/${id}/reject`, { note, version });
  }

  createFallback(id: string, request: CreateFallbackRequest): Observable<FallbackIllustrationDto> {
    return this.http.post<FallbackIllustrationDto>(`/api/curator/memes/${id}/fallback`, request);
  }

  takedowns(): Observable<TakedownDto[]> {
    return this.http.get<TakedownDto[]>('/api/curator/takedowns');
  }

  resolveTakedown(
    memeId: string,
    request: ResolveTakedownRequest,
  ): Observable<ResolvedTakedownDto> {
    return this.http.post<ResolvedTakedownDto>(
      `/api/curator/memes/${memeId}/takedown/resolve`,
      request,
    );
  }

  /** A Meme's image through the API, so hidden Memes stay visible to Curators (the public media path refuses them). */
  memeImage(memeId: string): Observable<Blob> {
    return this.http.get(`/api/curator/memes/${memeId}/image`, { responseType: 'blob' });
  }

  upload(file: File): Observable<MediaDto> {
    const form = new FormData();
    form.append('file', file);
    return this.http.post<MediaDto>('/api/curator/media', form);
  }

  themes(): Observable<ThemeDto[]> {
    return this.http.get<ThemeDto[]>('/api/curator/themes');
  }

  createTheme(request: ThemeRequest): Observable<ThemeDto> {
    return this.http.post<ThemeDto>('/api/curator/themes', request);
  }

  updateTheme(id: string, request: ThemeRequest): Observable<ThemeDto> {
    return this.http.put<ThemeDto>(`/api/curator/themes/${id}`, request);
  }

  levels(themeId: string): Observable<LevelDto[]> {
    return this.http.get<LevelDto[]>(`/api/curator/themes/${themeId}/levels`);
  }

  createLevel(themeId: string, request: LevelRequest): Observable<LevelDto> {
    return this.http.post<LevelDto>(`/api/curator/themes/${themeId}/levels`, request);
  }

  updateLevel(id: string, request: LevelRequest): Observable<LevelDto> {
    return this.http.put<LevelDto>(`/api/curator/levels/${id}`, request);
  }
}
