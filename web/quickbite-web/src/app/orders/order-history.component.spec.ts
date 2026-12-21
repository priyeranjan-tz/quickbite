import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { CUSTOMER } from '../../testing/fixtures';
import { API, httpMock, httpTestProviders } from '../../testing/http-test';
import { SessionStore } from '../customers/session.store';
import { OrderHistoryComponent } from './order-history.component';
import { OrderSummary } from './order.models';

describe('OrderHistoryComponent', () => {
  const historyUrl = (req: { url: string }) => req.url === `${API}/customers/7/orders`;
  const summary = (id: number, status: OrderSummary['status'], total: number): OrderSummary => ({
    id, restaurantName: 'Spice Route', dishCount: 2, total, status, placedAt: '2026-12-21T10:00:00+00:00',
  });
  const page = (items: OrderSummary[]) => ({ items, page: 1, pageSize: 10, totalCount: items.length, totalPages: 1 });

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({ providers: [...httpTestProviders(), provideRouter([])] });
    TestBed.inject(SessionStore).signIn(CUSTOMER);
  });
  afterEach(() => httpMock().verify());

  function create(inputs: Record<string, string> = {}) {
    const fixture = TestBed.createComponent(OrderHistoryComponent);
    for (const [name, value] of Object.entries(inputs)) fixture.componentRef.setInput(name, value);
    fixture.detectChanges();
    return fixture;
  }

  it("lists the signed-in customer's orders with status, total and a link (FR-13)", async () => {
    const fixture = create();
    httpMock().expectOne(historyUrl).flush(page([summary(12, 'Placed', 580), summary(11, 'Cancelled', 300)]));
    await fixture.whenStable();

    const el = fixture.nativeElement as HTMLElement;
    expect(el.querySelectorAll('tbody tr').length).toBe(2);
    expect(el.textContent).toContain('#12');
    expect(el.textContent).toContain('₹580.00');
    expect(el.querySelectorAll('.status-Cancelled').length).toBe(1);
    expect(el.querySelector('a[href="/orders/12"]')).not.toBeNull();
  });

  it('filters by status from the URL and ignores an unknown status (FR-13)', async () => {
    const fixture = create({ status: 'Cancelled', page: '3' });
    const req = httpMock().expectOne(historyUrl);
    expect(req.request.params.get('status')).toBe('Cancelled');
    expect(req.request.params.get('page')).toBe('3');
    req.flush(page([]));
    await fixture.whenStable();

    const other = create({ status: 'Bogus' });
    const second = httpMock().expectOne(historyUrl);
    expect(second.request.params.has('status')).toBe(false);
    second.flush(page([]));
    await other.whenStable();
  });

  it('points a customer with no orders to the restaurants', async () => {
    const fixture = create();
    httpMock().expectOne(historyUrl).flush(page([]));
    await fixture.whenStable();

    const el = fixture.nativeElement as HTMLElement;
    expect(el.textContent).toContain('No orders yet.');
    expect(el.querySelector('a[href="/restaurants"]')).not.toBeNull();
  });

  it('says which orders are missing when a filter matches none, and offers all orders', async () => {
    const fixture = create({ status: 'Cancelled' });
    httpMock().expectOne(historyUrl).flush(page([]));
    await fixture.whenStable();

    const el = fixture.nativeElement as HTMLElement;
    expect(el.textContent).toContain('You have no cancelled orders.');
    expect(el.textContent).not.toContain('No orders yet.');
    expect(el.querySelector('section.empty button')?.textContent).toContain('Show all orders');
  });

  it('asks for nothing when nobody is signed in (the guard is the front door; this is the safety net)', async () => {
    TestBed.inject(SessionStore).signOut();
    const fixture = create();
    await fixture.whenStable();

    httpMock().expectNone((r) => r.url.includes('/orders'));
  });
});
