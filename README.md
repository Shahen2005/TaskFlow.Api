# TaskFlow API

A REST API for managing projects and tasks, built with **ASP.NET Core 8**, **Entity Framework Core** and **SQL Server**.

## Features

- Full CRUD for projects and tasks
- Filtering, search, sorting and pagination (`GET /api/tasks?status=Todo&sortBy=dueDate&page=1`)
- Task status workflow with domain rules (a completed task cannot be reopened)
- Project statistics: tasks by status, overdue tasks, completion %
- Global exception handling middleware returning RFC 7807 `ProblemDetails`
- Input validation with Data Annotations
- Swagger / OpenAPI documentation
- T-SQL reporting objects: view, stored procedure, window functions, CTE (`sql/reports.sql`)
- Integration tests for every endpoint (xUnit + `WebApplicationFactory`)

## Tech stack

C# 12 · .NET 8 · ASP.NET Core Web API · EF Core 8 · SQL Server · LINQ · Swagger · xUnit

## Architecture

```
Controllers/   → HTTP layer (thin controllers)
Services/      → business logic behind interfaces (IProjectService, ITaskService)
Data/          → EF Core DbContext and Fluent API configuration
Models/        → domain entities (BaseEntity → Project, TaskItem)
Dtos/          → request/response contracts (records) and mapping
Middleware/    → global error handling
sql/           → T-SQL scripts
tests/         → xUnit tests (TaskFlow.Api.Tests)
```

Principles used: dependency injection, separation of concerns, DTOs instead of exposing entities, async/await end-to-end, `AsNoTracking` for read queries.

## Getting started

Requirements: .NET 8 SDK, SQL Server or LocalDB.

```bash
git clone https://github.com/Shahen2005/TaskFlow.Api.git
cd TaskFlow.Api
dotnet run
```

Open `https://localhost:<port>/swagger`. The database is created automatically on first run.
To use another SQL Server instance, change `ConnectionStrings:DefaultConnection` in `appsettings.json`.

## Tests

```bash
dotnet test TaskFlow.Api.sln
```

The tests start the whole API in memory with `WebApplicationFactory` and send real HTTP requests,
so validation, error handling, services and EF Core queries are all covered.
SQL Server is replaced by an in-memory SQLite database, so no database setup is needed.

## Endpoints

| Method | Route | Description |
|---|---|---|
| GET | `/api/projects` | List projects with task counters |
| GET | `/api/projects/{id}` | Get project |
| GET | `/api/projects/{id}/stats` | Project statistics |
| POST | `/api/projects` | Create project |
| DELETE | `/api/projects/{id}` | Delete project (cascade) |
| GET | `/api/tasks` | Filter / search / sort / paginate tasks |
| GET | `/api/tasks/{id}` | Get task |
| POST | `/api/tasks` | Create task |
| PUT | `/api/tasks/{id}` | Update task |
| PATCH | `/api/tasks/{id}/status` | Change status |
| DELETE | `/api/tasks/{id}` | Delete task |

## Example

```http
POST /api/tasks
Content-Type: application/json

{
  "title": "Design database schema",
  "priority": "High",
  "dueDate": "2026-12-20T00:00:00Z",
  "projectId": 1
}
```

`priority` is optional: `Low`, `Medium`, `High` or `Critical`. A new task defaults to `Medium`; `PUT` without it keeps the current priority.
