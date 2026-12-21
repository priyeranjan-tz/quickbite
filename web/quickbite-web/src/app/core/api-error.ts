import { HttpErrorResponse } from '@angular/common/http';

export type ApiErrorKind = 'validation' | 'not-found' | 'conflict' | 'business-rule' | 'server' | 'network';

export interface ProblemDish {
  dishId: number;
  name: string | null;
  reason: 'NotFound' | 'BelongsToAnotherRestaurant' | 'Unavailable';
}

/** Every failed API call reaches a component as one of these (spec: Resilience policy). */
export class ApiError extends Error {
  constructor(
    readonly kind: ApiErrorKind,
    readonly status: number,
    readonly title: string,
    readonly detail: string,
    readonly code: string | undefined,
    readonly fieldErrors: Record<string, string[]>,
    readonly problemDishes: ProblemDish[],
  ) {
    super(detail || title);
    this.name = 'ApiError';
  }

  /** The first message for a form field, or null. Field names are matched case-insensitively. */
  fieldError(field: string): string | null {
    const wanted = field.toLowerCase();
    for (const [key, messages] of Object.entries(this.fieldErrors)) {
      if (key.toLowerCase() === wanted && messages.length > 0) return messages[0];
    }
    return null;
  }

  /** Every field message, for screens that have no per-field display. */
  get allFieldMessages(): string[] {
    return Object.values(this.fieldErrors).flat();
  }

  /** For a screen that can tell on its own that the thing cannot exist (e.g. a malformed id in the URL). */
  static notFound(detail: string): ApiError {
    return new ApiError('not-found', 404, 'Not found', detail, undefined, {}, []);
  }

  static from(response: HttpErrorResponse): ApiError {
    const body =
      response.error !== null && typeof response.error === 'object'
        ? (response.error as Record<string, unknown>)
        : {};
    const title = typeof body['title'] === 'string' ? body['title'] : '';
    const detail = typeof body['detail'] === 'string' ? body['detail'] : '';
    const code = typeof body['code'] === 'string' ? body['code'] : undefined;

    const fieldErrors: Record<string, string[]> = {};
    const errors = body['errors'];
    if (errors !== null && typeof errors === 'object') {
      for (const [key, value] of Object.entries(errors as Record<string, unknown>)) {
        if (Array.isArray(value)) {
          fieldErrors[key] = value.filter((m): m is string => typeof m === 'string');
        }
      }
    }

    const problemDishes = Array.isArray(body['problemDishes']) ? (body['problemDishes'] as ProblemDish[]) : [];

    if (response.status === 0) {
      return new ApiError(
        'network',
        0,
        'Cannot reach the server',
        'The server could not be reached. Check that the API is running and try again.',
        undefined,
        {},
        [],
      );
    }

    switch (response.status) {
      case 400:
        return new ApiError(
          'validation',
          400,
          title || 'Invalid request',
          detail ||
            (Object.keys(fieldErrors).length > 0
              ? 'Please correct the highlighted fields.'
              : title || 'The request was not valid.'),
          code,
          fieldErrors,
          problemDishes,
        );
      case 404:
        return new ApiError('not-found', 404, title || 'Not found', detail || 'That item does not exist.', code, fieldErrors, problemDishes);
      case 409:
        return new ApiError('conflict', 409, title || 'Conflict', detail || 'That conflicts with the current state.', code, fieldErrors, problemDishes);
      case 422:
        return new ApiError('business-rule', 422, title || 'Not allowed', detail || 'That is not allowed right now.', code, fieldErrors, problemDishes);
      default:
        return new ApiError(
          'server',
          response.status,
          title || 'Server error',
          detail || 'Something went wrong on the server. Please try again later.',
          code,
          fieldErrors,
          problemDishes,
        );
    }
  }
}

/** Anything thrown into a component becomes an ApiError, so templates can rely on one shape. */
export function toApiError(error: unknown): ApiError {
  if (error instanceof ApiError) return error;
  const message = error instanceof Error ? error.message : 'Something went wrong.';
  return new ApiError('server', 0, 'Unexpected error', message, undefined, {}, []);
}
