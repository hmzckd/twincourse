# TwinCourse

TwinCourse is a small course platform built twice with .NET 10: once as a modular monolith and once as four
microservices behind a gateway. Students top up credits, enroll in courses with a limited number of seats, pay with
their credits and get a notification. Both versions expose the same HTTP API and pass the same 41 contract tests, so
every difference between them can be measured instead of argued about: consistency, speed, resource use, what happens
when one part fails, and what a new feature costs. I built it to answer "monolith or microservices?" with evidence from
the same product, not with opinions.

[![CI](https://github.com/hmzckd/twincourse/actions/workflows/ci.yml/badge.svg)](https://github.com/hmzckd/twincourse/actions/workflows/ci.yml)

The full comparison, with how each number was measured, is in [docs/COMPARISON.md](docs/COMPARISON.md).

## Results at a glance

| | Monolith | Microservices |
| --- | --- | --- |
| Enrollment result | In the answer to the `POST` | After a saga of five messages: p50 81 ms at 25 enrollments/s |
| Highest rate tried on 3 CPUs and 3 GB | 200/s, p95 8 ms | Kept up with 50/s (p95 570 ms), not with 100/s |
| CPU at 40 enrollments/s | 0.49 cores | 1.62 cores |
| Database rows written per enrollment | 10.1 | 29.9 |
| Memory when idle | 131 MB | 592 MB |
| 3 seats, 4 students who can pay and 4 who cannot, 30 races | All 3 seats sold every time | All 3 sold in 6 races |
| One part stops | Everything stops | Only that part's work waits, nothing is lost |
| Adding discount coupons | 6 files, 1 migration, 1 deployment | 9 files, 2 migrations, 1 new message, 2 deployments in order |

## What it includes

- One contract (`src/Contracts`) and one contract test suite that runs against either version with
  `TWINCOURSE_TARGET=monolith|services`; CI runs it against both on every push
- A modular monolith with four modules, one schema each, an `Internal` namespace per module that an architecture test
  keeps private, and one transaction per enrollment
- Seats and balances protected by conditional `UPDATE`s, shown first with a failing test where a naive check
  confirmed all 50 students who raced for 10 seats
- Four services (catalog, wallet, enrollment, notification), each with its own PostgreSQL database, talking over
  RabbitMQ with Wolverine, behind a YARP gateway
- An orchestrated enrollment saga with a compensation step (`ReleaseSeat`) when the payment fails
- Transactional outbox and inbox in every service, handlers that give the same answer when a message arrives twice, and
  a dead letter queue after three attempts
- Tests that stop one part of the running system at a time (each service and RabbitMQ) and check that the work
  completes when it comes back
- One trace per request across all processes in the Aspire dashboard
- A k6 benchmark that runs both versions in Docker with the same CPU and memory budget
- The same feature (discount coupons) added to both versions, with the cost of each side counted

## How it fits together

The monolith is one process and one database. The enrollment module calls the catalog and wallet modules through
their public interfaces inside one transaction, and hands the notification to a durable local queue:

```mermaid
flowchart LR
    client([HTTP client])

    subgraph monolith [Monolith]
        catalog[Catalog module]
        wallet[Wallet module]
        enrollment[Enrollment module]
        notification[Notification module]
        enrollment -->|ICatalogModule| catalog
        enrollment -->|IWalletModule| wallet
        enrollment -.->|EnrollmentConfirmed<br/>durable local queue| notification
    end

    db[(PostgreSQL<br/>one schema per module)]

    client --> monolith
    monolith --> db
```

The microservice version splits the same modules into processes. Each one owns its database, and they only talk
through messages:

```mermaid
flowchart LR
    client([HTTP client])
    gateway[Gateway<br/>YARP]

    subgraph services [Services]
        catalog[Catalog]
        wallet[Wallet]
        enrollment[Enrollment]
        notification[Notification]
    end

    rabbit{{RabbitMQ}}
    db[(PostgreSQL<br/>one database per service)]

    client --> gateway
    gateway --> catalog
    gateway --> wallet
    gateway --> enrollment
    gateway --> notification
    catalog <--> rabbit
    wallet <--> rabbit
    enrollment <--> rabbit
    notification <--> rabbit
    services --> db
```

## How an enrollment moves through the services

```mermaid
sequenceDiagram
    participant C as Client
    participant E as Enrollment
    participant K as Catalog
    participant W as Wallet
    participant N as Notification

    C->>E: POST /api/enrollments
    E-->>C: 202 PENDING
    E->>K: ReserveSeat
    K-->>E: SeatReserved, or SeatRejected when the course is full
    E->>W: DebitCredits
    alt enough credits
        W-->>E: CreditsDebited
        E->>N: EnrollmentConfirmed
    else not enough credits
        W-->>E: DebitRejected
        E->>K: ReleaseSeat
    end
    C->>E: GET /api/enrollments/{id}
    E-->>C: CONFIRMED or REJECTED
```

The enrollment service keeps the saga's state in its `enrollments` table (ADR 0004) and its own copy of courses and
coupons (ADR 0003), so it can accept an enrollment while the catalog service is down. In the monolith the same steps
are one transaction: the seat, the payment and the enrollment are committed or rolled back together.

## Stack

| Area | Technology |
| --- | --- |
| API | ASP.NET Core 10 Minimal APIs on .NET 10 |
| Database | PostgreSQL 18, EF Core 10 with Npgsql, snake_case names, EF Core migrations |
| Messaging | Wolverine 6 with RabbitMQ 4, PostgreSQL inbox and outbox; a durable local queue in the monolith |
| Gateway | YARP with .NET service discovery |
| Orchestration and tracing | .NET Aspire 13 (AppHost, dashboard), OpenTelemetry |
| Tests | xUnit v3 on Microsoft Testing Platform, Aspire testing, NetArchTest |
| Benchmark | k6 in Docker, Docker Compose with CPU and memory limits |
| CI | GitHub Actions: build, contract tests and own tests against each version |

## Repository layout

```text
.
├── src/
│   ├── Contracts/            requests, responses, validation rules and error codes shared by both versions
│   ├── Monolith/             the modular monolith: Catalog, Wallet, Enrollment and Notification modules
│   ├── Services/
│   │   ├── Gateway/          YARP gateway, the single entry point
│   │   ├── Catalog/          courses, coupons and seat reservations
│   │   ├── Wallet/           balances and payments
│   │   ├── Enrollment/       the saga, and copies of courses and coupons
│   │   ├── Notification/     notifications for confirmed enrollments
│   │   └── Messaging/        message types and the shared Wolverine and RabbitMQ setup
│   ├── ServiceDefaults/      health checks, OpenTelemetry, problem responses
│   ├── AppHost.Monolith/     Aspire AppHost: monolith and PostgreSQL
│   └── AppHost.Services/     Aspire AppHost: gateway, four services, PostgreSQL and RabbitMQ
├── tests/
│   ├── Contract.Tests/       41 HTTP tests that run against either version
│   ├── Monolith.Tests/       module boundaries and the enrollment state machine
│   └── Services.Tests/       duplicate messages, held seats, dead letters, stopping one part at a time
├── bench/                    k6 scenarios, Compose files with equal budgets, run.ps1 and run.sh, results
├── docs/
│   ├── COMPARISON.md         every difference, with evidence
│   └── adr/                  architecture decision records
├── GLOSSARY.md               terms used in the code
└── Dockerfile                one build for all six applications
```

## Run locally

Requirements: .NET 10 SDK and Docker Desktop.

1. Start the monolith:

   ```powershell
   dotnet run --project src/AppHost.Monolith
   ```

   The Aspire dashboard opens with the monolith and its PostgreSQL. The API listens on `http://localhost:5100`.

2. Or start the microservices:

   ```powershell
   dotnet run --project src/AppHost.Services
   ```

   The dashboard shows the gateway, the four services, PostgreSQL and RabbitMQ. The API listens on
   `http://localhost:5200`, through the gateway.

3. Create a course, top up a student and enroll (port `5100` for the monolith, `5200` for the microservices):

   ```powershell
   $api = "http://localhost:5200/api"
   $course = (Invoke-RestMethod -Method Post "$api/courses" -ContentType "application/json" -Body '{"title":"Intro to SQL","priceCredits":80,"capacity":30}').id
   $student = [guid]::NewGuid().ToString()
   Invoke-RestMethod -Method Post "$api/students/$student/wallet/top-ups" -ContentType "application/json" -Body '{"amount":100}'
   $enrollment = Invoke-RestMethod -Method Post "$api/enrollments" -ContentType "application/json" -Body (@{ studentId = $student; courseId = $course } | ConvertTo-Json)
   Invoke-RestMethod "$api/enrollments/$($enrollment.id)"
   ```

   The monolith answers `CONFIRMED` at once. The microservices answer `PENDING` and show `CONFIRMED` a moment later.
   The trace of the request is on the dashboard's **Traces** page.

4. To see a partial failure, stop `wallet` on the dashboard's **Resources** page, enroll again (it stays `PENDING`),
   then start `wallet` again (it becomes `CONFIRMED`).

## Checks

The tests need the .NET 10 SDK and a running Docker, because Aspire starts PostgreSQL and RabbitMQ for them:

```powershell
dotnet test
```

The contract tests run against the monolith by default. Against the microservices:

```powershell
$env:TWINCOURSE_TARGET = "services"; dotnet test --project tests/Contract.Tests
```

The contract tests cover courses, coupons, wallets, enrollments, notifications, 50 students racing for 10 seats, and
students with and without enough credits racing for the same seats. They wait for results where the microservices
are only eventually consistent, so the same test passes against both. `Monolith.Tests` keeps the modules' internals
private and checks the enrollment state machine. `Services.Tests` sends the same message twice to every handler,
shows a held seat turning another student away, checks the dead letter queue, and stops each service and RabbitMQ in
turn while requests keep coming.

## Benchmark

Both versions run in Docker with the same budget of 3 CPUs and 3 GB of RAM, and k6 measures the time from
`POST /api/enrollments` until the client sees the final status:

```powershell
./bench/run.ps1 -Architecture monolith -Rates 25,50,100,200
./bench/run.ps1 -Architecture services -Rates 25,50,75,100
```

How the budget is split, what is measured and the results are in [bench/README.md](bench/README.md).

## API overview

Both versions expose the same endpoints. Errors are `application/problem+json` with a `code` field.

| Endpoint | Purpose |
| --- | --- |
| `POST /api/courses` | Create a course: `title`, `priceCredits`, `capacity` |
| `GET /api/courses` | List courses with `seatsLeft` |
| `GET /api/courses/{id}` | One course |
| `POST /api/courses/{id}/coupons` | Create a coupon for a course: `code` (3–20 capital letters or digits), `percentOff` (1–99) |
| `POST /api/students/{id}/wallet/top-ups` | Add credits: `amount` |
| `GET /api/students/{id}/wallet` | Balance and the latest transactions |
| `POST /api/enrollments` | Enroll: `studentId`, `courseId`, optional `couponCode`. Answers `202` with a `Location` header |
| `GET /api/enrollments/{id}` | `PENDING`, `CONFIRMED`, or `REJECTED` with `COURSE_FULL` or `INSUFFICIENT_CREDITS` |
| `GET /api/students/{id}/notifications` | Notifications for confirmed enrollments |

| Status | When |
| --- | --- |
| `400` | Invalid request, for example an empty title, a capacity of 0 or a lowercase coupon code |
| `404` | Unknown course, coupon or enrollment (`COURSE_NOT_FOUND`, `COUPON_NOT_FOUND`, `ENROLLMENT_NOT_FOUND`) |
| `409` | The student is already enrolled in the course (`ALREADY_ENROLLED`), or the coupon exists (`COUPON_EXISTS`) |

## Design decisions

| ADR | Decision |
| --- | --- |
| [0001](docs/adr/0001-one-product-two-architectures.md) | Build one product twice: a modular monolith first, then microservices |
| [0002](docs/adr/0002-protect-seats-and-balance-with-conditional-updates.md) | Protect seats and balances with conditional `UPDATE`s |
| [0003](docs/adr/0003-enrollment-keeps-its-own-copy-of-courses.md) | The enrollment service keeps its own copy of courses |
| [0004](docs/adr/0004-orchestrated-saga-with-state-in-the-enrollments-table.md) | Enrollment is an orchestrated saga whose state lives in the enrollments table |

## Non-goals

- Authentication: student ids come with the request
- Cancelling an enrollment and refunds
- Timeouts for enrollments that stay `PENDING` while a service is down (ADR 0004)
- Kubernetes or a cloud deployment: everything runs locally

## Roadmap

- An alert, or a timeout with a refund, for enrollments that stay `PENDING` too long
- Short timeouts in the gateway, so a stopped service fails fast instead of holding the request
- Separate database servers per service, to make failures truly independent
- A run of the benchmark on several machines, where the services can be scaled one by one
