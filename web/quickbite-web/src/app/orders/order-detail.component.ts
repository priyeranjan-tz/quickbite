import { CurrencyPipe, DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { ApiError, toApiError } from '../core/api-error';
import { ErrorBannerComponent } from '../shared/error-banner.component';
import { StatusBadgeComponent } from '../shared/status-badge.component';
import { Order, REASON_MAX_LENGTH, STATUS_LABELS } from './order.models';
import { OrderService } from './order.service';

const LIFECYCLE = ['Placed', 'Preparing', 'OutForDelivery', 'Delivered'] as const;

@Component({
  selector: 'app-order-detail',
  imports: [CurrencyPipe, DatePipe, ReactiveFormsModule, RouterLink, ErrorBannerComponent, StatusBadgeComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <p><a routerLink="/orders">← My orders</a></p>

    @if (loadError(); as e) {
      @if (e.kind === 'not-found') {
        <section class="card empty">
          <h1>Order not found</h1>
          <p>There is no order with that id.</p>
          <a class="btn btn-primary" routerLink="/orders">My orders</a>
        </section>
      } @else {
        <app-error-banner [error]="e" (retry)="order.reload()" />
      }
    } @else if (order.hasValue()) {
      @let o = order.value();
      <header class="order-head">
        <div>
          <h1>Order #{{ o.id }}</h1>
          <p class="muted">Placed {{ o.placedAt | date: 'MMM d, y, h:mm a' }}</p>
        </div>
        <app-status-badge [status]="o.status" />
      </header>

      @if (o.status === 'Cancelled') {
        <section class="card cancelled-note" role="status">
          <span class="cancel-icon" aria-hidden="true">✕</span>
          <div>
            <strong>This order was cancelled</strong>
            @if (o.cancelledAt) {
              <span class="muted"> on {{ o.cancelledAt | date: 'MMM d, y, h:mm a' }}</span>
            }
            @if (o.cancellationReason) {
              <p class="muted">Reason: {{ o.cancellationReason }}</p>
            }
          </div>
        </section>
      } @else {
        <section class="card">
          <ol class="stepper" aria-label="Order progress">
            @for (step of steps(o); track step.status; let i = $index) {
              <li
                class="step"
                [class.done]="step.state === 'done'"
                [class.current]="step.state === 'current'"
                [attr.aria-current]="step.state === 'current' ? 'step' : null"
              >
                <span class="dot">{{ step.state === 'done' ? '✓' : i + 1 }}</span>
                <span class="step-label">{{ step.label }}</span>
              </li>
            }
          </ol>
          <p class="muted small center">Updated {{ o.statusChangedAt | date: 'MMM d, y, h:mm a' }}</p>
        </section>
      }

      <div class="order-layout">
        <section class="card flush">
          <h2 class="card-title">Items</h2>
          <table class="table">
            <thead>
              <tr>
                <th>Dish</th>
                <th class="num">Price</th>
                <th class="num">Qty</th>
                <th class="num">Total</th>
              </tr>
            </thead>
            <tbody>
              @for (item of o.items; track item.dishId) {
                <tr>
                  <td>{{ item.dishName }}</td>
                  <td class="num">{{ item.unitPrice | currency: 'INR' : 'symbol' : '1.2-2' }}</td>
                  <td class="num">{{ item.quantity }}</td>
                  <td class="num">{{ item.lineTotal | currency: 'INR' : 'symbol' : '1.2-2' }}</td>
                </tr>
              }
            </tbody>
          </table>
          <p class="muted small card-note">Prices are the ones in force when the order was placed.</p>
        </section>

        <aside class="card summary">
          <h2 class="card-title">Summary</h2>
          <dl>
            <div><dt>Restaurant</dt><dd>{{ o.restaurantName }}</dd></div>
            <div><dt>Customer</dt><dd>{{ o.customerName }}</dd></div>
          </dl>
          <div class="totals">
            <div><span>Subtotal</span><span>{{ o.subtotal | currency: 'INR' : 'symbol' : '1.2-2' }}</span></div>
            <div>
              <span>Delivery fee</span>
              <span>{{ o.deliveryFee === 0 ? 'Free' : (o.deliveryFee | currency: 'INR' : 'symbol' : '1.2-2') }}</span>
            </div>
            <div class="grand"><span>Total</span><span>{{ o.total | currency: 'INR' : 'symbol' : '1.2-2' }}</span></div>
          </div>
        </aside>
      </div>

      @if (o.status === 'Placed') {
        <section class="card">
          <h2>Cancel this order</h2>
          <p class="muted">You can cancel while the restaurant has not started preparing it.</p>
          <form class="form" [formGroup]="cancelForm" (ngSubmit)="cancel(o)" novalidate>
            <label>
              Reason (up to {{ reasonMax }} characters)
              <textarea rows="3" formControlName="reason" [maxlength]="reasonMax" [class.invalid]="reasonMessage() !== null"></textarea>
              @if (reasonMessage(); as m) {
                <span class="field-error">{{ m }}</span>
              }
            </label>
            <app-error-banner [error]="actionBanner()" [showFieldErrors]="false" />
            <div class="actions">
              <button type="submit" class="btn btn-danger" [disabled]="cancelling()">
                {{ cancelling() ? 'Cancelling…' : 'Cancel order' }}
              </button>
            </div>
          </form>
        </section>
      } @else {
        <app-error-banner [error]="actionError()" />
      }
    } @else {
      <p class="muted">Loading order…</p>
    }
  `,
})
export class OrderDetailComponent {
  readonly id = input<string>();

  private readonly orders = inject(OrderService);
  private readonly fb = inject(FormBuilder).nonNullable;

  protected readonly reasonMax = REASON_MAX_LENGTH;
  protected readonly cancelling = signal(false);
  protected readonly actionError = signal<ApiError | null>(null);
  private readonly tried = signal(false);

  protected readonly cancelForm = this.fb.group({
    reason: ['', [Validators.required, Validators.maxLength(REASON_MAX_LENGTH)]],
  });

  private readonly orderId = computed(() => {
    const n = Number(this.id());
    return Number.isInteger(n) && n > 0 ? n : null;
  });

  protected readonly order = rxResource({
    params: () => this.orderId() ?? undefined,
    stream: ({ params }) => this.orders.get(params),
  });

  protected readonly loadError = computed(() => {
    const e = this.order.error();
    if (e) return toApiError(e);
    return this.orderId() === null ? ApiError.notFound('There is no order with that id.') : null;
  });

  protected readonly reasonMessage = computed(() => {
    const server = this.actionError()?.fieldError('reason');
    if (server) return server;
    const control = this.cancelForm.controls.reason;
    if (this.tried() && control.hasError('required')) return 'Please tell us why you are cancelling.';
    return null;
  });

  protected readonly actionBanner = computed(() => {
    const e = this.actionError();
    return e && e.kind === 'validation' && e.allFieldMessages.length > 0 ? null : e;
  });

  /** The progress line: steps up to the current one are done, the current one is highlighted. */
  protected steps(order: Order): { status: string; label: string; state: 'done' | 'current' | 'todo' }[] {
    if (order.status === 'Cancelled') return [{ status: 'Placed', label: STATUS_LABELS.Placed, state: 'done' }];
    const index = LIFECYCLE.indexOf(order.status);
    return LIFECYCLE.map((status, i) => ({
      status,
      label: STATUS_LABELS[status],
      state: i < index ? 'done' : i === index ? 'current' : 'todo',
    }));
  }

  protected cancel(order: Order): void {
    this.tried.set(true);
    this.actionError.set(null);
    const reason = this.cancelForm.controls.reason.value.trim();
    if (reason.length === 0) return;
    if (this.cancelling()) return; // FR-23

    this.cancelling.set(true);
    this.orders.cancel(order.id, reason).subscribe({
      next: (updated) => {
        this.cancelling.set(false);
        this.order.set(updated);
      },
      error: (e: unknown) => {
        this.cancelling.set(false);
        const error = toApiError(e);
        this.actionError.set(error);
        // FR-16: the order moved on while the customer was typing, so show what it is now.
        if (error.kind === 'conflict') this.order.reload();
      },
    });
  }
}
