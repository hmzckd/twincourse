# 3. The enrollment service keeps its own copy of courses

## Status
Accepted

## Context
To accept an enrollment the enrollment service must know whether the course exists (`404` otherwise) and what it
costs. In the monolith this is a method call into the catalog module. In the microservice version the course table
lives in the catalog database, which the enrollment service cannot reach.

## Decision
The catalog service publishes `CourseCreated` (id, title, price) through its outbox whenever a course is created.
The enrollment service listens and stores the values in its own `enrollment.courses` table. `POST /api/enrollments`
reads only that copy. Courses never change after creation, so the copy never goes stale; only creation has to arrive.

## Alternatives
- **Call the catalog service over HTTP on every enrollment.** Always up to date, but enrollments stop working whenever
  the catalog service is down or slow, and every enrollment pays one more network call.
- **Read the catalog database directly.** Breaks database per service: a change in the catalog schema would break
  another team's service.

## Consequences
- The enrollment service keeps working while the catalog service is down (as long as the course was created before).
- Right after a course is created there is a short window (milliseconds under normal load) in which the enrollment
  service does not know it yet and answers `404`. The monolith has no such window. The contract tests retry a `404`
  for a few seconds; the window is measured in `docs/COMPARISON.md`.
- One more table, one more message type and one more handler exist only because of the split.

## Consequences found later
- Coupons follow the same decision: `CouponCreated` fills `enrollment.coupons`. Each new piece of catalog data that
  an enrollment needs repeats the pattern (message, handler, copy table, migration). See *Cost of a change* in
  `docs/COMPARISON.md`.
