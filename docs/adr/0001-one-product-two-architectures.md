# 1. Build one product twice: a modular monolith first, then microservices

## Status
Accepted

## Context
"Monolith or microservices?" is usually answered from opinion. We want to answer it with code and numbers.
That needs two implementations that do exactly the same job, so that any difference comes from the
architecture and not from the features.

## Decision
- TwinCourse is a small course platform (catalog, wallet, enrollment, notification).
- It is built first as a **modular monolith**: one application, one database, one schema per module.
  Modules call each other only through public interfaces.
- The same modules are then extracted into **microservices**, each with its own database, talking through
  RabbitMQ.
- Both versions stay in the repository and both keep running.
- Both versions expose the same HTTP API, defined in `src/Contracts`, and pass the same tests in
  `tests/Contract.Tests`. The tests choose the architecture with `TWINCOURSE_TARGET`.
- Only the API types (`Contracts`) and the shared host setup (`ServiceDefaults`) are shared. Business rules are
  written in each version on purpose, so each version can be read on its own.

## Consequences
- The rules exist twice. This is accepted: they are short, and sharing them would hide the real difference,
  which is how the rules are connected (one transaction vs. messages).
- The comparison in `docs/COMPARISON.md` can measure both versions under the same conditions.
