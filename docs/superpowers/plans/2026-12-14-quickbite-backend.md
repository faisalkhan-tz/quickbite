# QuickBite Backend Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Build the QuickBite food-ordering REST API (US-01 … US-16) story by story, each story shipped with its tests, `.http` requests and a commit.

**Architecture:** One ASP.NET Core Web API project organised by feature folder (`Restaurants/`, `Menu/`, `Customers/`, `Orders/`), each folder holding its entity, DTOs, service and controller. Cross-cutting pieces (paging, domain exceptions, global exception handler) live in `Common/`; EF Core + PostgreSQL in `Data/`. Business rules that don't need the database (order status transitions, delivery fee) live on the entity / a small calculator so they are unit-testable; everything else is proven by integration tests against a real PostgreSQL in Testcontainers.

**Tech Stack:** .NET 10 (SDK 10.0.103 installed), ASP.NET Core controllers, EF Core 10 + Npgsql, PostgreSQL 17 (Docker), xUnit (plain `Assert`), `Microsoft.AspNetCore.Mvc.Testing`, `Testcontainers.PostgreSql`.

**Spec:** the QuickBite capstone assignment (v1.0). It is not published in this repository; the stories (US-01 to US-16), validation limits and error convention it defines are summarised in the [README](../../../README.md) and in the tasks below.

## Global Constraints

- Money: `decimal`, column type `numeric(10,2)`, INR, 2 decimal places. Prices with more than 2 decimals are rejected (400).
- Every list endpoint returns `PagedResult<T>` built by the `IQueryable<T>` extension `ToPagedResultAsync`. Query params `page` (default 1, min 1) and `pageSize` (default 20, min 1, max 100); out of range → 400.
- Error mapping (spec §6): 400 invalid request (model validation), 404 `NotFoundException`, 409 `ConflictException`, 422 `BusinessRuleException`, anything else 500. All errors are `ProblemDetails`. One `IExceptionHandler`; **no try/catch in controllers**.
- Orders are financial records: `OrderItem` snapshots `DishName` and `UnitPrice`; nothing on an order is recomputed from current dish data.
- Nothing is ever deleted: no DELETE endpoints; all FKs to `Order` / `OrderItem` use `DeleteBehavior.Restrict`.
- Enums travel as strings in JSON (`JsonStringEnumConverter`); unknown values → 400.
- Time comes from injected `TimeProvider` (never `DateTime.Now`); stored as `timestamptz` (`DateTimeOffset`, UTC).
- Structured logging with `ILogger<T>` message templates for: order placed, order status changed, unexpected error.
- Delivery fee config section `Delivery`: `Fee` = 40, `FreeFromSubtotal` = 500.
- Sprint 2 (Tasks 16–17) only after all Sprint 1 tasks are done, and only via **new** migrations — never edit or recreate Sprint 1 migrations.
- Fresh clone: `docker compose up -d` → `dotnet run` applies migrations and the seed (sample restaurants, dishes, customers) exists.
- Commit after each task (message prefix `feat(US-xx):`), so the history shows story-by-story progress.

## Review Focus

