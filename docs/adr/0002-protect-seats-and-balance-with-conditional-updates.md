# 2. Protect seats and balances with conditional UPDATEs

## Status
Accepted

## Context
Fifty students can try to take the last ten seats of a course at the same moment. The first version read the
course, checked `seats_taken < capacity` in C# and wrote `seats_taken + 1` back. Under load every request read the
same old value: the contract test `Fifty_students_racing_for_ten_seats_fill_exactly_ten` confirmed **50**
enrollments for a course with **10** seats.

## Decision
The check and the change are one SQL statement, in both architectures:

```sql
UPDATE catalog.courses  SET seats_taken = seats_taken + 1 WHERE id = @id AND seats_taken < capacity;
UPDATE wallet.accounts  SET balance = balance - @price    WHERE student_id = @student AND balance >= @price;
```

One affected row means success, zero means the course is full or the balance is too low. PostgreSQL locks the row
for the update, so concurrent requests run one after another and each one sees the previous result. CHECK
constraints (`seats_taken <= capacity`, `balance >= 0`) stay as a last safety net.

## Alternatives
- `SELECT ... FOR UPDATE` and a check in C#: also correct, but needs two round trips and holds the lock longer.
- Optimistic concurrency (`xmin` / version column) with retries: the loser would have to retry, and retries pile up
  on a popular course.

## Consequences
- The race is solved inside one row, so it works the same in the monolith (one transaction) and in the
  microservices (each service updates its own table). Any difference measured later comes from the architecture,
  not from the locking strategy.
