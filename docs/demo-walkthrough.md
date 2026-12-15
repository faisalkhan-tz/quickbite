# QuickBite: 15-minute demo and code walkthrough

A timed script for the demo with the reviewer. It runs on the sample data, so the ids and amounts below are
exact on a fresh database.

| Time | Part | What the reviewer sees |
| --- | --- | --- |
| 0:00–1:00 | 1. What was built | The problem and the 16 stories in one minute |
| 1:00–3:00 | 2. Fresh clone | Docker, migrations and sample data with two commands |
| 3:00–8:00 | 3. Live API | One order's whole life, plus the rules that reject bad requests |
| 8:00–13:00 | 4. Code walkthrough | Structure, where the rules live, error handling, paging, Sprint 2 |
| 13:00–15:00 | 5. Tests and wrap-up | The test suite running, then questions |

## Before the reviewer joins

1. Start Docker Desktop.
2. Reset the database so the ids below are exact: `docker compose down -v && docker compose up -d`.
3. Stop any running copy of the API.
4. Open in the IDE: [README.md](../README.md), [QuickBite.http](../QuickBite.http) and the files linked in part 4.
5. Optional: run `dotnet test QuickBite.slnx` once, so the first build is not part of the demo.

## 1. What was built (0:00–1:00)

> "QuickBite is the backend for a food-ordering platform: admins onboard restaurants, managers run their menus
> and move orders forward, and customers sign up, order and cancel. All 16 stories are done: 14 in Sprint 1,
> plus vegetarian dishes and cancellation reasons in Sprint 2, which upgrade the live database instead of
> recreating it. ASP.NET Core 10, EF Core 10, PostgreSQL 17, with unit and integration tests."

Show the GitHub repository briefly: the commit history and the `sprint-1` / `sprint-2` tags.

## 2. Fresh clone (1:00–3:00)

```bash
docker compose up -d
dotnet run --project src/QuickBite.Api
```

