import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { CUSTOMER, dish, order } from '../../testing/fixtures';
import { API, flushProblem, httpMock, httpTestProviders } from '../../testing/http-test';
import { SessionStore } from '../customers/session.store';
import { CartComponent } from './cart.component';
import { CartStore } from './cart.store';

describe('CartComponent', () => {
  const spiceRoute = { id: 1, name: 'Spice Route' };

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({ providers: [...httpTestProviders(), provideRouter([])] });
  });
  afterEach(() => httpMock().verify());

  async function render(opts: { signedIn: boolean; fill?: boolean } = { signedIn: true }) {
    if (opts.signedIn) TestBed.inject(SessionStore).signIn(CUSTOMER);
    const cart = TestBed.inject(CartStore);
    if (opts.fill !== false) {
      cart.add(spiceRoute, dish(1, { name: 'Butter Chicken', price: 420 }));
      cart.add(spiceRoute, dish(1, { name: 'Butter Chicken', price: 420 }));
      cart.add(spiceRoute, dish(2, { name: 'Dal Makhani', price: 0.1 }));
    }
    const fixture = TestBed.createComponent(CartComponent);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    const checkout = () => Array.from(el.querySelectorAll<HTMLButtonElement>('button')).find((b) => /place order|sign up to place|placing/i.test(b.textContent ?? ''))!;
    return { fixture, el, cart, checkout, router: TestBed.inject(Router) };
  }

  it('shows an empty state with a way to start ordering', async () => {
    const { el } = await render({ signedIn: false, fill: false });

    expect(el.textContent).toContain('Your cart is empty');
  });

  it('shows only a subtotal, never a fee or total of its own (FR-22)', async () => {
    const { el } = await render();

    expect(el.textContent).toContain('₹840.10');
    expect(el.textContent).toContain('Subtotal');
    expect(el.textContent).not.toContain('Delivery fee:');
    expect(el.textContent).toContain('calculated when you place the order');
  });

  it('sends a visitor to sign up and back to the cart (FR-10)', async () => {
    const { checkout, router } = await render({ signedIn: false });
    const navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);

    expect(checkout().textContent).toContain('Sign up to place order');
    checkout().click();

    expect(navigate).toHaveBeenCalledWith(['/signup'], { queryParams: { returnUrl: '/cart' } });
    httpMock().expectNone(`${API}/orders`);
  });

  it('places the order, clears the cart and opens the order (FR-11, FR-07)', async () => {
    const { fixture, checkout, cart, router } = await render();
    const navigate = vi.spyOn(router, 'navigate').mockResolvedValue(true);

    checkout().click();

    const req = httpMock().expectOne(`${API}/orders`);
    expect(req.request.body).toEqual({
      customerId: 7,
      restaurantId: 1,
      items: [
        { dishId: 1, quantity: 2 },
        { dishId: 2, quantity: 1 },
      ],
    });
    req.flush(order({ id: 42 }));
    await fixture.whenStable();

    expect(cart.count()).toBe(0);
    expect(navigate).toHaveBeenCalledWith(['/orders', 42]);
  });

  it('disables the button while the request is out, so a double click sends one order (FR-23)', async () => {
    const { fixture, checkout } = await render();

    checkout().click();
    fixture.detectChanges(); // the request is still open, so whenStable() would never resolve
    expect(checkout().disabled).toBe(true);
    checkout().click();

    expect(httpMock().match(`${API}/orders`).length).toBe(1);
  });

  it('keeps the cart and names the problem dishes when the server refuses (FR-12)', async () => {
    const { fixture, el, checkout, cart } = await render();

    checkout().click();
    flushProblem(httpMock().expectOne(`${API}/orders`), 422, {
      title: 'Business rule violated',
      detail: "Some dishes cannot be ordered: 'Dal Makhani' (id 2) is currently unavailable.",
      code: 'dishes_not_orderable',
      problemDishes: [{ dishId: 2, name: 'Dal Makhani', reason: 'Unavailable' }],
    });
    await fixture.whenStable();

    expect(cart.count()).toBe(3);
    expect(el.textContent).toContain('Dal Makhani is currently unavailable.');
    expect(checkout().disabled).toBe(false);
  });

  it('keeps the cart and offers a retry when the server is unreachable (FR-21)', async () => {
    const { fixture, el, checkout, cart } = await render();

    checkout().click();
    httpMock().expectOne(`${API}/orders`).error(new ProgressEvent('error'));
    await fixture.whenStable();

    expect(cart.count()).toBe(3);
    expect(el.textContent).toContain('Cannot reach the server');
    expect(Array.from(el.querySelectorAll('button')).some((b) => b.textContent?.includes('Try again'))).toBe(true);
  });
});
