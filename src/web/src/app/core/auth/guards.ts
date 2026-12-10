import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { AuthService } from './auth.service';

/** Game routes need a session (a Guest is enough). */
export const sessionGuard: CanActivateFn = () =>
  inject(AuthService).isSignedIn() || inject(Router).createUrlTree(['/']);

/** Welcome and sign-in pages are pointless with a session; go straight to the game. */
export const noSessionGuard: CanActivateFn = () =>
  !inject(AuthService).isSignedIn() || inject(Router).createUrlTree(['/themes']);

export const curatorGuard: CanActivateFn = () =>
  inject(AuthService).isCurator() || inject(Router).createUrlTree(['/']);
