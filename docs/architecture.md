
## Event-Driven Transactional Microservices Platform (Order Processing)

This document provides a highly technical, deep-dive architectural analysis of the **Event-Driven Order Processing Platform**. It is written from the perspective of an **Engineer** to address distributed system design patterns, transaction boundaries, state transitions, eventual consistency guarantees, and Kubernetes platform orchestration.

---

## 🗺️ 1. Distributed C4 System Architecture (Container Level)

This platform is architected around a **database-per-service pattern** to guarantee complete loose coupling of domain boundaries. Communication is split into **Synchronous Ingress** (Querying/Ingress) via YARP API Gateway and **Asynchronous Event-Streaming** (Mutations) via Apache Kafka.

```mermaid
graph TB
    subgraph "Clients"
        Client[Web/Mobile Apps]
    end

    subgraph "Edge Ingress Layer"
        GW[YARP API Gateway<br/>.NET 8 Routing Proxy]
        RL[Fixed-Window Rate Limiter<br/>100 req/min limit]
        JWT[JWT Validator<br/>Symmetric HS256]
        
        Client -->|HTTPS: /api/*| GW
        GW --> RL --> JWT
    end

    subgraph "Core Business Domains"
        direction TB
        subgraph "Order Service Boundary"
            OS[Order Web API]
            ODB[(Order DB<br/>SQL Server)]
            OS <-->|EF Core 8| ODB
        end

        subgraph "Inventory Service Boundary"
            IS[Inventory Web API]
            IDB[(Inventory DB<br/>SQL Server)]
            IS <-->|Optimistic Locking| IDB
        end

        subgraph "Payment Service Boundary"
            PS[Payment Web API]
            PDB[(Payment DB<br/>SQL Server)]
            PS <-->|Unique OrderId Index| PDB
        end

        subgraph "Notification Service Boundary"
            NS[Notification Worker<br/>Hosted background service]
        end
    end

    subgraph "Message Broker Backbone"
        KafkaBroker[Apache Kafka Cluster<br/>KRaft Mode]
        
        T_Order[order-events<br/>3 partitions]
        T_Inv[inventory-events<br/>3 partitions]
        T_Pay[payment-events<br/>3 partitions]
        T_DLQ[dead-letter-queue<br/>1 partition]
        
        KafkaBroker --- T_Order & T_Inv & T_Pay & T_DLQ
    end

    subgraph "Observability Stack"
        OTEL[OpenTelemetry Collector]
        PROM[Prometheus Scraper]
        GRAF[Grafana Dashboards]
        JAE[Jaeger UI]
        
        OTEL -->|Metrics| PROM --> GRAF
        OTEL -->|Traces| JAE
    end

    %% Ingress Routing
    JWT -->|Forward HTTP /api/orders| OS
    JWT -->|Forward HTTP /api/inventory| IS
    JWT -->|Forward HTTP /api/payments| PS

    %% Kafka Event Loop
    OS -->|Publish: OrderCreated| T_Order
    T_Order -->|Consume| IS
    
    IS -->|Publish: StockReserved / StockReservationFailed| T_Inv
    T_Inv -->|Consume| PS
    T_Inv -->|Consume| OS
    
    PS -->|Publish: PaymentCompleted / PaymentFailed| T_Pay
    T_Pay -->|Consume| OS
    T_Pay -->|Consume| NS
    
    %% OTel Spans
    OS & IS & PS & NS & GW -->|OTLP gRPC| OTEL
```

---

## 🔄 2. Transactional Integrity: Choreographed Saga Pattern

In a distributed microservice architecture, spanning a database transaction across network boundaries violates **CAP theorem** limits and destroys system availability. Instead, this platform employs a **Choreographed Saga Pattern** utilizing eventual consistency.

State transformations are governed by downstream services emitting events over Kafka topics. If any downstream service fails to fulfill its transaction, **compensating transactions** are triggered sequentially backward to clean up state and restore system invariants.

### 2.1 The Complete Saga Orchestration & Compensation Loop

