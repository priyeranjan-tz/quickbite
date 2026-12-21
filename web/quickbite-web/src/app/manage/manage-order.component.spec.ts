import { TestBed } from '@angular/core/testing';
import { order } from '../../testing/fixtures';
import { API, flushProblem, httpMock, httpTestProviders } from '../../testing/http-test';
import { OrderStatus } from '../orders/order.models';
import { ManageOrderComponent } from './manage-order.component';

describe('ManageOrderComponent', () => {
  beforeEach(() => TestBed.configureTestingModule({ providers: httpTestProviders() }));
  afterEach(() => httpMock().verify());

  async function find(id: number, loaded?: ReturnType<typeof order>) {
    const fixture = TestBed.createComponent(ManageOrderComponent);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    const input = el.querySelector<HTMLInputElement>('input[type="number"]')!;
    input.value = String(id);
    input.dispatchEvent(new Event('input'));
    el.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    fixture.detectChanges(); // starts the lookup; whenStable() would wait for the open request
    if (loaded) {
      httpMock().expectOne(`${API}/orders/${id}`).flush(loaded);
      await fixture.whenStable();
    }
    const advance = () => Array.from(el.querySelectorAll<HTMLButtonElement>('button')).find((b) => /mark as/i.test(b.textContent ?? ''));
    return { fixture, el, advance };
  }

  it.each([
    ['Placed', 'Preparing'],
    ['Preparing', 'Out for delivery'],
    ['OutForDelivery', 'Delivered'],
  ] as [OrderStatus, string][])('offers only the next step for a %s order (FR-20)', async (status, label) => {
    const { advance } = await find(5, order({ status }));

    expect(advance()!.textContent).toContain(`Mark as ${label}`);
  });

  it.each(['Delivered', 'Cancelled'] as OrderStatus[])('offers no action for a %s order (FR-20)', async (status) => {
    const { el, advance } = await find(5, order({ status }));

    expect(advance()).toBeUndefined();
    expect(el.textContent).toContain('can no longer change');
  });

  it('moves the order one step and shows the new status (FR-20)', async () => {
    const { fixture, el, advance } = await find(5, order({ status: 'Placed' }));

    advance()!.click();
    const req = httpMock().expectOne(`${API}/orders/5/status`);
    expect(req.request.body).toEqual({ status: 'Preparing' });
    req.flush(order({ status: 'Preparing' }));
    await fixture.whenStable();

    expect(el.querySelector('.badge')!.textContent).toContain('Preparing');
    expect(advance()!.textContent).toContain('Out for delivery');
  });

  it('shows a conflict and refreshes the order when someone else moved it first (FR-20)', async () => {
    const { fixture, el, advance } = await find(5, order({ status: 'Placed' }));

    advance()!.click();
    flushProblem(httpMock().expectOne(`${API}/orders/5/status`), 409, {
      title: 'Conflict',
      detail: 'The order was changed by someone else. Reload it and try again.',
      code: 'concurrent_update',
    });
    fixture.detectChanges(); // the 409 triggers a reload; let it start
    httpMock().expectOne(`${API}/orders/5`).flush(order({ status: 'Preparing' }));
    await fixture.whenStable();

    expect(el.textContent).toContain('changed by someone else');
    expect(advance()!.textContent).toContain('Out for delivery');
  });

  it('says so when there is no such order', async () => {
    const { fixture, el } = await find(999);

    flushProblem(httpMock().expectOne(`${API}/orders/999`), 404, { title: 'Not found' });
    await fixture.whenStable();

    expect(el.textContent).toContain('No order with that number.');
  });

  it('does not look anything up for an empty number', async () => {
    const fixture = TestBed.createComponent(ManageOrderComponent);
    await fixture.whenStable();

    (fixture.nativeElement as HTMLElement).querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    await fixture.whenStable();

    httpMock().expectNone((r) => r.url.startsWith(`${API}/orders`));
  });
});
