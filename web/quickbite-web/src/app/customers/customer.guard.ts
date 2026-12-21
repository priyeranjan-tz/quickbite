import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { SessionStore } from './session.store';

/** FR-10: pages that need a customer send the visitor to sign-up and bring them back afterwards. */
export const customerGuard: CanActivateFn = (_route, state) => {
  if (inject(SessionStore).customer() !== null) return true;
  return inject(Router).createUrlTree(['/signup'], { queryParams: { returnUrl: state.url } });
};
