# Repair Track — Study Guide

This guide explains the Repair Track project from top to bottom. It assumes you can read a little C# but have never built a full WinForms + EF Core + PostgreSQL app. Every technical word is explained the first time it appears, and the code snippets are copied from your real files.

The guide is written in the same order a beginner should learn the app: what it is, where everything lives, how it starts, how it talks to the database, what the data looks like, and then each layer in turn. After that you get full action traces, a requirements map, safety notes, a reading order, experiments, a self-test, and a glossary.

> Note: `App.config` is never opened, printed, or described from its real contents in this guide. Everything about configuration comes from `App.config.example`, which is the safe template.

---

## 1. THE BIG PICTURE

### What the app does

Repair Track is a desktop program for one small computer repair shop. It runs on Windows, on one PC, with no login and no internet. Staff use it to answer five everyday questions:

1. Who are our customers, and how do we contact them?
2. Which devices belong to each customer?
3. Which repair jobs are open, and what is each job's status?
4. What happened to each job over time (the status history)?
5. How much has each job cost, how much has been paid, and what is still owed?

The app stores everything in a local PostgreSQL database. PostgreSQL is a free database server that runs on the same PC. It is "local" because the app connects to `localhost`, not to a website.

### Who uses it

A single staff member at the repair shop counter. The paper proposal calls this "one shop, one or a few computers". There is no user account, no password for the app, and no permission system. The only password in the system is the PostgreSQL password stored in the local `App.config` file.

### The three layers

The project is split into three folders. This is called a **layered architecture**: each layer has one job, and each layer is allowed to talk only to the layer directly below it.

| Layer | Folder | Plain-English job | Real classes |
| --- | --- | --- | --- |
| Presentation | `Presentation/` | Draw the windows, buttons, tables, and forms; react to clicks and typing. | `MainForm`, `DashboardScreen`, `CustomersScreen`, `CustomerEditScreen`, `CustomerDetailScreen`, `DeviceEditScreen`, `DeviceDetailScreen`, `JobOrdersScreen`, `JobOrderNewScreen`, `JobOrderDetailScreen`, `Ui` |
| Services | `Services/` | Hold the business rules: what is required, what is allowed, how a status moves, how a balance is calculated. | `CustomerService`, `DeviceService`, `JobOrderService`, `PaymentService`, `DashboardService`, `SearchService`, `IdFormatter`, `SaveResult` |
| Data | `Data/` | Talk to PostgreSQL through Entity Framework Core: read rows, insert rows, update rows. | `RepairTrackContext`, `DatabaseChecker`, the five entity classes, `CustomerRepository`, `DeviceRepository`, `JobOrderRepository`, `PaymentRepository` |

Two more terms you will see everywhere:

- **UI** means **user interface** — everything the person sees and touches.
- **EF Core** (Entity Framework Core) is a library that lets C# objects stand in for database rows. You write `db.Customers.ToList()` instead of typing `SELECT * FROM customers`. It is called an **ORM**, which stands for **object-relational mapper**: it maps objects (C# classes) to relations (database tables).

### Why the layers matter

Imagine you want to change the rule "a job can only move one status step at a time". That rule lives in `JobOrderService.ChangeStatus`. The screens do not contain that rule. So you change one method and every screen obeys the new rule. If the rule were copied into three screens, you would have to find and change it three times and probably miss one.

The same idea applies to the database. Only the `Data` layer knows how a `Customer` object becomes a row in the `customers` table. The screens never write SQL. This separation is why the audit report could say "the live app complies: screens call services only".

There is one exception, marked as leftover: `Form1.cs` talks to `RepairTrackContext` and repositories directly. It is not the window the app starts, so it does not affect normal use, but it breaks the rule. It is listed in Section 2 as unused.

### How a click travels down and back up

Here is the whole round trip in plain text. The example is pressing **Save** on the Add Customer form.

```
[1] PRESENTATION
    CustomerEditScreen
    user clicks the Save button
        |
        v
[2] PRESENTATION -> SERVICES
    CustomerEditScreen.Save()
    calls CustomerService.Add(name, phone, address)
        |
        v
[3] SERVICES
    CustomerService.Add()
    ValidateName() and ValidatePhone()
    builds a new Customer object
    calls CustomerRepository.Add(customer)
        |
        v
[4] DATA
    CustomerRepository.Add()
    creates a RepairTrackContext
    db.Customers.Add(customer)
    db.SaveChanges()
        |
        v
[5] EF CORE + Npgsql
    EF Core turns the object into SQL:
    INSERT INTO customers (full_name, phone, address)
    VALUES (@p0, @p1, @p2)
    Npgsql sends it over the local connection
        |
        v
[6] POSTGRESQL
    writes the row
    generates customer_id (SERIAL)
    returns the new id
        |
        v
[7] DATA -> SERVICES
    EF Core copies the new id into customer.CustomerId
    CustomerRepository.Add() returns
    CustomerService returns SaveResult.Success(newId)
        |
        v
[8] PRESENTATION
    CustomerEditScreen sees Ok == true
    opens CustomerEditScreen(newId) so staff can add devices
    the new screen calls CustomerService.GetById()
    and DeviceService.GetByCustomer()
    and paints the customer's name and empty device table
```

Read that diagram from top to bottom for a save, and from bottom to top for a read. A read (for example opening the Customers list) is the same path without the `SaveChanges` step: screen → service → repository → EF Core → PostgreSQL → rows → objects → screen → `DataGridView`.

### The 30-second version

- `Program.cs` checks the database and opens `MainForm`.
- `MainForm` is a shell: sidebar, search bar, and one content panel.
- Each screen is a `UserControl` that builds its controls in code and asks a service for data.
- Each service enforces rules and calls a repository.
- Each repository opens a short-lived `RepairTrackContext`, runs an EF Core query, and disposes the context.
- PostgreSQL keeps the five tables defined in `repairTrackDb.sql`.

## 2. FOLDER AND FILE MAP

This section lists every file in the project except the generated `bin/` and `obj/` folders and the `.vs/` IDE cache. Generated folders are rebuilt by `dotnet build`; you never edit them by hand.

**Legend**

- **Layer** tells you where the file belongs: Presentation, Services, Data, or Root/meta.
- **Talks to** names the real classes or files it uses or is used by.
- **Status** marks unused or leftover files.

### Root folder (`RepairTrack\`)

| File | One-sentence purpose | Layer | Talks to | Status |
| --- | --- | --- | --- | --- |
| `.gitignore` | Tells git which files never to track, including build output, IDE files, and the real `App.config`. | Root/meta | git | Used |
| `App.config.example` | Safe template for the database connection string, with `YOUR_PASSWORD_HERE` as the password. | Root/meta | `RepairTrackContext` (through `ConfigurationManager`) | Used |
| `App.config` | Your private local copy with the real PostgreSQL password. It is gitignored. **This guide never opens or prints it.** | Root/meta | `RepairTrackContext` (through `ConfigurationManager`) | Used, untracked |
| `Program.cs` | Entry point: initializes WinForms, checks the database, and opens `MainForm`. | Root/meta | `DatabaseChecker`, `MainForm` | Used |
| `RepairTrack.csproj` | Project file: target framework, WinForms switch, nullable switch, and NuGet package references. | Root/meta | .NET SDK, NuGet packages | Used |
| `RepairTrack.csproj.user` | Visual Studio per-user settings file. It is gitignored and not needed to build. | Root/meta | Visual Studio only | Leftover / user file |
| `RepairTrack.sln` | Visual Studio solution that points at `RepairTrack.csproj`. | Root/meta | `RepairTrack.csproj` | Used |
| `README.md` | Setup instructions: install requirements, run `repairTrackDb.sql`, copy `App.config.example`, run the app. | Root/meta | `repairTrackDb.sql`, `App.config.example`, `TEST_CHECKLIST.md`, `PROGRESS.md` | Documentation |
| `PROGRESS.md` | Build diary: phases completed, decisions, and a list of unused files. | Root/meta | All layers (as notes) | Documentation |
| `TEST_CHECKLIST.md` | 94-step manual click-through test for the whole app. | Root/meta | Every screen and the demo data in `repairTrackDb.sql` | Documentation |
| `repairTrackDb.sql` | Creates the five PostgreSQL tables, indexes, constraints, and fake demo rows. | Root/meta | PostgreSQL, `RepairTrackContext` mappings | Used |
| `Form1.cs` | Old diagnostic window that runs repository checks and writes them into a text box. | Presentation (technically) | `RepairTrackContext`, `CustomerRepository`, `DeviceRepository`, `JobOrderRepository`, `PaymentRepository` | **Unused leftover** |
| `Form1.Designer.cs` | Visual Studio designer half of `Form1`. | Presentation (technically) | `Form1` | **Unused leftover** |
| `Form1.resx` | Resource file for `Form1`. | Root/meta | `Form1` | **Unused leftover** |
| `AUDIT_REPORT.md` | Independent audit of the project against the paper proposal, including findings and to-do items. | Root/meta | Every layer (as evidence) | Documentation, currently untracked |
| `STUDY_GUIDE.md` | This study guide. | Root/meta | This file only | Documentation, new |

### `Data\` folder

| File | One-sentence purpose | Layer | Talks to | Status |
| --- | --- | --- | --- | --- |
| `Data\DatabaseChecker.cs` | Opens one database connection at startup and converts common PostgreSQL errors into friendly messages. | Data | `RepairTrackContext`, Npgsql, `PostgresException`, `SocketException` | Used |
| `Data\RepairTrackContext.cs` | EF Core context: holds the five `DbSet`s, reads the connection string, and maps every class to a table and column. | Data | `ConfigurationManager`, Npgsql, all five entities | Used |
| `Data\Entities\Customer.cs` | C# class for one row of the `customers` table, plus the list of that customer's devices. | Data | `Device` | Used |
| `Data\Entities\Device.cs` | C# class for one row of the `devices` table, plus its owner and its job orders. | Data | `Customer`, `JobOrder` | Used |
| `Data\Entities\JobOrder.cs` | C# class for one row of the `job_orders` table, plus its device, history rows, and payments. | Data | `Device`, `JobStatusHistory`, `Payment` | Used |
| `Data\Entities\JobStatusHistory.cs` | C# class for one row of the `job_status_history` table. | Data | `JobOrder` | Used |
| `Data\Entities\Payment.cs` | C# class for one row of the `payments` table. | Data | `JobOrder` | Used |
| `Data\Repositories\CustomerRepository.cs` | Reads, searches, inserts, and updates customers. | Data | `RepairTrackContext`, `Customer` | Used |
| `Data\Repositories\DeviceRepository.cs` | Reads, searches, inserts, and updates devices. | Data | `RepairTrackContext`, `Device` | Used |
| `Data\Repositories\JobOrderRepository.cs` | Reads jobs with their device/customer/history/payments, counts jobs by status, inserts and updates jobs. | Data | `RepairTrackContext`, `JobOrder`, `JobStatusHistory` | Used |
| `Data\Repositories\PaymentRepository.cs` | Reads payments for a job, totals them, and inserts a payment. | Data | `RepairTrackContext`, `Payment` | Used |

### `Services\` folder

| File | One-sentence purpose | Layer | Talks to | Status |
| --- | --- | --- | --- | --- |
| `Services\CustomerService.cs` | Validates customer input, then adds or updates a customer; also exposes list, lookup, search, and device count. | Services | `CustomerRepository`, `Customer`, `SaveResult` | Used |
| `Services\DeviceService.cs` | Validates device input, then adds or updates a device; also exposes list, lookup, and serial search. | Services | `DeviceRepository`, `Device`, `SaveResult` | Used |
| `Services\JobOrderService.cs` | Owns the status ladder, job creation, issue/cost edits, balance math, and status changes with history. | Services | `JobOrderRepository`, `JobOrder`, `JobStatusHistory`, `SaveResult` | Used |
| `Services\PaymentService.cs` | Enforces payment rules (positive, not more than the balance) and records a payment. | Services | `PaymentRepository`, `JobOrderRepository`, `JobOrderService`, `Payment`, `SaveResult` | Used |
| `Services\DashboardService.cs` | Supplies the four dashboard counts and the ten most recent active jobs. | Services | `JobOrderRepository`, `JobOrder` | Used |
| `Services\SearchService.cs` | Turns a search phrase into a mixed list of customer and device hits. | Services | `CustomerRepository`, `DeviceRepository`, `SearchHit`, `IdFormatter` | Used |
| `Services\IdFormatter.cs` | Formats display IDs such as `C-00142` and `JO-2026-0148`. | Services | Nothing | Used |
| `Services\SaveResult.cs` | Small result object: did it work, what message, what new id. | Services | Every service and every save screen | Used |

### `Presentation\` folder

| File | One-sentence purpose | Layer | Talks to | Status |
| --- | --- | --- | --- | --- |
| `Presentation\MainForm.cs` | Main window shell: sidebar, top search bar, result dropdown, and the content panel that swaps screens. | Presentation | `DashboardScreen`, `CustomersScreen`, `JobOrdersScreen`, `SearchService`, `Ui` | Used |
| `Presentation\DashboardScreen.cs` | Shows four status cards and a table of recent active jobs. | Presentation | `DashboardService`, `JobOrderService`, `IdFormatter`, `Ui`, `JobOrderNewScreen`, `JobOrderDetailScreen` | Used |
| `Presentation\CustomerScreen.cs` | Customer list with id, name, phone, address, and device count; row click opens detail. | Presentation | `CustomerService`, `IdFormatter`, `Ui`, `CustomerEditScreen`, `CustomerDetailScreen` | Used |
| `Presentation\CustomerEditScreen.cs` | Add or edit a customer, and (when editing) manage that customer's devices. | Presentation | `CustomerService`, `DeviceService`, `Ui`, `DeviceEditScreen`, `CustomerDetailScreen`, `CustomersScreen` | Used |
| `Presentation\CustomerEditScreen.resx` | Resource file paired with `CustomerEditScreen`; no hand-written app logic. | Root/meta | `CustomerEditScreen` | Used (resource) |
| `Presentation\CustomerDetailScreen.cs` | Shows one customer's contact details, devices, and full job history. | Presentation | `CustomerService`, `DeviceService`, `JobOrderService`, `IdFormatter`, `Ui`, `CustomersScreen`, `CustomerEditScreen`, `DeviceEditScreen`, `DeviceDetailScreen`, `JobOrderDetailScreen` | Used |
| `Presentation\DeviceEditScreen.cs` | Add or edit one device for a customer, then return to the correct screen. | Presentation | `DeviceService`, `CustomerService`, `SaveResult`, `Ui`, `AfterDeviceSave`, `CustomerEditScreen`, `CustomerDetailScreen`, `DeviceDetailScreen` | Used |
| `Presentation\DeviceDetailScreen.cs` | Shows one device's information, password button, and job history. | Presentation | `DeviceService`, `JobOrderService`, `IdFormatter`, `Ui`, `CustomerDetailScreen`, `DeviceEditScreen`, `JobOrderNewScreen`, `JobOrderDetailScreen` | Used |
| `Presentation\JobOrderScreen.cs` | Job order list with a status filter; row click opens detail. | Presentation | `JobOrderService`, `IdFormatter`, `Ui`, `JobOrderNewScreen`, `JobOrderDetailScreen` | Used |
| `Presentation\JobOrderNewScreen.cs` | Form to create a job for a device; also handles the "no devices yet" empty state. | Presentation | `DeviceService`, `JobOrderService`, `Ui`, `CustomersScreen`, `DeviceDetailScreen`, `JobOrdersScreen`, `JobOrderDetailScreen` | Used |
| `Presentation\JobOrderDetailScreen.cs` | Two-column job screen: tracker, status buttons, issue, history, money, and payments. | Presentation | `JobOrderService`, `PaymentService`, `IdFormatter`, `Ui`, `JobOrdersScreen` | Used |
| `Presentation\Ui.cs` | Shared palette, fonts, icon glyphs, buttons, header builder, grid builder, money formatting, and screen switching helper. | Presentation | `MainForm` (for `Ui.Open`), every screen | Used |
| `Presentation\PlaceholderScreen.cs` | A "coming soon" label that was used before real screens existed. | Presentation | `Ui` | **Unused leftover** |

### How the folders depend on each other

```
Presentation  --->  Services  --->  Data  --->  PostgreSQL
     |                  |             |
     +------------------+-------------+
        (only downward; nothing below ever calls upward)
```

`Presentation` may use `Services` and simple shared classes such as `IdFormatter` and `Ui`. `Services` may use `Data`. `Data` knows nothing about screens. If you ever see a repository call a `MessageBox`, that is a design mistake, because a repository should not know that a user interface exists.

## 3. HOW THE APP STARTS

### The first file that runs

When you press F5 in Visual Studio or run `dotnet run`, the .NET runtime looks for a method named `Main`. In this project that method is in `Program.cs`.

**File: `Program.cs`**

```csharp
using RepairTrack.Data;
using RepairTrack.Presentation;

namespace RepairTrack;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();

        if (!DatabaseChecker.TryConnect(out string error))
        {
            MessageBox.Show(error, "Repair Track - Cannot start", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        Application.Run(new MainForm());
    }
}
```

What each line means:

- `using RepairTrack.Data;` and `using RepairTrack.Presentation;` — **using directives**. They let this file refer to `DatabaseChecker` and `MainForm` by their short names instead of their full names (`RepairTrack.Data.DatabaseChecker`, `RepairTrack.Presentation.MainForm`).
- `namespace RepairTrack;` — declares that everything in this file belongs to the `RepairTrack` namespace. A **namespace** is a named container for classes, used to avoid name collisions.
- `static class Program` — a **class** is a blueprint for an object. A **static class** cannot be created with `new`; it exists only as a container for static members. `Program` only needs to hold the entry point, so it is static.
- `[STAThread]` — an **attribute**, which is extra information attached to code. `STA` means **single-threaded apartment**, a Windows rule. WinForms needs the main thread to be STA so that dialog boxes, the clipboard, and drag-and-drop work correctly.
- `static void Main()` — the **entry point**. `void` means it returns nothing. It takes no parameters here.
- `ApplicationConfiguration.Initialize();` — a helper generated by the WinForms project SDK. It turns on visual styles, sets high-DPI (dots per inch) handling, and applies the default font. Without it, the app can look blurry or old-fashioned on modern screens.
- `DatabaseChecker.TryConnect(out string error)` — calls the checker. The method returns `true` or `false`. The `out` keyword means "this method will fill this variable before it returns". You declare the variable right at the call site, so `error` exists only for this check.
- `if (!DatabaseChecker.TryConnect(...))` — the `!` means **not**. So this reads "if the database check did not succeed".
- `MessageBox.Show(error, "Repair Track - Cannot start", ...)` — shows a **modal** message box. Modal means the user must dismiss it before doing anything else. The four arguments are: the message text, the window title, which buttons to show, and which icon to show (an error icon here).
- `return;` — leaves `Main` immediately. Because `Application.Run` has not been called, no main window opens. The app shuts down cleanly instead of crashing later on the first database click.
- `Application.Run(new MainForm());` — starts the WinForms **message loop**. The loop waits for mouse clicks, key presses, paint requests, and other Windows messages, and sends each one to the right control. The loop keeps running until the main window closes.

### Why the database check comes first

Without the check, the app would open `MainForm`, the dashboard would immediately query the database, and the first query would throw an exception. A beginner would see a raw .NET error dialog full of stack traces. The check turns that into a short, actionable message such as "Check the password in App.config" before any screen is built.

### `DatabaseChecker` in detail

**File: `Data\DatabaseChecker.cs`**

```csharp
public static bool TryConnect(out string errorMessage)
{
    try
    {
        using var db = new RepairTrackContext();
        db.Database.OpenConnection();
        _ = db.Customers.FirstOrDefault();
        _ = db.Devices.FirstOrDefault();
        _ = db.JobOrders.FirstOrDefault();
        _ = db.JobStatusHistories.FirstOrDefault();
        _ = db.Payments.FirstOrDefault();
        errorMessage = "";
        return true;
    }
    catch (Exception ex)
    {
        errorMessage = BuildFriendlyMessage(ex);
        return false;
    }
}
```

Line by line:

- `public static bool TryConnect(out string errorMessage)` — the method is public (other classes may call it), static (no object needed), returns a `bool` (**boolean**: `true` or `false`), and writes a message into `errorMessage` through `out`.
- `try { ... }` — a **try block**. Code inside is watched. If anything inside throws an **exception** (a runtime error), control jumps to the matching `catch`.
- `using var db = new RepairTrackContext();` — creates the EF Core context. `using var` is a **using declaration**. It guarantees that `db.Dispose()` runs when the method exits, even if an exception happens. Disposing the context closes the database connection. This is the "open a short book, use it, then close it" pattern used all over the Data layer.
- `db.Database.OpenConnection();` — forces EF Core to open the PostgreSQL connection now. Normally EF Core opens the connection lazily, on the first query. Opening it explicitly puts the failure inside this `try` block.
- `_ = db.Customers.FirstOrDefault();` — `_` is a **discard**: it means "run this and throw the result away". `FirstOrDefault()` is a LINQ method that returns the first row or `null`. EF Core translates it to SQL roughly like `SELECT * FROM customers LIMIT 1`. The code does not care about the customer; it cares that the query succeeds.
- The next four lines do the same for `devices`, `job_orders`, `job_status_history`, and `payments`. Together they prove five things: the server is reachable, the database exists, the login works, and all five tables and their mapped columns exist.
- `errorMessage = ""; return true;` — success. An `out` parameter must always be assigned before the method returns, even on the success path.
- `catch (Exception ex)` — catches every exception, storing it in `ex`.
- `errorMessage = BuildFriendlyMessage(ex); return false;` — converts the technical error into human words and reports failure.

### Turning exceptions into friendly messages

**File: `Data\DatabaseChecker.cs`**

