# 001 — Storefront (Angular web app)

## Overview

The Storefront is the browser front end for the QuickBite API. A customer can sign up, browse restaurants and their menus, build a cart, place an order, follow it through its lifecycle and cancel it while it is still `Placed`. A restaurant manager can onboard a restaurant, open or close it, maintain its menu and move an order through the lifecycle. It is an Angular single-page app that talks to the existing QuickBite REST API (`/api/restaurants`, `/api/restaurants/{id}/dishes`, `/api/customers`, `/api/orders`) and holds no business rules of its own: the API is the source of truth.

## Changelog

| Version | Date       | Status  | Summary                                                                                        | Plan                                                                                                   |
| ------- | ---------- | ------- | ---------------------------------------------------------------------------------------------- | ------------------------------------------------------------------------------------------------------ |
| v1      | 2026-12-21 | shipped | Initial spec — customer ordering flow, restaurant manager screens, CORS on the API for the app | [2026-12-21T0827--01-storefront-v1](../../plans/001-storefront/2026-12-21T0827--01-storefront-v1.md)    |

## Business Scope

**Problem.** QuickBite exists only as an API. Nobody can order food without hand-written HTTP requests.

**Stakeholders.**

- *Customers* — want to find a restaurant, pick dishes and get an order placed with a clear price.
- *Restaurant managers* — want to open or close the restaurant, keep the menu current and progress orders.
- *Platform admin* — onboards restaurants.
- *The developer / reviewer* — needs a demonstrable end-to-end product on top of the Clean Architecture API.

**Success looks like.** A person who has never seen the API can sign up, order a meal and cancel it, and a manager can run a restaurant, using only the browser. Every failure the API can return (400, 404, 409, 422, 500, unreachable) is shown as a message the person can act on. The money shown always equals what the API computed.

## Out of Scope

- Authentication and authorisation. The API has none, so identity in the app is "the customer id I chose" and the manager screens are open to anyone who knows the URL. This is a demo limitation, not a design.
- Payments, addresses, delivery tracking, ratings, notifications.
- Deleting dishes, restaurants, customers or orders (the API forbids it by design).
- Listing all orders of a restaurant. The API has no such endpoint; managers act on an order by its id.
- Offline support, i18n, server-side rendering.
- Any change to API business rules.

## Functional Requirements

**Customer**

1. FR-01 — Users can browse restaurants, filter by city and by open-only, sort by name or joined date (ascending or descending) and page through the results.
2. FR-02 — The system shall show each restaurant's open or closed state and its number of available dishes, and shall not let a customer add dishes from a closed restaurant to the cart.
3. FR-03 — Users can open a restaurant's menu, filter it by category, vegetarian-only, available-only and maximum price, sort by name or price and page through it.
4. FR-04 — The system shall mark vegetarian dishes with a badge and unavailable dishes as unavailable, and shall not let a customer add an unavailable dish to the cart.
5. FR-05 — Users can add dishes to a cart, change a quantity between 1 and 10, and remove a dish; the cart holds dishes of one restaurant at a time and at most 20 different dishes.
6. FR-06 — Adding a dish from a different restaurant shall ask the user to confirm before the existing cart is replaced.
7. FR-07 — The cart shall survive a page reload and shall be emptied after a successful order and when the customer signs out.
8. FR-08 — Users can sign up with full name, email and a 10-digit phone number; the API's field errors are shown next to the matching fields and a duplicate email (409) is shown as a message on the email.
9. FR-09 — A returning user can continue as an existing customer by entering a customer id; an unknown id (404) is reported.
10. FR-10 — Checking out without a signed-in customer shall send the user to sign-up and return them to the cart afterwards.
11. FR-11 — Users can place an order from the cart; on success the system shows the order with the server's price snapshot, subtotal, delivery fee and total.
12. FR-12 — When placing an order is refused with 422 (closed restaurant, dish not orderable), the system shows the server's message, names the problem dishes it returns, and keeps the cart.
13. FR-13 — Users can see their order history, newest first, filter it by status and page through it.
14. FR-14 — Users can open one order and see its status, timestamps, lines (name, unit price, quantity, line total), subtotal, delivery fee, total and, when cancelled, the reason and time.
15. FR-15 — Users can cancel an order that is `Placed` by giving a reason of 1–250 characters; the cancel action is not offered for any other status.
16. FR-16 — When cancelling is refused with 409 (the order has already moved on), the system shows the message and reloads the order.

