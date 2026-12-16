import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { Session } from './session';

describe('Session (REQ-PLAT-003)', () => {
  let session: Session;
  let http: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    session = TestBed.inject(Session);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('fetches fresh anti-forgery tokens before signing in, then loads the member', async () => {
    const signingIn = session.signIn('asha@example.com', 'correct-horse-battery');

    http.expectOne('/api/auth/antiforgery').flush(null);
    await Promise.resolve();
    const post = http.expectOne('/api/auth/sign-in');
    expect(post.request.method).toBe('POST');
    expect(post.request.body).toEqual({
      email: 'asha@example.com',
      password: 'correct-horse-battery',
    });
    post.flush(null);
    await Promise.resolve();
    http.expectOne('/api/auth/me').flush({
      memberId: 'm1',
      name: 'Asha',
      email: 'asha@example.com',
      permissions: { 'settings.manage': 'Company' },
    });
    await signingIn;

    expect(session.signedIn()).toBe(true);
    expect(session.can('settings.manage')).toBe(true);
    expect(session.can('salaries.view')).toBe(false);
  });

  it('is signed out when the session is not valid', async () => {
    const loading = session.load();
    http
      .expectOne('/api/auth/me')
      .flush({ detail: 'Sign in to continue.' }, { status: 401, statusText: 'Unauthorized' });

    expect(await loading).toBe(false);
    expect(session.signedIn()).toBe(false);
  });
});
