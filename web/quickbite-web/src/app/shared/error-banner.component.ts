import { ChangeDetectionStrategy, Component, computed, input, output } from '@angular/core';
import { ApiError } from '../core/api-error';

/** The one place an API failure is shown to the user (FR-21). Retry is offered only when trying again can help. */
@Component({
  selector: 'app-error-banner',
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (error(); as e) {
      <div class="banner banner-error" role="alert">
        <strong>{{ e.title }}</strong>
        <p>{{ e.detail }}</p>
        @if (e.kind === 'validation' && e.allFieldMessages.length > 0 && showFieldErrors()) {
          <ul>
            @for (message of e.allFieldMessages; track $index) {
              <li>{{ message }}</li>
            }
          </ul>
        }
        @if (e.problemDishes.length > 0) {
          <ul>
            @for (dish of e.problemDishes; track dish.dishId) {
              <li>{{ describe(dish.name, dish.dishId, dish.reason) }}</li>
            }
          </ul>
        }
        @if (canRetry()) {
          <button type="button" class="btn" (click)="retry.emit()">Try again</button>
        }
      </div>
    }
  `,
})
export class ErrorBannerComponent {
  readonly error = input<ApiError | null | undefined>(null);
  /** Forms that show field errors inline set this to false so they are not repeated here. */
  readonly showFieldErrors = input(true);
  readonly retry = output<void>();

  protected readonly canRetry = computed(() => {
    const kind = this.error()?.kind;
    return kind === 'server' || kind === 'network';
  });

  protected describe(name: string | null, dishId: number, reason: string): string {
    const label = name ?? `Dish ${dishId}`;
    switch (reason) {
      case 'Unavailable':
        return `${label} is currently unavailable.`;
      case 'BelongsToAnotherRestaurant':
        return `${label} belongs to a different restaurant.`;
      default:
        return `${label} no longer exists.`;
    }
  }
}