```mermaid
sequenceDiagram
    autonumber
    participant Client
    participant Gateway as YARP Gateway
    participant OrderService as Order Service
    participant Kafka as Kafka Event Bus
    participant InventoryService as Inventory Service
    participant PaymentService as Payment Service
    participant NotificationService as Notification Worker

    %% --- SUCCESS SAGA PATH ---
    note over Client, NotificationService: SUCCESS PATH (Eventual Consistency Loop)
    Client->>Gateway: POST /api/orders (JWT auth + correlation-id)
    Gateway->>OrderService: Forward Order Request
    OrderService->>OrderService: Persist Order (Status: Pending)
    OrderService->>Kafka: Publish OrderCreatedEvent [Topic: order-events]
    OrderService-->>Client: 202 Accepted (Order details + correlation-id)
    
    Kafka->>InventoryService: Consume OrderCreatedEvent
    InventoryService->>InventoryService: Check available stock inside transaction
    InventoryService->>InventoryService: Deduct Available, Increment Reserved
    InventoryService->>Kafka: Publish StockReservedEvent [Topic: inventory-events]
    
    Kafka->>PaymentService: Consume StockReservedEvent
    PaymentService->>PaymentService: Validate Idempotency (Unique OrderId check)
    PaymentService->>PaymentService: Process payment via Polly pipeline (Success)
    PaymentService->>Kafka: Publish PaymentCompletedEvent [Topic: payment-events]
    
    Kafka->>OrderService: Consume PaymentCompletedEvent
    OrderService->>OrderService: Update Status -> Confirmed
    OrderService->>Kafka: Publish OrderConfirmedEvent [Topic: order-events]
    
    Kafka->>NotificationService: Consume OrderConfirmedEvent
    note over NotificationService: Renders SDE-3 Console Notification Banner

    %% --- COMPENSATING SAGA PATH (Payment Rejected) ---
    note over Client, NotificationService: FAILURE & COMPENSATION PATH (Payment Declined)
    Client->>Gateway: POST /api/orders (New Transaction)
    Gateway->>OrderService: Forward Order Request
    OrderService->>OrderService: Persist Order (Status: Pending)
    OrderService->>Kafka: Publish OrderCreatedEvent
    
    Kafka->>InventoryService: Consume OrderCreatedEvent
    InventoryService->>InventoryService: Reserve Stock
    InventoryService->>Kafka: Publish StockReservedEvent
    
    Kafka->>PaymentService: Consume StockReservedEvent
    PaymentService->>PaymentService: Process payment via Polly pipeline (Declined!)
    PaymentService->>Kafka: Publish PaymentFailedEvent [Topic: payment-events]
    
    %% --- COMPENSATIVE FLOWS TRIGGERED ---
    par Competing Compensations
        Kafka->>InventoryService: Consume PaymentFailedEvent
        InventoryService->>InventoryService: Release Reserved Stock (Increment Available, Decrement Reserved)
        note over InventoryService: State Restored to Initial Invariant
    and
        Kafka->>OrderService: Consume PaymentFailedEvent
        OrderService->>OrderService: Update Status -> Failed (Record Reason)
    and
        Kafka->>NotificationService: Consume PaymentFailedEvent
        note over NotificationService: Dispatch SMS/Email: "Transaction Declined"
    end
```

---

## 🔒 3. System Resilience & Reliability Patterns

A true SDE-3 architecture assumes network and hardware components will fail constantly. Below are the specific mitigation patterns baked into our code:

### 3.1 Distributed Idempotency (Exactly-Once Semantics)
When Kafka producers experience network dropouts, they may retry sending messages, resulting in duplicate events on consumer nodes. 
* **The Solution**: In our `PaymentService` schema (`Data/PaymentDbContext.cs`), we configure a **unique index** constraint on `OrderId`:
  ```csharp
  modelBuilder.Entity<Payment>(entity => {
      entity.HasIndex(p => p.OrderId).IsUnique();
  });
  ```
* **The Logic**: If the `StockReservedHandler` consumes a duplicate Kafka event, the SQL database constraint throws a unique key violation, gracefully blocking double-billing of customer credit cards.

