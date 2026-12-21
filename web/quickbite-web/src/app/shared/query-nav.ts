import { Router } from '@angular/router';

/** Merges the given query params into the current URL. A null value removes the param; the page resets to 1 unless set. */
export function updateQuery(router: Router, params: Record<string, string | number | boolean | null>): Promise<boolean> {
  const next: Record<string, string | number | boolean | null> = { page: null, ...params };
  return router.navigate([], { queryParams: next, queryParamsHandling: 'merge' });
}

/** Route and query params arrive as optional strings; this reads a page number safely. */
export function toPage(value: string | undefined): number {
  const n = Number(value);
  return Number.isInteger(n) && n >= 1 ? n : 1;
}

/** Only same-site paths may be used as a return address (stops open redirects). */
export function safeReturnUrl(value: string | undefined, fallback: string): string {
  return value && value.startsWith('/') && !value.startsWith('//') ? value : fallback;
}
