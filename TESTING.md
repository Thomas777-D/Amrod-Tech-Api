# Testing Guide — SADC OMS

Step-by-step instructions to stand up the database, verify the API, and confirm RabbitMQ messaging.

---

## Prerequisites

| Tool | Version | Install |
|------|---------|---------|
| Docker Desktop | Latest | https://www.docker.com/products/docker-desktop |
| .NET SDK | 8.x | https://dotnet.microsoft.com/download |
| dotnet-ef CLI | Latest | `dotnet tool install --global dotnet-ef` |

---

## Step 1 — Start infrastructure (SQL Server + RabbitMQ)

```bash
# From the repo root
docker-compose up sqlserver rabbitmq -d

# Wait ~20 seconds for SQL Server to initialise, then verify:
docker ps
# Both containers should show "healthy"
```

Confirm SQL Server is accepting connections:
```bash
docker exec -it sadc-oms-sqlserver \
  /opt/mssql-tools/bin/sqlcmd -S localhost -U sa -P "YourStrong!Passw0rd" \
  -Q "SELECT @@VERSION"
```

---

## Step 2 — Apply database migrations

Option A — Let the app auto-migrate on startup (easiest for dev):
```bash
# The API auto-runs db.Database.Migrate() when ASPNETCORE_ENVIRONMENT=Development
# Just start the API (Step 3) and migrations run automatically
```

Option B — Apply manually with EF CLI:
```bash
cd <repo-root>

dotnet ef database update \
  -p src/Api/Api.csproj \
  -s src/Api/Api.csproj
```

Option C — Apply the pre-generated SQL script directly:
```bash
docker exec -i sadc-oms-sqlserver \
  /opt/mssql-tools/bin/sqlcmd -S localhost -U sa -P "YourStrong!Passw0rd" \
  < migrations.sql
```

### Verify tables were created
```bash
docker exec -it sadc-oms-sqlserver \
  /opt/mssql-tools/bin/sqlcmd -S localhost -U sa -P "YourStrong!Passw0rd" \
  -d SadcOms -Q "SELECT TABLE_NAME FROM INFORMATION_SCHEMA.TABLES ORDER BY TABLE_NAME"
```

Expected output:
```
Customers
IdempotencyRecords
OrderLineItems
Orders
OutboxMessages
__EFMigrationsHistory
```

---

## Step 3 — Start the API

```bash
cd src/Api
dotnet run
```

The API starts on http://localhost:5000
Swagger UI: **http://localhost:5000/swagger**

Look for these lines in console output (confirms DB + RabbitMQ connected):
```
[INF] RabbitMQ connection established to localhost
[INF] RabbitMQ channel created with publisher confirms enabled
[INF] OutboxPublisher started
```

---

## Step 4 — Seed test data (1,000+ orders)

```bash
curl -X POST http://localhost:5000/api/seed \
  -H "Authorization: Bearer mock-admin"
```

Expected response:
```json
{ "customersCreated": 16, "ordersCreated": 1024 }
```

---

## Step 5 — Test each endpoint

All requests need an Authorization header. Use one of:
- `Bearer mock-reader`  → read-only
- `Bearer mock-writer`  → read + write
- `Bearer mock-admin`   → full access

### Health checks
```bash
curl http://localhost:5000/healthz
curl http://localhost:5000/readiness
```

### Customers
```bash
# List with search
curl "http://localhost:5000/api/customers?search=ZA&page=1&pageSize=5" \
  -H "Authorization: Bearer mock-reader"

# Create a customer
curl -X POST http://localhost:5000/api/customers \
  -H "Authorization: Bearer mock-writer" \
  -H "Content-Type: application/json" \
  -d '{ "name": "Test Corp", "email": "test@corp.co.za", "countryCode": "ZA" }'

# Get by ID (use an ID from the create response)
curl http://localhost:5000/api/customers/<id> \
  -H "Authorization: Bearer mock-reader"
```

