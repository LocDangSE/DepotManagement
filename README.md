# LocDang Depot Management

A personal practice project for managing container-depot operations: gate-in, yard placement, container stays, condition updates, relocation, and gate-out. This project is not affiliated with any company.

## Features

- Manage physical (`Only20`, `Only40`, `Mixed`) and virtual yard blocks.
- Validate container numbers and allocate positions by bay, row, and tier.
- Track gate-in, stays, condition/grade changes, movements, and gate-out.
- Manage Delivery Orders and check order expiry and release quantities.
- Authenticate API users with JWT and role-based authorization.

The repository contains the .NET backend and tests. An Angular frontend and initial user/LineOperator seed data were not found.

## Tech stack

| Technology | Version |
|---|---|
| .NET / ASP.NET Core | `net8.0` |
| Entity Framework Core | `8.0.10` |
| SQL Server | Not pinned |
| Swagger / Swashbuckle | `6.6.2` |

## Run locally

Requirements: .NET SDK capable of building `net8.0` and a reachable SQL Server instance.

From the repository root, configure local secrets (example uses Windows authentication):

```powershell
dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=localhost;Database=DepotManagementDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true" --project .\LocDang-DepotManagement\LocDang-DepotManagement.csproj
dotnet user-secrets set "Jwt:Issuer" "LocDang-DepotManagement" --project .\LocDang-DepotManagement\LocDang-DepotManagement.csproj
dotnet user-secrets set "Jwt:Audience" "LocDang-DepotManagement" --project .\LocDang-DepotManagement\LocDang-DepotManagement.csproj
dotnet user-secrets set "Jwt:Key" "<use-a-secure-local-signing-key>" --project .\LocDang-DepotManagement\LocDang-DepotManagement.csproj
dotnet ef database update --project .\LocDang-DepotManagement\LocDang-DepotManagement.csproj --startup-project .\LocDang-DepotManagement\LocDang-DepotManagement.csproj
dotnet run --project .\LocDang-DepotManagement\LocDang-DepotManagement.csproj --launch-profile http
```

Swagger UI: [http://localhost:5285/swagger](http://localhost:5285/swagger) (Development profile). Use EF CLI `8.0.10` with the EF Core 8 project.

Run backend tests:

```powershell
dotnet test .\CleanArchitecture.UnitTests\CleanArchitecture.UnitTests.csproj
```

The four SQL Server concurrency tests are skipped unless `DEPOT_TEST_SQLSERVER` is set. Run them against a dedicated test SQL Server; they create and drop temporary databases:

```powershell
$env:DEPOT_TEST_SQLSERVER = "Server=localhost;Database=master;Trusted_Connection=True;TrustServerCertificate=True"
dotnet test .\CleanArchitecture.UnitTests\CleanArchitecture.UnitTests.csproj --filter FullyQualifiedName~SqlServerConcurrencyTests
```

## Documentation

- [API testing guide](docs/API-TEST-GUIDE.md): request examples, end-to-end container workflow, SQL checks, and safe test-data cleanup.
- Business-rule source BR-10-07 was not found in the repository. Mixed-block placement behavior is therefore based on the current implementation and has not been verified against that document.

## Project structure

- `LocDang-DepotManagement/` — layered backend API, application services, domain rules, and EF Core persistence.
- `CleanArchitecture.UnitTests/` — unit and SQL Server concurrency tests.
