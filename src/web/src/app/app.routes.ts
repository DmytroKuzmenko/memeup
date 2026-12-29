import { Routes } from '@angular/router';
import { curatorGuard, noSessionGuard, sessionGuard } from './core/auth/guards';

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
    loadComponent: () => import('./features/game/themes.page').then((m) => m.ThemesPage),
  },
  {
    path: 'themes/:themeId',
    canActivate: [sessionGuard],
    loadComponent: () => import('./features/game/levels.page').then((m) => m.LevelsPage),
  },
  {
    path: 'levels/:levelId',
    canActivate: [sessionGuard],
    loadComponent: () => import('./features/game/level-player.page').then((m) => m.LevelPlayerPage),
  },
  {
    path: 'leaderboard',
    canActivate: [sessionGuard],
    loadComponent: () => import('./features/game/leaderboard.page').then((m) => m.LeaderboardPage),
  },
  {
    path: 'account',
    canActivate: [sessionGuard],
    loadComponent: () => import('./features/account/account.page').then((m) => m.AccountPage),
  },
  {
    path: 'curator',
    canActivate: [curatorGuard],
    children: [
      {
        path: '',
        loadComponent: () =>
          import('./features/curator/curator-queue.page').then((m) => m.CuratorQueuePage),
      },
      {
        path: 'content',
        loadComponent: () =>
          import('./features/curator/curator-content.page').then((m) => m.CuratorContentPage),
      },
      {
        path: 'takedowns',
        loadComponent: () =>
          import('./features/curator/curator-takedowns.page').then((m) => m.CuratorTakedownsPage),
      },
      {
        path: 'memes/:memeId',
        loadComponent: () =>
          import('./features/curator/meme-review.page').then((m) => m.MemeReviewPage),
      },
    ],
  },
  {
    path: 'impressum',
    loadComponent: () => import('./features/legal/impressum.page').then((m) => m.ImpressumPage),
  },
  {
    path: 'datenschutz',
    loadComponent: () => import('./features/legal/privacy.page').then((m) => m.PrivacyPage),
  },
  { path: '**', redirectTo: '' },
];
