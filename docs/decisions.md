# Decisions

Why OrderFlow is built the way it is, and what each choice costs.

## Transactional outbox

**Problem.** Placing an order does two things: save a row and publish an event. If the process dies between them, or RabbitMQ is down, there is an order nobody hears about. Publishing first is worse: an event for an order that was never saved.

**Decision.** The event is written to an `OutboxMessage` table in the same transaction as the order. A background process then delivers it to RabbitMQ and retries until that works.

**Cost.** Delivery is at-least-once, so every consumer must cope with duplicates. The MassTransit inbox does that by recording the ID of each handled message. It also adds a little latency and some polling queries.

**What it does not cover.** Sending an email is not part of any transaction. If the notification service crashes after sending and before saving, the customer gets the email twice.

Code: [`Infrastructure/DependencyInjection.cs`](../src/Services/OrderService/OrderFlow.OrderService.Infrastructure/DependencyInjection.cs), [`CreateOrderCommandHandler.cs`](../src/Services/OrderService/OrderFlow.OrderService.Application/Features/Orders/Commands/CreateOrder/CreateOrderCommandHandler.cs)

## Saga, with an orchestrator

**Problem.** An order touches three databases. There is no single transaction across them, so if the email fails after the stock was reserved, something has to give the stock back.

**Decision.** `OrderSaga` is a state machine stored in the order database. It sends the next command after each reply, and on failure it sends the command that undoes the earlier step (`ReleaseStock`).

**Why not choreography,** where each service reacts to the others' events? With two services that is simpler, and it is how this project started. With three, no single place showed the order of the steps or what to undo.

**Cost.** The order service knows about the other steps, and the customer sees `Pending` for a moment: the system is eventually consistent.

**The hard part** is messages crossing. If the customer cancels while the reservation is still in flight, the saga waits in `Cancelled` and releases the stock when the late `StockReserved` arrives.

Code: [`OrderSaga.cs`](../src/Services/OrderService/OrderFlow.OrderService.Application/Sagas/OrderSaga.cs), [`OrderSagaTests.cs`](../tests/OrderFlow.OrderService.UnitTests/Sagas/OrderSagaTests.cs)

## RabbitMQ, not Kafka

The messages here are commands and events that one consumer handles once and then forgets. That is what a queue is for: per-message acknowledgement, retries and error queues come built in.

Kafka is a log. It is the better choice when several consumers read the same stream at their own pace, when old events must be replayed, or at a throughput far above this. None of that applies, and it would mean building retries and error handling by hand.

## Idempotency key

**Problem.** The client sends an order and the connection drops. Was it saved? Sending again may create a second order.

**Decision.** The client sends an `Idempotency-Key` header and reuses it when it retries. The same key returns the first order with `Idempotency-Replayed: true`. The same key with different content is a client bug and gets `422`.

Checking for the key before inserting is not enough: two requests can both find nothing. A **unique index** decides, and the loser of the race reads and returns the winner's order.

**Why the inbox is not enough.** The inbox removes duplicate *messages*. Two HTTP requests are two different orders with two different messages.

Code: [`CreateOrderCommandHandler.cs`](../src/Services/OrderService/OrderFlow.OrderService.Application/Features/Orders/Commands/CreateOrder/CreateOrderCommandHandler.cs), [`OrderSagaFlowTests.cs`](../tests/OrderFlow.OrderService.IntegrationTests/Api/OrderSagaFlowTests.cs)

## Two ways of handling concurrency

**Stock** uses one atomic statement: `UPDATE … SET Available = Available - @q WHERE Sku = @sku AND Available >= @q`. Reading the stock and writing it back would let two orders both take the last item. If no row was updated, there was not enough. A check constraint also forbids negative stock.

**Orders** use optimistic concurrency: `Status` is a concurrency token. If a cancel and a confirm race, one save fails; the HTTP caller gets `409`, and a consumer simply retries.

The difference is contention. Many orders want the same product, so failing and retrying would be constant there. Two writers on one order is rare.

Code: [`StockStore.cs`](../src/Services/InventoryService/OrderFlow.InventoryService.API/Data/StockStore.cs), [`StockStoreTests.cs`](../tests/OrderFlow.InventoryService.IntegrationTests/StockStoreTests.cs)

## Tests on real infrastructure

The integration tests first ran on SQLite and an in-memory bus. Those cannot test what matters here: SQL Server's unique-index errors, the outbox's locking, the migrations, or a message actually going through RabbitMQ.

Testcontainers starts a real SQL Server and RabbitMQ for each run and removes them afterwards. The saga's logic is still tested in memory, where it is fast and nothing about the database matters.

**Cost.** Docker is required, and starting the containers takes a while.

## OpenTelemetry

One order crosses four processes and several queues, and the logs of each show only its own part. OpenTelemetry gives them one trace ID. MassTransit carries it in the message headers and the outbox stores it with the message, so the trace survives even a broker outage.

OpenTelemetry is a standard: the code does not know about Jaeger, only an endpoint in `OTEL_EXPORTER_OTLP_ENDPOINT`. SQL queries are deliberately not traced, because three quarters of the spans were inbox and outbox bookkeeping.

Code: [`TelemetryExtensions.cs`](../src/BuildingBlocks/OrderFlow.BuildingBlocks.Observability/TelemetryExtensions.cs)

## One project for the inventory service

The order service has four projects (Domain, Application, Infrastructure, API) because it has rules worth isolating. The inventory service has two operations and one query. Splitting it the same way would add files and no clarity, so it is a single project.

## Left out on purpose

- **Sign-in.** It would add a lot of code and show nothing about messaging. Anyone can therefore cancel a pending order.
- **Server-side pricing.** The API trusts `totalPrice` from the client. A real shop would calculate it from the product.
- **Kubernetes.** Docker Compose is enough to run everything on one machine.
