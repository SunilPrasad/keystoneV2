import { HttpErrorResponse, HttpInterceptorFn } from '@angular/common/http';
import { inject } from '@angular/core';
import { Router } from '@angular/router';
import { catchError, throwError } from 'rxjs';

import { Session } from './session';

/** When the session has ended (401), send the member to sign-in. Sign-in's own 401 means a wrong password instead. */
export const signedOutInterceptor: HttpInterceptorFn = (request, next) => {
  const session = inject(Session);
  const router = inject(Router);
  return next(request).pipe(
    catchError((error: unknown) => {
      const isSessionCheck = request.url.startsWith('/api/auth/');
      if (error instanceof HttpErrorResponse && error.status === 401 && !isSessionCheck) {
        session.clear();
        void router.navigate(['/sign-in']);
      }

      return throwError(() => error);
    }),
  );
};
