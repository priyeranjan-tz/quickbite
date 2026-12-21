import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { Router } from '@angular/router';
import { ApiError, toApiError } from '../core/api-error';
import { ErrorBannerComponent } from '../shared/error-banner.component';
import { safeReturnUrl } from '../shared/query-nav';
import { CustomerService } from './customer.service';
import { SessionStore } from './session.store';

type Mode = 'new' | 'existing';

@Component({
  selector: 'app-signup',
  imports: [ReactiveFormsModule, ErrorBannerComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <h1>{{ mode() === 'new' ? 'Create your account' : 'Continue as an existing customer' }}</h1>

    <div class="card">
      @if (mode() === 'new') {
        <form class="form" [formGroup]="form" (ngSubmit)="signUp()" novalidate>
          <label>
            Full name
            <input type="text" formControlName="fullName" autocomplete="name" [class.invalid]="shown('fullName')" />
            @if (message('fullName'); as m) {
              <span class="field-error">{{ m }}</span>
            }
          </label>
          <label>
            Email
            <input type="email" formControlName="email" autocomplete="email" [class.invalid]="shown('email')" />
            @if (message('email'); as m) {
              <span class="field-error">{{ m }}</span>
            }
          </label>
          <label>
            Phone (10 digits)
            <input type="tel" formControlName="phone" autocomplete="tel" inputmode="numeric" [class.invalid]="shown('phone')" />
            @if (message('phone'); as m) {
              <span class="field-error">{{ m }}</span>
            }
          </label>

          <app-error-banner [error]="bannerError()" [showFieldErrors]="false" />

          <div class="actions">
            <button type="submit" class="btn btn-primary" [disabled]="saving()">
              {{ saving() ? 'Creating…' : 'Sign up' }}
            </button>
            <button type="button" class="btn" (click)="setMode('existing')">I already have an account</button>
          </div>
        </form>
      } @else {
        <form class="form" [formGroup]="existingForm" (ngSubmit)="continueAsExisting()" novalidate>
          <label>
            Customer id
            <input type="number" min="1" formControlName="id" [class.invalid]="existingForm.controls.id.invalid && existingForm.controls.id.touched" />
            @if (existingForm.controls.id.invalid && existingForm.controls.id.touched) {
              <span class="field-error">Enter the customer id you received when you signed up.</span>
            }
          </label>

          <app-error-banner [error]="error()" />

          <div class="actions">
            <button type="submit" class="btn btn-primary" [disabled]="saving()">Continue</button>
            <button type="button" class="btn" (click)="setMode('new')">Create a new account</button>
          </div>
        </form>
      }
    </div>
  `,
})
export class SignUpComponent {
  readonly returnUrl = input<string>();

  private readonly fb = inject(FormBuilder).nonNullable;
  private readonly customers = inject(CustomerService);
  private readonly session = inject(SessionStore);
  private readonly router = inject(Router);

  protected readonly mode = signal<Mode>('new');
  protected readonly saving = signal(false);
  protected readonly error = signal<ApiError | null>(null);
  private readonly submitted = signal(false);

  // The same limits the API enforces; the API remains the authority (DG-002).
  protected readonly form = this.fb.group({
    fullName: ['', [Validators.required, Validators.maxLength(100)]],
    email: ['', [Validators.required, Validators.email, Validators.maxLength(254)]],
    phone: ['', [Validators.required, Validators.pattern(/^[0-9]{10}$/)]],
  });

  protected readonly existingForm = this.fb.group({
    id: [null as number | null, [Validators.required, Validators.min(1)]],
  });

  /** Errors with a field of their own are shown there; the rest go to the banner. */
  protected readonly bannerError = computed(() => {
    const e = this.error();
    if (!e) return null;
    if (e.kind === 'validation' && e.allFieldMessages.length > 0) return null;
    if (e.code === 'duplicate_email') return null;
    return e;
  });

  protected setMode(mode: Mode): void {
    this.mode.set(mode);
    this.error.set(null);
  }

  protected shown(field: 'fullName' | 'email' | 'phone'): boolean {
    return this.message(field) !== null;
  }

  protected message(field: 'fullName' | 'email' | 'phone'): string | null {
    const control = this.form.controls[field];
    const server = this.error()?.fieldError(field) ?? (field === 'email' && this.error()?.code === 'duplicate_email' ? this.error()!.detail : null);
    if (server) return server;
    if (!(control.touched || this.submitted()) || control.valid) return null;
    if (control.hasError('required')) return 'This field is required.';
    if (field === 'email') return 'Enter a valid email address.';
    if (field === 'phone') return 'Phone must be exactly 10 digits.';
    return 'This value is too long.';
  }

  protected signUp(): void {
    this.submitted.set(true);
    this.error.set(null);
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      return;
    }
    this.saving.set(true);
    this.customers.signUp(this.form.getRawValue()).subscribe({
      next: (customer) => {
        this.session.signIn(customer);
        void this.router.navigateByUrl(safeReturnUrl(this.returnUrl(), '/restaurants'));
      },
      error: (e: unknown) => {
        this.saving.set(false);
        this.error.set(toApiError(e));
      },
    });
  }

  protected continueAsExisting(): void {
    this.error.set(null);
    const id = this.existingForm.controls.id.value;
    if (this.existingForm.invalid || id === null) {
      this.existingForm.markAllAsTouched();
      return;
    }
    this.saving.set(true);
    this.customers.get(id).subscribe({
      next: (customer) => {
        this.session.signIn(customer);
        void this.router.navigateByUrl(safeReturnUrl(this.returnUrl(), '/restaurants'));
      },
      error: (e: unknown) => {
        this.saving.set(false);
        const apiError = toApiError(e);
        this.error.set(apiError.kind === 'not-found' ? ApiError.notFound('No customer with that id.') : apiError);
      },
    });
  }
}
