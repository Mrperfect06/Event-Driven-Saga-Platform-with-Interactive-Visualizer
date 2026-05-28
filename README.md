# 🚀 Real-Time Event-Driven Order Processing Platform

A production-grade, highly scalable microservices architecture demonstrating **event-driven orchestration**, **Saga pattern**, **distributed systems design**, **Kubernetes (EKS)** orchestrations, and **DevOps best practices**. Built using **.NET 8**, **Apache Kafka**, **SQL Server**, and **OpenTelemetry**.

[![Continuous Integration](https://github.com/yourusername/order-processing-platform/actions/workflows/ci.yml/badge.svg)](https://github.com/yourusername/order-processing-platform/actions)
![.NET Version](https://img.shields.io/badge/.NET-8.0-blueviolet)
![Kafka](https://img.shields.io/badge/Apache-Kafka-black?logo=apachekafka)
![SQL Server](https://img.shields.io/badge/Microsoft-SQL_Server_2022-red?logo=microsoftsqlserver)
![Kubernetes](https://img.shields.io/badge/Kubernetes-EKS-blue?logo=kubernetes)
![Observability](https://img.shields.io/badge/OpenTelemetry-Tracing_&_Metrics-blue?logo=opentelemetry)

---

## 🏗️ Architecture Design & Saga Flow

This platform consists of **4 independent microservices** communicating asynchronously via Apache Kafka brokers utilizing the **Choreography-based Saga Pattern** to guarantee eventual consistency.

```
                                  ┌───────────────────┐
                                  │    API Gateway    │
                                  │   (YARP Proxy)    │
                                  └─────────┬─────────┘
                                            │ JWT / Rate Limit
                                            ▼
                                  ┌───────────────────┐
                                  │   Order Service   │
                                  │   (Orchestrator)  │
                                  └─────────┬─────────┘
                                            │
                                            ▼
  ┌──────────────────────────────────────────────────────────────────────────────────┐
  │                                  APACHE KAFKA                                    │
  │  ┌──────────────────┐    ┌────────────────────┐    ┌──────────────────────────┐  │
  │  │   order-events   │    │  inventory-events  │    │      payment-events      │  │
  │  └────────┬─────────┘    └──────────┬─────────┘    └────────────┬─────────────┘  │
  └───────────┼─────────────────────────┼───────────────────────────┼────────────────┘
              │                         │                           │
              ▼                         ▼                           ▼
    ┌───────────────────┐     ┌───────────────────┐       ┌───────────────────┐
    │ Inventory Service │     │  Payment Service  │       │Notification Worker│
    │  (Stock Reserve)  │     │ (Polly Gateway)   │       │ (Console Banners) │
    └───────────────────┘     └───────────────────┘       └───────────────────┘
```

### The Transaction Life Cycle:
1. **Order Creation**: Client posts order requests through the `API Gateway`. `Order Service` saves the order in `Pending` state and publishes an `OrderCreatedEvent` to Kafka.
2. **Stock Reservation**: `Inventory Service` consumes `OrderCreatedEvent`.
   - *Success Path*: Deducts stock, creates a reservation, and publishes `StockReservedEvent`.
   - *Compensating Path (Out of Stock)*: If stock is insufficient, publishes `StockReservationFailedEvent`. `Order Service` catches this and marks the order as `Cancelled`.
3. **Payment Processing**: `Payment Service` consumes `StockReservedEvent`.
   - *Success Path*: Connects to the Payment Gateway (simulated with Polly retry strategies), processes transaction, and publishes `PaymentCompletedEvent`.
   - *Compensating Path (Payment Failed)*: If payment is rejected, publishes `PaymentFailedEvent`. 
     - `Inventory Service` consumes `PaymentFailedEvent` and releases stock.
     - `Order Service` consumes `PaymentFailedEvent` and marks order as `Failed`.
4. **Order Confirmation**: `Order Service` consumes `PaymentCompletedEvent` and transitions order status to `Confirmed`. `Notification Service` dispatches billing confirmation alerts.

---

## ⚡ Key Technical Design Features

| Capability | Technical Realization |
|---|---|
| **Resilience & Fault Tolerance** | Configured **Polly retry strategies** (Exponential Backoffs) on transient payment gateway failures. |
| **Optimistic Concurrency** | EF Core `RowVersion` concurrency checks protect inventory stock depletion under high volumes. |
| **Distributed Idempotency** | Databases use a unique SQL constraint on Kafka `OrderId` indexes to block dual-processing under network retries. |
| **Distributed Tracing** | Propagation of `x-correlation-id` headers across HTTP and Kafka messaging payloads using **OpenTelemetry**. |
| **Production Grade CI/CD** | **GitHub Actions** workflows automate building, unit testing, and linting the .NET solution. |
| **EKS Helm Orchestration** | EKS-tailored charts incorporating AWS Application Load Balancer (ALB) ingress controllers, NodePorts, and HPAs. |

---

## 🚀 Getting Started (Run Locally in 2 Minutes)

### Prerequisites:
- [.NET 8.0 SDK](https://dotnet.microsoft.com/en-us/download/dotnet/8.0)
- [Docker Desktop](https://www.docker.com/products/docker-desktop/)

### 1. Boot up the Docker Compose stack:
From the root directory, spin up all infrastructure (Kafka, SQL Server, OTel, Grafana, Jaeger) and the 5 microservices:
```bash
docker-compose -f docker/docker-compose.yml up --build -d
```

### 2. Verify Infrastructure UIs:
- **Kafka Web UI**: [http://localhost:8090](http://localhost:8090) (view topics, consumer lag, and event payloads)
- **Jaeger Distributed Tracing**: [http://localhost:16686](http://localhost:16686) (explore spans across services)
- **Prometheus**: [http://localhost:9090](http://localhost:9090) (run custom metric queries)
- **Grafana Dashboards**: [http://localhost:3000](http://localhost:3000) (preconfigured dashboard view, default user: `admin`/`admin`)

---

## 🔑 REST API Testing Sequence

All microservices are guarded behind JWT Authorization. You must request a bearer token from the gateway auth endpoint first.

### Step 1: Request JWT Authorization Token
**Request**:
```http
POST http://localhost:5000/api/auth/token
Content-Type: application/json

{
  "username": "admin",
  "password": "admin"
}
```
**Response**:
```json
{
  "token": "eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.ey..."
}
```

### Step 2: Create a New Order
Pass the generated Bearer Token in the Authorization Header:
```http
POST http://localhost:5000/api/orders
Authorization: Bearer <your-jwt-token>
Content-Type: application/json
x-correlation-id: 1111-2222-3333-4444

{
  "customerId": "cust-9989",
  "items": [
    {
      "productId": "1a58dfeb-6421-4f36-a36c-94cf219d363b",
      "productName": "Premium Laptop",
      "quantity": 1,
      "unitPrice": 999.00
    }
  ]
}
```

### Step 3: Audit Event Pipeline Logs
1. Open the container logs for `notification-service` to see the notification banner dispatching.
2. Visit the **Kafka UI** at [http://localhost:8090](http://localhost:8090) and check the `order-events` partition offsets and payloads.
3. Open **Jaeger** at [http://localhost:16686](http://localhost:16686) to track the distributed trace context spanning `OrderService` -> `InventoryService` -> `PaymentService`!

---

## ☸️ EKS Deployment via Helm

The Helm chart inside `k8s/helm/order-platform` is pre-configured to build on **Amazon EKS** using an AWS Application Load Balancer.

```bash
# Initialize Helm values for Production
helm upgrade --install order-platform ./k8s/helm/order-platform -f ./k8s/helm/order-platform/values.yaml --namespace order-platform --create-namespace
```
This installs the deployments, services, HPAs, and provisions ingress using the EKS ALB controller, assigning an internet-facing DNS routing to the API gateway.
