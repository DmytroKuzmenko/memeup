import { HttpErrorResponse } from '@angular/common/http';
import { toApiProblem } from './problem';

describe('toApiProblem', () => {
  it('reads the stable code from the problem type', () => {
    const error = new HttpErrorResponse({
      status: 409,
      error: { type: 'https://memeup.de/problems/email-taken' },
    });
    expect(toApiProblem(error)).toEqual({ code: 'email-taken', status: 409, fieldErrors: {} });
  });

  it('keeps field errors from validation problems', () => {
    const error = new HttpErrorResponse({
      status: 400,
      error: {
        type: 'https://memeup.de/problems/validation',
        errors: { password: ['PasswordTooShort'] },
      },
    });
    expect(toApiProblem(error).fieldErrors).toEqual({ password: ['PasswordTooShort'] });
  });

  it('reports network failures', () =>
    expect(toApiProblem(new HttpErrorResponse({ status: 0 })).code).toBe('network'));
});