```csharp
private static string BuildFriendlyMessage(Exception ex)
{
    for (Exception? e = ex; e != null; e = e.InnerException)
    {
        if (e.Message == "MISSING_CONNECTION_STRING")
            return "App.config is missing or has no 'RepairTrackDb' connection string.\n\nCopy App.config.example to App.config and put your password in it.";
        if (e is PostgresException pg)
        {
            switch (pg.SqlState)
            {
                case "28P01": return "PostgreSQL rejected the password.\n\nCheck the password in App.config.";
                case "3D000": return "The database 'repairtrack' was not found.\n\nRun the Stage 1 script in pgAdmin first.";
                case "42P01": return "A table is missing in the database.\n\nRun the Stage 1 table script in pgAdmin.";
                case "42703": return "A column name in the code does not match the database.\n\nDetails: " + pg.MessageText;
            }
        }
        if (e is SocketException)
            return "Cannot reach PostgreSQL.\n\nMake sure the PostgreSQL service is running, then start the app again.";
    }
    return "Could not connect to the database.\n\nDetails: " + ex.Message;
}
```

- `for (Exception? e = ex; e != null; e = e.InnerException)` — walks the **exception chain**. When one error causes another, .NET wraps the inner one inside `InnerException`. The `?` in `Exception?` means the variable is **nullable**: it is allowed to hold `null`.
- `if (e.Message == "MISSING_CONNECTION_STRING")` — `RepairTrackContext.OnConfiguring` throws exactly this text when the connection string is absent. Comparing text is a simple, if not elegant, way for two layers to agree on a signal.
- `if (e is PostgresException pg)` — **pattern matching**. It asks "is this exception a `PostgresException`?" and, if yes, gives you a variable `pg` already cast to that type.
- `switch (pg.SqlState)` — `SqlState` is PostgreSQL's five-character error code. The important ones here:
  - `28P01` — invalid password.
  - `3D000` — database does not exist.
  - `42P01` — table does not exist.
  - `42703` — column does not exist, usually because a C# mapping and the SQL script disagree.
- `if (e is SocketException)` — a socket is a network connection endpoint. A `SocketException` here usually means PostgreSQL is not running or is not listening on the expected port.
- The final `return` is the fallback for anything not recognized. It includes `ex.Message`, the technical text, so the problem is still visible.

### Opening the main window

**File: `Presentation\MainForm.cs`**

```csharp
public MainForm()
{
    BuildUi();
    ShowScreen(new DashboardScreen());
    SetActive(_menuButtons[0]);
}
```

- `BuildUi()` — builds the shell: sidebar, top bar, search box, results panel, and content panel. It does not load any business data.
- `ShowScreen(new DashboardScreen())` — creates the dashboard screen and puts it inside the content panel. The `DashboardScreen` constructor immediately builds its controls and loads its data.
- `SetActive(_menuButtons[0])` — highlights the first sidebar button (Dashboard) so the user can see which page is open.

`Form1` is **not** started here. `Program.cs` calls `new MainForm()`. `Form1` is a leftover diagnostic window from an earlier stage; see Section 2.

## 4. HOW THE APP CONNECTS TO THE DATABASE

### The connection string template

The app needs five pieces of information to reach PostgreSQL. They live in a **connection string**, which is one long line of `key=value` pairs separated by semicolons.

**File: `App.config.example`**

```xml
<?xml version="1.0" encoding="utf-8" ?>
<configuration>
	<connectionStrings>
		<add name="RepairTrackDb"
			 connectionString="Host=localhost;Port=5432;Database=repairtrack;Username=postgres;Password=YOUR_PASSWORD_HERE" />
	</connectionStrings>
</configuration>
```

- `<?xml version="1.0" encoding="utf-8" ?>` — declares that this is an XML document. XML is a text format that stores data in nested tags.
- `<configuration>` — the root element required by .NET configuration files.
- `<connectionStrings>` — the section that holds named connection strings.
- `<add name="RepairTrackDb" ... />` — adds one entry named `RepairTrackDb`. The code looks up this exact name.
- `Host=localhost` — the database server is on this same computer. `localhost` means "this PC".
- `Port=5432` — the default port PostgreSQL listens on.
- `Database=repairtrack` — the database name created during setup.
- `Username=postgres` — the default PostgreSQL superuser created by the installer.
- `Password=YOUR_PASSWORD_HERE` — a placeholder. The real `App.config` contains the actual password and is never committed to git.
- The `example` file is safe to share because it has no real password.

**Why two files?** `App.config.example` is tracked by git and tells another person what shape the file must have. `App.config` is the private working copy. `.gitignore` excludes it so the password cannot be pushed by accident. The build copies `App.config` into the output folder as `RepairTrack.dll.config`, which is the file the running app actually reads.

### Reading the connection string

**File: `Data\RepairTrackContext.cs`**

```csharp
public class RepairTrackContext : DbContext
{
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<JobOrder> JobOrders => Set<JobOrder>();
    public DbSet<JobStatusHistory> JobStatusHistories => Set<JobStatusHistory>();
    public DbSet<Payment> Payments => Set<Payment>();

    protected override void OnConfiguring(DbContextOptionsBuilder options)
    {
        string? cs = ConfigurationManager.ConnectionStrings["RepairTrackDb"]?.ConnectionString;
        if (string.IsNullOrWhiteSpace(cs))
            throw new InvalidOperationException("MISSING_CONNECTION_STRING");
        options.UseNpgsql(cs);
    }
```

- `public class RepairTrackContext : DbContext` — declares a class that **inherits** from `DbContext`. Inheritance means "is a special kind of". `DbContext` is EF Core's base class for a database session.
- `public DbSet<Customer> Customers => Set<Customer>();` — a **DbSet** represents one table in the model. It is the object you query with LINQ. `=>` is an **expression-bodied member**, a short way to write `{ return ...; }`. `Set<Customer>()` asks the context for the set of `Customer` objects.
- There is one `DbSet` per entity: customers, devices, job orders, status history, payments.
- `protected override void OnConfiguring(...)` — `protected` means only this class and its subclasses may call it. `override` means it replaces a virtual method from `DbContext`. EF Core calls this method when the context is created.
- `DbContextOptionsBuilder options` — the object used to configure the context. Think of it as the setup clipboard.
- `ConfigurationManager.ConnectionStrings["RepairTrackDb"]?.ConnectionString` — `ConfigurationManager` is the .NET class that reads `App.config`. `ConnectionStrings["RepairTrackDb"]` looks up the entry by name. The `?.` is the **null-conditional operator**: if the lookup returned `null`, stop and produce `null` instead of throwing a `NullReferenceException`. `.ConnectionString` extracts the long string.
- `string? cs` — a **nullable string**. The `?` says "this variable may be `null`". The project has `<Nullable>enable</Nullable>`, so the compiler warns you when you ignore a possible `null`.
- `string.IsNullOrWhiteSpace(cs)` — true when `cs` is `null`, empty, or only spaces.
- `throw new InvalidOperationException("MISSING_CONNECTION_STRING")` — stops immediately with a specific message. `InvalidOperationException` means "the object is not in a valid state for this operation". `DatabaseChecker` recognizes the message and shows the friendly "copy the example file" text.
- `options.UseNpgsql(cs)` — tells EF Core to use **Npgsql** as the database provider and to connect with `cs`. Npgsql is the open-source .NET driver for PostgreSQL. The NuGet package `Npgsql.EntityFrameworkCore.PostgreSQL` is the bridge that teaches EF Core how to speak PostgreSQL.

### What EF Core and Npgsql each do

A useful analogy is a warehouse:

- **PostgreSQL** is the warehouse. It stores the boxes (rows) on shelves (tables).
- **Npgsql** is the delivery driver. It knows how to travel to the warehouse and carry boxes in and out.
- **EF Core** is the warehouse manager. You tell the manager "give me all customers whose name contains `demo`"; the manager writes the order slip (SQL), hands it to the driver (Npgsql), receives the boxes, and turns each box into a C# object.
- **`DbContext`** is one visit to the warehouse. You open it, do a few tasks, and close it.
- **`DbSet<T>`** is one shelf. `db.Customers` is the customers shelf.

You never write `SELECT` in this project. You write C# LINQ such as `db.Customers.Where(...)`, and EF Core translates it.

### Mapping classes to tables and columns

EF Core needs to know three things for each class: which table it belongs to, which property is the primary key, and which property maps to which column. All of that is in `OnModelCreating`.

**File: `Data\RepairTrackContext.cs`**

```csharp
protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    modelBuilder.Entity<Customer>(e =>
    {
        e.ToTable("customers");
        e.HasKey(x => x.CustomerId);
        e.Property(x => x.CustomerId).HasColumnName("customer_id");
        e.Property(x => x.FullName).HasColumnName("full_name").HasMaxLength(100).IsRequired();
        e.Property(x => x.Phone).HasColumnName("phone").HasMaxLength(45);
        e.Property(x => x.Address).HasColumnName("address");
    });

    modelBuilder.Entity<Device>(e =>
    {
        e.ToTable("devices");
        e.HasKey(x => x.DeviceId);
        e.Property(x => x.DeviceId).HasColumnName("device_id");
        e.Property(x => x.CustomerId).HasColumnName("customer_id");
        e.Property(x => x.DeviceType).HasColumnName("device_type").HasMaxLength(45).IsRequired();
        e.Property(x => x.Brand).HasColumnName("brand").HasMaxLength(45);
        e.Property(x => x.SerialNumber).HasColumnName("serial_number").HasMaxLength(45).IsRequired();
        e.Property(x => x.Password).HasColumnName("password").HasMaxLength(45);
        e.HasOne(x => x.Customer).WithMany(c => c.Devices)
            .HasForeignKey(x => x.CustomerId)
            .OnDelete(DeleteBehavior.Restrict);
    });
```

- `protected override void OnModelCreating(ModelBuilder modelBuilder)` — EF Core calls this once to build the **model**: its in-memory description of tables, columns, keys, and relationships.
- `modelBuilder.Entity<Customer>(e => { ... })` — configures the `Customer` entity. `e` is a small builder object for that entity. The `=>` introduces a **lambda**, which is an inline function.
- `e.ToTable("customers")` — the class maps to the `customers` table.
- `e.HasKey(x => x.CustomerId)` — `CustomerId` is the **primary key**, the column that uniquely identifies a row.
- `e.Property(x => x.CustomerId).HasColumnName("customer_id")` — maps the C# property `CustomerId` to the SQL column `customer_id`. The C# name and the SQL name are allowed to differ; this line is the bridge.
- `HasMaxLength(100)` — tells EF Core the string is at most 100 characters. It does not enforce the limit by itself on every insert; the real enforcement is the `VARCHAR(100)` in PostgreSQL plus the service validation.
- `IsRequired()` — the column is `NOT NULL`; the C# property must have a value.
- `Phone` and `Address` are not required because the SQL columns allow `NULL`.
- The `Device` block does the same for the `devices` table.
- `e.HasOne(x => x.Customer).WithMany(c => c.Devices)` — declares a **one-to-many relationship**: one customer has many devices; each device has one customer.
- `.HasForeignKey(x => x.CustomerId)` — the foreign key column is `CustomerId` on the device.
- `.OnDelete(DeleteBehavior.Restrict)` — if someone tries to delete a customer that still has devices, PostgreSQL blocks it. The app has no delete feature, so this is a safety net.

### Does EF Core convert `FullName` to `full_name` automatically?

**No.** This is worth memorizing, because it is a common source of confusion.

- EF Core's default naming convention would use the property name as-is: `FullName`.
- PostgreSQL folds unquoted identifiers to lowercase: an unquoted `FullName` becomes `fullname`, not `full_name`.
- Therefore `FullName` would not match `full_name`.

Your project avoids the problem by naming every column explicitly with `HasColumnName("full_name")`. The C# property stays PascalCase (`FullName`), and the database column stays snake_case (`full_name`). The mapping file is the dictionary between the two.

If you add a new property and forget `HasColumnName`, EF Core will look for a column named after the property. PostgreSQL will probably report `42703` (column does not exist), and `DatabaseChecker` will show the "column name in the code does not match the database" message.

### What `using var db` really does

You see this line in every repository method:

**File: `Data\Repositories\CustomerRepository.cs`**

```csharp
public Customer? GetById(int customerId)
{
    using var db = new RepairTrackContext();
    return db.Customers.Include(c => c.Devices).FirstOrDefault(c => c.CustomerId == customerId);
}
```

- `public Customer? GetById(int customerId)` — returns a `Customer` or `null` if no row matches. The `?` on `Customer?` means nullable.
- `using var db = new RepairTrackContext();` — creates the context and registers it for disposal at the end of the method.
- `db.Customers` — the `DbSet<Customer>`, i.e. the customers table.
- `.Include(c => c.Devices)` — also load the related devices. Without `Include`, EF Core loads only customer columns and leaves `Devices` empty. `Include` is explained fully in Section 6.
- `.FirstOrDefault(c => c.CustomerId == customerId)` — take the first customer whose id matches, or `null`.
- `return ...;` — the method returns. The compiler inserts `db.Dispose()` before the actual return, because of `using var`.

When does the real network connection open? **Lazily**, on the first operation that needs data. In this method, that is `FirstOrDefault`. EF Core builds the SQL, asks Npgsql for a connection, Npgsql takes one from its **connection pool**, runs the query, reads the rows, and returns the connection to the pool when the context is disposed. A pool is a set of reusable open connections; reusing them is much faster than opening a new TCP connection for every query.

The context is **not** a long-lived global object in this project. Every repository method creates its own context, uses it for one operation or one save, and disposes it. This is simple and avoids stale cached data. The cost is a little overhead per call, which is fine for one shop.

## 5. THE DATA MODEL

The data model is the shape of the information the shop keeps. In this project it is five **entities**. An entity is a C# class whose properties match the columns of one database table. The class lives in `Data\Entities\`, and the mapping that connects it to PostgreSQL lives in `Data\RepairTrackContext.cs` (Section 4).

The five entities form a chain:

```
one customer  ->  many devices  ->  many job orders  ->  many history rows
                                                     ->  many payments
```

In database words, every arrow above is a **one-to-many relationship**: one row on the left can be referenced by many rows on the right. Each relationship is held together by a **foreign key**, which is a column that stores the primary key of the row it points to. A **primary key** is the column that uniquely identifies a row in its own table.

### The five tables at a glance

```
+---------------------------+
| customers                 |
|---------------------------|
| customer_id   PK  SERIAL  |
| full_name     VARCHAR(100) NOT NULL
| phone         VARCHAR(45)  NULL
| address       TEXT         NULL
+---------------------------+
             |
             | 1 customer has many devices
             | devices.customer_id -> customers.customer_id
             v
+---------------------------+
| devices                   |
|---------------------------|
| device_id     PK  SERIAL  |
| customer_id   FK  NOT NULL|
| device_type   VARCHAR(45) NOT NULL
| brand         VARCHAR(45)  NULL
| serial_number VARCHAR(45) NOT NULL
| password      VARCHAR(45)  NULL
+---------------------------+
             |
             | 1 device has many job orders
             | job_orders.device_id -> devices.device_id
             v
+---------------------------+
| job_orders                |
|---------------------------|
| job_id            PK SERIAL
| device_id         FK NOT NULL
| issue_description TEXT NOT NULL
| status            VARCHAR(45) NOT NULL (4 allowed values)
| date_received     TIMESTAMP NOT NULL
| date_released     TIMESTAMP NULL
| total_cost        NUMERIC(10,2) NOT NULL
+---------------------------+
      |                 |
      | 1 job has many  | 1 job has many
      | history rows    | payments
      v                 v
+-------------------+  +-------------------+
| job_status_history|  | payments          |
|-------------------|  |-------------------|
| history_id PK     |  | payment_id  PK    |
| job_id     FK     |  | job_id      FK    |
| status     VARCHAR|  | amount_paid NUMERIC(10,2)
| changed_at TIMESTAMP | payment_date DATE |
+-------------------+  +-------------------+
```

The same picture from the child side:

| Child table | Foreign key | Parent table | Meaning |
| --- | --- | --- | --- |
| `devices` | `customer_id` | `customers` | Every device must belong to a real customer. |
| `job_orders` | `device_id` | `devices` | Every job must belong to a real device. |
| `job_status_history` | `job_id` | `job_orders` | Every history row belongs to one job. |
| `payments` | `job_id` | `job_orders` | Every payment belongs to one job. |

There are no many-to-many relationships in this app, so there are no "join tables" holding pairs of ids. A job does not point directly at a customer; it points at a device, and the device points at the customer. That is why `JobOrderRepository` uses `.Include(j => j.Device).ThenInclude(d => d.Customer)` when it needs the customer's name for a job row.

### Entity 1: `Customer`

**File: `Data\Entities\Customer.cs`**

```csharp
public class Customer 
{ 
    public int CustomerId { get; set; }
    public string FullName { get; set; } = "";
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public List<Device> Devices { get; set; } = new();
}
```

- `public class Customer` — a plain C# class. `public` means other layers may use it.
- `public int CustomerId { get; set; }` — `int` is a 32-bit whole number. This maps to `customer_id SERIAL PRIMARY KEY`. `SERIAL` in PostgreSQL means "auto-numbering integer": the database fills it in (1, 2, 3, ...) when you insert a row. `{ get; set; }` is an **auto-property**: a compact way to declare a readable and writable value.
- `public string FullName { get; set; } = "";` — `string` is text. `= ""` gives it an empty starting value so it is never `null` before the code fills it. This maps to `full_name VARCHAR(100) NOT NULL`.
- `public string? Phone { get; set; }` — the `?` makes it a **nullable reference type**: it may hold `null`. `null` means "no value", which is different from an empty string `""`. This maps to `phone VARCHAR(45)`, and the SQL column allows `NULL` because a customer might not give a phone number. `VARCHAR(45)` means variable-length text with a maximum of 45 characters.
- `public string? Address { get; set; }` — the same idea for `address TEXT`. `TEXT` is PostgreSQL's unlimited-length text type.
- `public List<Device> Devices { get; set; } = new();` — a **navigation property**. It does not become a column. It lets C# code walk from a customer to that customer's devices (`customer.Devices`). `List<Device>` is a growable list. `= new()` starts it as an empty list so `customer.Devices.Count` never crashes. EF Core fills this list only when the query uses `Include`.

Why is `Phone` text instead of a number? Phone numbers are labels, not quantities. You never add or average them. A number type would drop a leading zero (common in Philippine numbers such as `0917...`) and would not keep dashes or spaces. The SQL comment says exactly this.

### Entity 2: `Device`

**File: `Data\Entities\Device.cs`**

```csharp
public class Device
{
    public int DeviceId { get; set; }
    public int CustomerId { get; set; }
    public string DeviceType { get; set; } = "";
    public string? Brand { get; set; }
    public string SerialNumber { get; set; } = "";
    public string? Password { get; set; }
    public Customer Customer { get; set; } = null!;
    public List<JobOrder> JobOrders { get; set; } = new();
}
```

- `DeviceId` — the primary key, mapped to `device_id`.
- `CustomerId` — the **foreign key** to `customers.customer_id`. It is a plain `int`, not nullable, because a device cannot exist without an owner.
- `DeviceType` — required text such as `Laptop` or `Phone`, mapped to `device_type VARCHAR(45) NOT NULL`.
- `Brand` — optional text such as `Lenovo`, mapped to `brand VARCHAR(45)`.
- `SerialNumber` — required text, mapped to `serial_number VARCHAR(45) NOT NULL`. It is required because staff use it to identify a device, and the search bar searches it.
- `Password` — optional text for the device's unlock password or PIN. It is stored as plain text on purpose so both numeric PINs and text passwords fit. The UI hides it behind a **Password** button (`Ui.ShowPassword`).
- `public Customer Customer { get; set; } = null!;` — the navigation property back to the owner. `null!` is a small trick: the `!` is the **null-forgiving operator**, which tells the compiler "do not warn me that this might be null". At runtime EF Core fills it when the query uses `Include`. Without the `!`, the nullable compiler would complain that a non-nullable property is being set to `null`.
- `public List<JobOrder> JobOrders { get; set; } = new();` — the navigation property down to this device's jobs.

Why is the password a `string?` and not encrypted? Because the paper describes a single-PC, offline shop tool with no login and no security requirement, and the audit accepted "plain-text device password" as a project decision. This study guide does not change that decision. If this app ever went online or held real customer secrets, storing passwords in plain text would be unacceptable.

### Entity 3: `JobOrder`

**File: `Data\Entities\JobOrder.cs`**

```csharp
public class JobOrder
{
    public int JobId { get; set; }
    public int DeviceId { get; set; }
    public string IssueDescription { get; set; } = "";
    public string Status { get; set; } = "Received";
    public DateTime DateReceived { get; set; }
    public DateTime? DateReleased { get; set; }
    public decimal TotalCost { get; set; }
    public Device Device { get; set; } = null!;
    public List<JobStatusHistory> StatusHistory { get; set; } = new();
    public List<Payment> Payments { get; set; } = new();
}
```

- `JobId` — primary key, mapped to `job_id`. The display form `JO-2026-0148` is built from this number plus the year; it is not stored as text (see `IdFormatter`).
- `DeviceId` — foreign key to `devices.device_id`, required.
- `IssueDescription` — required text describing the fault, mapped to `issue_description TEXT NOT NULL`.
- `Status` — plain text, starting as `"Received"`. Only four values are valid: `Received`, `In Repair`, `Ready for Pickup`, `Completed`. The database enforces this with `CONSTRAINT chk_job_status CHECK (...)`, and the service enforces it with `JobOrderService.StatusSteps`. Why a string instead of an `enum`? A C# `enum` would give compile-time safety, but the database, the grid cells, and the status filter all speak the exact strings anyway. The trade-off is that a typo in code would only be caught by the service or the database, not the compiler. The project chose strings for simplicity and because the values are displayed directly.
- `DateReceived` — a `DateTime`, which holds both a date and a time. The shop wants to know when the device arrived, not only the day. The SQL type is `TIMESTAMP NOT NULL`.
- `DateReleased` — a `DateTime?`, nullable because a job that is not finished has no release time. `JobOrderService.ChangeStatus` sets it when the new status is `Completed` and clears it when the job steps back. The SQL column is `TIMESTAMP` with no `NOT NULL`.
- `TotalCost` — a `decimal`, mapped to `numeric(10,2)`. See the money explanation below.
- `Device`, `StatusHistory`, `Payments` — navigation properties. `StatusHistory` and `Payments` are lists because one job has many of each.

