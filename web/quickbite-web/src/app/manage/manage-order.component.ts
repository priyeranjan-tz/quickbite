import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ApiError, toApiError } from '../core/api-error';
import { ErrorBannerComponent } from '../shared/error-banner.component';
import { StatusBadgeComponent } from '../shared/status-badge.component';
import { Order, STATUS_LABELS, nextStatus } from '../orders/order.models';
import { OrderService } from '../orders/order.service';

/** FR-20. The API has no "orders of a restaurant" list (spec DR-007), so the manager finds an order by its id. */
@Component({
  selector: 'app-manage-order',
  imports: [CurrencyPipe, DatePipe, ReactiveFormsModule, ErrorBannerComponent, StatusBadgeComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1>Manage an order</h1>
    <p class="muted">Look up an order by its number and move it one step forward.</p>

    <form class="card filters" [formGroup]="form" (ngSubmit)="find()" novalidate>
      <label>
        Order number
        <input type="number" min="1" formControlName="id" [class.invalid]="form.controls.id.invalid && form.controls.id.touched" />
      </label>
      <button type="submit" class="btn btn-primary">Find order</button>
    </form>

    @if (loadError(); as e) {
      @if (e.kind === 'not-found') {
        <p class="banner banner-warn" role="alert">No order with that number.</p>
      } @else {
        <app-error-banner [error]="e" (retry)="order.reload()" />
      }
    } @else if (order.hasValue()) {
      @let o = order.value();
      <section class="card">
        <div class="row">
          <div>
            <h2>Order #{{ o.id }} — {{ o.restaurantName }}</h2>
            <p class="muted">For {{ o.customerName }} · placed {{ o.placedAt | date: 'MMM d, y, h:mm a' }}</p>
          </div>
          <app-status-badge [status]="o.status" />
        </div>
        <ul>
          @for (item of o.items; track item.dishId) {
            <li>{{ item.quantity }} × {{ item.dishName }}</li>
          }
        </ul>
        <p><strong>Total {{ o.total | currency: 'INR' : 'symbol' : '1.2-2' }}</strong></p>

        <app-error-banner [error]="actionError()" />

        @if (next(o); as target) {
          <button type="button" class="btn btn-primary" [disabled]="advancing()" (click)="advance(o, target)">
            {{ advancing() ? 'Updating…' : 'Mark as ' + labels[target] }}
          </button>
        } @else {
          <p class="muted">This order is {{ labels[o.status] }} and can no longer change.</p>
        }
      </section>
    } @else if (order.isLoading()) {
      <p class="muted">Loading…</p>
    }
  `,
})
export class ManageOrderComponent {
  private readonly orders = inject(OrderService);
  private readonly fb = inject(FormBuilder).nonNullable;

  protected readonly labels = STATUS_LABELS;
  protected readonly orderId = signal<number | null>(null);
  protected readonly advancing = signal(false);
  protected readonly actionError = signal<ApiError | null>(null);

  protected readonly form = this.fb.group({
    id: [null as number | null, [Validators.required, Validators.min(1)]],
  });

  protected readonly order = rxResource({
    params: () => this.orderId() ?? undefined,
    stream: ({ params }) => this.orders.get(params),
  });

  protected readonly loadError = computed(() => {
    const e = this.order.error();
    return e ? toApiError(e) : null;
  });

  protected next(order: Order) {
    return nextStatus(order.status);
  }

  protected find(): void {
    const id = this.form.controls.id.value;
    if (this.form.invalid || id === null) {
      this.form.markAllAsTouched();
      return;
    }
    this.actionError.set(null);
    if (this.orderId() === id) this.order.reload();
    else this.orderId.set(id);
  }

  protected advance(order: Order, target: ReturnType<typeof nextStatus>): void {
    if (target === null || this.advancing()) return;
    this.advancing.set(true);
    this.actionError.set(null);
    this.orders.advance(order.id, target).subscribe({
      next: (updated) => {
        this.advancing.set(false);
        this.order.set(updated);
      },
      error: (e: unknown) => {
        this.advancing.set(false);
        const error = toApiError(e);
        this.actionError.set(error);
        if (error.kind === 'conflict') this.order.reload(); // someone else moved it first
      },
    });
  }
}
