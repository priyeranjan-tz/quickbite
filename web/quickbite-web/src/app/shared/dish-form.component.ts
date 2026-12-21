import { ChangeDetectionStrategy, Component, effect, inject, input, output } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ApiError } from '../core/api-error';
import { CATEGORY_LABELS, DISH_CATEGORIES, Dish, DishCategory, DishRequest } from '../menu/menu.models';
import { ErrorBannerComponent } from './error-banner.component';

type Field = 'name' | 'description' | 'price' | 'category';

/** Add / edit a dish (US-05, US-06). Server field errors are shown next to the matching field. */
@Component({
  selector: 'app-dish-form',
  imports: [ReactiveFormsModule, ErrorBannerComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <form class="form wide card" [formGroup]="form" (ngSubmit)="submit()" novalidate>
      <h2 style="grid-column: 1 / -1">{{ dish() ? 'Edit ' + dish()!.name : 'Add a dish' }}</h2>
      <label>
        Name
        <input type="text" formControlName="name" [class.invalid]="message('name') !== null" />
        @if (message('name'); as m) { <span class="field-error">{{ m }}</span> }
      </label>
      <label>
        Price (₹)
        <input type="number" step="0.01" min="0.01" formControlName="price" [class.invalid]="message('price') !== null" />
        @if (message('price'); as m) { <span class="field-error">{{ m }}</span> }
      </label>
      <label>
        Category
        <select formControlName="category">
          @for (c of categories; track c) {
            <option [value]="c">{{ labels[c] }}</option>
          }
        </select>
      </label>
      <label class="check">
        <input type="checkbox" formControlName="isVegetarian" />
        Vegetarian
      </label>
      <label style="grid-column: 1 / -1">
        Description (optional)
        <textarea rows="2" formControlName="description" [class.invalid]="message('description') !== null"></textarea>
        @if (message('description'); as m) { <span class="field-error">{{ m }}</span> }
      </label>
      <div style="grid-column: 1 / -1">
        <app-error-banner [error]="error()" [showFieldErrors]="false" />
        <div class="actions">
          <button type="submit" class="btn btn-primary" [disabled]="saving()">{{ saving() ? 'Saving…' : 'Save dish' }}</button>
          <button type="button" class="btn" [disabled]="saving()" (click)="cancelled.emit()">Cancel</button>
        </div>
      </div>
    </form>
  `,
})
export class DishFormComponent {
  readonly dish = input<Dish | null>(null);
  readonly saving = input(false);
  readonly error = input<ApiError | null>(null);
  readonly save = output<DishRequest>();
  readonly cancelled = output<void>();

  private readonly fb = inject(FormBuilder).nonNullable;
  protected readonly categories = DISH_CATEGORIES;
  protected readonly labels = CATEGORY_LABELS;
  private submitted = false;

  protected readonly form = this.fb.group({
    name: ['', [Validators.required, Validators.maxLength(100)]],
    description: ['', [Validators.maxLength(500)]],
    price: [null as number | null, [Validators.required, Validators.min(0.01), Validators.max(10000)]],
    category: ['MainCourse' as DishCategory, [Validators.required]],
    isVegetarian: [false],
  });

  constructor() {
    effect(() => {
      const dish = this.dish();
      this.submitted = false;
      this.form.reset({
        name: dish?.name ?? '',
        description: dish?.description ?? '',
        price: dish?.price ?? null,
        category: dish?.category ?? 'MainCourse',
        isVegetarian: dish?.isVegetarian ?? false,
      });
    });
  }

  protected message(field: Field): string | null {
    const server = this.error()?.fieldError(field);
    if (server) return server;
    const control = this.form.controls[field];
    if (!(control.touched || this.submitted) || control.valid) return null;
    if (control.hasError('required')) return 'This field is required.';
    if (field === 'price') return 'Price must be between 0.01 and 10000.';
    return 'This value is too long.';
  }

  protected submit(): void {
    this.submitted = true;
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    const v = this.form.getRawValue();
    this.save.emit({
      name: v.name.trim(),
      description: v.description.trim() || null,
      price: v.price as number,
      category: v.category,
      isVegetarian: v.isVegetarian,
    });
  }
}
