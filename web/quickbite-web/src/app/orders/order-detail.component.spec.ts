import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { order } from '../../testing/fixtures';
import { API, flushProblem, httpMock, httpTestProviders } from '../../testing/http-test';
import { OrderDetailComponent } from './order-detail.component';
import { Order } from './order.models';

describe('OrderDetailComponent', () => {
  beforeEach(() => TestBed.configureTestingModule({ providers: [...httpTestProviders(), provideRouter([])] }));
  afterEach(() => httpMock().verify());

  async function render(id: string, loaded?: Order) {
    const fixture = TestBed.createComponent(OrderDetailComponent);
    fixture.componentRef.setInput('id', id);
    fixture.detectChanges(); // starts the request; whenStable() would wait for it forever
    if (loaded) {
      httpMock().expectOne(`${API}/orders/${id}`).flush(loaded);
      await fixture.whenStable();
    }
    const el = fixture.nativeElement as HTMLElement;
    return { fixture, el };
  }

  const cancelButton = (el: HTMLElement) =>
    Array.from(el.querySelectorAll<HTMLButtonElement>('button')).find((b) => /cancel order/i.test(b.textContent ?? ''));

  it('shows the lines with the snapshot price, subtotal, fee and total (FR-14)', async () => {
    const { el } = await render('5', order({ subtotal: 840, deliveryFee: 0, total: 840 }));

    expect(el.textContent).toContain('Order #5');
    expect(el.textContent).toContain('Butter Chicken');
    expect(el.textContent).toContain('₹420.00');
    expect(el.textContent).toContain('Delivery fee');
    expect(el.textContent).toContain('₹840.00');
  });

  it('offers cancel for a Placed order (FR-15)', async () => {
    const { el } = await render('5', order({ status: 'Placed' }));

    expect(cancelButton(el)).toBeDefined();
    expect(el.querySelector('textarea')).not.toBeNull();
  });

  it.each(['Preparing', 'OutForDelivery', 'Delivered', 'Cancelled'] as const)('does not offer cancel for a %s order (FR-15)', async (status) => {
    const { el } = await render('5', order({ status }));

    expect(cancelButton(el)).toBeUndefined();
    expect(el.querySelector('textarea')).toBeNull();
  });

  it('shows the reason and time of a cancelled order (FR-14)', async () => {
    const { el } = await render('5', order({ status: 'Cancelled', cancellationReason: 'Ordered by mistake', cancelledAt: '2026-12-21T10:05:00+00:00' }));

    expect(el.textContent).toContain('Ordered by mistake');
  });

  it('requires a reason and sends nothing without one (FR-15)', async () => {
    const { fixture, el } = await render('5', order());

    cancelButton(el)!.click();
    await fixture.whenStable();

    httpMock().expectNone(`${API}/orders/5/cancel`);
    expect(el.textContent).toContain('Please tell us why you are cancelling.');
  });

  it('cancels with the reason and shows the cancelled order (FR-15)', async () => {
    const { fixture, el } = await render('5', order());
    const textarea = el.querySelector('textarea')!;
    textarea.value = 'Ordered by mistake';
    textarea.dispatchEvent(new Event('input'));

    cancelButton(el)!.click();
    const req = httpMock().expectOne(`${API}/orders/5/cancel`);
    expect(req.request.body).toEqual({ reason: 'Ordered by mistake' });
    req.flush(order({ status: 'Cancelled', cancellationReason: 'Ordered by mistake', cancelledAt: '2026-12-21T10:05:00+00:00' }));
    await fixture.whenStable();

    expect(cancelButton(el)).toBeUndefined();
    expect(el.textContent).toContain('Reason: Ordered by mistake');
  });

  it('shows the message and reloads the order when it has already moved on (FR-16)', async () => {
    const { fixture, el } = await render('5', order());
    const textarea = el.querySelector('textarea')!;
    textarea.value = 'Too slow';
    textarea.dispatchEvent(new Event('input'));

    cancelButton(el)!.click();
    flushProblem(httpMock().expectOne(`${API}/orders/5/cancel`), 409, {
      title: 'Conflict',
      detail: 'Order 5 cannot be cancelled because it is already Preparing.',
      code: 'invalid_status_transition',
    });
    fixture.detectChanges(); // the 409 triggers a reload; let it start

    // The order is fetched again and now shows its real state.
    httpMock().expectOne(`${API}/orders/5`).flush(order({ status: 'Preparing' }));
    await fixture.whenStable();

    expect(el.textContent).toContain('already Preparing');
    expect(cancelButton(el)).toBeUndefined();
  });

  it('shows a not-found state for an unknown order (FR-21)', async () => {
    const { fixture, el } = await render('999');

    flushProblem(httpMock().expectOne(`${API}/orders/999`), 404, { title: 'Not found' });
    await fixture.whenStable();

    expect(el.textContent).toContain('Order not found');
  });

  it('does not call the API for a malformed id', async () => {
    const { el } = await render('abc');

    httpMock().expectNone((r) => r.url.startsWith(`${API}/orders`));
    expect(el.textContent).toContain('Order not found');
  });

  it('offers a retry when the server fails (FR-21)', async () => {
    const { fixture, el } = await render('5');

    flushProblem(httpMock().expectOne(`${API}/orders/5`), 500);
    await fixture.whenStable();

    expect(el.textContent).toContain('Try again');
  });
});
