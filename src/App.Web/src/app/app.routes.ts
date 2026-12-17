import { Routes } from '@angular/router';

import { signedInGuard, permissionGuard } from './core/guards';
import { Shell } from './core/layout/shell';

export const routes: Routes = [
  {
    path: 'sign-in',
    loadComponent: () => import('./features/sign-in/sign-in-page').then((m) => m.SignInPage),
    title: 'Sign in · Keystone',
  },
  {
    // REQ-SETUP-006: forgot password, before anyone is signed in.
    path: 'forgot-password',
    loadComponent: () =>
      import('./features/password-reset/forgot-password-page').then((m) => m.ForgotPasswordPage),
    title: 'Forgot password · Keystone',
  },
  {
    // REQ-SETUP-006: opened from the reset email.
    path: 'reset-password/:token',
    loadComponent: () =>
      import('./features/password-reset/reset-password-page').then((m) => m.ResetPasswordPage),
    title: 'Reset password · Keystone',
  },
  {
    // REQ-SETUP-005: opened from the invitation email, before anyone is signed in.
    path: 'invitation/:token',
    loadComponent: () =>
      import('./features/invitations/accept-invitation-page').then((m) => m.AcceptInvitationPage),
    title: 'Join · Keystone',
  },
  {
    path: '',
    component: Shell,
    canActivate: [signedInGuard],
    children: [
      {
        path: '',
        loadComponent: () => import('./features/home/home-page').then((m) => m.HomePage),
        title: 'Home · Keystone',
      },
      {
        path: 'team-setup/company',
        canActivate: [permissionGuard('settings.manage')],
        loadComponent: () =>
          import('./features/company/company-settings-page').then((m) => m.CompanySettingsPage),
        title: 'Company settings · Keystone',
      },
      {
        path: 'team-setup/teams',
        canActivate: [permissionGuard('organisation.manage')],
        loadComponent: () => import('./features/teams/teams-page').then((m) => m.TeamsPage),
        title: 'Teams · Keystone',
      },
      {
        path: 'team-setup/members',
        canActivate: [permissionGuard('members.view')],
        loadComponent: () => import('./features/members/members-page').then((m) => m.MembersPage),
        title: 'Members · Keystone',
      },
      {
        path: 'team-setup/members/:id',
        canActivate: [permissionGuard('members.view')],
        loadComponent: () => import('./features/members/member-page').then((m) => m.MemberPage),
        title: 'Member · Keystone',
      },
      {
        path: 'team-setup/roles',
        canActivate: [permissionGuard('roles.manage')],
        loadComponent: () => import('./features/roles/roles-page').then((m) => m.RolesPage),
        title: 'Roles · Keystone',
      },
      {
        path: 'team-setup/designations',
        canActivate: [permissionGuard('designations.manage')],
        loadComponent: () =>
          import('./features/designations/designations-page').then((m) => m.DesignationsPage),
        title: 'Designations · Keystone',
      },
      {
        path: 'plan/targets',
        canActivate: [permissionGuard('targets.view')],
        loadComponent: () => import('./features/plan/targets-page').then((m) => m.TargetsPage),
        title: 'Pod targets · Keystone',
      },
      {
        path: 'deals',
        canActivate: [permissionGuard('deals.view')],
        loadComponent: () => import('./features/deals/deals-page').then((m) => m.DealsPage),
        title: 'Deals · Keystone',
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
