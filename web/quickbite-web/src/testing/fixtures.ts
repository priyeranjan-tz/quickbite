import { Customer } from '../app/customers/customer.models';
import { Dish } from '../app/menu/menu.models';
import { Order } from '../app/orders/order.models';

export function dish(id: number, overrides: Partial<Dish> = {}): Dish {
  return {
    id,
    restaurantId: 1,
    name: `Dish ${id}`,
    description: null,
    price: 100,
    category: 'MainCourse',
    isAvailable: true,
    isVegetarian: false,
    ...overrides,
  };
}

export const CUSTOMER: Customer = {
  id: 7,
  fullName: 'Asha Rao',
  email: 'asha@example.com',
  phone: '9876543210',
  joinedAt: '2026-12-01T00:00:00+00:00',
};

export function order(overrides: Partial<Order> = {}): Order {
  return {
    id: 5,
    status: 'Placed',
    restaurantId: 1,
    restaurantName: 'Spice Route',
    customerId: 7,
    customerName: 'Asha Rao',
    placedAt: '2026-12-21T10:00:00+00:00',
    statusChangedAt: '2026-12-21T10:00:00+00:00',
    items: [{ dishId: 1, dishName: 'Butter Chicken', unitPrice: 420, quantity: 2, lineTotal: 840 }],
    subtotal: 840,
    deliveryFee: 0,
    total: 840,
    cancellationReason: null,
    cancelledAt: null,
    ...overrides,
  };
}
