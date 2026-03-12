# ANSWERS.md

## General Tech Stack Questions

### 1. Architecture: How would you evolve this service to support 50k orders/min peak writes and multi‑region reads? Discuss sharding/partitioning, queue scaling, and potential CQRS.

**Answer**

50k orders/min is roughly \~800--900 writes per second. A single SQL
Server instance would eventually become the bottleneck, so I would start
by horizontally scaling the data layer.

The most natural shard key here is `CountryCode`. In the SADC context
most business activity is country‑based anyway, so grouping countries
into a few regional shards (for example CMA region vs East Africa)
spreads write load while keeping the model simple.

Writes would go to the appropriate shard via a routing layer in the API.
Cross‑country reporting queries shouldn't run directly across shards.
Instead, events can feed a reporting database or analytics store.

For messaging, RabbitMQ works well initially, but throughput limits
eventually appear. Short term improvements include more queues, more
consumers, and tuning `prefetch`. At larger scale I would consider
Kafka, where partitioning by `CountryCode` keeps ordering while allowing
parallel processing.

CQRS is also a natural evolution. The API handles transactional writes,
while a worker service builds read‑optimized projections for dashboards
and reporting. That removes heavy read queries from the transactional
database.

Multi‑region reads can be supported using read replicas and routing read
traffic to the nearest region.

------------------------------------------------------------------------

### 2. ASP.NET Core: Minimal APIs vs controllers in a medium-to-large codebase; filters/pipelines; versioning; rate limiting.

**Answer**

For a medium‑to‑large API I generally prefer controllers. Minimal APIs
are great for small services, but once you have multiple resources and
cross‑cutting concerns, controllers provide clearer structure.

Controllers also make it easier to group endpoints logically (Orders,
Customers, Reports), apply filters, and keep Swagger documentation
organized.

For error handling I would normally use global exception middleware that
maps domain exceptions to standard HTTP responses rather than placing
try/catch blocks in each controller.

API versioning is usually done through URL versioning such as
`/api/v1/orders` because it is explicit and easy for clients to work
with.

Rate limiting should ideally be applied per authenticated client rather
than per IP address, since many corporate networks share IPs. In a
distributed environment the limiter should be backed by something like
Redis so limits apply across instances.

------------------------------------------------------------------------

### 3. EF Core: Tracking vs AsNoTracking(), batch updates, rowversion usage; strategies to avoid long-running locks during backfills.

**Answer**

For read‑only queries I typically use `AsNoTracking()` because it avoids
EF Core change tracking overhead. This improves performance when large
result sets are returned.

Tracked queries are only used when entities will actually be updated.

For bulk updates EF Core 7 introduced `ExecuteUpdateAsync`, which allows
updates to be performed directly in SQL rather than loading entities
into memory.

The `rowversion` column is useful for optimistic concurrency. EF
includes the rowversion value in the update statement, and if the row
changed since it was read EF throws a `DbUpdateConcurrencyException`.
This prevents overwriting someone else's update.

When performing large backfills I avoid updating the entire table in one
operation. Instead I add the column as nullable, backfill in batches,
and only apply constraints once the migration is complete.

------------------------------------------------------------------------

### 4. API Design: REST vs GraphQL in this domain; schema versioning; preventing N+1; error contracts with Problem Details.

**Answer**

REST is generally sufficient for this domain because resources like
Orders and Customers map naturally to REST endpoints. It also works well
with caching and HTTP semantics.

GraphQL becomes more useful when clients require highly flexible queries
across many related entities, which does not seem necessary here.

Schema versioning should be handled carefully. Adding fields is usually
safe, but breaking changes should be introduced in a new API version.

To avoid N+1 query problems on the backend I prefer explicit eager
loading or projection queries rather than lazy loading.

Error responses should follow the Problem Details format so clients
receive structured information such as status code, title, and error
details.

------------------------------------------------------------------------

### 5. Security: Microsoft Entra roles/scopes, claims mapping; token lifetimes; defense-in-depth.

**Answer**

Authentication can be handled using Microsoft Entra (Azure AD) with JWT
tokens. Roles or scopes such as `Orders.Read` and `Orders.Write` can be
mapped to API authorization policies.

Claims from the token are used to determine permissions within the API.

Access tokens are typically short‑lived (around one hour). Refresh
tokens are managed by the client application.

Defense‑in‑depth measures include:

-   validating all input
-   enforcing authorization policies
-   applying security headers
-   protecting secrets using secure configuration (e.g. Key Vault)
-   avoiding raw SQL to prevent injection risks

------------------------------------------------------------------------

### 6. Messaging: RabbitMQ topology, confirms, DLX, retry; Outbox vs transactional messaging; idempotency.

**Answer**

RabbitMQ usually uses a topic exchange where messages are routed to
queues based on routing keys (for example `order.created`).

Publisher confirms ensure the broker has successfully received the
message.

Dead‑letter exchanges are used when messages cannot be processed.
Messages that fail repeatedly can be routed to a DLQ for investigation.

The Outbox pattern ensures database writes and event publishing stay
consistent. The order and outbox record are written in the same
transaction, and a background process publishes the message later.

Consumers should also be idempotent because message brokers can
occasionally deliver duplicates.

------------------------------------------------------------------------

### 7. Frontend (React + TS): Performance, code splitting, state management, contract typing.

**Answer**

For performance I usually rely on memoization (`useMemo`, `useCallback`)
to prevent unnecessary re‑renders.

Large lists can benefit from virtualization libraries such as
`react-window` so only visible rows are rendered.

Code splitting helps reduce initial bundle size by loading routes
lazily.