**Restaurant manager**

17. FR-17 — Managers can onboard a restaurant with a name and a city.
18. FR-18 — Managers can open or close a restaurant.
19. FR-19 — Managers can add a dish (name, description, price, category, vegetarian), edit it, and take it off sale or put it back on sale; dishes are never deleted.
20. FR-20 — Managers can look up an order by id and move it one step forward; only the next valid status is offered, and a 409 is shown as a message.

**Cross-cutting**

21. FR-21 — The system shall render every failure — 400, 404, 409, 422, 5xx and "cannot reach the server" — as a visible message; no request fails silently.
22. FR-22 — The system shall display money as INR with two decimals exactly as received from the API and shall not compute delivery fees or totals itself; the cart shows only a subtotal.
23. FR-23 — The system shall prevent a double submit: a button that sends a request is disabled until the response arrives.
24. FR-24 — The API shall accept cross-origin requests from the origins listed in `Cors:AllowedOrigins`, including on its error responses (404, 409, 422, 500), and from no other origin.

## Design Goals

**Ranked goals**

- DG-001 — Never misstate money or order state: show what the API returned and compute nothing the API owns.
- DG-002 — Keep the API the single source of truth for rules; client-side checks only mirror them for convenience and must never be the only guard.
- DG-003 — Make every failure visible and actionable, with the server's own wording when it has one.
- DG-004 — Use plain, current Angular (standalone components, signals, lazy routes, `HttpClient`) with the fewest dependencies that work.
- DG-005 — Be comfortably usable on a phone and a desktop.

**Trade-offs accepted**

- DG-001 costs a richer cart: the user does not see the delivery fee until the order exists.
- DG-002 costs some duplicated limits (quantity 1–10, reason ≤250) that must be kept in step with the API by hand.
- DG-003 costs extra UI states for every screen (loading, empty, error, retry).
- DG-004 costs us ready-made widgets: tables, pagers and dialogs are written by hand.
- DG-005 costs a little CSS effort and rules out dense desktop-only tables.

**Non-goals**

- Pixel-perfect branding, animation, dark mode.
- Optimising for thousands of rows in one view (every list is paged by the API).
- A reusable component library.

**Decision heuristics**

- When the spec is silent about a rule, ask what the API does and follow it.
- When a request fails, show `detail` from the ProblemDetails body; fall back to a generic message by status.
- When choosing between a client-side convenience and a server round trip for a rule, take the round trip.
- Prefer a signal in a service over a global store library; prefer a component-local signal over a service when only one screen needs it.
- Keep one component per screen and put shared pieces in `shared/`.

**Fitness signals**

- Placing an order of known dishes shows exactly the total the API returns.
- Every failure case in the API's `.http` collection has a visible counterpart in the app.
- `npm test` and `npm run build` pass without warnings.

## Constraints

- **API surface is fixed.** No auth, no endpoint to list a restaurant's orders, enums travel as strings, ids are integers, page size is at most 100.
- **Cross-origin.** The app is served from `http://localhost:4200` in development and the API from `http://localhost:5080`; the API must allow that origin (DR-001).
- **Money.** The API sends prices and totals as JSON numbers with at most two decimals. The cart subtotal is summed in integer paise to avoid floating-point drift.
- **Resilience policy.** The repository has no `CLAUDE.md`, so the failure-rendering policy is defined here (see *API Consumption*).
- **Tooling.** Node 22, npm, Angular current stable; tests run with the test runner the Angular CLI generates and are colocated `*.spec.ts` files.

