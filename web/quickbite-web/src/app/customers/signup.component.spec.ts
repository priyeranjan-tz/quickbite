import { TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { CUSTOMER } from '../../testing/fixtures';
import { API, flushProblem, httpMock, httpTestProviders } from '../../testing/http-test';
import { SessionStore } from './session.store';
import { SignUpComponent } from './signup.component';

describe('SignUpComponent', () => {
  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({ providers: [...httpTestProviders(), provideRouter([])] });
  });
  afterEach(() => httpMock().verify());

  async function render(returnUrl?: string) {
    const fixture = TestBed.createComponent(SignUpComponent);
    if (returnUrl) fixture.componentRef.setInput('returnUrl', returnUrl);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;
    const type = (selector: string, value: string) => {
      const input = el.querySelector<HTMLInputElement>(selector)!;
      input.value = value;
      input.dispatchEvent(new Event('input'));
      input.dispatchEvent(new Event('blur'));
    };
    const fill = (name = 'Asha Rao', email = 'asha@example.com', phone = '9876543210') => {
      type('input[formControlName="fullName"]', name);
      type('input[formControlName="email"]', email);
      type('input[formControlName="phone"]', phone);
    };
    const submit = () => el.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    return { fixture, el, fill, submit, router: TestBed.inject(Router) };
  }

  it('does not call the API while fields are invalid, and says what is wrong', async () => {
    const { fixture, el, fill, submit } = await render();

    fill('', 'not-an-email', '123');
    submit();
    await fixture.whenStable();

    httpMock().expectNone(`${API}/customers`);
    expect(el.textContent).toContain('This field is required.');
    expect(el.textContent).toContain('Enter a valid email address.');
    expect(el.textContent).toContain('Phone must be exactly 10 digits.');
  });

  it('signs up, remembers the customer and returns to where they came from (FR-08, FR-10)', async () => {
    const { fixture, fill, submit, router } = await render('/cart');
    const navigateByUrl = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);

    fill();
    submit();
    const req = httpMock().expectOne(`${API}/customers`);
    expect(req.request.body).toEqual({ fullName: 'Asha Rao', email: 'asha@example.com', phone: '9876543210' });
    req.flush(CUSTOMER);
    await fixture.whenStable();

    expect(TestBed.inject(SessionStore).customer()).toEqual(CUSTOMER);
    expect(navigateByUrl).toHaveBeenCalledWith('/cart');
  });

  it('never returns to another site (open-redirect guard)', async () => {
    const { fixture, fill, submit, router } = await render('//evil.example/steal');
    const navigateByUrl = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);

    fill();
    submit();
    httpMock().expectOne(`${API}/customers`).flush(CUSTOMER);
    await fixture.whenStable();

    expect(navigateByUrl).toHaveBeenCalledWith('/restaurants');
  });

  it("shows the API's field errors next to the matching fields (FR-08)", async () => {
    const { fixture, el, fill, submit } = await render();

    fill();
    submit();
    flushProblem(httpMock().expectOne(`${API}/customers`), 400, {
      title: 'One or more validation errors occurred.',
      errors: { Email: ['The Email field is not a valid e-mail address.'], Phone: ['Phone must be exactly 10 digits.'] },
    });
    await fixture.whenStable();

    const fieldErrors = Array.from(el.querySelectorAll('.field-error')).map((e) => e.textContent);
    expect(fieldErrors).toContain('The Email field is not a valid e-mail address.');
    expect(fieldErrors).toContain('Phone must be exactly 10 digits.');
    // Not repeated in the banner.
    expect(el.querySelector('.banner')).toBeNull();
  });

  it('puts a duplicate email (409) on the email field (FR-08)', async () => {
    const { fixture, el, fill, submit } = await render();

    fill();
    submit();
    flushProblem(httpMock().expectOne(`${API}/customers`), 409, {
      title: 'Conflict',
      detail: "A customer with email 'asha@example.com' already exists.",
      code: 'duplicate_email',
    });
    await fixture.whenStable();

    const emailLabel = el.querySelector('input[formControlName="email"]')!.closest('label')!;
    expect(emailLabel.textContent).toContain('already exists');
  });

  it('lets a returning customer continue by id (FR-09)', async () => {
    const { fixture, el, router } = await render();
    const navigateByUrl = vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    Array.from(el.querySelectorAll<HTMLButtonElement>('button')).find((b) => /already have an account/i.test(b.textContent ?? ''))!.click();
    await fixture.whenStable();

    const input = el.querySelector<HTMLInputElement>('input[type="number"]')!;
    input.value = '7';
    input.dispatchEvent(new Event('input'));
    el.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    httpMock().expectOne(`${API}/customers/7`).flush(CUSTOMER);
    await fixture.whenStable();

    expect(TestBed.inject(SessionStore).customer()?.id).toBe(7);
    expect(navigateByUrl).toHaveBeenCalledWith('/restaurants');
  });

  it('reports an unknown customer id (FR-09)', async () => {
    const { fixture, el } = await render();
    Array.from(el.querySelectorAll<HTMLButtonElement>('button')).find((b) => /already have an account/i.test(b.textContent ?? ''))!.click();
    await fixture.whenStable();

    const input = el.querySelector<HTMLInputElement>('input[type="number"]')!;
    input.value = '404';
    input.dispatchEvent(new Event('input'));
    el.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    flushProblem(httpMock().expectOne(`${API}/customers/404`), 404, { title: 'Not found' });
    await fixture.whenStable();

    expect(el.textContent).toContain('No customer with that id.');
    expect(TestBed.inject(SessionStore).customer()).toBeNull();
  });
});
