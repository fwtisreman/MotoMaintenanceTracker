# Motorcycle Maintenance Tracker

## Overview

Motorcycle Maintenance Tracker is an ASP.NET Core MVC web application for motorcycle owners. It lets users register their motorcycles, record completed services, plan upcoming maintenance tasks and receive reminders when a task is about to be due.

The project began in the SoftUni ASP.NET Fundamentals course and is being extended for ASP.NET Advanced.

## Features

- Home page: an overview with quick access to every section of the application.
- Motorcycles: create, view, edit and delete motorcycles. Deleting is a soft delete: the record stays in the database but is hidden from the application.
- Service records: create, view, edit and delete services (type, date, mileage, cost, notes). Each record belongs to a motorcycle and can have a category.
- Maintenance tasks: create, view, edit and delete planned tasks with an optional due date and due mileage.
- Messages: select **Check for reminders** to generate reminders for tasks due in seven days, tomorrow or today. Mark reminders as read, filter by read status, dismiss them or delete them.
- Administration opens at `/Admin` for the Administrator role. The dashboard shows application totals and links to service category management.
- Search and pagination: find motorcycles and categories by name, filter service records and maintenance tasks, and browse matching results in pages of ten.
- Validation: server-side and client-side validation on all forms.
- Responsive design: a dark workshop theme with shared Bootstrap navigation, a keyboard skip link and narrow-screen tables with visible field labels.
- Error pages: missing routes and records return HTTP 404. Unexpected errors in Production return HTTP 500 with a request reference.

## Technologies

- C# and .NET 10
- ASP.NET Core MVC (Razor views)
- Entity Framework Core with SQL Server (LocalDB)
- Bootstrap 5
- jQuery Validation (client-side validation)
- Git and GitHub

## Entity models

- Motorcycle: brand, model, year, mileage and a flag that marks it as deleted. One motorcycle has many service records.
- ServiceRecord: service type, date, mileage, cost and notes. Belongs to one motorcycle.
- ServiceCategory: a named reference category with a unique, case-insensitive name. A record can keep its original service type with or without a category. Categories in use are protected from deletion.
- MaintenanceTask: title, description, due date, due mileage, completion status and reminder flags. Linked to a motorcycle.
- Message: a reminder with a title, content, type and read/dismissed state. Linked to a maintenance task.

## Architecture

- MVC: controllers bind form view models and return Razor views or redirects. Scoped services enforce business rules and query EF Core through `ApplicationDbContext`.
- Ownership: Identity assigns new accounts the `User` role. Motorcycles, tasks and messages are filtered by owner, and service records inherit ownership through their motorcycle. Legacy records without an owner stay outside rider workflows. The Admin Area requires `Administrator`.
- Services: `MotorcycleService`, `ServiceRecordService`, `MaintenanceTaskService` and `MessageService` handle rider workflows. `ReminderService` claims each due stage and saves its message in the same transaction. `AdminDashboardService` and `ServiceCategoryService` support the Admin Area, and `AdministratorBootstrap` handles first-admin setup.
- Layout, partial views and sections: every page uses the shared layout (Views/Shared/_Layout.cshtml). Forms add their validation scripts through a Scripts section and the _ValidationScriptsPartial partial view.

## Prerequisites