## Decision Records

**DR-001 — CORS instead of a dev proxy.** Options: (a) an Angular dev-server proxy forwarding `/api`, no API change; (b) a CORS policy in the API. *Chosen: (b), by the human.* It works the same for a deployed front end on another origin and needs no proxy in production. Cost: a backend change, and CORS headers must survive the exception handler, which clears response headers — this is covered by an integration test (FR-24). Allowed origins are configuration (`Cors:AllowedOrigins`); with none configured, no cross-origin access is granted.

**DR-002 — The cart lives in the browser (`localStorage`).** Options: a server cart (the API has none) or in-memory only (lost on reload). *Chosen:* `localStorage`, cleared on sign-out and after an order.

**DR-003 — Signals in services, not NgRx.** The state is small: current customer and cart. Signals keep it readable.

**DR-004 — Manager screens in the same app under `/manage`.** One deployment, shared services. They are unprotected because the API has no auth; the Constraints and Out of Scope say so.

**DR-005 — No fee or total in the cart.** The delivery fee is API configuration. Re-implementing it in the browser would risk showing a price the API does not charge (DG-001).

**DR-006 — Customer identity is a chosen customer id.** With no login in the API, the app stores the signed-up (or entered) customer in `localStorage` and uses its id for orders and history.

**DR-007 — Managers find orders by id.** No list-by-restaurant endpoint exists; adding one is a separate API iteration.

**DR-008 — Visual theme follows the "Patient Detail" Figma reference.** The human asked for the look to be taken from a design in another project. Tokens read from its *Vitals / Order History* screen are used as CSS custom properties in `src/styles.css`: font Inter (400/500/600/700) at 12, 14, 16 and 18 px; primary `#5165F7` with tint `#E9EAFE` for active items; text `#111427`, `#363A5A`, `#5E617B`; borders `#E1E1ED` and `#C7C8DE`; page background `#F5F5F7`; success `#28B730`, danger `#CC372E`, warning `#F8B119`; radii 4 px, 8 px and pill; spacing 4/8/12/16/24; shadow `0 2px 4px rgba(0,0,0,.1)`. Only these tokens are borrowed, not the logo, copy or layout of that product. Inter is loaded from Google Fonts with a system-font fallback, so the app still works offline.

## Technical Design

### Routes & Entry Points

The app is a single page app with lazy-loaded feature route files (`<feature>.routes.ts`).

| Path                           | Feature     | Component                    | Guard            | Notes                                                    |
| ------------------------------ | ----------- | ---------------------------- | ---------------- | -------------------------------------------------------- |
| `/`                            | —           | redirect to `/restaurants`   | —                |                                                          |
| `/restaurants`                 | restaurants | `RestaurantListComponent`    | —                | query params: `city`, `open`, `sort`, `dir`, `page`      |
| `/restaurants/:id`             | menu        | `RestaurantMenuComponent`    | —                | query params: `category`, `veg`, `available`, `max`, `sort`, `dir`, `page`; 404 shows "restaurant not found" |
| `/signup`                      | customers   | `SignUpComponent`            | —                | `?returnUrl=` honoured after sign-up                     |
| `/cart`                        | orders      | `CartComponent`              | —                | checkout itself requires a customer (FR-10)              |
| `/orders`                      | orders      | `OrderHistoryComponent`      | `customerGuard`  | query params: `status`, `page`                           |
| `/orders/:id`                  | orders      | `OrderDetailComponent`       | —                | deep link; 404 shows "order not found"                   |
| `/manage/restaurants`          | manage      | `ManageRestaurantsComponent` | —                | onboard, open/close                                      |
| `/manage/restaurants/:id/menu` | manage      | `ManageMenuComponent`        | —                | add, edit, availability                                  |
| `/manage/orders`               | manage      | `ManageOrderComponent`       | —                | find by id, advance                                      |
| `**`                           | —           | `NotFoundComponent`          | —                |                                                          |

