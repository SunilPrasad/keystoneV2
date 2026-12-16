import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import {
  ActivatedRouteSnapshot,
  Router,
  RouterStateSnapshot,
  UrlTree,
  provideRouter,
} from '@angular/router';

import { signedInGuard } from './guards';

describe('signedInGuard (REQ-PLAT-003)', () => {
  it('sends a visitor who is not signed in to the sign-in page', async () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    });
    const http = TestBed.inject(HttpTestingController);

    const result = TestBed.runInInjectionContext(() =>
      signedInGuard({} as ActivatedRouteSnapshot, {} as RouterStateSnapshot),
    ) as Promise<boolean | UrlTree>;
    http
      .expectOne('/api/auth/me')
      .flush({ detail: 'Sign in to continue.' }, { status: 401, statusText: 'Unauthorized' });

    const tree = await result;
    expect(TestBed.inject(Router).serializeUrl(tree as UrlTree)).toBe('/sign-in');
  });
});
