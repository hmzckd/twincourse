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
| A new coupon can be used | At once | After `CouponCreated` reaches the enrollment service |
| The same step is delivered twice | Cannot happen (one call) | Handled: inbox plus handlers that replay their stored decision |

The third row is the least obvious, and it is measurable. In `bench/seat-race.js` 4 students who can pay and 4 who
cannot race for 3 seats, 30 times:

| Seats sold | 3 of 3 | 2 of 3 | 1 of 3 | 0 of 3 |
|---|---|---|---|---|
| Monolith | 30 races | 0 | 0 | 0 |
| Microservices | 6 races | 20 | 4 | 0 |

In the monolith the conditional `UPDATE` on the course locks its row until the transaction ends. A second student waits, sees the rollback, and takes the seat. In the services the seat reservation
is committed in the catalog database while the wallet is still deciding. A student who can pay and arrives in that
window gets `COURSE_FULL`, although the seat is free again a moment later. `HeldSeatTests` shows the sequence step by
step.

The contract test `Racing_students_with_and_without_enough_credits_keep_seats_and_credits_adding_up` therefore asserts
only what both versions guarantee: no more confirmations than seats, nobody without enough credits confirmed, and seats
and credits that add up once everything has settled. It does not assert how many seats were sold, because that number
is always 3 in the monolith and is usually lower in the services.

## Speed

Both versions run in Docker with the same total budget of 3 CPUs and 3 GB of RAM, and k6 measures the time from
`POST /api/enrollments` until the client sees `CONFIRMED` or `REJECTED`. How the budget is split and how the client
polls is described in [bench/README.md](../bench/README.md). Numbers from a 4-core Linux machine:

| Enrollments per second | Monolith p50 / p95 | Microservices p50 / p95 | Microservices confirmed per second |
|---|---|---|---|
| 25 | 6 ms / 9 ms | 81 ms / 325 ms | 25.0 |
| 50 | 5 ms / 8 ms | 165 ms / 570 ms | 49.9 |
| 75 | | 2.7 s / 18.1 s | 61.4 |
| 100 | 4 ms / 7 ms | 5.4 s / 26.5 s | 14.7 (2,817 still `PENDING` after 30 s) |
| 200 | 4 ms / 8 ms | | |

- The monolith kept up with every rate that was tried, 200 per second included, with a p95 under 10 ms.
- The microservices kept up with 50 per second. At 75 the queues started to grow, and at 100 most enrollments were
  still waiting after 30 seconds. In an earlier run with a different CPU split the knee was in the same place (75 per
  second still held with a p95 of 361 ms, 100 did not), so the limit on this machine lies between 50 and 100.
- The services' `POST` alone is fast (p50 3.6 ms at 25 per second, faster than the monolith's 5.7 ms) because it only
  writes a `PENDING` row and a message. That number says nothing about when the student is enrolled.
- The services' times are rounded up to the client's next poll (after 10, 30, 70, 150, 310 ms, then every 200 ms).
  That is part of what a client of a `202` API pays.

Where the work goes, at 40 enrollments per second:

| | Monolith | Microservices |
|---|---|---|
| CPU in use, all containers | 0.49 cores | 1.62 cores |
| Database rows written per enrollment (top-up included) | 10.1 | 29.9 |
| Messages through RabbitMQ per enrollment | 0 | 5 |

Every message is written to the sender's outbox, deleted after it is sent, written to the receiver's inbox and marked
as handled. Five messages per enrollment explain most of the extra rows. Near the limit, PostgreSQL, the enrollment
service and the gateway were each using all of their CPU share.

## When one part fails

`PartialFailureTests` stops one part of the microservice version through Aspire, tries every kind of request while it
is down, and starts it again:

| Stopped | Course list | Wallet top-up | New enrollment | Notifications | After the restart |
|---|---|---|---|---|---|
| Catalog | Fails | Works | Accepted, stays `PENDING` | Work | Confirmed, the seat is taken |
| Wallet | Works | Fails | Accepted, stays `PENDING`, the seat is held | Work | Confirmed, the credits are debited |
| Enrollment | Works | Works | Fails | Work | |
| Notification | Works | Works | Confirmed | Fail | The notification arrives |
| RabbitMQ | Works | Works | Accepted, stays `PENDING` (`ReserveSeat` waits in the outbox) | Work | Confirmed |

Nothing is lost: a message for a stopped service waits in its durable RabbitMQ queue, and a message that cannot reach
RabbitMQ waits in the sender's outbox table. The work is late, not gone.

