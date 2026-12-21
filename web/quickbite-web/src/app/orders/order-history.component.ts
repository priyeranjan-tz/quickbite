import { CurrencyPipe, DatePipe, LowerCasePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { toApiError } from '../core/api-error';
import { SessionStore } from '../customers/session.store';
import { ErrorBannerComponent } from '../shared/error-banner.component';
import { PagerComponent } from '../shared/pager.component';
import { toPage, updateQuery } from '../shared/query-nav';
import { StatusBadgeComponent } from '../shared/status-badge.component';
import { ORDER_STATUSES, OrderStatus, STATUS_LABELS } from './order.models';
import { OrderService } from './order.service';

@Component({
  selector: 'app-order-history',
  imports: [CurrencyPipe, DatePipe, LowerCasePipe, RouterLink, ErrorBannerComponent, PagerComponent, StatusBadgeComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1>My orders</h1>

    <div class="filters card">
      <label>
        Status
        <select (change)="setStatus($any($event.target).value)">
          <option value="" [selected]="!status()">All</option>
          @for (s of statuses; track s) {
            <option [value]="s" [selected]="status() === s">{{ labels[s] }}</option>
          }
        </select>
      </label>
    </div>

    <app-error-banner [error]="error()" (retry)="history.reload()" />

    @if (history.isLoading() && !history.hasValue()) {
      <p class="muted">Loading your orders…</p>
    } @else if (history.hasValue()) {
      @let result = history.value();
      @if (result.items.length === 0) {
        <section class="card empty">
          @if (activeStatus(); as active) {
            <p>You have no {{ labels[active] | lowercase }} orders.</p>
            <button type="button" class="btn" (click)="setStatus('')">Show all orders</button>
          } @else {
            <p>No orders yet.</p>
            <a class="btn btn-primary" routerLink="/restaurants">Order something</a>
          }
        </section>
      } @else {
        <table class="table">
          <thead>
            <tr>
              <th>Order</th>
              <th>Restaurant</th>
              <th>Placed</th>
              <th class="num">Dishes</th>
              <th class="num">Total</th>
              <th>Status</th>
            </tr>
          </thead>
          <tbody>
            @for (o of result.items; track o.id) {
              <tr>
                <td><a [routerLink]="['/orders', o.id]">#{{ o.id }}</a></td>
                <td>{{ o.restaurantName }}</td>
                <td>{{ o.placedAt | date: 'MMM d, y, h:mm a' }}</td>
                <td class="num">{{ o.dishCount }}</td>
                <td class="num">{{ o.total | currency: 'INR' : 'symbol' : '1.2-2' }}</td>
                <td><app-status-badge [status]="o.status" /></td>
              </tr>
            }
          </tbody>
        </table>
        <app-pager [page]="result.page" [totalPages]="result.totalPages" (pageChange)="goToPage($event)" />
      }
    }
  `,
})
export class OrderHistoryComponent {
  readonly status = input<string>();
  readonly page = input<string>();

  private readonly session = inject(SessionStore);
  private readonly orders = inject(OrderService);
  private readonly router = inject(Router);

  protected readonly statuses = ORDER_STATUSES;
  protected readonly labels = STATUS_LABELS;

  /** The status filter from the URL, or undefined when absent or not a real status. */
  protected readonly activeStatus = computed(() =>
    ORDER_STATUSES.find((s): s is OrderStatus => s === this.status()));

  protected readonly history = rxResource({
    params: () => {
      const customer = this.session.customer();
      if (customer === null) return undefined; // the guard keeps visitors out; this is only a safety net
      return {
        customerId: customer.id,
        query: {
          status: this.activeStatus(),
          page: toPage(this.page()),
          pageSize: 10,
        },
      };
    },
    stream: ({ params }) => this.orders.history(params.customerId, params.query),
  });

  protected readonly error = computed(() => {
    const e = this.history.error();
    return e ? toApiError(e) : null;
  });

  protected setStatus(value: string): void {
    void updateQuery(this.router, { status: value || null });
  }

  protected goToPage(page: number): void {
    void this.router.navigate([], { queryParams: { page }, queryParamsHandling: 'merge' });
  }
}
