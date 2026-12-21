import { CurrencyPipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { ApiError, toApiError } from '../core/api-error';
import { CATEGORY_LABELS, Dish, DishRequest } from '../menu/menu.models';
import { MenuService } from '../menu/menu.service';
import { RestaurantService } from '../restaurants/restaurant.service';
import { DishFormComponent } from '../shared/dish-form.component';
import { ErrorBannerComponent } from '../shared/error-banner.component';
import { PagerComponent } from '../shared/pager.component';
import { toPage } from '../shared/query-nav';

@Component({
  selector: 'app-manage-menu',
  imports: [CurrencyPipe, RouterLink, DishFormComponent, ErrorBannerComponent, PagerComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <p><a routerLink="/manage/restaurants">← Manage restaurants</a></p>

    @if (restaurantError(); as e) {
      <app-error-banner [error]="e" (retry)="restaurant.reload()" />
    } @else if (restaurant.hasValue()) {
      <header class="row">
        <div>
          <h1>{{ restaurant.value().name }} — menu</h1>
          <p class="muted">Dishes are never deleted. Take a dish off sale instead; past orders keep their own copy of name and price.</p>
        </div>
        <button type="button" class="btn btn-primary" (click)="editing.set('new')">Add dish</button>
      </header>

      @if (editing(); as target) {
        <app-dish-form
          [dish]="target === 'new' ? null : target"
          [saving]="saving()"
          [error]="formError()"
          (save)="save($event)"
          (cancelled)="closeForm()"
        />
      }

      <app-error-banner [error]="actionError()" />
      <app-error-banner [error]="dishesError()" (retry)="dishes.reload()" />

      @if (dishes.hasValue()) {
        @let menu = dishes.value();
        @if (menu.items.length === 0) {
          <p class="card empty">No dishes yet. Add the first one.</p>
        } @else {
          <table class="table">
            <thead>
              <tr><th>Dish</th><th>Category</th><th class="num">Price</th><th>Status</th><th></th></tr>
            </thead>
            <tbody>
              @for (d of menu.items; track d.id) {
                <tr>
                  <td>
                    {{ d.name }}
                    @if (d.isVegetarian) { <span class="badge badge-veg">Veg</span> }
                  </td>
                  <td>{{ labels[d.category] }}</td>
                  <td class="num">{{ d.price | currency: 'INR' : 'symbol' : '1.2-2' }}</td>
                  <td>
                    <span class="badge" [class.badge-open]="d.isAvailable" [class.badge-closed]="!d.isAvailable">
                      {{ d.isAvailable ? 'On sale' : 'Off sale' }}
                    </span>
                  </td>
                  <td class="actions">
                    <button type="button" class="btn btn-small" (click)="editing.set(d)">Edit</button>
                    <button type="button" class="btn btn-small" [disabled]="busyId() === d.id" (click)="toggle(d)">
                      {{ d.isAvailable ? 'Take off sale' : 'Put on sale' }}
                    </button>
                  </td>
                </tr>
              }
            </tbody>
          </table>
          <app-pager [page]="menu.page" [totalPages]="menu.totalPages" (pageChange)="goToPage($event)" />
        }
      }
    } @else {
      <p class="muted">Loading…</p>
    }
  `,
})
export class ManageMenuComponent {
  readonly id = input<string>();
  readonly page = input<string>();

  private readonly restaurants = inject(RestaurantService);
  private readonly menu = inject(MenuService);
  private readonly router = inject(Router);

  protected readonly labels = CATEGORY_LABELS;
  /** 'new' = the add form, a Dish = editing that dish, null = form closed. */
  protected readonly editing = signal<Dish | 'new' | null>(null);
  protected readonly saving = signal(false);
  protected readonly busyId = signal<number | null>(null);
  protected readonly formError = signal<ApiError | null>(null);
  protected readonly actionError = signal<ApiError | null>(null);

  private readonly restaurantId = computed(() => {
    const n = Number(this.id());
    return Number.isInteger(n) && n > 0 ? n : null;
  });

  protected readonly restaurant = rxResource({
    params: () => this.restaurantId() ?? undefined,
    stream: ({ params }) => this.restaurants.get(params),
  });

  protected readonly dishes = rxResource({
    params: () => {
      const id = this.restaurantId();
      return id === null ? undefined : { id, page: toPage(this.page()) };
    },
    stream: ({ params }) => this.menu.list(params.id, { page: params.page, pageSize: 20 }),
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

  protected save(body: DishRequest): void {
    const restaurantId = this.restaurantId();
    const target = this.editing();
    if (restaurantId === null || target === null || this.saving()) return;

    this.saving.set(true);
    this.formError.set(null);
    const request = target === 'new' ? this.menu.add(restaurantId, body) : this.menu.update(restaurantId, target.id, body);
    request.subscribe({
      next: () => {
        this.saving.set(false);
        this.closeForm();
        this.dishes.reload();
      },
      error: (e: unknown) => {
        this.saving.set(false);
        this.formError.set(toApiError(e));
      },
    });
  }

  protected toggle(dish: Dish): void {
    this.actionError.set(null);
    this.busyId.set(dish.id);
    this.menu.setAvailability(dish.restaurantId, dish.id, !dish.isAvailable).subscribe({
      next: () => {
        this.busyId.set(null);
        this.dishes.reload();
      },
      error: (e: unknown) => {
        this.busyId.set(null);
        this.actionError.set(toApiError(e));
      },
    });
  }

  protected closeForm(): void {
    this.editing.set(null);
    this.formError.set(null);
  }

  protected goToPage(page: number): void {
    void this.router.navigate([], { queryParams: { page }, queryParamsHandling: 'merge' });
  }
}
