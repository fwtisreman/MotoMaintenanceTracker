# MotoMaintenanceTracker

MotoMaintenanceTracker is an ASP.NET Core MVC application for motorcycle owners. It brings the garage, service history and upcoming maintenance into one place. The project began in SoftUni's ASP.NET Fundamentals course and was extended for ASP.NET Advanced.

## Features

| Area | What you can do |
| --- | --- |
| Motorcycle garage | Add and edit motorcycles, record mileage in kilometres and search the active garage by make or model. Mileage updates cannot lower the recorded reading. Archiving a motorcycle preserves its service history. |
| Service history | Log completed work with a service type, date, mileage, cost, optional notes and optional category. Search by service type or notes and filter by motorcycle, category and date range. |
| Maintenance | Plan work by due date, target mileage or both. Track completion and filter by motorcycle, completion and due-date status. |
| Reminders | Select **Check for reminders** to generate in-app reminders for open tasks due in seven days, tomorrow or today. Each task generates one reminder per stage for its current due date. Filter messages by read status, mark them as read, dismiss them or delete them. |
| Accounts | Register, sign in and sign out through ASP.NET Core Identity. Each rider sees their own records. |
| Administration | Open `/Admin` as an Administrator to see account, active motorcycle, service record and open task totals. Search, add and rename service categories, and delete categories that are unused. |

The five lists show up to ten results per page and retain filters when changing pages. The shared Bootstrap layout uses a dark workshop theme, collapsible navigation, visible keyboard focus and labelled table rows on narrow screens. Missing pages or records return a custom HTTP 404. Outside Development, unexpected errors return a custom HTTP 500 with a request reference.

## Architecture and data

The application targets **.NET 10** and uses C#, ASP.NET Core MVC, Razor, ASP.NET Core Identity, EF Core 10 and SQL Server. Bootstrap and jQuery Validation support the server-rendered UI. The web project is at the repository root, and the xUnit project is under [tests](tests/MotoMaintenanceTracker.Tests).

- [Controllers](Controllers) handle HTTP requests, bind inputs, display validation errors and return views or redirects. The [Admin Area](Areas/Admin) has its own controllers and views. Razor pages share a layout and use partials for pagination and validation scripts.
- [Services](Services) use built-in scoped dependency injection. `MotorcycleService`, `ServiceRecordService`, `MaintenanceTaskService` and `MessageService` handle rider workflows. `ReminderService` saves each stage claim and its message in one transaction. `AdminDashboardService`, `ServiceCategoryService` and `AdministratorBootstrap` handle administration.
- [ApplicationDbContext](Data/ApplicationDbContext.cs) maps Identity and the five domain entities. An account owns motorcycles, maintenance tasks and messages. A service record belongs to a motorcycle and inherits its owner. It can also reference a shared service category. A task may reference a motorcycle, and a reminder message may reference a task.

### Validation and security

Razor forms use data annotations and unobtrusive client validation. Server-side checks enforce ownership and rules such as nondecreasing mileage, valid service dates, allowable costs and maintenance targets. SQL Server enforces foreign keys, column limits and cost precision. Category names are case-insensitively unique and have a nonblank check. Referenced categories are protected from deletion.

Identity assigns new accounts the `User` role and requires `Administrator` for the Admin Area. Owner-scoped queries enforce record access using the signed-in account. MVC validates antiforgery tokens on state-changing form requests. Form inputs are limited to editable fields, Razor encodes displayed text, and EF Core parameterizes user filters. Authentication cookies require HTTPS.

The [tracked migrations](Migrations) seed the `User` and `Administrator` roles and five reference categories: Engine and fluids, Brakes, Tyres and wheels, Drivetrain, and Electrical. Register an account to create rider data. Administrator access is provisioned separately.

## Run locally

You need Git, the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), and a SQL Server instance. The PowerShell example uses SQL Server Express LocalDB on Windows with integrated authentication. For another SQL Server instance, use its connection string and a separate development database. The account applying migrations needs permission to create or update that database.

### 1. Clone and restore

