# Monolith vs. microservices

TwinCourse is one product built twice: a modular monolith (`src/Monolith`) and five services behind a gateway
(`src/Services`). Both expose the same HTTP API and pass the same contract tests. This document collects what is
different between them, with the evidence for each point. Sections are added as the evidence is gathered.

## Same contract

`tests/Contract.Tests` holds 28 tests and one copy of the code. `TWINCOURSE_TARGET=monolith|services` picks the AppHost
they start, and CI runs them against both on every push (one matrix job each). None of them is skipped or written for
only one target.

To pass against the microservice version, the tests had to stop assuming that a write is visible everywhere at once.
Three techniques were enough:

| Technique | Why it is needed | Where |
|---|---|---|
| Poll the enrollment until it is no longer `PENDING` | The services answer `202 PENDING`; the result arrives after four messages | `Api.WaitUntilFinalAsync` |
| Wait for side effects with a deadline instead of reading once | A released seat and a notification arrive after the enrollment's final status | `Eventually.Equal` |
| Retry `404` for a course that was just created | The enrollment service knows a course only after `CourseCreated` reaches its copy (ADR 0003) | `Api.PostEnrollmentAsync` |

All three cost nothing against the monolith: the first poll already sees the final status, the first read already sees
the side effect and the first `POST` already finds the course. A test written only against the monolith, reading
`seatsLeft` right after a rejection, would pass there and fail against the services now and then.

## Impact on the API

`POST /api/enrollments` answers `202 Accepted` with a `Location` header in both versions. The monolith's body already
holds the final status (`CONFIRMED` or `REJECTED`); the services' body says `PENDING` and the client has to ask again.
The contract was designed for the slower of the two from the start. A monolith-only API would simply have answered
`201 Created` with the result.

## Consistency

| What a client sees | Monolith | Microservices |
|---|---|---|
| Enrollment status in the `POST` answer | Final | `PENDING`, final after the saga |
| `seatsLeft` when the payment fails | Never changes (rollback) | Drops by one, comes back after `ReleaseSeat` |
| A payment that fails holds a seat others could have had | No | Yes, until the release |
| A new course can be enrolled in | At once | After `CourseCreated` reaches the enrollment service |
| The same step is delivered twice | Cannot happen (one call) | Handled: inbox plus handlers that replay their stored decision |

The third row is the least obvious. In the monolith the conditional `UPDATE` on the course locks its row until the
transaction ends. A second student waits, sees the rollback, and takes the seat. In the services the seat reservation
is committed in the catalog database while the wallet is still deciding. A student who can pay and arrives in that
window gets `COURSE_FULL`, although the seat is free again a moment later. `HeldSeatTests` shows the sequence step by
step.

The contract test `Racing_students_with_and_without_enough_credits_keep_seats_and_credits_adding_up` therefore asserts
only what both versions guarantee: no more confirmations than seats, nobody without enough credits confirmed, and seats
and credits that add up once everything has settled. It does not assert how many seats were sold, because that number
is always 3 in the monolith and can be lower in the services.

## Resources

| | Monolith | Microservices |
|---|---|---|
| Database connection pools | 2 (EF Core, Wolverine) | 8 (2 per service) |
| Tables that exist only because of the split | 0 | 3 (`seat_reservations`, `payments`, the course copy) |
| Message types | 1 (`EnrollmentConfirmed`, local queue) | 9 (over RabbitMQ) |

The services' AppHost raises PostgreSQL's `max_connections` from 100 to 300. The 50-students test hit the limit with
the default: each service grows its own pools, and they do not shrink right away.
