import { Routes } from '@angular/router';

export const CUSTOMER_ROUTES: Routes = [
  {
    path: '',
    title: 'Sign up · QuickBite',
    loadComponent: () => import('./signup.component').then((m) => m.SignUpComponent),
  },
];
