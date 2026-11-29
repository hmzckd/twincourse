# TwinCourse

One small course platform, built twice: as a modular monolith and as microservices.
Both versions expose the same API and pass the same tests, so the differences between them can be measured.

Work in progress.

## Run the monolith

Requirements: .NET 10 SDK and Docker.

```bash
dotnet run --project src/AppHost.Monolith
```

The Aspire dashboard opens and shows the monolith and its PostgreSQL database.

## Run the tests

```bash
dotnet test
```
