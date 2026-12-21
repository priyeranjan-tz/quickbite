import { Injectable, computed, signal } from '@angular/core';
import { readJson, removeKey, writeJson } from '../core/storage';
import { Dish } from '../menu/menu.models';
import { MAX_DISHES_PER_ORDER, MAX_QUANTITY } from './order.models';

export const CART_KEY = 'quickbite.cart';

export interface CartLine {
  dishId: number;
  name: string;
  unitPrice: number;
  quantity: number;
}

interface CartState {
  restaurantId: number | null;
  restaurantName: string | null;
  lines: CartLine[];
}

const EMPTY: CartState = { restaurantId: null, restaurantName: null, lines: [] };

function isCartLine(value: unknown): value is CartLine {
  if (value === null || typeof value !== 'object') return false;
  const l = value as Record<string, unknown>;
  return (
    typeof l['dishId'] === 'number' &&
    typeof l['name'] === 'string' &&
    typeof l['unitPrice'] === 'number' &&
    typeof l['quantity'] === 'number' &&
    Number.isInteger(l['quantity']) &&
    l['quantity'] >= 1 &&
    l['quantity'] <= MAX_QUANTITY
  );
}

function isCartState(value: unknown): value is CartState {
  if (value === null || typeof value !== 'object') return false;
  const s = value as Record<string, unknown>;
  return (
    (s['restaurantId'] === null || typeof s['restaurantId'] === 'number') &&
    (s['restaurantName'] === null || typeof s['restaurantName'] === 'string') &&
    Array.isArray(s['lines']) &&
    s['lines'].every(isCartLine) &&
    s['lines'].length <= MAX_DISHES_PER_ORDER
  );
}

export type AddResult = 'added' | 'needs-confirmation' | 'limit-reached';

/**
 * The shopping cart: one restaurant at a time (FR-05), kept in localStorage (FR-07).
 * It shows a subtotal only - fee and total are the API's to compute (FR-22, DR-005).
 */
@Injectable({ providedIn: 'root' })
export class CartStore {
  private readonly state = signal<CartState>(readJson(CART_KEY, isCartState) ?? EMPTY);

  readonly restaurantId = computed(() => this.state().restaurantId);
  readonly restaurantName = computed(() => this.state().restaurantName);
  readonly lines = computed(() => this.state().lines);
  /** Total number of portions, for the badge in the header. */
  readonly count = computed(() => this.state().lines.reduce((sum, l) => sum + l.quantity, 0));
  /** Integer paise, so 3 x 0.10 is exactly 0.30 and never 0.30000000000000004. */
  readonly subtotalPaise = computed(() =>
    this.state().lines.reduce((sum, l) => sum + Math.round(l.unitPrice * 100) * l.quantity, 0),
  );

  add(restaurant: { id: number; name: string }, dish: Dish): AddResult {
    const current = this.state();
    if (current.lines.length > 0 && current.restaurantId !== restaurant.id) return 'needs-confirmation';

    const existing = current.lines.find((l) => l.dishId === dish.id);
    if (existing) {
      if (existing.quantity >= MAX_QUANTITY) return 'limit-reached';
      this.commit({
        ...current,
        lines: current.lines.map((l) => (l.dishId === dish.id ? { ...l, quantity: l.quantity + 1 } : l)),
      });
      return 'added';
    }

    if (current.lines.length >= MAX_DISHES_PER_ORDER) return 'limit-reached';
    this.commit({
      restaurantId: restaurant.id,
      restaurantName: restaurant.name,
      lines: [...current.lines, { dishId: dish.id, name: dish.name, unitPrice: dish.price, quantity: 1 }],
    });
    return 'added';
  }

  /** FR-06: the user confirmed, so the cart now belongs to the new restaurant. */
  replaceWith(restaurant: { id: number; name: string }, dish: Dish): void {
    this.commit({
      restaurantId: restaurant.id,
      restaurantName: restaurant.name,
      lines: [{ dishId: dish.id, name: dish.name, unitPrice: dish.price, quantity: 1 }],
    });
  }

  setQuantity(dishId: number, quantity: number): void {
    const clamped = Math.min(MAX_QUANTITY, Math.max(1, Math.trunc(Number.isFinite(quantity) ? quantity : 1)));
    const current = this.state();
    this.commit({
      ...current,
      lines: current.lines.map((l) => (l.dishId === dishId ? { ...l, quantity: clamped } : l)),
    });
  }

  remove(dishId: number): void {
    const lines = this.state().lines.filter((l) => l.dishId !== dishId);
    this.commit(lines.length === 0 ? EMPTY : { ...this.state(), lines });
  }

  clear(): void {
    this.state.set(EMPTY);
    removeKey(CART_KEY);
  }

  private commit(next: CartState): void {
    this.state.set(next);
    if (next.lines.length === 0) removeKey(CART_KEY);
    else writeJson(CART_KEY, next);
  }
}
