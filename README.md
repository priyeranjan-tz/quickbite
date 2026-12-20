# QuickBite

Backend API for a food-ordering platform: customers order from local restaurants, and restaurants fulfil those orders.
Built for the QuickBite capstone assignment (Sprint 1 + Sprint 2, all 16 user stories) with **.NET 10, ASP.NET Core, EF Core and PostgreSQL**.

| | |
|---|---|
| Stories | US-01 to US-16 - every acceptance criterion is covered by an automated test **and** by a request in [`QuickBite.http`](QuickBite.http) |
| Tests | 176 unit tests + 145 integration tests (real PostgreSQL in Docker) |
| Database | PostgreSQL 17, schema managed only by EF Core migrations |

---

## 1. Run it from a fresh clone

**You need:** [.NET 10 SDK](https://dotnet.microsoft.com/download) and Docker (Docker Desktop, Rancher Desktop, ...).

```bash
git clone <this repository> quickbite
cd quickbite

docker compose up -d --wait          # PostgreSQL 17 on localhost:5433, waits until it is healthy
dotnet run --project src/QuickBite.Api
```

On first start the API (in the `Development` environment, which `dotnet run` uses) **applies all migrations and inserts sample data**:
5 restaurants in 3 cities (one closed), 25 dishes (one unavailable) and 3 customers. Starting it again never duplicates the sample data.

| What | Where |
|---|---|
| API | <http://localhost:5080> |
| Interactive docs (Scalar) | <http://localhost:5080/scalar/v1> |
| OpenAPI document | <http://localhost:5080/openapi/v1.json> |
| Request collection | [`QuickBite.http`](QuickBite.http) - open in Visual Studio or VS Code (REST Client) and run top to bottom |

> **Why port 5433?** So the container does not clash with a PostgreSQL you may already run on 5432.
> To use another database, change `ConnectionStrings:QuickBite` (or set the environment variable `ConnectionStrings__QuickBite`).

Reset everything to a pristine database: `docker compose down -v && docker compose up -d --wait`, then run the API again.

### Sample data you can use straight away

| | Ids |
|---|---|
| Restaurants | 1 Spice Route (Bengaluru, open) - 2 Dosa Corner (Bengaluru, open) - 3 Bombay Bites (Mumbai, open) - 4 Delhi Darbar (Delhi, open) - **5 Midnight Pizzeria (Mumbai, closed)** |
| Dishes | 1-7 Spice Route (**7 Mango Lassi is unavailable**) - 8-12 Dosa Corner - 13-17 Bombay Bites - 18-22 Delhi Darbar - 23-25 Midnight Pizzeria |
| Customers | 1 Asha Verma - 2 Rohan Mehta - 3 Priya Nair |

---

## 2. Run the tests

```bash
dotnet test                          # everything
dotnet test tests/QuickBite.UnitTests          # fast, no Docker needed
dotnet test tests/QuickBite.IntegrationTests   # needs Docker
```

* **Unit tests** (`tests/QuickBite.UnitTests`) - domain rules (delivery-fee boundaries, price snapshot, the whole status transition truth table, cancellation reason), request validation, paging, the services on an in-memory EF context, and the exception-to-status mapping.
* **Integration tests** (`tests/QuickBite.IntegrationTests`) - the real API (`WebApplicationFactory`) on top of a **throw-away PostgreSQL started by Testcontainers** (`postgres:17-alpine`, pulled automatically the first time), with the real migrations applied. They cover every story's acceptance criteria and every 400/404/409/422 outcome, plus:
  * **Race conditions** - customer cancels while the manager starts preparing, simultaneous sign-ups with one email: exactly one request wins, nobody gets a 500.
  * **One query per order view** (a SQL command counter proves US-11 AC3).
  * **Database guarantees** - order history cannot be deleted, inconsistent money is refused even if the application is bypassed.
  * **Sprint 2 upgrade** - builds a database exactly as Sprint 1 left it, fills it with data, applies the new migrations and checks nothing was lost (see section 6).

---

## 3. API at a glance

JSON in and out. Enums travel as **names** (`"MainCourse"`, `"OutForDelivery"`), never numbers. Money is plain JSON numbers in INR with 2 decimals.

| Story | Method and path | Notes |
|---|---|---|
| US-01 | `POST /api/restaurants` | `{name, city}` - 201 + `Location`; starts closed |
| US-02 | `GET /api/restaurants?city=&isOpen=&sortBy=name\|joinedAt&sortDirection=asc\|desc&page=&pageSize=` | paged; city match ignores case |
| US-03 | `GET /api/restaurants/{id}` | includes `availableDishCount` |
| US-04 | `PATCH /api/restaurants/{id}/open-status` | `{isOpen}` |
| US-05 | `POST /api/restaurants/{id}/dishes` | `{name, description?, price, category, isVegetarian?}` |
| US-06 | `PUT /api/restaurants/{id}/dishes/{dishId}` | same body and rules as adding |
| US-07 | `PATCH /api/restaurants/{id}/dishes/{dishId}/availability` | `{isAvailable}`; there is no delete |
| US-08, US-15 | `GET /api/restaurants/{id}/dishes?category=&maxPrice=&availableOnly=&vegetarianOnly=&sortBy=price\|name&sortDirection=&page=&pageSize=` | paged |
| US-09 | `POST /api/customers` | `{fullName, email, phone}` |
| US-10 | `POST /api/orders` | `{customerId, restaurantId, items:[{dishId, quantity}]}` |
| US-11 | `GET /api/orders/{id}` | full details, one SQL query |
| US-12 | `GET /api/customers/{id}/orders?status=&page=&pageSize=` | newest first, summaries only |
| US-13 | `PATCH /api/orders/{id}/status` | `{status}` - must be the next step |
| US-14, US-16 | `POST /api/orders/{id}/cancel` | `{reason}` (1-250 characters) - only while `Placed` |

Every list returns `{ items, page, pageSize, totalCount, totalPages }`. `pageSize` is 1-100 (default 20).

### Error outcomes and the 400 / 422 convention

All errors are RFC 9457 `application/problem+json`. Domain errors also carry a stable machine-readable `code` (for example `restaurant_closed`, `dishes_not_orderable`, `duplicate_email`, `invalid_status_transition`, `order_not_cancellable`), so clients never have to parse the English message.

| Status | When | Examples |
|---|---|---|
| **400** Bad request | The request itself is wrong - this can be told **from the request alone** | missing/malformed fields, price outside 0-10,000 or with more than 2 decimals, name too long, unsupported `sortBy`, page size over 100, 0 or more than 20 dishes, quantity outside 1-10, the same dish twice, missing or over-long cancellation reason |
| **404** Not found | The restaurant, customer, order (or dish under that restaurant) does not exist | |
| **409** Conflict | The request clashes with the current state | duplicate email (any letter case); a status change that skips a step, goes backwards or starts from a final status; cancelling an order that is no longer `Placed`; two simultaneous changes to one order |
| **422** Unprocessable | The request is well formed, but a **business rule** blocks it - this can only be told **after looking up** the restaurant or dishes | restaurant closed; a dish belongs to another restaurant, is unavailable or does not exist (the response lists each problem dish under `problemDishes` with its `reason`) |
| **500** | Anything unexpected | generic message only - details are logged, never returned |

> **The convention adopted for this assignment (as required by section 6 of the brief):** the stories only say "rejected" for the 400 and 422 cases. QuickBite uses **400 when the request is malformed or out of range on its own**, and **422 when the request is valid but a business rule blocks it after a lookup**. It is applied the same way everywhere: for example a quantity of 11 is a 400 (it is wrong whatever the data), while ordering an unavailable dish is a 422 (it depends on the dish).

Two judgement calls inside that convention:

* A dish id in an order that does not exist at all is reported as a problem dish (422, reason `NotFound`), because the stories reserve 404 for the restaurant, customer and order.
* The manager's status endpoint only moves an order **one step forward**. Asking it for `Cancelled`, `Placed`, the current status or a skipped step is a 409; cancelling is the customer's separate endpoint.

---

## 4. Design note

### The parts and why they are split this way

```
src/
  QuickBite.Domain          entities, enums, business exceptions        (depends on nothing)
  QuickBite.Application     use-case services, DTOs + validation, paging (depends on Domain)
  QuickBite.Infrastructure  EF Core + PostgreSQL, migrations, seed data  (depends on Application, Domain)
  QuickBite.Api             controllers, exception handler, Program.cs   (composition root)
tests/
  QuickBite.UnitTests
  QuickBite.IntegrationTests
```

* **Domain** holds the rules that make QuickBite *QuickBite*: `Order.Place` (restaurant open? dishes valid? snapshot names and prices, work out subtotal / fee / total), `Order.AdvanceTo` / `Order.Cancel` (the lifecycle state machine) and `DeliveryFeePolicy`. They are plain C# with no database or web types, so they are tested exhaustively in milliseconds and cannot be bypassed by a controller.
* **Application** orchestrates a use case: load what is needed, ask the domain to apply the rules, save, log. It sees the database only through `IQuickBiteDbContext`, so it knows nothing about Npgsql or migrations. DTOs and their validation attributes live here too.
* **Infrastructure** is everything that talks to PostgreSQL. It can be swapped or upgraded without touching a rule.
* **Api** is deliberately thin: controllers are one-liners that call a service. There is **no try/catch in any controller** - one `IExceptionHandler` (`GlobalExceptionHandler`) maps `NotFoundException` to 404, `ConflictException` to 409, `BusinessRuleException` to 422 and everything else to 500 (logged with `LogError`, never leaked).

### Decisions worth knowing about

* **An order is a financial record.** `order_items` stores its own copy of the dish name, unit price and line total. Editing or renaming a dish later cannot change an order (US-06 AC2), and a test proves it. The order stores subtotal, fee and total; a database `CHECK` guarantees `total = subtotal + fee` and `line total = price x quantity`.
* **Money** is `decimal` end to end and `numeric(12,2)` in the database - never `double`. Prices with more than 2 decimals are rejected (400) rather than silently rounded.
* **Order history is permanent.** All foreign keys from orders to customers, restaurants and dishes are `ON DELETE RESTRICT`, dishes are never deleted (only switched unavailable), and the API has no delete endpoints. Even a manual `DELETE` of a customer or restaurant that has orders is refused by PostgreSQL (tested).
* **Case-insensitive unique email** is enforced by a unique index on a normalised (lower-case) column - so it holds even when two sign-ups race. The friendly pre-check gives a nice message; the index is the guarantee, and its violation is translated into the same 409.
* **No lost updates.** `orders` uses PostgreSQL's `xmin` as an optimistic-concurrency token. If a customer cancels while the manager starts preparing, exactly one succeeds and the other gets 409.
* **Paging** is one generic `PagedResult<T>` plus one `IQueryable<T>` extension (`ToPagedResultAsync`), used by all three list endpoints. Every list has a deterministic `ORDER BY` with the id as tie-breaker so pages never overlap or skip rows.
* **One query per order.** `GET /api/orders/{id}` projects the order, restaurant, customer and all lines in a single SQL statement; the history list projects summaries (including the dish count) and never loads lines.
* **Delivery fee is configuration** (`Delivery:Fee`, `Delivery:FreeDeliveryThreshold`, defaults 40 and 500), validated at start-up so a nonsense value stops the app rather than mis-charging customers.
* **Structured logging** uses `ILogger<T>` message templates: order placed (ids and amounts), status changed (from / to), unexpected errors (with the exception).
* **No authentication** (out of scope). "Platform admin", "restaurant manager" and "customer" are therefore the same open API; the paths are grouped by what each role does.

### Settings

| Key | Default | Meaning |
|---|---|---|
| `ConnectionStrings:QuickBite` | `Host=localhost;Port=5433;...` | PostgreSQL connection |
| `Delivery:Fee` | `40` | delivery fee (INR) below the threshold |
| `Delivery:FreeDeliveryThreshold` | `500` | dishes subtotal from which delivery is free |
| `Database:MigrateOnStartup` | `false` (`true` in Development) | apply pending migrations when the API starts |
| `Database:SeedSampleData` | `false` (`true` in Development) | insert sample data into an **empty** database |

Any key can be overridden with an environment variable, for example `Delivery__Fee=25`.

---

## 5. Story map

| Story | Code | Main tests |
|---|---|---|
| US-01 to US-04 | `Restaurants/RestaurantService`, `RestaurantsController` | `RestaurantEndpointsTests`, `RestaurantServiceTests` |
| US-05 to US-08, US-15 | `Menu/MenuService`, `DishesController`, `Dish` | `MenuEndpointsTests`, `VegetarianDishesTests`, `MenuServiceTests` |
| US-09 | `Customers/CustomerService`, `CustomersController` | `CustomerEndpointsTests`, `CustomerServiceTests` |
| US-10, US-11 | `Order.Place`, `DeliveryFeePolicy`, `Orders/OrderService` | `PlaceOrderTests`, `DeliveryFeeConfigurationTests`, `OrderPlacementTests`, `DeliveryFeePolicyTests` |
| US-12 | `OrderService.GetHistoryAsync` | `OrderLifecycleTests` (history), `OrderServiceTests` |
| US-13, US-14, US-16 | `Order.AdvanceTo`, `Order.Cancel` | `OrderLifecycleTests` (unit + integration), `CancellationReasonTests` |
| Non-functional | `GlobalExceptionHandler`, `Paging.cs`, `ILogger<T>` in services | `GlobalExceptionHandlerTests`, `PagingTests`, `ErrorHandlingAndPersistenceTests` |

---

## 6. Sprint 2: upgrading a live database

Sprint 2 treats Sprint 1 as already in production, so the schema is changed **only through migrations** and existing rows are kept.

| Migration | Change | What happens to existing data |
|---|---|---|
| `InitialCreate`, `AddCustomersAndOrders` | Sprint 1 schema | - |
| `AddDishIsVegetarian` | `dishes."IsVegetarian"` `boolean NOT NULL DEFAULT false` | every existing dish becomes "not vegetarian" (US-15 AC2) |
| `AddOrderCancellationDetails` | `orders."CancellationReason"` (250) and `"CancelledAt"`, both **nullable**; a `CHECK` allows them only on cancelled orders | orders cancelled earlier keep a `NULL` reason and time and stay valid (US-16 AC4) |

Two backwards-compatibility details: `isVegetarian` is optional on edit (leaving it out keeps the current value, so an old client cannot silently un-mark a dish), and a cancel request with no body at all is answered with a 400 for the missing reason, as the story requires.

**See an upgrade on real data** (git tags mark the end of each sprint):

```bash
docker compose down -v && docker compose up -d --wait
git checkout sprint-1
dotnet run --project src/QuickBite.Api      # Sprint 1 schema + sample data; place and cancel some orders, then stop it
git checkout sprint-2                       # or: git checkout main
dotnet run --project src/QuickBite.Api      # log: "Applying 2 pending migration(s)" - the same data, upgraded in place
```

The `Sprint2UpgradeTests` integration tests automate the same thing against a real PostgreSQL.

### Adding a migration later

```bash
dotnet tool install --global dotnet-ef      # once
dotnet ef migrations add <Name> -p src/QuickBite.Infrastructure -s src/QuickBite.Api -o Persistence/Migrations
```

---

## 7. Known limits and assumptions

* "Number of dishes" in the order history is the number of **different dishes** (order lines), not the sum of quantities.
* Restaurant details can be set when onboarding; there is no story for editing a restaurant's name or city afterwards, so there is no endpoint for it.
* A restaurant is matched to its city by **case-insensitive equality** (`pune` finds `Pune`), not by prefix or fuzzy search.
* Times are stored and returned in UTC.
* HTTP only (no TLS) in development, since there is no authentication or sensitive traffic in scope.
