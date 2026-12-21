import { InjectionToken } from '@angular/core';

/** Base URL of the QuickBite API. The API must list this app's origin in Cors:AllowedOrigins (spec DR-001). */
export const API_BASE_URL = new InjectionToken<string>('API_BASE_URL', {
  providedIn: 'root',
  factory: () => 'http://localhost:5080/api',
});
