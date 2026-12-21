export interface Customer {
  id: number;
  fullName: string;
  email: string;
  phone: string;
  joinedAt: string;
}

export function isCustomer(value: unknown): value is Customer {
  if (value === null || typeof value !== 'object') return false;
  const c = value as Record<string, unknown>;
  return (
    typeof c['id'] === 'number' &&
    typeof c['fullName'] === 'string' &&
    typeof c['email'] === 'string' &&
    typeof c['phone'] === 'string' &&
    typeof c['joinedAt'] === 'string'
  );
}
