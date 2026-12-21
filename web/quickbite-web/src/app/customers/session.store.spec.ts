import { TestBed } from '@angular/core/testing';
import { CUSTOMER } from '../../testing/fixtures';
import { SESSION_KEY, SessionStore } from './session.store';

describe('SessionStore', () => {
  function create(): SessionStore {
    TestBed.resetTestingModule();
    return TestBed.inject(SessionStore);
  }

  beforeEach(() => localStorage.clear());

  it('starts signed out', () => {
    expect(create().customer()).toBeNull();
  });

  it('signs in and remembers the customer across a reload', () => {
    create().signIn(CUSTOMER);

    expect(create().customer()).toEqual(CUSTOMER);
  });

  it('signs out and forgets the customer', () => {
    const session = create();
    session.signIn(CUSTOMER);

    session.signOut();

    expect(session.customer()).toBeNull();
    expect(localStorage.getItem(SESSION_KEY)).toBeNull();
    expect(create().customer()).toBeNull();
  });

  it('ignores corrupt stored data instead of crashing', () => {
    for (const bad of ['{{{', 'null', '{"customer":{"id":"seven"}}', '{"customer":null}']) {
      localStorage.setItem(SESSION_KEY, bad);
      expect(create().customer()).toBeNull();
    }
  });
});
