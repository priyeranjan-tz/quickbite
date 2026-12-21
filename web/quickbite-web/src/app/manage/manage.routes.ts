import { Routes } from '@angular/router';

export const MANAGE_ROUTES: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'restaurants' },
  {
    path: 'restaurants',
    title: 'Manage restaurants · QuickBite',
    loadComponent: () => import('./manage-restaurants.component').then((m) => m.ManageRestaurantsComponent),
  },
  {
    path: 'restaurants/:id/menu',
    title: 'Manage menu · QuickBite',
    loadComponent: () => import('./manage-menu.component').then((m) => m.ManageMenuComponent),
  },
  {
    path: 'orders',
    title: 'Manage orders · QuickBite',
    loadComponent: () => import('./manage-order.component').then((m) => m.ManageOrderComponent),
  },
];
