# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Project

A demo task-management REST API (ASP.NET Core, .NET 10, controllers) built as a learning project by a Java/Spring Boot developer. Keep code simple and conventional C#/ASP.NET; avoid over-engineering, but follow standard practices. Solution file is `TaskManager.slnx` with two projects: `TaskManagerApi` and `TaskManagerApi.Tests`.

## Commands

Run from the repo root.

```bash
dotnet build TaskManager.slnx
dotnet test TaskManager.slnx                                   # needs no database
dotnet test --filter "FullyQualifiedName~TaskServiceTests"     # one class (or a method name)
dotnet run --project TaskManagerApi --launch-profile http      # http://localhost:5236, Development
```

First-time database setup (MySQL 8 on localhost:3306, database `task_manager_dotnet`, created by the migrations):

```bash
dotnet tool restore                                            # installs dotnet-ef (pinned in dotnet-tools.json)
ASPNETCORE_ENVIRONMENT=Development dotnet ef database update --project TaskManagerApi
```

- The app does not migrate on startup; run `dotnet ef database update` after pulling new migrations.
- `ASPNETCORE_ENVIRONMENT=Development` is needed for `dotnet ef` so it reads the local connection string from `appsettings.Development.json` (the `http` launch profile sets it for `dotnet run`).
- New migration: `dotnet ef migrations add <Name> --project TaskManagerApi`.
- The local MySQL password is in `appsettings.Development.json` (a deliberate demo choice, local DB only). `appsettings.json`, `appsettings.UAT.json` and `appsettings.Production.json` have no password; real environments must override it with the `ConnectionStrings__TaskDb` environment variable.
- OpenAPI JSON is served in Development only: `/openapi/v1.json` (no UI). `postman-curls.txt` has sample requests.

## Architecture

Request flow: `Controllers/TasksController` → `Services/ITaskService` (`TaskService`) → `Data/TaskDbContext` (EF Core) → MySQL. Request/response DTOs are in `Dtos/`, as plain classes with `{ get; set; }` properties, one class per file; the entity is `Models/TaskItem` and its enum `Enums/TaskItemStatus`. DTOs and enums must not reference anything service-specific (entities, services, `Data`, `Exceptions`) so they can later move into a shared contracts package; entity-to-DTO mapping lives in `TaskService`.

**All error responses are RFC 9457 `ProblemDetails`, built in one place: `ErrorHandling/GlobalExceptionHandler`** (the single `IExceptionHandler`, registered in `Program.cs`). It plays the role of one Spring `@ControllerAdvice`:
- `Exceptions/` has plain exception classes (they extend `Exception`, the C# equivalent of `RuntimeException`) with no shared base class, each with three constructors (none, message, message + inner exception), a default message, and a `StatusCode` (`HttpStatusCode`) from the `IHasHttpStatus` interface: `NotFoundException` 404, `BadRequestException` 400, `UnauthorizedException` 401, `ForbiddenException` 403 (the last two are examples, unused until the API has auth). The handler maps anything that implements `IHasHttpStatus` to its status, so adding an exception means adding one class and no handler change. The `title`/`type` come from ASP.NET's defaults for that status.
- Business exceptions are logged where they are thrown (`TaskService` logs a warning, then throws `NotFoundException`), so the handler doesn't log them again. If you pass an inner exception, log it at the throw site.
- Anything else becomes a generic 500 that doesn't leak the message. The handler logs it at Error itself: the exception middleware does not log exceptions that an `IExceptionHandler` handles (covered by a test).
- Validation 400s are not exceptions and do not go through the handler: `[ApiController]` short-circuits before the action. The framework's default response is used as is (standard `ValidationProblemDetails` with an `errors` object, no `detail`), with no custom code. They are deliberately not logged. Don't add a class-level `[Produces("application/json")]` to the controller: it would override the `application/problem+json` content type.

**Convention: one type per file, methods and constructors use block bodies (`{ }`), not `=>`, and DTOs are classes, not records.** (Lambdas, switch arms and get-only properties may still use `=>`.) Public members go before private ones, with private helpers at the bottom.

**DTO note:** (Positional records need validation attributes on constructor parameters, not `[property: ...]`, or MVC throws at runtime. Plain classes avoid that.)

**Database:** provider is Oracle's official `MySql.EntityFrameworkCore` (`UseMySQL`), chosen because Pomelo has no EF Core 10 release. Migrations in `TaskManagerApi/Migrations`: `InitialCreate` (schema) and `SeedSampleTasks` (3 sample rows inserted via `InsertData`, ids 1-3, hand-written; `Down` deletes them). Seed data is deliberately a migration, not `HasData`, so test schemas built with `EnsureCreated` stay empty. The table is `task_items` with lowercase snake_case columns (`due_date`, `created_at`, ...), set explicitly in `TaskDbContext.OnModelCreating` (EF's default would be `Tasks`/PascalCase, and the entity can't be called `Task`, which clashes with `System.Threading.Tasks.Task`). Date columns are `datetime(6)` via `HasPrecision(6)`; this provider still returns fractional seconds truncated on read.

## Tests

`TaskManagerApi.Tests` mirrors the source layout and uses SQLite in memory only, so no MySQL is needed:
- `Services/TaskServiceTests`: unit tests of `TaskService` against its own SQLite connection, with a fake `TimeProvider` and a capturing logger.
- `Integration/TasksApiTests`: end-to-end HTTP tests through the real pipeline. `Integration/TaskApiFactory` is a `WebApplicationFactory<Program>` that removes the MySQL `DbContext` registration (both `DbContextOptions<TaskDbContext>` and `IDbContextOptionsConfiguration<TaskDbContext>`, or EF sees two providers), swaps in SQLite, and calls `EnsureCreated()`. Each test class instance (so each test) gets its own factory and empty database.

Because tests run on SQLite, they do not exercise the MySQL migrations or provider; check those against a real database.
