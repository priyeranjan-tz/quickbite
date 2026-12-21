import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { API_BASE_URL } from '../core/api-config';
import { Customer } from './customer.models';

@Injectable({ providedIn: 'root' })
export class CustomerService {
  private readonly http = inject(HttpClient);
  private readonly base = `${inject(API_BASE_URL)}/customers`;

  /** US-09. */
  signUp(body: { fullName: string; email: string; phone: string }): Observable<Customer> {
    return this.http.post<Customer>(this.base, body);
  }

  get(id: number): Observable<Customer> {
    return this.http.get<Customer>(`${this.base}/${id}`);
  }
}
