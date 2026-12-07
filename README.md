# MotoMaintenanceTracker

MotoMaintenanceTracker is an ASP.NET Core MVC application for motorcycle owners. It brings the garage, service history and upcoming maintenance into one place. The project began in SoftUni's ASP.NET Fundamentals course and was extended for ASP.NET Advanced.

## Quick start

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) and SQL Server Express LocalDB, which is installed with Visual Studio's ASP.NET workload.

1. Clone the repository and open `MotoMaintenanceTracker.sln` in Visual Studio or Rider.
2. Select the `https` launch profile and run the app.
3. Sign in with one of the demo accounts:

| Account | Email | Password | Roles |
| --- | --- | --- | --- |
| Administrator | `admin@mototracker.local` | `Demo123!` | Administrator, User |
| Rider | `rider@mototracker.local` | `Demo123!` | User |

The first run creates the `MotoMaintenanceTracker_Advanced_Dev` database and fills it with sample data. The rider account has the sample garage, and the administrator account opens `/Admin`. These are demo credentials for local development only.

## Features

| Area | What you can do |
| --- | --- |
| Motorcycle garage | Add and edit motorcycles, record mileage in kilometres and search the active garage by make or model. Mileage updates cannot lower the recorded reading. Archiving a motorcycle preserves its service history. |
| Service history | Log completed work with a service type, date, mileage, cost, optional notes and optional category. Search by service type or notes and filter by motorcycle, category and date range. |
| Maintenance | Plan work by due date, target mileage or both. Track completion and filter by motorcycle, completion and due-date status. |
| Reminders | Select **Check for reminders** to generate in-app reminders for open tasks due in seven days, tomorrow or today. Each task generates one reminder per stage for its current due date. Filter messages by read status, mark them as read, dismiss them or delete them. |
| Accounts | Register, sign in and sign out through ASP.NET Core Identity. Each rider sees their own records. |
| Administration | Open `/Admin` as an Administrator to see account, active motorcycle, service record and open task totals. Search, add and rename service categories, and delete categories that are unused. |

Across the application:

- The five lists show up to ten results per page and keep filters when changing pages.
- The Bootstrap layout has a dark workshop theme, collapsible navigation, visible keyboard focus and labelled table rows on narrow screens.
- Missing pages or records return a custom HTTP 404.
- Rejected requests return a custom HTTP 400.
- Outside Development, unexpected errors return a custom HTTP 500 with a request reference.

## Architecture and data

The application targets **.NET 10** and uses C#, ASP.NET Core MVC, Razor, ASP.NET Core Identity, EF Core 10 and SQL Server. Bootstrap and jQuery Validation support the server-rendered UI. Open [MotoMaintenanceTracker.sln](MotoMaintenanceTracker.sln) in Visual Studio or Rider to load the web project and the xUnit project under [tests](tests/MotoMaintenanceTracker.Tests).

The code is organised in layers:

| Layer | Folder | Responsibility |
| --- | --- | --- |
| Presentation | [Controllers](Controllers), [Views](Views), [Areas/Admin](Areas/Admin), [ViewModels](ViewModels) | Handle HTTP requests, bind and validate input, render Razor views. Controllers depend only on service interfaces. |
| Business logic | [Services](Services) | Ownership checks, mileage and date rules, filtering, paging and reminders. Each service implements an interface from [Services/Contracts](Services/Contracts). |
| Data | [Data](Data), [Models](Models), [Migrations](Migrations) | EF Core `ApplicationDbContext`, entity models, migrations and the demo data seeder. |

- **Services.** `IMotorcycleService`, `IServiceRecordService`, `IMaintenanceTaskService` and `IMessageService` handle rider workflows. `IReminderService` saves each reminder stage and its message in one transaction. `IAdminDashboardService` and `IServiceCategoryService` handle administration. All are registered with the built-in dependency injection container as scoped services.
- **Entities.** Every domain entity inherits the abstract `BaseEntity` (the `Id` key). `Motorcycle`, `MaintenanceTask` and `Message` inherit `OwnedEntity`, which adds the owning account. `ApplicationDbContext.OwnedBy<TEntity>()` filters any owned entity by account, so owner scoping is written once.
- **Relationships.** An account owns motorcycles, maintenance tasks and messages. A service record belongs to a motorcycle and inherits its owner. It can also reference a shared service category. Each task is planned for one of the rider's motorcycles, and a reminder message may reference a task.

### Design decisions

- **Archive motorcycles instead of deleting them.** A sold or retired motorcycle is marked `IsDeleted` and hidden from the garage, but its service history stays. Deleting it would erase records the owner may still need, for example when selling.
- **Scope every query to the owner.** Rider data is always read through `OwnedBy<TEntity>()` and the related `…For(userId)` methods. A record that belongs to someone else behaves as if it does not exist and returns 404, so changing an id in the URL reveals nothing.
- **Keep controllers thin.** Controllers only bind input, call a service interface and choose a view. Business rules sit in services, which makes them testable without HTTP and keeps controllers easy to read.
- **Protect the mileage reading.** An update that would lower the recorded mileage is rejected. `Mileage` and `IsDeleted` are also concurrency tokens, so if another request changes either one while a save is in progress, that save reports a conflict instead of overwriting it.
- **Generate reminders on request, once per stage.** Reminders are created when the rider selects **Check for reminders**, without a background job. Each task records which stages (7 days, 1 day, due date) were already sent, and the flag and its message are saved in one transaction, so a reminder is never lost or sent twice.
- **Shared categories, managed by administrators.** Service categories are reference data shared by all riders. Only administrators can change them, and a category in use cannot be deleted.

