# RetailPOS

**Retail Point-of-Sale and Inventory Management System**

RetailPOS is a full-stack retail management system designed
for convenience stores and small-to-medium retail businesses.

The project follows a database-first design approach and
a layered architecture, with a focus on maintainability,
data integrity, scalability, and real-world retail operations.

## Project Status

Currently under active development.

## Technology Stack

| Category | Technology |
| --- | --- |
| Frontend | Angular 21, TypeScript |
| Backend | C#, ASP.NET Core Web API |
| ORM | Entity Framework Core |
| Database | Microsoft SQL Server |
| Authentication | JWT Bearer |
| API | RESTful API |
| Version Control | Git and GitHub |
| Deployment Target | Windows On-Premises |

## Implemented Features

- Store and register database modeling
- Product and barcode data modeling
- Inventory balance management
- Stock movement tracking
- Inventory receipt processing
- Store-specific inventory management
- Internal barcode generation API
- JWT-based API authentication
- Angular inventory receipt interface
- Local draft persistence

## Planned Features

- Barcode scanning and label printing
- Point-of-sale checkout
- Payment processing
- Receipt printing
- Returns and refunds
- Sales reporting and analytics
- Role-based access control
- Multi-register support
- Database backup and recovery
- Production deployment

## System Architecture

```mermaid
flowchart TD
    A[Angular 21 Frontend] --> B[ASP.NET Core Web API]
    B --> C[Application Layer]
    C --> D[Domain Layer]
    C --> E[Infrastructure Layer]
    E --> D
    E --> F[(SQL Server)]
```

## Repository Structure

| Directory | Responsibility |
| --- | --- |
| retailpos-web | Angular frontend application |
| RetailPOS.Api | REST API and authentication |
| RetailPOS.Application | Application services and business workflows |
| RetailPOS.Domain | Domain entities and business models |
| RetailPOS.Infrastructure | EF Core and database infrastructure |
| RetailPOS.Tests | Test project |

## Database Design

The database is designed around relational retail entities,
including stores, registers, products, product barcodes,
inventory balances, stock movements, sales, and sale items.

The design emphasizes foreign key relationships, unique
constraints, transactional consistency, and inventory tracking.

## Deployment Strategy

RetailPOS targets an on-premises deployment model.

The frontend, backend API, and SQL Server database are
intended to run locally on a Windows POS workstation,
without requiring a cloud server for core operations.

Future extensions may support multiple registers and
local network connectivity.

## Getting Started

### Prerequisites

- .NET SDK compatible with the project
- Node.js compatible with Angular 21
- Microsoft SQL Server
- Angular CLI
- Git

### Backend Configuration

Copy RetailPOS.Api/appsettings.example.json to
RetailPOS.Api/appsettings.json.

Configure the RetailPosConnection connection string
for your local SQL Server instance.

Review the authentication configuration and database
migrations before starting the API.

```bash
dotnet restore
dotnet build
dotnet run --project RetailPOS.Api
```

### Frontend

```bash
cd retailpos-web
npm ci
npm start
```

Configure the frontend API endpoint according to
your local backend environment.

## Security

Local configuration files, credentials, database backups,
and generated build artifacts are excluded from version control.

Never commit production credentials or authentication secrets.

## Development Objectives

- Apply layered software architecture
- Design maintainable relational databases
- Build RESTful APIs
- Implement full-stack business workflows
- Develop a practical retail management solution

## Author

Developed by ntc244.

GitHub: https://github.com/ntc244

## Disclaimer

This project is under active development.
Production readiness and end-to-end deployment
have not yet been established.
