export type OrderStatus = 'Placed' | 'Preparing' | 'OutForDelivery' | 'Delivered' | 'Cancelled';

export const ORDER_STATUSES: readonly OrderStatus[] = ['Placed', 'Preparing', 'OutForDelivery', 'Delivered', 'Cancelled'];

export const STATUS_LABELS: Record<OrderStatus, string> = {
  Placed: 'Placed',
  Preparing: 'Preparing',
  OutForDelivery: 'Out for delivery',
  Delivered: 'Delivered',
  Cancelled: 'Cancelled',
};

/** The one step the API allows next (Figure 3). Cancelled and Delivered are final. The API still enforces it. */
export function nextStatus(status: OrderStatus): OrderStatus | null {
  switch (status) {
    case 'Placed':
      return 'Preparing';
    case 'Preparing':
      return 'OutForDelivery';
    case 'OutForDelivery':
      return 'Delivered';
    default:
      return null;
  }
}

export const REASON_MAX_LENGTH = 250;
export const MAX_QUANTITY = 10;
export const MAX_DISHES_PER_ORDER = 20;

export interface OrderItem {
  dishId: number;
  dishName: string;
  unitPrice: number;
  quantity: number;
  lineTotal: number;
}

export interface Order {
  id: number;
  status: OrderStatus;
  restaurantId: number;
  restaurantName: string;
  customerId: number;
  customerName: string;
  placedAt: string;
  statusChangedAt: string;
  items: OrderItem[];
  subtotal: number;
  deliveryFee: number;
  total: number;
  cancellationReason: string | null;
  cancelledAt: string | null;
}

export interface OrderSummary {
  id: number;
  restaurantName: string;
  dishCount: number;
  total: number;
  status: OrderStatus;
  placedAt: string;
}

export interface PlaceOrderRequest {
  customerId: number;
  restaurantId: number;
  items: { dishId: number; quantity: number }[];
}

export interface OrderHistoryQuery {
  status?: OrderStatus;
  page?: number;
  pageSize?: number;
}
