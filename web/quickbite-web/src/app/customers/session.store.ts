import { Injectable, signal } from '@angular/core';
import { readJson, removeKey, writeJson } from '../core/storage';
import { Customer, isCustomer } from './customer.models';

export const SESSION_KEY = 'quickbite.session';

interface StoredSession {
  customer: Customer;
}

function isStoredSession(value: unknown): value is StoredSession {
  return value !== null && typeof value === 'object' && isCustomer((value as Record<string, unknown>)['customer']);
}

/** Who is ordering. The API has no login (spec DR-006), so this is simply "the customer I chose". */
@Injectable({ providedIn: 'root' })
export class SessionStore {
  private readonly current = signal<Customer | null>(readJson(SESSION_KEY, isStoredSession)?.customer ?? null);

  readonly customer = this.current.asReadonly();

  signIn(customer: Customer): void {
    this.current.set(customer);
    writeJson(SESSION_KEY, { customer } satisfies StoredSession);
  }

  signOut(): void {
    this.current.set(null);
    removeKey(SESSION_KEY);
  }
}
