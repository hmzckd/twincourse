# 4. Enrollment is an orchestrated saga whose state lives in the enrollments table

## Status
Accepted

## Context
In the monolith an enrollment is one database transaction across catalog, wallet and enrollment (ADR 0002). In the
microservice version the seat, the money and the enrollment row live in three databases, so no single transaction
can cover them. The steps must be coordinated with messages, and a failed step must undo the earlier ones.

## Decision
- The **enrollment service orchestrates** the steps: it sends `ReserveSeat` to catalog, then `DebitCredits` to wallet,
  and decides the outcome. Catalog and wallet only answer; they never talk to each other.
- The saga state is the `enrollments.status` column (`Pending`, `Confirmed`, `Rejected`). Every change is a
  conditional update (`WHERE status = 'Pending'`), so a late or repeated message cannot change a finished enrollment.
- The handlers are plain Wolverine message handlers. Wolverine's `Saga` base class is not used, so every step and
  the place where the state is stored stay visible in the code.
- Catalog and wallet record their decision per enrollment (`seat_reservations`, `payments`, keyed by enrollment id)
  and answer a repeated request with the recorded decision instead of deciding again.
- There is no timeout. Messages are stored in outboxes and durable queues and are not lost, so a step whose service
  is down simply waits.

## Alternatives
- **Choreography** (each service reacts to the previous event, no coordinator): fewer messages, but the flow is spread
  over three services and nobody owns the decision "is this enrollment confirmed?".
- **A timeout that rejects slow enrollments**: the wallet could still debit after the timeout, which would need a refund
  flow. Waiting is simpler and correct as long as no message is lost.

## Consequences
- `POST /api/enrollments` answers `202 PENDING`; the result arrives a few hundred milliseconds later.
- Three extra tables (`seat_reservations`, `payments`, the course copy) and nine message types exist only because of
  the split.
- The compensation (`ReleaseSeat` after `DebitRejected`) has to be written by hand. In the monolith a rollback does it.

## Consequences found later
- Between `SeatReserved` and the wallet's answer the seat is taken in the catalog database, even when the payment is
  about to fail. A student who can pay and arrives in that window gets `COURSE_FULL`, and the seat is free again a few
  milliseconds later (`HeldSeatTests`). In the monolith the conditional update locks the course row until the
  transaction ends, so the next student waits for the rollback and gets the seat. See `docs/COMPARISON.md`.