### Entity 4: `JobStatusHistory`

**File: `Data\Entities\JobStatusHistory.cs`**

```csharp
public class JobStatusHistory
{
    public int HistoryId { get; set; }
    public int JobId { get; set; }
    public string Status { get; set; } = "";
    public DateTime ChangedAt { get; set; }
    public JobOrder JobOrder { get; set; } = null!;
}
```

- `HistoryId` — primary key.
- `JobId` — foreign key to `job_orders.job_id`.
- `Status` — the status the job moved **to**, not the status it came from. To see the from-status, read the previous row in time order.
- `ChangedAt` — a `DateTime` holding the moment of the change. It is set by `JobOrderService` through `UnspecifiedNow()`, and the SQL column also has `DEFAULT NOW()` as a fallback.
- `JobOrder` — the navigation property back to the job.

This table is **append-only** in normal use: the app adds a row and never edits or deletes an old one. That is what makes it a reliable timeline. If you step a job backward, the app adds a new row for the earlier status; it does not erase the row that recorded the forward move. The history therefore shows the whole journey, including back-steps.

### Entity 5: `Payment`

**File: `Data\Entities\Payment.cs`**

```csharp
public class Payment
{
    public int PaymentId { get; set; }
    public int JobId { get; set; }
    public decimal AmountPaid { get; set; }
    public DateOnly PaymentDate { get; set; }
    public JobOrder JobOrder { get; set; } = null!;
}
```

- `PaymentId` — primary key.
- `JobId` — foreign key to `job_orders.job_id`. There is no uniqueness constraint on this column, so one job may have many payments. That is deliberate: a customer can pay a deposit and then pay the rest later.
- `AmountPaid` — a `decimal`, mapped to `numeric(10,2)`. The database also has `CONSTRAINT chk_payment_amount CHECK (amount_paid > 0)`, and `PaymentService.Record` rejects zero or negative amounts before they reach the database.
- `PaymentDate` — a `DateOnly`, mapped to the SQL `date` type. A payment is recorded by calendar day; the time of day is not needed.
- `JobOrder` — the navigation property back to the job.

### Why `decimal` for money, never `double`

`decimal` is a base-10 number type designed for money. `double` and `float` are **binary floating-point** types: they store values as fractions of powers of two, so some ordinary decimal values cannot be represented exactly. For example, `0.1` has no exact binary representation, and repeated additions can produce `0.30000000000000004` instead of `0.3`. For a repair shop, a one-centavo drift in a balance is a real bug.

`decimal` keeps the digits you type and rounds predictably. In the database the matching type is `NUMERIC(10,2)`:

- `NUMERIC` means exact decimal, not floating point.
- `10` is the total number of digits.
- `2` is the number of digits after the decimal point.
- The largest value is therefore `99,999,999.99`, which is far more than a small shop needs.

All money arithmetic in the app uses `decimal`: `JobOrder.TotalCost`, `Payment.AmountPaid`, `JobOrderService.GetBalance`, and the `Ui.Money` formatter.

### Why `DateTime` for the job dates and `DateOnly` for the payment date

- `DateReceived` and `DateReleased` are `DateTime` because the shop cares about time: "received 2026-10-20 at 09:30" and "released 2026-10-18 at 16:45". The detail screen formats them as `MMM d, yyyy  h:mm tt`, which shows hours and minutes.
- `PaymentDate` is `DateOnly` because a payment is a day-level event. There is no business reason to record the second it was typed. `DateOnly` also prevents a time zone or clock-time value from sneaking into a field that should only be a date.
- `DateReleased` is nullable (`DateTime?`) because it is only meaningful after completion. Storing a fake date such as `1900-01-01` would be worse: reports would have to guess whether that meant "not released".

`JobOrderService` has a small helper that matters here:

**File: `Services\JobOrderService.cs`**

```csharp
private static DateTime UnspecifiedNow()
{
    return DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Unspecified);
}
```

- `DateTime.Now` returns the local time, tagged with `DateTimeKind.Local`.
- PostgreSQL's `timestamp` (without time zone) has no time zone attached. Npgsql is strict about mixing a `Local` kind with a `timestamp` column.
- `DateTime.SpecifyKind(..., DateTimeKind.Unspecified)` keeps the same clock reading but removes the "Local" tag, so the value matches the column type. The shop's times are wall-clock times on one PC, so this is correct for this design.

### Why nullable strings matter

`Phone`, `Address`, `Brand`, and `Password` are all optional. The app represents "not provided" as `null`, not as an empty string. `CustomerService.EmptyToNull` and `DeviceService.EmptyToNull` convert a blank textbox (`""` or spaces) into `null` before saving.

Why bother? Because `null` and `""` answer different questions:

- `null` means "we never collected this".
- `""` means "we collected it and the answer was empty".

For display, both should show as a dash or blank. For data quality, keeping them distinct is cleaner, and it matches the SQL columns, which are nullable. It also avoids storing a row of invisible spaces.

### What the SQL adds beyond the C# classes

The C# classes describe shape. `repairTrackDb.sql` also adds **constraints**, which are database-level rules that hold even if a bug bypasses the C# code:

| Constraint | Table | What it prevents |
| --- | --- | --- |
| `PRIMARY KEY` | all five | Two rows with the same id. |
| `REFERENCES` | `devices`, `job_orders`, `job_status_history`, `payments` | A child row pointing at a parent that does not exist (a **referential integrity** rule). |
| `NOT NULL` | required columns | Missing required values. |
| `chk_job_status` | `job_orders` | Any status outside the four allowed words. |
| `chk_job_cost` | `job_orders` | A negative total cost. |
| `chk_payment_amount` | `payments` | A zero or negative payment. |

The SQL file also creates three **indexes**: `idx_customers_full_name`, `idx_customers_phone`, and `idx_devices_serial_number`. An index is a lookup structure that makes a search faster, like the index at the back of a book. These indexes help exact and prefix lookups, though the app's `ILIKE '%text%'` search (Section 7) cannot fully use them because the pattern starts with a wildcard.

### The model in one sentence

One customer owns many devices; one device receives many job orders; each job carries a timeline of status changes and a list of payments; all money is exact `decimal`, all required facts are `NOT NULL`, and everything optional is a nullable field that means "not provided".

## 6. THE DATA LAYER

### What a repository is

A **repository** is a class whose only job is to talk to the database for one kind of entity. It hides EF Core from the layers above it. The services never say `db.Customers` or `SaveChanges`; they say `_customers.Search(text)` or `_jobs.Add(job)`.

This project has four repositories in `Data\Repositories\`:

| Repository | Entity it owns | File |
| --- | --- | --- |
| `CustomerRepository` | `Customer` | `Data\Repositories\CustomerRepository.cs` |
| `DeviceRepository` | `Device` | `Data\Repositories\DeviceRepository.cs` |
| `JobOrderRepository` | `JobOrder` (and the history row saved with it) | `Data\Repositories\JobOrderRepository.cs` |
| `PaymentRepository` | `Payment` | `Data\Repositories\PaymentRepository.cs` |

Why bother with this extra class instead of letting each service write EF Core code?

1. **One place per table.** Every query that touches `job_orders` is in `JobOrderRepository`. If a query is wrong, you look in one file.
2. **Short-lived contexts.** Each method opens its own `RepairTrackContext` with `using var` and disposes it. Services never have to think about connection lifetime.
3. **Consistent loading rules.** The repository decides which navigation properties are loaded with `Include`. Every caller gets the same complete object.
4. **A clean boundary.** The UI and services never write SQL. If you later changed the database provider, you would change the data layer, not every screen.

A repository is not a magic safety layer. It can still contain a bad query. It is a **seam**: a deliberate boundary where the rest of the app can be kept ignorant of database details.

### `CustomerRepository`

**File: `Data\Repositories\CustomerRepository.cs`**

| Method | What it does | SQL idea |
| --- | --- | --- |
| `GetAll()` | All customers with their devices, sorted by name. | `SELECT ... FROM customers ... ORDER BY full_name` plus a join for devices. |
| `GetById(int customerId)` | One customer with devices, or `null`. | `WHERE customer_id = @id`, plus devices. |
| `Search(string text)` | Up to 20 customers whose name or phone contains the text, case-insensitive. | `WHERE full_name ILIKE '%text%' OR phone ILIKE '%text%' ORDER BY full_name LIMIT 20`. |
| `Add(Customer customer)` | Inserts a new customer and fills in the new id. | `INSERT INTO customers (...) VALUES (...) RETURNING customer_id`. |
| `Update(Customer customer)` | Copies the edited values onto the stored row. | `UPDATE customers SET ... WHERE customer_id = @id`. |

The search method is worth reading closely:

```csharp
public List<Customer> Search(string text)
{
    using var db = new RepairTrackContext();
    string pattern = $"%{text}%";
    return db.Customers
        .Where(c => EF.Functions.ILike(c.FullName, pattern)
                 || (c.Phone != null && EF.Functions.ILike(c.Phone, pattern)))
        .OrderBy(c => c.FullName).Take(20).ToList();
}
```

- `string pattern = $"%{text}%";` — an **interpolated string**. The `$` lets you put expressions inside `{ }`. The result is a pattern with a `%` **wildcard** on each side. In SQL, `%` means "any characters", so `%demo%` matches anything containing `demo`.
- `EF.Functions.ILike(...)` — `ILIKE` is PostgreSQL's case-insensitive `LIKE`. `Demo`, `demo`, and `DEMO` all match. The `EF.Functions` bridge exists because `ILIKE` is PostgreSQL-specific, not standard LINQ.
- `c.Phone != null && ...` — the null check matters. SQL's `ILIKE` on a `NULL` returns `NULL` (not true), and C# would warn about passing a nullable value. The check keeps the query predictable.
- `.Take(20)` — at most 20 rows. This protects the UI from a huge result list. The dropdown shows at most 20 customer hits plus up to 20 device hits.
- `.ToList()` — **materializes** the query, meaning "run it now and return a `List<Customer>`". Until this call, the code is only building a description of the query. This is called **deferred execution**: the database is not contacted until the list is needed.

The `%` on the left of the text is why the plain index cannot be used efficiently. An index is sorted like a phone book; it helps when you know the beginning of the name. `%demo%` can match in the middle, so PostgreSQL usually has to scan the table. On a small shop database that is fine, but it is the reason the audit marks the 2-second search requirement as unproven rather than guaranteed.

### `DeviceRepository`

**File: `Data\Repositories\DeviceRepository.cs`**

| Method | What it does | Notes |
| --- | --- | --- |
| `GetAll()` | All devices with their customer, sorted by customer name then serial. | Used by the New Job Order dropdown. |
| `GetByCustomer(int customerId)` | One customer's devices, with their job orders. | Used by Customer Detail and Customer Edit. |
| `GetById(int deviceId)` | One device with customer and job orders, or `null`. | Used by Device Detail and Device Edit. |
| `SearchBySerial(string text)` | Up to 20 devices whose serial contains the text, with customer loaded. | Used by `SearchService`. |
| `Add(Device device)` | Inserts a device and fills in the new id. | — |
| `Update(Device device)` | Copies edited values onto the stored row. | — |

`GetByCustomer` loads `JobOrders` even though the customer screens only show device type, brand, and serial. That is a little extra data. It is harmless here, but it is the kind of thing to notice when reading: a query should load what its caller actually needs.

### `JobOrderRepository`

This is the busiest repository. Jobs are read with several related things at once.

**File: `Data\Repositories\JobOrderRepository.cs`**

```csharp
public JobOrder? GetById(int jobId)
{
    using var db = new RepairTrackContext();
    return db.JobOrders
        .Include(j => j.Device).ThenInclude(d => d.Customer)
        .Include(j => j.StatusHistory)
        .Include(j => j.Payments)
        .FirstOrDefault(j => j.JobId == jobId);
}
```

- `db.JobOrders` — start from the job orders table.
- `.Include(j => j.Device)` — also load the device for this job. `j => j.Device` is a lambda that says "the navigation property named `Device`".
- `.ThenInclude(d => d.Customer)` — after loading the device, also load the device's customer. Without this, `job.Device.Customer.FullName` would fail at runtime, because the customer object would never have been fetched.
- `.Include(j => j.StatusHistory)` — load all history rows for the job. The detail screen needs them for the timeline grid.
- `.Include(j => j.Payments)` — load all payments so the balance can be calculated without another query.
- `.FirstOrDefault(...)` — run the query and return the first match or `null`.

The other methods:

| Method | What it does | Why it exists |
| --- | --- | --- |
| `GetAll(string? status = null)` | All jobs, optionally filtered by status, newest received first. Loads device, customer, and payments. | Job Orders list. |
| `GetByDevice(int deviceId)` | One device's jobs, newest first, with payments. | Device Detail job history. |
| `GetByCustomer(int customerId)` | One customer's jobs across all their devices, with device and payments. | Customer Detail job history. |
| `GetRecentActive(int count)` | The newest jobs whose status is not `Completed`, limited to `count`. | Dashboard recent-active table. |
| `CountByStatus(string status)` | A `COUNT` of jobs in one status. | Dashboard cards. |
| `CountCompletedSince(DateTime from)` | A `COUNT` of completed jobs released on or after a date. | Dashboard Completed card. |
| `Add(JobOrder job)` | Inserts a job and any new history rows attached to it. | Creating a job. |
| `Update(JobOrder job, JobStatusHistory? newHistory = null)` | Updates the job and optionally inserts one new history row. | Editing issue/cost and changing status. |

`GetAll` builds its query in two stages:

```csharp
var query = db.JobOrders
    .Include(j => j.Device).ThenInclude(d => d.Customer)
    .Include(j => j.Payments)
    .AsQueryable();
if (!string.IsNullOrEmpty(status))
    query = query.Where(j => j.Status == status);
return query.OrderByDescending(j => j.DateReceived).ToList();
```

- `var` means "let the compiler infer the type". Here it is an `IQueryable<JobOrder>`, which is a query description that EF Core can still translate to SQL.
- `.AsQueryable()` makes that intent explicit.
- `if (!string.IsNullOrEmpty(status))` — only add the `WHERE` clause when a real status was passed. Passing `null` or `""` means "all statuses".
- `query = query.Where(...)` — adds a filter to the description. No database call yet.
- `.OrderByDescending(j => j.DateReceived)` — newest first.
- `.ToList()` — now the SQL runs.

Note that `GetAll` loads `Payments` but not `StatusHistory`. The list screens need the balance (which needs payments) but not the timeline. Loading less is a deliberate performance choice.

### What `Include` and `ThenInclude` really do

EF Core does **not** automatically fill navigation properties. Unlike some ORMs, it does not quietly run a second query when you touch `job.Payments`. If you never `Include` a navigation property, its list stays empty (or its object stays `null`), and your code may show wrong numbers or throw a `NullReferenceException`.

`Include` tells EF Core: "in the same query, also fetch the related rows." Under the hood it produces a SQL `JOIN` (or a second query in some shapes), and EF Core stitches the rows back into objects. `ThenInclude` continues one level deeper: job → device → customer.

Why not always include everything? Because each included collection multiplies the rows the database must send. A job with 5 history rows and 3 payments can produce 15 joined rows for one job. For a single job that is nothing; for a list of 5,000 jobs it would be wasteful. The project includes only what each screen displays.

`Include` also prevents the **N+1 query problem**. Imagine looping over 50 jobs and asking for `job.Device.Customer.FullName` without `Include`. A naive implementation would run one query for the jobs and then one more query per job for the device and customer: 1 + 50 queries. With `Include`, it is one query (or a small fixed number), regardless of the row count.

### Why there are no `Delete` methods

None of the four repositories has a `Delete` method, and none of the screens has a delete button. This is deliberate, not an oversight.

1. **No requirement.** The paper's use cases are add, edit, search, create job, update status, and record payment. There is no "remove customer" use case.
2. **History matters.** A repair shop's records are a log of what happened. Deleting a customer would orphan or erase devices, jobs, payments, and status history. The value of the app is that the past stays visible.
3. **Foreign keys block it anyway.** The mapping uses `.OnDelete(DeleteBehavior.Restrict)` for every relationship. If a delete were attempted, PostgreSQL would refuse while child rows exist. That is a safety net, not a feature.
4. **Fewer ways to lose data.** For a one-PC shop with no backups described in the paper, a delete button is a foot-gun. If a record is wrong, staff can edit it; if a job is cancelled, the status and history record that fact.

If you ever need "archive" behaviour, the safe pattern is a new `is_archived` column and a filter, not `DELETE`.

### How a job and its first history row are saved together

This is the most interesting save in the project. The rule is: **a new job must start with a history row that says `Received` at the same moment.** If the job were saved without it, the timeline would begin empty even though the job existed.

The service builds both objects in memory:

**File: `Services\JobOrderService.cs`**

```csharp
DateTime now = UnspecifiedNow();
var job = new JobOrder
{
    DeviceId = deviceId,
    IssueDescription = issueDescription.Trim(),
    Status = "Received",
    DateReceived = now,
    TotalCost = totalCost
};
job.StatusHistory.Add(new JobStatusHistory
{
    Status = "Received",
    ChangedAt = now
});

try
{
    _jobs.Add(job);
    return SaveResult.Success(job.JobId);
}
```

- `now` is computed once. Both the job's `DateReceived` and the history row's `ChangedAt` use the exact same value, so the timeline and the job agree to the second.
- `new JobOrder { ... }` uses **object initializer** syntax: create the object, then set the listed properties.
- `job.StatusHistory.Add(...)` adds a child to the navigation list. At this moment the child's `JobId` is still `0`, because the job has not been inserted and has no id yet. That is normal.
- `_jobs.Add(job)` calls the repository. The repository does `db.JobOrders.Add(job)` and `db.SaveChanges()`.
- EF Core sees a new `JobOrder` with a new `JobStatusHistory` in its `StatusHistory` collection. It knows the relationship, so it inserts the job first, gets the generated `job_id`, copies that value into the history row's `job_id`, and inserts the history row. Both inserts happen inside one `SaveChanges` call, which runs in a **transaction**: either both rows are written or neither is.
- `job.JobId` is filled in by EF Core after the insert, so `SaveResult.Success(job.JobId)` can return the new id to the screen, which opens the detail page.

Now look at the update path:

```csharp
public void Update(JobOrder job, JobStatusHistory? newHistory = null)
{
    using var db = new RepairTrackContext();
    var existing = db.JobOrders.Find(job.JobId)
        ?? throw new InvalidOperationException("Job order not found.");
    db.Entry(existing).CurrentValues.SetValues(job);
    if (newHistory != null)
    {
        newHistory.JobId = job.JobId;
        db.JobStatusHistories.Add(newHistory);
    }
    db.SaveChanges();
}
```

- `db.JobOrders.Find(job.JobId)` — `Find` first checks the context's local cache, then the database by primary key. It returns the **tracked** row, or `null`.
- `?? throw ...` — the **null-coalescing operator**. If the left side is `null`, evaluate the right side. Here it throws a clear error instead of letting a null reference explode later.
- `db.Entry(existing).CurrentValues.SetValues(job)` — copies every scalar (single-value) property from the object you built onto the tracked database row: `JobId`, `DeviceId`, `IssueDescription`, `Status`, `DateReceived`, `DateReleased`, and `TotalCost`. The key `JobId` is copied too, but both objects already hold the same id, so nothing changes there. It does **not** copy navigation properties such as `Device`, `StatusHistory`, and `Payments`. This is why the service can load a job in one context, mutate it, and pass it to a repository that uses a different context.
- `newHistory != null` — when the caller is `ChangeStatus`, a history row is supplied. When the caller is `UpdateIssue` or `UpdateCost`, it is not.
- `newHistory.JobId = job.JobId` — the new history object is not attached to the job's navigation list here, so its foreign key must be set by hand.
- `db.JobStatusHistories.Add(newHistory)` — marks the history row as a new row to insert.
- `db.SaveChanges()` — one transaction again: the `UPDATE` and the history `INSERT` succeed or fail together.

Why not reuse the same context for load and save? Because each repository method owns its context, as explained in Section 4. The `SetValues` pattern is the bridge that makes this safe: it copies values onto a freshly loaded, tracked row, so EF Core knows exactly which columns changed.

## 7. THE SERVICES LAYER

The `Services\` folder is where the shop's rules live. A screen may decide what to display, but it must not decide what is legal. If a rule lives in a service, every screen gets it for free, and the rule can be tested without opening a window.

There are eight files in this layer:

| File | Kind | Main job |
| --- | --- | --- |
| `CustomerService.cs` | service | Customer validation, add, update, lookup, count. |
| `DeviceService.cs` | service | Device validation, add, update, lookup, serial search. |
| `JobOrderService.cs` | service | Status ladder, job creation, issue/cost edits, balance math. |
| `PaymentService.cs` | service | Payment rules and recording. |
| `DashboardService.cs` | service | Counts and the recent-active list. |
| `SearchService.cs` | service | Mixed customer/device search hits. |
| `IdFormatter.cs` | static helper | Display ids such as `C-00142` and `JO-2026-0148`. |
| `SaveResult.cs` | small result class | "Did it work?", message, new id. |

### `SaveResult`: one small class every save path shares

**File: `Services\SaveResult.cs`**

```csharp
public class SaveResult
{
    public bool Ok { get; init; }
    public string Message { get; init; } = "";
    public int Id { get; init; }

