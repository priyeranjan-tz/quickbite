import { TestBed } from '@angular/core/testing';
import { dish } from '../../testing/fixtures';
import { CART_KEY, CartStore } from './cart.store';

describe('CartStore', () => {
  const spiceRoute = { id: 1, name: 'Spice Route' };
  const otherPlace = { id: 2, name: 'Dosa Corner' };

  function create(): CartStore {
    TestBed.resetTestingModule();
    return TestBed.inject(CartStore);
  }

  beforeEach(() => localStorage.clear());

  it('starts empty', () => {
    const cart = create();

    expect(cart.lines()).toEqual([]);
    expect(cart.count()).toBe(0);
    expect(cart.restaurantId()).toBeNull();
  });

  it('adds a dish, then raises its quantity when added again (FR-05)', () => {
    const cart = create();

    expect(cart.add(spiceRoute, dish(1))).toBe('added');
    expect(cart.add(spiceRoute, dish(1))).toBe('added');

    expect(cart.lines()).toEqual([{ dishId: 1, name: 'Dish 1', unitPrice: 100, quantity: 2 }]);
    expect(cart.restaurantId()).toBe(1);
    expect(cart.restaurantName()).toBe('Spice Route');
    expect(cart.count()).toBe(2);
  });

  it('stops at 10 portions of one dish (FR-05)', () => {
    const cart = create();
    for (let i = 0; i < 10; i++) cart.add(spiceRoute, dish(1));

    expect(cart.add(spiceRoute, dish(1))).toBe('limit-reached');
    expect(cart.lines()[0].quantity).toBe(10);
  });

  it('stops at 20 different dishes (FR-05)', () => {
    const cart = create();
    for (let id = 1; id <= 20; id++) expect(cart.add(spiceRoute, dish(id))).toBe('added');

    expect(cart.add(spiceRoute, dish(21))).toBe('limit-reached');
    expect(cart.lines().length).toBe(20);
  });

  it('asks before mixing restaurants, and leaves the cart alone until confirmed (FR-06)', () => {
    const cart = create();
    cart.add(spiceRoute, dish(1));

    expect(cart.add(otherPlace, dish(50, { restaurantId: 2 }))).toBe('needs-confirmation');
    expect(cart.restaurantId()).toBe(1);
    expect(cart.lines().length).toBe(1);

    cart.replaceWith(otherPlace, dish(50, { restaurantId: 2 }));
    expect(cart.restaurantId()).toBe(2);
    expect(cart.lines().map((l) => l.dishId)).toEqual([50]);
  });

  it('clamps a quantity to 1..10', () => {
    const cart = create();
    cart.add(spiceRoute, dish(1));

    cart.setQuantity(1, 99);
    expect(cart.lines()[0].quantity).toBe(10);
    cart.setQuantity(1, 0);
    expect(cart.lines()[0].quantity).toBe(1);
    cart.setQuantity(1, Number.NaN);
    expect(cart.lines()[0].quantity).toBe(1);
    cart.setQuantity(1, 3.9);
    expect(cart.lines()[0].quantity).toBe(3);
  });

  it('forgets the restaurant when the last dish is removed', () => {
    const cart = create();
    cart.add(spiceRoute, dish(1));

    cart.remove(1);

    expect(cart.lines()).toEqual([]);
    expect(cart.restaurantId()).toBeNull();
    expect(localStorage.getItem(CART_KEY)).toBeNull();
  });

  it('sums the subtotal in whole paise, so 3 x 0.10 is exactly 0.30 (FR-22)', () => {
    const cart = create();
    cart.add(spiceRoute, dish(1, { price: 0.1 }));
    cart.setQuantity(1, 3);
    cart.add(spiceRoute, dish(2, { price: 19.99 }));

    // 3 x 10 + 1999 paise
    expect(cart.subtotalPaise()).toBe(2029);
  });

  it('survives a reload (FR-07)', () => {
    const first = create();
    first.add(spiceRoute, dish(1, { price: 420 }));
    first.add(spiceRoute, dish(1, { price: 420 }));

    const reloaded = create();

    expect(reloaded.restaurantId()).toBe(1);
    expect(reloaded.lines()).toEqual([{ dishId: 1, name: 'Dish 1', unitPrice: 420, quantity: 2 }]);
  });

  it('ignores a corrupt or hand-edited stored cart instead of crashing', () => {
    for (const bad of ['not json', '{"lines":"nope"}', '{"restaurantId":1,"restaurantName":"x","lines":[{"dishId":1,"name":"a","unitPrice":1,"quantity":99}]}']) {
      localStorage.setItem(CART_KEY, bad);
      expect(create().lines()).toEqual([]);
    }
  });

  it('clear() empties the cart and the stored copy (FR-07)', () => {
    const cart = create();
    cart.add(spiceRoute, dish(1));

    cart.clear();

    expect(cart.count()).toBe(0);
    expect(localStorage.getItem(CART_KEY)).toBeNull();
  });
});
