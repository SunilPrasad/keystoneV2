import { HttpErrorResponse } from '@angular/common/http';

/** The plain-words message the API puts in a problem response's "detail", or a general one. */
export function problemMessage(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    const detail = (error.error as { detail?: unknown } | null)?.detail;
    if (typeof detail === 'string' && detail.length > 0) {
      return detail;
    }

    if (error.status === 0) {
      return "Can't reach Keystone. Check your connection and try again.";
    }

    if (error.status === 403) {
      return "You don't have access to this.";
    }
  }

  return 'Something went wrong. Try again.';
}