    public static SaveResult Fail(string message)
    {
        return new SaveResult { Ok = false, Message = message };
    }

    public static SaveResult Success(int id = 0)
    {
        return new SaveResult { Ok = true, Id = id };
    }
}
```

- `bool Ok` — `true` when the operation succeeded.
- `string Message` — the human-readable error, empty on success.
- `int Id` — the new row's id, when there is one. Customer and device adds fill it; payment recording does not need it, so it stays `0`.
- `{ get; init; }` — an **init-only property**. It can be set while the object is being created, but not changed afterward. That makes a result object effectively read-only once returned.
- `static SaveResult Fail(...)` and `Success(...)` — **factory methods**. They are the only supported way to build a result, so every failure is shaped the same way.
- `Success(int id = 0)` — the `= 0` is a **default parameter**. A caller that does not care about the id can write `SaveResult.Success()`.

Why return a result instead of throwing exceptions for validation? Because "the name is empty" is an expected, ordinary outcome, not an exceptional crash. The screen checks `result.Ok`, shows `result.Message` in a message box, and stays on the form with the user's typing intact. Exceptions are reserved for truly unexpected failures, and those are caught inside the services and converted to a friendly `Fail`.

### `CustomerService`

**File: `Services\CustomerService.cs`**

| Method | Rule or action | Where the rule lives |
| --- | --- | --- |
| `Add(fullName, phone, address)` | Validates name and phone, trims input, turns blanks into `null`, inserts. | `Add` calls `ValidateName` and `ValidatePhone`. |
| `Update(customerId, ...)` | Same validation, then loads the row and updates it. | `Update` also calls `ValidateName` and `ValidatePhone`. |
| `ValidateName(fullName)` | Name is required; maximum 100 characters after trimming. | `private static ValidateName`. |
| `ValidatePhone(phone)` | Phone is optional; maximum 45 characters after trimming. | `private static ValidatePhone`. |
| `EmptyToNull(value)` | Blank or whitespace becomes `null`; otherwise trimmed text. | `private static EmptyToNull`. |
| `GetAll`, `GetById`, `Search` | Read-only pass-throughs to the repository. | — |
| `DeviceCount(customer)` | `customer.Devices.Count`. | `DeviceCount`. |

The name and phone limits are not arbitrary. They match the SQL columns: `full_name VARCHAR(100)` and `phone VARCHAR(45)`. The service checks first so the user gets a clear message instead of a PostgreSQL error. The database is still the final guard.

Phone is deliberately **not** validated against a format. The paper asks for a phone field, not a specific country format. A shop may type `0917-000-0000`, `(02) 8123-4567`, or an international number. Rejecting anything that is not one exact pattern would be a business decision nobody asked for. The only rule is length.

`EmptyToNull` answers the nullable question from Section 5: the form always sends a `string` (possibly `""`), but the database should store "not provided" as `NULL`, not as an empty string.

### `DeviceService`

**File: `Services\DeviceService.cs`**

| Method | Rule or action | Where the rule lives |
| --- | --- | --- |
| `Add(customerId, type, brand, serial, password)` | Validates, trims, inserts. | `Add` calls `Validate`. |
| `Update(deviceId, ...)` | Same validation, then updates. | `Update` calls `Validate`. |
| `Validate(...)` | Device type required, max 45; serial required, max 45; brand optional, max 45; password optional, max 45. | `private static Validate`. |
| `GetAll`, `GetByCustomer`, `GetById`, `SearchBySerial` | Read-only pass-throughs. | — |

Every limit matches its SQL column (`VARCHAR(45)`). The serial number is required because it is the device's practical identifier; without it, two identical laptops would be indistinguishable. The password is optional because many devices have no lock, and some customers will not share one.

`Validate` takes all four values and returns the **first** error it finds, or `null` for "no error". That is why the form shows one message at a time. It is a simple design: the user fixes the top problem, saves again, and sees the next one if there is another.

### `JobOrderService`: the status ladder and the money

This service holds the most rules. Its centerpiece is the status ladder:

**File: `Services\JobOrderService.cs`**

```csharp
public static readonly string[] StatusSteps =
{
    "Received", "In Repair", "Ready for Pickup", "Completed"
};
```

- `static` — belongs to the class, not to an instance. There is one shared array.
- `readonly` — the variable cannot be reassigned. (The array's contents could still be changed, but the code never does.)
- The order is the business process: a device arrives, gets worked on, becomes ready, then is picked up. The position in this array is the job's progress.

**`GetNextStatus` and `GetPreviousStatus`** use `Array.IndexOf` to find the current position, then return the neighbor:

```csharp
public string? GetNextStatus(string current)
{
    int i = Array.IndexOf(StatusSteps, current);
    if (i < 0 || i >= StatusSteps.Length - 1)
        return null;
    return StatusSteps[i + 1];
}
```

- `Array.IndexOf` returns the zero-based position, or `-1` if the text is not in the array.
- `i < 0` means the current status is unknown.
- `i >= StatusSteps.Length - 1` means the job is already at the last step (`Completed`).
- In both cases there is no next step, so the method returns `null`. The detail screen uses that to disable the forward button.
- `GetPreviousStatus` mirrors it with `i <= 0`, so `Received` has no previous step.

**`ChangeStatus(jobId, newStatus)`** is where the ladder is enforced:

```csharp
int from = Array.IndexOf(StatusSteps, job.Status);
int to = Array.IndexOf(StatusSteps, newStatus);
if (from < 0 || to < 0)
    return SaveResult.Fail("Unknown status.");
if (from == to)
    return SaveResult.Success(jobId);
if (Math.Abs(to - from) != 1)
    return SaveResult.Fail("You can only move one step forward or one step back.");

job.Status = newStatus;
if (newStatus == "Completed")
    job.DateReleased = UnspecifiedNow();
else
    job.DateReleased = null;
```

- `from` and `to` are positions, not strings. Comparing positions is what makes "one step" easy to express.
- Unknown text fails. This is the service's own guard against a typo or a bypassed button.
- `from == to` returns success without writing anything. Clicking a button that targets the current status is a no-op, not an error.
- `Math.Abs(to - from) != 1` is the one-step rule. `Math.Abs` removes the sign, so `+1` (forward) and `-1` (back) both pass; `0`, `2`, and `3` fail. This blocks skipping from `Received` straight to `Completed`, and also blocks jumping back two steps.
- `newStatus == "Completed"` sets `DateReleased` to now. Any other status clears it back to `null`. This keeps the data honest: only a completed job has a release time.
- Then a new `JobStatusHistory` row is created with the new status and the same `UnspecifiedNow()` helper, and `_jobs.Update(job, history)` saves the job and the history row together (Section 6).

Why only one step? The paper describes a status workflow, and the UI is a step tracker. Allowing arbitrary jumps would make the history ambiguous: did the device really skip repair, or did someone click the wrong button? One-step movement keeps the timeline believable. The project decision (recorded in `PROGRESS.md`) is that backward movement is allowed, because mistakes happen; going back also records a history row, so the correction is visible.

**`Create(deviceId, issueDescription, totalCost)`** rules:

| Rule | Code | Message |
| --- | --- | --- |
| Issue cannot be blank. | `string.IsNullOrWhiteSpace(issueDescription)` | "Please describe the issue with the device." |
| Cost cannot be negative. | `totalCost < 0` | "Total cost cannot be negative." |
| New jobs always start at `Received`. | `Status = "Received"` | — |
| New jobs always get a first history row. | `job.StatusHistory.Add(...)` | — |
| A database failure becomes a friendly result. | `catch (Exception)` | "Could not save the job order. Please try again." |

Cost `0` is allowed on purpose. At the counter, staff may not know the price yet. The New Job Order screen labels the field "Total cost (optional)" and treats a blank box as `0`.

**`UpdateCost(jobId, totalCost)`** adds a second money rule:

```csharp
decimal paid = GetTotalPaid(job);
if (totalCost < paid)
    return SaveResult.Fail("Total cost cannot be less than the amount already paid.");
```

- `GetTotalPaid` returns the sum of the job's payments.
- If the new total would be less than what the customer already paid, the app refuses. Otherwise the balance would go negative, which would mean the shop owes the customer money on a repair bill. That may be a real-life refund, but it is not a feature this app supports.
- Negative cost is rejected first, with the same message as `Create`.

**`UpdateIssue(jobId, issueDescription)`** requires a non-blank description, trims it, loads the job, and saves. It does not touch status, cost, or history. Changing the wording of an issue is not a status change, so no history row is added.

**The balance math** is deliberately small:

```csharp
public decimal GetBalance(JobOrder job)
{
    decimal paid = 0;
    foreach (var payment in job.Payments)
        paid += payment.AmountPaid;
    return job.TotalCost - paid;
}

public decimal GetTotalPaid(JobOrder job)
{
    return job.TotalCost - GetBalance(job);
}
```

- `GetBalance` starts at `0`, adds every payment amount, and subtracts the total from the cost. A job costing `₱2,200.00` with a `₱500.00` payment has a balance of `₱1,700.00`.
- `GetTotalPaid` is written as `cost - balance`. Algebraically that is the same as summing the payments, and it guarantees the two numbers always add up to the cost. It relies on `job.Payments` being loaded; every job query that shows money uses `Include(j => j.Payments)`.
- The service does not store a `balance` column. The balance is **derived** from cost and payments. Derived values cannot drift out of sync with their source, which is a major reason the design is sound.

`PaymentService` completes the money rules:

**File: `Services\PaymentService.cs`**

```csharp
if (amount <= 0)
    return SaveResult.Fail("Payment amount must be greater than zero.");

var job = _jobs.GetById(jobId);
if (job == null)
    return SaveResult.Fail("Job order not found.");

decimal balance = _jobService.GetBalance(job);
if (amount > balance)
    return SaveResult.Fail("Payment cannot be more than the remaining balance (" + FormatMoney(balance) + ").");
```

- A zero payment is meaningless, and a negative payment would be a refund disguised as a payment, so both fail.
- The job must exist, because a payment with no job would be an orphan row.
- The payment cannot exceed the remaining balance. Overpaying is blocked here, not in the UI, so every path obeys it.
- `FormatMoney` prints the balance in the error, e.g. `₱1,700.00`, so the user knows the maximum.
- The date comes from the screen's `DateTimePicker`, converted with `DateOnly.FromDateTime(...)`. The service stores it as given; it does not silently replace it with today.

The combination of rules means a job's balance can never go below zero through the app: cost cannot drop below what was paid, and payments cannot exceed the balance.

### `DashboardService`

**File: `Services\DashboardService.cs`**

| Method | Rule | Repository call |
| --- | --- | --- |
| `CountReceived()` | Count jobs with status `Received`. | `CountByStatus("Received")` |
| `CountInRepair()` | Count jobs with status `In Repair`. | `CountByStatus("In Repair")` |
| `CountReadyForPickup()` | Count jobs with status `Ready for Pickup`. | `CountByStatus("Ready for Pickup")` |
| `CountCompletedThisMonth()` | Count jobs completed since the first day of the current month. | `CountCompletedSince(monthStart)` |
| `GetRecentActive()` | Ten newest non-completed jobs. | `GetRecentActive(10)` |

`CountCompletedThisMonth` builds the month start explicitly:

```csharp
DateTime today = DateTime.Now;
DateTime monthStart = new DateTime(today.Year, today.Month, 1);
return _jobs.CountCompletedSince(monthStart);
```

- `new DateTime(year, month, 1)` means "the first day of this month at midnight".
- `CountCompletedSince` filters `Status == "Completed" && DateReleased >= from`.

The audit marks this as a partial match to the paper, because the paper asks for a count per status and the card shows only this month's completions. The project decision is to keep the current-month behaviour; this guide documents the code as it is, not an alternative. The card subtitle says "This month", so the screen is at least honest about what the number means.

### `SearchService`: one box, two tables

**File: `Services\SearchService.cs`**

`SearchHit` is a small class for one dropdown row:

| Property | Meaning | Example |
| --- | --- | --- |
| `Kind` | What was found. | `Customer` or `Device` |
| `Id` | The row id, used for navigation. | `42` |
| `Title` | Main text. | `Test Customer` |
| `Subtitle` | Supporting text. | `0917-000-0000  C-00042` |

`ToString()` decides what the dropdown draws. It joins `Kind`, `Title`, and `Subtitle` with spaces and a middle dot. `ListBox` calls `ToString()` automatically for each item, so no custom drawing code is needed.

`Search(text)`:

- Returns an empty list for blank input.
- Trims the text.
- Asks `CustomerRepository.Search` for customer hits (name or phone).
- Asks `DeviceRepository.SearchBySerial` for device hits (serial).
- Builds one `SearchHit` per row.

It does **not** search addresses, and it does not search job ids or issue text. That matches the wireframe note: the one search bar searches customer name, phone, or device serial. A job is reached through its customer or device.

The limit of 20 per repository is a UI safeguard. A search for `a` on a large database could otherwise return thousands of rows and freeze the dropdown.

### `IdFormatter`: how display ids are built

**File: `Services\IdFormatter.cs`**

```csharp
public static class IdFormatter
{
    public static string JobId(int jobId, DateTime dateReceived)
    {
        return $"JO-{dateReceived.Year}-{jobId:D4}";
    }

    public static string CustomerId(int customerId)
    {
        return $"C-{customerId:D5}";
    }
}
```

- `$"JO-{dateReceived.Year}-{jobId:D4}"` — an interpolated string. `dateReceived.Year` is the four-digit year. `{jobId:D4}` is a **format specifier**: `D` means decimal, `4` means pad with leading zeros to at least four digits.
- So job `148` received in `2026` becomes `JO-2026-0148`. Job `7` becomes `JO-2026-0007`.
- `{customerId:D5}` pads to five digits, so customer `142` becomes `C-00142` and customer `1` becomes `C-00001`.
- These are **display ids**. The database still stores plain integers. The formatted text is rebuilt every time it is shown, which is why changing the format is a one-file change.
- The year comes from `dateReceived`, not from today. A job created in December 2026 and viewed in January 2027 keeps its `JO-2026-...` id. That is the correct behaviour for a record: the id reflects when the job started.
- One subtlety: the padding is a minimum, not a maximum. Job `12345` would display as `JO-2026-12345`, not an error. The same is true for a customer number above `99999`.

### Where the UI checks and the service checks overlap

Some checks appear twice, on purpose:

- `JobOrderNewScreen.Save` parses the cost text and rejects a negative or non-numeric value before calling the service.
- `JobOrderService.Create` checks `totalCost < 0` again.
- `JobOrderDetailScreen.SaveCost` parses money and rejects a negative value.
- `JobOrderService.UpdateCost` checks it again.

This is not a mistake. The UI check exists to give immediate, field-level feedback and to handle text that is not a number at all (`decimal.TryParse`). The service check exists because a service must be correct no matter who calls it. If a future screen forgot the UI check, the rule would still hold. The service is the authority; the UI is a convenience.

## 8. THE UI LAYER

### The two WinForms building blocks

This app uses **Windows Forms** (WinForms), the older but very approachable desktop UI toolkit that ships with .NET. Two base classes matter:

- **`Form`** — a top-level window with a title bar, minimize/maximize/close buttons, and its own place on the taskbar. The app has one real `Form`: `MainForm`. (`Form1` is an unused leftover.)
- **`UserControl`** — a reusable rectangular piece of UI that lives *inside* a form. Every screen in `Presentation\` except `MainForm` is a `UserControl`. A `UserControl` cannot open by itself; it needs a host.

That is why the app has one window and many screens. `MainForm` is the shell, and each `UserControl` is a page that gets swapped into the shell's content area.

A **control** is any visible widget: `Label`, `TextBox`, `Button`, `Panel`, `DataGridView`, and so on. Controls form a **tree**: a form contains panels, panels contain labels and buttons. Each control has a `Parent` and a `Controls` collection.

An **event** is a notification that something happened: a click, a key press, a resize, a focus change. In C#, you attach a **handler** with `+=`. For example, `save.Click += (s, e) => Save();` means "when this button is clicked, run the `Save` method". The `(s, e) => ...` is a **lambda**: an inline function. `s` is the sender (the button), `e` is the event arguments.

### Screens are built in code, not in the designer

Visual Studio normally gives you a drag-and-drop designer that writes a hidden `*.Designer.cs` file. Only `Form1` uses that style. Every real screen builds its controls in a method called `BuildUi()`, called from its constructor:

```csharp
public CustomersScreen()
{
    BuildUi();
    LoadRows();
}
```

- `BuildUi()` creates the header, buttons, grid, and panels.
- `LoadRows()` asks the service for data and fills the grid.

Why build in code? Because the layout is dynamic: columns are added in a loop of statements, rows depend on database data, and the header's right-side buttons shift when the window resizes. Hand-written code is also easy to read in a study guide: everything that shapes the screen is in one file, in order. The trade-off is that you cannot drag things around in a designer.

### `Dock`: how the layout works without coordinates

WinForms can position controls with absolute `Location` and `Size`, but that breaks when the window resizes. The better tool is **`Dock`**, which glues a control to an edge of its parent:

| `Dock` value | Meaning |
| --- | --- |
| `DockStyle.Top` | Stick to the top edge, full width, keep the given `Height`. |
| `DockStyle.Bottom` | Stick to the bottom edge, full width. |
| `DockStyle.Left` | Stick to the left edge, full height, keep the given `Width`. |
| `DockStyle.Right` | Stick to the right edge, full height. |
| `DockStyle.Fill` | Take all space that is left after the other docked controls. |

The tricky part for beginners is **order**. WinForms lays out docked controls in the reverse of the parent's `Controls` order: the control added **last** is positioned **first**, and each one claims its edge from the space that is still free. The practical rule for this codebase is:

> Add the `Fill` control first, then the edge-docked controls after it. The last one you add docks first and claims its edge first.

`MainForm.BuildUi` follows that rule:

```csharp
Controls.Add(_content);
Controls.Add(_topBar);
Controls.Add(_sidebar);
Controls.Add(_resultsPanel);
_resultsPanel.BringToFront();
```

- `_sidebar` is `Dock = Left`. It was added last, so it docks first: it takes a 200-pixel column down the **full height** of the form's left edge.
- `_topBar` is `Dock = Top`. It docks second, so it takes a 60-pixel strip across the top of the space that is left, which is the area to the **right** of the sidebar.
- `_content` is `Dock = Fill`. It was added first, so it docks last and gets whatever space remains, i.e. below the top bar and to the right of the sidebar.
- `_resultsPanel` is a floating panel with a fixed size and a `Location`, not docked. It is used as the search dropdown and needs to sit on top of other controls, so `BringToFront()` raises it in the z-order (the stacking order). New controls are added at the back of the z-order, which is why the call is needed.
- The visual result: a fixed sidebar down the left edge for the whole height, a top bar to its right, and the content area below the top bar.

The same pattern repeats on every screen. For example, `CustomerDetailScreen.BuildUi` adds, in order: `jobPanel` (`Fill`), a spacer (`Top`), `jobHeader` (`Top`), `devicePanel` (`Top`), a spacer, `deviceHeader`, a spacer, `info`, and finally `header` (`Top`). The header was added last, so it docks first and sits at the very top. `info` was added next-to-last, so it docks second and sits just below the header. That pattern continues downward, and `jobPanel` (`Fill`, added first) takes whatever height remains.

A `TableLayoutPanel` is the other layout tool used here. It divides space into rows and columns by percentage:

```csharp
var columns = new TableLayoutPanel
{
    Dock = DockStyle.Fill,
    ColumnCount = 2,
    RowCount = 1,
    BackColor = Ui.WindowBackground
};
columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 58));
columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 42));
```

- Two columns, one row.
- The first column takes 58% of the width, the second 42%. These are the left (issue + history) and right (money + payments) panels of the Job Order Detail screen.
- Because the panel is docked `Fill`, it resizes with the window and the percentages are recalculated. This is how the two-column layout survives a resize.

### The 112-pixel tracker wrapper

`JobOrderDetailScreen` has a subtle layout detail worth understanding, because it was a real bug:

```csharp
var trackerWrap = new Panel { Dock = DockStyle.Top, Height = 112, BackColor = Ui.PanelBackground, Padding = new Padding(16, 8, 16, 8) };
_tracker.Dock = DockStyle.Top;
_tracker.Height = 48;
...
var statusBar = new Panel { Dock = DockStyle.Top, Height = 48, BackColor = Ui.PanelBackground };
```

- The wrapper is 112 pixels tall.
- Its padding is 8 pixels on the top and 8 on the bottom, so the **client area** left for children is `112 - 8 - 8 = 96` pixels.
- Inside, the tracker is 48 pixels and the status bar is 48 pixels: `48 + 48 = 96`.
- The math now fits exactly. An earlier version used a height of 88, which left only 72 pixels of client space for 96 pixels of children. The status buttons were clipped at the bottom. The fix was to raise the wrapper to 112, and the comment in the audit records that number.
- `_tracker.Resize += ...` re-draws the step boxes whenever the tracker changes width, so the four status steps stay evenly spread.

This is a good example of why `Dock` plus fixed heights needs arithmetic. `Dock` does not shrink children to fit; children keep their requested heights and can overflow or be clipped.

### How `MainForm` switches screens

`MainForm.ShowScreen` is the single place where pages are swapped:

```csharp
public void ShowScreen(UserControl screen)
{
    foreach (Control old in _content.Controls.Cast<Control>().ToList())
        old.Dispose();
    screen.Dock = DockStyle.Fill;
    _content.Controls.Add(screen);
    HideResults();
}
```

- `_content` is the fill panel that holds the current page.
- `_content.Controls.Cast<Control>().ToList()` makes a copy of the current children as a list. The copy matters: you cannot safely modify a collection while looping over it directly. `.Cast<Control>()` converts the untyped collection to `IEnumerable<Control>`, and `.ToList()` snapshots it.
- `old.Dispose()` releases the old screen and every control inside it. Disposing frees native Windows handles and unsubscribes events. Without it, repeatedly opening screens would leak resources.
- `screen.Dock = DockStyle.Fill;` makes the new page fill the content area.
- `_content.Controls.Add(screen);` puts it in the tree, which makes it visible.
- `HideResults();` closes the search dropdown, because the result it pointed at may no longer be relevant.

Screens do not hold a reference to `MainForm`. Instead they call a helper in `Ui`:

```csharp
public static void Open(Control from, UserControl screen)
{
    if (from.FindForm() is MainForm main)
        main.ShowScreen(screen);
}
```

- `from` is any control on the current screen, usually `this` (the `UserControl` itself).
- `FindForm()` walks up the parent chain until it finds the containing `Form`. This is why a deeply nested button can still navigate: the helper starts from the button's screen and climbs to `MainForm`.
- `is MainForm main` is **pattern matching**: if the form is a `MainForm`, assign it to `main`.
- If no `MainForm` is found (for example, a screen shown in a test harness), the method silently does nothing. That is a safe no-op rather than a crash.

Navigation is therefore **replace**, not stack. There is no back-stack in the framework; each screen that offers a Back button explicitly creates the screen it wants to return to. That is why `DeviceDetailScreen`'s Back button constructs `new CustomerDetailScreen(device.CustomerId)` rather than calling a generic "go back". The trade-off is a little repetition, but the destination is always explicit and cannot surprise you.

### What `Ui.cs` contains

`Ui` is a `static class`: a container for shared constants and helper methods, never instantiated. It is the closest thing this project has to a design system.

**1. Palette.** About 40 `Color` fields built with `ColorTranslator.FromHtml("#2563eb")`. A **hex color** is `#RRGGBB`: two hex digits each for red, green, and blue. The palette groups into:

