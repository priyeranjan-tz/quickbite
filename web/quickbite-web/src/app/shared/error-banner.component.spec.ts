import { TestBed } from '@angular/core/testing';
import { ApiError } from '../core/api-error';
import { ErrorBannerComponent } from './error-banner.component';

describe('ErrorBannerComponent', () => {
  async function render(error: ApiError | null) {
    const fixture = TestBed.createComponent(ErrorBannerComponent);
    fixture.componentRef.setInput('error', error);
    await fixture.whenStable();
    return fixture.nativeElement as HTMLElement;
  }

  const make = (kind: ApiError['kind'], status: number, fieldErrors: Record<string, string[]> = {}, problemDishes: ApiError['problemDishes'] = []) =>
    new ApiError(kind, status, 'Title', 'Detail text', undefined, fieldErrors, problemDishes);

  it('shows nothing without an error', async () => {
    expect((await render(null)).querySelector('.banner')).toBeNull();
  });

  it('shows the title and the server detail (FR-21)', async () => {
    const el = await render(make('conflict', 409));

    expect(el.textContent).toContain('Title');
    expect(el.textContent).toContain('Detail text');
    expect(el.querySelector('[role="alert"]')).not.toBeNull();
  });

  it('offers Try again only for server and network errors', async () => {
    expect((await render(make('server', 500))).querySelector('button')).not.toBeNull();
    expect((await render(make('network', 0))).querySelector('button')).not.toBeNull();
    for (const [kind, status] of [['validation', 400], ['not-found', 404], ['conflict', 409], ['business-rule', 422]] as const) {
      expect((await render(make(kind, status))).querySelector('button')).toBeNull();
    }
  });

  it('lists the dishes a 422 names (FR-12)', async () => {
    const el = await render(
      make('business-rule', 422, {}, [
        { dishId: 9, name: 'Mango Lassi', reason: 'Unavailable' },
        { dishId: 12, name: null, reason: 'NotFound' },
      ]),
    );

    expect(el.textContent).toContain('Mango Lassi is currently unavailable.');
    expect(el.textContent).toContain('Dish 12 no longer exists.');
  });

  it('lists field messages unless the form shows them inline', async () => {
    const withFields = make('validation', 400, { Email: ['Enter a valid email.'] });
    const fixture = TestBed.createComponent(ErrorBannerComponent);
    fixture.componentRef.setInput('error', withFields);
    await fixture.whenStable();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('Enter a valid email.');

    fixture.componentRef.setInput('showFieldErrors', false);
    await fixture.whenStable();
    expect((fixture.nativeElement as HTMLElement).textContent).not.toContain('Enter a valid email.');
  });

  it('emits retry when the button is pressed', async () => {
    const fixture = TestBed.createComponent(ErrorBannerComponent);
    fixture.componentRef.setInput('error', make('network', 0));
    await fixture.whenStable();
    let retried = 0;
    fixture.componentInstance.retry.subscribe(() => retried++);

    (fixture.nativeElement as HTMLElement).querySelector('button')!.click();

    expect(retried).toBe(1);
  });
});