For state management I prefer:

-   React Query for server state
-   local state for UI concerns
-   a lightweight store such as Zustand for global state if needed

TypeScript interfaces generated from the API's OpenAPI spec help prevent
contract drift between frontend and backend.

------------------------------------------------------------------------

### 8. Testing/Quality: Test pyramid; integration tests; CI gates.

**Answer**

I follow a typical test pyramid:

-   unit tests for business logic
-   integration tests that run the API against real infrastructure
    (often using containers)
-   a small number of end‑to‑end tests for main user flows

CI pipelines should include build checks, automated tests, and code
quality tools. Coverage thresholds and static analysis can help maintain
code quality.

Dependency scanning is also important for supply chain security.

------------------------------------------------------------------------

### 9. Observability: OpenTelemetry tracing, logs, metrics.

**Answer**

OpenTelemetry can be used to instrument the API so requests generate
trace data. This helps track requests across services.

Structured logging (for example using Serilog) makes it easier to
correlate logs across services.

Metrics such as request latency, error rates, and message processing
times should be exposed to monitoring systems like Prometheus or Azure
Monitor.

Alerts should trigger when error rates increase or latency exceeds
acceptable thresholds.

------------------------------------------------------------------------

### 10. Performance & Resilience: Backpressure, indexing, caching, circuit breakers, chaos testing.

**Answer**

Backpressure can be applied using API rate limiting and message queue
prefetch settings.

Database performance relies heavily on good indexing aligned with query
patterns. Avoiding non‑SARGable queries ensures indexes are used
effectively.

Caching can reduce repeated calls to expensive operations such as FX
rate lookups.

For resilience I typically add retry policies and circuit breakers using
libraries like Polly.

Chaos testing can help validate system resilience by intentionally
introducing failures such as shutting down services or injecting network
latency.

------------------------------------------------------------------------

### 11. Data & Compliance: Retention, audit trails, POPIA considerations.

**Answer**

Business data should follow defined retention policies. For example
orders may need to be retained for several years for financial
compliance.

Audit logs can record important changes such as order status updates,
including who made the change and when.

In the South African context POPIA requires careful handling of personal
information. Systems should store only necessary data, protect it
appropriately, and allow for deletion or anonymization where required.

------------------------------------------------------------------------

# SQL Section (SQL Server)

### 1. Pagination Query

``` sql
SELECT Id, Status, CreatedAt, TotalAmount
FROM Orders
WHERE CustomerId = @CustomerId
ORDER BY CreatedAt DESC
OFFSET @Offset ROWS
FETCH NEXT @PageSize ROWS ONLY;

SELECT COUNT(*) AS TotalCount
FROM Orders
WHERE CustomerId = @CustomerId;
```

------------------------------------------------------------------------

### 2. Top Spenders (last 90 days)

``` sql
SELECT TOP 10
    c.Id,
    c.Name,
    COALESCE(SUM(o.TotalAmount),0) AS TotalSpend
FROM Customers c
LEFT JOIN Orders o
    ON o.CustomerId = c.Id
    AND o.CreatedAt >= DATEADD(DAY,-90,GETUTCDATE())
GROUP BY c.Id, c.Name
ORDER BY TotalSpend DESC;
```

------------------------------------------------------------------------

### 3. Indexing

An index on `(CustomerId, Status, CreatedAt)` supports common filtering
patterns.

A covering index including `TotalAmount` avoids extra lookups for common
queries.

SARGable queries (e.g. avoiding functions on indexed columns) ensure the
database can efficiently use indexes.

------------------------------------------------------------------------

### 4. Execution Plan & Key Lookups

Key lookups occur when SQL Server finds rows using an index but must
access the clustered index to retrieve additional columns.

Adding missing columns as **INCLUDE columns** in the index can eliminate
the lookup and improve performance.

------------------------------------------------------------------------

### 5. Optimistic Concurrency

A `rowversion` column allows EF Core to detect concurrent updates.

When `DbUpdateConcurrencyException` occurs, the API can return a
conflict response and ask the client to refresh the record before
retrying.

------------------------------------------------------------------------

### 6. Deadlocks

Deadlocks occur when two transactions hold locks the other needs.

Mitigation strategies include:

-   consistent table access order
-   keeping transactions short
-   proper indexing
-   enabling `READ COMMITTED SNAPSHOT`

------------------------------------------------------------------------

### 7. Window Functions

``` sql
SELECT
    CustomerId,
    CreatedAt,
    TotalAmount,
    SUM(TotalAmount) OVER (
        PARTITION BY CustomerId
        ORDER BY CreatedAt, Id
    ) AS RunningTotal
FROM Orders;
```

Including `Id` ensures deterministic ordering when timestamps match.

------------------------------------------------------------------------

### 8. Partitioning Strategy

For very large datasets the Orders table could be partitioned by month
using `CreatedAt`.

Older partitions can be switched out into archive tables, which allows
fast archival operations without moving rows individually.

------------------------------------------------------------------------

### 9. Outbox Pattern

The Outbox table stores events created during the same transaction as
the order insert.

A background publisher reads unprocessed messages and sends them to
RabbitMQ, marking them processed afterward. Message IDs help prevent
duplicates.

------------------------------------------------------------------------

### 10. Stored Procedure --- Transaction Report

The stored procedure would accept parameters for date range, status, and
customer.

It returns:

Result set 1: order and line item details\
Result set 2: summary metrics such as total orders and total amount

Indexes on `CreatedAt`, `CustomerId`, and `Status` help support the
filters.

`OPTION (RECOMPILE)` may be useful when parameter values vary
significantly and cause parameter sniffing issues.
