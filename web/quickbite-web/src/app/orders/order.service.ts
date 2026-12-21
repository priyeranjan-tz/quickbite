import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../core/api-config';
import { PagedResult, toParams } from '../core/paged-result';
import { Order, OrderHistoryQuery, OrderStatus, OrderSummary, PlaceOrderRequest } from './order.models';

@Injectable({ providedIn: 'root' })
export class OrderService {
  private readonly http = inject(HttpClient);
  private readonly api = inject(API_BASE_URL);

  /** US-10. */
  place(body: PlaceOrderRequest): Observable<Order> {
    return this.http.post<Order>(`${this.api}/orders`, body);
  }

  /** US-11. */
  get(id: number): Observable<Order> {
    return this.http.get<Order>(`${this.api}/orders/${id}`);
  }

  /** US-12. */
  history(customerId: number, query: OrderHistoryQuery): Observable<PagedResult<OrderSummary>> {
    return this.http.get<PagedResult<OrderSummary>>(`${this.api}/customers/${customerId}/orders`, {
      params: toParams(query),
    });
  }

  /** US-13: the manager moves an order one step forward. */
  advance(id: number, status: OrderStatus): Observable<Order> {
    return this.http.patch<Order>(`${this.api}/orders/${id}/status`, { status });
  }

  /** US-14 and US-16: only while Placed, and with a reason. */
  cancel(id: number, reason: string): Observable<Order> {
    return this.http.post<Order>(`${this.api}/orders/${id}/cancel`, { reason });
  }
}
