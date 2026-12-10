import { Routes } from '@angular/router';
import { noSessionGuard, sessionGuard } from './core/auth/guards';

export const routes: Routes = [
  {
    path: '',
    pathMatch: 'full',
    canActivate: [noSessionGuard],
    loadComponent: () => import('./features/welcome/welcome.page').then((m) => m.WelcomePage),
  },
  {
    path: 'sign-in',
    canActivate: [noSessionGuard],
    loadComponent: () => import('./features/auth/sign-in.page').then((m) => m.SignInPage),
  },
  {
    // Open to Guests too: for them it completes registration and keeps progress.
    path: 'register',
    loadComponent: () => import('./features/auth/register.page').then((m) => m.RegisterPage),
  },
  {
    path: 'themes',
    canActivate: [sessionGuard],
    loadComponent: () => import('./features/themes/themes.page').then((m) => m.ThemesPage),
  },
  { path: '**', redirectTo: '' },
];
