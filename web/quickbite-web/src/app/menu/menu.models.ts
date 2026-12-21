import { SortDirection } from '../restaurants/restaurant.models';

export type DishCategory = 'Starter' | 'MainCourse' | 'Dessert' | 'Beverage';

export const DISH_CATEGORIES: readonly DishCategory[] = ['Starter', 'MainCourse', 'Dessert', 'Beverage'];

export const CATEGORY_LABELS: Record<DishCategory, string> = {
  Starter: 'Starter',
  MainCourse: 'Main course',
  Dessert: 'Dessert',
  Beverage: 'Beverage',
};

export interface Dish {
  id: number;
  restaurantId: number;
  name: string;
  description: string | null;
  price: number;
  category: DishCategory;
  isAvailable: boolean;
  isVegetarian: boolean;
}

export interface DishRequest {
  name: string;
  description?: string | null;
  price: number;
  category: DishCategory;
  isVegetarian?: boolean;
}

export type DishSortField = 'Name' | 'Price';

export interface DishListQuery {
  category?: DishCategory;
  maxPrice?: number;
  availableOnly?: boolean;
  vegetarianOnly?: boolean;
  sortBy?: DishSortField;
  sortDirection?: SortDirection;
  page?: number;
  pageSize?: number;
}
