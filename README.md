# Todo REST API

A backend REST API for managing personal tasks, built with C#, ASP.NET Core, Entity Framework Core, and SQL Server. The project focuses on practical backend engineering concepts, including authentication, authorization, layered architecture, database persistence, and API design.

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white) ![C%23](https://img.shields.io/badge/C%23-Backend-512BD4) ![EF Core](https://img.shields.io/badge/EF_Core-10-512BD4) ![SQL Server](https://img.shields.io/badge/Database-SQL_Server-CC2927) ![JWT](https://img.shields.io/badge/Auth-JWT-black)

## Features

- User registration and login with JWT Bearer authentication.
- Password hashing and automatic password hash upgrades using ASP.NET Core's `PasswordHasher<T>`.
- User-specific task access enforced through authenticated user IDs and ownership checks.
- REST endpoints for creating, retrieving, updating, and deleting tasks.
- Task completion status, due dates, creation timestamps, and priority levels (Low, Medium, High).
- Paginated task listing with search, completion and priority filters, and sorting by ID or title.
- Request validation, pagination overflow protection, centralized exception handling, and logging.
- Fixed-window request rate limiting.
- Repository and service layers with dependency injection and a shared EF Core Unit of Work.
- SQL Server migrations, foreign keys, and a unique email index.
- Swagger UI for exploring and manually testing endpoints.
- Pinned NuGet dependencies, dependency auditing, and a package lock file.

See [Current limitations](#current-limitations) for known issues in the current implementation.

## Tech stack

| Technology | Purpose |
| --- | --- |
| C# / .NET 10 | Application runtime and language |
| ASP.NET Core Web API | REST endpoints and middleware |
| Entity Framework Core 10 | ORM, change tracking, and migrations |
| SQL Server | Relational database |
| JWT Bearer / HS256 | Token-based authentication |
| ASP.NET Core PasswordHasher | Password hashing and verification |
| Swashbuckle / Swagger | OpenAPI documentation and API exploration |

## Architecture

The application follows a layered architecture. Controllers handle HTTP requests, services coordinate application logic, and repositories handle database queries and tracked entity changes. Services control when changes are committed using `IUnitOfWork`, which is implemented directly by EF Core's `Context`.

```mermaid
flowchart TD
    A[Client / Swagger] --> B[Controllers]
    B --> C[Services]
    C --> D[Repository interfaces]
    C --> E[IUnitOfWork]
    D --> F[Repository implementations]
    F --> G[Shared scoped DbContext]
    E --> G
    G --> H[(SQL Server)]
```

Repositories and `IUnitOfWork` resolve the same scoped `Context` instance. This allows services to coordinate multiple tracked changes and persist them with one `SaveChangesAsync()` call. Read-only task queries use DTO projections and no-tracking queries.

### Project structure

```text
Todo/
├── .gitignore
├── Todo.sln
├── README.md
└── Todo/
    ├── Controllers/         # HTTP endpoints
    ├── Data/                # EF Core DbContext and mappings
    ├── DTOS/                # Request, response and query contracts
    ├── Exceptions/          # Application exceptions and global handler
    ├── Migrations/          # Database schema history
    ├── Models/              # User and Todo entities
    ├── repos/
    │   ├── TodoListRepo/    # Task persistence and query operations
    │   └── User/            # User persistence and lookup operations
    ├── Services/            # Application logic and JWT generation
    ├── UnitOfWorkFolder/    # IUnitOfWork contract
    ├── Properties/         # Local launch profiles
    ├── Program.cs          # DI and middleware configuration
    ├── appsettings.json
    ├── appsettings.Development.json
    ├── packages.lock.json
    └── Todo.csproj
```

### Database design

```mermaid
erDiagram
    USERS ||--o{ TODOLISTS : owns
    USERS {
        int Id PK
        string Name
        string Email UK
        string Password "Password hash"
    }
    TODOLISTS {
        int Id PK
        int UserId FK
        string Title
        string Description
        boolean IsCompleted
        datetime CreatedAt
        datetime DueDate "Nullable"
        int Priority
    }
```

A user can own multiple tasks. Every task belongs to one user. Email addresses are normalized during registration and login, and the database enforces email uniqueness. The relationship uses cascade deletion.

## Getting started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0)
- A running SQL Server instance (Developer or Express edition is suitable for local development).
- Git and an editor or IDE such as Visual Studio (optional).
- PowerShell for the examples below.

### 1. Restore dependencies

Open the solution directory (the folder containing `Todo.sln`):

```powershell
dotnet restore Todo.sln --locked-mode
```

If dependencies have been intentionally changed, regenerate the lock file with `dotnet restore --force-evaluate` and review the resulting changes.

### 2. Configure SQL Server

From the solution directory, enter the application directory:

```powershell
cd Todo
```

The default development connection targets a local SQL Server named `localhost` and a database named `Todo`, using Windows integrated authentication. If your instance differs, override the connection string with User Secrets:

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Database=Todo;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;"
```

For SQL Server Express, change the server name to `localhost\SQLEXPRESS` if appropriate. The development certificate-trust override is for local use only; use trusted certificates and certificate validation in production.

### 3. Configure JWT authentication

The project already has a User Secrets ID. Generate a random signing key locally using PowerShell:

```powershell
$bytes = New-Object byte[] 32
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$rng.GetBytes($bytes)
$key = [Convert]::ToBase64String($bytes)
$rng.Dispose()
dotnet user-secrets set "Jwt:Key" $key
```

The issuer and audience are already defined as `TodoAPI` in `appsettings.json`. The current JWT service issues tokens valid for one hour.

Never commit your signing key or database credentials. In a deployed environment, supply secrets through environment variables (`Jwt__Key`, `ConnectionStrings__DefaultConnection`) or a managed secret store.

### 4. Apply database migrations

From the application directory containing `Todo.csproj`, install the EF Core CLI tool if it is not installed:

```powershell
dotnet tool install --global dotnet-ef --version 10.0.16
```

If the tool is already installed, check its version with `dotnet ef --version` and use a compatible EF Core 10 version.

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet ef database update
```

Alternatively, select the `Todo` project in Visual Studio's Package Manager Console and run `Update-Database` in the Development environment. Review migrations before applying them to an existing database containing important data.

### 5. Build and run

```powershell
dotnet dev-certs https --trust
dotnet build
dotnet run --launch-profile https
```

Swagger UI: **https://localhost:7198/swagger**

The HTTPS development launch profile also binds HTTP on port `5149`. Prefer HTTPS when sending credentials or tokens. Swagger is enabled only in the Development environment.

## API endpoints

### Authentication

| Method | Endpoint | Description | Success status |
| --- | --- | --- | --- |
| POST | `/api/User/register` | Register a user | `200 OK` |
| POST | `/api/User/login` | Verify credentials and issue JWT | `200 OK` |

### Tasks

All task endpoints require a valid Bearer token.

| Method | Endpoint | Description | Success status |
| --- | --- | --- | --- |
| GET | `/api/TodoList` | List the current user's tasks | `200 OK` |
| GET | `/api/TodoList/{id}` | Retrieve a task by ID | `200 OK` |
| POST | `/api/TodoList` | Create a task | `201 Created` |
| PUT | `/api/TodoList/{id}` | Update a task | `204 No Content` |
| DELETE | `/api/TodoList/{id}` | Delete a task | `204 No Content` |

### Query parameters

All query parameters are optional and can be combined.

| Parameter | Default | Description |
| --- | --- | --- |
| `search` | None | Match text in title or description |
| `isCompleted` | None | Filter by completion status (`true` or `false`) |
| `priority` | None | Filter by priority (`0`, `1`, `2`, or enum name) |
| `sortBy` | `id` | Sort by `id` or `title` |
| `descending` | `false` | Reverse the sort direction |
| `pageNumber` | `1` | Page number (minimum 1) |
| `pageSize` | `10` | Results per page (1–100) |

Priority values: `0` = Low, `1` = Medium, `2` = High. JSON uses numeric enum values by default.

Example:

```http
GET /api/TodoList?search=study&isCompleted=false&priority=1&sortBy=title&descending=false&pageNumber=1&pageSize=10
Authorization: Bearer <your-token>
```

The paginated response contains `items`, `pageNumber`, `pageSize`, `totalCount`, and `totalPages`.

## Example workflow

The following examples use Swagger or an HTTP client against `https://localhost:7198`.

### Register

`POST /api/User/register`

```json
{
  "name": "Demo User",
  "email": "demo@example.com",
  "password": "Demo-Password-2026!"
}
```

Registration requires a name, a valid email (maximum 254 characters), and a password of 15–256 characters. Use a different password for real accounts.

### Log in

`POST /api/User/login`

```json
{
  "email": "demo@example.com",
  "password": "Demo-Password-2026!"
}
```

Example response (illustrative token):

```json
{
  "token": "<jwt-token>",
  "name": "Demo User",
  "email": "demo@example.com"
}
```

In Swagger, click **Authorize** and paste the token without the `Bearer` prefix. For other HTTP clients, send `Authorization: Bearer <your-token>`.

### Create a task

`POST /api/TodoList`

```json
{
  "title": "Study ASP.NET Core",
  "description": "Review EF Core change tracking",
  "dueDate": null,
  "priority": 1
}
```

A successful request returns `201 Created`, a task response containing its generated ID, and a `Location` header identifying the new resource. Newly created tasks default to incomplete. Medium is the entity's default priority; the current create mapping does not yet honor other requested priorities (see limitations below).

### Update a task

`PUT /api/TodoList/1` (replace `1` with the actual ID)

```json
{
  "title": "Study ASP.NET Core",
  "description": "Review completed",
  "dueDate": null,
  "isCompleted": true,
  "priority": 1
}
```

Send all editable fields when using PUT. The endpoint currently returns `204 No Content` for a matching owned task, but update persistence needs the tracking fix noted below.

### Delete a task

`DELETE /api/TodoList/1`

The endpoint returns `204 No Content` on successful deletion. A missing task or a task owned by another user returns `404 Not Found`.

## Security and error handling

- JWT validation checks the signing key, issuer, audience, lifetime, signing algorithm, and positive user identifier.
- Task queries and write operations use the authenticated user's ID to scope access.
- Passwords are hashed, not stored as plaintext.
- Duplicate registration is checked in the service and enforced by the unique SQL Server index; uniqueness violations are mapped to HTTP `409`.
- Unexpected exceptions are logged internally and returned as generic HTTP `500` responses.
- The current fixed-window policy allows 10 requests per 10-second window with a queue of five, shared across both controllers in one application instance. Rejected requests use the framework's default `503` status.

| Status | Meaning |
| --- | --- |
| `400 Bad Request` | Invalid request model or query parameters |
| `401 Unauthorized` | Missing or invalid token, or invalid login credentials |
| `404 Not Found` | Task not found or not owned by the current user |
| `409 Conflict` | Duplicate email registration |
| `500 Internal Server Error` | Unexpected server error |
| `503 Service Unavailable` | Rate limiter rejection (current default) |

## Testing and development roadmap

This repository currently contains the application project only; no automated test project is included in this snapshot. Swagger can be used for manual verification of registration, login, task CRUD, ownership isolation, and query behavior. The existing `Todo.http` still contains a template request and is not a complete test suite.

### Current limitations

- `TodoListRepo.UpdateTodoListAsync()` retrieves an untracked entity with `AsNoTracking()`. Its changes will not be persisted by `SaveChangesAsync()` unless the entity is tracked or explicitly attached for update.
- `TodoListService.AddTodoListAsync()` currently omits priority when constructing the entity and response DTO. Creation therefore uses the entity default of Medium, while the immediate response can report Low (`0`). Subsequent reads reflect the stored priority.
- Todo DTOs permit titles up to 100 characters and descriptions up to 400, while EF Core and the migration snapshot enforce 50 and 200 respectively. Use the smaller limits until the mappings and schema are aligned.
- Error response formatting and rate limiting can be refined; the current limiter does not partition requests per user or client.

### Planned improvements

- [ ] Resolve the tracking, priority mapping, and validation consistency issues above.
- [ ] Add NUnit unit tests and API integration tests covering business logic and authorization.
- [ ] Standardize errors using ProblemDetails and return appropriate rate-limit responses.
- [ ] Add task dependencies and richer task-management business rules.
- [ ] Add CI builds, automated testing, and deployment documentation.

## Author

Mohamed Adel — Computer Science student focused on backend development with C# and ASP.NET Core.

This is an ongoing learning and portfolio project, not a production-ready service.
