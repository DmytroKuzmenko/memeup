import { HttpErrorResponse } from '@angular/common/http';

const TYPE_PREFIX = 'https://memeup.de/problems/';

/** A server error reduced to what the UI needs: a stable code and per-field validation codes. */
export interface ApiProblem {
  /** e.g. "email-taken", "validation", "network". Used as an i18n key under `errors.`. */
  code: string;
  status: number;
  fieldErrors: Record<string, string[]>;
}

export function toApiProblem(error: unknown): ApiProblem {
  if (!(error instanceof HttpErrorResponse)) {
    return { code: 'unexpected', status: 0, fieldErrors: {} };
  }

  if (error.status === 0) {
    return { code: 'network', status: 0, fieldErrors: {} };
  }

  const body = (error.error ?? {}) as { type?: string; errors?: Record<string, string[]> };
  const code = body.type?.startsWith(TYPE_PREFIX)
    ? body.type.slice(TYPE_PREFIX.length)
    : body.errors
      ? 'validation'
      : `http-${error.status}`;

  return { code, status: error.status, fieldErrors: body.errors ?? {} };
}