- Backgrounds: `WindowBackground`, `PanelBackground`, `TableBackground`, `TableRowAlternate`, `FooterBackground`, `DisabledBackground`.
- Text: `TextPrimary`, `TextDefault`, `TextSecondary`, `TextMuted`, `TextPlaceholder`, `TextOnPrimary`.
- Brand: `Primary`, `PrimaryHover`, `PrimaryDark`, `PrimaryLight`, `PrimarySubtle`, `Link`.
- Status colors: `StatusReceivedBack`/`Text`, `StatusRepairBack`/`Text`, `StatusReadyBack`/`Text`, `StatusCompletedBack`/`Text`.
- Money: `Positive` (green) and `BalanceDue` (amber). `BalanceColor` picks one based on whether the balance is above zero.
- Icons, borders, focus ring, offline dot, shadows, and success colors.

Because every screen uses these names, changing `Primary` once changes every primary button in the app.

**2. Fonts.** `TitleFont` (18 pt bold), `HeadingFont` (14 pt bold), `SectionFont` (12 pt bold), `BodyFont` (10 pt), `SubtitleFont` (9 pt), `SmallFont` (8 pt), plus card, grid-header, and status fonts. All use `Segoe UI`, the standard Windows UI font. Sizes are in **points**, a typographic unit, not pixels.

**3. Icons.** The `const string` fields `Home`, `People`, `Document`, `Search`, `Add`, `Edit`, `Eye`, `Check`, `Repair`, `Package`, `Back`, `Lock`, and `Wallet` hold Unicode code points from the **Segoe Fluent Icons** font (with **Segoe MDL2 Assets** as a fallback on older Windows). A code point such as `\uE80F` is a single character in that font that draws a house. `GetIconFamily()` scans the installed fonts once and caches the result in `_iconFamily`, so the scan does not repeat for every icon.

`IconBitmap(glyph, color, size)` draws the glyph onto a transparent `Bitmap` so it can be used as a button `Image`. `IconLabel` returns a `Label` showing the glyph. `IconBadge` returns a rounded-ish colored square with the glyph centered, used on the dashboard cards.

**4. Inputs and buttons.** `Input(width)` creates a consistently styled `TextBox`. `PrimaryButton` creates a blue button with a hover color; `SecondaryButton` creates a white button with a border. Both accept an optional icon and attach focus styling.

**5. `Header(title, subtitle, params Button[] rightButtons)`.** Builds a 64-pixel panel with a title and subtitle on the left and any number of buttons on the right. The `params` keyword lets callers pass zero, one, or many buttons without building an array. The `Resize` handler positions the buttons from right to left, so they stay pinned to the right edge when the window grows.

**6. `Grid()`.** Creates the standard read-only table with:

- `ReadOnly = true` and `AllowUserToAddRows = false` — staff cannot type into the grid or add a blank row.
- `SelectionMode = FullRowSelect` and `MultiSelect = false` — one row at a time.
- `AutoSizeColumnsMode = Fill` — columns share the width.
- Alternating row colors and a custom header style.
- A `CellFormatting` handler that colors `status` cells by status and `balance` cells by amount.
- `CellMouseEnter`/`MouseLeave` handlers that paint a hover highlight.

Why `CellFormatting` instead of coloring rows when they are added? Because the grid may repaint many times. Formatting is a **pure function of the cell's value**, so it always reapplies correctly after sorting, scrolling, or resizing. It also keeps the row-building code in each screen short: the screen only supplies text, and `Ui.Grid` decides how status and balance look.

**7. Small helpers.**

- `TryParseMoney(text, out decimal amount)` strips the peso sign `₱` and commas, then parses with `InvariantCulture`. This lets a user type `₱1,500.00`, `1500`, or `1,500.00`. `InvariantCulture` means "do not use the machine's local number format", which avoids surprises with decimal commas.
- `SelectedId(grid)` returns the `Tag` of the selected row only when exactly one row is selected. It is how "Edit Selected" finds its target.
- `FieldLabel`, `RequiredMark`, and `AddCaption` build the caption plus red asterisk pattern used on forms.
- `ShowPassword(password)` shows the device password in a message box, or a friendly "No password is stored" message.
- `DeviceTitle(type, brand)` returns `"Lenovo Laptop"` or just `"Laptop"` when the brand is blank.
- `Money(amount)` returns `"₱" + amount.ToString("#,##0.00")`. The format string `#,##0.00` adds thousands separators and always shows two decimals.
- `StatusBack` and `StatusFore` map a status string to its background and text colors, with a `switch` expression. The `_ =>` arm is the fallback for an unknown value.

### The `Tag` trick

A `DataGridView` stores display text, not objects. When a row shows `JO-2026-0148`, the grid does not know that the database id is `148`. The project stores the id in the row's `Tag`:

```csharp
int row = _grid.Rows.Add(
    IdFormatter.JobId(job.JobId, job.DateReceived),
    job.Device.Customer.FullName,
    ...
);
_grid.Rows[row].Tag = job.JobId;
```

Later, a click handler reads it back:

```csharp
private void OpenJob(int rowIndex)
{
    if (rowIndex < 0)
        return;
    if (_grid.Rows[rowIndex].Tag is int jobId)
        Ui.Open(this, new JobOrderDetailScreen(jobId));
}
```

- `Tag` is a general-purpose `object` slot on every WinForms control. It exists precisely for this kind of "extra data" attachment.
- `is int jobId` both checks the type and extracts the value, so no cast is needed.
- `rowIndex < 0` guards against clicks on the header row, where the index is `-1`.

After loading rows, several screens call `_grid.ClearSelection(); _grid.CurrentCell = null;`. Without that, WinForms auto-selects the first row, and "Edit Selected" would silently edit row one even though the user never clicked. Clearing the selection makes "select something first" honest.

### A screen asks a service for data

Every screen follows the same shape:

1. Declare the service it needs as a field: `private readonly CustomerService _customers = new();`
2. In `BuildUi`, create controls and attach handlers.
3. In a `Load...` method, call the service, loop over the returned list, and add one grid row per object.
4. In a click handler, call a service method, check `result.Ok`, show `result.Message` if it failed, and navigate only on success.

Example from `CustomersScreen`:

```csharp
private void LoadRows()
{
    _grid.Rows.Clear();
    foreach (var customer in _customers.GetAll())
    {
        int row = _grid.Rows.Add(
            IdFormatter.CustomerId(customer.CustomerId),
            customer.FullName,
            customer.Phone ?? "",
            customer.Address ?? "",
            _customers.DeviceCount(customer).ToString());
        _grid.Rows[row].Tag = customer.CustomerId;
    }
    _grid.ClearSelection();
    _grid.CurrentCell = null;
}
```

- `_grid.Rows.Clear()` removes the previous rows before a reload.
- `_customers.GetAll()` runs the full path: service → repository → EF Core → PostgreSQL.
- `customer.Phone ?? ""` uses the **null-coalescing operator**: if `Phone` is `null`, use an empty string so the grid shows a blank cell rather than the word "null".
- `_customers.DeviceCount(customer).ToString()` converts the count to text, because a grid cell holds text.
- `Tag` stores the raw integer id for navigation.

Notice what is **not** here: no SQL, no `RepairTrackContext`, no `SaveChanges`. The screen knows only the service and the display model. That is the layered architecture doing its job.

### The debounced search bar

Typing in the top search box does not query the database on every keystroke. `MainForm` uses a `System.Windows.Forms.Timer`:

```csharp
private readonly System.Windows.Forms.Timer _searchTimer = new() { Interval = 250 };

_search.TextChanged += (s, e) =>
{
    _searchTimer.Stop();
    _searchTimer.Start();
};
...
_searchTimer.Tick += (s, e) =>
{
    _searchTimer.Stop();
    RunSearch();
};
```

- Every keystroke calls `Stop()` then `Start()`, which resets the 250-millisecond countdown.
- The search only runs after the user pauses for 250 ms. This is called **debouncing**: collapsing a burst of events into one action.
- The timer's `Tick` fires once, stops itself, and calls `RunSearch`.

This matters because `RunSearch` is synchronous: it blocks the UI thread while the database works. On a small database the pause is tiny, but firing it on every character would multiply the work by the length of the search phrase.

Keyboard behaviour is also handled:

- `Down` moves focus into the result list and selects the first hit.
- `Enter` opens the selected hit.
- `Escape` hides the dropdown.
- Clicking a result opens it. Clicking the form or the content area hides the dropdown.

`RunSearch` adds a literal item `"No matching customers or devices."` when there are no hits. That item is a `string`, not a `SearchHit`, so `OpenSelectedResult`'s `is not SearchHit hit` check refuses to navigate on it. A neat little type check instead of a special-case flag.

### Every screen at a glance

| Screen (file) | What it shows | Services it calls | Where it can navigate |
| --- | --- | --- | --- |
| `MainForm.cs` | Shell: sidebar, top search bar, result dropdown, content panel. | `SearchService.Search` | Dashboard, Customers, Job Orders; Customer Detail or Device Detail from a search hit. |
| `DashboardScreen.cs` | Four status cards and a recent-active jobs table. | `DashboardService` counts and recent list, `JobOrderService.GetBalance`, `IdFormatter`. | New Job Order; Job Order Detail from a row. |
| `CustomerScreen.cs` (`CustomersScreen`) | Customer list: id, name, phone, address, device count. | `CustomerService.GetAll`, `DeviceCount`, `IdFormatter`. | Add/Edit Customer; Customer Detail from a row. |
| `CustomerEditScreen.cs` | Add or edit a customer; when editing, also list and manage that customer's devices. | `CustomerService.Add`/`Update`/`GetById`, `DeviceService.GetByCustomer`. | After add: itself with the new id; after edit: Customer Detail; Cancel: Customer Detail or Customers; Add/Edit Device; Device Detail from a device row. |
| `CustomerDetailScreen.cs` | One customer's phone, address, devices, and full job history. | `CustomerService.GetById`, `DeviceService.GetByCustomer`, `JobOrderService.GetByCustomer` and `GetBalance`, `IdFormatter`. | Customers; Edit Customer; Add Device; Device Detail; Job Order Detail. |
| `DeviceEditScreen.cs` | Add or edit one device for a customer. | `CustomerService.GetById` (owner name), `DeviceService.GetById`/`Add`/`Update`. | Depends on `AfterDeviceSave`: Customer Edit, Customer Detail, or Device Detail. |
| `DeviceDetailScreen.cs` | Device type, brand, serial, owner link, password button, job history. | `DeviceService.GetById`, `JobOrderService.GetByDevice` and `GetBalance`, `IdFormatter`. | Customer Detail (Back and owner link); Edit Device; New Job Order for this device; Job Order Detail from a row. |
| `JobOrderScreen.cs` (`JobOrdersScreen`) | All jobs with a status filter: id, customer, device, status, received, cost, balance. | `JobOrderService.GetAll(selected)` and `GetBalance`, `IdFormatter`. | New Job Order; Job Order Detail from a row. |
| `JobOrderNewScreen.cs` | Create a job: device dropdown, required issue, optional cost; shows an empty state when no devices exist. | `DeviceService.GetAll`, `JobOrderService.Create`. | After create: Job Order Detail; Cancel: Job Orders or Device Detail; empty state: Customers. |
| `JobOrderDetailScreen.cs` | Step tracker, step back/forward buttons, editable issue, status history, editable cost, total paid, balance, payment list, record payment. | `JobOrderService.GetById`/`GetNextStatus`/`GetPreviousStatus`/`ChangeStatus`/`UpdateIssue`/`UpdateCost`/`GetBalance`/`GetTotalPaid`, `PaymentService.Record`, `IdFormatter`. | Job Orders (Back); nothing else. |
| `PlaceholderScreen.cs` | A "coming soon" label. | None. | None. Unused leftover. |

That table is also a map of the app's navigation graph. The only cycles are intentional: Customer Detail ↔ Device Detail ↔ Job Order Detail, and the list screens back to their own detail pages. There is no hidden global router; every arrow is a `Ui.Open(this, new SomeScreen(...))` call in a click handler.

## 9. FOLLOW-THE-FLOW TRACES

These traces follow real methods in the order they run. The sample data is invented and safe to reuse:

| Thing | Sample value |
| --- | --- |
| Customer | `Test Customer`, phone `0917-000-0000`, address `12 Sample Street, Sample City` |
| Customer id | `142`, displayed as `C-00142` |
| Device | `Laptop`, brand `DemoBrand`, serial `DEMO-SN-0100`, password `demo-pass-10` |
| Device id | `57` |
| Job | issue `Screen flickers after login`, cost `₱2,500.00` |
| Job id | `42`, received in 2026, displayed as `JO-2026-0042` |

The actual numbers your database assigns will differ. The shape of the flow is what matters.

---

### a. Add a customer

Starting point: the Customers screen, or the sidebar's Customers button.

1. **`Presentation\MainForm.cs` > `MakeMenuButton` click handler** — calls `ShowScreen(new CustomersScreen())` and highlights the sidebar button.
2. **`Presentation\CustomerScreen.cs` > constructor** — runs `BuildUi()` to create the header and grid, then `LoadRows()` to list existing customers.
3. **`Presentation\CustomerScreen.cs` > Add button handler** — `Ui.Open(this, new CustomerEditScreen())`. No id is passed, so the screen is in Add mode.
4. **`Presentation\CustomerEditScreen.cs` > constructor** — stores `_customerId = null`, calls `BuildUi()`. Because `_customerId` is null, it does **not** call `LoadCustomer()` and does **not** build the device section. The title is "Add Customer".
5. Staff types `Test Customer`, `0917-000-0000`, and the address, then clicks **Save**.
6. **`Presentation\CustomerEditScreen.cs` > `Save()`** — since `_customerId == null`, it calls `_customers.Add(_name.Text, _phone.Text, _address.Text)`.
7. **`Services\CustomerService.cs` > `Add`** — calls `ValidateName("Test Customer")`. It is not blank and is 13 characters, so it returns `null` (no error).
8. **`CustomerService.Add`** — calls `ValidatePhone("0917-000-0000")`. It is 13 characters, under 45, so it returns `null`.
9. **`CustomerService.Add`** — builds `new Customer { FullName = "Test Customer", Phone = "0917-000-0000", Address = "12 Sample Street, Sample City" }`. `EmptyToNull` keeps both optional values because they are not blank, and trims them.
10. **`CustomerService.Add`** — calls `_customers.Add(customer)` inside a `try`.
11. **`Data\Repositories\CustomerRepository.cs` > `Add`** — creates a `RepairTrackContext`, calls `db.Customers.Add(customer)`, then `db.SaveChanges()`.
12. **EF Core + Npgsql** — emits an `INSERT INTO customers (full_name, phone, address) VALUES (...) RETURNING customer_id`.
13. **PostgreSQL** — writes the row, and the `SERIAL` default assigns `customer_id = 142`.
14. **EF Core** — copies `142` back into `customer.CustomerId`, so the in-memory object now knows its own id.
15. **`CustomerRepository.Add`** — returns; `using var db` disposes the context and returns the connection to the pool.
16. **`CustomerService.Add`** — returns `SaveResult.Success(142)`.
17. **`CustomerEditScreen.Save`** — sees `result.Ok == true` and calls `Ui.Open(this, new CustomerEditScreen(142))`. The app stays on Edit Customer, now in edit mode, so staff can immediately add the customer's device. This is a deliberate project decision recorded in `PROGRESS.md`.
18. **`CustomerEditScreen` > constructor (second run)** — `_customerId = 142`, so `LoadCustomer()` runs. It calls `_customers.GetById(142)` → `CustomerRepository.GetById` → `SELECT ... FROM customers ... WHERE customer_id = 142` with `Include(c => c.Devices)`. The name, phone, and address boxes are filled. `BuildDeviceSection()` also runs and `LoadDevices()` shows an empty device table.

**If validation fails:** suppose the name box is empty. Step 7 returns the string `"Please enter the customer's full name."`, `Add` returns `SaveResult.Fail(...)`, and no repository call is made, so PostgreSQL is never contacted. `Save` shows a `MessageBox` titled "Please check the form" with that text, then `return`s. The form keeps everything the user typed so nothing is lost. The same happens for a name over 100 characters and a phone over 45 characters. If the database itself fails (for example the connection drops between the check and the insert), the `catch` in `Add` returns `"Could not save the customer. Please try again."`

---

### b. Add a device to a customer

Starting point: Customer Detail or Edit Customer for customer `142`.

1. **`Presentation\CustomerDetailScreen.cs` > Add Device button handler** — `Ui.Open(this, new DeviceEditScreen(_customerId, null, AfterDeviceSave.CustomerDetail))`. The `null` means "new device"; the enum says where to return after saving.
   (From `CustomerEditScreen`, the same button passes `AfterDeviceSave.CustomerEdit` instead.)
2. **`Presentation\DeviceEditScreen.cs` > constructor** — stores `_customerId = 142`, `_deviceId = null`, `_afterSave`, then `BuildUi()`.
3. **`DeviceEditScreen.BuildUi`** — calls `_customers.GetById(142)` to get the owner's name, so the subtitle can read "For Test Customer. Serial number is required." It creates four inputs: device type, brand, serial number, password.
4. Staff types `Laptop`, `DemoBrand`, `DEMO-SN-0100`, `demo-pass-10`, then clicks **Save**.
5. **`DeviceEditScreen.Save`** — because `_deviceId == null`, calls `_devices.Add(142, "Laptop", "DemoBrand", "DEMO-SN-0100", "demo-pass-10")`.
6. **`Services\DeviceService.cs` > `Add`** — calls `Validate(...)`:
   - device type is not blank and is 6 characters (max 45) → pass;
   - serial is not blank and is 11 characters (max 45) → pass;
   - brand is 9 characters (max 45) → pass;
   - password is 12 characters (max 45) → pass.
   `Validate` returns `null`.
7. **`DeviceService.Add`** — builds `new Device { CustomerId = 142, DeviceType = "Laptop", Brand = "DemoBrand", SerialNumber = "DEMO-SN-0100", Password = "demo-pass-10" }`.
8. **`DeviceService.Add`** — calls `_devices.Add(device)`.
9. **`Data\Repositories\DeviceRepository.cs` > `Add`** — opens a context, `db.Devices.Add(device)`, `SaveChanges()`.
10. **EF Core + Npgsql** — `INSERT INTO devices (customer_id, device_type, brand, serial_number, password) VALUES (142, ...) RETURNING device_id`.
11. **PostgreSQL** — inserts the row and assigns `device_id = 57`. The `customer_id` foreign key is satisfied because customer `142` exists.
12. **`DeviceRepository.Add`** — returns; the context is disposed.
13. **`DeviceService.Add`** — returns `SaveResult.Success(57)`.
14. **`DeviceEditScreen.Save`** — computes `int deviceId = _deviceId ?? result.Id;`. Since `_deviceId` is null, it uses `57`.
15. **`DeviceEditScreen.GoBack(57)`** — switches on `_afterSave`:
    - `CustomerEdit` → `new CustomerEditScreen(142)`, which reloads the customer and its device grid. The new device now appears.
    - `CustomerDetail` → `new CustomerDetailScreen(142)`, which reloads the device list and job history.
    - `DeviceDetail` (only used when editing an existing device) → `new DeviceDetailScreen(57)`.
16. **Whichever screen opens** — its constructor calls the relevant services and repaints with the new device included. There is no in-place refresh; the whole screen is rebuilt, which guarantees fresh data.

**If validation fails:** a blank serial number makes `Validate` return `"Please enter the device serial number."`. `Add` returns `SaveResult.Fail(...)`, no repository call happens, and `Save` shows the message and returns. Typing 46 characters into the brand does the same with `"Brand is too long (maximum 45 characters)."` The form stays open with the typed values. If the insert fails because the customer was deleted in the meantime, the `catch` returns `"Could not save the device. Please try again."`