- .NET 10 SDK (https://dotnet.microsoft.com/download)
- SQL Server LocalDB (installed with Visual Studio, or with SQL Server Express)
- The EF Core command-line tool, installed with this command:

    dotnet tool install --global dotnet-ef

If it is already installed, skip this step.

## Setup

### 1. Clone the repository

    git clone https://github.com/fwtisreman/MotoMaintenanceTracker.git
    cd MotoMaintenanceTracker

Run the following commands from the directory containing `MotoMaintenanceTracker.csproj`. In Visual Studio, open that project and select the HTTPS launch profile.

### 2. Restore the packages

    dotnet restore

### 3. Check the connection string

The connection string is in appsettings.json, in the section ConnectionStrings, under the name DefaultConnection:

    Server=(localdb)\MSSQLLocalDB;Database=MotoMaintenanceTrackerDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True

It uses Windows authentication on LocalDB, so no username, password or environment variable is needed.

If you use a different SQL Server instance, change the Server part of the connection string, or override the setting with an environment variable (PowerShell):

    $env:ConnectionStrings__DefaultConnection = "Server=YOUR_SERVER;Database=MotoMaintenanceTrackerDb;Trusted_Connection=True;TrustServerCertificate=True"

### 4. Create the database

The tracked migrations include `20261204014108_AddIdentityOwnershipAndServiceCategories`, which adds Identity, ownership and five seeded service categories. Verify the configured target before applying the tracked migrations.

    dotnet ef database update

This applies the existing migrations and creates the database. In Visual Studio you can run Update-Database in the Package Manager Console instead.

### 5. Run the application

    dotnet run --launch-profile https

After the Advanced migration has been applied, open the HTTPS address shown in the terminal. Register and sign in, add a motorcycle, then add service records and maintenance tasks for it.

### Seed data

The tracked migrations seed the `User` and `Administrator` roles and five service categories: Engine and fluids, Brakes, Tyres and wheels, Drivetrain, and Electrical. To try the rider workflows, register an account and add a motorcycle, a service record and a maintenance task.

## Validation

Form view models use data annotations such as `Required`, `StringLength` and `Range`. Services enforce rules that depend on the current record or database state:

- Service dates cannot be in the future.
- Maintenance due dates cannot be in the past.
- A due mileage cannot be lower than the motorcycle's current mileage.
- A service record or task must belong to an existing motorcycle that has not been deleted.
- A selected service category must exist. The database also enforces that relationship, category name uniqueness and a nonblank category name.

Client-side validation uses jQuery Validation and the unobtrusive validation scripts, so most errors appear before the form is submitted. Forms also use the anti-forgery token, and controllers accept only the expected fields from each form.

## Project structure

    MotoMaintenanceTracker/
    |-- Controllers/     Account, Home, Motorcycles, ServiceRecords, MaintenanceTasks, Messages
    |-- Areas/Admin/     Dashboard and service category management
    |-- Data/            ApplicationDbContext
    |-- Migrations/      EF Core migrations
    |-- Models/          Entity models
    |-- Services/        Business rules, ownership-scoped queries and paging
    |-- ViewModels/      Form and view data
    |-- Views/           Razor views, shared layout and partial views
    |-- wwwroot/         CSS, JavaScript, images and libraries
    |-- tests/           MVC integration tests and direct service tests
    |-- appsettings.json
    |-- Program.cs
    |-- MotoMaintenanceTracker.csproj

## Configuration and security

- No secrets are stored in the repository.
- The default configuration needs no credentials, because it uses Windows authentication on LocalDB.
- For other environments, set the connection string through an environment variable or user secrets instead of committing it.

### Provision the first administrator

1. Apply the approved Advanced migration to the intended database. The migration will seed the `User` and `Administrator` roles with stable identifiers and no account assignments.
2. Register the intended operator normally. Verify their identity out of band and confirm the exact `AspNetUsers.Id` of that account through trusted database access.
3. From a restricted operator shell, set `ConnectionStrings__DefaultConnection` to the verified database using secure local configuration. Run the command from the project directory.

   ```powershell
   dotnet run --no-launch-profile -- --provision-first-admin <identity-user-id>
   ```

4. Confirm the command succeeded, then sign out and sign back in to receive the new role. Open **Admin** in the shared navigation. Clear the shell's connection-string override when finished.

The command runs without starting the web server. It requires an existing User account, succeeds on repeat for the same administrator and refuses a different account after the first administrator has been assigned.

## Tests and coverage

Run the Release build and the SQLite-backed tests from the project directory.

```powershell
dotnet build .\MotoMaintenanceTracker.csproj -c Release
dotnet test .\tests\MotoMaintenanceTracker.Tests\MotoMaintenanceTracker.Tests.csproj -c Release --collect 'Code Coverage;Format=Cobertura' --results-directory obj/Coverage
```

The Session 06 Release build passed with zero warnings and errors, and all 40 tests passed. Microsoft Code Coverage measured 345 of 370 executable lines (93.2%) and 131 of 140 branch outcomes (93.6%) in the application `Services/` directory. Aggregate the Cobertura entries by service source file and line number to reproduce those totals.

Chrome checks covered rider and Administrator workflows at 390, 768 and 1440 pixels using an isolated SQLite test host. Runtime acceptance against the SQL Server database is pending.

## AI assistance

An AI assistant (Claude) was used during development for guidance, explanations, debugging, code review and help with the home page styling.
