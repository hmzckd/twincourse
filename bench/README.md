# Benchmark

Both architectures run in Docker with the **same total budget: 3 CPUs and 3 GB of RAM**, and the same k6 scenarios are
run against each.

## What is measured

| Scenario | Question |
|---|---|
| `enrollment.js` | How long until a client sees the final status of an enrollment (`CONFIRMED` / `REJECTED`), and how many enrollments per second are confirmed? |
| `seat-race.js` | 4 students who can pay and 4 who cannot race for 3 seats, 30 times. How many seats are sold? |
| `enrollment.js` at 40/s, plus `docker stats` and `pg_stat_database` | How much CPU does the whole stack use, and how many database rows are written per enrollment? |

`enrollment.js` measures from the start of `POST /api/enrollments` until the answer, or a later `GET`, shows a final
status. The client polls like a real one would: after 10 ms, then 20, 40, 80, and every 200 ms from then on. The
duration of the `POST` alone is reported too, because in the microservice version it says little about when the
enrollment is done. Each run starts with 15 s at 10 enrollments/s that is not counted; the script also runs a 30 s
warm-up first, so that JIT compilation and Wolverine's code generation are behind us.

## Budget

| Container | Monolith | Microservices |
|---|---|---|
| PostgreSQL | 1.0 CPU, 1 GB | 1.0 CPU, 1 GB |
| Monolith | 2.0 CPU, 2 GB | |
| RabbitMQ | | 0.35 CPU, 384 MB |
| Gateway | | 0.25 CPU, 256 MB |
| Catalog | | 0.25 CPU, 320 MB |
| Wallet | | 0.4 CPU, 320 MB |
| Enrollment | | 0.6 CPU, 448 MB |
| Notification | | 0.15 CPU, 320 MB |
| **Total** | **3.0 CPU, 3 GB** | **3.0 CPU, 3 GB** |

The services' shares follow what each one used in a run without limits at 40 enrollments/s. Every application logs at
`Warning`, so neither side pays for log lines the other does not write. k6 runs in its own container with 1 CPU,
outside the budget.

## Run

Requirements: Docker, at least 4 CPU cores and about 6 GB of free memory. Run one architecture at a time.

```powershell
./bench/run.ps1 -Architecture monolith
./bench/run.ps1 -Architecture services
./bench/run.ps1 -Architecture services -Rates 25,50,75,100
```

```bash
bench/run.sh monolith
bench/run.sh services 25 50 75 100
```

The script builds the images, starts the stack, waits until every route answers, records the start-up time and the
idle memory, runs the warm-up, the seat race, the cost probe and one 60 s run per rate (with 30 s of rest before each),
then removes the stack. Summaries are written to `bench/results/<architecture>/`; the raw k6 JSON next to them is not
committed.

The committed results come from `bench/run.sh monolith 25 50 100 200` and `bench/run.sh services 25 50 75 100` on a
4-core Linux machine with 16 GB of RAM. They are summarised in [docs/COMPARISON.md](../docs/COMPARISON.md#speed).