---

### c. Create a new job order

Starting point: **New Job Order** from the Dashboard, the Job Orders screen, or Device Detail (which pre-selects the device).

1. **Entry handler** — Dashboard and Job Orders call `Ui.Open(this, new JobOrderNewScreen())` with no device. Device Detail calls `Ui.Open(this, new JobOrderNewScreen(_deviceId))`, so `_deviceId = 57`.
2. **`Presentation\JobOrderNewScreen.cs` > constructor** — stores `_deviceId`, configures the issue box as multi-line, calls `BuildUi()`, then `LoadDevices()`.
3. **`JobOrderNewScreen.BuildUi`** — creates the header with **Cancel** and **Create job**, a form panel, a device `ComboBox`, the issue `TextBox`, and the cost `TextBox`. Captions mark Device and Issue as required; cost is labelled optional.
4. **`JobOrderNewScreen.LoadDevices`** — calls `_devices.GetAll()` → `DeviceRepository.GetAll` → `SELECT ... FROM devices` with `Include(d => d.Customer)`, ordered by customer name then serial. For each device it creates a private `DeviceChoice` object whose `ToString()` returns `"Test Customer  —  DemoBrand Laptop  (DEMO-SN-0100)"`. That text is what the dropdown displays. If `_deviceId` matches, that item is selected.
5. **Empty-state branch** — if `devices.Count == 0`, `ShowEmptyState()` disables the save button and all inputs, clears the form panel, and shows "No devices yet", an explanation, and a **Go to Customers** button. This prevents the dead end where a user fills a form that can never be saved. With our sample data there is at least one device, so this branch is skipped.
6. Staff picks the device, types `Screen flickers after login`, leaves cost blank or types `2,500.00`, then clicks **Create job**.
7. **`JobOrderNewScreen.Save`** — checks `_deviceList.SelectedItem is DeviceChoice choice`. If not, shows "Please select a device." and returns.
8. **`JobOrderNewScreen.Save`** — if the cost box is not blank, calls `Ui.TryParseMoney`. `"2,500.00"` becomes `2500.00m`. If parsing fails or the value is negative, it shows "Enter a valid total cost, or leave it blank." and returns. If the box is blank, `cost` stays `0`.
9. **`JobOrderNewScreen.Save`** — calls `_jobs.Create(57, "Screen flickers after login", 2500.00m)`.
10. **`Services\JobOrderService.cs` > `Create`** — `string.IsNullOrWhiteSpace(issueDescription)` is false; `totalCost < 0` is false. It computes `now = UnspecifiedNow()`.
11. **`JobOrderService.Create`** — builds the job: `DeviceId = 57`, `IssueDescription = "Screen flickers after login"`, `Status = "Received"`, `DateReceived = now`, `TotalCost = 2500.00m`.
12. **`JobOrderService.Create`** — `job.StatusHistory.Add(new JobStatusHistory { Status = "Received", ChangedAt = now })`. The history row's `JobId` is still `0`; EF Core will fill it.
13. **`JobOrderService.Create`** — calls `_jobs.Add(job)`.
14. **`Data\Repositories\JobOrderRepository.cs` > `Add`** — `db.JobOrders.Add(job)` marks the job and the child history row as new, then `SaveChanges()`.
15. **EF Core + Npgsql, one transaction** — inserts the job (`INSERT INTO job_orders ... RETURNING job_id`), gets `job_id = 42`, copies `42` into the history row's `job_id`, then inserts the history row. If either insert fails, both are rolled back.
16. **`JobOrderRepository.Add`** — returns; the context is disposed.
17. **`JobOrderService.Create`** — returns `SaveResult.Success(42)`.
18. **`JobOrderNewScreen.Save`** — sees `Ok` and calls `Ui.Open(this, new JobOrderDetailScreen(42))`.
19. **`Presentation\JobOrderDetailScreen.cs` > constructor** — stores `_jobId = 42`, configures the issue box, calls `BuildUi()` and `LoadJob()`.
20. **`JobOrderDetailScreen.LoadJob`** — calls `_jobs.GetById(42)` → `JobOrderRepository.GetById` with `Include(j => j.Device).ThenInclude(d => d.Customer)`, `Include(j => j.StatusHistory)`, and `Include(j => j.Payments)`. One job, one device, one customer, one history row, zero payments.
21. **`LoadJob`** — `BuildHeader` creates the title `JO-2026-0042` from `IdFormatter.JobId(42, DateReceived)` and the subtitle `Test Customer · DemoBrand Laptop · DEMO-SN-0100 · received Nov 17, 2026`. The Password button is wired to `Ui.ShowPassword(job.Device.Password)`.
22. **`LoadJob`** — `LayoutSteps(0, 4)` draws the tracker with `Received` active and the other three grey. `FillStatusButtons("Received")` disables **Step back** and labels the forward button **Move to In Repair**.
23. **`LoadJob`** — fills the issue and cost boxes, computes `paid = 0` and `balance = 2500.00`, shows `Total paid ₱0.00` and `Balance ₱2,500.00` in the balance-due color, adds one history row (`Received`, the formatted `ChangedAt`), and leaves the payment grid empty.

**If validation fails:** a blank issue makes `Create` return `"Please describe the issue with the device."`; `Save` shows it and returns before any repository call. A negative cost is caught by `Ui.TryParseMoney` plus the `cost < 0` check in the screen, and again by `Create`. If a status somehow bypassed the service, the database's `chk_job_status` would reject it. If the insert fails, `Create` catches the exception and returns `"Could not save the job order. Please try again."`, so the user sees a friendly message instead of a stack trace.

---

### d. Move a job's status forward, then back

Starting point: Job Order Detail for `JO-2026-0042`, currently `Received`.

**Forward to `In Repair`**

1. **`Presentation\JobOrderDetailScreen.cs` > forward button handler** — `_forwardStatus.Click` calls `MoveStatus(true)`.
2. **`MoveStatus`** — `_job` is not null. `target = _jobs.GetNextStatus("Received")`.
3. **`Services\JobOrderService.cs` > `GetNextStatus`** — `Array.IndexOf(StatusSteps, "Received")` is `0`. `0` is not `< 0` and not `>= 3`, so it returns `StatusSteps[1]`, which is `"In Repair"`.
4. **`MoveStatus`** — `target` is not null, so it calls `_jobs.ChangeStatus(42, "In Repair")`.
5. **`JobOrderService.ChangeStatus`** — `_jobs.GetById(42)` reloads the job with its history and payments. `from = 0`, `to = 1`. Neither is negative, they are not equal, and `Math.Abs(1 - 0) == 1`, so the one-step rule passes.
6. **`ChangeStatus`** — sets `job.Status = "In Repair"`. Because the new status is not `"Completed"`, it sets `job.DateReleased = null`.
7. **`ChangeStatus`** — creates `new JobStatusHistory { Status = "In Repair", ChangedAt = UnspecifiedNow() }`.
8. **`ChangeStatus`** — calls `_jobs.Update(job, history)`.
9. **`Data\Repositories\JobOrderRepository.cs` > `Update`** — opens a new context, `Find(42)` loads the tracked row, `CurrentValues.SetValues(job)` copies the changed scalar values, then `newHistory.JobId = 42` and `db.JobStatusHistories.Add(newHistory)`.
10. **EF Core + Npgsql, one transaction** — `UPDATE job_orders SET status = 'In Repair', date_released = NULL, ... WHERE job_id = 42` and `INSERT INTO job_status_history (job_id, status, changed_at) VALUES (42, 'In Repair', ...)`. Both succeed or neither does.
11. **`ChangeStatus`** — returns `SaveResult.Success(42)`. `MoveStatus` calls `LoadJob()`.
12. **`LoadJob`** — re-queries the job. The tracker now colors `Received` and `In Repair`; the forward button reads **Move to Ready for Pickup**; the back button is enabled and reads **Back to Received**; the history grid shows two rows in time order.

**Back to `Received`**

13. **Back button handler** — calls `MoveStatus(false)`.
14. **`GetPreviousStatus("In Repair")`** — index `1`, which is greater than `0`, so it returns `StatusSteps[0]`, `"Received"`.
15. **`ChangeStatus(42, "Received")`** — `from = 1`, `to = 0`, `Math.Abs(-1) == 1`, so it is allowed. `job.Status = "Received"`, `DateReleased = null`, and a **new** history row `Received` is created.
16. **`Update`** — updates the job and inserts the third history row.
17. **`LoadJob`** — history now reads `Received`, `In Repair`, `Received`. The earlier rows were not edited or deleted; the back-step is additional evidence. The tracker colors only `Received`, and the back button is disabled because `GetPreviousStatus("Received")` returns `null`.

**Completion and release date**

- Moving from `Ready for Pickup` to `Completed` sets `job.DateReleased = UnspecifiedNow()`. The completion date is therefore the exact moment of the click, not the day the job arrived.
- Stepping back from `Completed` to `Ready for Pickup` sets `DateReleased = null`, because the job is no longer released. The old completion timestamp is lost from the job row, but the history row for `Completed` still records that it happened.
- At `Completed`, `GetNextStatus` returns `null`, so the forward button is disabled and labelled **Completed**.
- At `Received`, `GetPreviousStatus` returns `null`, so the back button is disabled.

**If validation fails:** the UI only ever asks for the immediate neighbor, so the one-step rule should never fail from normal clicking. If a caller passed `"Completed"` while the job was `Received`, `Math.Abs(3 - 0) != 1` and the service would return `"You can only move one step forward or one step back."`, which `MoveStatus` shows in a message box. An unknown status returns `"Unknown status."` Clicking a target equal to the current status returns success without writing anything, so no duplicate history row is created.

---

### e. Record a payment

Starting point: Job Order Detail for `JO-2026-0042`, cost `₱2,500.00`, no payments yet.

1. Staff types `500` into the **Amount** box, leaves the date picker on today, and clicks **Record**.
2. **`Presentation\JobOrderDetailScreen.cs` > `RecordPayment`** — calls `Ui.TryParseMoney("500", out amount)`. It succeeds with `amount = 500m`. If it failed, it would show "Enter a valid payment amount." and return.
3. **`RecordPayment`** — calls `_payments.Record(42, 500m, DateOnly.FromDateTime(_payDate.Value))`.
4. **`Services\PaymentService.cs` > `Record`** — `amount <= 0` is false.
5. **`PaymentService.Record`** — `_jobs.GetById(42)` loads the job with its payments. It is not null.
6. **`PaymentService.Record`** — `balance = _jobService.GetBalance(job)`. `job.Payments` is empty, so `paid = 0` and `balance = 2500.00 - 0 = 2500.00`.
7. **`PaymentService.Record`** — `amount > balance` is `500 > 2500`, false, so the payment is allowed.
8. **`PaymentService.Record`** — builds `new Payment { JobId = 42, AmountPaid = 500m, PaymentDate = <chosen date> }` and calls `_payments.Add(...)`.
9. **`Data\Repositories\PaymentRepository.cs` > `Add`** — opens a context, `db.Payments.Add(payment)`, `SaveChanges()`.
10. **EF Core + Npgsql** — `INSERT INTO payments (job_id, amount_paid, payment_date) VALUES (42, 500.00, ...) RETURNING payment_id`. The database check `amount_paid > 0` also passes.
11. **`PaymentService.Record`** — returns `SaveResult.Success()` with no id, because the screen does not need it.
12. **`RecordPayment`** — sees `Ok`, clears `_payAmount.Text`, and calls `LoadJob()`.
13. **`LoadJob`** — re-queries the job. `paid = 500.00`, `balance = 2000.00`. The screen shows `Total paid ₱500.00` and `Balance ₱2,000.00` in the balance-due color, and the payment grid gets one row with the date and `₱500.00`.

**Second payment:** staff records `2000`. The balance is now `2000.00`, so `2000 > 2000` is false and it is accepted. The new balance is `0.00`, and `Ui.BalanceColor(0)` returns the green `Positive` color. The job is fully paid, but it is **not** automatically marked `Completed`; status and payment are separate concerns.

**If validation fails:**

- A zero or negative amount returns `"Payment amount must be greater than zero."`
- An amount above the balance returns `"Payment cannot be more than the remaining balance (₱2,000.00)."` The formatted balance is included so the user knows the ceiling.
- A missing job returns `"Job order not found."`
- A database failure returns `"Could not record the payment. Please try again."`

In every failure case, no `Payment` row is inserted, the amount box keeps its text, and the screen does not reload.

**Cost edits interact with payments:** if staff later tries to change the total cost from `2500` to `400` after `500` has been paid, `JobOrderService.UpdateCost` computes `paid = 500`, sees `400 < 500`, and returns `"Total cost cannot be less than the amount already paid."` This keeps the balance from going negative from the other direction.

---

### f. Type in the search bar and open a result

1. Staff clicks the top search box and types `Demo`. The box is inside `MainForm`, so it is available on every screen.
2. **`Presentation\MainForm.cs` > `_search.TextChanged` handler** — calls `_searchTimer.Stop()` then `_searchTimer.Start()`. The 250 ms countdown restarts on every keystroke.
3. Staff pauses. **`_searchTimer.Tick`** fires, stops the timer, and calls `RunSearch()`.
4. **`RunSearch`** — `text = "Demo"`. It is not empty, so it continues.
5. **`RunSearch`** — calls `_searchService.Search("Demo")`.
6. **`Services\SearchService.cs` > `Search`** — the text is not blank, so it trims it and stores `q = "Demo"`.
7. **`SearchService.Search`** — calls `_customers.Search("Demo")` → `CustomerRepository.Search`, which builds `pattern = "%Demo%"` and runs the case-insensitive `ILIKE` query on `full_name` and `phone`, ordered by name, limited to 20. Our sample `Test Customer` does not match `Demo`, so this returns no customer rows. (If the search text were `Test` or `0917`, it would match.)
8. **`SearchService.Search`** — calls `_devices.SearchBySerial("Demo")` → `DeviceRepository.SearchBySerial`, which builds `%Demo%` and matches `serial_number` with `ILIKE`, ordered by serial, limited to 20. `DEMO-SN-0100` matches, and the query includes the customer.
9. **`SearchService.Search`** — for the device it builds a `SearchHit { Kind = "Device", Id = 57, Title = "DemoBrand Laptop", Subtitle = "DEMO-SN-0100  ·  Test Customer" }`. The `Title` is built from the brand and type; the `Subtitle` combines the serial and the owner's name.
10. **`SearchService.Search`** — returns the list. `SearchHit.ToString()` is what the `ListBox` displays, so the row reads `Device  DemoBrand Laptop  ·  DEMO-SN-0100  ·  Test Customer`.
11. **`MainForm.RunSearch`** — clears `_results.Items`, adds every hit, and if the list is empty adds the literal string `"No matching customers or devices."`.
12. **`MainForm.RunSearch`** — positions `_resultsPanel` under the search box (`_sidebar.Width + _searchWrap.Left`, `_topBar.Height`), makes it visible, and brings it to the front.
13. Staff clicks the device row.
14. **`MainForm` > `_results.Click` handler** — calls `OpenSelectedResult()`.
15. **`OpenSelectedResult`** — `_results.SelectedItem is SearchHit hit` succeeds. Because `hit.Kind == "Device"`, it calls `ShowScreen(new DeviceDetailScreen(57))`.
16. **`ShowScreen`** — disposes the previous screen, docks the new one to fill the content area, and hides the results.
17. **`DeviceDetailScreen` > constructor** — `BuildUi()` calls `_devices.GetById(57)` (device, customer, and job orders) and `_jobs.GetByDevice(57)` (jobs with payments). It paints the owner link, the device info, and every job for the device with status, received date, cost, and balance.
18. If the user had clicked a **Customer** hit instead, step 15 would call `ShowScreen(new CustomerDetailScreen(142))`, and that screen would show the customer's info, all devices, and **all jobs across all of that customer's devices** via `_jobs.GetByCustomer(142)`. That is how the "see all past and current job orders" requirement is met.

**If nothing matches:** the list contains the single string `"No matching customers or devices."`. Pressing Enter calls `OpenSelectedResult`, but `SelectedItem is not SearchHit`, and the fallback check `_results.Items.Count == 1 && _results.Items[0] is SearchHit only` is also false because the item is a `string`. The method returns without navigating. Pressing Escape hides the dropdown at any time.

**Keyboard path:** pressing Down moves focus from the search box into the list and selects index 0; pressing Enter then opens that hit. This is handled in `OnSearchKey` and in the list's own `KeyDown` handler.

---

### g. Open the Dashboard

1. **`Presentation\MainForm.cs` > sidebar Dashboard button handler** — `MakeMenuButton`'s click handler calls `HideResults()`, `ShowScreen(new DashboardScreen())`, and `SetActive(button)`.
2. **`Presentation\DashboardScreen.cs` > constructor** — calls `BuildUi()` then `LoadData()`.
3. **`DashboardScreen.BuildUi`** — creates the header with a **New Job Order** button, a `TableLayoutPanel` with four equal columns, and four cards via `MakeCard`:
   - `Received` / "Awaiting assessment"
   - `In Repair` / "Currently in progress"
   - `Ready for Pickup` / "Notify customers"
   - `Completed` / "This month"
   It also creates the grid columns: JOB ID, CUSTOMER, DEVICE, STATUS, TOTAL COST, BALANCE DUE. The number labels still say `"0"` at this point.
4. **`DashboardScreen.LoadData`** — calls `_dashboard.CountReceived()`, `CountInRepair()`, `CountReadyForPickup()`, and `CountCompletedThisMonth()`.
5. **`Services\DashboardService.cs`** — each of the first three calls `_jobs.CountByStatus("...")`.
6. **`Data\Repositories\JobOrderRepository.cs` > `CountByStatus`** — opens a context and runs `SELECT COUNT(*) FROM job_orders WHERE status = @status`. PostgreSQL does the counting, not C#; only one number travels back.
7. **`DashboardService.CountCompletedThisMonth`** — computes `monthStart = new DateTime(today.Year, today.Month, 1)` and calls `_jobs.CountCompletedSince(monthStart)`.
8. **`JobOrderRepository.CountCompletedSince`** — runs `SELECT COUNT(*) FROM job_orders WHERE status = 'Completed' AND date_released >= @from`. The `date_released` column is only set when a job reaches `Completed`, so this counts completions in the current month. (The audit notes that the paper asks for a plain per-status count; the project deliberately keeps the "this month" behaviour, and the card subtitle says so.)
9. **`DashboardScreen.LoadData`** — assigns each count to its label with `.ToString()`, so the cards now show real numbers.
10. **`LoadData`** — calls `_dashboard.GetRecentActive()` → `DashboardService.GetRecentActive` → `JobOrderRepository.GetRecentActive(10)`.
11. **`GetRecentActive`** — `SELECT ... FROM job_orders` with device, customer, and payments loaded, `WHERE status != 'Completed'`, newest `date_received` first, `LIMIT 10`.
12. **`LoadData`** — for each job, adds a grid row:
    - `IdFormatter.JobId(job.JobId, job.DateReceived)` → `JO-2026-0042`;
    - `job.Device.Customer.FullName` → `Test Customer`;
    - `Ui.DeviceTitle(...)` → `DemoBrand Laptop`;
    - `job.Status` → `Received`;
    - `Ui.Money(job.TotalCost)` → `₱2,500.00`;
    - `Ui.Money(_jobs.GetBalance(job))` → `₱2,500.00` (or the current balance after payments).
    It stores `job.JobId` in the row's `Tag`.
13. **`Ui.Grid`'s `CellFormatting`** colors the STATUS cell using `StatusBack`/`StatusFore` and the BALANCE cell using `BalanceColor`. The screen did not have to do that work.
14. Staff clicks a row. **`DashboardScreen.OpenJob`** reads `Tag`, checks it is an `int`, and calls `Ui.Open(this, new JobOrderDetailScreen(jobId))`.
15. **`JobOrderDetailScreen`** loads fresh data through `JobOrderService.GetById`. If staff changes a status or records a payment there, the dashboard does **not** update in the background. It shows the new values the next time it is opened, because `ShowScreen` builds a brand-new `DashboardScreen` and its constructor calls `LoadData()` again.

**Why the dashboard is read-only:** every card count and every row is a query result. There is no cached model and no two-way binding, so there is nothing to get out of sync. The cost is one round trip per card plus one for the list when the screen opens; on a local database that is negligible.

## 10. HOW THE CODE FOLLOWS THE PAPER

The paper (the proposal and its requirement list) uses eight functional requirements (`FR-1` to `FR-8`), four non-functional requirements (`NFR-1` to `NFR-4`), and six screen requirements (`S-1` to `S-6`). This section maps each one to the real files and methods that implement it.

A quick reminder of the terms:

- A **functional requirement** is something the app must *do*.
- A **non-functional requirement** is a quality the app must *have* (offline, fast, simple, local).
- A **screen requirement** describes what a particular window must show or allow.

### Functional requirements

