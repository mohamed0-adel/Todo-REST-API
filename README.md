# Todo REST API

An ASP.NET Core API for managing personal tasks. Users can set due dates and priorities, search their own tasks, and filter by completion status.

![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white) ![EF Core 10](https://img.shields.io/badge/EF_Core-10-512BD4) ![SQL Server](https://img.shields.io/badge/Database-SQL_Server-CC2927) ![JWT](https://img.shields.io/badge/Auth-JWT-black) [![NUnit](https://img.shields.io/badge/Tests-NUnit-267A36)](#testing)

[Getting started](#getting-started) · [API endpoints](#api-endpoints) · [Testing](#testing) · [Roadmap](#roadmap)

## Features

- Register and sign in with email and password to receive a JWT.
- Keep tasks private with ownership checks on every task query and mutation.
- Create tasks with an optional description, due date, and priority.
- Search titles and descriptions, then filter by completion status and priority.
- Sort by ID or title and page through results with up to 100 tasks per page.
- Explore authenticated requests in Swagger UI.

## Tech stack

| Area | Tools |
| --- | --- |
| API | C#, .NET 10, ASP.NET Core, Swagger |
| Persistence | Entity Framework Core 10, SQL Server |
| Authentication | JWT Bearer, ASP.NET Core Identity password hashing |
| Unit testing | NUnit, Moq |

## Architecture

Controllers translate HTTP requests into service calls. Services validate input and decide when to save changes. Dependency injection gives the repositories and `IUnitOfWork` the same EF Core `Context` for each request.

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

### Project structure

```text
Todo.sln
Todo/
├── Controllers/      # HTTP endpoints
├── Services/         # Task, account, and JWT logic
├── repos/            # Data access
├── Data/             # EF Core context and mappings
├── Migrations/       # SQL Server schema changes
└── Exceptions/       # Exceptions and HTTP error handling
Todo.Tests/           # NUnit unit tests
```

## Database design

Each task belongs to one user. SQL Server enforces uniqueness on normalized email addresses and deletes a user's tasks when the user is deleted.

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

## Getting started

Use the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), PowerShell, and a local SQL Server instance. To run only the [unit tests](#testing), you just need the SDK.

### 1. Restore the solution

Run these commands from the repository root. The remaining setup steps run inside `Todo/`.

```powershell
dotnet restore Todo.sln
Set-Location Todo
```

### 2. Configure local secrets

The example uses Windows authentication on `localhost`. For SQL Server Express, use `localhost\SQLEXPRESS`. The certificate trust override is for local development only.

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Database=Todo;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;"

$bytes = New-Object byte[] 32
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
$rng.GetBytes($bytes)
$rng.Dispose()
dotnet user-secrets set "Jwt:Key" ([Convert]::ToBase64String($bytes))
```

### 3. Apply migrations and start the API

If you need the EF Core CLI, install it with `dotnet tool install --global dotnet-ef --version 10.0.16`.

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet ef database update
dotnet dev-certs https --trust
dotnet run --launch-profile https
```

Open [Swagger UI](https://localhost:7198/swagger). Register with a name, email, and 15–256 character password. Log in with the same credentials, select **Authorize**, and paste the returned token without the `Bearer` prefix.

## API endpoints

All `/api/TodoList` routes require `Authorization: Bearer <token>`.

| Method | Route | Action | Success |
| --- | --- | --- | --- |
| POST | `/api/User/register` | Create an account | 200 |
| POST | `/api/User/login` | Get a JWT | 200 |
| GET | `/api/TodoList` | List your tasks | 200 |
| GET | `/api/TodoList/{id}` | Get one task | 200 |
| POST | `/api/TodoList` | Create a task | 201 |
| PUT | `/api/TodoList/{id}` | Update a task | 204 |
| DELETE | `/api/TodoList/{id}` | Delete a task | 204 |

Both create and update requests require a title of up to 100 characters. The optional description can contain up to 400 characters.

### Create a task

Send this JSON body to `POST /api/TodoList`. Priority values are Low (`0`), Medium (`1`, the default), and High (`2`).

```json
{
  "title": "Study ASP.NET Core",
  "description": "Review EF Core change tracking",
  "dueDate": null,
  "priority": 2
}
```

The response includes the generated ID and a `Location` header pointing to the new task.

### Update a task

Send all editable fields (`title`, `description`, `dueDate`, `isCompleted`, and `priority`) to `PUT /api/TodoList/{id}`. The repository loads the signed-in user's task with `AsTracking()` so EF Core can persist changes when the service calls `SaveChangesAsync()`. A successful update returns `204 No Content`.

### Find incomplete, high-priority tasks

```http
GET /api/TodoList?search=study&isCompleted=false&priority=2&sortBy=title&pageNumber=1&pageSize=10
Authorization: Bearer <token>
```

All filters are optional. The default order is ascending by ID. Set `descending=true` to reverse it. The response includes `items`, `pageNumber`, `pageSize`, `totalCount`, and `totalPages`.

## Testing

The [NUnit suite](Todo.Tests/) includes **262 test cases** covering task and account services, controller responses, DTO validation, JWT generation, and exception handling. Moq isolates service logic from database access.

Run the suite from the repository root without starting SQL Server or the API, or configuring JWT secrets.

```powershell
dotnet test Todo.Tests/Todo.Tests.csproj
```

## Security and error handling

- Password hashes are upgraded on successful login when needed. JWTs expire after one hour.
- Invalid input returns `400`, invalid credentials or tokens return `401`, and duplicate emails return `409`.
- A missing task and a task owned by someone else both return `404`. Unexpected errors return a generic `500` response.
- Both controllers share a limit of 20 requests per minute per authenticated user or, for anonymous requests, per IP address. Excess requests return `429`.

## Roadmap

- [ ] Add SQL Server and HTTP integration tests for persistence and ownership.
- [ ] Standardize error responses with Problem Details.
- [ ] Run the NUnit suite in CI on every pull request.

## Author

[Mohamed Adel](https://github.com/mohamed0-adel) · Computer Science student focused on backend development with C# and ASP.NET Core.