1. **Paging out of range** (`page=0`, `pageSize=1000`) → 400, not an exception or a silent full-table read. Test added in Task 2.
2. **Two managers advance the same order at once** → exactly one succeeds, the other gets 409 (optimistic concurrency via PostgreSQL `xmin`). Test added in Task 13.
3. **Unknown dish id in an order** (id that doesn't exist at all) → 422 naming that dish id, same as a dish from another restaurant. Test added in Task 10.
4. **Dish addressed through the wrong restaurant** (`/restaurants/2/dishes/{dishOfRestaurant1}`) → 404, never edits the other restaurant's dish. Test added in Task 6.
5. **Price with 3 decimals** (`99.999`) or **unknown category string** → 400. Test added in Task 5.

---

## Story → Task map

| Task | Story | Endpoint |
| --- | --- | --- |
| 1 | Foundation (solution, Docker, DbContext, test infra) | — |
| 2 | Paging + exception handler (cross-cutting) | — |
| 3 | US-01 Onboard a restaurant | `POST /api/restaurants` |
| 4 | US-02 Browse restaurants | `GET /api/restaurants` |
| 5 | US-03 View a restaurant + US-05 Add a dish | `GET /api/restaurants/{id}`, `POST /api/restaurants/{id}/dishes` |
| 6 | US-06 Edit a dish | `PUT /api/restaurants/{rid}/dishes/{did}` |
| 7 | US-04 Open/close + US-07 Take dish off sale | `PATCH /api/restaurants/{id}/status`, `PATCH /api/restaurants/{rid}/dishes/{did}/availability` |
| 8 | US-08 Browse a menu | `GET /api/restaurants/{id}/dishes` |
| 9 | US-09 Sign up | `POST /api/customers` |
| 10 | US-10 Place an order | `POST /api/orders` |
| 11 | US-11 View an order | `GET /api/orders/{id}` |
| 12 | US-12 Order history | `GET /api/customers/{id}/orders` |
| 13 | US-13 Move an order forward | `PATCH /api/orders/{id}/status` |
| 14 | US-14 Cancel an order | `POST /api/orders/{id}/cancel` |
| 15 | Seed data, README, `.http` completeness (Sprint 1 done) | — |
| 16 | US-15 Vegetarian dishes (Sprint 2) | migration + menu changes |
| 17 | US-16 Reason for cancellation (Sprint 2) | migration + cancel changes |

US-03 is grouped with US-05 because its "available dish count" can't be tested without dishes; US-04 with US-07 because both are one-flag toggles with identical shape.

## File Structure

```
QuickBite.sln
docker-compose.yml                 postgres:17, db quickbite, port 5432
README.md
QuickBite.http                     every story incl. failure cases
src/QuickBite.Api/
  Program.cs                       DI, JSON enums, exception handler, MigrateAsync at startup
  appsettings.json                 ConnectionStrings:QuickBite, Delivery:{Fee,FreeFromSubtotal}
  Common/
    PagedResult.cs                 record PagedResult<T>
    PagingQuery.cs                 [FromQuery] base with Page/PageSize validation
    QueryableExtensions.cs         ToPagedResultAsync
    Exceptions.cs                  NotFoundException, ConflictException, BusinessRuleException
    GlobalExceptionHandler.cs      IExceptionHandler
  Data/
    QuickBiteDbContext.cs
    Configurations/                one IEntityTypeConfiguration per entity
    SeedData.cs                    HasData for restaurants, dishes, customers
    Migrations/
  Restaurants/  Restaurant.cs  RestaurantDtos.cs  RestaurantService.cs  RestaurantsController.cs
  Menu/         Dish.cs  DishCategory.cs  DishDtos.cs  DishService.cs  DishesController.cs
  Customers/    Customer.cs  CustomerDtos.cs  CustomerService.cs  CustomersController.cs
  Orders/       Order.cs  OrderItem.cs  OrderStatus.cs  OrderDtos.cs  OrderService.cs
                OrdersController.cs  DeliveryOptions.cs  DeliveryFeeCalculator.cs
tests/QuickBite.UnitTests/         pure domain tests (no DB)
tests/QuickBite.IntegrationTests/
  ApiFactory.cs                    WebApplicationFactory<Program> + PostgreSqlContainer
  ApiCollection.cs                 xUnit collection fixture sharing one container
  TestData.cs                      helpers: CreateRestaurantAsync, CreateDishAsync, CreateCustomerAsync, PlaceOrderAsync
  Restaurants/ Menu/ Customers/ Orders/   one test class per story
```

**Test-isolation rule:** the DB contains seed data and data from other tests. Every integration test creates its own rows and, for list assertions, filters by a unique value (e.g. `city = "City-" + Guid.NewGuid()`), so tests never depend on global counts.

---

### Task 1: Foundation

**Files:**
- Create: `QuickBite.sln`, `docker-compose.yml`, `.gitignore`, `src/QuickBite.Api/*` (template), `src/QuickBite.Api/Data/QuickBiteDbContext.cs`, `tests/QuickBite.UnitTests/`, `tests/QuickBite.IntegrationTests/ApiFactory.cs`, `ApiCollection.cs`, `HealthTests.cs`

**Interfaces:**
- Produces: `QuickBiteDbContext : DbContext` (DbSets added by later tasks); `ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime` exposing `HttpClient CreateClient()`; `[Collection("api")]` for all integration test classes; `public partial class Program;` in `Program.cs`.

- [ ] **Step 1:** `git init`; `dotnet new sln -n QuickBite`; `dotnet new webapi --use-controllers -n QuickBite.Api -o src/QuickBite.Api`; `dotnet new xunit -o tests/QuickBite.UnitTests`; `dotnet new xunit -o tests/QuickBite.IntegrationTests`; add all to sln; test projects reference the API. Delete the WeatherForecast sample.
- [ ] **Step 2:** Packages — API: `Npgsql.EntityFrameworkCore.PostgreSQL`, `Microsoft.EntityFrameworkCore.Design`. IntegrationTests: `Microsoft.AspNetCore.Mvc.Testing`, `Testcontainers.PostgreSql`. Install tool `dotnet-ef` as a local tool (`dotnet new tool-manifest`).
- [ ] **Step 3:** `docker-compose.yml`: service `db`, image `postgres:17`, env `POSTGRES_DB=quickbite`, `POSTGRES_USER=quickbite`, `POSTGRES_PASSWORD=quickbite`, port `5432:5432`, named volume. Matching connection string in `appsettings.json`.
- [ ] **Step 4:** `Program.cs`: register `QuickBiteDbContext` with Npgsql, `TimeProvider.System`, controllers with `JsonStringEnumConverter`, `ProblemDetails`; on startup `await db.Database.MigrateAsync()`. Add `public partial class Program;`.
- [ ] **Step 5:** `ApiFactory`: starts `PostgreSqlBuilder().WithImage("postgres:17")` in `InitializeAsync`, overrides `ConnectionStrings:QuickBite` via `ConfigureAppConfiguration`. Write failing test `HealthTests.App_starts_and_unknown_route_returns_404` (GET `/api/nope` → 404).
- [ ] **Step 6:** Create initial empty migration `Initial`; run `docker compose up -d`, `dotnet test`. Expected: both test projects green.
- [ ] **Step 7:** Commit `chore: solution skeleton, docker postgres, test infrastructure`.

### Task 2: Paging and global exception handling

**Files:**
- Create: `Common/PagedResult.cs`, `Common/PagingQuery.cs`, `Common/QueryableExtensions.cs`, `Common/Exceptions.cs`, `Common/GlobalExceptionHandler.cs`
- Test: `tests/QuickBite.UnitTests/PagedResultTests.cs`, `tests/QuickBite.UnitTests/GlobalExceptionHandlerTests.cs`

**Interfaces:**
- Produces:
  - `record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount, int TotalPages)` with `static PagedResult<T> Create(IReadOnlyList<T> items, int page, int pageSize, int totalCount)` computing `TotalPages = ceil(totalCount / pageSize)` (0 when totalCount is 0).
  - `class PagingQuery { [Range(1, int.MaxValue)] int Page = 1; [Range(1, 100)] int PageSize = 20; }` — list query DTOs inherit it.
  - `static Task<PagedResult<T>> ToPagedResultAsync<T>(this IQueryable<T> query, int page, int pageSize, CancellationToken ct)` — `CountAsync` then `Skip((page-1)*pageSize).Take(pageSize).ToListAsync`. Caller must have applied ordering.
  - `NotFoundException(string resource, object id)`, `ConflictException(string message)`, `BusinessRuleException(string message, IDictionary<string, object?>? extensions = null)` — extensions are copied into `ProblemDetails.Extensions` (used for `problemDishIds`).
  - `GlobalExceptionHandler : IExceptionHandler` registered with `AddExceptionHandler<GlobalExceptionHandler>()` + `UseExceptionHandler()`; logs unexpected errors with `"Unhandled exception processing {Method} {Path}"`.

- [ ] **Step 1: Failing unit tests**
  - `Create_computes_total_pages`: `(totalCount 45, pageSize 20) → TotalPages 3`; `(0, 20) → 0`; `(40, 20) → 2`.
  - `Handler_maps_exceptions`: theory over `NotFoundException→404`, `ConflictException→409`, `BusinessRuleException→422`, `InvalidOperationException→500`; invoke `TryHandleAsync` on a `DefaultHttpContext` and assert `Response.StatusCode`. For 500 assert the body does not contain the exception message.
- [ ] **Step 2:** Run `dotnet test tests/QuickBite.UnitTests` → FAIL (types missing).
- [ ] **Step 3:** Implement the five files above.
- [ ] **Step 4:** Run → PASS.
- [ ] **Step 5:** Commit `feat: paged result, paging extension and global exception handler`.

(The Review Focus #1 integration test — `page=0` / `pageSize=101` → 400 — is written in Task 4 against the first list endpoint.)

### Task 3: US-01 Onboard a restaurant

**Files:**
- Create: `Restaurants/Restaurant.cs`, `RestaurantDtos.cs`, `RestaurantService.cs`, `RestaurantsController.cs`, `Data/Configurations/RestaurantConfiguration.cs`, migration `AddRestaurants`
- Test: `tests/QuickBite.IntegrationTests/Restaurants/OnboardRestaurantTests.cs`, `TestData.cs`

**Interfaces:**
- Produces:
  - `class Restaurant { int Id; string Name; string City; bool IsOpen; DateTimeOffset JoinedAt; List<Dish> Dishes }` (Name varchar(100), City varchar(100), index on City).
  - `record CreateRestaurantRequest([Required, MaxLength(100)] string Name, [Required, MaxLength(100)] string City)`
  - `record RestaurantResponse(int Id, string Name, string City, bool IsOpen, DateTimeOffset JoinedAt, int AvailableDishCount)`
  - `RestaurantService.CreateAsync(CreateRestaurantRequest, CancellationToken) → Task<RestaurantResponse>`
  - `RestaurantService.GetAsync(int id, CancellationToken) → Task<RestaurantResponse>` (throws `NotFoundException`) — needed now for `CreatedAtAction`; until `Dish` exists (Task 5) `AvailableDishCount` is 0. Its tests are in Task 5.
  - `TestData.CreateRestaurantAsync(HttpClient, string? city = null, bool open = false) → Task<RestaurantResponse>` (opens via Task 7's endpoint when `open` is true; until Task 7 only `open:false` is used).

- [ ] **Step 1: Failing tests**
  - `Creates_closed_restaurant_with_join_time`: POST `{name:"Spice Hub", city:"Pune"}` → 201; body `IsOpen == false`, `Id > 0`, `JoinedAt` within 1 minute of now; `Location` header ends with `/api/restaurants/{Id}`.
  - `Rejects_missing_name_or_city` (theory: name `""`, city `null`) → 400.
  - `Rejects_name_over_100_chars` (`new string('a',101)`) → 400; exactly 100 → 201.
- [ ] **Step 2:** Run → FAIL (404).
- [ ] **Step 3:** Implement entity, config, migration `AddRestaurants`, service (`JoinedAt = timeProvider.GetUtcNow()`, `IsOpen = false`), controller `POST` returning `CreatedAtAction(nameof(Get), new { id }, response)`.
- [ ] **Step 4:** Run → PASS. Add US-01 requests (success + 2 failures) to `QuickBite.http`.
- [ ] **Step 5:** Commit `feat(US-01): onboard a restaurant`.

### Task 4: US-02 Browse restaurants

**Files:**
- Modify: `RestaurantDtos.cs`, `RestaurantService.cs`, `RestaurantsController.cs`
- Test: `Restaurants/BrowseRestaurantsTests.cs`

**Interfaces:**
- Produces:
  - `class RestaurantListQuery : PagingQuery { string? City; bool? IsOpen; [AllowedValuesIgnoreCase("name","joinedAt")] string SortBy = "name"; [AllowedValuesIgnoreCase("asc","desc")] string SortDir = "asc"; }` — `AllowedValuesIgnoreCase` is a small custom `ValidationAttribute` in `Common/` (the built-in `AllowedValues` is case-sensitive).
  - `RestaurantService.ListAsync(RestaurantListQuery, CancellationToken) → Task<PagedResult<RestaurantSummary>>`
  - `record RestaurantSummary(int Id, string Name, string City, bool IsOpen, DateTimeOffset JoinedAt)`
- City filter is case-insensitive exact match (`EF.Functions.ILike(r.City, city)`). Secondary sort by `Id` for stable paging.

- [ ] **Step 1: Failing tests** (all use a unique city)
  - `Filters_by_city_and_open` : 3 restaurants in city X (one open — open it directly via `QuickBiteDbContext` from `factory.Services` until Task 7), 1 elsewhere; `?city=X` → TotalCount 3; `?city=X&isOpen=true` → 1.
  - `Sorts_by_name_desc`: names "A","C","B" → order C,B,A.
  - `Sorts_by_joinedAt_asc`: returns creation order.
  - `Rejects_unknown_sort_field` `?sortBy=city` → 400.
  - `Pages_results`: 5 restaurants, `?pageSize=2&page=3` → 1 item, TotalCount 5, TotalPages 3.
  - `Rejects_paging_out_of_range` (Review Focus #1): `page=0` → 400; `pageSize=101` → 400.
- [ ] **Step 2:** Run → FAIL.
- [ ] **Step 3:** Implement `ListAsync` (filter → order switch → `Select` to summary → `ToPagedResultAsync`) and `GET /api/restaurants` with `[FromQuery] RestaurantListQuery`.
- [ ] **Step 4:** Run → PASS. Add `.http` requests.
- [ ] **Step 5:** Commit `feat(US-02): browse restaurants with filters, sorting, paging`.

### Task 5: US-05 Add a dish + US-03 View a restaurant

**Files:**
- Create: `Menu/Dish.cs`, `Menu/DishCategory.cs`, `Menu/DishDtos.cs`, `Menu/DishService.cs`, `Menu/DishesController.cs`, `Data/Configurations/DishConfiguration.cs`, migration `AddDishes`
- Modify: `RestaurantsController.cs` (GET by id)
- Test: `Menu/AddDishTests.cs`, `Restaurants/ViewRestaurantTests.cs`

**Interfaces:**
- Produces:
  - `enum DishCategory { Starter, MainCourse, Dessert, Beverage }` (stored as string, max 20).
  - `class Dish { int Id; int RestaurantId; Restaurant Restaurant; string Name; string? Description; decimal Price; DishCategory Category; bool IsAvailable }` — Name 100, Description 500, Price numeric(10,2), FK Restrict.
  - `record DishRequest([Required, MaxLength(100)] string Name, [MaxLength(500)] string? Description, [Range(typeof(decimal), "0.01", "10000")] [TwoDecimalPlaces] decimal Price, [Required] DishCategory? Category)` — reused by Task 6. `TwoDecimalPlaces` is a custom `ValidationAttribute` in `Common/` (`decimal.Round(v, 2) == v`). "Greater than ₹0" ⇒ min 0.01 given 2-dp rule.
  - `record DishResponse(int Id, int RestaurantId, string Name, string? Description, decimal Price, DishCategory Category, bool IsAvailable)`
  - `DishService.AddAsync(int restaurantId, DishRequest, CancellationToken) → Task<DishResponse>` (404 if restaurant missing).
  - `DishService.GetAsync(int restaurantId, int dishId, CancellationToken) → Task<DishResponse>` (404 unless dish belongs to that restaurant). Route `GET /api/restaurants/{restaurantId}/dishes/{dishId}` exists for `CreatedAtAction`.
  - `TestData.CreateDishAsync(HttpClient, int restaurantId, decimal price = 100m, string? name = null, DishCategory category = DishCategory.MainCourse) → Task<DishResponse>`

- [ ] **Step 1: Failing tests**
  - US-05 `Adds_available_dish` → 201, `IsAvailable == true`, Location set.
  - `Rejects_invalid_price` theory: `0`, `-1`, `10000.01` → 400; `10000` and `0.01` → 201.
  - `Rejects_three_decimal_price` `99.999` → 400 (Review Focus #5).
  - `Rejects_unknown_category` `"Snack"` → 400 (Review Focus #5).
  - `Rejects_long_name_and_description` (101 / 501 chars) → 400; description null → 201.
  - `Returns_404_for_unknown_restaurant` POST to `/api/restaurants/999999/dishes` → 404.
  - US-03 `Shows_details_with_available_dish_count`: restaurant with 3 dishes, one set `IsAvailable=false` directly in DB → GET returns name, city, `IsOpen`, `AvailableDishCount == 2`.
  - US-03 `Returns_404_for_unknown_restaurant` → 404 ProblemDetails.
- [ ] **Step 2:** Run → FAIL.
- [ ] **Step 3:** Implement. `RestaurantService.GetAsync` projects `AvailableDishCount = r.Dishes.Count(d => d.IsAvailable)` in one query.
- [ ] **Step 4:** Run → PASS. Add `.http` requests.
- [ ] **Step 5:** Commit `feat(US-03,US-05): view restaurant, add dish`.

### Task 6: US-06 Edit a dish

**Files:**
- Modify: `DishService.cs`, `DishesController.cs`
- Test: `Menu/EditDishTests.cs`

**Interfaces:**
- Consumes: `DishRequest`, `DishResponse` (Task 5).
- Produces: `DishService.UpdateAsync(int restaurantId, int dishId, DishRequest, CancellationToken) → Task<DishResponse>`; `PUT /api/restaurants/{restaurantId}/dishes/{dishId}` → 200.

- [ ] **Step 1: Failing tests**
  - `Updates_all_fields` → 200 with new values; subsequent GET agrees.
  - `Applies_same_validation_as_add` (price 0, name 101 chars) → 400.
  - `Returns_404_for_unknown_dish` → 404.
  - `Returns_404_when_dish_belongs_to_other_restaurant` (Review Focus #4): dish of R1 via R2's URL → 404 and R1's dish unchanged.
  - (US-06 AC2 — past orders unchanged — is tested in Task 11 once orders exist: `Order_details_keep_original_dish_name_and_price_after_edit`.)
- [ ] **Step 2:** Run → FAIL. **Step 3:** Implement. **Step 4:** Run → PASS; add `.http`.
- [ ] **Step 5:** Commit `feat(US-06): edit a dish`.

### Task 7: US-04 Open/close restaurant + US-07 Take dish off sale

**Files:**
- Modify: `RestaurantsController.cs`, `RestaurantService.cs`, `DishesController.cs`, `DishService.cs`, `TestData.cs`
- Test: `Restaurants/OpenCloseRestaurantTests.cs`, `Menu/DishAvailabilityTests.cs`

**Interfaces:**
- Produces:
  - `record SetRestaurantStatusRequest([Required] bool? IsOpen)`; `PATCH /api/restaurants/{id}/status` → 200 `RestaurantResponse`; `RestaurantService.SetOpenAsync(int id, bool isOpen, CancellationToken)`.
  - `record SetDishAvailabilityRequest([Required] bool? IsAvailable)`; `PATCH /api/restaurants/{restaurantId}/dishes/{dishId}/availability` → 200 `DishResponse`; `DishService.SetAvailabilityAsync(int restaurantId, int dishId, bool isAvailable, CancellationToken)`.
  - `TestData.CreateRestaurantAsync(..., open: true)` now uses the PATCH endpoint; replace the direct-DB shortcuts from Tasks 4–5 with it.

- [ ] **Step 1: Failing tests**
  - `Opens_and_closes`: PATCH true → `IsOpen true`; PATCH false → false.
  - `Closed_restaurant_still_listed`: closed restaurant appears in `GET /api/restaurants?city=X`.
  - `Unknown_restaurant_returns_404`; body `{}` → 400.
  - `Toggles_dish_availability`: false then true; GET reflects each.
  - `Dish_toggle_404_for_wrong_restaurant`.
  - (US-04 AC2/AC3 and US-07 AC3 are asserted in Tasks 10 & 13.)
- [ ] **Step 2–4:** FAIL → implement → PASS; add `.http`.
- [ ] **Step 5:** Commit `feat(US-04,US-07): open/close restaurant, dish availability`.

### Task 8: US-08 Browse a restaurant's menu

**Files:**
- Modify: `DishDtos.cs`, `DishService.cs`, `DishesController.cs`
- Test: `Menu/BrowseMenuTests.cs`

**Interfaces:**
- Produces:
  - `class MenuQuery : PagingQuery { DishCategory? Category; [Range(typeof(decimal),"0","10000")] decimal? MaxPrice; bool AvailableOnly = false; [AllowedValuesIgnoreCase("price","name")] string SortBy = "name"; [AllowedValuesIgnoreCase("asc","desc")] string SortDir = "asc"; }`
  - `DishService.ListAsync(int restaurantId, MenuQuery, CancellationToken) → Task<PagedResult<DishResponse>>`; `GET /api/restaurants/{restaurantId}/dishes`.

- [ ] **Step 1: Failing tests** (one fresh restaurant with dishes: Starter ₹120, Main ₹250 unavailable, Main ₹400, Dessert ₹90)
  - `Filters_by_category` `?category=MainCourse` → 2.
  - `Filters_by_max_price` `?maxPrice=250` → 3 (inclusive).
  - `Filters_available_only` → 3.
  - `Sorts_by_price_desc` → 400, 250, 120, 90.
  - `Rejects_unknown_sort` `?sortBy=category` → 400.
  - `Pages_with_totals` `?pageSize=3` → 3 items, TotalCount 4, TotalPages 2.
  - `Returns_404_for_unknown_restaurant` (must check existence explicitly — an empty list is not enough).
- [ ] **Step 2–4:** FAIL → implement → PASS; add `.http`.
- [ ] **Step 5:** Commit `feat(US-08): browse menu`.

### Task 9: US-09 Sign up as a customer

**Files:**
- Create: `Customers/Customer.cs`, `CustomerDtos.cs`, `CustomerService.cs`, `CustomersController.cs`, `Data/Configurations/CustomerConfiguration.cs`, migration `AddCustomers`
- Test: `Customers/SignUpTests.cs`

**Interfaces:**
- Produces:
  - `class Customer { int Id; string FullName; string Email; string NormalizedEmail; string Phone; DateTimeOffset JoinedAt }` — `NormalizedEmail = Email.Trim().ToLowerInvariant()`, **unique index** on `NormalizedEmail`; FullName 100, Email 254, Phone char(10).
  - `record SignUpRequest([Required, MaxLength(100)] string FullName, [Required, EmailAddress, MaxLength(254)] string Email, [Required, RegularExpression(@"^\d{10}$")] string Phone)`
  - `record CustomerResponse(int Id, string FullName, string Email, string Phone, DateTimeOffset JoinedAt)`
  - `CustomerService.SignUpAsync(SignUpRequest, CancellationToken)`; `CustomerService.GetAsync(int id, CancellationToken)`; `POST /api/customers` → 201, `GET /api/customers/{id}`.
  - `TestData.CreateCustomerAsync(HttpClient) → Task<CustomerResponse>` (unique email via Guid).
- Duplicate check: query `NormalizedEmail` first → `ConflictException`; also catch the unique-violation `DbUpdateException` (Postgres `23505`) **in the service** and rethrow `ConflictException` so a race still yields 409.

- [ ] **Step 1: Failing tests**
  - `Signs_up_and_records_join_time` → 201, `JoinedAt` ≈ now, Location set.
  - `Rejects_missing_fields` theory → 400.
  - `Rejects_invalid_email` `"not-an-email"` → 400.
  - `Rejects_bad_phone` theory `"12345"`, `"12345678901"`, `"98765abcde"` → 400.
  - `Rejects_duplicate_email_any_case`: sign up `Asha@Example.com`, then `asha@EXAMPLE.COM` → 409.
- [ ] **Step 2–4:** FAIL → implement → PASS; add `.http`.
- [ ] **Step 5:** Commit `feat(US-09): customer sign-up`.

### Task 10: US-10 Place an order

**Files:**
- Create: `Orders/Order.cs`, `OrderItem.cs`, `OrderStatus.cs`, `OrderDtos.cs`, `OrderService.cs`, `OrdersController.cs`, `DeliveryOptions.cs`, `DeliveryFeeCalculator.cs`, `Data/Configurations/OrderConfiguration.cs`, `OrderItemConfiguration.cs`, migration `AddOrders`
- Test: `tests/QuickBite.UnitTests/DeliveryFeeCalculatorTests.cs`, `tests/QuickBite.UnitTests/PlaceOrderRequestValidationTests.cs`, `tests/QuickBite.IntegrationTests/Orders/PlaceOrderTests.cs`

**Interfaces:**
- Produces:
  - `enum OrderStatus { Placed, Preparing, OutForDelivery, Delivered, Cancelled }` (stored as string).
  - `class Order { int Id; int CustomerId; Customer Customer; int RestaurantId; Restaurant Restaurant; OrderStatus Status; decimal Subtotal; decimal DeliveryFee; decimal Total; DateTimeOffset PlacedAt; DateTimeOffset StatusChangedAt; uint Version; List<OrderItem> Items }` — `Version` mapped to `xmin` as concurrency token (`.IsRowVersion()` with Npgsql). FKs Restrict. Index `(CustomerId, PlacedAt DESC)`.
  - `class OrderItem { int Id; int OrderId; int DishId; string DishName; decimal UnitPrice; int Quantity; decimal LineTotal }` — FK to Dish Restrict.
  - `class DeliveryOptions { decimal Fee = 40m; decimal FreeFromSubtotal = 500m; }` bound to section `"Delivery"`.
  - `class DeliveryFeeCalculator(IOptions<DeliveryOptions>) { decimal FeeFor(decimal subtotal) }` — `subtotal < FreeFromSubtotal ? Fee : 0m`.
  - `record OrderLineRequest([Range(1,int.MaxValue)] int DishId, [Range(1,10)] int Quantity)`
  - `record PlaceOrderRequest([Range(1,int.MaxValue)] int CustomerId, [Range(1,int.MaxValue)] int RestaurantId, [Required, MinLength(1), MaxLength(20)] List<OrderLineRequest> Items) : IValidatableObject` — `Validate` yields an error on `Items` when any `DishId` repeats ("Dish {id} appears more than once; increase its quantity instead.").
  - `OrderService.PlaceAsync(PlaceOrderRequest, CancellationToken) → Task<OrderDetailsResponse>`; `POST /api/orders` → 201 with Location `/api/orders/{id}` (`OrderDetailsResponse` and `GET` are defined in Task 11 — in this task create the record and a minimal `GetAsync` used by `CreatedAtAction`; Task 11 completes and tests it).
  - `TestData.PlaceOrderAsync(HttpClient, int customerId, int restaurantId, params (int dishId, int qty)[] lines) → Task<OrderDetailsResponse>`
- Check order inside `PlaceAsync`: customer exists (404) → restaurant exists (404) → restaurant open (422 "Restaurant {id} is closed") → load requested dishes by id in **one** query; problem dishes = ids not found, or `RestaurantId != request.RestaurantId`, or `!IsAvailable` → 422 with extension `problemDishIds: int[]` and a message naming them → build items with snapshot name/price, `LineTotal = UnitPrice * Quantity`, `Subtotal = Σ LineTotal`, fee, `Total`; `Status = Placed`, `PlacedAt = StatusChangedAt = now`. Log `"Order {OrderId} placed by customer {CustomerId} at restaurant {RestaurantId}, total {Total}"`.

- [ ] **Step 1: Failing unit tests**
  - `DeliveryFeeCalculatorTests` theory with spec examples: `320.00→40.00`, `499.99→40.00`, `500.00→0.00`; plus `Uses_configured_values` (`Fee 25, FreeFrom 300`: `299.99→25`, `300→0`).
  - `PlaceOrderRequestValidationTests` via `Validator.TryValidateObject(..., validateAllProperties: true)` + `Validate`: 0 items invalid, 21 items invalid, 20 valid, quantity 0 and 11 invalid (validate each line), duplicate dish invalid.
- [ ] **Step 2: Failing integration tests** (`PlaceOrderTests`; fixture: open restaurant R with dishes A ₹200, B ₹150; customer C)
  - `Places_order_with_snapshot_and_pricing`: A×1 + B×2 → 201; `Subtotal 500.00`, `DeliveryFee 0.00`, `Total 500.00`, `Status "Placed"`, lines have `DishName`, `UnitPrice`, `LineTotal 300.00` for B, `PlacedAt` ≈ now.
  - `Charges_fee_below_threshold`: A×1 → fee 40.00, total 240.00.
  - `Rejects_empty_and_too_many_items_and_bad_qty_and_duplicates` → 400 each.
  - `Unknown_customer_or_restaurant_returns_404`.
  - `Closed_restaurant_returns_422_saying_closed` (US-04 AC2): body `detail` contains "closed".
  - `Dish_from_other_restaurant_or_unavailable_returns_422_naming_dishes` (US-07 AC3): body `problemDishIds` equals both ids.
  - `Nonexistent_dish_id_returns_422_naming_it` (Review Focus #3).
- [ ] **Step 3:** Run both test projects → FAIL.
- [ ] **Step 4:** Implement entities, configs, migration `AddOrders`, calculator (registered singleton, options bound), service, controller.
- [ ] **Step 5:** Run → PASS. Add `.http` requests for success + every rejection.
- [ ] **Step 6:** Commit `feat(US-10): place an order with price snapshot and delivery fee`.

### Task 11: US-11 View an order

**Files:**
- Modify: `OrderDtos.cs`, `OrderService.cs`, `OrdersController.cs`
- Test: `Orders/ViewOrderTests.cs`

**Interfaces:**
- Produces:
  - `record OrderLineResponse(int DishId, string DishName, decimal UnitPrice, int Quantity, decimal LineTotal)`
  - `record OrderDetailsResponse(int Id, OrderStatus Status, int RestaurantId, string RestaurantName, int CustomerId, string CustomerName, DateTimeOffset PlacedAt, DateTimeOffset StatusChangedAt, IReadOnlyList<OrderLineResponse> Items, decimal Subtotal, decimal DeliveryFee, decimal Total)` (Task 17 appends two fields).
  - `OrderService.GetAsync(int id, CancellationToken) → Task<OrderDetailsResponse>`; `GET /api/orders/{id}`.
- Fetch with **one** `Select` projection (`AsNoTracking`, items projected inside) — no per-dish query.

- [ ] **Step 1: Failing tests**
  - `Returns_full_details`: all AC1 fields equal what was placed.
  - `Returns_404_for_unknown_order`.
  - `Order_details_keep_original_dish_name_and_price_after_edit` (US-06 AC2): place order, PUT dish with new name/price, GET order → original name and price, same totals.
  - `Fetches_in_single_query` (AC3): register an EF `DbCommandInterceptor` counter in `ApiFactory` (singleton `QueryCounter`, reset before the call); order with 5 dishes → GET executes ≤ 1 SELECT.
- [ ] **Step 2–4:** FAIL → implement → PASS; add `.http`.
- [ ] **Step 5:** Commit `feat(US-11): view order details`.

### Task 12: US-12 See my order history

**Files:**
- Modify: `OrderDtos.cs`, `OrderService.cs`, `OrdersController.cs`
- Test: `Orders/OrderHistoryTests.cs`

**Interfaces:**
- Produces:
  - `class OrderHistoryQuery : PagingQuery { OrderStatus? Status; }`
  - `record OrderSummaryResponse(int Id, string RestaurantName, int DishCount, decimal Total, OrderStatus Status, DateTimeOffset PlacedAt)` — `DishCount` = number of order lines (distinct dishes).
  - `OrderService.ListForCustomerAsync(int customerId, OrderHistoryQuery, CancellationToken) → Task<PagedResult<OrderSummaryResponse>>`; `GET /api/customers/{customerId}/orders` (action on `OrdersController` with absolute route).
- Sort `PlacedAt DESC, Id DESC`.

- [ ] **Step 1: Failing tests**
  - `Lists_newest_first_with_summary_fields`: 3 orders → ids in reverse order, `DishCount` and `Total` correct, no `Items` property in JSON.
  - `Filters_by_status` (advance one order to Preparing directly in DB until Task 13, then switch to the endpoint) → `?status=Preparing` → 1.
  - `Pages`: `?pageSize=2` → 2 items, TotalCount 3.
  - `Unknown_customer_returns_404`; `Customer_without_orders_gets_empty_page` (Items empty, TotalCount 0).
- [ ] **Step 2–4:** FAIL → implement → PASS; add `.http`.
- [ ] **Step 5:** Commit `feat(US-12): order history`.

### Task 13: US-13 Move an order forward

**Files:**
- Modify: `Orders/Order.cs`, `OrderService.cs`, `OrdersController.cs`, `OrderDtos.cs`
- Test: `tests/QuickBite.UnitTests/OrderStatusTransitionTests.cs`, `Orders/AdvanceOrderTests.cs`

**Interfaces:**
- Produces:
  - `void Order.AdvanceTo(OrderStatus next, DateTimeOffset now)` — allowed only `Placed→Preparing`, `Preparing→OutForDelivery`, `OutForDelivery→Delivered`; anything else throws `ConflictException($"Cannot change order {Id} from {Status} to {next}.")` (final-status message: "… is {Status} and can no longer change."). Sets `StatusChangedAt = now`.
  - `record AdvanceOrderRequest([Required] OrderStatus? Status)`; `PATCH /api/orders/{id}/status` → 200 `OrderDetailsResponse`; `OrderService.AdvanceAsync(int id, OrderStatus next, CancellationToken)`.
  - `DbUpdateConcurrencyException` on save is caught **in the service** and rethrown as `ConflictException("Order {id} was changed by someone else; reload and retry.")`.
  - Log `"Order {OrderId} status changed from {From} to {To}"`.

- [ ] **Step 1: Failing unit tests** — theory over all 25 (from,to) pairs: the 3 allowed pairs succeed and update `StatusChangedAt`; every other pair (incl. `→Cancelled`, from `Delivered`, from `Cancelled`, same status) throws `ConflictException`.
- [ ] **Step 2: Failing integration tests**
  - `Moves_through_full_lifecycle`: Preparing, OutForDelivery, Delivered each 200; `StatusChangedAt` increases.
  - `Skipping_or_backwards_returns_409` (Placed→Delivered; Preparing→Placed).
  - `Delivered_order_cannot_change` → 409.
  - `Unknown_order_404`; `Unknown_status_string_400`.
  - `Closing_restaurant_does_not_affect_existing_orders` (US-04 AC3): place order, close restaurant, advance → 200.
  - `Concurrent_advances_one_wins` (Review Focus #2): two `Task.WhenAll` PATCH Placed→Preparing; statuses are `{200, 409}`.
- [ ] **Step 3–5:** FAIL → implement → PASS; add `.http` (full lifecycle + a skip).
- [ ] **Step 6:** Commit `feat(US-13): order status lifecycle`.

### Task 14: US-14 Cancel an order

**Files:**
- Modify: `Orders/Order.cs`, `OrderService.cs`, `OrdersController.cs`
- Test: add to `OrderStatusTransitionTests.cs`; `Orders/CancelOrderTests.cs`

**Interfaces:**
- Produces: `void Order.Cancel(DateTimeOffset now)` — only from `Placed`, else `ConflictException($"Order {Id} is {Status}; it can only be cancelled while Placed.")`; sets `Status = Cancelled`, `StatusChangedAt`. `OrderService.CancelAsync(int id, CancellationToken)`; `POST /api/orders/{id}/cancel` (no body in Sprint 1) → 200 `OrderDetailsResponse`. Uses the same concurrency → 409 handling and status-change log as Task 13.

- [ ] **Step 1: Failing tests**
  - Unit: `Cancel` from Placed succeeds; from each other status throws.
  - `Cancels_placed_order` → 200, status Cancelled.
  - `Cancel_after_preparing_returns_409_with_reason`: `detail` contains "Preparing".
  - `Cancelled_order_cannot_advance` → 409 on PATCH.
  - `Unknown_order_404`.
- [ ] **Step 2–4:** FAIL → implement → PASS; add `.http` (success + late cancel as in spec Figure 4).
- [ ] **Step 5:** Commit `feat(US-14): cancel an order`.

### Task 15: Sprint 1 wrap-up — seed data, README, `.http`

**Files:**
- Create: `Data/SeedData.cs`, migration `SeedSampleData`, `README.md`
- Modify: `QuickBiteDbContext.cs` (`OnModelCreating` calls `SeedData.Apply(modelBuilder)`), `QuickBite.http`

- [ ] **Step 1:** `SeedData` via `HasData` with **fixed** ids and fixed `JoinedAt` (no `DateTime.Now`, so the migration is deterministic): 4 restaurants across Pune/Mumbai/Bengaluru (2 open), ~4 dishes each covering all categories (one unavailable), 3 customers. Use ids from 1 and let identity continue (`HasIdentityOptions(startValue: 1000)` on the key so inserts never collide with seed ids).
- [ ] **Step 2:** `dotnet ef migrations add SeedSampleData`; `dotnet test` → all green.
- [ ] **Step 3: Fresh-clone check:** `docker compose down -v && docker compose up -d && dotnet run --project src/QuickBite.Api`; `GET /api/restaurants` returns the seed. Run every request in `QuickBite.http` and confirm each returns the status written in its comment.
- [ ] **Step 4:** README: prerequisites (.NET 10 SDK, Docker), run API, run tests (Docker required for integration tests), config (`Delivery:Fee`, `Delivery:FreeFromSubtotal`), the 400-vs-422 convention (copy spec §6 wording), design note (feature folders; domain rules on entity/calculator; why snapshot lines; why no deletes; why `xmin` concurrency), endpoint table.
- [ ] **Step 5:** Commit `chore: seed data, README, complete http collection (Sprint 1 done)`; tag `sprint-1`.

### Task 16: US-15 Vegetarian dishes (Sprint 2)

**Files:**
- Modify: `Menu/Dish.cs`, `DishConfiguration.cs`, `DishDtos.cs`, `DishService.cs`, `SeedData.cs` (optional: mark seed dishes via a *new* migration, never by editing `SeedSampleData`)
- Create: migration `AddDishIsVegetarian`
- Test: `Menu/VegetarianTests.cs`, `Migrations/UpgradeFromSprint1Tests.cs`

**Interfaces:**
- Produces: `bool Dish.IsVegetarian` (column `NOT NULL DEFAULT false`); `DishRequest` gains `bool IsVegetarian = false` (optional in JSON, so Sprint 1 clients still work); `DishResponse` gains `bool IsVegetarian`; `MenuQuery` gains `bool VegetarianOnly = false`.

- [ ] **Step 1: Failing tests**
  - `Add_and_edit_can_set_vegetarian`; menu shows `IsVegetarian`; `?vegetarianOnly=true` returns only vegetarian dishes.
  - `Existing_dishes_become_non_vegetarian` (AC2, the upgrade test): in a dedicated fresh container, migrate to `SeedSampleData` with `IMigrator.MigrateAsync("SeedSampleData")`, insert a dish with raw SQL, migrate to latest → dish still there, `is_vegetarian = false`, all other columns unchanged.
- [ ] **Step 2:** FAIL. **Step 3:** Implement; `dotnet ef migrations add AddDishIsVegetarian`; inspect the generated migration — it must be a single `AddColumn` with `defaultValue: false`, no drops. **Step 4:** PASS; add `.http`.
- [ ] **Step 5:** Commit `feat(US-15): vegetarian dishes`.

### Task 17: US-16 Reason for cancellation (Sprint 2)

**Files:**
- Modify: `Orders/Order.cs`, `OrderConfiguration.cs`, `OrderDtos.cs`, `OrderService.cs`, `OrdersController.cs`, `CancelOrderTests.cs` (Sprint 1 cancel tests now send a reason)
- Create: migration `AddCancellationDetails`
- Test: `Orders/CancellationReasonTests.cs`, extend `UpgradeFromSprint1Tests.cs`

**Interfaces:**
- Produces:
  - `string? Order.CancellationReason` (varchar(250), nullable), `DateTimeOffset? Order.CancelledAt` (nullable).
  - `Order.Cancel(string reason, DateTimeOffset now)` replaces the Sprint 1 overload; sets both fields.
  - `record CancelOrderRequest([Required(AllowEmptyStrings = false), MaxLength(250)] string Reason)`; `POST /api/orders/{id}/cancel` now requires this body (missing body / blank / 251 chars → 400).
  - `OrderDetailsResponse` gains `string? CancellationReason, DateTimeOffset? CancelledAt` (null unless cancelled).

- [ ] **Step 1: Failing tests**
  - `Cancel_requires_reason` (no body, `""`, `"   "`, 251 chars) → 400; 250 chars → 200.
  - `Stores_and_shows_reason_and_time`: GET order shows both; `CancelledAt` ≈ now.
  - `Non_cancelled_orders_show_nulls`.
  - Upgrade test (AC4): migrate to `AddDishIsVegetarian`, insert a cancelled order via SQL, migrate to latest → order still `Cancelled`, reason and time null, GET returns 200 with nulls.
- [ ] **Step 2:** FAIL. **Step 3:** Implement; add migration (two nullable `AddColumn`s only). Update Sprint 1 cancel tests and `.http` to send a reason. **Step 4:** PASS.
- [ ] **Step 5:** Update README (Sprint 2 notes, upgrade path: `dotnet ef database update` on an existing DB keeps data). Commit `feat(US-16): cancellation reason`; tag `sprint-2`.

---

## Definition of done (every story)

1. All acceptance criteria have a named test (integration, plus unit where the rule is pure).
2. `dotnet test` green for the whole solution.
3. `.http` contains the success case and every failure case of the story, each with the expected status in a comment.
4. No try/catch in controllers; new errors use the three domain exceptions.
5. One commit per task with the `feat(US-xx)` prefix.
