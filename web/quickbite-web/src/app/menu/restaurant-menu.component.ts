import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { ApiError, toApiError } from '../core/api-error';
import { CartStore } from '../orders/cart.store';
import { RestaurantService } from '../restaurants/restaurant.service';
import { ErrorBannerComponent } from '../shared/error-banner.component';
import { PagerComponent } from '../shared/pager.component';
import { toPage, updateQuery } from '../shared/query-nav';
import { CATEGORY_LABELS, DISH_CATEGORIES, Dish, DishCategory, DishListQuery } from './menu.models';
import { MenuService } from './menu.service';

@Component({
  selector: 'app-restaurant-menu',
  imports: [CurrencyPipe, RouterLink, ErrorBannerComponent, PagerComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <p><a routerLink="/restaurants">← All restaurants</a></p>

    @if (restaurantError(); as e) {
      @if (e.kind === 'not-found') {
        <section class="card empty">
          <h1>Restaurant not found</h1>
          <p>There is no restaurant with that id.</p>
          <a class="btn btn-primary" routerLink="/restaurants">Browse restaurants</a>
        </section>
      } @else {
        <app-error-banner [error]="e" (retry)="restaurant.reload()" />
      }
    } @else if (restaurant.hasValue()) {
      @let r = restaurant.value();
      <header class="row">
        <div>
          <h1>{{ r.name }}</h1>
          <p class="muted">{{ r.city }}</p>
        </div>
        <span class="badge" [class.badge-open]="r.isOpen" [class.badge-closed]="!r.isOpen">
          {{ r.isOpen ? 'Open' : 'Closed' }}
        </span>
      </header>
      @if (!r.isOpen) {
        <p class="banner banner-warn" role="status">This restaurant is closed right now, so dishes cannot be ordered.</p>
      }

      @if (pending(); as p) {
        <div class="banner banner-warn" role="alertdialog">
          <p>
            Your cart has dishes from <strong>{{ cart.restaurantName() }}</strong>. Start a new cart with
            <strong>{{ p.name }}</strong> from {{ r.name }}?
          </p>
          <button type="button" class="btn btn-primary" (click)="confirmReplace(p)">Start new cart</button>
          <button type="button" class="btn" (click)="pending.set(null)">Keep my cart</button>
        </div>
      }
      @if (notice(); as n) {
        <p class="banner banner-info" role="status">{{ n }} <a routerLink="/cart">View cart</a></p>
      }

      <form class="filters card" (submit)="$event.preventDefault(); setMaxPrice(maxInput.value)">
        <label>
          Category
          <select (change)="setCategory($any($event.target).value)">
            <option value="" [selected]="!category()">All</option>
            @for (c of categories; track c) {
              <option [value]="c" [selected]="category() === c">{{ labels[c] }}</option>
            }
          </select>
        </label>
        <label>
          Max price (₹)
          <input #maxInput type="number" min="0" step="1" [value]="max() ?? ''" />
        </label>
        <label class="check">
          <input type="checkbox" [checked]="veg() === 'true'" (change)="setFlag('veg', $any($event.target).checked)" />
          Vegetarian only
        </label>
        <label class="check">
          <input type="checkbox" [checked]="available() === 'true'" (change)="setFlag('available', $any($event.target).checked)" />
          Available only
        </label>
        <label>
          Sort by
          <select (change)="setSort($any($event.target).value)">
            <option value="Name:Asc" [selected]="sortKey() === 'Name:Asc'">Name (A–Z)</option>
            <option value="Price:Asc" [selected]="sortKey() === 'Price:Asc'">Price (low to high)</option>
            <option value="Price:Desc" [selected]="sortKey() === 'Price:Desc'">Price (high to low)</option>
          </select>
        </label>
        <button class="btn btn-primary" type="submit">Apply</button>
      </form>

      <app-error-banner [error]="dishesError()" (retry)="dishes.reload()" />

      @if (dishes.isLoading() && !dishes.hasValue()) {
        <p class="muted">Loading menu…</p>
      } @else if (dishes.hasValue()) {
        @let menu = dishes.value();
        @if (menu.items.length === 0) {
          <p class="card empty">No dishes match these filters.</p>
        } @else {
          <ul class="dish-list">
            @for (d of menu.items; track d.id) {
              <li class="card dish" [class.dim]="!d.isAvailable">
                <div class="grow">
                  <h2>
                    {{ d.name }}
                    @if (d.isVegetarian) {
                      <span class="badge badge-veg" title="Vegetarian">Veg</span>
                    }
                    @if (!d.isAvailable) {
                      <span class="badge badge-closed">Unavailable</span>
                    }
                  </h2>
                  @if (d.description) {
                    <p class="muted">{{ d.description }}</p>
                  }
                  <p class="muted small">{{ labels[d.category] }}</p>
                </div>
                <div class="buy">
                  <strong class="price">{{ d.price | currency: 'INR' : 'symbol' : '1.2-2' }}</strong>
                  <button
                    type="button"
                    class="btn btn-primary"
                    [disabled]="!d.isAvailable || !r.isOpen"
                    (click)="addToCart(d)"
                  >
                    Add
                  </button>
                </div>
              </li>
            }
          </ul>
          <app-pager [page]="menu.page" [totalPages]="menu.totalPages" (pageChange)="goToPage($event)" />
        }
      }
    } @else {
      <p class="muted">Loading…</p>
    }
  `,
})
export class RestaurantMenuComponent {
  // Route param and query params, bound as inputs.
  readonly id = input<string>();
  readonly category = input<string>();
  readonly max = input<string>();
  readonly veg = input<string>();
  readonly available = input<string>();
  readonly sort = input<string>();
  readonly dir = input<string>();
  readonly page = input<string>();

  protected readonly cart = inject(CartStore);
  private readonly restaurants = inject(RestaurantService);
  private readonly menu = inject(MenuService);
  private readonly router = inject(Router);

  protected readonly categories = DISH_CATEGORIES;
  protected readonly labels = CATEGORY_LABELS;
  protected readonly pending = signal<Dish | null>(null);
  protected readonly notice = signal<string | null>(null);

  private readonly restaurantId = computed(() => {
    const n = Number(this.id());
    return Number.isInteger(n) && n > 0 ? n : null;
  });

  protected readonly sortKey = computed(
    () => `${this.sort() === 'Price' ? 'Price' : 'Name'}:${this.dir() === 'Desc' ? 'Desc' : 'Asc'}`,
  );

  protected readonly restaurant = rxResource({
    params: () => this.restaurantId() ?? undefined,
    stream: ({ params }) => this.restaurants.get(params),
  });

  private readonly dishQuery = computed<DishListQuery>(() => {
    const max = Number(this.max());
    const category = DISH_CATEGORIES.find((c) => c === this.category());
    return {
      category,
      maxPrice: this.max() !== undefined && this.max() !== '' && Number.isFinite(max) && max >= 0 ? max : undefined,
      vegetarianOnly: this.veg() === 'true',
      availableOnly: this.available() === 'true',
      sortBy: this.sort() === 'Price' ? 'Price' : 'Name',
      sortDirection: this.dir() === 'Desc' ? 'Desc' : 'Asc',
      page: toPage(this.page()),
      pageSize: 12,
    };
  });

  protected readonly dishes = rxResource({
    params: () => {
      const id = this.restaurantId();
      return id === null ? undefined : { id, query: this.dishQuery() };
    },
    stream: ({ params }) => this.menu.list(params.id, params.query),
  });

  protected readonly restaurantError = computed(() => {
    const e = this.restaurant.error();
    if (e) return toApiError(e);
    return this.restaurantId() === null ? ApiError.notFound('There is no restaurant with that id.') : null;
  });

  protected readonly dishesError = computed(() => {
    const e = this.dishes.error();
    return e ? toApiError(e) : null;
  });

  protected addToCart(dish: Dish): void {
    const restaurant = this.restaurant.value();
    if (!restaurant) return;
    this.notice.set(null);
    const result = this.cart.add(restaurant, dish);
    if (result === 'needs-confirmation') this.pending.set(dish);
    else if (result === 'limit-reached') this.notice.set('The cart is full for that dish (max 10 each, 20 different dishes).');
    else this.notice.set(`${dish.name} added.`);
  }

  protected confirmReplace(dish: Dish): void {
    const restaurant = this.restaurant.value();
    if (!restaurant) return;
    this.cart.replaceWith(restaurant, dish);
    this.pending.set(null);
    this.notice.set(`${dish.name} added to a new cart.`);
  }

  protected setCategory(value: string): void {
    void updateQuery(this.router, { category: (value as DishCategory) || null });
  }

  protected setMaxPrice(value: string): void {
    void updateQuery(this.router, { max: value.trim() || null });
  }

  protected setFlag(name: 'veg' | 'available', checked: boolean): void {
    void updateQuery(this.router, { [name]: checked ? 'true' : null });
  }

  protected setSort(value: string): void {
    const [sort, dir] = value.split(':');
    void updateQuery(this.router, { sort, dir });
  }

  protected goToPage(page: number): void {
    void this.router.navigate([], { queryParams: { page }, queryParamsHandling: 'merge' });
  }
}
