import { ChangeDetectionStrategy, Component, computed, inject, input } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { Router, RouterLink } from '@angular/router';
import { toApiError } from '../core/api-error';
import { ErrorBannerComponent } from '../shared/error-banner.component';
import { PagerComponent } from '../shared/pager.component';
import { toPage, updateQuery } from '../shared/query-nav';
import { RestaurantListQuery } from './restaurant.models';
import { RestaurantService } from './restaurant.service';

@Component({
  selector: 'app-restaurant-list',
  imports: [RouterLink, ErrorBannerComponent, PagerComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1>Restaurants</h1>

    <form class="filters card" (submit)="$event.preventDefault(); setCity(cityInput.value)">
      <label>
        City
        <input #cityInput type="search" name="city" placeholder="e.g. Pune" [value]="city() ?? ''" />
      </label>
      <label class="check">
        <input type="checkbox" [checked]="open() === 'true'" (change)="setOpenOnly($any($event.target).checked)" />
        Open now
      </label>
      <label>
        Sort by
        <select (change)="setSort($any($event.target).value)">
          <option value="Name:Asc" [selected]="sortKey() === 'Name:Asc'">Name (A–Z)</option>
          <option value="Name:Desc" [selected]="sortKey() === 'Name:Desc'">Name (Z–A)</option>
          <option value="JoinedAt:Desc" [selected]="sortKey() === 'JoinedAt:Desc'">Newest</option>
          <option value="JoinedAt:Asc" [selected]="sortKey() === 'JoinedAt:Asc'">Oldest</option>
        </select>
      </label>
      <button class="btn btn-primary" type="submit">Search</button>
    </form>

    <app-error-banner [error]="error()" (retry)="restaurants.reload()" />

    @if (restaurants.isLoading() && !restaurants.hasValue()) {
      <p class="muted">Loading restaurants…</p>
    } @else if (restaurants.hasValue()) {
      @let result = restaurants.value();
      @if (result.items.length === 0) {
        <p class="card empty">No restaurants match. Try a different city or clear the filters.</p>
      } @else {
        <ul class="grid">
          @for (r of result.items; track r.id) {
            <li class="card restaurant">
              <div class="row">
                <h2>{{ r.name }}</h2>
                <span class="badge" [class.badge-open]="r.isOpen" [class.badge-closed]="!r.isOpen">
                  {{ r.isOpen ? 'Open' : 'Closed' }}
                </span>
              </div>
              <p class="muted">{{ r.city }} · {{ r.availableDishCount }} dishes available</p>
              <a class="btn btn-primary" [routerLink]="['/restaurants', r.id]">View menu</a>
            </li>
          }
        </ul>
        <app-pager [page]="result.page" [totalPages]="result.totalPages" (pageChange)="goToPage($event)" />
      }
    }
  `,
})
export class RestaurantListComponent {
  // Bound from the query string (withComponentInputBinding).
  readonly city = input<string>();
  readonly open = input<string>();
  readonly sort = input<string>();
  readonly dir = input<string>();
  readonly page = input<string>();

  private readonly service = inject(RestaurantService);
  private readonly router = inject(Router);

  protected readonly sortKey = computed(
    () => `${this.sort() === 'JoinedAt' ? 'JoinedAt' : 'Name'}:${this.dir() === 'Desc' ? 'Desc' : 'Asc'}`,
  );

  private readonly query = computed<RestaurantListQuery>(() => ({
    city: this.city()?.trim() || undefined,
    isOpen: this.open() === 'true' ? true : undefined,
    sortBy: this.sort() === 'JoinedAt' ? 'JoinedAt' : 'Name',
    sortDirection: this.dir() === 'Desc' ? 'Desc' : 'Asc',
    page: toPage(this.page()),
    pageSize: 9,
  }));

  protected readonly restaurants = rxResource({
    params: () => this.query(),
    stream: ({ params }) => this.service.list(params),
  });

  protected readonly error = computed(() => {
    const e = this.restaurants.error();
    return e ? toApiError(e) : null;
  });

  protected setCity(value: string): void {
    void updateQuery(this.router, { city: value.trim() || null });
  }

  protected setOpenOnly(checked: boolean): void {
    void updateQuery(this.router, { open: checked ? 'true' : null });
  }

  protected setSort(value: string): void {
    const [sort, dir] = value.split(':');
    void updateQuery(this.router, { sort, dir });
  }

  protected goToPage(page: number): void {
    void this.router.navigate([], { queryParams: { page }, queryParamsHandling: 'merge' });
  }
}
