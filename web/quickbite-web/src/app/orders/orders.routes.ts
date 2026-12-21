import { Routes } from '@angular/router';
import { customerGuard } from '../customers/customer.guard';

/** Mounted at both /cart and /orders (see app.routes.ts). */
export const CART_ROUTES: Routes = [
  {
    path: '',
    title: 'Cart · QuickBite',
    loadComponent: () => import('./cart.component').then((m) => m.CartComponent),
  },
];

export const ORDER_ROUTES: Routes = [
  {
    path: '',
    title: 'My orders · QuickBite',
    canActivate: [customerGuard],
    loadComponent: () => import('./order-history.component').then((m) => m.OrderHistoryComponent),
  },
  {
    path: ':id',
    title: 'Order · QuickBite',
    loadComponent: () => import('./order-detail.component').then((m) => m.OrderDetailComponent),
  },
];
