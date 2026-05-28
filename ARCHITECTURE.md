

Welcome to the architectural blueprint of the **Event-Driven Microservices Platform**. 


##  Architectural Highlights inside the Document:

1. **Distributed Container Architecture (C4 Model)**: Visualizing secure YARP Gateway rate-limiting boundaries, individual database-per-service nodes, and Kafka partitions.
2. **Distributed Transactional Integrity (Saga Pattern)**: Detail-oriented Mermaid flowcharts mapping out the successful asynchronous execution loop and compensating rollback loops when payment gets declined or stock runs out.
3. **Enterprise Resilience & Fault-Tolerance Policies**:
   * **Optimistic Locking**: Handling overlapping checkouts under flash-load with EF Core `RowVersion` concurrency checks.
   * **Distributed Idempotency**: Securing payments against duplicate Kafka delivery states using unique SQL indexing.
   * **Polly Resilience Pipelines**: Handling transient gateway errors through exponential backoffs.
4. **Partitioning Strategies**: Ensuring ordered state-changes using partitioned Kafka topics grouped by hashing the `OrderId` partition keys.
5. **Production EKS Platform Engineering**:
   * **AWS ALB Ingress Controller**: Ingress routing mapped to YARP gateways.
   * **Horizontal Pod Autoscalers (HPAs)**: Auto-scaling pod replicas dynamically from 2 to 10 instances when resource limit thresholds are crossed.
6. **Distributed Tracing Engine**: End-to-end trace correlation using OpenTelemetry, Jaeger, and Prometheus.

---

## Key File Access Links:
* **Full Design Docs**: [docs/architecture.md](file:///c:/Users/yadav/Videos/Project/kafka/docs/architecture.md)
* **Helm Charts**: [k8s/helm/order-platform/](file:///c:/Users/yadav/Videos/Project/kafka/k8s/helm/order-platform/)
* **Local Compose Stack**: [docker/docker-compose.yml](file:///c:/Users/yadav/Videos/Project/kafka/docker/docker-compose.yml)
* **Shared Event Definitions**: [src/BuildingBlocks/Common/Events/](file:///c:/Users/yadav/Videos/Project/kafka/src/BuildingBlocks/Common/Events/)
