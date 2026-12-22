# OrderFlow 🚀

> **OrderFlow** is an event-driven, distributed order processing microservices platform built with **.NET 10**, **Clean Architecture**, **CQRS**, **YARP API Gateway**, **MassTransit**, **RabbitMQ**, **SQL Server**, a **Saga**, and the **Transactional Outbox Pattern**.

[![CI](https://github.com/amrmohamedradi/OrderFlow/actions/workflows/ci.yml/badge.svg)](https://github.com/amrmohamedradi/OrderFlow/actions/workflows/ci.yml)
[![Open in GitHub Codespaces](https://github.com/codespaces/badge.svg)](https://codespaces.new/amrmohamedradi/OrderFlow)

![An order is placed and confirmed. A second one is cancelled because there is not enough stock. RabbitMQ is then stopped, a third order is still accepted, and it confirms itself once RabbitMQ is back.](docs/demo.gif)

The recording is the real system, including RabbitMQ actually being stopped and started. [Full-quality video](docs/demo.mp4).

**[Why it is built this way](docs/decisions.md)**: outbox, saga, RabbitMQ or Kafka, idempotency, concurrency, and what each choice costs.

---

## 📐 Architecture Overview

```mermaid
flowchart LR
    B([Browser / API client]) -->|HTTP| G[API Gateway<br/>YARP + web UI + rate limit]
    G --> O[OrderService<br/>+ saga]
    G --> I[InventoryService]
    G --> N[NotificationService]
    O <--> R{{RabbitMQ}}
    I <--> R
    N <--> R
    O --- ODB[(Orders, saga<br/>Outbox)]
    I --- IDB[(Stock<br/>Inbox/Outbox)]
    N --- NDB[(Notifications<br/>Inbox/Outbox)]
    N -->|email| M[SMTP]
```

No transaction spans the services. A saga in OrderService sends one step at a time, and undoes the earlier steps when a later one fails:

```mermaid
stateDiagram-v2
    [*] --> ReservingStock: order created
    ReservingStock --> NotifyingCustomer: stock reserved
    NotifyingCustomer --> Completed: email sent, order Confirmed
    ReservingStock --> Cancelled: not enough stock
    NotifyingCustomer --> Cancelled: email failed, stock released
```

An order starts as `Pending` and ends as `Confirmed` or `Cancelled`, with the reason. The customer can also cancel it while it is `Pending`; a late event never revives a cancelled order.

### One order, traced across four processes

![Jaeger showing one order as a single trace through the gateway, order, inventory and notification services.](docs/trace.png)

---

## ✨ Key Architectural & Resilience Patterns

- **Clean Architecture & CQRS**: Strict separation of concerns between `Domain`, `Application`, `Infrastructure`, and `API` layers.
- **YARP API Gateway**: Single, unified reverse-proxy entry point routing external requests to internal microservices.
- **Saga with Compensation**: A MassTransit state machine drives each order through stock, email and confirmation, and releases the stock if the email fails.
- **Idempotent API**: Retrying `POST /api/orders` with the same `Idempotency-Key` returns the first order instead of creating a second one.
- **No Overselling**: Stock is checked and taken in one atomic `UPDATE`; a test races 20 orders for 3 items.
- **Transactional Outbox Pattern**: Orders and outbox event messages are saved atomically within the same database transaction. Prevents data loss during message broker downtime.
- **Consumer Inbox & Deduplication**: MassTransit `InboxState` guarantees idempotent event consumption and guards against duplicate event processing.
- **Distributed Tracing**: OpenTelemetry follows an order through HTTP, the outbox and RabbitMQ in one trace. The gateway returns its ID in `X-Trace-Id`.
- **Correlated Logs**: `X-Correlation-ID` header propagation attached to Serilog `LogContext` across HTTP requests, MediatR commands, and RabbitMQ message headers.
- **Health Checks**: Standardized `/health/live` (process health) and `/health/ready` (SQL Server & RabbitMQ readiness) endpoints.
- **Email Retries with Backoff**: A failed email is attempted 4 times over about 45 seconds. Only then is the notification stored as `Failed`, the order cancelled and its stock released.
- **Optimistic Concurrency**: If a cancel and a confirm race on the same order, only one wins; the losing HTTP request gets `409 Conflict`.
- **Rate Limiting**: The gateway limits writes to 20 per minute per IP (`RateLimiting__WritesPerMinute`).

---

## 🛠️ Technology Stack

| Component | Technology / Library |
| :--- | :--- |
| **Framework** | .NET 10 / ASP.NET Core |
| **API Gateway** | YARP (Yet Another Reverse Proxy) |
| **Mediation & CQRS** | MediatR |
| **Validation** | FluentValidation + Pipeline Behaviors |
| **Messaging & Bus** | MassTransit v8.1.3 + RabbitMQ 3 |
| **Reliability** | MassTransit EF Core Transactional Outbox / Inbox |
| **ORM & Database** | Entity Framework Core 10 + SQL Server 2022 |
| **Observability** | OpenTelemetry + Jaeger, Serilog |
| **Testing** | xUnit, FluentAssertions, WebApplicationFactory, Testcontainers (SQL Server, RabbitMQ) |
| **Containerization** | Docker, Docker Compose |

---

## 🔌 Microservices & Endpoints

| Service | Internal Port | Docker Host Port | Public Routes |
| :--- | :---: | :---: | :--- |
| **ApiGateway** | `8080` | **`5000`** | Web UI at `/`, all `/api/*` routes below, `/docs`, `/health/live` |
| **OrderService** | `8080` | `5001` (localhost only) | `POST /api/orders`, `GET /api/orders`, `GET /api/orders/{id}`, `POST /api/orders/{id}/cancel` |
| **InventoryService** | `8080` | `5003` (localhost only) | `GET /api/products` |
| **NotificationService** | `8080` | `5002` (localhost only) | `GET /api/notifications/{orderId}` (`204` until processed) |
| **Mailbox** (smtp4dev) | `80` | `8025` (localhost only) | Every email the system sends: `http://localhost:8025` |
| **Jaeger** | `16686` | `16686` (localhost only) | Traces: `http://localhost:16686` |
| **RabbitMQ Management** | `15672` | `15672` (localhost only) | `http://localhost:15672` (orderflow/orderflow) |
| **SQL Server** | `1433` | `1433` (localhost only) | `localhost,1433` (sa/YourStrong@Pass123) |

All three services also expose `/health/live`, `/health/ready` and `/docs`. The passwords are local defaults; copy `.env.example` to `.env` to change them.

> ⚠️ **There is no authentication.** Read endpoints mask email addresses, but customer names are visible and anyone can cancel a pending order. Add authentication before using this for real orders.

---

## 🚀 Quick Start with Docker Compose

### Prerequisites
- [Docker](https://www.docker.com/products/docker-desktop/) with about 4 GB of memory available
- [.NET 10 SDK](https://dotnet.microsoft.com/download), only to run the tests (which also need Docker) or develop

### Step 1: Clone & Navigate
```bash
git clone https://github.com/amrmohamedradi/OrderFlow.git
cd OrderFlow
```

### Step 2: Spin Up Infrastructure & Microservices
```bash
docker compose up -d --build
```

### Step 3: Verify the Whole Flow
```bash
./scripts/e2e.sh
```
The script places an order that must end `Confirmed` and one that must be `Cancelled` for lack of stock. Then open:

- `http://localhost:5000`: place an order and watch it move
- `http://localhost:8025`: read the email it sent
- `http://localhost:16686`: follow it through the services in Jaeger
- `http://localhost:5000/docs`: Swagger UI

---

## 📖 API Usage & Request Examples

### 1. Create a New Order (via Gateway)

```http
POST http://localhost:5000/api/orders
Content-Type: application/json
Idempotency-Key: 7f3a1c52-9f0e-4a59-8d38-0f6a6f0c2b11

{
  "customerName": "Alice Johnson",
  "email": "alice.johnson@example.com",
  "totalPrice": 149.99,
  "sku": "KEYBOARD",
  "quantity": 1
}
```

#### Expected Success Response (`201 Created`):
```json
{
  "id": "5b93f126-b6d3-4469-b000-059a7f2095c1",
  "customerName": "Alice Johnson",
  "email": "alice.johnson@example.com",
  "totalPrice": 149.99,
  "sku": "KEYBOARD",
  "quantity": 1,
  "status": "Pending",
  "createdAt": "2026-07-23T16:16:44.1730471Z"
}
```

---

### 2. Validation Constraints

`X-Correlation-ID` is optional and must be a GUID; anything else is replaced with a new one.

`Idempotency-Key` is optional, max 100 characters. Sending the same key with a different order returns `422`.

- `customerName`: Required, non-whitespace, max 100 characters.
- `email`: Required, valid email format, max 255 characters.
- `sku`: Required, max 50 characters. `GET /api/products` lists the products.
- `quantity`: From 1 to 100.
- `totalPrice`: Must be greater than `0`, with at most 2 decimal places.

---

## ☁️ Deploying to MonsterASP.NET (Windows / IIS hosting)

MonsterASP.NET is shared IIS hosting: it runs ASP.NET Core apps and provides SQL Server, but it has **no Docker and no RabbitMQ**. Each service therefore needs its own site and database, and the message broker must be hosted externally (e.g. the free [CloudAMQP](https://www.cloudamqp.com/) plan).

### What you need
| Requirement | Details |
| :--- | :--- |
| **4 sites** | One each for `ApiGateway`, `OrderService`, `InventoryService`, `NotificationService` (each with a Web Deploy publish profile) |
| **3 SQL Server databases** | One each for `OrderService`, `InventoryService` and `NotificationService`. They must be separate because all use the default `__EFMigrationsHistory` table |
| **External RabbitMQ** | Host, port (`5671` for TLS), virtual host, username, password |
| **SMTP account** | A sandbox inbox (e.g. Mailtrap) is strongly recommended: the site is anonymous, so a real SMTP server would let visitors send email to any address |
| **.NET 10 hosting** | Confirm the hosting plan supports the .NET 10 runtime |

### Configuration (environment variables)
Never commit credentials. Set them as environment variables (in the `<environmentVariables>` section of the published `web.config`, or through the hosting panel):

| Variable | Service | Description |
| :--- | :--- | :--- |
| `ConnectionStrings__DefaultConnection` | Order, Inventory, Notification | SQL Server connection string (one database per service) |
| `RabbitMQ__Host` | Order, Inventory, Notification | Broker host name |
| `RabbitMQ__Port` | Order, Inventory, Notification | `5672` (plain) or `5671` (TLS). Default `5672` |
| `RabbitMQ__UseSsl` | Order, Inventory, Notification | `true` for TLS (required by CloudAMQP). Default `false` |
| `RabbitMQ__VirtualHost` | Order, Inventory, Notification | Virtual host. Default `/` |
| `RabbitMQ__Username` / `RabbitMQ__Password` | Order, Inventory, Notification | Broker credentials |
| `Email__Host`, `Email__Port`, `Email__Username`, `Email__Password`, `Email__UseSsl` (default `true`), `Email__From` | Notification | SMTP settings |
| `ReverseProxy__Clusters__orders-cluster__Destinations__destination1__Address` | Gateway | Public URL of the deployed OrderService, e.g. `http://<order-site>.runasp.net/` |
| `ReverseProxy__Clusters__inventory-cluster__Destinations__destination1__Address` | Gateway | Public URL of the deployed InventoryService |
| `ReverseProxy__Clusters__notifications-cluster__Destinations__destination1__Address` | Gateway | Public URL of the deployed NotificationService |

### Publish & deploy
```bash
# 1. Publish each project
dotnet publish src/Services/OrderService/OrderFlow.OrderService.API -c Release -o publish/order
dotnet publish src/Services/InventoryService/OrderFlow.InventoryService.API -c Release -o publish/inventory
dotnet publish src/Services/NotificationService/OrderFlow.NotificationService.API -c Release -o publish/notification
dotnet publish src/Gateway/OrderFlow.ApiGateway -c Release -o publish/gateway

# 2. Add the environment variables above to each publish/*/web.config
#    (inside <aspNetCore ...><environmentVariables>...</environmentVariables></aspNetCore>)

# 3. Deploy each folder with Web Deploy (or Visual Studio's "Import Profile")
msdeploy -verb:sync -source:contentPath=publish/order   -dest:contentPath=<siteId>,computerName=https://<siteId>.siteasp.net:8172/msdeploy.axd?site=<siteId>,userName=<siteId>,password=<password>,authType=Basic   -allowUntrusted -enableRule:AppOffline -enableRule:DoNotDeleteRule
```

> ℹ️ EF Core migrations are applied automatically when each service starts, so the databases only need to exist and be empty.
>
> ⚠️ If a deployment fails, MonsterASP may leave an `app_offline.htm` file on the site (it shows "Site Under Construction"). Remove it with `msdeploy -verb:delete -dest:contentPath=<siteId>/app_offline.htm,...`.
>
> 🔒 Use HTTPS once SSL is enabled for your domain, and rotate any credentials that were shared while setting things up.

### Verify the deployment
- `GET /health/live` and `GET /health/ready` on the three services should return `Healthy` (the MassTransit bus can take a few seconds to report `Ready` after a cold start).
- Open the gateway and place an order, or run `./scripts/e2e.sh http://<gateway-site>`.

---

## 🧪 Automated Testing

Integration tests start a real SQL Server and RabbitMQ with Testcontainers, so Docker must be running.

### Run All Tests via CLI
```bash
dotnet test OrderFlow.slnx
```

### Test Suite Structure
- `OrderFlow.OrderService.UnitTests`: Domain rules, handlers, and every path of the saga.
- `OrderFlow.OrderService.IntegrationTests`: HTTP to database, outbox, RabbitMQ and saga, with the other services faked.
- `OrderFlow.InventoryService.IntegrationTests`: Stock under concurrent orders and repeated messages.
- `OrderFlow.NotificationService.UnitTests` / `IntegrationTests`: Email retries, failures and duplicates.

CI runs all of these, then starts the full Docker Compose stack and runs `scripts/e2e.sh` against it.

---

## 🛡️ Reliability Verification (Transactional Outbox Test)

You can verify the Outbox reliability pattern in action during broker outages:

1. Stop RabbitMQ:
   ```bash
   docker compose stop rabbitmq
   ```
2. Place an order at `http://localhost:5000`. It is accepted and stays `Pending`, because the order and its event are already saved in SQL Server.
3. Start RabbitMQ again. The event is delivered and the order becomes `Confirmed` without any action:
   ```bash
   docker compose start rabbitmq
   ```

Delivery is at-least-once. If the notification service crashes after sending an email but before saving, the customer can receive that email twice.

---

## 📄 License

This project is licensed under the [MIT License](LICENSE).

MediatR 14 has its own license: development is free, but production use needs a license key from [Lucky Penny Software](https://luckypennysoftware.com).