### 3.2 Concurrency Control (Optimistic Locking)
Under high load, multiple orders for the same SKU could be processed at the exact same millisecond, leading to over-selling stock (race conditions).
* **The Solution**: In the `InventoryService` domain (`Domain/Product.cs`), we apply a **Row Version Concurrency Token**:
  ```csharp
  [Timestamp]
  public byte[] RowVersion { get; set; } = Array.Empty<byte>();
  ```
* **The Logic**: When a stock reservation occurs, EF Core appends a `WHERE RowVersion = @originalRowVersion` to the SQL update query. If another thread mutated the row in the meantime, the SQL driver throws a `DbUpdateConcurrencyException`. The consumer catches this, rolls back the local transaction, and throws the event back to the Kafka queue for an automatic retry, ensuring strict data correctness.

### 3.3 Gateway Network Resilience (Polly Pipelines)
External dependencies (like credit card payment processors) are historically unstable. 
* **The Solution**: Inside `PaymentService` (`EventHandlers/StockReservedHandler.cs`), gateway requests are wrapped in a **Polly v8 Resilience Pipeline**:
  ```csharp
  var pipeline = new ResiliencePipelineBuilder<PaymentResult>()
      .AddRetry(new RetryStrategyOptions<PaymentResult> {
          MaxRetryAttempts = 3,
          Delay = TimeSpan.FromSeconds(1),
          BackoffType = DelayBackoffType.Exponential,
          ShouldHandle = new PredicateBuilder<PaymentResult>()
              .HandleResult(res => !res.Success && res.ErrorMessage == "Transient Network Error")
      })
      .Build();
  ```

---

## 📊 4. Database Partitioning & Schema Designs

To achieve massive write-scalability, the data models are completely isolated and denormalized.

### 4.1 Order Service Schema
```sql
CREATE TABLE [Orders] (
    [Id] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    [CustomerId] NVARCHAR(100) NOT NULL,
    [TotalAmount] DECIMAL(18,2) NOT NULL,
    [Status] NVARCHAR(50) NOT NULL, -- Enum stored as String: Pending, Confirmed, etc.
    [CreatedAt] DATETIME2 NOT NULL,
    [UpdatedAt] DATETIME2 NULL
);

CREATE TABLE [OrderItems] (
    [Id] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    [OrderId] UNIQUEIDENTIFIER NOT NULL FOREIGN KEY REFERENCES [Orders]([Id]) ON DELETE CASCADE,
    [ProductId] UNIQUEIDENTIFIER NOT NULL,
    [ProductName] NVARCHAR(200) NOT NULL,
    [Quantity] INT NOT NULL,
    [UnitPrice] DECIMAL(18,2) NOT NULL
);
```

### 4.2 Inventory Service Schema
```sql
CREATE TABLE [Products] (
    [Id] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    [Name] NVARCHAR(200) NOT NULL,
    [SKU] NVARCHAR(50) NOT NULL UNIQUE,
    [AvailableStock] INT NOT NULL,
    [ReservedStock] INT NOT NULL,
    [Price] DECIMAL(18,2) NOT NULL,
    [RowVersion] ROWVERSION NOT NULL -- Auto-incrementing binary token
);

CREATE TABLE [StockReservations] (
    [Id] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    [OrderId] UNIQUEIDENTIFIER NOT NULL,
    [ProductId] UNIQUEIDENTIFIER NOT NULL,
    [Quantity] INT NOT NULL,
    [Status] NVARCHAR(50) NOT NULL, -- Reserved, Released, Confirmed
    [CreatedAt] DATETIME2 NOT NULL
);
```

### 4.3 Payment Service Schema
```sql
CREATE TABLE [Payments] (
    [Id] UNIQUEIDENTIFIER NOT NULL PRIMARY KEY,
    [OrderId] UNIQUEIDENTIFIER NOT NULL UNIQUE, -- Idempotency Index Guard
    [Amount] DECIMAL(18,2) NOT NULL,
    [Status] NVARCHAR(50) NOT NULL,
    [TransactionRef] NVARCHAR(100) NOT NULL,
    [CreatedAt] DATETIME2 NOT NULL,
    [ProcessedAt] DATETIME2 NULL
);
```