| ID | Requirement (short form) | Where it is implemented | Notes |
| --- | --- | --- | --- |
| FR-1 | Add, edit, and search customer records (name, phone, address). | `Presentation\CustomerEditScreen.cs` (`Save`, `LoadCustomer`), `Presentation\CustomerScreen.cs` (`LoadRows`, `OpenEdit`), `Services\CustomerService.cs` (`Add`, `Update`, `Search`), `Data\Repositories\CustomerRepository.cs` (`Add`, `Update`, `Search`). | Search covers name and phone; address is stored and displayed but not searched, which matches the wireframe's name/phone/serial search. |
| FR-2 | Add a device under a customer, with brand, serial number, and password. | `Presentation\DeviceEditScreen.cs` (`Save`, `LoadDevice`), `Services\DeviceService.cs` (`Add`, `Update`, `Validate`), `Data\Repositories\DeviceRepository.cs` (`Add`, `Update`), `repairTrackDb.sql` (`devices` table). | The password is a plain string, so both a numeric PIN and a text password fit. The UI hides it behind a button. |
| FR-3 | Create a job order for a device with an issue description; status starts as `Received`. | `Presentation\JobOrderNewScreen.cs` (`Save`, `LoadDevices`, `ShowEmptyState`), `Services\JobOrderService.cs` (`Create`), `Data\Repositories\JobOrderRepository.cs` (`Add`), `repairTrackDb.sql` (`job_orders` defaults and checks). | `Create` sets `Status = "Received"`, `DateReceived = now`, and writes the first history row in the same save. Cost may be `0` because the price may be unknown at the counter. |
| FR-4 | Change a job's status through `Received`, `In Repair`, `Ready for Pickup`, `Completed`. | `Presentation\JobOrderDetailScreen.cs` (`MoveStatus`, `FillStatusButtons`, `LayoutSteps`), `Services\JobOrderService.cs` (`StatusSteps`, `GetNextStatus`, `GetPreviousStatus`, `ChangeStatus`), `repairTrackDb.sql` (`chk_job_status`). | Only one step forward or back is allowed. The UI only offers legal neighbors, and the service rejects anything else. |
| FR-5 | Save every status change in a history log with date and time. | `Services\JobOrderService.cs` (`Create` adds the first row, `ChangeStatus` adds each later row), `Data\Repositories\JobOrderRepository.cs` (`Add`, `Update`), `Presentation\JobOrderDetailScreen.cs` (`LoadJob` fills the history grid), `repairTrackDb.sql` (`job_status_history`). | The history table is append-only in normal use. A back-step adds a row rather than deleting the earlier one. |
| FR-6 | Let staff enter the total cost of a job. | `Presentation\JobOrderNewScreen.cs` (optional cost at creation), `Presentation\JobOrderDetailScreen.cs` (`SaveCost`), `Services\JobOrderService.cs` (`Create`, `UpdateCost`). | Negative cost is rejected. Cost cannot be lowered below the amount already paid. |
| FR-7 | Record a payment for a job (amount and date). | `Presentation\JobOrderDetailScreen.cs` (`RecordPayment`, payment grid), `Services\PaymentService.cs` (`Record`), `Data\Repositories\PaymentRepository.cs` (`Add`, `GetByJob`), `repairTrackDb.sql` (`payments`). | Multiple payments per job are allowed. Amount must be positive and no greater than the remaining balance. |
| FR-8 | Search a customer or device and see all past and current job orders. | `Presentation\MainForm.cs` (`BuildTopBar`, `RunSearch`, `OpenSelectedResult`), `Services\SearchService.cs` (`Search`), `Presentation\CustomerDetailScreen.cs` (job history grid), `Presentation\DeviceDetailScreen.cs` (job history grid), `Services\JobOrderService.cs` (`GetByCustomer`, `GetByDevice`). | Customer hits open Customer Detail with jobs across all of that customer's devices; device hits open Device Detail with that device's jobs. |

### Non-functional requirements

| ID | Requirement (short form) | Where it is implemented | Notes |
| --- | --- | --- | --- |
| NFR-1 | Work fully offline, with no internet needed. | `Data\RepairTrackContext.cs` (`UseNpgsql` with a `localhost` connection string), `Data\DatabaseChecker.cs` (local connection check). | There is no HTTP client, cloud API, telemetry, or remote resource anywhere in the project. `localhost` means this PC. |
| NFR-2 | Use a local PostgreSQL database. | `RepairTrack.csproj` (`Npgsql.EntityFrameworkCore.PostgreSQL`, `Microsoft.EntityFrameworkCore`), `Data\RepairTrackContext.cs`, `repairTrackDb.sql`, `Data\Repositories\*.cs`. | The schema, foreign keys, checks, and indexes all live in `repairTrackDb.sql`. The app uses EF Core, not hand-written SQL. |
| NFR-3 | Simple enough for one staff member to learn in a day. | `Presentation\Ui.cs` (one palette, one font set, one header pattern, one grid factory), `Presentation\MainForm.cs` (three-item sidebar, one search bar), `TEST_CHECKLIST.md` (94-step walkthrough). | Subjective, but the app has only three top-level sections and the same layout pattern on every screen. |
| NFR-4 | Search results appear in under 2 seconds on a normal computer. | `Presentation\MainForm.cs` (250 ms debounce), `Services\SearchService.cs`, `Data\Repositories\CustomerRepository.cs` and `DeviceRepository.cs` (`Take(20)`). | **Partial.** The queries use leading-wildcard `ILIKE '%text%'`, which cannot use the plain B-tree indexes created in `repairTrackDb.sql`. It is fast on the small demo data, but the bound is not tested or guaranteed as data grows. The audit records this honestly. |

### Screen requirements

| ID | Screen (short form) | Where it is implemented | Notes |
| --- | --- | --- | --- |
| S-1 | Dashboard: counts per status and recent active jobs. | `Presentation\DashboardScreen.cs` (`BuildUi`, `MakeCard`, `LoadData`, `OpenJob`), `Services\DashboardService.cs`, `Data\Repositories\JobOrderRepository.cs` (`CountByStatus`, `CountCompletedSince`, `GetRecentActive`). | **Partial.** The four cards and the recent-active table exist, and completed jobs are excluded from the list. The Completed card counts only the current month, while the paper asks for a plain per-status count. The project decision is to keep the current-month behaviour, and the card subtitle says "This month". |
| S-2 | Customer list/search: id, name, phone, address, device count; add and edit. | `Presentation\CustomerScreen.cs` (`BuildUi`, `LoadRows`, `OpenDetail`, `OpenEdit`), `Presentation\CustomerEditScreen.cs`, `Services\CustomerService.cs`, `Data\Repositories\CustomerRepository.cs`. | The list has all five columns. "Edit Selected" requires exactly one selected row (`Ui.SelectedId`), and rows are deselected after loading so the app cannot silently edit the first row. |
| S-3 | Customer Detail: customer info, all devices, job history. | `Presentation\CustomerDetailScreen.cs` (`BuildUi`, `InfoLine`), `Services\CustomerService.cs`, `DeviceService.cs`, `JobOrderService.cs` (`GetByCustomer`). | Rows navigate to Device Detail and Job Order Detail. Job history spans every device owned by the customer. |
| S-4 | Device Detail: device info and its job history. | `Presentation\DeviceDetailScreen.cs` (`BuildUi`, `InfoLine`, `InfoLine` owner link), `Presentation\Ui.cs` (`ShowPassword`), `Services\DeviceService.cs`, `JobOrderService.cs` (`GetByDevice`). | The password is hidden until the **Password** button is clicked. The screen also offers Edit and New Job Order for this device. |
| S-5 | New Job Order: form to start a job for a device. | `Presentation\JobOrderNewScreen.cs` (`BuildUi`, `LoadDevices`, `ShowEmptyState`, `Save`), `Services\JobOrderService.cs` (`Create`). | Device dropdown, required issue, optional cost. If no devices exist, the form is replaced by a "No devices yet" state with a **Go to Customers** button, so it is not a dead end. |
| S-6 | Job Order Detail: step tracker, issue, history, cost, paid, balance, payments; change status and record payment. | `Presentation\JobOrderDetailScreen.cs` (`BuildUi`, `BuildLeft`, `BuildRight`, `BuildHeader`, `LayoutSteps`, `FillStatusButtons`, `MoveStatus`, `SaveIssue`, `SaveCost`, `RecordPayment`), `Services\JobOrderService.cs`, `Services\PaymentService.cs`. | The two-column layout puts progress + issue + history on the left and money + payments on the right. The 112-pixel tracker wrapper gives the 48-pixel tracker and 48-pixel button bar exactly 96 pixels of client space after padding, so the buttons are no longer clipped. |

### What is intentionally not implemented

The paper does not ask for these, so their absence is a scope decision, not a bug:

- **No login or user accounts.** The app is for one trusted PC. `Program.cs` opens `MainForm` directly after the database check.
- **No delete buttons.** The use cases are add, edit, search, create job, update status, and record payment. Deleting would also fight the history and the `Restrict` foreign keys.
- **No EF Core migrations.** The schema is created once by `repairTrackDb.sql`. Migrations would be the right tool if the schema changed often, but this project prefers a script a beginner can read and run in pgAdmin.
- **No technician note, payment method, or "received by" name.** `PROGRESS.md` records that these were on the wireframe but omitted from the build.
- **No automatic status change on full payment.** Payment and status are separate business facts. A fully paid job still has to be moved to `Completed` by staff.
- **No address search.** The search bar covers customer name, phone, and device serial, exactly as the wireframe note describes.

### The honest summary

Every functional requirement and every screen has a complete, reachable path from screen to service to repository to PostgreSQL. Two rows are marked partial by the audit: the Dashboard's current-month Completed count (kept deliberately) and the unproven 2-second search bound. One file, `Form1.cs`, breaks the layering rule but is not started by `Program.cs`. Nothing is missing or broken.

## 11. SAFETY AND GIT

### Why `App.config` is gitignored

`App.config` holds the real PostgreSQL connection string, including the `postgres` password. Git is a **version control system**: it records every committed change permanently and is designed to be copied to other computers and shared. A password committed once stays in the repository's **history** even if you delete it in a later commit. Anyone with the repository can read the old commit.

So the project splits the file in two:

| File | Contains | Tracked by git? | Purpose |
| --- | --- | --- | --- |
| `App.config.example` | The same XML shape, with `Password=YOUR_PASSWORD_HERE` | **Yes** | Tells another person exactly what to create. Safe to share. |
| `App.config` | The real connection string with the real password | **No** | Your private working copy. The app reads this one. |

`.gitignore` contains a line that excludes `App.config`. That is why `git status` does not list it and why it will not be pushed. This guide never opens or prints the real file; everything about configuration is described from the example.

A useful mental model: the example file is a blank form, and `App.config` is the filled-in form. You share the blank form.

### What `.gitignore` ignores

`.gitignore` is a plain text file of patterns. A matching **untracked** file is invisible to git: it will not appear in `git status` and will not be added by `git add .`. The project's file is the standard `dotnet new gitignore` template plus the project-specific entries. The important groups are:

| Pattern (example) | What it ignores | Why |
| --- | --- | --- |
| `bin/`, `obj/`, `[Dd]ebug/`, `[Rr]elease/` | Build output. | These are regenerated by `dotnet build`. Committing them bloats the repo and causes merge conflicts. |
| `.vs/` | Visual Studio's per-user cache. | Machine-specific; not source code. |
| `*.user`, `*.suo`, `*.userosscache` | Per-user IDE settings. | One developer's window layout is not another's. |
| `TestResult.xml`, `[Tt]est[Rr]esult*/` | Test output. | Generated. |
| `.env` | Environment-variable secrets. | Same risk as `App.config`: secrets must not be committed. |
| `App.config` | The real connection string. | **The important one.** It contains the password. |

Two subtleties that trip up beginners:

1. **`.gitignore` does not untrack a file that is already tracked.** If `App.config` was committed before the ignore rule existed, git keeps tracking it. The fix is `git rm --cached App.config`, which removes it from the index but leaves the file on disk, then commit. The old version is still in history, so the password should also be changed.
2. **Patterns are matched against paths, not file contents.** `.gitignore` cannot detect a password inside a tracked file. That is why `AUDIT_REPORT.md` matters: it is untracked, but if it were added as-is it would publish old plaintext password references. Redact it before committing, or keep it out of the repository.

You can prove the state of a file without opening it:

```
git check-ignore -v App.config
git ls-files App.config
```

- `git check-ignore -v` prints the matching `.gitignore` rule and line number if the file is ignored. No output means it is **not** ignored.
- `git ls-files` lists tracked files. If `App.config` produces no output, it is not tracked. That is the desired result.

Never run a command that prints the contents of `App.config` (such as `git diff` on a tracked copy or `type App.config`) in a shared terminal, screenshot, or recording.

### Setting the project up on another computer

This is the safe path, in order:

1. **Install the tools.**
   - Windows (the project targets `net9.0-windows` and uses WinForms).
   - Visual Studio 2022 with the ".NET desktop development" workload, or the .NET 9 SDK for command-line builds.
   - PostgreSQL 18, including pgAdmin.
2. **Create the database.** In pgAdmin, create an empty database named `repairtrack`. The connection string expects this exact name.
3. **Run the schema script.** Open `repairTrackDb.sql` from the project folder in pgAdmin's Query Tool, connect it to `repairtrack`, and execute it. It creates the five tables, the indexes, the check constraints, and the fake demo rows. The demo data is safe: names such as `Demo Customer One` and serials such as `DEMO-SN-0001` are invented.
4. **Create the private config.** Copy `App.config.example` and rename the copy to `App.config`, in the same folder as `RepairTrack.csproj`.
5. **Set the password.** Open `App.config` in a text editor and replace `YOUR_PASSWORD_HERE` with the local `postgres` password. Keep the rest of the line unchanged. Do not commit this file.
6. **Build and run.** Open `RepairTrack.sln` in Visual Studio and press F5, or from the project folder run `dotnet run`.
7. **Read the startup check.** If the connection fails, the app shows one short message from `DatabaseChecker` and does not open the main window. The message tells you which of the common causes applies: missing connection string, wrong password, missing database, missing table, missing column, or PostgreSQL not running.

The schema script ends with verification queries: it lists the tables in the `public` schema, counts rows per table, and selects all customers. If those return five tables and the expected counts, the setup is complete.

### What to do when the schema changes

The project has no EF Core **migrations**. A migration is a generated C# file that describes a schema change and can be applied with a command. Instead, `repairTrackDb.sql` is the single source of truth for the schema.

If you add a column, you must do three things in sync:

1. Add the column to `repairTrackDb.sql` (or write an `ALTER TABLE` for an existing database).
2. Add the property to the entity class in `Data\Entities\`.
3. Add the mapping in `RepairTrackContext.OnModelCreating`, including `HasColumnName`, the length, and whether it is required.

If you forget step 3, EF Core will look for a column named after the property (for example `NewField`), PostgreSQL will fold it to `newfield`, and the query will fail with `42703`. `DatabaseChecker` turns that into "A column name in the code does not match the database." That message is your clue that the C# model and the SQL script disagree.

### Safe habits for this project

- **Never commit `App.config`.** Check with `git status` before every commit. If it appears, stop and find out why.
- **Never commit a file that quotes real passwords.** `AUDIT_REPORT.md` currently contains old plaintext references. Redact those lines before adding it, or keep it untracked.
- **Do not edit `bin/` or `obj/`.** They are build output and are ignored. Edit the source files and rebuild.
- **Commit small, working changes.** A commit should build. The project's history already follows this: one commit per audit fix.
- **Use `git restore <file>` to undo an uncommitted edit.** For example, `git restore Presentation/Ui.cs` throws away your changes to that file. Commit first if you want to keep them.
- **Rotate the database password if it ever leaks.** Removing it from the latest commit is not enough; history keeps the old value. Change the PostgreSQL password and update `App.config`.
- **Back up the database separately from git.** Git stores code, not the rows in PostgreSQL. For a real shop, a periodic `pg_dump` of the `repairtrack` database is the backup that matters.

### The current repository layout

There are two nested git repositories in this workspace, which is unusual and worth understanding:

- **Outer repository:** `C:\Users\Aaron Chavez\source\repos\RepairTrack`. It has a root commit containing only `repairTrackDb.sql`. This was created so the database script is under version control even though the project itself lives one folder deeper.
- **Inner repository:** `C:\Users\Aaron Chavez\source\repos\RepairTrack\RepairTrack`. This is the real project repository. It holds the source, has branch `main`, and is ahead of `origin/main` by the audit-fix commits.

The lesson: always check which folder you are in before running git commands. `git status` reports the repository that contains your current directory. Running it one level up gives a different answer. And a duplicate solution file in the outer folder can point at the wrong project path; the working solution is the inner `RepairTrack\RepairTrack.sln`.

## 12. TOP 10 FILES TO READ FIRST

Read in this order. Each file builds on the one before it, and together they cover every layer once.

| Order | File | What to look for |
| --- | --- | --- |
| 1 | `README.md` | The setup steps and the three-folder summary. This is the map before the territory. |
| 2 | `Program.cs` | The whole startup story in 21 lines: initialize WinForms, check the database, run `MainForm`. |
| 3 | `Data\RepairTrackContext.cs` | The five `DbSet`s, the connection string, and every `HasColumnName` mapping. This is the dictionary between C# and PostgreSQL. |
| 4 | `Data\Entities\JobOrder.cs` (then the other four entities) | The shape of the data and the navigation properties. Notice `decimal` for money, `DateTime?` for `DateReleased`, and the `Status` default. |
| 5 | `repairTrackDb.sql` | The real schema: `SERIAL` keys, `REFERENCES` foreign keys, `CHECK` constraints, indexes, and fake demo rows. Compare it with the mappings in file 3. |
| 6 | `Services\JobOrderService.cs` | The most business rules in one place: the status ladder, one-step movement, `DateReleased`, job creation with its first history row, cost limits, and balance math. |
| 7 | `Data\Repositories\JobOrderRepository.cs` | `Include`/`ThenInclude` in `GetById`, the two-stage query in `GetAll`, the counts, and `Update(job, newHistory)` with `SetValues`. |
| 8 | `Presentation\MainForm.cs` | The shell: sidebar, top search bar, 250 ms debounce, `ShowScreen`, and `Ui.Open` navigation. |
| 9 | `Presentation\Ui.cs` | The visual vocabulary: palette, fonts, icon glyphs, buttons, `Header`, `Grid`, `Money`, and the `Tag`-based selection helper. |
| 10 | `Presentation\JobOrderDetailScreen.cs` | Everything combined: `BuildUi` with `Dock` and a `TableLayoutPanel`, the 112-pixel tracker, status movement, issue/cost editing, balance coloring, and payment recording. |

After those ten, the natural next reads are `Services\CustomerService.cs` and `Services\DeviceService.cs` (short, and they show the validation pattern), then `Presentation\CustomerDetailScreen.cs` (the clearest example of a read-only detail screen with three grids).

## 13. TRY IT YOURSELF: 10 EXPERIMENTS

These are **temporary** changes designed to teach you how the app works. Do them in the inner repository (`...\RepairTrack\RepairTrack`), one at a time.

Before you start:

- Commit or stash any real work. An experiment should be easy to throw away.
- Never edit `App.config` in an experiment, and never print it.
- After each change, run `dotnet build` from the project folder, then start the app with F5 or `dotnet run`.
- To undo an experiment, run `git restore <path>`. On very old git versions the equivalent is `git checkout -- <path>`. That restores the last committed version and discards only your experimental edit.
- If an experiment makes the app fail to start, that is often the point. Read the message, then undo.

---

### Experiment 1 — Break a column mapping on purpose

**File:** `Data\RepairTrackContext.cs`

**Change:** in the `Customer` mapping, change

```csharp
e.Property(x => x.FullName).HasColumnName("full_name").HasMaxLength(100).IsRequired();
```

to

```csharp
e.Property(x => x.FullName).HasColumnName("fullname").HasMaxLength(100).IsRequired();
```

**Expected result:** the app fails its startup check. `DatabaseChecker` catches a PostgreSQL `42703` (column does not exist) and shows "A column name in the code does not match the database. Details: ...". No window opens.

**What it proves:** the snake_case column name is not automatic. The `HasColumnName` string is the only bridge between `FullName` and `full_name`.

**Undo:** `git restore Data/RepairTrackContext.cs`

---

### Experiment 2 — Remove an `Include` and watch a count go to zero

**File:** `Data\Repositories\CustomerRepository.cs`

**Change:** in `GetAll()`, remove `.Include(c => c.Devices)` so the line becomes

```csharp
return db.Customers.OrderBy(c => c.FullName).ToList();
```

**Expected result:** the Customers screen still opens and every name, phone, and address is correct, but the DEVICES column shows `0` for every customer. There is no crash.

**What it proves:** EF Core does not lazy-load navigation properties. Without `Include`, `customer.Devices` stays an empty list, and `CustomerService.DeviceCount` faithfully counts zero. The data is in the database; it was simply never fetched.

**Undo:** `git restore Data/Repositories/CustomerRepository.cs`

---

### Experiment 3 — Change a status color

**File:** `Presentation\Ui.cs`

**Change:** find

```csharp
public static readonly Color StatusReadyBack = ColorTranslator.FromHtml("#d1fae5");
```

and change the hex value to `#fde68a` (a light amber).

**Expected result:** anything showing `Ready for Pickup` changes background color: the status cell in the Job Orders and Dashboard grids, and the third step in the Job Order Detail tracker. The text color stays the same because it comes from `StatusReadyText`.

**What it proves:** the palette is centralized. One constant flows through grid formatting and the tracker, so a visual change does not require touching every screen.

**Undo:** `git restore Presentation/Ui.cs`

---

### Experiment 4 — Add a validation rule

**File:** `Services\DeviceService.cs`

**Change:** in `Validate`, after the serial-number required check, add

```csharp
if (serialNumber.Trim().Length < 3)
    return "Serial number must be at least 3 characters.";
```

**Expected result:** adding or editing a device with serial `AB` shows that message in a "Please check the form" box. No row is inserted or updated. A serial of `ABC` or longer still saves normally.

**What it proves:** the service is the place where business rules live. The UI needed no change, and both Add and Update inherit the rule because both call `Validate`.

**Undo:** `git restore Services/DeviceService.cs`

---

### Experiment 5 — Feel the search debounce

**File:** `Presentation\MainForm.cs`

**Change:** change

```csharp
private readonly System.Windows.Forms.Timer _searchTimer = new() { Interval = 250 };
```

to use `Interval = 2000`.

**Expected result:** after typing in the top search box, nothing happens for two full seconds. Each new keystroke restarts the wait. The dropdown eventually appears, but the app feels sluggish.