`customerGuard` (`CanActivateFn`) returns `true` when `SessionStore.customer()` is set, otherwise redirects to `/signup?returnUrl=<requested url>`.

### Component & Service Contracts

```ts
// core
export const API_BASE_URL: InjectionToken<string>;          // default 'http://localhost:5080/api'
export interface PagedResult<T> { items: T[]; page: number; pageSize: number; totalCount: number; totalPages: number; }
export class ApiError {                                       // produced by the error interceptor
  status: number;                                             // 0 = network error / unreachable
  title: string; detail: string;
  code?: string;                                              // ProblemDetails.code, e.g. 'restaurant_closed'
  fieldErrors: Record<string, string[]>;                      // 400 ValidationProblemDetails.errors
  problemDishes?: { dishId: number; name: string | null; reason: 'NotFound' | 'BelongsToAnotherRestaurant' | 'Unavailable' }[];  // 422 'dishes_not_orderable'
  kind: 'validation' | 'not-found' | 'conflict' | 'business-rule' | 'server' | 'network';
}

// restaurants
export interface Restaurant { id: number; name: string; city: string; isOpen: boolean; joinedAt: string; availableDishCount: number; }
export interface RestaurantListQuery { city?: string; isOpen?: boolean; sortBy?: 'Name' | 'JoinedAt'; sortDirection?: 'Asc' | 'Desc'; page?: number; pageSize?: number; }
@Injectable({ providedIn: 'root' }) export class RestaurantService {
  list(q: RestaurantListQuery): Observable<PagedResult<Restaurant>>;
  get(id: number): Observable<Restaurant>;
  create(body: { name: string; city: string }): Observable<Restaurant>;
  setOpenStatus(id: number, isOpen: boolean): Observable<Restaurant>;
}

// menu
export type DishCategory = 'Starter' | 'MainCourse' | 'Dessert' | 'Beverage';
export interface Dish { id: number; restaurantId: number; name: string; description: string | null; price: number; category: DishCategory; isAvailable: boolean; isVegetarian: boolean; }
export interface DishRequest { name: string; description?: string | null; price: number; category: DishCategory; isVegetarian?: boolean; }
export interface DishListQuery { category?: DishCategory; maxPrice?: number; availableOnly?: boolean; vegetarianOnly?: boolean; sortBy?: 'Name' | 'Price'; sortDirection?: 'Asc' | 'Desc'; page?: number; pageSize?: number; }
@Injectable({ providedIn: 'root' }) export class MenuService {
  list(restaurantId: number, q: DishListQuery): Observable<PagedResult<Dish>>;
  get(restaurantId: number, dishId: number): Observable<Dish>;
  add(restaurantId: number, body: DishRequest): Observable<Dish>;
  update(restaurantId: number, dishId: number, body: DishRequest): Observable<Dish>;
  setAvailability(restaurantId: number, dishId: number, isAvailable: boolean): Observable<Dish>;
}

// customers
export interface Customer { id: number; fullName: string; email: string; phone: string; joinedAt: string; }
@Injectable({ providedIn: 'root' }) export class CustomerService {
  signUp(body: { fullName: string; email: string; phone: string }): Observable<Customer>;
  get(id: number): Observable<Customer>;
}
@Injectable({ providedIn: 'root' }) export class SessionStore {
  readonly customer: Signal<Customer | null>;
  signIn(customer: Customer): void;
  signOut(): void;
}

// orders
export type OrderStatus = 'Placed' | 'Preparing' | 'OutForDelivery' | 'Delivered' | 'Cancelled';
export interface OrderItem { dishId: number; dishName: string; unitPrice: number; quantity: number; lineTotal: number; }
export interface Order { id: number; status: OrderStatus; restaurantId: number; restaurantName: string; customerId: number; customerName: string; placedAt: string; statusChangedAt: string; items: OrderItem[]; subtotal: number; deliveryFee: number; total: number; cancellationReason: string | null; cancelledAt: string | null; }
export interface OrderSummary { id: number; restaurantName: string; dishCount: number; total: number; status: OrderStatus; placedAt: string; }
@Injectable({ providedIn: 'root' }) export class OrderService {
  place(body: { customerId: number; restaurantId: number; items: { dishId: number; quantity: number }[] }): Observable<Order>;
  get(id: number): Observable<Order>;
  history(customerId: number, q: { status?: OrderStatus; page?: number; pageSize?: number }): Observable<PagedResult<OrderSummary>>;
  advance(id: number, status: OrderStatus): Observable<Order>;
  cancel(id: number, reason: string): Observable<Order>;
}
export interface CartLine { dishId: number; name: string; unitPrice: number; quantity: number; }
@Injectable({ providedIn: 'root' }) export class CartStore {
  readonly restaurantId: Signal<number | null>; readonly restaurantName: Signal<string | null>;
  readonly lines: Signal<CartLine[]>;
  readonly count: Signal<number>;                // total quantity
  readonly subtotalPaise: Signal<number>;        // integer arithmetic
  add(restaurant: { id: number; name: string }, dish: Dish): 'added' | 'needs-confirmation' | 'limit-reached';
  replaceWith(restaurant: { id: number; name: string }, dish: Dish): void;
  setQuantity(dishId: number, quantity: number): void;    // clamps to 1..10
  remove(dishId: number): void;
  clear(): void;
}
```