### Validation and security

Validation happens at three levels:

- **Browser:** Razor forms use data annotations and unobtrusive client validation.
- **Server:** services enforce ownership and rules such as nondecreasing mileage, valid service dates, allowable costs and maintenance targets.
- **Database:** SQL Server enforces foreign keys, column limits and cost precision. Category names are case-insensitively unique and cannot be blank, and a category in use cannot be deleted.

Security measures:

- Identity gives new accounts the `User` role, and the Admin Area requires `Administrator`.
- Owner-scoped queries limit each rider to their own records.
- MVC validates antiforgery tokens on state-changing form requests.
- `[Bind]` limits form input to editable fields.
- Razor encodes displayed text, and EF Core parameterizes user filters.
- Authentication cookies require HTTPS.

### Seeding

The [migrations](Migrations) seed:

- the `User` and `Administrator` roles
- five service categories: Engine and fluids, Brakes, Tyres and wheels, Drivetrain, and Electrical

In Development, the app also does this on startup:

- applies pending migrations to the configured SQL Server database
- runs [DemoDataSeeder](Data/Seeding/DemoDataSeeder.cs), which creates the two [demo accounts](#quick-start)
- gives the rider three motorcycles, seven service records, five maintenance tasks and a welcome message

Some tasks are due within a week, so **Check for reminders** produces reminders straight away. The seeder only adds data that is missing, so restarting the app does not duplicate it.

Both startup steps are controlled by `DemoData:SeedOnStartup` in [appsettings.Development.json](appsettings.Development.json). Setting it to `false` skips the automatic migrations as well as the demo data, so apply migrations yourself with `dotnet ef database update`.

## Other ways to run

For Visual Studio or Rider, see [Quick start](#quick-start).

### Command line

```powershell
git clone -c core.longpaths=true https://github.com/fwtisreman/MotoMaintenanceTracker.git
cd MotoMaintenanceTracker
dotnet dev-certs https --trust
dotnet run --launch-profile https
```

Open the HTTPS address shown in the console, normally `https://localhost:7278`.

### Using another SQL Server instance

The Development connection string is in [appsettings.Development.json](appsettings.Development.json). To use another server without editing that file, set the connection string in User Secrets, which take priority:

```powershell
dotnet user-secrets set 'ConnectionStrings:DefaultConnection' '<your connection string>' --project .\MotoMaintenanceTracker.csproj
```

Outside Development there is no default connection string. Set `ConnectionStrings:DefaultConnection` explicitly and apply migrations with `dotnet ef database update`.

### Provisioning an Administrator outside Development

Demo data is not seeded in other environments. To give an existing registered `User` the Administrator role there, run the app with the provisioning command and the account's `AspNetUsers.Id`:

```powershell
$env:ConnectionStrings__DefaultConnection = Read-Host 'Target connection string'
$identityUserId = Read-Host 'AspNetUsers.Id of the account'
try {
    dotnet run --no-launch-profile -- --provision-first-admin $identityUserId
}
finally {
    Remove-Item Env:\ConnectionStrings__DefaultConnection
}
```

The command exits without starting the web server. It refuses another account once an Administrator exists.

## Tests and service coverage

```powershell
dotnet test .\MotoMaintenanceTracker.sln -c Release
dotnet test .\MotoMaintenanceTracker.sln -c Release --collect 'Code Coverage;Format=Cobertura' --results-directory obj/Coverage
```

The suite has **53 xUnit tests**. It covers model validation, each service directly, the demo data seeder, and MVC integration tests that exercise controllers, authorization, antiforgery and error pages. Database tests run against isolated in-memory SQLite databases.

Line coverage of the `Services` folder is **93.3% (347 of 372 lines)**, above the required 65%.

### Checking the custom error pages

Open any address that does not exist, such as `/no-such-page`, to see the custom 404 page.

A rejected request, such as a form post without a valid antiforgery token, shows the custom 400 page.

The custom 500 page is shown outside Development. In Development, ASP.NET Core shows its developer exception page instead, so errors can be diagnosed. The error page tests run the app in the Production environment and check that an unexpected exception returns the custom 500 page without exposing exception details:

```powershell
dotnet test .\MotoMaintenanceTracker.sln -c Release --filter FullyQualifiedName~ErrorPageTests
```

## Screenshots

Screenshots of the app with sample data.

![Desktop homepage at 1440 pixels](docs/screenshots/home-desktop.png)

[Mobile homepage at 390 pixels](docs/screenshots/home-mobile.png) · [Service history at 768 pixels](docs/screenshots/service-history-tablet.png)

![Administrator dashboard at 1440 pixels](docs/screenshots/admin-dashboard.png)

## Development history

I developed and tested the changes locally and pushed them to GitHub in batches. Before each push, I split the completed work into separate commits by feature, such as sign-in and ownership, tests, service categories, reminders and administrator setup. Because of this, commits within a batch have timestamps only seconds or minutes apart. They show when each batch was committed, not how long each feature took to build. Each commit is still a single, working feature, and the batches are spread over eight days between October and December.

## AI assistance

Claude was used during development for guidance, explanations, debugging, code review and help with the homepage styling.
