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

## Run the microservices

```bash
dotnet run --project src/AppHost.Services
```

The dashboard shows the gateway, the four services, PostgreSQL (one database per service) and RabbitMQ.

## Run the tests

```bash
dotnet test
```

The contract tests run against the monolith by default. To run them against the microservices:

```bash
TWINCOURSE_TARGET=services dotnet test --project tests/Contract.Tests
```

## Run the benchmark

Both versions in Docker with the same CPU and memory budget, measured with k6: see [bench/README.md](bench/README.md).

What is different between the two versions, and how it was measured: [docs/COMPARISON.md](docs/COMPARISON.md).