```powershell
git clone -c core.longpaths=true https://github.com/fwtisreman/MotoMaintenanceTracker.git
cd MotoMaintenanceTracker
dotnet restore .\MotoMaintenanceTracker.csproj
dotnet tool install --global dotnet-ef --version 10.0.13
dotnet ef --version
```

Use a short checkout path on Windows. The clone option enables long paths for this Git checkout. Run the remaining commands from the directory containing `MotoMaintenanceTracker.csproj`. If `dotnet-ef` is already installed, use version 10.0.13 to match the project's EF Core packages.

### 2. Configure a separate database

```powershell
$devConnection = 'Server=(localdb)\MSSQLLocalDB;Database=MotoMaintenanceTracker_Advanced_Dev;Trusted_Connection=True;TrustServerCertificate=True'
dotnet user-secrets set 'ConnectionStrings:DefaultConnection' $devConnection --project .\MotoMaintenanceTracker.csproj
dotnet ef dbcontext info -- --environment Development
```

The project already has a User Secrets ID. The app requires an explicit `ConnectionStrings:DefaultConnection`. An existing `ConnectionStrings__DefaultConnection` environment variable overrides User Secrets. Check the server and database shown by EF before continuing. Use the separate `MotoMaintenanceTracker_Advanced_Dev` database for this setup.

### 3. Apply migrations and launch

```powershell
dotnet ef database update -- --environment Development
dotnet dev-certs https --trust
dotnet run --launch-profile https
```

Open the HTTPS address shown in the console, normally `https://localhost:7278`. Register, add a motorcycle and try creating a service record or a maintenance task. The HTTPS launch profile uses Development configuration and loads User Secrets.

### 4. Provision the first Administrator

Register the intended operator normally. Verify their identity and obtain the exact `AspNetUsers.Id` through trusted access to the configured database. The provisioning command requires an explicit environment variable even when User Secrets are configured. If you opened a new shell, set `$devConnection` there first using the same verified target as in step 2.

```powershell
$identityUserId = Read-Host 'Enter the verified AspNetUsers.Id'
$env:ConnectionStrings__DefaultConnection = $devConnection
try {
    dotnet run --no-launch-profile -- --provision-first-admin $identityUserId
    if ($LASTEXITCODE -ne 0) { throw 'Administrator provisioning failed.' }
}
finally {
    Remove-Item Env:\ConnectionStrings__DefaultConnection
}
```

Use a shell without an existing connection override. The command exits without starting the web server. It accepts a registered `User`, succeeds on repeat for the same Administrator and refuses another account once an Administrator exists. Sign out and back in to refresh the role, then open **Admin**.

## Tests and service coverage

```powershell
dotnet build .\MotoMaintenanceTracker.csproj -c Release
dotnet test .\tests\MotoMaintenanceTracker.Tests\MotoMaintenanceTracker.Tests.csproj -c Release
dotnet test .\tests\MotoMaintenanceTracker.Tests\MotoMaintenanceTracker.Tests.csproj -c Release --collect 'Code Coverage;Format=Cobertura' --results-directory obj/Coverage
```

Session 07 recorded a clean Release build with zero warnings and errors and **48 passing tests**. The suite includes xUnit validation tests, direct service tests and MVC integration tests. Database-backed test cases use isolated SQLite. The earlier Session 07 Cobertura report measured **93.3% service line coverage (347/372)** and **93.7% service branch coverage (133/142)**. A later fresh collection was blocked. The report covers the same service source present at `a223b35`.

To reproduce the service totals, open the `*.cobertura.xml` generated under `obj/Coverage`. Use the application's `Services/` entries, count each executable source file and line pair once, and sum covered and total branch outcomes from the entries' condition coverage. Live SQL Server workflow acceptance remains pending.

## Screenshots

These screenshots come from the Session 06 Chrome run with an isolated test host and sample data.

![Desktop homepage at 1440 pixels](docs/screenshots/home-desktop.png)

[Mobile homepage at 390 pixels](docs/screenshots/home-mobile.png) · [Service history at 768 pixels](docs/screenshots/service-history-tablet.png)

![Administrator dashboard at 1440 pixels](docs/screenshots/admin-dashboard.png)

## AI assistance

Claude was used during development for guidance, explanations, debugging, code review and help with the homepage styling.
