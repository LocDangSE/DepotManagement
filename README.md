# LocDang-DepotManagement

A backend service for managing a container depot: tracking containers, yard
blocks/slots, container stays, delivery orders, line operators, equipment
movements, and audit/user accounts. Built with ASP.NET Core 8 (Web API) and
Entity Framework Core (SQL Server), following a Clean Architecture layout.

## Project structure

```
LocDang-DepotManagement/
├── Domain/            # Entities, value objects, enums, domain errors/exceptions
│   └── Entities/       Audits, Containers, LineOperators, Movements, Orders, Users, Yard
├── Application/        # Interfaces consumed by the domain/infrastructure (repositories, UoW)
├── Infrastructure/     # EF Core DbContext, entity configurations, migrations, repositories
├── Controllers/        # ASP.NET Core API controllers
└── Program.cs          # App startup/composition root

CleanArchitecture.UnitTests/  # xUnit tests for domain rules and architecture conventions
```

The repository layer (`Infrastructure/Persistence/Repositories` + matching
interfaces under `Application/Interfaces`) and the Unit of Work are the
current focus of `dev`. Application/service-layer features (auth, JWT,
password hashing, business workflows) are developed separately and merged in
afterwards.

## Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- SQL Server (local instance or Docker container)

## Getting started

1. **Clone the repository**

   ```powershell
   git clone [https://github.com/TechSphereX-Edu-SE/LocDang-DepotManagement-Backend.git](https://github.com/LocDangSE/DepotManagement.git)
   cd LocDang-DepotManagement-Backend
   ```

2. **Configure the database connection**

   Update the `ConnectionStrings:DefaultConnection` value in
   `LocDang-DepotManagement/appsettings.json` (or
   `appsettings.Development.json`) to point to your SQL Server instance.

3. **Apply EF Core migrations**

   ```powershell
   dotnet tool install --global dotnet-ef   # first time only
   dotnet ef database update --project LocDang-DepotManagement
   ```

4. **Run the API**

   ```powershell
   dotnet run --project LocDang-DepotManagement
   ```

   In development mode, Swagger UI is available at `/swagger` for exploring
   the available endpoints.

5. **Run the tests**

   ```powershell
   dotnet test
   ```

## Adding a new migration

After changing an entity or its EF configuration:

```powershell
dotnet ef migrations add <MigrationName> --project LocDang-DepotManagement
dotnet ef database update --project LocDang-DepotManagement
```

## Contributing

- Branch from `dev` and keep changes scoped to a single layer/concern per PR.
- Run `dotnet build` and `dotnet test` before pushing.
