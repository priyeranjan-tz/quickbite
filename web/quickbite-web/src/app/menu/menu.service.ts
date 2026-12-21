import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../core/api-config';
import { PagedResult, toParams } from '../core/paged-result';
import { Dish, DishListQuery, DishRequest } from './menu.models';

@Injectable({ providedIn: 'root' })
export class MenuService {
  private readonly http = inject(HttpClient);
  private readonly api = inject(API_BASE_URL);

  private url(restaurantId: number): string {
    return `${this.api}/restaurants/${restaurantId}/dishes`;
  }

  /** US-08 and US-15 (vegetarian filter). */
  list(restaurantId: number, query: DishListQuery): Observable<PagedResult<Dish>> {
    return this.http.get<PagedResult<Dish>>(this.url(restaurantId), { params: toParams(query) });
  }

  get(restaurantId: number, dishId: number): Observable<Dish> {
    return this.http.get<Dish>(`${this.url(restaurantId)}/${dishId}`);
  }

  /** US-05. */
  add(restaurantId: number, body: DishRequest): Observable<Dish> {
    return this.http.post<Dish>(this.url(restaurantId), body);
  }

  /** US-06. */
  update(restaurantId: number, dishId: number, body: DishRequest): Observable<Dish> {
    return this.http.put<Dish>(`${this.url(restaurantId)}/${dishId}`, body);
  }

  /** US-07: dishes are taken off sale, never deleted. */
  setAvailability(restaurantId: number, dishId: number, isAvailable: boolean): Observable<Dish> {
    return this.http.patch<Dish>(`${this.url(restaurantId)}/${dishId}/availability`, { isAvailable });
  }
}
