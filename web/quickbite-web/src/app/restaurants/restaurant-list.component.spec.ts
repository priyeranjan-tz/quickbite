import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { API, flushProblem, httpMock, httpTestProviders } from '../../testing/http-test';
import { Restaurant } from './restaurant.models';
import { RestaurantListComponent } from './restaurant-list.component';

describe('RestaurantListComponent', () => {
  const r = (id: number, name: string, isOpen: boolean, dishes: number): Restaurant => ({
    id, name, city: 'Pune', isOpen, joinedAt: '2026-01-01T00:00:00Z', availableDishCount: dishes,
  });
  const page = (items: Restaurant[], pageNo = 1, totalPages = 1) => ({ items, page: pageNo, pageSize: 9, totalCount: items.length, totalPages });
  const listUrl = (req: { url: string }) => req.url === `${API}/restaurants`;

  beforeEach(() => TestBed.configureTestingModule({ providers: [...httpTestProviders(), provideRouter([])] }));
  afterEach(() => httpMock().verify());

  function create(inputs: Record<string, string> = {}) {
    const fixture = TestBed.createComponent(RestaurantListComponent);
    for (const [name, value] of Object.entries(inputs)) fixture.componentRef.setInput(name, value);
    fixture.detectChanges(); // starts the request; whenStable() would wait for it
    return fixture;
  }

  it('shows each restaurant with its open state and available dishes (FR-01, FR-02)', async () => {
    const fixture = create();
    httpMock().expectOne(listUrl).flush(page([r(1, 'Spice Route', true, 6), r(2, 'Midnight Pizzeria', false, 3)]));
    await fixture.whenStable();

    const el = fixture.nativeElement as HTMLElement;
    expect(el.textContent).toContain('Spice Route');
    expect(el.textContent).toContain('6 dishes available');
    expect(el.querySelectorAll('.badge-open').length).toBe(1);
    expect(el.querySelectorAll('.badge-closed').length).toBe(1);
    expect(el.querySelectorAll('a[href="/restaurants/1"]').length).toBe(1);
  });

  it('asks the API for the filters, sort and page in the URL (FR-01)', async () => {
    const fixture = create({ city: ' Pune ', open: 'true', sort: 'JoinedAt', dir: 'Desc', page: '2' });

    const req = httpMock().expectOne(listUrl);
    expect(req.request.params.get('city')).toBe('Pune');
    expect(req.request.params.get('isOpen')).toBe('true');
    expect(req.request.params.get('sortBy')).toBe('JoinedAt');
    expect(req.request.params.get('sortDirection')).toBe('Desc');
    expect(req.request.params.get('page')).toBe('2');
    req.flush(page([], 2, 2));
    await fixture.whenStable();
  });

  it('ignores nonsense in the URL instead of sending it on', async () => {
    const fixture = create({ sort: 'DROP TABLE', dir: 'sideways', page: '-4', open: 'maybe' });

    const req = httpMock().expectOne(listUrl);
    expect(req.request.params.get('sortBy')).toBe('Name');
    expect(req.request.params.get('sortDirection')).toBe('Asc');
    expect(req.request.params.get('page')).toBe('1');
    expect(req.request.params.has('isOpen')).toBe(false);
    req.flush(page([]));
    await fixture.whenStable();
  });

  it('says so when nothing matches', async () => {
    const fixture = create({ city: 'Atlantis' });
    httpMock().expectOne(listUrl).flush(page([]));
    await fixture.whenStable();

    expect((fixture.nativeElement as HTMLElement).textContent).toContain('No restaurants match');
  });

  it('shows a failure with Try again, and trying again asks the API again (FR-21)', async () => {
    const fixture = create();
    flushProblem(httpMock().expectOne(listUrl), 500);
    await fixture.whenStable();
    const el = fixture.nativeElement as HTMLElement;

    const retry = Array.from(el.querySelectorAll<HTMLButtonElement>('button')).find((b) => /try again/i.test(b.textContent ?? ''))!;
    expect(retry).toBeDefined();
    retry.click();
    fixture.detectChanges();

    httpMock().expectOne(listUrl).flush(page([r(1, 'Spice Route', true, 6)]));
    await fixture.whenStable();
    expect(el.textContent).toContain('Spice Route');
  });
});
