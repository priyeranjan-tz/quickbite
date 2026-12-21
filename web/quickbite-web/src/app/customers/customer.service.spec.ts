import { TestBed } from '@angular/core/testing';
import { API, captureFailure, flushProblem, httpMock, httpTestProviders } from '../../testing/http-test';
import { CustomerService } from './customer.service';

describe('CustomerService', () => {
  let service: CustomerService;
  const body = { fullName: 'Asha Rao', email: 'asha@example.com', phone: '9876543210' };

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: httpTestProviders() });
    service = TestBed.inject(CustomerService);
  });
  afterEach(() => httpMock().verify());

  it('signs up with POST and returns the customer (FR-08)', () => {
    let customer: unknown;
    service.signUp(body).subscribe((c) => (customer = c));

    const req = httpMock().expectOne(`${API}/customers`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(body);
    req.flush({ id: 7, ...body, joinedAt: '2026-12-21T00:00:00Z' });
    expect(customer).toMatchObject({ id: 7, email: 'asha@example.com' });
  });

  it('reports 400 with a field error per field', () => {
    const failure = captureFailure(service.signUp({ ...body, phone: '123' }));

    flushProblem(httpMock().expectOne(`${API}/customers`), 400, { errors: { Phone: ['Phone must be exactly 10 digits.'] } });

    expect(failure.error?.kind).toBe('validation');
    expect(failure.error?.fieldError('phone')).toBe('Phone must be exactly 10 digits.');
  });

  it('reports 409 duplicate_email as a conflict with its code', () => {
    const failure = captureFailure(service.signUp(body));

    flushProblem(httpMock().expectOne(`${API}/customers`), 409, {
      title: 'Conflict',
      detail: "A customer with email 'asha@example.com' already exists.",
      code: 'duplicate_email',
    });

    expect(failure.error?.kind).toBe('conflict');
    expect(failure.error?.code).toBe('duplicate_email');
  });

  it('gets an existing customer, and reports an unknown id as not-found (FR-09)', () => {
    const failure = captureFailure(service.get(404));

    flushProblem(httpMock().expectOne(`${API}/customers/404`), 404, { title: 'Not found' });

    expect(failure.error?.kind).toBe('not-found');
  });
});
