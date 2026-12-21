import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { ApiError, toApiError } from '../core/api-error';
import { SessionStore } from '../customers/session.store';
import { ErrorBannerComponent } from '../shared/error-banner.component';
import { CartLine, CartStore } from './cart.store';
import { MAX_QUANTITY } from './order.models';
import { OrderService } from './order.service';

@Component({
  selector: 'app-cart',
  imports: [CurrencyPipe, RouterLink, ErrorBannerComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1>Your cart</h1>

    @if (cart.lines().length === 0) {
      <section class="card empty">
        <p>Your cart is empty.</p>
        <a class="btn btn-primary" routerLink="/restaurants">Find something to eat</a>
      </section>
    } @else {
      <p class="muted">From <strong>{{ cart.restaurantName() }}</strong></p>

      <table class="table">
        <thead>
          <tr>
            <th>Dish</th>
            <th class="num">Price</th>
            <th>Quantity</th>
            <th class="num">Total</th>
            <th></th>
          </tr>
        </thead>
        <tbody>
          @for (line of cart.lines(); track line.dishId) {
            <tr>
              <td>{{ line.name }}</td>
              <td class="num">{{ line.unitPrice | currency: 'INR' : 'symbol' : '1.2-2' }}</td>
              <td>
                <select
                  [attr.aria-label]="'Quantity of ' + line.name"
                  [disabled]="submitting()"
                  (change)="cart.setQuantity(line.dishId, +$any($event.target).value)"
                >
                  @for (q of quantities; track q) {
                    <option [value]="q" [selected]="q === line.quantity">{{ q }}</option>
                  }
                </select>
              </td>
              <td class="num">{{ lineTotal(line) | currency: 'INR' : 'symbol' : '1.2-2' }}</td>
              <td>
                <button type="button" class="btn btn-small" [disabled]="submitting()" (click)="cart.remove(line.dishId)">
                  Remove
                </button>
              </td>
            </tr>
          }
        </tbody>
      </table>

      <div class="card totals">
        <div class="grand">
          <span>Subtotal</span>
          <span>{{ cart.subtotalPaise() / 100 | currency: 'INR' : 'symbol' : '1.2-2' }}</span>
        </div>
        <p class="muted small">The delivery fee and the final total are calculated when you place the order.</p>
      </div>

      <app-error-banner [error]="error()" (retry)="placeOrder()" />

      <div class="actions">
        <button type="button" class="btn btn-primary" [disabled]="submitting()" (click)="placeOrder()">
          {{ submitting() ? 'Placing order…' : session.customer() ? 'Place order' : 'Sign up to place order' }}
        </button>
        <button type="button" class="btn" [disabled]="submitting()" (click)="cart.clear()">Empty cart</button>
      </div>
    }
  `,
})
export class CartComponent {
  protected readonly cart = inject(CartStore);
  protected readonly session = inject(SessionStore);
  private readonly orders = inject(OrderService);
  private readonly router = inject(Router);

  protected readonly quantities = Array.from({ length: MAX_QUANTITY }, (_, i) => i + 1);
  protected readonly submitting = signal(false);
  protected readonly error = signal<ApiError | null>(null);

  /** Integer paise again, so the display never shows floating-point noise. */
  protected lineTotal(line: CartLine): number {
    return (Math.round(line.unitPrice * 100) * line.quantity) / 100;
  }

  protected placeOrder(): void {
    if (this.submitting()) return; // FR-23: no double submit

    const customer = this.session.customer();
    const restaurantId = this.cart.restaurantId();
    if (customer === null) {
      void this.router.navigate(['/signup'], { queryParams: { returnUrl: '/cart' } });
      return;
    }
    if (restaurantId === null) return;

    this.error.set(null);
    this.submitting.set(true);
    this.orders
      .place({
        customerId: customer.id,
        restaurantId,
        items: this.cart.lines().map((l) => ({ dishId: l.dishId, quantity: l.quantity })),
      })
      .subscribe({
        next: (order) => {
          this.cart.clear();
          this.submitting.set(false);
          void this.router.navigate(['/orders', order.id]);
        },
        error: (e: unknown) => {
          // Cart is kept on every failure so the customer can fix it or try again.
          this.submitting.set(false);
          this.error.set(toApiError(e));
        },
      });
  }
}
