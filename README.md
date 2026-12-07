# RiverBooks

RiverBooks is a modular-monolith bookstore API built with ASP.NET Core and .NET 11. One web application hosts independently organized business modules for the book catalog, users and carts, order processing, email delivery, and sales reporting. The modules share a process and communicate through explicit contracts and MediatR rather than being deployed as separate services.

## Contents

- [Architecture](#architecture)
- [Modules and projects](#modules-and-projects)
- [NuGet packages](#nuget-packages)
- [Technology and external services](#technology-and-external-services)
- [Requirements and local setup](#requirements-and-local-setup)
- [Configuration](#configuration)
- [Database migrations](#database-migrations)
- [HTTP API and examples](#http-api-and-examples)
- [Tests](#tests)
- [Repository layout](#repository-layout)

## Architecture

```mermaid
flowchart LR
    Client["HTTP client<br/>.http / Bruno"] --> Web["RiverBooks.Web<br/>ASP.NET Core host"]
    Web --> Books["Books module<br/>catalog + BookDbContext"]
    Web --> Users["Users module<br/>Identity + cart + UsersDbContext"]
    Web --> Orders["Order Processing module<br/>orders + OrderProcessingDbContext"]
    Web --> Email["Email Sending module<br/>MongoDB outbox + worker"]
    Web --> Reports["Reporting module<br/>SQL reports + sales ingestion"]

    Users -. "Books.Contracts<br/>MediatR query" .-> Books
    Users -. "OrderProcessing.Contracts<br/>create order" .-> Orders
    Users -. "EmailSending.Contracts<br/>send email" .-> Email
    Orders -. "Users.Contracts<br/>address/user queries" .-> Users
    Orders -. "EmailSending.Contracts<br/>send confirmation" .-> Email
    Orders -. "OrderProcessing.Contracts<br/>order-created event" .-> Reports
    Reports -. "Books.Contracts<br/>book details query" .-> Books

    Books --> BooksDB[("SQL Server")]
    Users --> UsersDB[("SQL Server")]
    Orders --> OrdersDB[("SQL Server")]
    Reports --> ReportsDB[("SQL Server reporting data")]
    Email --> Mongo[("MongoDB<br/>email outbox")]
    Orders --> Redis[("Redis<br/>address cache")]
    Email --> SMTP["SMTP server<br/>localhost:2525 by default"]
```

The host registers each module through its service-registration extension, collects the assemblies containing MediatR handlers, and then configures shared validation, logging, authentication, and endpoint middleware. Each module owns its application logic and, where needed, its persistence context. Database connection strings are separately named, but can point to the same SQL Server database when appropriate.

The shared-kernel project contains the cross-cutting primitives used by modules, including domain/integration event abstractions, a MediatR domain-event dispatcher, and validation/logging pipeline behaviors. Contracts projects define the messages and DTOs needed for cross-module calls without making a module depend on another module's internal implementation.

### Example: cart checkout and order creation

```mermaid
sequenceDiagram
    actor Client
    participant Web as RiverBooks.Web
    participant Users as Users module
    participant Bus as MediatR
    participant Books as Books module
    participant Orders as Order Processing module
    participant Email as Email Sending module
    participant Reports as Reporting module

    Client->>Web: POST /cart/checkout (JWT)
    Web->>Users: Checkout command
    Users->>Bus: Read book details / user addresses
    Bus->>Books: Books.Contracts query
    Bus->>Orders: CreateOrderCommand
    Orders-->>Users: Order details
    Users->>Bus: Queue confirmation email command
    Bus->>Email: EmailSending.Contracts command
    Email-->>Email: Store in MongoDB outbox
    Note over Email: Hosted worker sends queued email asynchronously
    Orders->>Bus: OrderCreatedIntegrationEvent
    Bus->>Reports: Ingest sale details
    Reports->>Bus: Query book title and author
    Bus->>Books: BookDetailsQuery
```

MediatR dispatch in these flows is in-process; this solution does not currently use a message broker. The email outbox is persisted in MongoDB and processed by a hosted background service.

## Modules and projects

| Module/project | Responsibility |
| --- | --- |
| `RiverBooks.Web` | ASP.NET Core entry point. Configures FastEndpoints, JWT authentication, OpenAPI/Swagger, Serilog, MediatR, validation behaviors, and module services. |
| `Books Module/RiverBooks.Books` | Catalog endpoint handlers, book model and service, repository, `BookDbContext`, and Books migrations. Supports listing, fetching, creating, deleting, and changing a book's price. |
| `Books Module/RiverBooks.Books.Contracts` | Public module messages and response types, including the book-details query used by other modules. |
| `Users Module/RiverBooks.Users` | ASP.NET Core Identity-backed registration/login, addresses, cart management and checkout use cases; repositories; `UsersDbContext`; Users migrations; and integration handlers. |
| `Users Module/RiverBooks.Users.Contracts` | User/address query contracts and address-related integration message types for other modules. |
| `OrderProcessing Module/RiverBooks.OrderProcessing` | Order and order-item domain, checkout command handling, order listing, persistence and migrations, address caching, and order-created event publication. |
| `OrderProcessing Module/OrderProcessing.Contracts` | Order creation command, order details, and order-created integration event shared with Users and Reporting. |
| `EmailSending Module/RiverBooks.EmailSending` | MongoDB email outbox, send-email command handling, SMTP implementation, background outbox processor, and email listing endpoint. |
| `EmailSending Module/RiverBooks.EmailSending.Contracts` | Send-email command contract used by other modules. |
| `Reporting Module/RiverBooks.Reporting` | Monthly top-sales endpoints, direct SQL reporting, and event-driven ingestion of order sales into reporting data. |
| `RiverBooks.SharedKernel` | Shared result/validation and MediatR pipeline support, domain-event interfaces/base types, integration-event base type, and event dispatching. |

### Module boundaries and persistence

- Books, Users, and Order Processing each have their own EF Core `DbContext` and migration history. Their connection strings are `BooksConnectionString`, `UsersConnectionString`, and `OrderProcessingConnectionString`.
- Reporting uses SQL connections for its reporting queries and ingestion (`ReportingConnectionString` and `OrderProcessingConnectionString` are used by its services); it does not register a separate EF Core context.
- Email Sending stores queued email data in MongoDB, configured by the `MongoDB` settings section.
- Order Processing uses a Redis-backed address cache. The current implementation connects to Redis at `localhost`; its endpoint is hard-coded in the module.
- Cross-module code should depend on the appropriate `.Contracts` project instead of reaching into another module's implementation or database.

## NuGet packages

Package lists below are the direct package references in each project file. Versions are pinned in those project files; transitive dependencies are not listed.

| Project | Direct packages and purpose |
| --- | --- |
| `RiverBooks.Web` | `FastEndpoints` 9.0.0 (endpoint discovery/dispatch); `FastEndpoints.Security` 9.0.0 (JWT bearer integration); `FastEndpoints.Swagger` 9.0.0 (Swagger/OpenAPI support); `MediatR` 15.0.0 (in-process request and notification dispatch); `Microsoft.AspNetCore.OpenApi` 11.0.0 (ASP.NET Core OpenAPI document generation); `Microsoft.EntityFrameworkCore.Design` 11.0.0 (EF design-time tooling for migrations); `Serilog.AspNetCore` 11.0.1 (structured application logging). |
| `RiverBooks.Books` | `Ardalis.GuardClauses` 6.0.0 (domain/input guards); `Ardalis.Result` 10.1.0 (explicit operation outcomes); `FastEndpoints` 9.0.0 (catalog endpoints); `MediatR` 15.0.0 (query handlers); `Microsoft.EntityFrameworkCore` 11.0.0 (ORM); `Microsoft.EntityFrameworkCore.SqlServer` 11.0.0 (SQL Server provider); `Serilog.AspNetCore` 11.0.1 (logging integration). |
| `RiverBooks.Books.Contracts` | `Ardalis.Result` 10.1.0 (result-based contract outcomes); `MediatR` 15.0.0 (request/query contracts). |
| `RiverBooks.Users` | `Ardalis.GuardClauses` 6.0.0 (domain guards); `Ardalis.Result` 10.1.0 and `Ardalis.Result.AspNetCore` 10.1.0 (operation results and their HTTP mapping); `FastEndpoints` 9.0.0 (user/cart endpoints); `FastEndpoints.Security` 9.0.0 (security integration); `MediatR` 15.0.0 (use-case and integration dispatch); `Microsoft.AspNetCore.Identity.EntityFrameworkCore` 11.0.0 (Identity persistence); `Microsoft.EntityFrameworkCore` 11.0.0 and `Microsoft.EntityFrameworkCore.SqlServer` 11.0.0 (ORM and SQL Server provider); `Serilog.AspNetCore` 11.0.1 (logging integration). |
| `RiverBooks.Users.Contracts` | `Ardalis.Result` 10.1.0 (result-based contracts); `MediatR` 15.0.0 (query contracts). |
| `RiverBooks.OrderProcessing` | `Ardalis.GuardClauses` 6.0.0 (domain guards); `Ardalis.Result` 10.1.0 (operation outcomes); `FastEndpoints` 9.0.0 and `FastEndpoints.Security` 9.0.0 (endpoint and security integration); `MediatR` 15.0.0 (commands/events); `System.Security.Cryptography.Pkcs` 11.0.0 (PKCS cryptographic APIs); `Microsoft.AspNetCore.Identity.EntityFrameworkCore` 11.0.0 (Identity EF integration reference); `Microsoft.EntityFrameworkCore` 11.0.0 and `Microsoft.EntityFrameworkCore.SqlServer` 11.0.0 (ORM and SQL Server provider); `Serilog.AspNetCore` 11.0.1 (logging integration); `StackExchange.Redis` 3.5.0 (Redis cache client). |
| `OrderProcessing.Contracts` | `Ardalis.Result` 10.1.0 (result-based contract outcomes); `MediatR` 15.0.0 (request and notification contracts). |
| `RiverBooks.EmailSending` | `Ardalis.Result` 10.1.0 (operation outcomes); `FastEndpoints` 9.0.0 and `FastEndpoints.Security` 9.0.0 (email listing endpoint/security integration); `MailKit` 5.0.0 (SMTP client); `MongoDB.Driver` 3.14.1 (MongoDB outbox persistence); `Serilog.AspNetCore` 11.0.1 (logging integration); `System.Security.Cryptography.Pkcs` 11.0.0 (PKCS cryptographic APIs). |
| `RiverBooks.EmailSending.Contracts` | `Ardalis.Result` 10.1.0 (result-based command outcome); `MediatR` 15.0.0 (send-email command). |
| `RiverBooks.Reporting` | `Ardalis.Result` 10.1.0 (operation outcomes); `Dapper` 2.1.100 (lightweight SQL mapping); `FastEndpoints` 9.0.0 and `FastEndpoints.Security` 9.0.0 (report endpoints/security integration); `MediatR` 15.0.0 (reporting handlers); `Microsoft.Data.SqlClient` 8.0.0 (SQL Server connectivity); `Serilog.AspNetCore` 11.0.1 (logging integration). |
| `RiverBooks.SharedKernel` | `Ardalis.GuardClauses` 6.0.0 (guard helpers); `MediatR` 15.0.0 (pipeline and event dispatch); `Ardalis.Result` 10.1.0 and `Ardalis.Result.FluentValidation` 10.1.0 (result types and validation integration); `FluentValidation` 12.2.0 (request validation). |

Test projects use `xunit.v3` 4.0.4 and `xunit.runner.visualstudio` 4.0.2 for tests and discovery, `Microsoft.NET.Test.Sdk` 18.12.0 for the .NET test runner, `FluentAssertions` 8.11.0 for readable assertions, and `coverlet.collector` 10.1.1 for coverage collection. Books and Users also reference `FastEndpoints.Testing` 9.0.0 for endpoint test support. Order Processing uses `TngTech.ArchUnitNET.xUnit` 0.13.5 for architecture tests. The Users tests also reference `System.Security.Cryptography.Pkcs` 11.0.0. The test projects directly reference their system under test (Books and Users test projects reference the Web host; Order Processing tests reference the module).

## Technology and external services

| Technology | Use |
| --- | --- |
| .NET 11 / ASP.NET Core | Runtime and HTTP host. |
| FastEndpoints | HTTP API endpoint implementation and discovery. |
| MediatR | In-process module requests, commands, notifications, and integration-event handling. |
| Entity Framework Core + SQL Server | Books, Users, and Order Processing persistence and migrations. |
| Dapper + Microsoft.Data.SqlClient | Reporting SQL access. |
| MongoDB | Email outbox persistence. |
| Redis | Order address cache. |
| MailKit + Papercut SMTP | SMTP email delivery; the current sender targets `localhost:2525`. |
| Serilog | Structured console logging, configured through application settings. |
| FluentValidation | Request validation integrated into the MediatR pipeline. |
| Bruno / `.http` files | Manual API requests. The repository includes both `BrunoFiles/` and `HttpFiles/`. |

SQL Server, MongoDB, Redis, and an SMTP test server are external dependencies for the corresponding features. Running just the host without those services does not make their data-backed features operational.

## Requirements and local setup

- .NET 11 SDK (the repository pins the SDK feature band in [`global.json`](global.json)).
- SQL Server for Books, Users, Order Processing, and reporting data.
- MongoDB for the email outbox.
- Redis for Order Processing's address cache.
- SMTP test server listening on port `2525` to test email delivery (for example, Papercut SMTP).
- EF Core CLI (`dotnet-ef`) if applying or creating migrations.
- Docker is optional and can run local instances of the external services.

Restore, build, and start the web API from the repository root:

```bash
dotnet restore RiverBooks.slnx
dotnet build RiverBooks.slnx
dotnet run --project RiverBooks.Web/RiverBooks.Web.csproj --launch-profile http
```

The `http` launch profile listens at `http://localhost:5104`. The `https` profile listens at `https://localhost:7094`. The host maps the OpenAPI JSON document in Development at `/openapi/v1.json`, for example `http://localhost:5104/openapi/v1.json`.

### Optional local dependency containers

These are examples for local development. Choose secure local-only credentials, and do not reuse development passwords outside your machine.

```bash
docker run --name riverbooks-redis -p 6379:6379 -d redis
docker run --name riverbooks-mongo -p 27017:27017 -d mongo
docker run --name riverbooks-papercut -p 2525:2525 -p 8080:8080 -d changemakerstudiosus/papercut-smtp:latest
```

For SQL Server, use the official SQL Server container image appropriate for your host architecture and follow Microsoft's current container setup instructions. Configure the application with your chosen server, database, and credentials; do not copy credentials from sample files or documentation.

## Configuration

The host uses the standard ASP.NET Core configuration providers. Use User Secrets for local development and environment variables or a secret manager in deployed environments. The repository's default JWT setting is only a development placeholder: override it with a long, random secret before using the API beyond local development. Do not commit credentials, SMTP secrets, or production JWT signing keys.

Required/consumed configuration keys include:

| Key | Used by |
| --- | --- |
| `Auth:JwtSecret` | Web host JWT signing. `Program.cs` fails at startup if this setting is absent. Supply a long, random secret appropriate to the environment. |
| `ConnectionStrings:BooksConnectionString` | Books EF Core context. |
| `ConnectionStrings:UsersConnectionString` | Users/Identity EF Core context. |
| `ConnectionStrings:OrderProcessingConnectionString` | Order Processing EF Core context and a Reporting service. |
| `ConnectionStrings:ReportingConnectionString` | Reporting SQL service. |
| `MongoDB:ConnectionString` | MongoDB client for the email outbox. |
| `MongoDB:DatabaseName` | MongoDB database name for email outbox data. |

Initialize User Secrets (the Web project already has a `UserSecretsId`) and provide values locally:

```bash
dotnet user-secrets set --project RiverBooks.Web/RiverBooks.Web.csproj \
  "Auth:JwtSecret" "<long-random-local-signing-secret>"
dotnet user-secrets set --project RiverBooks.Web/RiverBooks.Web.csproj \
  "ConnectionStrings:BooksConnectionString" "<books-sql-server-connection-string>"
dotnet user-secrets set --project RiverBooks.Web/RiverBooks.Web.csproj \
  "ConnectionStrings:UsersConnectionString" "<users-sql-server-connection-string>"
dotnet user-secrets set --project RiverBooks.Web/RiverBooks.Web.csproj \
  "ConnectionStrings:OrderProcessingConnectionString" "<order-processing-sql-server-connection-string>"
dotnet user-secrets set --project RiverBooks.Web/RiverBooks.Web.csproj \
  "ConnectionStrings:ReportingConnectionString" "<reporting-sql-server-connection-string>"
dotnet user-secrets set --project RiverBooks.Web/RiverBooks.Web.csproj \
  "MongoDB:ConnectionString" "mongodb://localhost:27017"
dotnet user-secrets set --project RiverBooks.Web/RiverBooks.Web.csproj \
  "MongoDB:DatabaseName" "RiverBooksEmail"
```

Environment variables can override configuration. Use double underscores for nested keys, such as `Auth__JwtSecret` and `ConnectionStrings__BooksConnectionString`.

**Current implementation notes:** the Redis client connects to `localhost` and the email sender connects to SMTP at `localhost:2525`; neither address is currently configurable. Set up those services at the expected local endpoints when exercising those features. The anonymous `/flushcache` endpoint executes Redis `FLUSHDB`, so it clears every key in the selected Redis database; do not expose it or the anonymous email-listing endpoint to untrusted networks.

## Database migrations

Install the EF CLI if it is not already available:

```bash
dotnet tool install --global dotnet-ef
```

Each EF Core context owns migrations in its module. Apply them separately using the Web project as startup project:

```bash
dotnet ef database update \
  --project "Books Module/RiverBooks.Books/RiverBooks.Books.csproj" \
  --startup-project RiverBooks.Web/RiverBooks.Web.csproj \
  --context BookDbContext

dotnet ef database update \
  --project "Users Module/RiverBooks.Users/RiverBooks.Users.csproj" \
  --startup-project RiverBooks.Web/RiverBooks.Web.csproj \
  --context UsersDbContext

dotnet ef database update \
  --project "OrderProcessing Module/RiverBooks.OrderProcessing/RiverBooks.OrderProcessing.csproj" \
  --startup-project RiverBooks.Web/RiverBooks.Web.csproj \
  --context OrderProcessingDbContext
```

When applying migrations for a specific environment, append `-- --environment <EnvironmentName>` to each command. Confirm the effective connection strings before applying migrations so they target the intended database.

Create a migration in the project that owns the context/model being changed. For example:

```bash
dotnet ef migrations add <MigrationName> \
  --project "Books Module/RiverBooks.Books/RiverBooks.Books.csproj" \
  --startup-project RiverBooks.Web/RiverBooks.Web.csproj \
  --context BookDbContext \
  --output-dir Data/Migrations
```

Use the corresponding Users or Order Processing project and context for changes to those models. Reporting and Email Sending currently do not have EF Core migration contexts.

## HTTP API and examples

The API is implemented with FastEndpoints. Catalog and account registration/login endpoints are anonymous. Cart, checkout, order listing, and address endpoints use the authenticated user's JWT. The table reflects the repository's current routes and endpoint configuration:

| Method | Route | Description | Access |
| --- | --- | --- | --- |
| `GET` | `/books` | List catalog books. | Anonymous |
| `GET` | `/books/{Id}` | Get a book. | Anonymous |
| `POST` | `/books` | Create a book. | Anonymous |
| `DELETE` | `/books/{Id}` | Delete a book. | Anonymous |
| `POST` | `/books/{Id}/pricehistory` | Update a book's price. | Anonymous |
| `POST` | `/users` | Register a user. | Anonymous |
| `POST` | `/users/login` | Log in and receive a JWT. | Anonymous |
| `GET` | `/users/addresses` | List the signed-in user's addresses. | JWT |
| `POST` | `/users/addresses` | Add an address to the signed-in user's account. | JWT |
| `GET` | `/cart` | List the signed-in user's cart. | JWT |
| `POST` | `/cart` | Add a book to the signed-in user's cart. | JWT |
| `POST` | `/cart/checkout` | Create an order from the signed-in user's cart. | JWT |
| `GET` | `/orders` | List orders for the signed-in user. | JWT |
| `POST` | `/flushcache` | Flush the Redis database (`FLUSHDB`; clears all keys in the selected database). | Anonymous currently; restrict before exposing |
| `GET` | `/emails` | List email outbox entries. | Anonymous currently; restrict before exposing |
| `GET` | `/topsales?month={month}&year={year}` | Monthly top-sales report using the direct SQL reporting service. | Anonymous currently |
| `GET` | `/topsales2?month={month}&year={year}` | Monthly top-sales report using ingested sales data. | Anonymous currently |

Ready-to-run request examples, including registration/login, JWT-protected cart and checkout requests, are in [`HttpFiles/RiverBooks.Web.http`](HttpFiles/RiverBooks.Web.http). Replace sample IDs, credentials, and token values with data from your local run. A Bruno collection is available in [`BrunoFiles/RiverBooks.Web - v1`](BrunoFiles/RiverBooks.Web%20-%20v1/).

## Tests

Run all solution tests:

```bash
dotnet test RiverBooks.slnx
```

The solution contains Books, Users, and Order Processing test projects. Some endpoint/integration tests may depend on the configured SQL Server and other external services; provide suitable test-environment configuration and apply the relevant migrations before running tests that need a database. The Order Processing project also includes architecture/dependency tests.

## Repository layout

```text
.
├── Books Module/
│   ├── RiverBooks.Books/                 # Catalog implementation and migrations
│   ├── RiverBooks.Books.Contracts/        # Books cross-module messages
│   └── RiverBooks.Books.Tests/
├── EmailSending Module/
│   ├── RiverBooks.EmailSending/          # Email outbox, SMTP sender, worker
│   └── RiverBooks.EmailSending.Contracts/
├── OrderProcessing Module/
│   ├── OrderProcessing.Contracts/        # Order messages and event
│   ├── RiverBooks.OrderProcessing/       # Checkout, orders, Redis cache
│   └── RiverBooks.OrderProcessing.Tests/
├── Reporting Module/
│   └── RiverBooks.Reporting/             # SQL reports and sales ingestion
├── Users Module/
│   ├── RiverBooks.Users/                 # Identity, addresses, cart
│   ├── RiverBooks.Users.Contracts/
│   └── RiverBooks.Users.Tests/
├── RiverBooks.SharedKernel/              # Shared event and pipeline primitives
├── RiverBooks.Web/                       # ASP.NET Core composition root
├── HttpFiles/                            # HTTP client request examples
├── BrunoFiles/                           # Bruno API collection
├── Directory.Build.props                 # Shared .NET build settings
├── global.json                           # .NET SDK selection
└── RiverBooks.slnx                       # Solution project manifest
```