- Point at the startup log: the API applies every migration on startup
  ([Program.cs:40](../src/QuickBite.Api/Program.cs#L40)), so there is no separate database step.
- The browser opens the Scalar reference at http://localhost:5024/scalar/v1. Show the sidebar: every endpoint
  by name, with its story and error codes.
- The sample data: 4 restaurants, 16 dishes, 3 customers. Spice Hub (restaurant 1) is open; Sol Kadhi (dish 8)
  is off sale.

## 3. Live API (3:00–8:00)

Send these from Scalar, from [QuickBite.http](../QuickBite.http) or from the Postman collection. They tell one
story: an order is placed, priced correctly, protected from later price changes, moved forward, and refused
when someone breaks a rule.

| # | Request | Expect | Point to make |
| --- | --- | --- | --- |
| 1 | `GET /api/restaurants?city=Pune` | 200 | Filters, sorting and paging: `items`, `page`, `totalCount`, `totalPages` |
| 2 | `GET /api/restaurants/1/dishes?sortBy=price` | 200 | The menu, with `isVegetarian` on every dish (Sprint 2) |
| 3 | `POST /api/orders` with customer 1, restaurant 1, dish 2 × 1 and dish 4 × 2 | 201 | Subtotal ₹447 is below ₹500, so delivery is ₹40 and the total is ₹487 |
| 4 | Same order with dish 2 × 1 and dish 1 × 1 | 201 | Subtotal ₹598: delivery is free |
| 5 | `PUT /api/restaurants/1/dishes/2` with a price of 399, then `GET /api/orders/{id}` for the order from request 3 | 200, 200 | The order still says ₹349: lines are snapshots, so what a customer was charged never changes |
| 6 | `PATCH /api/orders/{id}/status` on the order from request 3, with `Delivered` | 409 | Skipping a step is a conflict |
| 7 | `PATCH` with `Preparing`, then `POST /api/orders/{id}/cancel` with a reason | 200, 409 | Once cooking starts, the customer can no longer cancel, and the message says why |
| 8 | `POST /api/orders/{id}/cancel` on the order from request 4, with no body | 400 | Sprint 2: a reason is required |
| 9 | Cancel that order with `{ "reason": "Ordered by mistake" }`, then `GET` it | 200, 200 | `cancellationReason` and `cancelledAt` are stored and shown |
| 10 | `POST /api/orders` for restaurant 2 with dish 8 | 422 | Off-sale dish: valid request, blocked by a business rule; `problemDishIds` lists it |
| 11 | `POST /api/customers` with `asha.rao@example.com` | 409 | Duplicate email, in any letter case |

Request 3's body, and request 5's (a PUT replaces the whole dish):

```json
{ "customerId": 1, "restaurantId": 1, "items": [ { "dishId": 2, "quantity": 1 }, { "dishId": 4, "quantity": 2 } ] }
```

```json
{ "name": "Butter Chicken", "description": "Tandoori chicken in a tomato and butter gravy", "price": 399, "category": "MainCourse" }
```

While on request 10, state the error convention: **400** when the request alone is wrong, **422** when it is
well formed but a business rule blocks it (only known after looking up the restaurant or dishes), and 404 and
409 exactly as the stories say. Every error is a problem-details body.

## 4. Code walkthrough (8:00–13:00)

About a minute each.

**Structure: feature folders, not layers.** Open [src/QuickBite.Api/](../src/QuickBite.Api/). `Restaurants/`,
`Menu/`, `Customers/` and `Orders/` each hold their entity, DTOs, service and controller, so one story touches
one folder. `Common/` holds paging, exceptions and the exception handler; `Data/` the DbContext, configurations
and migrations. There is no repository layer: `DbContext` already is the unit of work, and the tests use real
PostgreSQL instead of mocks.

**Placing an order.** [OrderService.cs:14](../src/QuickBite.Api/Orders/OrderService.cs#L14), `PlaceAsync`:
404 for an unknown customer or restaurant, 422 for a closed restaurant (line 29) or unorderable dishes (line
47), then the order is built with snapshot lines and the fee from
[DeliveryFeeCalculator.cs](../src/QuickBite.Api/Orders/DeliveryFeeCalculator.cs) (₹40 and ₹500 come from
configuration).

**The lifecycle lives on the entity.** [Order.cs:50](../src/QuickBite.Api/Orders/Order.cs#L50) `AdvanceTo` and
[Order.cs:66](../src/QuickBite.Api/Orders/Order.cs#L66) `Cancel`: one step at a time, cancel only while Placed,
Delivered and Cancelled are final. Being plain C#, these are unit-tested without a database.

**Errors in one place.** [GlobalExceptionHandler.cs](../src/QuickBite.Api/Common/GlobalExceptionHandler.cs)
maps `NotFoundException`, `ConflictException` and `BusinessRuleException` to 404, 409 and 422, and anything else
to a logged 500 that does not leak the message. Controllers have no try/catch. 400s never reach code: data
annotations and `IValidatableObject` reject them first.

**Paging.** [QueryableExtensions.cs](../src/QuickBite.Api/Common/QueryableExtensions.cs): one generic
`ToPagedResultAsync` returning `PagedResult<T>`, used by all three list endpoints.

**Data safety.** [OrderConfiguration.cs](../src/QuickBite.Api/Data/Configurations/OrderConfiguration.cs): every
foreign key is `Restrict`, so order history can never be erased, and PostgreSQL's `xmin` is the order's row
version, so two simultaneous status changes cannot silently overwrite each other (the loser gets a 409).

**Sprint 2 upgrade.** [Data/Migrations/](../src/QuickBite.Api/Data/Migrations/): `AddDishIsVegetarian` and
`AddCancellationDetails` are additive. Existing dishes become not vegetarian; old cancellations keep no reason.
[UpgradeFromSprint1Tests.cs](../tests/QuickBite.IntegrationTests/Migrations/UpgradeFromSprint1Tests.cs) builds a
Sprint 1 database with data, upgrades it, and checks nothing was lost.

**Logging.** Message templates for order placed and status changed in `OrderService`, and for unexpected
errors in the handler.

## 5. Tests and wrap-up (13:00–15:00)

```bash
dotnet test QuickBite.slnx
```

- **Unit tests** ([tests/QuickBite.UnitTests/](../tests/QuickBite.UnitTests/)): lifecycle transitions,
  delivery-fee boundaries (₹499.99 vs ₹500.00), validation, paging, error mapping. No database.
- **Integration tests** ([tests/QuickBite.IntegrationTests/](../tests/QuickBite.IntegrationTests/)): every
  story over HTTP against a real PostgreSQL 17 started by Testcontainers, one folder per area, including the
  failure cases and the Sprint 1 → 2 upgrade.
- About 290 tests; they pass in well under a minute after the build.

Close with: "Every story and its failure cases are in `QuickBite.http` and the Postman collection, and the
README covers running it from a fresh clone and the design."

## Questions the reviewer may ask

| Question | Short answer |
| --- | --- |
| Why no repository layer? | `DbContext` is already a repository and unit of work. Another layer adds code without adding testability, because the integration tests use real PostgreSQL. |
| Why 422 and not 400 for a closed restaurant? | The request is valid on its own; only looking up the restaurant reveals the problem. That is the convention in the README. |
| How do you stop prices changing past orders? | Each order line copies the dish name and unit price, and the order stores subtotal, fee and total. Request 5 of the demo shows it. |
| What if two managers update the same order at once? | `xmin` row version: the second save fails with a concurrency error, returned as 409. |
| How was Sprint 2 deployed without losing data? | Additive migrations with defaults (`IsVegetarian` false, reason and time null), proven by `UpgradeFromSprint1Tests`. |
| Why are enums strings? | Clients send `"Preparing"`, not `1`; numbers are rejected so an undefined value like `7` cannot slip in. |
| Can a restaurant or customer be deleted? | No delete endpoint, and foreign keys are `Restrict`: restaurants close and dishes go off sale, so history stays intact. |
| Why `TimeProvider`? | Time is injected, so tests can fix the clock for `placedAt`, `statusChangedAt` and `cancelledAt`. |
