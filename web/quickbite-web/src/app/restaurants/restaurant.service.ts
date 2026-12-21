import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../core/api-config';
import { PagedResult, toParams } from '../core/paged-result';
import { Restaurant, RestaurantListQuery } from './restaurant.models';

@Injectable({ providedIn: 'root' })
export class RestaurantService {
  private readonly http = inject(HttpClient);
  private readonly base = `${inject(API_BASE_URL)}/restaurants`;

  /** US-02. */
  list(query: RestaurantListQuery): Observable<PagedResult<Restaurant>> {
    return this.http.get<PagedResult<Restaurant>>(this.base, { params: toParams(query) });
  }

  /** US-03. */
  get(id: number): Observable<Restaurant> {
    return this.http.get<Restaurant>(`${this.base}/${id}`);
  }

  /** US-01. */
  create(body: { name: string; city: string }): Observable<Restaurant> {
    return this.http.post<Restaurant>(this.base, body);
  }

  /** US-04. */
  setOpenStatus(id: number, isOpen: boolean): Observable<Restaurant> {
    return this.http.patch<Restaurant>(`${this.base}/${id}/open-status`, { isOpen });
  }
}
