# RetailPOS

**Retail Point-of-Sale & Inventory Management System**

RetailPOS is a full-stack retail management application designed for convenience stores and small retail businesses. It brings cashier operations, inventory control, store administration and reporting into a single system, with a Windows on-premises deployment model as its target.

**Status:** Active development · Portfolio project · Production deployment not yet verified.

## Core capabilities

| Module | Current implementation |
| --- | --- |
| Product catalog | Product management, categories, store-specific pricing, barcode lookup and internal barcode generation |
| Point of sale | Checkout, sales history, request-based checkout recovery, void and refund APIs |
| Inventory | Goods receipts, stock movements, adjustments, stocktake counts and approval, inventory alerts |
| Suppliers | Supplier listing, creation and updates |
| Cashier operations | Register management, opening and closing shifts, shift reconciliation |
| Reporting | Revenue summaries and breakdowns |
| Administration | User management, JWT authentication, store-scoped authorization and audit logs |

Angular includes dedicated screens for login, dashboard, POS, products, registers, sales history, shifts, reports, users and audit logs. Some inventory and supplier capabilities are exposed through backend APIs; the table does not imply complete UI or hardware integration.

## Technology stack

| Area | Technology |
| --- | --- |
| Frontend | Angular 21.2, TypeScript, SCSS |
| Backend | C#, ASP.NET Core Web API, .NET 10 |
| Persistence | Entity Framework Core 10, Microsoft SQL Server |
| Security | JWT Bearer, ASP.NET Core Identity password hashing, store-scoped authorization policies |
| API documentation | OpenAPI, Swagger UI (development) |
| Testing | xUnit, EF Core SQLite |
| Version control | Git, GitHub |

## Architecture

```mermaid
flowchart TD
    UI[Angular frontend] --> API[ASP.NET Core Web API]
    API --> APP[Application contracts and DTOs]
    API --> INF[Infrastructure service implementations]
    INF --> APP
    APP --> DOM[Domain entities]
    INF --> DOM
    INF --> EF[EF Core persistence]
    EF --> DB[(SQL Server)]
```

| Directory | Responsibility |
| --- | --- |
| [retailpos-web](retailpos-web) | Angular frontend and feature screens |
| [RetailPOS.Api](RetailPOS.Api) | HTTP endpoints, authentication, authorization and application startup |
| [RetailPOS.Application](RetailPOS.Application) | Application interfaces and DTOs |
| [RetailPOS.Domain](RetailPOS.Domain) | Domain entities and business models |
| [RetailPOS.Infrastructure](RetailPOS.Infrastructure) | Service implementations, EF Core configurations, migrations and development seeding |
| [RetailPOS.Tests](RetailPOS.Tests) | Automated backend test cases |

The project uses a database-led design process followed by EF Core entity mapping and migrations. The relational model covers stores, registers, users, roles, products, barcodes, prices, stock balances, movements, stocktakes, suppliers, sales, payments and cashier shifts.

## Engineering highlights

- Store-scoped authorization policies separate read, management and administrative access.
- Checkout request identifiers support idempotent recovery and help prevent duplicate inventory deductions.
- Sales and inventory workflows use relational constraints and transaction-aware persistence.
- Void and refund workflows include authorization, stock restoration and audit logging.
- Development data and initial administrator seeding are restricted to the Development environment.
- SQL Server retry configuration and dedicated index migrations support database reliability and query performance.

## Getting started (local development)

### Prerequisites

- .NET 10 SDK
- Node.js and npm compatible with Angular 21
- Microsoft SQL Server with a local development database
- EF Core 10 CLI tools (`dotnet ef`)
- Git

Clone the repository:

```powershell
git clone https://github.com/ntc244/RetailPOS.git
cd RetailPOS
dotnet restore RetailPOS.slnx
```

Repository access is required while it remains private.

### 1. Configure the backend

For a fresh clone, copy [the example configuration](RetailPOS.Api/appsettings.example.json) and set the SQL Server instance and database name for your development environment. Do not overwrite an existing local configuration.

```powershell
if (-not (Test-Path "RetailPOS.Api/appsettings.json")) {
    Copy-Item "RetailPOS.Api/appsettings.example.json" "RetailPOS.Api/appsettings.json"
}
```

The required connection string key is `ConnectionStrings:RetailPosConnection`. The example uses Windows authentication and development-only certificate settings.

Configure JWT with .NET User Secrets. Generate a unique random Base64 signing key containing at least 32 bytes; never use a shared or committed key.

```powershell
$bytes = New-Object byte[] 32
$rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
$key = [Convert]::ToBase64String($bytes)

dotnet user-secrets set "Jwt:Issuer" "RetailPOS" --project RetailPOS.Api
dotnet user-secrets set "Jwt:Audience" "RetailPOS" --project RetailPOS.Api
dotnet user-secrets set "Jwt:SigningKey" $key --project RetailPOS.Api
Remove-Variable key, bytes
```

For an optional development administrator, configure `BootstrapAdmin:UserName` and `BootstrapAdmin:Password` in User Secrets. Use a unique password of at least 12 characters. The application does not create the initial administrator unless both values are provided.

User Secrets are for local development, not a production secret store.

### 2. Initialize the database and run the API

Set the Development environment and apply migrations to a dedicated local database. Verify the connection string before running any migration.

```powershell
$env:ASPNETCORE_ENVIRONMENT = "Development"
dotnet ef database update --project RetailPOS.Infrastructure --startup-project RetailPOS.Api
dotnet run --project RetailPOS.Api --launch-profile https
```

If needed, trust the ASP.NET Core local HTTPS development certificate with `dotnet dev-certs https --trust`.

- API: https://localhost:7097
- Swagger UI: https://localhost:7097/swagger

### 3. Run the frontend

In another terminal, from the repository root:

```powershell
cd retailpos-web
npm ci
npm start
```

Open http://localhost:4200. The API base URL is defined in [api.config.ts](retailpos-web/src/app/core/api.config.ts) and defaults to `https://localhost:7097`. The backend development CORS policy permits `http://localhost:4200`.

## Testing

The backend includes xUnit test cases for checkout totals and stock deduction, insufficient-stock rejection, duplicate checkout requests, void/refund authorization and restocking, token revocation and inventory adjustment rules.

```powershell
dotnet test RetailPOS.Tests/RetailPOS.Tests.csproj
```

Frontend build and test commands (from `retailpos-web`):

```powershell
npm run build
npm test
```

These are repository-provided test and build commands, not a claim of a fresh passing run or full test coverage.

## Deployment strategy and roadmap

The target deployment is a local Windows POS workstation running the Angular frontend, ASP.NET Core API and SQL Server without a mandatory cloud service for core operations.

Remaining work includes end-to-end acceptance testing, verification of barcode scanner and printer integration, payment hardware integration where required, backup and restore procedures, production configuration and deployment validation. Multi-register LAN deployment is a future extension.

Production must use explicit allowed hosts, a trusted database certificate and secure external configuration. The example configuration is intended for development only.

## Author

Developed by [ntc244](https://github.com/ntc244).
