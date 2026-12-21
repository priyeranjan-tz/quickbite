import { TestBed } from '@angular/core/testing';
import { API, captureFailure, flushProblem, httpMock, httpTestProviders } from '../../testing/http-test';
import { RestaurantService } from './restaurant.service';

describe('RestaurantService', () => {
  let service: RestaurantService;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: httpTestProviders() });
    service = TestBed.inject(RestaurantService);
  });
  afterEach(() => httpMock().verify());

  it('lists with filters, sort and paging in the query string (FR-01)', () => {
    let page: unknown;
    service
      .list({ city: 'Pune', isOpen: true, sortBy: 'JoinedAt', sortDirection: 'Desc', page: 2, pageSize: 9 })
      .subscribe((p) => (page = p));

    const req = httpMock().expectOne((r) => r.url === `${API}/restaurants`);
    expect(req.request.method).toBe('GET');
    expect(req.request.params.get('city')).toBe('Pune');
    expect(req.request.params.get('isOpen')).toBe('true');
    expect(req.request.params.get('sortBy')).toBe('JoinedAt');
    expect(req.request.params.get('sortDirection')).toBe('Desc');
    expect(req.request.params.get('page')).toBe('2');
    expect(req.request.params.get('pageSize')).toBe('9');
    req.flush({ items: [], page: 2, pageSize: 9, totalCount: 0, totalPages: 0 });
    expect(page).toEqual({ items: [], page: 2, pageSize: 9, totalCount: 0, totalPages: 0 });
  });

  it('leaves out filters that are not set so the API defaults apply', () => {
    service.list({}).subscribe();

    const req = httpMock().expectOne((r) => r.url === `${API}/restaurants`);
    expect(req.request.params.keys()).toEqual([]);
    req.flush({ items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 });
  });

  it('gets one restaurant, and reports 404 as not-found', () => {
    const failure = captureFailure(service.get(99));

    flushProblem(httpMock().expectOne(`${API}/restaurants/99`), 404, { title: 'Not found', detail: 'Restaurant 99 was not found.' });

    expect(failure.error?.kind).toBe('not-found');
  });

  it('creates a restaurant (FR-17)', () => {
    service.create({ name: 'Cafe', city: 'Pune' }).subscribe();

    const req = httpMock().expectOne(`${API}/restaurants`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ name: 'Cafe', city: 'Pune' });
    req.flush({ id: 1 });
  });

  it('reports a 400 on create with field errors', () => {
    const failure = captureFailure(service.create({ name: '', city: '' }));

    flushProblem(httpMock().expectOne(`${API}/restaurants`), 400, { errors: { Name: ['The Name field is required.'] } });

    expect(failure.error?.kind).toBe('validation');
    expect(failure.error?.fieldError('name')).toBe('The Name field is required.');
  });

  it('opens or closes a restaurant with PATCH (FR-18)', () => {
    service.setOpenStatus(3, false).subscribe();

    const req = httpMock().expectOne(`${API}/restaurants/3/open-status`);
    expect(req.request.method).toBe('PATCH');
    expect(req.request.body).toEqual({ isOpen: false });
    req.flush({ id: 3 });
  });

  it('reports a server failure on list as server', () => {
    const failure = captureFailure(service.list({}));

    flushProblem(httpMock().expectOne((r) => r.url === `${API}/restaurants`), 500);

    expect(failure.error?.kind).toBe('server');
  });
});
