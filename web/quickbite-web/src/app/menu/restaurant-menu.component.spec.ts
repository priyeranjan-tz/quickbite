import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { dish } from '../../testing/fixtures';
import { API, flushProblem, httpMock, httpTestProviders } from '../../testing/http-test';
import { CartStore } from '../orders/cart.store';
import { Restaurant } from '../restaurants/restaurant.models';
import { Dish } from './menu.models';
import { RestaurantMenuComponent } from './restaurant-menu.component';

describe('RestaurantMenuComponent', () => {
  const restaurant = (isOpen = true): Restaurant => ({
    id: 1, name: 'Spice Route', city: 'Bengaluru', isOpen, joinedAt: '2026-01-01T00:00:00Z', availableDishCount: 2,
  });

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({ providers: [...httpTestProviders(), provideRouter([])] });
  });
  afterEach(() => httpMock().verify());

  async function render(dishes: Dish[], isOpen = true) {
    const fixture = TestBed.createComponent(RestaurantMenuComponent);
    fixture.componentRef.setInput('id', '1');
    fixture.detectChanges(); // starts both requests; whenStable() would wait for them forever
    httpMock().expectOne(`${API}/restaurants/1`).flush(restaurant(isOpen));
    httpMock().expectOne((r) => r.url === `${API}/restaurants/1/dishes`).flush({
      items: dishes, page: 1, pageSize: 12, totalCount: dishes.length, totalPages: 1,
    });
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    const addButtons = () => Array.from(el.querySelectorAll<HTMLButtonElement>('.dish .btn-primary'));
    return { fixture, el, addButtons };
  }

  it('marks vegetarian dishes and unavailable dishes (FR-04)', async () => {
    const { el } = await render([
      dish(1, { name: 'Dal Makhani', isVegetarian: true }),
      dish(2, { name: 'Mango Lassi', isAvailable: false }),
      dish(3, { name: 'Butter Chicken' }),
    ]);

    expect(el.querySelectorAll('.badge-veg').length).toBe(1);
    expect(el.textContent).toContain('Unavailable');
  });

  it('does not let an unavailable dish be added (FR-04)', async () => {
    const { addButtons } = await render([dish(1), dish(2, { isAvailable: false })]);

    expect(addButtons()[0].disabled).toBe(false);
    expect(addButtons()[1].disabled).toBe(true);
  });

  it('does not let anything be added from a closed restaurant, and says why (FR-02)', async () => {
    const { el, addButtons } = await render([dish(1), dish(2)], false);

    expect(addButtons().every((b) => b.disabled)).toBe(true);
    expect(el.textContent).toContain('This restaurant is closed');
  });

  it('adds a dish to the cart (FR-05)', async () => {
    const { fixture, addButtons } = await render([dish(1, { name: 'Dal Makhani', price: 320 })]);

    addButtons()[0].click();
    await fixture.whenStable();

    const cart = TestBed.inject(CartStore);
    expect(cart.lines()).toEqual([{ dishId: 1, name: 'Dal Makhani', unitPrice: 320, quantity: 1 }]);
    expect(cart.restaurantName()).toBe('Spice Route');
  });

  it('asks before replacing a cart from another restaurant, and keeps it if declined (FR-06)', async () => {
    const cart = TestBed.inject(CartStore);
    cart.add({ id: 2, name: 'Dosa Corner' }, dish(50, { restaurantId: 2, name: 'Masala Dosa' }));
    const { fixture, el, addButtons } = await render([dish(1, { name: 'Dal Makhani' })]);

    addButtons()[0].click();
    await fixture.whenStable();

    expect(el.textContent).toContain('Start a new cart');
    expect(cart.restaurantId()).toBe(2); // not replaced yet

    Array.from(el.querySelectorAll<HTMLButtonElement>('button')).find((b) => /keep my cart/i.test(b.textContent ?? ''))!.click();
    await fixture.whenStable();
    expect(cart.restaurantId()).toBe(2);

    addButtons()[0].click();
    await fixture.whenStable();
    Array.from(el.querySelectorAll<HTMLButtonElement>('button')).find((b) => /start new cart/i.test(b.textContent ?? ''))!.click();
    await fixture.whenStable();
    expect(cart.restaurantId()).toBe(1);
    expect(cart.lines().map((l) => l.dishId)).toEqual([1]);
  });

  it('shows a not-found state for an unknown restaurant (FR-21)', async () => {
    const fixture = TestBed.createComponent(RestaurantMenuComponent);
    fixture.componentRef.setInput('id', '99');
    fixture.detectChanges();

    flushProblem(httpMock().expectOne(`${API}/restaurants/99`), 404, { title: 'Not found' });
    flushProblem(httpMock().expectOne((r) => r.url === `${API}/restaurants/99/dishes`), 404, { title: 'Not found' });
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Restaurant not found');
  });
});