Significant components, with their `@Input()`/`@Output()` (routed page components take none; their inputs are route and query params):

```ts
// shared
PagerComponent        { @Input() page; @Input() totalPages; @Output() pageChange: EventEmitter<number>; }
ErrorBannerComponent  { @Input() error: ApiError | null; @Output() retry: EventEmitter<void>; }   // shows Retry for 'server' and 'network'
StatusBadgeComponent  { @Input() status: OrderStatus; }
DishFormComponent     { @Input() dish: Dish | null; @Input() saving: boolean; @Input() error: ApiError | null; @Output() save: EventEmitter<DishRequest>; @Output() cancelled: EventEmitter<void>; }
AppShellComponent     // header: nav, cart count, current customer, sign out
```

All components are standalone and use `ChangeDetectionStrategy.OnPush`; services use `providedIn: 'root'`. Inputs and outputs are written with the signal-based `input()` / `output()` functions, which are the current equivalents of `@Input()` / `@Output()`; routed pages receive their route and query params through `withComponentInputBinding()`.

### Client Persistence Schema

| Store          | Key                  | Shape                                                                                     | Tier         | Cleared                                              |
| -------------- | -------------------- | ----------------------------------------------------------------------------------------- | ------------ | ---------------------------------------------------- |
| `localStorage` | `quickbite.session`  | `{ "customer": { id, fullName, email, phone, joinedAt } }`                                | durable      | on sign-out                                          |
| `localStorage` | `quickbite.cart`     | `{ "restaurantId": number, "restaurantName": string, "lines": CartLine[] }`               | durable      | on sign-out, after a successful order, on clear cart |

A value that fails to parse or has the wrong shape is discarded, never thrown.

### API Consumption

Base URL is `API_BASE_URL`. Enums are sent and received as strings. Query keys are PascalCase-insensitive on the server; the app sends camelCase (`sortBy`, `sortDirection`, `page`, `pageSize`, `isOpen`, `city`, `category`, `maxPrice`, `availableOnly`, `vegetarianOnly`, `status`).

