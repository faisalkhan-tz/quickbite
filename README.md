# QuickBite API

A food-ordering backend: restaurants publish menus, customers sign up and place orders, and the restaurant moves
each order from Placed to Delivered (or the customer cancels it in time). Built with ASP.NET Core 10, EF Core 10
and PostgreSQL 17.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Docker](https://www.docker.com/) (Docker Desktop on Windows/macOS), for the database and the integration tests

## Run the API from a fresh clone

```bash
docker compose up -d                       # PostgreSQL 17 on localhost:5432 (db/user/password: quickbite)
dotnet run --project src/QuickBite.Api     # http://localhost:5024
```

On startup the API applies every EF Core migration, so the schema and the **sample data** are created
automatically. There is no separate database step.

| Sample data | Ids |
| --- | --- |
| 4 restaurants in Pune, Mumbai and Bengaluru (Spice Hub and Coastal Curry House are open) | 1–4 |
| 16 dishes, one per category on every menu; Sol Kadhi (dish 8) is off sale | 1–16 |
| 3 customers: Asha Rao, Rohan Mehta, Priya Nair | 1–3 |

Rows created through the API are numbered from 1000, so they never collide with the sample data.

To start again from an empty database: `docker compose down -v && docker compose up -d`.

### Try it

[`QuickBite.http`](QuickBite.http) exercises every user story, including the failure cases. Each request's title
states the status code it should return. Open it in Visual Studio, Rider or VS Code (REST Client) and run the
requests **from top to bottom**: later requests use the ids returned by earlier ones (`onboard`, `addDish`,
`signUp`, `placeOrder`, ...).

### Explore the API in the browser (Scalar)

In Development the API serves an interactive reference at **http://localhost:5024/scalar/v1**, built
with [Scalar](https://github.com/scalar/scalar) from the OpenAPI document at `http://localhost:5024/openapi/v1.json`.
It lists every endpoint by name, with the story it implements, its rules and error codes, and its request and
response shapes, and you can send requests from the page. Visual Studio and Rider open it automatically when
they start the API. Neither page is served outside Development.

![Scalar API reference showing the Place an order endpoint](docs/images/scalar-api-reference.png)

### Postman

Import both files from [postman/](postman/) into Postman: the **QuickBite API** collection and the
**QuickBite local** environment (`baseUrl` = `http://localhost:5024`). Select the environment, then send the
requests in order or run the whole collection with the Collection Runner.

- One folder per area (Restaurants, Dishes, Customers, Orders), with every endpoint named as in Scalar and a
  description of its rules.
- Create requests save the new id (`restaurantId`, `dishId`, `customerId`, `orderId`) for the requests after them,
  so run them top to bottom. Sign-up uses a new email on every run.
- **Error examples** shows a 400, 404, 409 and 422 response.
- Every request checks its status code.

A full run of the collection with Newman (HTML report from
[newman-reporter-htmlextra](https://github.com/DannyDainton/newman-reporter-htmlextra)): 25 requests, 33 assertions,
none failed.

![Newman report of a full collection run: 25 requests, 33 assertions, 0 failed](docs/images/postman-collection.png)

To produce the same report: `npx -p newman -p newman-reporter-htmlextra newman run postman/QuickBite.postman_collection.json -e postman/QuickBite.local.postman_environment.json -r cli,htmlextra`
(it is written to `newman/`).

From the command line: `npx newman run postman/QuickBite.postman_collection.json -e postman/QuickBite.local.postman_environment.json`.

### Demo

[docs/demo-walkthrough.md](docs/demo-walkthrough.md) is a timed script for the 15-minute demo and code walkthrough:
the fresh-clone start, one order's whole life through the API, the code tour and the tests, plus likely
reviewer questions.

## Run the tests

```bash
dotnet test QuickBite.slnx
```

- `tests/QuickBite.UnitTests`: domain rules (status lifecycle, delivery fee, validation, paging, error mapping).
  No database needed.
- `tests/QuickBite.IntegrationTests`: the whole HTTP API against a real PostgreSQL 17 started by
  [Testcontainers](https://testcontainers.com/). **Docker must be running.** The Compose database is not used
  and not touched.

## Configuration

`src/QuickBite.Api/appsettings.json` (override with environment variables, e.g. `Delivery__Fee=50`):

| Setting | Default | Meaning |
| --- | --- | --- |
| `ConnectionStrings:QuickBite` | `Host=localhost;Port=5432;Database=quickbite;Username=quickbite;Password=quickbite` | PostgreSQL connection |
| `Delivery:Fee` | `40` | Delivery fee in ₹ for orders below the threshold |
| `Delivery:FreeFromSubtotal` | `500` | Dish subtotal in ₹ from which delivery is free |

## Endpoints

| Story | Method and route | Success |
| --- | --- | --- |
| US-01 Onboard a restaurant | `POST /api/restaurants` | 201 |
| US-02 Browse restaurants | `GET /api/restaurants?city=&isOpen=&sortBy=name\|joinedAt&sortDir=asc\|desc&page=&pageSize=` | 200 |
| US-03 View a restaurant | `GET /api/restaurants/{id}` | 200 |
| US-04 Open or close | `PATCH /api/restaurants/{id}/status` `{ "isOpen": true }` | 200 |
| US-05 Add a dish | `POST /api/restaurants/{restaurantId}/dishes` | 201 |
| US-06 Edit a dish | `PUT /api/restaurants/{restaurantId}/dishes/{dishId}` | 200 |
| US-07 Take a dish off sale | `PATCH /api/restaurants/{restaurantId}/dishes/{dishId}/availability` `{ "isAvailable": false }` | 200 |
| US-08 / US-15 Browse a menu | `GET /api/restaurants/{restaurantId}/dishes?category=&maxPrice=&availableOnly=&vegetarianOnly=&sortBy=price\|name&sortDir=&page=&pageSize=` | 200 |
| US-09 Sign up | `POST /api/customers` | 201 |
| US-10 Place an order | `POST /api/orders` | 201 |
| US-11 View an order | `GET /api/orders/{id}` | 200 |
| US-12 Order history | `GET /api/customers/{customerId}/orders?status=&page=&pageSize=` | 200 |
| US-13 Move an order forward | `PATCH /api/orders/{id}/status` `{ "status": "Preparing" }` | 200 |
| US-14 / US-16 Cancel an order | `POST /api/orders/{id}/cancel` `{ "reason": "..." }` (required from Sprint 2, 1–250 characters) | 200 |
| US-15 Vegetarian dishes | `isVegetarian` on add/edit (optional: omitted on add = false, omitted on edit = unchanged) and on every dish; `vegetarianOnly=true` on the menu | |
| US-16 Cancellation reason | order details (`GET /api/orders/{id}`) include `cancellationReason` and `cancelledAt`, null unless cancelled | |

## Sprint 2 and upgrading an existing database

Sprint 1 is tagged `sprint-1`, Sprint 2 `sprint-2`. Sprint 2 treats the Sprint 1 database as live, so it is
**upgraded, never recreated**. Each change is one additive migration:

| Migration | Change | Existing data |
| --- | --- | --- |
| `AddDishIsVegetarian` (US-15) | `Dishes.IsVegetarian boolean NOT NULL DEFAULT false` | every existing dish is not vegetarian |
| `AddCancellationDetails` (US-16) | `Orders.CancellationReason varchar(250) NULL`, `Orders.CancelledAt timestamptz NULL` | orders cancelled before Sprint 2 keep status Cancelled, with no reason or time |

To upgrade a Sprint 1 database, start the new API on it (it applies pending migrations at startup), or run
`dotnet ef database update --project src/QuickBite.Api` (the `dotnet-ef` tool is pinned in
`dotnet-tools.json`; run `dotnet tool restore` once). Nothing is dropped, and all data is kept.
`tests/QuickBite.IntegrationTests/Migrations/UpgradeFromSprint1Tests.cs` proves it. It builds a database at the
Sprint 1 schema, adds data the Sprint 1 way, upgrades it and checks the data and the API.

Breaking change for clients: from Sprint 2, `POST /api/orders/{id}/cancel` without a reason is a 400.

Lists are paged (`page` 1–21,474,836, `pageSize` 1–100, default 20) and return
`{ items, page, pageSize, totalCount, totalPages }`. Enums are sent and returned as names (`"MainCourse"`).
Errors are [RFC 9457 problem details](https://www.rfc-editor.org/rfc/rfc9457).

## Error convention: 400 vs 422

| Outcome | Status | When |
| --- | --- | --- |
| Bad request | 400 | The request itself is invalid: missing or malformed fields, values outside their limits, an unsupported sort field, no dishes or more than 20, a quantity outside 1 to 10, the same dish twice, or a missing or over-long cancellation reason. |
| Not found | 404 | The restaurant, customer or order asked for does not exist. |
| Conflict | 409 | Duplicate email; a status change that skips a step, goes backwards or starts from a final status; cancelling an order that is no longer Placed. |
| Unprocessable | 422 | The request is valid but a business rule blocks it: the restaurant is closed, or a dish belongs to another restaurant or is unavailable. |

> Use 400 when the request itself is wrong, which can be told from the request alone. Use 422 when the request
> is well formed but a business rule blocks it, which can only be told after looking up the restaurant or dishes.

In this API, 400s come from model validation (data annotations plus `IValidatableObject`) before any code runs.
404/409/422 are thrown as `NotFoundException` / `ConflictException` / `BusinessRuleException` and turned into
problem details by one global `IExceptionHandler`. Anything else is a 500 that logs the exception and does not
leak its message. Controllers contain no try/catch. A 422 for unorderable dishes lists them in `problemDishIds`.

## Design

```
src/QuickBite.Api/
  Restaurants/   entity, DTOs, service, controller   (US-01..04)
  Menu/          dishes                              (US-05..08)
  Customers/     sign-up                             (US-09)
  Orders/        placing, viewing, lifecycle         (US-10..14)
  Common/        paging, domain exceptions, global exception handler, validation attributes, clock
  Data/          DbContext, entity configurations, migrations, sample data
```

- **Feature folders, not layers.** Each story touches one folder, holding its entity, request/response DTOs,
  service and controller. Controllers only bind and return. Services hold the queries and the use case. There
  is no repository layer over EF Core: `DbContext` already is the unit of work, and the integration tests run
  against real PostgreSQL instead of mocks.
- **Rules live where they can be unit-tested.** The order lifecycle (one step at a time; cancel only while
  Placed; Delivered and Cancelled are final) is on `Order.AdvanceTo` / `Order.Cancel`. The delivery fee is
  `DeliveryFeeCalculator`, configured through `DeliveryOptions`. Time comes from an injected `TimeProvider`.
- **Order lines are snapshots.** Each line copies the dish name and unit price when the order is placed, and the
  order stores subtotal, delivery fee and total. Editing a menu later never changes what a customer was charged.
- **Nothing is deleted.** Restaurants close, and dishes go off sale. Foreign keys use `Restrict`, so orders always
  keep their restaurant, customer and dishes.
- **Concurrency.** Two people changing the same order at once must not silently overwrite each other. The order
  uses PostgreSQL's built-in `xmin` system column as a row version (no extra column to maintain). The loser of a
  race gets a 409 and can reload.
- **Queries.** Detail endpoints are single projected SQL queries (no N+1; a test counts them). Every list
  goes through one generic `IQueryable<T>.ToPagedResultAsync` that returns `PagedResult<T>`.
- **Logging.** `ILogger<T>` message templates for order placed, order status changed and unexpected errors.