### Orders
```bash
# List orders (filter by status)
curl "http://localhost:5000/api/orders?status=Pending&page=1&pageSize=10" \
  -H "Authorization: Bearer mock-reader"

# Create an order (use a customer ID from above)
curl -X POST http://localhost:5000/api/orders \
  -H "Authorization: Bearer mock-writer" \
  -H "Content-Type: application/json" \
  -d '{
    "customerId": "<customer-id>",
    "currencyCode": "ZAR",
    "lineItems": [
      { "productSku": "SKU-001", "quantity": 3, "unitPrice": 150.00 },
      { "productSku": "SKU-002", "quantity": 1, "unitPrice": 89.99 }
    ]
  }'

# Get order by ID — note the ETag header in the response
curl -v http://localhost:5000/api/orders/<order-id> \
  -H "Authorization: Bearer mock-reader"
```

### Status update (with Idempotency-Key)
```bash
# Copy the ETag value from the GET response above (e.g. "AAAAAAAB2gA=")
curl -X PUT http://localhost:5000/api/orders/<order-id>/status \
  -H "Authorization: Bearer mock-writer" \
  -H "Content-Type: application/json" \
  -H "Idempotency-Key: test-key-001" \
  -H "If-Match: \"<etag-value>\"" \
  -d '{ "status": "Paid" }'

# Retry the EXACT same request — should return the same 200 (idempotent)
curl -X PUT http://localhost:5000/api/orders/<order-id>/status \
  -H "Authorization: Bearer mock-writer" \
  -H "Content-Type: application/json" \
  -H "Idempotency-Key: test-key-001" \
  -H "If-Match: \"<etag-value>\"" \
  -d '{ "status": "Paid" }'
```

### ZAR FX Report
```bash
curl http://localhost:5000/api/reports/orders/zar \
  -H "Authorization: Bearer mock-reader"
```

---

## Step 6 — Verify RabbitMQ messaging

Open RabbitMQ Management UI: **http://localhost:15672** (guest / guest)

1. Click **Queues** — you should see `orders.created` and `orders.dead-letter`
2. Create an order via the API (Step 5)
3. Watch the `orders.created` queue — message count briefly spikes then drops to 0 (OutboxPublisher picked it up)
4. Check `orders.dead-letter` — should be empty if all messages processed successfully

---

## Step 7 — Start the Worker and confirm end-to-end flow

```bash
cd src/Worker
dotnet run
```

Now create an order and watch the console:
- **API logs**: `Outbox message ... (OrderCreated) published`
- **Worker logs**: `Processing OrderCreated: OrderId=...`
- **Worker logs**: `Order ... transitioned to Fulfilled`

Confirm in DB:
```bash
docker exec -it sadc-oms-sqlserver \
  /opt/mssql-tools/bin/sqlcmd -S localhost -U sa -P "YourStrong!Passw0rd" -d SadcOms \
  -Q "SELECT Id, Status, TotalAmount, CurrencyCode FROM Orders ORDER BY CreatedAt DESC"
```

---

## Step 8 — Run unit tests

```bash
dotnet test tests/Api.Tests/Api.Tests.csproj --filter "Category!=Integration" -v normal
```

Expected: all 3 test classes pass (SADC validation, status transitions, FX rounding/banker's rounding).

---

## Full Docker Compose (all services at once)

Once you've verified the individual steps above:
```bash
docker-compose up --build
```

This starts SQL Server + RabbitMQ + API + Worker together.
Then hit Swagger at **http://localhost:5000/swagger** and seed via:
```bash
curl -X POST http://localhost:5000/api/seed -H "Authorization: Bearer mock-admin"
```

---

## Common problems

| Symptom | Fix |
|---------|-----|
| `Login failed for user 'sa'` | SQL Server not ready yet — wait 20s and retry |
| `Connection refused :5672` | RabbitMQ not ready — check `docker ps` health status |
| `Table 'SadcOms.dbo.Customers' doesn't exist` | Migrations not applied — run Step 2 Option B |
| `401 Unauthorized` | Missing or wrong Authorization header — use `Bearer mock-writer` |
| `428 Precondition Required` | Missing `Idempotency-Key` header on PUT /status |
| `409 Conflict` | Stale ETag — GET the order again for a fresh ETag then retry |