| Endpoint                                            | Service call                          | Failure modes rendered                                                                 |
| --------------------------------------------------- | ------------------------------------- | -------------------------------------------------------------------------------------- |
| `GET /restaurants`                                  | `RestaurantService.list`              | 400 → banner; 5xx / network → banner + Retry                                           |
| `GET /restaurants/{id}`                             | `RestaurantService.get`               | 404 → "Restaurant not found" page state; 5xx / network → banner + Retry               |
| `POST /restaurants`                                 | `RestaurantService.create`            | 400 → field errors; 5xx / network → banner                                             |
| `PATCH /restaurants/{id}/open-status`               | `RestaurantService.setOpenStatus`     | 404, 5xx, network → banner                                                             |
| `GET /restaurants/{id}/dishes`                      | `MenuService.list`                    | 404 → "Restaurant not found"; 400 → banner; 5xx / network → banner + Retry            |
| `GET /restaurants/{id}/dishes/{dishId}`             | `MenuService.get`                     | 404 → banner                                                                           |
| `POST /restaurants/{id}/dishes`                     | `MenuService.add`                     | 400 → field errors; 404 → banner; 422 → banner (`invalid_value`)                      |
| `PUT /restaurants/{id}/dishes/{dishId}`             | `MenuService.update`                  | 400 → field errors; 404 → banner; 422 → banner                                         |
| `PATCH /restaurants/{id}/dishes/{dishId}/availability` | `MenuService.setAvailability`      | 404 → banner                                                                           |
| `POST /customers`                                   | `CustomerService.signUp`              | 400 → field errors; 409 (`duplicate_email`) → message on the email field              |
| `GET /customers/{id}`                               | `CustomerService.get`                 | 404 → "No customer with that id"                                                       |
| `GET /customers/{id}/orders`                        | `OrderService.history`                | 404 → banner; 400 → banner; 5xx / network → banner + Retry                            |
| `POST /orders`                                      | `OrderService.place`                  | 400 → banner; 404 → banner; 422 → server message + problem dishes, cart kept; 5xx / network → banner, cart kept |
| `GET /orders/{id}`                                  | `OrderService.get`                    | 404 → "Order not found" page state; 5xx / network → banner + Retry                    |
| `PATCH /orders/{id}/status`                         | `OrderService.advance`                | 404 → banner; 409 (illegal transition, or `concurrent_update`) → banner, order reloaded |
| `POST /orders/{id}/cancel`                          | `OrderService.cancel`                 | 400 → message on the reason field; 409 → banner, order reloaded                       |

**Resilience policy.** The `ApiErrorInterceptor` converts every failed `HttpClient` call into an `ApiError` (status 0 → `network`; 400 → `validation`; 404 → `not-found`; 409 → `conflict`; 422 → `business-rule`; 5xx → `server`; anything else → `server`). Components never read `HttpErrorResponse` directly. A component shows `ErrorBannerComponent` for any error it does not handle inline. There are no automatic retries: writes are never retried (they are not idempotent) and reads are retried only when the user presses Retry.

### Component Diagram

```mermaid
flowchart LR
  subgraph Pages
    RL[RestaurantList] --> RM[RestaurantMenu]
    RM --> CartPage[Cart]
    CartPage --> SU[SignUp]
    CartPage --> OD[OrderDetail]
    OH[OrderHistory] --> OD
    MR[ManageRestaurants] --> MM[ManageMenu]
    MO[ManageOrder]
  end
  subgraph Services
    RS[RestaurantService]
    MS[MenuService]
    CS[CustomerService]
    OS[OrderService]
    Cart[(CartStore)]
    Session[(SessionStore)]
  end
  Interceptor[ApiErrorInterceptor]
  API[(QuickBite API)]
  RL --> RS
  RM --> MS
  RM --> Cart
  CartPage --> Cart
  CartPage --> OS
  SU --> CS
  SU --> Session
  OH --> OS
  OD --> OS
  MR --> RS
  MM --> MS
  MO --> OS
  RS --> Interceptor
  MS --> Interceptor
  CS --> Interceptor
  OS --> Interceptor
  Interceptor --> API
  Cart -. localStorage .-> Browser[(Browser storage)]
  Session -. localStorage .-> Browser
```

### State Machine

Order lifecycle as the UI offers it (the API enforces it; the UI only shows the allowed actions):