---

## 📡 5. Event Streaming Partitioning & DLQ Design

To scale throughput, Kafka topics are configured with **3 partitions** as standard. 

```
                               Apache Kafka Cluster
                    ┌────────────────────────────────────────┐
                    │ Topic: order-events                    │
                    │   Partition 0  ──► Consumer Instance A │
OrderCreatedEvent ──┼─► Partition 1  ──► Consumer Instance B │
[Key: OrderId]      │   Partition 2  ──► Consumer Instance C │
                    └────────────────────────────────────────┘
```

1. **Ordering Guarantees**: By publishing events using the **`OrderId` string** as the message partitioning key, Kafka hashes and forces all events with the same `OrderId` (OrderCreated, OrderConfirmed, etc.) into the **exact same partition**. This guarantees strictly ordered message consumption per-order!
2. **Dead Letter Queue (DLQ)**: If a consumer permanently fails to handle an event after 3 backoff retries, it catches the error and redirects the payload to the `dead-letter-queue` topic with a custom headers payload outlining the stack trace, allowing automated operational alerting without blocking the main event-stream processing.

---

## 📈 6. Production Kubernetes (EKS) Infrastructure Setup

The Kubernetes directory structure is organized as a unified production-grade **Helm 3 Chart** ready for deployment onto AWS EKS.

```
k8s/helm/order-platform/
├── Chart.yaml
├── values.yaml                     # Global parameters (Endpoints, limits)
└── templates/
    ├── configmap.yaml              # Shared cluster ENV mappings
    ├── secret.yaml                 # Base64 encoded connection secrets
    ├── order-service/
    │   ├── deployment.yaml         # Rolling Update Strategy Deployment
    │   ├── service.yaml            # ClusterIP Service Mapping
    │   └── hpa.yaml                # Horizontal Pod Autoscaling limits
    ├── api-gateway/
    │   ├── deployment.yaml
    │   ├── service.yaml
    │   └── ingress.yaml            # AWS Application Load Balancer (ALB) Routing
    └── ...
```

### 6.1 AWS Ingress & Gateway Architecture
Rather than exposing microservices directly, the platform employs a centralized **YARP (Yet Another Reverse Proxy) API Gateway** which receives traffic from an **AWS ALB Ingress Controller**:
* **High-Availability Gateway Routing**: Client traffic enters via AWS ALB DNS, routes to the `api-gateway` service, passes through local rate limiters, validates the JWT, and proxies the traffic securely via internal DNS to the respective cluster service (e.g., `http://order-service:8080`).

### 6.2 Pod Autoscaling Strategy (HPA)
Each core business service is provisioned with a **HorizontalPodAutoscaler (HPA)** configuration targeting resource limits:
```yaml
minReplicas: 2
maxReplicas: 10
metrics:
  - type: Resource
    resource:
      name: cpu
      target:
        type: Utilization
        averageUtilization: 70
```
This guarantees EKS automatically scales up replica pods from 2 to 10 instances under flash-sale traffic loads.

---

## 🔬 7. Distributed Tracing & Correlation Engine

Distributed tracing is engineered using **OpenTelemetry** to avoid "black boxes" in async event loops.

```
Client  ──► [Gateway] 
              │ (Inject TraceParent Context)
              ▼
        [Order Service] ────► (DB Write Span)
              │ 
              ▼ [Kafka Event Bus] (Propagates Span Context in Message Headers)
        [Inventory Service] ──► (Stock Deduct Span)
              │
              ▼ [Kafka Event Bus]
        [Payment Service] ───► (Payment Charge Span)
```

1. **Context Propagation**: When YARP Gateway receives a request, it generates or validates a tracing ID.
2. **Context Passing**: When publishing to Kafka, `KafkaProducer` extracts the current transaction span and injects the trace state as Kafka message metadata headers (`correlation-id`, `event-type`).
3. **Trace Extraction**: The downstream services extract this tracing context, initiating nested spans under the original parent span.
4. **Jaeger Mapping**: The developer can paste the correlation ID or open Jaeger to inspect the timing and execution details of every single hop across services during the asynchronous saga transaction!
