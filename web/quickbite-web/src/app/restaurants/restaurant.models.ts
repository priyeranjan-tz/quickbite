export interface Restaurant {
  id: number;
  name: string;
  city: string;
  isOpen: boolean;
  joinedAt: string;
  availableDishCount: number;
}

export type RestaurantSortField = 'Name' | 'JoinedAt';
export type SortDirection = 'Asc' | 'Desc';

export interface RestaurantListQuery {
  city?: string;
  isOpen?: boolean;
  sortBy?: RestaurantSortField;
  sortDirection?: SortDirection;
  page?: number;
  pageSize?: number;
}
