import { TestBed } from '@angular/core/testing';
import { ActivatedRouteSnapshot, Router, RouterStateSnapshot, UrlTree, provideRouter } from '@angular/router';
import { CUSTOMER } from '../../testing/fixtures';
import { customerGuard } from './customer.guard';
import { SessionStore } from './session.store';

describe('customerGuard', () => {
  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({ providers: [provideRouter([])] });
  });

  function run(url: string): boolean | UrlTree {
    return TestBed.runInInjectionContext(() =>
      customerGuard({} as ActivatedRouteSnapshot, { url } as RouterStateSnapshot),
    ) as boolean | UrlTree;
  }

  it('lets a signed-in customer through (FR-10)', () => {
    TestBed.inject(SessionStore).signIn(CUSTOMER);

    expect(run('/orders')).toBe(true);
  });

  it('sends a visitor to sign-up and remembers where they were going (FR-10)', () => {
    const result = run('/orders?status=Placed');

    expect(result).toBeInstanceOf(UrlTree);
    const tree = result as UrlTree;
    expect(TestBed.inject(Router).serializeUrl(tree)).toBe('/signup?returnUrl=%2Forders%3Fstatus%3DPlaced');
  });
});
