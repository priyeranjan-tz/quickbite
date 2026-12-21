import { ChangeDetectionStrategy, Component, inject } from '@angular/core';
import { Router, RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { SessionStore } from '../customers/session.store';
import { CartStore } from '../orders/cart.store';

@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <header class="topbar">
      <a class="brand" routerLink="/restaurants">QuickBite</a>
      <nav aria-label="Main">
        <a routerLink="/restaurants" routerLinkActive="active">Restaurants</a>
        <a routerLink="/orders" routerLinkActive="active">My orders</a>
        <a routerLink="/cart" routerLinkActive="active" class="cart-link">
          Cart
          @if (cart.count() > 0) {
            <span class="count" aria-label="items in cart">{{ cart.count() }}</span>
          }
        </a>
        <a routerLink="/manage/restaurants" routerLinkActive="active" class="manage-link">Manage</a>
      </nav>
      <div class="who">
        @if (session.customer(); as customer) {
          <span>Hi, {{ customer.fullName }}</span>
          <button type="button" class="btn btn-small" (click)="signOut()">Sign out</button>
        } @else {
          <a class="btn btn-small btn-primary" routerLink="/signup">Sign up</a>
        }
      </div>
    </header>
    <main class="page">
      <router-outlet />
    </main>
  `,
})
export class AppShellComponent {
  protected readonly session = inject(SessionStore);
  protected readonly cart = inject(CartStore);
  private readonly router = inject(Router);

  /** Signing out also empties the cart: it belongs to the person who filled it (FR-07). */
  protected signOut(): void {
    this.session.signOut();
    this.cart.clear();
    void this.router.navigateByUrl('/restaurants');
  }
}