```mermaid
stateDiagram-v2
  [*] --> Placed
  Placed --> Preparing : manager advances
  Preparing --> OutForDelivery : manager advances
  OutForDelivery --> Delivered : manager advances
  Placed --> Cancelled : customer cancels with a reason
  Delivered --> [*]
  Cancelled --> [*]
```

Checkout, as one screen sees it:

```mermaid
stateDiagram-v2
  [*] --> Editing
  Editing --> NeedsCustomer : checkout, no customer
  NeedsCustomer --> Editing : signed up / signed in
  Editing --> Submitting : checkout, customer present
  Submitting --> Placed : 201 (cart cleared, go to order)
  Submitting --> Refused : 400 / 404 / 422 (cart kept)
  Submitting --> Failed : 5xx / network (cart kept)
  Refused --> Editing : user edits cart
  Failed --> Submitting : user presses Retry
```

Terminal states: `Placed` (checkout), `Delivered` and `Cancelled` (order).

### Events

None. The app emits no analytics and no cross-module callbacks in v1.

### Unit Tests

Colocated `*.spec.ts` next to the code, run with Vitest through `ng test`. Shared helpers live in `src/testing/` (`http-test.ts`, `fixtures.ts`).

- `core/api-error.interceptor.spec.ts` — every status in the resilience policy maps to the right `ApiError.kind`, fields, code and problem dishes.
- `orders/cart.store.spec.ts` — add, quantity clamping, 20-dish limit, other-restaurant confirmation, integer-paise subtotal (3 × 0.10 is exactly 0.30), persistence round trip, corrupt storage ignored, clear.
- `customers/session.store.spec.ts` — sign-in, sign-out, persistence, corrupt storage ignored.
- `customers/customer.guard.spec.ts` — allows a signed-in customer, redirects with `returnUrl` otherwise.
- `shared/pager.component.spec.ts` and `shared/error-banner.component.spec.ts` — pager limits and events; Retry shown only for server and network errors; problem dishes and field messages.
- `restaurants/restaurant-list.component.spec.ts` — open/closed and dish counts, filters and paging taken from the URL, nonsense in the URL ignored, empty and failure states.
- `menu/restaurant-menu.component.spec.ts` — vegetarian and unavailable markers, nothing addable from a closed restaurant, add to cart, confirmation before replacing a cart, not-found state.
- `orders/cart.component.spec.ts` — subtotal only, needs-customer redirect, no double submit, 422 keeps the cart and names the dishes, network failure keeps the cart, success clears it.
- `orders/order-history.component.spec.ts` — rows, status filter, empty state, no request without a customer.
- `orders/order-detail.component.spec.ts` — snapshot lines and totals, cancel offered only for `Placed`, reason required, 409 reloads, not-found and server-failure states.
- `customers/signup.component.spec.ts` — field errors from a 400 and the duplicate-email 409 appear on the right fields, existing-customer path, open-redirect guard.
- `manage/manage-order.component.spec.ts` — only the next status is offered, final states offer nothing, 409 refreshes the order.

### API Consumption Tests

Each endpoint above and each of its listed failure modes exercised through `HttpTestingController`, colocated with the calling service: `restaurants/restaurant.service.spec.ts`, `menu/menu.service.spec.ts`, `customers/customer.service.spec.ts`, `orders/order.service.spec.ts`. They assert method, URL, query string, request body and the mapped result or `ApiError`.

### Backend Change (FR-24)

`QuickBite.Api/Program.cs` registers a default CORS policy built from `Cors:AllowedOrigins` (any header, any method) and applies it for every response, including the error responses produced by `GlobalExceptionHandler`. `appsettings.Development.json` lists `http://localhost:4200`; `appsettings.json` lists none. Tested in `tests/QuickBite.IntegrationTests/CorsTests.cs`: allowed origin gets `Access-Control-Allow-Origin` on a 200, on a 404 and on a 422 and answers a preflight; another origin gets no CORS header.
