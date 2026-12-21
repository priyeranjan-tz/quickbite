import { HttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { ApiError } from './api-error';
import { API, captureFailure, flushProblem, httpMock, httpTestProviders } from '../../testing/http-test';

/** FR-21: every failure the API can produce becomes one ApiError of the right kind. */
describe('apiErrorInterceptor', () => {
  beforeEach(() => TestBed.configureTestingModule({ providers: httpTestProviders() }));
  afterEach(() => httpMock().verify());

  function failWith(status: number, body: Record<string, unknown> = {}): ApiError {
    const holder = captureFailure(TestBed.inject(HttpClient).get(`${API}/anything`));
    flushProblem(httpMock().expectOne(`${API}/anything`), status, body);
    return holder.error as ApiError;
  }

  it('maps 400 to validation and keeps the field errors', () => {
    const e = failWith(400, {
      title: 'One or more validation errors occurred.',
      errors: { Email: ['Enter a valid email.'], FullName: ['Required.'] },
    });

    expect(e).toBeInstanceOf(ApiError);
    expect(e.kind).toBe('validation');
    expect(e.status).toBe(400);
    expect(e.fieldError('email')).toBe('Enter a valid email.'); // the API says "Email", the form says "email"
    expect(e.fieldError('fullName')).toBe('Required.');
    expect(e.fieldError('phone')).toBeNull();
    expect(e.detail).toBe('Please correct the highlighted fields.');
  });

  it('maps 404 to not-found using the server detail', () => {
    const e = failWith(404, { title: 'Not found', detail: "Order with id '9' was not found.", code: 'not_found' });

    expect(e.kind).toBe('not-found');
    expect(e.detail).toBe("Order with id '9' was not found.");
    expect(e.code).toBe('not_found');
  });

  it('maps 409 to conflict and keeps the machine-readable code', () => {
    const e = failWith(409, { title: 'Conflict', detail: 'A customer with that email already exists.', code: 'duplicate_email' });

    expect(e.kind).toBe('conflict');
    expect(e.code).toBe('duplicate_email');
  });

  it('maps 422 to business-rule and keeps the problem dishes', () => {
    const e = failWith(422, {
      title: 'Business rule violated',
      detail: 'Some dishes cannot be ordered: …',
      code: 'dishes_not_orderable',
      problemDishes: [{ dishId: 7, name: 'Mango Lassi', reason: 'Unavailable' }],
    });

    expect(e.kind).toBe('business-rule');
    expect(e.problemDishes).toEqual([{ dishId: 7, name: 'Mango Lassi', reason: 'Unavailable' }]);
  });

  it('maps 500 to server with a safe fallback message when the body is empty', () => {
    const e = failWith(500);

    expect(e.kind).toBe('server');
    expect(e.detail).toContain('Something went wrong');
  });

  it('maps an unreachable server (status 0) to network', () => {
    const holder = captureFailure(TestBed.inject(HttpClient).get(`${API}/anything`));
    httpMock().expectOne(`${API}/anything`).error(new ProgressEvent('error'));

    expect(holder.error?.kind).toBe('network');
    expect(holder.error?.status).toBe(0);
  });

  it('lets successful responses through untouched', () => {
    let result: unknown;
    TestBed.inject(HttpClient).get(`${API}/anything`).subscribe((v) => (result = v));
    httpMock().expectOne(`${API}/anything`).flush({ ok: true });

    expect(result).toEqual({ ok: true });
  });
});
