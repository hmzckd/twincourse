# Glossary

| Term | Meaning in TwinCourse |
|---|---|
| **Course** | Something a student can enroll in. It has a title, a price in credits and a capacity (number of seats). |
| **Seat** | One place in a course. A course is full when every seat is taken. |
| **Credits** | The money of the platform. Students top up their wallet with credits and spend them on courses. |
| **Wallet** | A student's credit balance plus the list of every movement (top-ups and payments). |
| **Enrollment** | A student's request to join a course, and its result: `PENDING`, `CONFIRMED` or `REJECTED`. |
| **Module** | One business area (Catalog, Wallet, Enrollment, Notification). In the monolith it is a folder with its own database schema; in the microservice version it is its own service with its own database. |
| **Monolith** | One deployable application that contains every module and talks to one database. |
| **Microservice** | One deployable application per module, each with its own database, talking to the others through messages. |
| **Contract** | The public HTTP API. Both architectures expose the same contract and pass the same contract tests. |
| **AppHost** | The .NET Aspire project that starts an architecture and everything it needs (databases, broker) with one command. |
| **Gateway** | The single entry point of the microservice version (YARP). It forwards each request to the service that owns it, so clients see one address, just like with the monolith. |
| **Database per service** | Each microservice owns one database and is the only one that gets its connection string. Another service that needs the data has to ask for it or keep its own copy. |
| **Outbox** | Messages are written into the same database transaction as the data change, and sent to RabbitMQ only after the commit. Either both happen or neither does. Wolverine provides it. |
| **Course copy** | The enrollment service's own table of course id, title and price, filled from `CourseCreated` messages (ADR 0003). |
| **Coupon copy** | The enrollment service's own table of coupon codes and their percentage off per course, filled from `CouponCreated` messages, like the course copy. |
| **Saga** | One business action (an enrollment) carried out as several local transactions in different services, chained by messages. The enrollment service drives it and keeps its state in `enrollments.status` (ADR 0004). |
| **Compensation** | The step that undoes an earlier, already committed step when a later one fails. Here: `ReleaseSeat` gives the seat back after the wallet rejects the payment. The monolith gets the same effect from a rollback. |
| **Idempotent handler** | A message handler that gives the same result however many times the same message arrives. Each handler first records its decision per `enrollment_id`; a repeated message replays that decision instead of acting again. |
| **Dead letter queue** | Where a message goes after it has failed every retry (here: 3 attempts), so it stops blocking the queue and a person can look at it. Wolverine uses RabbitMQ's `wolverine-dead-letter-queue`. |
| **Partial failure** | One part of a distributed system is down while the others keep running. Here: a stopped service only stops its own work; messages for it wait in its queue or in the sender's outbox (`PartialFailureTests`). The monolith fails as a whole. |
| **Distributed trace** | One trace that follows a request across processes. Wolverine carries the trace context in every message, so the Aspire dashboard shows an enrollment from the gateway through all four services as one trace. |