The monolith has one row instead of five: when its process stops, every request fails. What it does keep is the same
promise for the work it has accepted: an enrollment is either committed or rolled back, and a committed
`EnrollmentConfirmed` waits in the durable local queue in its database until the notification module handles it, also
after a restart.

Three things the table does not show:

- **PostgreSQL is still a single point of failure.** The four service databases live in one PostgreSQL container, so
  stopping it stops both versions completely. Database per service only gives independent failures when the
  databases are on separate servers, which multiplies the cost in the *Resources* table below.
- **Waiting has a price.** There is no timeout (ADR 0004). While the wallet is down, every new enrollment holds a seat,
  so a course can look full to others for as long as the outage lasts. A production system would need an alert on
  enrollments that stay `PENDING`, or a timeout with a refund flow.
- **A stopped service can make callers hang instead of fail.** Under Aspire, a request to a stopped service is accepted
  by Aspire's local proxy and only fails when YARP gives up after its default 100 s. The tests stop waiting after 5 s.
  In the Docker Compose stack the same request fails at once with `502`. A gateway in production needs short timeouts.

## Debugging

The Aspire dashboard shows one trace per request in both versions, because Wolverine carries the trace context in
every message. In the monolith the trace of `POST /api/enrollments` stays in one process: the HTTP request, its SQL
commands, and the local queue hand-off to the notification module. In the microservices the same request becomes one
trace through five processes: gateway, enrollment, catalog, enrollment, wallet, enrollment, notification, with
RabbitMQ in between each hop. Following one enrollment is still possible, but it now needs the tracing that the
monolith could have done without.

## Cost of a change

To see what the split costs while the product grows, one feature was added to both versions in the same way:
discount coupons. `POST /api/courses/{id}/coupons` creates a code with a percentage off (1 to 99, so a price never
drops to zero), and `POST /api/enrollments` takes an optional `couponCode`. The shared part was written once:
`src/Contracts` (3 files, +35/−1) and 13 new contract tests (2 files, +138/−6), green against both versions.

| Hand-written code, without generated migrations | Monolith | Microservices |
|---|---|---|
| Files changed | 6 | 9 |
| Lines added / removed | 80 / 4 | 116 / 1 |
| Projects touched | 1 | 3 (catalog, enrollment, shared messaging) |
| Database migrations | 1 | 2, in two databases |
| New message types | 0 | 1 (`CouponCreated`, with its own exchange) |
| New copy of another service's data | 0 | 1 (`enrollment.coupons`) |
| New tests only one version needs | 0 | 1 (a repeated `CouponCreated` leaves one copy) |
| Deployments | 1 | 2, enrollment before catalog |

The line count is close. What differs is where the lines go. In the monolith the enrollment module asks the catalog
module for the coupon with one method call (`ICatalogModule.FindCouponPercentOffAsync`), inside the same transaction.
The enrollment service cannot ask the catalog service while it accepts an enrollment (ADR 0003), so the coupon has to
travel: catalog writes it and publishes `CouponCreated` through its outbox, enrollment stores it in its own copy with
an idempotent handler. 44 of the services' 116 new lines (the message, its exchange, the handler and the copy table)
exist only to move the data.

Two consequences do not show up in a line count:

- **Deployment order.** If the catalog service ships first, its `CouponCreated` messages reach an enrollment service
  that has no handler for them, and those coupons are missing from the copy unless someone sends the messages again. The
  enrollment service has to go first. The monolith ships as one unit.
- **A new coupon is not usable at once.** Measured locally without load (`POST` the coupon, then enroll with it at
  once, 30 times, twice): the first enrollment was refused with `COUPON_NOT_FOUND` in 7 and in 12 of the 30 tries; the
  coupon worked at most 165 ms after its `201`. A new course behaves the same (first enrollment refused in 14 of 30,
  usable after at most 250 ms; the very first message after start-up took 2.1 s). For the client a `404` is
  ambiguous: it cannot tell "no such coupon" from "not there yet".

## Resources

| | Monolith | Microservices |
|---|---|---|
| Containers | 2 | 7 |
| Ready after `docker compose up` | 6.7 s | 28–39 s (three runs) |
| Memory when idle | 131 MB | 592 MB |
| Database connection pools | 2 (EF Core, Wolverine) | 8 (2 per service) |
| Tables that exist only because of the split | 0 | 3 (`seat_reservations`, `payments`, the course copy) |
| Message types | 1 (`EnrollmentConfirmed`, local queue) | 9 (over RabbitMQ) |

The services' AppHost raises PostgreSQL's `max_connections` from 100 to 300. The 50-students test hit the limit with
the default: each service grows its own pools, and they do not shrink right away.
