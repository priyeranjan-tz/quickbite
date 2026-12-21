import { Routes } from '@angular/router';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'restaurants' },
  { path: 'restaurants', loadChildren: () => import('./restaurants/restaurants.routes').then((m) => m.RESTAURANT_ROUTES) },
  { path: 'signup', loadChildren: () => import('./customers/customers.routes').then((m) => m.CUSTOMER_ROUTES) },
  { path: 'cart', loadChildren: () => import('./orders/orders.routes').then((m) => m.CART_ROUTES) },
  { path: 'orders', loadChildren: () => import('./orders/orders.routes').then((m) => m.ORDER_ROUTES) },
  { path: 'manage', loadChildren: () => import('./manage/manage.routes').then((m) => m.MANAGE_ROUTES) },
  {
    path: '**',
    title: 'Not found · QuickBite',
    loadComponent: () => import('./shared/not-found.component').then((m) => m.NotFoundComponent),
  },
];
