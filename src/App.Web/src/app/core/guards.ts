import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';

import { Session } from './session';

/** Pages inside the app need a signed-in member; otherwise go to sign-in. */
export const signedInGuard: CanActivateFn = async () => {
  // inject() only works before the first await, so take everything needed up front.
  const session = inject(Session);
  const router = inject(Router);
  if (session.signedIn() || (await session.load())) {
    return true;
  }

  return router.createUrlTree(['/sign-in']);
};

/** Hides a page the member's security groups don't allow. Only for a clean experience: the API still refuses. */
export function permissionGuard(permission: string): CanActivateFn {
  return () => inject(Session).can(permission) || inject(Router).createUrlTree(['/']);
}
