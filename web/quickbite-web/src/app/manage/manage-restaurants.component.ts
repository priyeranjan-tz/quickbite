import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { rxResource } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { ApiError, toApiError } from '../core/api-error';
import { Restaurant } from '../restaurants/restaurant.models';
import { RestaurantService } from '../restaurants/restaurant.service';
import { ErrorBannerComponent } from '../shared/error-banner.component';
import { PagerComponent } from '../shared/pager.component';
import { toPage } from '../shared/query-nav';

@Component({
  selector: 'app-manage-restaurants',
  imports: [DatePipe, ReactiveFormsModule, RouterLink, ErrorBannerComponent, PagerComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1>Manage restaurants</h1>
    <p class="muted">Restaurant manager screens. The API has no login yet, so these are open to anyone with the link.</p>

    <form class="form wide card" [formGroup]="form" (ngSubmit)="create()" novalidate>
      <h2 style="grid-column: 1 / -1">Onboard a restaurant</h2>
      <label>
        Name
        <input type="text" formControlName="name" [class.invalid]="message('name') !== null" />
        @if (message('name'); as m) { <span class="field-error">{{ m }}</span> }
      </label>
      <label>
        City
        <input type="text" formControlName="city" [class.invalid]="message('city') !== null" />
        @if (message('city'); as m) { <span class="field-error">{{ m }}</span> }
      </label>
      <div style="grid-column: 1 / -1">
        <app-error-banner [error]="createBanner()" [showFieldErrors]="false" />
        <button type="submit" class="btn btn-primary" [disabled]="creating()">{{ creating() ? 'Adding…' : 'Add restaurant' }}</button>
      </div>
    </form>

    <app-error-banner [error]="actionError()" />
    <app-error-banner [error]="error()" (retry)="restaurants.reload()" />

    @if (restaurants.hasValue()) {
      @let result = restaurants.value();
      <table class="table">
        <thead>
          <tr><th>Name</th><th>City</th><th>Joined</th><th>Status</th><th></th></tr>
        </thead>
        <tbody>
          @for (r of result.items; track r.id) {
            <tr>
              <td>{{ r.name }}</td>
              <td>{{ r.city }}</td>
              <td>{{ r.joinedAt | date: 'mediumDate' }}</td>
              <td>
                <span class="badge" [class.badge-open]="r.isOpen" [class.badge-closed]="!r.isOpen">{{ r.isOpen ? 'Open' : 'Closed' }}</span>
              </td>
              <td class="actions">
                <button type="button" class="btn btn-small" [disabled]="busyId() === r.id" (click)="toggle(r)">
                  {{ r.isOpen ? 'Close' : 'Open' }}
                </button>
                <a class="btn btn-small" [routerLink]="['/manage/restaurants', r.id, 'menu']">Menu</a>
              </td>
            </tr>
          }
        </tbody>
      </table>
      <app-pager [page]="result.page" [totalPages]="result.totalPages" (pageChange)="goToPage($event)" />
    } @else if (restaurants.isLoading()) {
      <p class="muted">Loading…</p>
    }
  `,
})
export class ManageRestaurantsComponent {
  readonly page = input<string>();

  private readonly service = inject(RestaurantService);
  private readonly router = inject(Router);
  private readonly fb = inject(FormBuilder).nonNullable;

  protected readonly creating = signal(false);
  protected readonly busyId = signal<number | null>(null);
  protected readonly createError = signal<ApiError | null>(null);
  protected readonly actionError = signal<ApiError | null>(null);
  private readonly submitted = signal(false);

  protected readonly form = this.fb.group({
    name: ['', [Validators.required, Validators.maxLength(100)]],
    city: ['', [Validators.required, Validators.maxLength(100)]],
  });

  protected readonly restaurants = rxResource({
    params: () => ({ page: toPage(this.page()), pageSize: 10, sortBy: 'Name' as const }),
    stream: ({ params }) => this.service.list(params),
  });

  protected readonly error = computed(() => {
    const e = this.restaurants.error();
    return e ? toApiError(e) : null;
  });

  protected readonly createBanner = computed(() => {
    const e = this.createError();
    return e && e.kind === 'validation' && e.allFieldMessages.length > 0 ? null : e;
  });

  protected message(field: 'name' | 'city'): string | null {
    const server = this.createError()?.fieldError(field);
    if (server) return server;
    const control = this.form.controls[field];
    if (!(control.touched || this.submitted()) || control.valid) return null;
    return control.hasError('required') ? 'This field is required.' : 'This value is too long.';
  }

  protected create(): void {
    this.submitted.set(true);
    this.createError.set(null);
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.creating.set(true);
    const { name, city } = this.form.getRawValue();
    this.service.create({ name: name.trim(), city: city.trim() }).subscribe({
      next: () => {
        this.creating.set(false);
        this.submitted.set(false);
        this.form.reset();
        this.restaurants.reload();
      },
      error: (e: unknown) => {
        this.creating.set(false);
        this.createError.set(toApiError(e));
      },
    });
  }

  protected toggle(restaurant: Restaurant): void {
    this.actionError.set(null);
    this.busyId.set(restaurant.id);
    this.service.setOpenStatus(restaurant.id, !restaurant.isOpen).subscribe({
      next: () => {
        this.busyId.set(null);
        this.restaurants.reload();
      },
      error: (e: unknown) => {
        this.busyId.set(null);
        this.actionError.set(toApiError(e));
      },
    });
  }

  protected goToPage(page: number): void {
    void this.router.navigate([], { queryParams: { page }, queryParamsHandling: 'merge' });
  }
}
