import { TestBed } from '@angular/core/testing';
import { API, captureFailure, flushProblem, httpMock, httpTestProviders } from '../../testing/http-test';
import { OrderService } from './order.service';

describe('OrderService', () => {
  let service: OrderService;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: httpTestProviders() });
    service = TestBed.inject(OrderService);
  });
  afterEach(() => httpMock().verify());

  it('places an order with the customer, restaurant and lines (FR-11)', () => {
    let order: unknown;
    const body = { customerId: 2, restaurantId: 4, items: [{ dishId: 9, quantity: 2 }] };
    service.place(body).subscribe((o) => (order = o));

    const req = httpMock().expectOne(`${API}/orders`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(body);
    req.flush({ id: 11, total: 580, deliveryFee: 40 });
    expect(order).toMatchObject({ id: 11, total: 580 });
  });

  it('reports a closed restaurant (422) with the server wording and code (FR-12)', () => {
    const failure = captureFailure(service.place({ customerId: 2, restaurantId: 4, items: [{ dishId: 9, quantity: 1 }] }));

    flushProblem(httpMock().expectOne(`${API}/orders`), 422, {
      title: 'Business rule violated',
      detail: "Restaurant 'Cafe' is closed and cannot take new orders right now.",
      code: 'restaurant_closed',
    });

    expect(failure.error?.kind).toBe('business-rule');
    expect(failure.error?.code).toBe('restaurant_closed');
    expect(failure.error?.detail).toContain('is closed');
  });

  it('reports unorderable dishes (422) and names them (FR-12)', () => {
    const failure = captureFailure(service.place({ customerId: 2, restaurantId: 4, items: [{ dishId: 9, quantity: 1 }] }));

    flushProblem(httpMock().expectOne(`${API}/orders`), 422, {
      detail: "Some dishes cannot be ordered: 'Mango Lassi' (id 9) is currently unavailable.",
      code: 'dishes_not_orderable',
      problemDishes: [{ dishId: 9, name: 'Mango Lassi', reason: 'Unavailable' }],
    });

    expect(failure.error?.problemDishes[0]).toEqual({ dishId: 9, name: 'Mango Lassi', reason: 'Unavailable' });
  });

  it('reports a bad request (400) and an unknown customer (404) on place', () => {
    const bad = captureFailure(service.place({ customerId: 0, restaurantId: 4, items: [] }));
    flushProblem(httpMock().expectOne(`${API}/orders`), 400, { title: 'One or more validation errors occurred.' });
    expect(bad.error?.kind).toBe('validation');

    const missing = captureFailure(service.place({ customerId: 999, restaurantId: 4, items: [{ dishId: 1, quantity: 1 }] }));
    flushProblem(httpMock().expectOne(`${API}/orders`), 404, { title: 'Not found' });
    expect(missing.error?.kind).toBe('not-found');
  });

  it('gets one order, and reports 404 as not-found (FR-14)', () => {
    service.get(5).subscribe();
    httpMock().expectOne(`${API}/orders/5`).flush({ id: 5 });

    const failure = captureFailure(service.get(6));
    flushProblem(httpMock().expectOne(`${API}/orders/6`), 404, { title: 'Not found' });
    expect(failure.error?.kind).toBe('not-found');
  });

  it('reads history for a customer with status and paging in the query string (FR-13)', () => {
    service.history(2, { status: 'Cancelled', page: 2, pageSize: 10 }).subscribe();

    const req = httpMock().expectOne((r) => r.url === `${API}/customers/2/orders`);
    expect(req.request.params.get('status')).toBe('Cancelled');
    expect(req.request.params.get('page')).toBe('2');
    expect(req.request.params.get('pageSize')).toBe('10');
    req.flush({ items: [], page: 2, pageSize: 10, totalCount: 0, totalPages: 0 });
  });

  it('advances an order with PATCH and the target status (FR-20)', () => {
    service.advance(5, 'Preparing').subscribe();

    const req = httpMock().expectOne(`${API}/orders/5/status`);
    expect(req.request.method).toBe('PATCH');
    expect(req.request.body).toEqual({ status: 'Preparing' });
    req.flush({ id: 5, status: 'Preparing' });
  });

  it('reports an illegal transition (409) as a conflict (FR-20)', () => {
    const failure = captureFailure(service.advance(5, 'Delivered'));

    flushProblem(httpMock().expectOne(`${API}/orders/5/status`), 409, {
      detail: 'Order 5 is Placed; it can only move to Preparing, not Delivered.',
      code: 'invalid_status_transition',
    });

    expect(failure.error?.kind).toBe('conflict');
    expect(failure.error?.code).toBe('invalid_status_transition');
  });

  it('cancels with the reason in the body (FR-15)', () => {
    service.cancel(5, 'Changed my mind').subscribe();

    const req = httpMock().expectOne(`${API}/orders/5/cancel`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ reason: 'Changed my mind' });
    req.flush({ id: 5, status: 'Cancelled' });
  });

  it('reports a missing reason (400) on its own field and a late cancel (409) as a conflict', () => {
    const bad = captureFailure(service.cancel(5, ''));
    flushProblem(httpMock().expectOne(`${API}/orders/5/cancel`), 400, { errors: { Reason: ['The Reason field is required.'] } });
    expect(bad.error?.fieldError('reason')).toBe('The Reason field is required.');

    const late = captureFailure(service.cancel(5, 'x'));
    flushProblem(httpMock().expectOne(`${API}/orders/5/cancel`), 409, { detail: 'Order 5 cannot be cancelled because it is already Preparing.' });
    expect(late.error?.kind).toBe('conflict');
  });
});
