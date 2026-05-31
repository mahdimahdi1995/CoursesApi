# Day 1 — Backend Build Walkthrough
### Courses LMS API · .NET 10 (LTS) · EF Core · SQLite · Clean(ish) Architecture

---

## ⚠️ How to use this document — TYPE, don't paste

This is your **answer key**, not your source. You told me you usually let AI write your code, and that
freezing at a blank editor is your real risk. So the rule for today is non-negotiable:

> For every block: **attempt it from memory first → check against this doc → note exactly what you missed →
> close the doc and retype it without looking.** The struggle *is* the training.

If you copy-paste your way through today, you walk into the trial with the same gap. The code below exists so
you can *verify* yourself, not skip the reps.

---

## The decisions you asked me to make

**Repository pattern? → No. Use a service layer instead.**
EF Core's `DbContext` is *already* a Unit-of-Work, and each `DbSet<T>` is *already* a repository. Wrapping that
in a generic `IRepository<T>` hides EF's best features (`Include`, projections, `AsNoTracking`) and adds files for
no payoff on CRUD. The **service layer** gives you the seam you actually want: thin controllers, testable logic.
> **Trial line:** *"I didn't add a generic repository because DbContext is already a UoW + repository. I'd add a
> specific repository per aggregate only if I needed to keep the domain free of EF or swap the persistence layer."*
> That one sentence reads as senior.

