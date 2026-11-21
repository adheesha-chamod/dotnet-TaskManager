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

Request flow: `Controllers/TasksController` → `Services/ITaskService` (`TaskService`) → `Data/TaskDbContext` (EF Core) → MySQL. Request/response records are in `Dtos/`; the entity is `Models/TaskItem`.

**Error handling is split across three places, all producing RFC 9457 `ProblemDetails`.** Read these together before changing any error behaviour:
- `TaskService` logs a warning and throws `Exceptions/NotFoundException` for a missing id; the controller has no not-found logic.
- `ErrorHandling/NotFoundExceptionHandler` (404) and `GlobalExceptionHandler` (generic 500) are `IExceptionHandler`s registered in `Program.cs`; order matters, first to return true wins. They deliberately don't log, since the throwing code or the exception middleware already did.
- Validation 400s are not exceptions. `[ApiController]` short-circuits before the action runs. `Program.cs` customises `InvalidModelStateResponseFactory` to log a warning and return `ValidationProblemDetails` with a `detail` line. Don't add a class-level `[Produces("application/json")]` to the controller: it overrides the `application/problem+json` content type on these 400s.

**Validation attributes on request records must go on the constructor parameters** (`[Required] string Title`), not `[property: ...]`. MVC throws at runtime for records with property-targeted validation attributes.

**Database:** provider is Oracle's official `MySql.EntityFrameworkCore` (`UseMySQL`), chosen because Pomelo has no EF Core 10 release. Migrations in `TaskManagerApi/Migrations`: `InitialCreate` (schema) and `SeedSampleTasks` (3 sample rows inserted via `InsertData`, ids 1-3, hand-written; `Down` deletes them). Seed data is deliberately a migration, not `HasData`, so test schemas built with `EnsureCreated` stay empty. Date columns are `datetime(6)` via `HasPrecision(6)`; this provider still returns fractional seconds truncated on read.

## Tests

`TaskManagerApi.Tests` mirrors the source layout and uses SQLite in memory only, so no MySQL is needed:
- `Services/TaskServiceTests`: unit tests of `TaskService` against its own SQLite connection, with a fake `TimeProvider` and a capturing logger.
- `Integration/TasksApiTests`: end-to-end HTTP tests through the real pipeline. `Integration/TaskApiFactory` is a `WebApplicationFactory<Program>` that removes the MySQL `DbContext` registration (both `DbContextOptions<TaskDbContext>` and `IDbContextOptionsConfiguration<TaskDbContext>`, or EF sees two providers), swaps in SQLite, and calls `EnsureCreated()`. Each test class instance (so each test) gets its own factory and empty database.

Because tests run on SQLite, they do not exercise the MySQL migrations or provider; check those against a real database.