**What it proves:** the search runs on a timer after the user pauses, not on every keystroke. `250` is a deliberate compromise between responsiveness and avoiding a query per character.

**Undo:** `git restore Presentation/MainForm.cs`

---

### Experiment 6 — Change the display id padding

**File:** `Services\IdFormatter.cs`

**Change:** change `{jobId:D4}` to `{jobId:D6}`.

**Expected result:** job `42` now displays as `JO-2026-000042` everywhere: Dashboard, Job Orders, Customer Detail, Device Detail, and the Job Order Detail header. The database still stores `42`; nothing about the schema changes.

**What it proves:** display ids are formatted at render time from the integer key plus the received year. Formatting is not stored data.

**Undo:** `git restore Services/IdFormatter.cs`

---

### Experiment 7 — Add a display-only field to a screen

**File:** `Presentation\DeviceDetailScreen.cs`

**Change:** in `BuildUi`, change the info panel height from `120` to `144`, then add a fifth line after the existing serial line:

```csharp
info.Controls.Add(InfoLine("Device id", device.DeviceId.ToString(), 112));
```

**Expected result:** Device Detail shows "Device id: 57" (or whatever the real id is) below the serial number, and the extra height prevents it from being clipped.

**What it proves:** screens are assembled from simple controls and fixed pixel rows. Because the info panel has a fixed `Height`, adding a line requires increasing that height; `Dock` will not grow it automatically. If you forget, the label is cut off.

**Undo:** `git restore Presentation/DeviceDetailScreen.cs`

---

### Experiment 8 — Stop setting `DateReleased` and watch the Dashboard

**File:** `Services\JobOrderService.cs`

**Change:** in `ChangeStatus`, replace

```csharp
if (newStatus == "Completed")
    job.DateReleased = UnspecifiedNow();
else
    job.DateReleased = null;
```

with

```csharp
job.DateReleased = null;
```

**Expected result:** you can still move a job to `Completed`, and the history row still says `Completed`, but `date_released` stays `NULL`. The Dashboard's Completed card, which counts `DateReleased >= monthStart`, no longer includes the job. It can show `0` even though a completed job exists.

**What it proves:** the Completed card is driven by `DateReleased`, not by `Status` alone. It also shows why `date_released` must be set when the status becomes `Completed`.

**Undo:** `git restore Services/JobOrderService.cs`

---

### Experiment 9 — Let a zero payment reach the database

**File:** `Services\PaymentService.cs`

**Change:** change

```csharp
if (amount <= 0)
```

to

```csharp
if (amount < 0)
```

**Expected result:** record a payment of `0`. The service now lets it through, but the `INSERT` violates `CONSTRAINT chk_payment_amount CHECK (amount_paid > 0)`. PostgreSQL rejects it, the `catch` in `Record` converts it to "Could not record the payment. Please try again.", and no row is inserted.

**What it proves:** the database has its own safety rules. The service check is friendlier, but the constraint is the final guard. It also shows that the current `catch` deliberately hides the technical database message from the user.

**Undo:** `git restore Services/PaymentService.cs`

---

### Experiment 10 — Add address to customer search

**File:** `Data\Repositories\CustomerRepository.cs`

**Change:** in `Search`, add one more condition:

```csharp
.Where(c => EF.Functions.ILike(c.FullName, pattern)
         || (c.Phone != null && EF.Functions.ILike(c.Phone, pattern))
         || (c.Address != null && EF.Functions.ILike(c.Address, pattern)))
```

**Expected result:** typing `Sample Street` in the top search bar now returns `Test Customer`, with the phone and customer id in the subtitle. Before the change, address was not searched at all.

**What it proves:** search is a repository concern, and the `SearchHit` model is generic enough to carry a customer hit without caring which column matched. It also demonstrates a deliberate scope change: the paper only asks for name, phone, and serial, so this is an experiment, not a recommended feature.

**Undo:** `git restore Data/Repositories/CustomerRepository.cs`

---

### A note on undoing when you meant to keep a change

`git restore` is destructive to uncommitted edits. If an experiment teaches you something you want to keep, commit it on a throwaway branch first, or copy the file aside before restoring. The safe habit is:

```
git status
git add <file>
git commit -m "experiment: ..."
```

Then undo with `git revert` or by deleting the branch, not by `git restore`.

## 14. SELF-TEST

Answer these without looking. The short answers are at the very end of this file, after the glossary.

1. Which file is the entry point of the app, and what are the two things it does before `MainForm` opens?
2. Why is `App.config` gitignored, and why is `App.config.example` tracked instead?
3. Name the three layers, their folders, and one job each layer is responsible for.
4. What does `using var db = new RepairTrackContext();` guarantee, and when does the real PostgreSQL connection actually open?
5. EF Core's default naming would use `FullName`. Why does the project still need `HasColumnName("full_name")`?
6. What does `SERIAL` do for `customer_id`, and what does `DatabaseChecker` learn from querying all five `DbSet`s at startup?
7. Why is `TotalCost` a `decimal` mapped to `numeric(10,2)` instead of a `double`?
8. Why is `DateReleased` nullable, and which service method sets and clears it?
9. What is a foreign key? Give one concrete example from this database, including both tables.
10. Why do none of the repositories have a `Delete` method, and what database behaviour backs that decision up?
11. What do `Include` and `ThenInclude` do, and what happens to `customer.Devices.Count` if you forget `Include(c => c.Devices)`?
12. How does a newly created job get its first `job_status_history` row, and why can the job and the history row never be half-saved?
13. List the four statuses in order. What exact rule does `JobOrderService.ChangeStatus` enforce about moving between them, and what happens to `DateReleased` on each move?
14. How is a job's balance calculated? Name the two service rules that prevent the balance from going negative, one for payments and one for cost edits.
15. What happens from the moment you type in the top search bar until a Device Detail screen opens? Mention the timer, the two repositories, the `SearchHit`, and the navigation helper.

## 15. GLOSSARY

| Term | Simple meaning |
| --- | --- |
| `App.config` | The private XML file that holds the real PostgreSQL connection string. Gitignored. Never shared. |
| `App.config.example` | The tracked template with `YOUR_PASSWORD_HERE` in place of the real password. Copy it to `App.config` during setup. |
| Auto-property | A short C# property such as `public int Id { get; set; }` that the compiler turns into a hidden field plus getter and setter. |
| Binary floating point | A number format (`float`, `double`) that stores values as binary fractions. Some decimal values cannot be represented exactly, so money can drift. This project uses `decimal` instead. |
| Bitmap | An in-memory image made of pixels. `Ui.IconBitmap` draws an icon glyph onto a transparent bitmap for use as a button image. |
| Boolean (`bool`) | A value that is either `true` or `false`. |
| B-tree index | The default PostgreSQL index structure. It speeds up exact matches and prefix matches, but not `%text%` searches that start with a wildcard. |
| `catch` | The block that handles an exception thrown inside a `try` block. |
| Check constraint | A database rule such as `CHECK (total_cost >= 0)` that rejects rows which do not satisfy it. |
| Class | A blueprint for an object: its data (properties) and behaviour (methods). |
| Client area | The inside of a control, excluding its border and padding. A panel's children must fit in the client area. |
| Connection pool | A reusable set of open database connections kept by Npgsql. Reusing a connection is much faster than opening a new TCP connection for every query. |
| Connection string | One line of `key=value` pairs that tells a client how to reach a database: host, port, database name, user, password. |
| Constraint | A rule enforced by the database, such as `PRIMARY KEY`, `NOT NULL`, `REFERENCES`, or `CHECK`. |
| Control | Any visible WinForms widget: `Label`, `TextBox`, `Button`, `Panel`, `DataGridView`, `UserControl`. |
| Control tree | The parent-child structure of controls. A form contains panels, panels contain labels and buttons. |
| Culture (`InvariantCulture`) | A set of formatting rules for numbers and dates. `InvariantCulture` means "do not use the machine's local rules", so `TryParseMoney` behaves the same on every PC. |
| Data layer | The `Data\` folder: entities, `RepairTrackContext`, `DatabaseChecker`, and repositories. It talks to PostgreSQL through EF Core. |
| Database | An organised collection of tables stored by PostgreSQL. This app's database is named `repairtrack`. |
| `DbContext` | EF Core's base class for a database session. `RepairTrackContext` inherits from it. One context is one short visit to the database. |
| `DbSet<T>` | An EF Core object representing one table in the model, such as `db.Customers`. |
| Debounce | Delaying an action until a burst of events stops. The search bar waits 250 ms after the last keystroke. |
| `decimal` | An exact base-10 number type, suitable for money. It avoids the rounding errors of binary floating point. |
| Deferred execution | Building a LINQ query without running it. The SQL runs only when the query is materialised with `ToList`, `FirstOrDefault`, `Count`, and similar. |
| Designer file | A `*.Designer.cs` file that Visual Studio's drag-and-drop designer writes. Only `Form1` uses one here; the real screens build their UI in `BuildUi`. |
| Dispose | Release the resources a object holds, such as native window handles or a database connection. `using var` calls `Dispose` automatically. |
| Dock | A WinForms layout setting that glues a control to an edge (`Top`, `Bottom`, `Left`, `Right`) or lets it fill the remaining space (`Fill`). |
| Entity | A C# class whose properties map to the columns of one database table. The five entities live in `Data\Entities\`. |
| Enum | A named set of constant values, such as `AfterDeviceSave.CustomerEdit`. The project uses strings for statuses instead of an enum. |
| Event | A notification that something happened, such as a click, a key press, or a resize. |
| Event handler | The method or lambda attached to an event with `+=`. |
| Exception | A runtime error object. If not caught, it stops the current operation and can crash the app. |
| Expression-bodied member | A short member written with `=>`, e.g. `public int Count => list.Count;`, meaning "return this expression". |
| Foreign key | A column that stores the primary key of a row in another table, creating a link and enforcing referential integrity. Example: `devices.customer_id` references `customers.customer_id`. |
| `Form` | A top-level WinForms window with a title bar and taskbar presence. `MainForm` is the only real one. |
| Format specifier | The part after a colon in an interpolated string that controls formatting, such as `D4` (pad to four digits) or `#,##0.00` (thousands separators and two decimals). |
| FR / NFR / S | Functional requirement / non-functional requirement / screen requirement. The paper's requirement ids. |
| Hex color | A color written as `#RRGGBB`, with two hexadecimal digits each for red, green, and blue. |
| `ILIKE` | PostgreSQL's case-insensitive `LIKE`. `%` is a wildcard meaning "any characters". |
| `Include` / `ThenInclude` | EF Core methods that eager-load related rows in the same query. `ThenInclude` goes one level deeper, e.g. job → device → customer. |
| Index | A database lookup structure that speeds up searches, like the index at the back of a book. |
| Inheritance | An "is a special kind of" relationship. `RepairTrackContext : DbContext` means the context is a special kind of `DbContext`. |
| Init-only property | A property declared with `{ get; init; }`. It can be set while creating the object but not changed afterward. `SaveResult` uses this. |
| Interpolated string | A string written with `$"..."` that can contain expressions in `{ }`, such as `$"JO-{year}-{id:D4}"`. |
| `IQueryable<T>` | A query description that EF Core can still translate to SQL. Calling `ToList` turns it into results. |
| Lambda | An inline function, written `x => x + 1`. Used throughout LINQ and event handlers. |
| LINQ | Language Integrated Query: C# methods such as `Where`, `OrderBy`, `Take`, `FirstOrDefault`, and `Count` that EF Core translates to SQL. |
| `localhost` | The name for "this computer". A local PostgreSQL server listens on `localhost`. |
| Materialise | Run a deferred query and turn the results into objects, usually with `ToList`. |
| Message loop | The WinForms loop started by `Application.Run`. It waits for Windows messages (clicks, keys, paints) and dispatches them to controls. |
| Migration | A generated EF Core file describing a schema change. This project does not use migrations; `repairTrackDb.sql` is the schema source. |
| Modal | A window or message box that must be dismissed before the user can interact with the rest of the app. |
| Namespace | A named container for classes, used to avoid name collisions. Examples: `RepairTrack.Data`, `RepairTrack.Services`. |
| Navigation property | A property that links to related entities instead of a column, such as `Customer.Devices` or `JobOrder.Device`. EF Core fills it only when you `Include` it. |
| Npgsql | The open-source .NET driver for PostgreSQL. The package `Npgsql.EntityFrameworkCore.PostgreSQL` connects EF Core to PostgreSQL. |
| Null | The absence of a value. Different from `0`, `""`, or `false`. |
| Nullable | Allowed to be `null`. Value types use `?` such as `DateTime?`; reference types use `?` such as `string?`. |
| Null-coalescing operator (`??`) | Returns the left side if it is not null, otherwise the right side: `customer.Phone ?? ""`. |
| Null-forgiving operator (`!`) | Tells the compiler "trust me, this is not null", suppressing a nullable warning. `null!` is used on navigation properties that EF Core will fill. |
| Object initializer | Syntax that creates an object and sets properties in one expression: `new Customer { FullName = "..." }`. |
| One-to-many | A relationship where one row on the left can be referenced by many rows on the right. One customer has many devices. |
| ORM | Object-relational mapper: a library that maps C# objects to database tables. EF Core is the ORM here. |
| `out` parameter | A parameter the method must assign before returning, used to send extra values back. `TryConnect(out string error)` and `TryParseMoney(..., out decimal amount)` use it. |
| `override` | Replaces a virtual method from a base class. `OnConfiguring` and `OnModelCreating` override `DbContext` methods. |
| Padding / Margin | Padding is space inside a control around its children. Margin is space outside a control when a layout panel positions it. |
| Pattern matching | Checking a value's type or shape and extracting it in one step: `if (e is PostgresException pg)` or `if (row.Tag is int jobId)`. |
| pgAdmin | The graphical tool for managing PostgreSQL databases, used to run `repairTrackDb.sql`. |
| `Point` / `Size` | WinForms structs for a position (`X`, `Y`) and a width/height pair. |
| PostgreSQL | The free, open-source relational database server used by the app. It runs locally on the same PC. |
| Primary key | The column that uniquely identifies a row in its table, such as `customer_id` or `job_id`. |
| `params` | A keyword that lets a method accept any number of arguments as an array, used by `Ui.Header(..., params Button[] rightButtons)`. |
| `readonly` | A field that cannot be reassigned after construction. The service fields and `StatusSteps` use it. |
| Referential integrity | The rule that a foreign key must point at a row that exists. PostgreSQL enforces it with `REFERENCES`. |
| Repository | A class whose only job is database access for one entity. The four repositories live in `Data\Repositories\`. |
| Result object | A small object that reports success or failure instead of throwing for expected problems. `SaveResult` is this project's result object. |
| Row / column | A row is one record in a table; a column is one field shared by all records. |
| `SaveResult` | The service-layer result class with `Ok`, `Message`, and `Id`, built by `Success` or `Fail`. |
| `SERIAL` | A PostgreSQL pseudo-type for an auto-incrementing integer, usually used for a primary key. The database assigns 1, 2, 3, ... |
| Service layer | The `Services\` folder: business rules, validation, status logic, balance math, search composition, and id formatting. |
| SQL | Structured Query Language, the language databases use for queries and changes. The app writes LINQ, and EF Core generates SQL. |
| STA (`[STAThread]`) | Single-threaded apartment, a Windows threading rule that WinForms needs for dialogs, the clipboard, and drag-and-drop. |
| `static` | Belongs to the class rather than to an instance. `Program`, `Ui`, and `IdFormatter` are static classes. |
| String | A sequence of text characters. |
| `TableLayoutPanel` | A WinForms panel that arranges children in rows and columns, often using percentages. The Job Order Detail two-column layout uses one. |
| `Tag` | A general-purpose `object` slot on a WinForms control. Grid rows store their database id there. |
| `TEXT` | PostgreSQL's unlimited-length text type, used for `address` and `issue_description`. |
| `TIMESTAMP` / `DATE` | PostgreSQL types for a date-and-time value and a date-only value. `DateReceived` and `DateReleased` are timestamps; `PaymentDate` is a date. |
| Transaction | A group of database changes that succeed or fail together. One `SaveChanges` call runs in a transaction. |
| `try` | The block whose exceptions are handled by a matching `catch`. |
| UI | User interface: everything the person sees and touches. |
| `UserControl` | A reusable piece of UI that lives inside a form. Every screen except `MainForm` is a `UserControl`. |
| `var` | Lets the compiler infer a local variable's type from its initializer. It is still strongly typed. |
| `VARCHAR(n)` | Variable-length text with a maximum of `n` characters. |
| Wildcard | A character that matches other characters. In SQL `LIKE`/`ILIKE`, `%` matches any sequence. |
| WinForms | Windows Forms, the desktop UI toolkit used by the app. |
| XML | A text format of nested tags, used by `App.config`, `App.config.example`, and `.csproj` files. |
| Z-order | The stacking order of controls. A control brought to the front is drawn on top of the others. The search dropdown uses `BringToFront`. |
| `.gitignore` | A file of patterns telling git which untracked files to ignore, including `App.config` and build output. |
| Git commit | A permanent snapshot of tracked changes, with a message and an id. |
| Git branch | A movable line of commits. The inner repository's working branch is `main`. |
| Tracked / untracked | A tracked file is in git's index and history. An untracked file exists on disk but git is not watching it. `AUDIT_REPORT.md` and `STUDY_GUIDE.md` are currently untracked. |
| `git restore` | Discards uncommitted changes to a file, restoring the last committed version. |
| `pg_dump` | PostgreSQL's backup tool. It writes the database contents to a file, separately from the code repository. |
| `resx` | A Visual Studio resource file (XML) for images, strings, or designer metadata. `Form1.resx` and `CustomerEditScreen.resx` are resource files, not logic. |

---

## ANSWERS

1. `Program.cs`. It calls `ApplicationConfiguration.Initialize()` to set up WinForms visual styles and DPI, then `DatabaseChecker.TryConnect(out string error)`. On failure it shows the friendly message and returns; on success it calls `Application.Run(new MainForm())`.
2. `App.config` contains the real PostgreSQL password, and anything committed to git stays in history even if deleted later. `App.config.example` is the tracked, safe template with `YOUR_PASSWORD_HERE`, so another person knows what shape to create without learning the password.
3. Presentation (`Presentation\`) draws screens and handles clicks. Services (`Services\`) enforce business rules and validation. Data (`Data\`) maps objects to tables and reads/writes PostgreSQL through EF Core.
4. It guarantees `db.Dispose()` runs when the method or block exits, even if an exception is thrown, which returns the connection to the pool. The real connection opens lazily on the first query (or explicitly at `db.Database.OpenConnection()` in `DatabaseChecker`).
5. EF Core's default would use the property name `FullName`. PostgreSQL folds unquoted identifiers to lowercase, giving `fullname`, which does not match the snake_case column `full_name`. The explicit `HasColumnName("full_name")` is the bridge.
6. `SERIAL` makes PostgreSQL auto-assign an increasing integer for each new row and return it, so the app never invents ids. `DatabaseChecker` queries all five `DbSet`s to prove the server is reachable, the database exists, the login works, and the five tables and their mapped columns are present.
7. `decimal` stores exact base-10 values, so money does not drift the way binary floating point can. `numeric(10,2)` is the matching exact SQL type: up to 10 total digits with 2 after the decimal point.
8. `DateReleased` is null until a job is completed, because a job that has not been released has no release time; a fake date would be misleading. `JobOrderService.ChangeStatus` sets it with `UnspecifiedNow()` when the new status is `Completed`, and sets it back to `null` for every other status.
9. A foreign key is a column that references the primary key of another table, enforcing referential integrity. Example: `devices.customer_id` references `customers.customer_id`, so a device cannot belong to a customer that does not exist.
10. Deletes are not a requirement, they would destroy the shop's history, and the relationships use `.OnDelete(DeleteBehavior.Restrict)` plus SQL `REFERENCES`, so PostgreSQL refuses to delete a parent that still has children. Editing is offered instead.
11. `Include` eager-loads related rows in the same query; `ThenInclude` continues one level deeper (job → device → customer). Without `Include(c => c.Devices)`, `customer.Devices` stays an empty list and `DeviceCount` returns `0`; EF Core does not lazy-load here.
12. `JobOrderService.Create` adds a `JobStatusHistory` with status `Received` and the same timestamp to `job.StatusHistory`, then `JobOrderRepository.Add` calls `db.JobOrders.Add(job)` and `SaveChanges()`. EF Core inserts the job, reads the generated `job_id`, copies it into the history row, and inserts the history row in one transaction, so both rows are written or neither is.
13. `Received` → `In Repair` → `Ready for Pickup` → `Completed`. `ChangeStatus` allows only a move to an immediate neighbour (`Math.Abs(to - from) == 1`); the same status is a no-op, and any other distance fails with "You can only move one step forward or one step back." `DateReleased` is set to now only when the new status is `Completed`; otherwise it is cleared to `null`.
14. Balance = `TotalCost - sum(Payments)`, computed by `JobOrderService.GetBalance`. `PaymentService.Record` rejects a payment above the remaining balance (and any amount `<= 0`), while `JobOrderService.UpdateCost` rejects a new cost below the amount already paid. Together they keep the balance from going negative.
15. `TextChanged` restarts a 250 ms timer; when the user pauses, `Tick` calls `MainForm.RunSearch`, which calls `SearchService.Search`. That asks `CustomerRepository.Search` (name or phone `ILIKE`, at most 20) and `DeviceRepository.SearchBySerial` (serial `ILIKE`, at most 20) and builds `SearchHit` objects. The hits fill the result `ListBox`. Clicking or pressing Enter calls `OpenSelectedResult`; for a `Device` hit it calls `ShowScreen(new DeviceDetailScreen(id))`, which loads the device, its customer, and its jobs through the services.

