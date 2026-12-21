import { Routes } from '@angular/router';

export const RESTAURANT_ROUTES: Routes = [
  {
    path: '',
    title: 'Restaurants · QuickBite',
    loadComponent: () => import('./restaurant-list.component').then((m) => m.RestaurantListComponent),
  },
  {
    // The menu page belongs to the menu feature but lives under /restaurants/:id.
    path: ':id',
    title: 'Menu · QuickBite',
    loadComponent: () => import('../menu/restaurant-menu.component').then((m) => m.RestaurantMenuComponent),
  },
];
