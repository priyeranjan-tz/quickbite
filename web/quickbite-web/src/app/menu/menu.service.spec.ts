import { TestBed } from '@angular/core/testing';
import { API, captureFailure, flushProblem, httpMock, httpTestProviders } from '../../testing/http-test';
import { MenuService } from './menu.service';

describe('MenuService', () => {
  let service: MenuService;
  const url = `${API}/restaurants/4/dishes`;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: httpTestProviders() });
    service = TestBed.inject(MenuService);
  });
  afterEach(() => httpMock().verify());

  it('sends every menu filter and the sort in the query string (FR-03)', () => {
    service
      .list(4, { category: 'Dessert', maxPrice: 300, availableOnly: true, vegetarianOnly: true, sortBy: 'Price', sortDirection: 'Desc', page: 3 })
      .subscribe();

    const req = httpMock().expectOne((r) => r.url === url);
    const p = req.request.params;
    expect(p.get('category')).toBe('Dessert');
    expect(p.get('maxPrice')).toBe('300');
    expect(p.get('availableOnly')).toBe('true');
    expect(p.get('vegetarianOnly')).toBe('true');
    expect(p.get('sortBy')).toBe('Price');
    expect(p.get('sortDirection')).toBe('Desc');
    expect(p.get('page')).toBe('3');
    req.flush({ items: [], page: 3, pageSize: 20, totalCount: 0, totalPages: 0 });
  });

  it('does not send the boolean filters when they are off', () => {
    service.list(4, { availableOnly: false, vegetarianOnly: false }).subscribe();

    const req = httpMock().expectOne((r) => r.url === url);
    expect(req.request.params.has('vegetarianOnly')).toBe(false);
    expect(req.request.params.has('availableOnly')).toBe(false);
    req.flush({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 });
  });

  it('reports 404 for an unknown restaurant as not-found', () => {
    const failure = captureFailure(service.list(4, {}));

    flushProblem(httpMock().expectOne((r) => r.url === url), 404);

    expect(failure.error?.kind).toBe('not-found');
  });

  it('gets one dish', () => {
    service.get(4, 9).subscribe();

    const req = httpMock().expectOne(`${url}/9`);
    expect(req.request.method).toBe('GET');
    req.flush({});
  });

  it('adds a dish with POST and the full body (FR-19)', () => {
    const body = { name: 'Paneer', description: null, price: 250, category: 'MainCourse' as const, isVegetarian: true };
    service.add(4, body).subscribe();

    const req = httpMock().expectOne(url);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual(body);
    req.flush({ id: 1 });
  });

  it('shows price errors from a 400 on add against the price field', () => {
    const failure = captureFailure(service.add(4, { name: 'X', price: 10.999, category: 'Starter' }));

    flushProblem(httpMock().expectOne(url), 400, { errors: { Price: ['Price can have at most 2 decimal places.'] } });

    expect(failure.error?.fieldError('price')).toBe('Price can have at most 2 decimal places.');
  });

  it('reports a 422 on add as a business-rule error', () => {
    const failure = captureFailure(service.add(4, { name: 'X', price: 5, category: 'Starter' }));

    flushProblem(httpMock().expectOne(url), 422, { title: 'Business rule violated', detail: 'Bad value.', code: 'invalid_value' });

    expect(failure.error?.kind).toBe('business-rule');
    expect(failure.error?.code).toBe('invalid_value');
  });

  it('edits a dish with PUT', () => {
    service.update(4, 9, { name: 'Paneer', price: 260, category: 'MainCourse' }).subscribe();

    const req = httpMock().expectOne(`${url}/9`);
    expect(req.request.method).toBe('PUT');
    req.flush({});
  });

  it('reports 404 when editing a dish that is not there', () => {
    const failure = captureFailure(service.update(4, 99, { name: 'X', price: 5, category: 'Starter' }));

    flushProblem(httpMock().expectOne(`${url}/99`), 404);

    expect(failure.error?.kind).toBe('not-found');
  });

  it('takes a dish off sale with PATCH, never DELETE', () => {
    service.setAvailability(4, 9, false).subscribe();

    const req = httpMock().expectOne(`${url}/9/availability`);
    expect(req.request.method).toBe('PATCH');
    expect(req.request.body).toEqual({ isAvailable: false });
    req.flush({});
  });
});