**NgRx? → No (and it's a Day-2 topic anyway).**
Use Angular **signals** for component and shared service state. NgRx (or the newer `@ngrx/signals` SignalStore) is
for large apps with complex, cross-cutting, heavily-async state and teams that want strict unidirectional flow.
For this app it's overkill — and learning it in two days would cost you confidence, not buy it.
> **Trial line:** *"Signals cover local and shared state cleanly. I'd reach for NgRx only when state is complex
> enough across the app to justify the boilerplate."*

**Unit & integration tests? → Yes, a small *representative* set. Not coverage.**
The trial-winning move is being able to (a) write one of each and (b) explain the test pyramid. Don't sink hours
chasing % coverage during a trial task unless they ask.
- **Backend (today):** 1–2 service unit tests (in-memory SQLite) + 1–2 endpoint integration tests (`WebApplicationFactory`).
- **Frontend (Day 2):** 1 service test (`HttpTestingController`) + 1 component test (`TestBed`).

**Architecture? → Clean *folder* layering inside ONE project.**
A full 4-project Clean Architecture solution (Domain/Application/Infrastructure/Api) is a lot of wiring that eats
your time and rattles a rusty dev. For a trial, clean separation by **folder** inside one Web API project shows the
same thinking and builds fast.
> **Honest caveat to say out loud:** *"In a single project the compiler doesn't enforce the dependency rule — my
> service references the DbContext directly. For a larger app I'd split into projects so Infrastructure depends on
> Application and not the other way around."* Simple-and-defensible beats pure-and-slow under time pressure.

---

## Project structure (the target)

```
CoursesApi/                        ← Web API project
├─ Domain/
│  └─ Entities/
│     ├─ Course.cs                 ← persisted shape (no JSON/API concerns)
│     └─ Enrollment.cs
├─ Application/
│  ├─ DTOs/
│  │  └─ CourseDtos.cs             ← what the API sends/accepts
│  ├─ Interfaces/
│  │  └─ ICourseService.cs         ← contract the controller depends on
│  └─ Services/
│     └─ CourseService.cs          ← business logic, talks to DbContext
├─ Infrastructure/
│  └─ Persistence/
│     └─ AppDbContext.cs
├─ Controllers/
│  └─ CoursesController.cs
├─ Program.cs
└─ appsettings.json

CoursesApi.Tests/                  ← xUnit test project
├─ Unit/
│  └─ CourseServiceTests.cs
└─ Integration/
   ├─ CoursesApiFactory.cs
   └─ CoursesApiTests.cs
```

**Time budget (~6h):** Block 1 (45) · Block 2 (90) · Block 3 (45) · Block 4 (45) · Block 5 (60) · Block 6 (60).
⏱️ **If you fall behind: the Seam (Block 6) is mandatory. Tests (Block 5) are the buffer — shorten or push to tomorrow.**

---

# BLOCK 1 — Scaffold (45 min)

**Goal:** solution + projects + packages + `Course` entity + `DbContext` + first migration + Scalar UI running.

### Commands

```bash
# from an empty folder
dotnet new sln -n CoursesApi

dotnet new webapi -n CoursesApi --use-controllers     # controller-based, not minimal API
dotnet new xunit  -n CoursesApi.Tests

dotnet sln add CoursesApi/CoursesApi.csproj
dotnet sln add CoursesApi.Tests/CoursesApi.Tests.csproj

# --- API packages ---
cd CoursesApi
dotnet add package Microsoft.EntityFrameworkCore.Sqlite
dotnet add package Microsoft.EntityFrameworkCore.Design
dotnet add package Scalar.AspNetCore                 # API explorer UI (see gotcha below)
cd ..

# --- Test packages + reference ---
cd CoursesApi.Tests
dotnet add package Microsoft.AspNetCore.Mvc.Testing
dotnet add package Microsoft.EntityFrameworkCore.Sqlite
dotnet add reference ../CoursesApi/CoursesApi.csproj
cd ..

# EF CLI tool (once per machine)
dotnet tool install --global dotnet-ef    # or: dotnet tool update --global dotnet-ef
```

> 🪤 **Gotcha — the .NET 10 template ships no API UI:** `dotnet new webapi` gives you `Microsoft.AspNetCore.OpenApi`,
> which generates the OpenAPI **document** but no interactive page — so there's nothing to browse out of the box.
> We add **Scalar** (the modern .NET 10 explorer): the template already calls `AddOpenApi()` for you, so you just add
> the `Scalar.AspNetCore` package (above) plus `MapOpenApi()` + `MapScalarApiReference()` in `Program.cs` (Block 3).
> The UI then lives at **`/scalar/v1`**. Don't burn trial time wondering why there's no docs page by default.

### Clean out the template noise

```bash
# delete the sample the template generated
rm CoursesApi/Controllers/WeatherForecast*.cs 2>/dev/null
rm CoursesApi/WeatherForecast.cs 2>/dev/null
```

Create the folders: `Domain/Entities`, `Application/DTOs`, `Application/Interfaces`,
`Application/Services`, `Infrastructure/Persistence`.

### `Domain/Entities/Course.cs`

```csharp
namespace CoursesApi.Domain.Entities;

// Domain entity = the shape we persist. Deliberately free of API/JSON concerns.
public class Course
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public int DurationMinutes { get; set; }
    public bool IsPublished { get; set; }
    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    // Navigation property: one course has many enrollments.
    public List<Enrollment> Enrollments { get; set; } = new();
}
```

### `Domain/Entities/Enrollment.cs`

```csharp
namespace CoursesApi.Domain.Entities;

public class Enrollment
{
    public int Id { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public DateTime EnrolledAtUtc { get; set; } = DateTime.UtcNow;

    // FK + back-reference. This back-reference (Enrollment.Course) is exactly
    // what creates the JSON serialization CYCLE in Block 4 if you return the entity.
    public int CourseId { get; set; }
    public Course Course { get; set; } = null!;
}
```

### `Infrastructure/Persistence/AppDbContext.cs`

```csharp
using CoursesApi.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace CoursesApi.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    // The options (incl. the SQLite connection string) are injected by DI.
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Course> Courses => Set<Course>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Course>(entity =>
        {
            entity.HasKey(c => c.Id);
            entity.Property(c => c.Title).IsRequired().HasMaxLength(200);

            entity.HasMany(c => c.Enrollments)
                  .WithOne(e => e.Course)
                  .HasForeignKey(e => e.CourseId)
                  .OnDelete(DeleteBehavior.Cascade);   // delete course → delete its enrollments
        });

        base.OnModelCreating(modelBuilder);
    }
}
```

### `appsettings.json`

```json
{
  "ConnectionStrings": {
    "Default": "Data Source=courses.db"
  },
  "Logging": {
    "LogLevel": {
      "Default": "Information",
      "Microsoft.AspNetCore": "Warning"
    }
  },
  "AllowedHosts": "*"
}
```

You'll wire `AddDbContext` in Block 3, but you can register it now if you prefer. To run migrations you need the
registration in place, so add this minimal line to `Program.cs` first:

```csharp
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Default")));
```

### First migration

```bash
cd CoursesApi
dotnet ef migrations add InitialCreate
dotnet ef database update     # creates courses.db with the schema
dotnet run                    # then open  http://localhost:<port>/scalar/v1
cd ..
```

### Git hygiene — create these BEFORE your first commit

If you `git add .` before a `.gitignore` exists, you'll track `bin/`, `obj/`, and `courses.db` — and a reviewer
cloning your repo *will* notice. Two files fix it. Run from the **solution root** (where `CoursesApi.sln` lives):

```bash
# .NET ships a comprehensive, ready-made ignore template
dotnet new gitignore        # creates .gitignore (covers bin/, obj/, .vs/, user files, etc.)
```

Then append the SQLite database files — the template doesn't know about them:

```gitignore
# --- SQLite (local dev DB; never commit it) ---
*.db
*.db-shm     # shared-memory file (WAL mode)
*.db-wal     # write-ahead log
```

> 🪤 **Why ignore `courses.db`?** It's generated by `dotnet ef database update` — anyone who clones can rebuild it
> the same way. Committing a binary DB causes noisy diffs and merge pain. The **migrations** are your source of
> truth for the schema, not the `.db` file. (The `-shm`/`-wal` files only appear in WAL mode, but ignore them now
> so they never sneak in.)

**`.gitattributes`** (same folder) — makes line endings consistent across machines and silences the LF/CRLF warning:

```gitattributes
# Normalize line endings: Git stores LF, checks out native on each OS.
* text=auto

# Source & text files → LF in the repo
*.cs    text diff=csharp
*.csproj text
*.json  text
*.md    text
*.sh    text eol=lf      # shell scripts must stay LF even on Windows

# Windows-native tooling files → CRLF
*.sln   text eol=crlf

# Binary — never touch line endings
*.db    binary
*.png   binary
*.ico   binary
```

> 🧭 **Work trail (order matters):** create `.gitignore` + `.gitattributes` **first**, then
> `git init` → `git add .` → `git commit -m "chore: scaffold Courses API with EF Core + SQLite"`.
> If you already committed `bin/`/`obj/`/`courses.db` by accident, untrack them without deleting:
> `git rm -r --cached bin obj courses.db` → then commit. The `.gitignore` only stops *future* tracking, not
> files Git already knows about — this is the #1 gotcha people hit.
> **Trial tip — why SQLite:** *"SQLite is zero-setup and file-based, perfect for a trial or local dev. The DbContext
> abstracts the provider, so swapping to SQL Server later is a one-line change in Program.cs plus a new migration."*

---

# BLOCK 2 — CRUD: DTOs → Service → Controller (90 min)

**Goal:** the full read/write loop, all 5 verbs, correct status codes, validation, manual mapping.

### `Application/DTOs/CourseDtos.cs`

```csharp
using System.ComponentModel.DataAnnotations;

namespace CoursesApi.Application.DTOs;

// OUTPUT: flat, no navigation cycles, no internal fields like CreatedAtUtc.
public record CourseDto(
    int Id,
    string Title,
    int DurationMinutes,
    bool IsPublished,
    int EnrollmentCount);

// INPUT (create): no Id (server assigns), no CreatedAt.
// NOTE the [property: ...] target — on a positional record an unqualified
// attribute applies to the constructor PARAMETER, but model validation reads
// the generated PROPERTY. The 'property:' target is what makes validation fire.
public record CreateCourseDto(
    [property: Required, StringLength(200, MinimumLength = 3)] string Title,
    [property: Range(1, 600)] int DurationMinutes,
    bool IsPublished);

// INPUT (update): same fields.
public record UpdateCourseDto(
    [property: Required, StringLength(200, MinimumLength = 3)] string Title,
    [property: Range(1, 600)] int DurationMinutes,
    bool IsPublished);
```

> 🪤 **Gotcha to OWN, not just memorize:** the `[property:]` target on records. If an interviewer asks why it's
> there, you say: *"On positional records the attribute defaults to the parameter; the validation pipeline inspects
> the property, so I target the property explicitly."* Few rusty candidates know this — it's free seniority points.

### `Application/Interfaces/ICourseService.cs`

```csharp
using CoursesApi.Application.DTOs;

namespace CoursesApi.Application.Interfaces;

// Controllers depend on THIS, not the concrete class → thin, testable, swappable.
public interface ICourseService
{
    Task<IReadOnlyList<CourseDto>> GetAllAsync(int page, int size, CancellationToken ct);
    Task<CourseDto?> GetByIdAsync(int id, CancellationToken ct);
    Task<CourseDto>  CreateAsync(CreateCourseDto dto, CancellationToken ct);
    Task<bool>       UpdateAsync(int id, UpdateCourseDto dto, CancellationToken ct);
    Task<bool>       DeleteAsync(int id, CancellationToken ct);
}
```

> 💡 The `CancellationToken` on every method is a small senior-signal: ASP.NET passes the request's token
> automatically, so a query is abandoned if the client disconnects. Cheap to add, looks pro.

### `Application/Services/CourseService.cs`

```csharp
using CoursesApi.Application.DTOs;
using CoursesApi.Application.Interfaces;
using CoursesApi.Domain.Entities;
using CoursesApi.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CoursesApi.Application.Services;

public class CourseService : ICourseService
{
    private readonly AppDbContext _db;
    public CourseService(AppDbContext db) => _db = db;   // DI hands us a scoped DbContext

    public async Task<IReadOnlyList<CourseDto>> GetAllAsync(int page, int size, CancellationToken ct)
    {
        // AsNoTracking: read-only, skip change tracking.
        // Projecting to the DTO INSIDE the query → EF emits SQL that selects only
        // the columns we need. No over-fetching, no entity ever leaves this method.
        return await _db.Courses
            .AsNoTracking()
            .OrderBy(c => c.Id)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(c => new CourseDto(
                c.Id, c.Title, c.DurationMinutes, c.IsPublished, c.Enrollments.Count))
            .ToListAsync(ct);
    }

    public async Task<CourseDto?> GetByIdAsync(int id, CancellationToken ct) =>
        await _db.Courses
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => new CourseDto(
                c.Id, c.Title, c.DurationMinutes, c.IsPublished, c.Enrollments.Count))
            .FirstOrDefaultAsync(ct);

    public async Task<CourseDto> CreateAsync(CreateCourseDto dto, CancellationToken ct)
    {
        var course = new Course
        {
            Title = dto.Title,
            DurationMinutes = dto.DurationMinutes,
            IsPublished = dto.IsPublished
        };

        _db.Courses.Add(course);
        await _db.SaveChangesAsync(ct);          // ← without this, nothing persists

        return new CourseDto(course.Id, course.Title, course.DurationMinutes, course.IsPublished, 0);
    }

    public async Task<bool> UpdateAsync(int id, UpdateCourseDto dto, CancellationToken ct)
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (course is null) return false;

        course.Title = dto.Title;
        course.DurationMinutes = dto.DurationMinutes;
        course.IsPublished = dto.IsPublished;

        await _db.SaveChangesAsync(ct);          // EF tracked the entity → UPDATE on save
        return true;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken ct)
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (course is null) return false;

        _db.Courses.Remove(course);
        await _db.SaveChangesAsync(ct);
        return true;
    }
}
```

### `Controllers/CoursesController.cs`

```csharp
using CoursesApi.Application.DTOs;
using CoursesApi.Application.Interfaces;
using Microsoft.AspNetCore.Mvc;

namespace CoursesApi.Controllers;

[ApiController]
[Route("api/[controller]")]                       // → /api/courses
public class CoursesController : ControllerBase
{
    private readonly ICourseService _service;
    public CoursesController(ICourseService service) => _service = service;

    // GET /api/courses?page=1&size=20
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CourseDto>>> GetAll(
        [FromQuery] int page = 1, [FromQuery] int size = 20, CancellationToken ct = default)
        => Ok(await _service.GetAllAsync(page, size, ct));

    // GET /api/courses/5
    [HttpGet("{id:int}")]
    public async Task<ActionResult<CourseDto>> GetById(int id, CancellationToken ct)
    {
        var course = await _service.GetByIdAsync(id, ct);
        return course is null ? NotFound() : Ok(course);
    }

    // POST /api/courses
    [HttpPost]
    public async Task<ActionResult<CourseDto>> Create([FromBody] CreateCourseDto dto, CancellationToken ct)
    {
        // [ApiController] auto-returns 400 + ProblemDetails if the DTO fails validation.
        var created = await _service.CreateAsync(dto, ct);

        // 201 Created + a Location header pointing at GET /api/courses/{id}.
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    // PUT /api/courses/5
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] UpdateCourseDto dto, CancellationToken ct)
        => await _service.UpdateAsync(id, dto, ct) ? NoContent() : NotFound();   // 204 on success

    // DELETE /api/courses/5
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
        => await _service.DeleteAsync(id, ct) ? NoContent() : NotFound();
}
```

> 🪤 **This fixes your quiz gap (#5).** Not `[POST]` → it's `[HttpPost]`. And a bare `IActionResult` won't give you
> 201 — `CreatedAtAction(...)` is what sets the **201 + Location header**. Status-code reflex:
> **GET→200**, **POST→201**, **PUT/DELETE→204**, **invalid→400**, **missing→404**.

> 🧭 **Work trail:** `git commit -m "feat: course CRUD endpoints with service layer and DTOs"`
> Test it now in the Scalar UI (`/scalar/v1`): POST a course, GET it back, PUT it, DELETE it. Watch the status codes.

---

# BLOCK 3 — Program.cs pipeline + CORS (45 min)

**Goal:** assemble the whole file from memory; drill the middleware order until it's automatic.

### `Program.cs` (the complete file)

```csharp
using CoursesApi.Application.Interfaces;
using CoursesApi.Application.Services;
using CoursesApi.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Scalar.AspNetCore;             // for MapScalarApiReference()

var builder = WebApplication.CreateBuilder(args);

// ---------- Services (DI container) ----------
builder.Services.AddControllers();
builder.Services.AddOpenApi();    // first-party OpenAPI doc generation (.NET 10). Scalar renders the UI below.

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Default")));

// Scoped = one instance per HTTP request — matches the DbContext lifetime.
builder.Services.AddScoped<ICourseService, CourseService>();

// CORS: let the Angular dev server (browser) call this API.
const string DevCors = "dev";
builder.Services.AddCors(options =>
    options.AddPolicy(DevCors, policy =>
        policy.WithOrigins("http://localhost:4200")   // Angular's default port
              .AllowAnyHeader()
              .AllowAnyMethod()));

var app = builder.Build();

// ---------- HTTP pipeline — ORDER MATTERS ----------
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();                 // serves the raw doc at /openapi/v1.json
    app.MapScalarApiReference();      // serves the interactive UI at /scalar/v1
    // (needs:  using Scalar.AspNetCore;  at the top of the file)
}

app.UseHttpsRedirection();

app.UseRouting();          // 1. which endpoint?
app.UseCors(DevCors);      // 2. CORS BEFORE auth
app.UseAuthentication();   // 3. who are you?      (no-op until you add JWT)
app.UseAuthorization();    // 4. are you allowed?
app.MapControllers();      // 5. run the endpoint   ← LAST

app.Run();

// Needed so the integration-test project can reference the app's entry point.
public partial class Program { }
```

> 🪤 **This fixes your quiz gap (#7b).** You had Authentication-before-Authorization right (good!), but `MapControllers`
> goes **LAST**, not first. Memorize the chant:
> **Routing → Cors → Authentication → Authorization → MapControllers.**

> 🪤 **`public partial class Program { }`** — with top-level statements, `Program` is auto-generated and internal.
> `WebApplicationFactory<Program>` (Block 5) can't see it without this line. Add it now; you'll thank yourself.

> 🧭 **Work trail:** `git commit -m "chore: configure DI, CORS, and request pipeline"`

---

# BLOCK 4 — The DTO live lesson (45 min)

**Goal:** *feel* the navigation-property cycle, so you never forget why DTOs exist. This is your quiz gap (#3:
"what did you mean by comes back huge?").

### Step 1 — seed a course with enrollments

In the Scalar UI (`/scalar/v1`), create a course. Then add a couple of enrollments directly (quickest: a throwaway endpoint or just
insert via a small POST — or temporarily add an enrollment in `CreateAsync`). Goal: one course that has 2+ enrollments.

### Step 2 — add a DELIBERATELY BAD endpoint to see the problem

```csharp
// ⚠️ TEMPORARY — added only to SEE the failure, then DELETE it.
// Inject AppDbContext into the controller for this experiment, or put it in the service.
[HttpGet("raw/{id:int}")]
public async Task<ActionResult<Course>> GetRaw(int id, CancellationToken ct)
{
    var course = await _db.Courses
        .Include(c => c.Enrollments)
        .FirstOrDefaultAsync(c => c.Id == id, ct);
    return course is null ? NotFound() : Ok(course);   // returns the ENTITY, not a DTO
}
```

### Step 3 — hit it and read the error

You get **one of two bad outcomes**:
- `System.Text.Json.JsonException: A possible object cycle was detected.`
  → because Course → Enrollments → each Enrollment.Course → its Enrollments → … forever.
- Or, if cycles are configured to be ignored, a **bloated payload** that repeats the whole course object inside
  every single enrollment. That's the "comes back huge."

Plus: you just leaked your DB structure (`CreatedAtUtc`, FKs) to the client.

### Step 4 — the fix is already in your code

Your real endpoints return `CourseDto` (flat, `EnrollmentCount` instead of the full list). No cycle, no bloat, no
leak. **Delete the `raw` endpoint now.**

> 🧭 **Work trail:** `git commit -m "docs: confirm DTO boundary prevents serialization cycles"` (after deleting raw)
> **Trial line:** *"I never return EF entities from controllers — navigation properties cause serialization cycles
> and over-fetching, and they leak the persistence model. DTOs give me a stable, intentional API contract."*

---

# BLOCK 5 — Backend tests (60 min) — ⏱️ *the buffer*

> If you're short on time, **skip to Block 6 (the Seam) now** and do this first thing tomorrow as a warm-up.
> The Seam is mandatory; tests are the thing to trade away under pressure.

**Goal:** one unit test (service, in-memory SQLite) + one integration test (real endpoints via `WebApplicationFactory`).
Be able to explain the **test pyramid**: many fast unit tests, fewer integration tests, very few slow E2E tests.

### `CoursesApi.Tests/Unit/CourseServiceTests.cs`

```csharp
using CoursesApi.Application.DTOs;
using CoursesApi.Application.Services;
using CoursesApi.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CoursesApi.Tests.Unit;

public class CourseServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _db;
    private readonly CourseService _sut;          // sut = system under test

    public CourseServiceTests()
    {
        // In-memory SQLite = a REAL SQL engine that lives only while the connection is open.
        // More faithful than EF's InMemory provider (it enforces relational constraints).
        // This is why I DON'T mock DbContext — mocking DbSet is painful and tests nothing real.
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        _db = new AppDbContext(options);
        _db.Database.EnsureCreated();             // build schema from the model
        _sut = new CourseService(_db);
    }

    [Fact]
    public async Task CreateAsync_PersistsCourse_AndReturnsDto()
    {
        // Arrange
        var dto = new CreateCourseDto("Clean Architecture 101", 90, true);

        // Act
        var result = await _sut.CreateAsync(dto, CancellationToken.None);

        // Assert
        Assert.True(result.Id > 0);
        Assert.Equal("Clean Architecture 101", result.Title);
        Assert.Equal(1, await _db.Courses.CountAsync());
    }

    [Fact]
    public async Task GetByIdAsync_ReturnsNull_WhenNotFound()
    {
        var result = await _sut.GetByIdAsync(999, CancellationToken.None);
        Assert.Null(result);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();                    // closing the connection drops the in-memory DB
    }
}
```

### `CoursesApi.Tests/Integration/CoursesApiFactory.cs`

```csharp
using CoursesApi.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace CoursesApi.Tests.Integration;

// Spins up the whole API in memory, but swaps the file DB for in-memory SQLite.
public class CoursesApiFactory : WebApplicationFactory<Program>
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        _connection.Open();

        builder.ConfigureServices(services =>
        {
            // Remove the app's real DbContext registration...
            services.RemoveAll<DbContextOptions<AppDbContext>>();

            // ...and register in-memory SQLite for tests.
            services.AddDbContext<AppDbContext>(opt => opt.UseSqlite(_connection));

            // Build the schema once.
            using var scope = services.BuildServiceProvider().CreateScope();
            scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreated();
        });
    }

    protected override void Dispose(bool disposing)
    {
        _connection.Dispose();
        base.Dispose(disposing);
    }
}
```

> 🪤 **Gotcha:** if you still hit *"more than one DbContext provider registered"*, also remove the non-generic
> `DbContextOptions` and any `DbConnection` descriptor before re-adding. EF versions register slightly different
> descriptors — removing `DbContextOptions<AppDbContext>` covers the common case.

### `CoursesApi.Tests/Integration/CoursesApiTests.cs`

```csharp
using System.Net;
using System.Net.Http.Json;
using CoursesApi.Application.DTOs;
using Xunit;

namespace CoursesApi.Tests.Integration;

public class CoursesApiTests : IClassFixture<CoursesApiFactory>
{
    private readonly HttpClient _client;
    public CoursesApiTests(CoursesApiFactory factory) => _client = factory.CreateClient();

    [Fact]
    public async Task Post_ThenGet_ReturnsCreatedCourse()
    {
        // create
        var create = new CreateCourseDto("Integration Testing", 60, true);
        var post = await _client.PostAsJsonAsync("/api/courses", create);
        Assert.Equal(HttpStatusCode.Created, post.StatusCode);

        var created = await post.Content.ReadFromJsonAsync<CourseDto>();
        Assert.NotNull(created);

        // read back
        var get = await _client.GetAsync($"/api/courses/{created!.Id}");
        get.EnsureSuccessStatusCode();
        var fetched = await get.Content.ReadFromJsonAsync<CourseDto>();
        Assert.Equal("Integration Testing", fetched!.Title);
    }

    [Fact]
    public async Task Post_WithBlankTitle_Returns400()
    {
        var invalid = new CreateCourseDto("", 60, true);    // Title is [Required]
        var response = await _client.PostAsJsonAsync("/api/courses", invalid);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
```

```bash
dotnet test     # both projects should be green
```

> 🧭 **Work trail:** `git commit -m "test: unit tests for service and integration tests for endpoints"`
> **Trial line:** *"Service logic gets fast unit tests against in-memory SQLite; endpoints get integration tests
> through WebApplicationFactory so routing, model binding, validation and the pipeline are all exercised. I keep
> E2E minimal."*

---

# BLOCK 6 — 🔗 THE SEAM (60 min) — *mandatory*

**Goal: end Day 1 with data from your .NET API rendered on an Angular page.** This de-risks the scariest part — the
wiring — *before* the trial, and sets up Day 2. You **will** hit the CORS error; you already know the fix (your quiz #1).

### Scaffold the frontend

```bash
ng new courses-web --standalone --routing --style=scss
cd courses-web
ng generate environments        # Angular 15+ doesn't create env files by default
```

> 🧭 **Git on the frontend — mostly done for you.** `ng new` **already runs `git init` and writes a `.gitignore`**,
> so you don't create one from scratch. Just confirm it ignores the right things — it should already cover:
> ```gitignore
> /node_modules     # huge, reinstallable via `npm install` — NEVER commit
> /dist             # build output
> /.angular/cache   # Angular CLI build cache
> /coverage         # test coverage reports
> *.log
> .DS_Store / Thumbs.db
> ```
> If any are missing, add them. Then drop in a matching **`.gitattributes`** (Angular doesn't create one):
> ```gitattributes
> * text=auto
> *.ts   text
> *.html text
> *.scss text
> *.json text
> *.md   text
> ```
>
> 🪤 **One repo or two?** Because both `dotnet` and `ng new` auto-init git, you'll have **two separate repos** by
> default (`CoursesApi/` and `courses-web/`) — totally fine, and arguably cleaner separation. **If you'd rather hand
> the reviewer a single repo to clone:** don't `git init` inside either; instead init at a parent folder containing
> both, delete the auto-created `courses-web/.git`, and use one root `.gitignore` that combines both sets:
> ```gitignore
> # backend
> [Bb]in/
> [Oo]bj/
> *.db
> *.db-shm
> *.db-wal
> # frontend
> **/node_modules/
> **/dist/
> **/.angular/cache/
> ```
> Either choice is defensible in the trial — just be ready to say which you picked and why.

### `src/environments/environment.ts` — fixes your quiz gap (#4: base URL config)

```typescript
export const environment = {
  production: false,
  // Your .NET HTTP port — check CoursesApi/Properties/launchSettings.json ("applicationUrl").
  apiBaseUrl: 'http://localhost:5000'
};
```

> 🪤 **The base URL lives HERE, not hardcoded in every service.** That's the whole answer to quiz #4. For prod you
> set `apiBaseUrl` in `environment.production.ts` and Angular swaps it at build time.

### `src/app/models/course.model.ts`

```typescript
export interface Course {
  id: number;
  title: string;
  durationMinutes: number;
  isPublished: boolean;
  enrollmentCount: number;
}
```

### `src/app/app.config.ts`

```typescript
import { ApplicationConfig } from '@angular/core';
import { provideRouter } from '@angular/router';
import { provideHttpClient } from '@angular/common/http';
import { routes } from './app.routes';

export const appConfig: ApplicationConfig = {
  providers: [
    provideRouter(routes),
    provideHttpClient()        // ← without this, HttpClient injection throws
  ]
};
```

### `src/app/services/course.service.ts`

```typescript
import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { Course } from '../models/course.model';
import { environment } from '../../environments/environment';

@Injectable({ providedIn: 'root' })     // singleton across the app
export class CourseService {
  private http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiBaseUrl}/api/courses`;

  getAll(): Observable<Course[]> {
    return this.http.get<Course[]>(this.baseUrl);
  }
}
```

### `src/app/features/courses/courses.component.ts`

```typescript
import { Component, inject, signal, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { CourseService } from '../../services/course.service';
import { Course } from '../../models/course.model';

@Component({
  selector: 'app-courses',
  standalone: true,
  imports: [CommonModule],
  templateUrl: './courses.component.html'
})
export class CoursesComponent implements OnInit {
  private service = inject(CourseService);

  // signals = synchronous component state (your Day-2 gap #9, previewed here)
  courses = signal<Course[]>([]);
  loading = signal(false);
  error   = signal<string | null>(null);

  ngOnInit(): void {
    this.loading.set(true);
    // HTTP is async → Observable. We .set() the signal from inside subscribe.
    this.service.getAll().subscribe({
      next:  list => { this.courses.set(list); this.loading.set(false); },
      error: ()   => { this.error.set('Failed to load courses'); this.loading.set(false); }
    });
  }
}
```

### `src/app/features/courses/courses.component.html`

```html
@if (loading()) {
  <p>Loading…</p>
} @else if (error()) {
  <p class="error">{{ error() }}</p>
} @else {
  <ul>
    @for (course of courses(); track course.id) {     <!-- track is REQUIRED (your quiz #8) -->
      <li>{{ course.title }} — {{ course.durationMinutes }} min ({{ course.enrollmentCount }} enrolled)</li>
    } @empty {
      <li>No courses yet.</li>
    }
  </ul>
}
```

Wire the component into a route in `app.routes.ts` (or drop `<app-courses />` into `app.component.html` for speed).

### Run both and watch the seam

```bash
# terminal 1
cd CoursesApi && dotnet run
# terminal 2
cd courses-web && ng serve
```

Open `http://localhost:4200`. Two outcomes:
- **Your seeded courses appear** → 🎉 the full stack is wired. Day 1 done.
- **CORS error in the browser console** (`No 'Access-Control-Allow-Origin' header`) → check, in order:
  1. `app.UseCors(DevCors)` is present **and** positioned after `UseRouting`, before `UseAuthorization`.
  2. The origin in the policy (`http://localhost:4200`) exactly matches where Angular is served.
  3. **Scheme/port match:** if `apiBaseUrl` points at `https://localhost:7xxx` but you ran the HTTP profile (or
     vice-versa), you get a mismatch. Align `apiBaseUrl` with the `applicationUrl` you're actually running.

> 🧭 **Work trail:** `git commit -m "feat: angular course list consuming the .NET API"`
> **Trial line:** *"CORS only applies in the browser — Scalar (same-origin) and Postman bypass it. The fix is a server-side policy
> in Program.cs allowing the frontend origin, registered after UseRouting and before UseAuthorization."* (You already
> nailed this in the quiz — say it with confidence.)

---

## ✅ End-of-Day-1 checklist

- [ ] Solution + API project + test project, all building
- [ ] `Course` + `Enrollment` entities, `AppDbContext`, migration applied (`courses.db` exists)
- [ ] `.gitignore` + `.gitattributes` in place; `git status` shows **no** `bin/`, `obj/`, or `courses.db` tracked
- [ ] All 5 CRUD endpoints working in the Scalar UI with correct status codes (201 on POST, 204 on PUT/DELETE)
- [ ] DTOs in, entities never returned; you've *seen* the cycle error and understand it
- [ ] `Program.cs` pipeline correct: Routing → Cors → Authentication → Authorization → MapControllers
- [ ] (buffer) `dotnet test` green — one unit + one integration test
- [ ] **Angular list rendering live data from the API; CORS resolved**
- [ ] You retyped at least Program.cs and the controller **from memory** once, no peeking

---

## 🎤 Trial talking points (the "why" answers — rehearse these out loud, ideally in German)

- **Why a service layer, no repository?** DbContext is already UoW + repository; a generic repo hides EF features.
- **Why DTOs?** Stable API contract; prevents serialization cycles, over-fetching, and leaking the DB model.
- **Why DI / scoped?** Loose coupling + testability; scoped matches the DbContext's per-request lifetime.
- **Why `async`/`await` everywhere?** Releases the thread during I/O — more throughput; never `.Result`/`.Wait()` (deadlocks).
- **CORS?** Browser-only same-origin protection; fixed server-side, not in Angular.
- **Signals vs Observables?** Signals for sync component state; Observables for async streams (HTTP, events).
- **Why no NgRx?** Overkill here; signals + services cover it until state gets genuinely complex.
- **Testing strategy?** Pyramid: many unit (in-memory SQLite), fewer integration (WebApplicationFactory), minimal E2E.

> And the most important posture, before you touch the keyboard: **ask what they want built, who the user is, and
> what "done" looks like. Then narrate as you code.** If something's rusty, say *"I haven't used X in a bit — I'd
> normally check the docs, that okay?"* That reads as honest and senior. Your ePlan reference already vouches for the
> rest.
