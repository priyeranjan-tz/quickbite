import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, TestRequest, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { Observable } from 'rxjs';
import { ApiError } from '../app/core/api-error';
import { apiErrorInterceptor } from '../app/core/api-error.interceptor';

/** HttpClient wired like the real app (including the error interceptor) but answered by the test. */
export function httpTestProviders() {
  return [provideHttpClient(withInterceptors([apiErrorInterceptor])), provideHttpClientTesting()];
}

export function httpMock(): HttpTestingController {
  return TestBed.inject(HttpTestingController);
}

/** Answers a request the way ASP.NET's ProblemDetails does. */
export function flushProblem(request: TestRequest, status: number, body: Record<string, unknown> = {}): void {
  request.flush(body, { status, statusText: `HTTP ${status}` });
}

/** Subscribes and keeps the ApiError the interceptor produced. */
export function captureFailure(source: Observable<unknown>): { error: ApiError | null } {
  const holder: { error: ApiError | null } = { error: null };
  source.subscribe({ error: (e: unknown) => (holder.error = e as ApiError) });
  return holder;
}

export const API = 'http://localhost:5080/api';
