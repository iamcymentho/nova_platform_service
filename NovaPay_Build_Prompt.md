# NovaPay Build Prompt: Platform Shared Services and Product Service

Use this document as the complete brief for building the system. Work through the phases in order. Do not start a later phase until the acceptance criteria of the current phase pass.

---

## 0. How to work

- Build the smallest correct system first, then extend it. Correctness of money movement comes before every other feature.
- Commit in small, reviewable steps. Each commit must build and pass tests.
- Never claim a feature works unless a test or a run proves it. Keep a `STATUS.md` listing each item as Built, Stubbed, or Designed only.
- Stubs must be clearly labelled in code (`// STUB: ...`) and in the README.
- Do not invent facts about real systems (NIBSS, CBN, FirstBank). Use mock adapters and document every assumption in `docs/ASSUMPTIONS.md`.
- Do not commit secrets. Use environment variables and a `.env.example` file.
- Ask before any destructive change (deleting data, rewriting migrations that have already run, force-pushing).

---

## 1. Context

FirstBank NovaPay is a fictional digital financial super-app for Nigeria. It has five products:

| Product | Purpose |
|---|---|
| NovaWallet | E-wallet, P2P transfers, bill payments, airtime and data top-up |
| NovaSave | Goal-based savings, Safe Lock (fixed savings), round-up savings |
| NovaLend | Micro-loans and BNPL priced from alternative credit scoring |
| NovaBiz | QR and POS-lite payment collection for small merchants, with settlement |
| Remittance corridor | Inbound transfers from UK, US and Canada into NGN wallets |

Operating constraints the system must respect:
- Amounts in Naira (₦), stored as integer kobo.
- Tiered KYC using BVN and NIN.
- Instant settlement over NIBSS NIP (mocked in this project).
- USSD channel *894# (designed only, not built).
- CBN consumer protection and licensing guidelines, and the Nigeria Data Protection Act 2023 (NDPA).

The system is a single bank's platform. It is **not multi-tenant**. Do not add tenant concepts, tenant IDs, or tenant isolation.

---

## 2. What to build

Two deployable projects, plus infrastructure:

1. **`platform/`**: shared platform services, which all products use.
2. **`products/novawallet/`**: the NovaWallet product service. It calls the platform over HTTP and exposes the customer-facing API.
3. **`infra/`**: Docker Compose for local runs, and deployment definitions for one cloud target (see section 15).

### 2.1 Platform shared services (in `platform/`)

| Service | Responsibility | Build status for MVP |
|---|---|---|
| Ledger | Wallets, double-entry journal, balances, transfers, idempotency, statements, reversal | Build fully |
| Audit | Append-only audit trail of every balance change | Build fully |
| Limits and risk | Daily outbound limit (₦500,000 per wallet per day, reset at midnight WAT), rule evaluation | Build the daily limit; other rules stubbed |
| Identity (dev only) | Mock OIDC token issuer for local use. Validates tokens in the platform | Build the token validation middleware and a dev token issuer |
| Customer and KYC | Customer records, KYC tier, BVN and NIN stored only as keyed hashes plus encrypted values | Build the storage and tokenisation; no real BVN lookup |
| Notifications | Accepts notification requests and logs them | Stub (log only) |
| Integration adapters | NIBSS NIP adapter (mock), sanctions screening (stub), credit bureau (stub) | NIP mock only |
| Event publisher | Outbox table and relay that publishes to Kafka | Build (Phase 2) |
| Config and feature flags | Configuration from environment, simple boolean flags | Build |

### 2.2 NovaWallet product service (in `products/novawallet/`)

- Customer-facing API for create wallet, get balance, credit (simulated inbound NIP), transfer, and statement.
- Calls the platform Ledger over HTTP using a typed client with resilience policies (section 7).
- Owns its own product-level validation and maps platform errors to the product's responses.
- Does **not** own balances. The ledger in the platform is the source of truth.

### 2.3 Products not built in this phase

NovaSave, NovaLend, NovaBiz and the remittance corridor are **Designed only**. Do not create their projects yet. Leave a clear extension point (`docs/ROADMAP.md`) describing how each would attach to the platform.

---

## 3. Technology choices and reasons

Record each as an ADR in `docs/adr/`.

| Area | Choice | Reason |
|---|---|---|
| Language and runtime | C# on .NET 8 or 9 LTS | Brief requirement; team skill |
| Web framework | ASP.NET Core minimal APIs | Less ceremony; same middleware model |
| Database | PostgreSQL 16 | Strong transactions, row locks, check constraints, mature tooling |
| Data access | EF Core for migrations and simple queries; raw SQL (Npgsql) for the transfer path | EF Core is fine for CRUD; the money path needs explicit `SELECT ... FOR UPDATE` and precise SQL |
| Migrations | EF Core migrations, run as a separate job before the app starts | Versioned schema changes; expand-and-contract rule (section 12) |
| Cache | Redis | Reference data cache, rate-limit counters, idempotency fast path. Never the source of truth for money |
| Messaging | Apache Kafka (Redpanda in local Compose, managed Kafka in cloud) | Replayable log, per-key ordering, consumer groups |
| Outbox | Transactional outbox table with relay | Atomic write of data and event |
| Resilience | Polly v8 (via `Microsoft.Extensions.Http.Resilience`) | Retry, timeout, circuit breaker, bulkhead in one standard pipeline |
| Validation | FluentValidation | Explicit, testable rules |
| Auth | JWT bearer (`Microsoft.AspNetCore.Authentication.JwtBearer`) | Brief requirement |
| Errors | RFC 7807 Problem Details via `IExceptionHandler` | Brief requirement; one consistent shape |
| API docs | Built-in OpenAPI (`Microsoft.AspNetCore.OpenApi`) with Scalar UI | Spec reachable when the service runs |
| Logging | Serilog with JSON output | Structured logs with correlation IDs |
| Tracing and metrics | OpenTelemetry SDK, exported through an OpenTelemetry Collector | Vendor-neutral; traces cross Kafka headers |
| Containers | Docker, multi-stage builds, non-root user | Reproducible, small, secure images |
| Local orchestration | Docker Compose | Brief requirement: one command starts everything |
| Tests | xUnit, Testcontainers for PostgreSQL and Redis, k6 for load | Real database in tests; no in-memory fakes for the money path |
| CI/CD | GitHub Actions | Standard, integrates with GHCR and approvals |
| Cloud (phase 3) | Azure Container Apps or AKS, Azure Database for PostgreSQL, Azure Cache for Redis, Key Vault | Managed services reduce operational work; Entra ID for staff |

---

## 4. Money rules (non-negotiable)

1. Every amount is a `long` (or `bigint` in PostgreSQL) in kobo. No `float`, `double`, or `decimal` in the money path. Parse decimal Naira input once at the boundary and reject anything with more than two decimal places.
2. Balance can never go below zero. Enforce it three ways: the balance check inside a locked transaction, a PostgreSQL `CHECK (balance_kobo >= 0)` constraint, and a monitoring query that must always return zero violations.
3. Every movement is double-entry. A transfer writes exactly two journal entries (one DR, one CR) whose amounts are equal. The sum of all journal entries per transfer is zero. A test must assert this for every transfer.
4. Balances are a projection updated in the same transaction as the journal entries. A nightly reconciliation job compares the sum of journal entries per wallet with the balance and reports any break.
5. Reversals are new compensating entries. Never update or delete a journal entry or an audit row.
6. Amounts must be positive. Zero and negative amounts are rejected with a validation error.
7. Currency is NGN only. Any other currency is rejected.

---

## 5. Data model (PostgreSQL)

Create these tables in a `ledger` schema. Use `uuid` primary keys unless stated.

```text
customers
  id uuid pk
  kyc_tier smallint not null check (kyc_tier between 0 and 3)
  bvn_hash bytea null          -- keyed HMAC, for lookups only
  bvn_encrypted bytea null     -- encrypted with an app key from configuration (dev) or Key Vault (cloud)
  nin_hash bytea null
  nin_encrypted bytea null
  status text not null
  created_at timestamptz not null default now()

wallets
  id uuid pk
  customer_id uuid not null references customers(id)
  currency char(3) not null default 'NGN' check (currency = 'NGN')
  balance_kobo bigint not null default 0 check (balance_kobo >= 0)
  status text not null check (status in ('ACTIVE','FROZEN','CLOSED'))
  version bigint not null default 0      -- optimistic check and audit
  created_at timestamptz not null default now()

transfers
  id uuid pk
  source_wallet_id uuid not null references wallets(id)
  destination_wallet_id uuid not null references wallets(id)
  amount_kobo bigint not null check (amount_kobo > 0)
  status text not null check (status in ('POSTED','REJECTED','REVERSED','PENDING'))
  idempotency_key text not null unique   -- one row per key globally, see section 6
  payload_hash bytea not null
  reference text null
  reversal_of uuid null references transfers(id)
  created_at timestamptz not null default now()
  check (source_wallet_id <> destination_wallet_id)

journal_entries
  id bigint generated always as identity pk
  transfer_id uuid not null references transfers(id)
  wallet_id uuid not null references wallets(id)
  direction char(2) not null check (direction in ('DR','CR'))
  amount_kobo bigint not null check (amount_kobo > 0)
  created_at timestamptz not null default now()
  -- enforced in code and in a test: per transfer, sum(DR) = sum(CR)

audit_log
  id bigint generated always as identity pk
  entity_type text not null
  entity_id uuid not null
  before_kobo bigint null
  after_kobo bigint null
  actor text not null
  correlation_id text not null
  created_at timestamptz not null default now()

outbox_messages
  id bigint generated always as identity pk
  topic text not null
  message_key text not null
  payload jsonb not null
  schema_version smallint not null default 1
  created_at timestamptz not null default now()
  published_at timestamptz null
  attempts int not null default 0
  last_error text null

statements are produced from journal_entries joined to transfers; do not create a separate statements table.
```

### 5.1 Database roles and grants

- `ledger_app` role: `SELECT, INSERT, UPDATE` on wallets, transfers, journal_entries, outbox_messages, customers. `INSERT, SELECT` only on `audit_log`. No `UPDATE` or `DELETE` on `audit_log` or `journal_entries`.
- `ledger_migrator` role: used only by the migration job.
- The application never connects as a superuser.

### 5.2 Indexes

- `transfers (idempotency_key)` unique, already present.
- `journal_entries (wallet_id, created_at desc, id desc)` for statements (keyset pagination).
- `journal_entries (transfer_id)`.
- `outbox_messages (published_at) where published_at is null` partial index for the relay.
- `transfers (source_wallet_id, created_at)` for the daily limit query.

### 5.3 Partitioning (design now, implement later)

Plan to partition `journal_entries` by month. Write it in `docs/adr/` with the trigger for doing it (for example, more than 50 million rows). Do not implement in MVP.

---

## 6. Transfer flow and idempotency

### 6.1 Endpoint

`POST /v1/transfers` with headers `Authorization: Bearer <jwt>` and `Idempotency-Key: <string up to 255 chars>`.

Body: `{ "sourceWalletId": "...", "destinationWalletId": "...", "amountKobo": 150000, "reference": "optional" }`.

Response on success: `201 Created` with the transfer resource and `Location: /v1/transfers/{id}`.

### 6.2 Idempotency rules

Compute `payload_hash` as SHA-256 over a canonical JSON of the request body (sorted keys, no whitespace). Then:

| Situation | Behaviour |
|---|---|
| Key is new | Process the transfer. Store key, payload hash and response in the same transaction. Return `201`. |
| Key exists, payload hash matches, transfer POSTED | Return the stored response with `200 OK` and header `Idempotent-Replayed: true`. Do not process again. |
| Key exists, payload hash differs | Return `422 Unprocessable Content` as Problem Details with type `idempotency-key-reused`. Do not process. |
| Key exists, transfer still in progress (a concurrent request is holding it) | Return `409 Conflict` with type `idempotency-request-in-progress` and a `Retry-After: 1` header. |
| Key exists, previous attempt REJECTED | Return the stored rejection with its original status. Do not re-run the rules. |
| Key expired (older than 24 hours) | Treat as new only if the platform's retention policy allows; otherwise keep the record. Document the chosen policy in the ADR. |

Concurrent duplicates: the unique constraint on `idempotency_key` decides the winner. The loser catches the unique violation (SQLSTATE 23505), reads the existing row, and applies the table above.

### 6.3 The locked transaction

Inside one database transaction at `READ COMMITTED`:

1. Insert the transfer row with status `PENDING` (this claims the key). If the unique constraint fires, apply section 6.2.
2. Lock both wallet rows in ascending `id` order: `SELECT id, balance_kobo, status FROM wallets WHERE id = ANY(@ids) ORDER BY id FOR UPDATE`.
3. Validate: both wallets exist, both ACTIVE, source is not destination, amount > 0, source balance ≥ amount.
4. Check the daily limit: `SELECT coalesce(sum(amount_kobo),0) FROM transfers WHERE source_wallet_id = @src AND status = 'POSTED' AND created_at >= @midnight_wat_today`. Add the new amount. Reject if the total exceeds ₦500,000 (50,000,000 kobo). Run this query while the source lock is held.
5. Insert two journal entries (DR source, CR destination).
6. Update both balances. Use `balance_kobo = balance_kobo - @amount` and `balance_kobo = balance_kobo + @amount` with the check constraint as the backstop.
7. Insert two audit rows (before and after values).
8. Insert one outbox row `wallet.transfer.posted.v1` with the transfer ID, wallet IDs and amount (no customer names or phone numbers).
9. Update the transfer status to `POSTED`.
10. Commit. On any exception, roll back everything, including the key claim. Then, for business rejections (steps 3 and 4), store the REJECTED state in a separate short transaction so a retry gets the same answer.

Never call another service, make an HTTP request, or wait on Redis while the locks are held.

### 6.4 Midnight WAT

Africa/Lagos is UTC+1 with no daylight saving. Compute "midnight today WAT" in code using the `Africa/Lagos` time zone (or a fixed +01:00 offset) and convert to UTC for the query. Test it across the midnight boundary.

---

## 7. Error handling and retry policy

### 7.1 Global error handling

- Register one `IExceptionHandler` that converts every unhandled exception to Problem Details (RFC 7807).
- Use a fixed set of domain exception types, each mapped to a status code:

| Exception | Status | Problem type |
|---|---|---|
| Validation failure (FluentValidation) | 400 | `validation-error` (with an `errors` map) |
| Missing or invalid token | 401 | `unauthorized` |
| Token valid but not allowed (ownership, scope) | 403 | `forbidden` |
| Wallet or transfer not found | 404 | `not-found` |
| Insufficient funds | 422 | `insufficient-funds` |
| Daily limit exceeded | 422 | `daily-limit-exceeded` |
| Wallet not active | 422 | `wallet-not-active` |
| Idempotency key reused with different payload | 422 | `idempotency-key-reused` |
| Idempotency request still in progress | 409 | `idempotency-request-in-progress` |
| Concurrency conflict after retries | 409 | `concurrency-conflict` |
| Rate limit exceeded | 429 | `rate-limit-exceeded` (with `Retry-After`) |
| Dependency unavailable or circuit open | 503 | `dependency-unavailable` (with `Retry-After`) |
| Anything else | 500 | `internal-error` (no stack trace, no internal message) |

- Every Problem Details response includes `traceId` and `correlationId` extensions.
- Never return stack traces, SQL text, or connection strings in responses.
- Log every 5xx with the full exception, the trace ID and the correlation ID. Log 4xx at Information or Warning, without the request body.

### 7.2 Retry policy

Use one Polly v8 resilience pipeline for each outbound dependency, defined in configuration:

| Policy | Setting (starting values, tune with load tests) |
|---|---|
| Timeout per attempt | 2 seconds for ledger calls; 5 seconds for NIP mock |
| Retry | 3 attempts, exponential backoff starting at 200 ms, with jitter, only for transient failures (timeouts, 502, 503, 504, connection reset) |
| Circuit breaker | Open when 50% of calls fail over 20 calls in 30 seconds; stay open 15 seconds; half-open allows 5 trial calls |
| Bulkhead | Max 100 concurrent calls per dependency; queue of 50 |

Rules:
- **Never retry a non-idempotent POST unless it carries an `Idempotency-Key`.** The transfer POST carries one, so it may be retried safely.
- **Never retry business errors** (4xx except 408 and 429).
- **Retry inside the database on transient errors** only: serialization failure (40001) and deadlock (40P01). Use at most 3 attempts with jitter. Map exhaustion to `409 concurrency-conflict`.
- **Outbox relay retries**: exponential backoff per message, up to 10 attempts. After that, move the message to a dead-letter topic `wallet.transfer.posted.v1.dlq` and set `last_error`.
- **Do not retry the NIP call automatically on timeout.** Set the transfer to `PENDING` and let the reconciliation job resolve it. A blind retry could double-pay.

### 7.3 Graceful degradation

- Redis down: idempotency falls back to the database only; rate limiting falls back to per-instance in-memory limits. Log a warning and expose a metric.
- Kafka down: the outbox keeps accumulating. Transfers still succeed. The relay resumes when Kafka returns.
- Platform down (from NovaWallet's view): NovaWallet returns `503` with `Retry-After`. Circuit breaker prevents a retry storm.

---

## 8. Authentication and authorization

### 8.1 Authentication

- JWT bearer validation in both services. Validate issuer, audience, lifetime (clock skew 30 seconds), signature and expiry.
- Dev issuer: a small mock OIDC endpoint in `platform/` that issues RS256 tokens with keys generated at startup (or from a dev key file that is git-ignored). Document clearly that production uses a managed identity provider.
- Access tokens last 10 minutes. The dev issuer must support refresh tokens with rotation and reuse detection (store refresh token hashes in Redis or Postgres).
- Claims used: `sub` (customer or staff ID), `scope` (for example `wallet:read wallet:transfer`), `role` (`customer` or `staff`), `kyc_tier`.

### 8.2 Authorization

- Gateway level: token must be valid. Coarse checks only.
- Service level: check the resource. A customer may only read or transfer from a wallet they own. Check ownership in the service, against the database, on every request.
- Scopes gate each endpoint (`wallet:transfer`, `wallet:read`, `statement:read`).
- Staff manual adjustments (if built) require maker-checker: two different staff IDs, one proposes and one approves. Enforce in the database with a constraint `proposed_by <> approved_by`.
- Step-up: transfers above ₦100,000 (10,000,000 kobo) or to a new beneficiary require a `step_up` claim (stubbed in MVP; test that the check exists and rejects without the claim).

### 8.3 Secrets

- No secrets in source. Use environment variables. Provide `.env.example`.
- The HMAC key for BVN and NIN hashes and the encryption key come from configuration. In cloud, load from Key Vault.

---

## 9. Data privacy

- Classify data: Restricted (BVN, NIN, PIN, account numbers), Confidential (names, phone numbers, addresses), Internal.
- BVN and NIN are never stored in plain text. Store a keyed HMAC for lookup and an encrypted value (AES-GCM with a random nonce per value). Never log them.
- Logs and traces mask account numbers (show the last four digits only) and never include names or BVN or NIN.
- Kafka events carry IDs and amounts only. No names, phone numbers or account numbers.
- Provide a data subject access endpoint stub and an erasure workflow design. Erasure of customer identity fields is allowed; ledger records are pseudonymised (customer ID is retained, identity fields are removed), because the ledger must be kept.
- Retention: document in `docs/DATA_RETENTION.md`. Keep the period as a configuration value, with a placeholder marked "confirm with compliance".
- Write a short DPIA-style note in `docs/PRIVACY.md` covering what is collected, why, where it is stored, who can access it, and how long it is kept.

---

## 10. Performance and scalability

### 10.1 Targets (planning figures, validate them with tests)

- Transfer endpoint: p95 under 400 ms, p99 under 800 ms, at 200 requests per second on the local Compose stack.
- Balance read: p95 under 50 ms.
- Statement page (50 items): p95 under 300 ms.
- Zero negative balances and zero journal drift under all load tests.

### 10.2 Design rules

- Keep lock hold time short (section 6.3). No network calls inside a transaction.
- Use connection pooling (Npgsql pool sizing set in config; PgBouncer in the cloud phase).
- Statements use keyset pagination on `(created_at, id)`. No `OFFSET`.
- Read-heavy endpoints (balance, statement) may read from a replica in the cloud phase. Show data freshness in the response (`asOf` timestamp).
- Hot wallets (for example merchant collection wallets, when built): plan sub-accounts. Do not build in MVP; document in ADR.
- Stateless services: no in-memory session state. Everything shared lives in Postgres or Redis.
- Enable HTTP response compression for JSON only where measured to help.
- Set request body size limits (for example 16 KB) and request timeouts.

### 10.3 Load testing

- k6 scripts in `loadtest/`:
  - `transfer-steady.js`: 200 rps for 5 minutes against random wallets with sufficient balance.
  - `transfer-hot-wallet.js`: many concurrent transfers from one wallet with insufficient total balance. Assert the final balance is never negative and the sum across wallets is unchanged.
  - `idempotency-replay.js`: the same key sent 50 times in parallel. Assert exactly one transfer exists.
- Record results in `docs/PERFORMANCE.md`: date, hardware, config, p50, p95, p99, errors, and what changed.

### 10.4 Scalability path (document, partially implement)

- Services scale horizontally on CPU and request rate (HPA in cloud; Compose `deploy.replicas` locally).
- Event consumers scale on Kafka consumer lag.
- Database: scale up first, then add read replicas, then partition the journal by month, then shard by a stable key (customer or wallet). Write this in `docs/adr/0xx-scalability.md`.

---

## 11. Observability and monitoring

### 11.1 Instrumentation

- OpenTelemetry in both services: ASP.NET Core, HttpClient, Npgsql, Redis, Kafka producer.
- Propagate W3C trace context through HTTP and through Kafka message headers.
- Correlation ID: accept `X-Correlation-Id` from the caller or generate one. Add it to every log line, response header and Problem Details extension.
- Serilog with JSON output and OpenTelemetry enrichers. A PII scrubbing enricher masks account numbers and removes BVN or NIN fields.

### 11.2 Metrics

RED metrics per endpoint (rate, errors, duration) and USE metrics for the database and Redis. Also these business metrics, named exactly:

| Metric | Type | Meaning | Alert |
|---|---|---|---|
| `ledger_transfers_total{outcome}` | counter | POSTED, REJECTED, PENDING | Error ratio above 1% for 5 minutes |
| `ledger_transfer_duration_seconds` | histogram | Transfer latency | p95 above 400 ms for 10 minutes |
| `ledger_idempotency_replays_total` | counter | Replayed responses | Informational |
| `ledger_idempotency_conflicts_total` | counter | Key reused with different payload | Investigate if sustained |
| `ledger_negative_balance_violations` | gauge | From the monitoring query; must be 0 | Any value above 0 pages immediately |
| `ledger_journal_drift_total` | gauge | Wallets where journal sum differs from balance; must be 0 | Any value above 0 pages |
| `outbox_lag_seconds` | gauge | Age of oldest unpublished outbox message | Above 60 seconds |
| `outbox_dead_letter_total` | counter | Messages moved to DLQ | Any increase |
| `circuit_breaker_state{dependency}` | gauge | 0 closed, 1 half-open, 2 open | Open for more than 1 minute |

### 11.3 Health endpoints

- `/health/live`: process is up. No dependency checks.
- `/health/ready`: database reachable, migrations applied, Kafka reachable (if enabled), Redis reachable (degraded, not failed, if down).
- Used by Docker healthcheck and by the orchestrator.

### 11.4 Dashboards and alerts

- Grafana dashboards as code (JSON in `infra/grafana/`): one for the API (RED), one for the ledger (business metrics), one for the outbox and Kafka.
- Alert rules in `infra/prometheus/alerts.yml`.
- Synthetic probe: a script that creates a wallet, credits it, transfers, and reads the statement every minute against the running stack.

### 11.5 Audit versus logs

The audit table is evidence. Logs are for debugging. Do not use logs as the audit trail, and do not write debugging detail into the audit table.

---

## 12. Versioning and change management

- REST: path versioning, `/v1/...`. Additive changes stay in v1 (new optional fields, new endpoints). Breaking changes go to `/v2` with a 12-month deprecation window and a `Sunset` response header on the old version.
- Problem Details `type` values are stable identifiers. Never rename one.
- Events: topic names carry the version (`wallet.transfer.posted.v1`). Payloads include `schemaVersion`. A breaking change creates `v2` alongside `v1`. Backward-compatible changes add optional fields only.
- Database: expand and contract. Add the new column or table (expand), deploy code that writes both, backfill, switch reads, then remove the old column (contract) in a later release. Never drop or rename a column in the same release that stops using it.
- Migrations are forward-only and idempotent. The migration job runs before the new version of the app starts.
- Shared contracts (the platform client library used by NovaWallet) use semantic versioning.
- Feature flags for risky behaviour, default off in production until verified.

---

## 13. Release and deployment strategy

- Environments: `dev` (local Compose), `staging` (one cloud environment), `production` (gated by manual approval).
- Trunk-based development. Short-lived branches. Merge to `main` only when CI is green.
- Canary: 5% of traffic, then 25%, then 100%, with automatic rollback if the error ratio or p95 breaches the SLO for 5 minutes.
- Rollback: redeploy the previous image tag. Database migrations are forward-only, so rollback must not depend on a schema reversal (expand-and-contract guarantees this).
- Every deployment records the git SHA, image digest, migration version and time.

---

## 14. Docker

### 14.1 Images

- One multi-stage `Dockerfile` per service:
  - Build stage: `mcr.microsoft.com/dotnet/sdk:8.0` (or 9.0).
  - Runtime stage: `mcr.microsoft.com/dotnet/aspnet:8.0-alpine` or `-jammy`, non-root user, read-only root filesystem in Compose, `HEALTHCHECK` calling `/health/live`.
- `.dockerignore` excludes `bin`, `obj`, `.git`, `.env`, test results.
- Pin base image versions. Scan with Trivy in CI.
- Produce an SBOM with Syft and attach it to the image in CI.

### 14.2 Compose services

`docker-compose.yml` must start everything with one command: `docker compose up --build`.

| Service | Image or build | Purpose |
|---|---|---|
| `postgres` | `postgres:16` | Ledger database, with init script creating roles |
| `redis` | `redis:7` | Cache, rate limits, idempotency fast path |
| `redpanda` | `redpandadata/redpanda` | Kafka-compatible broker for local use |
| `migrator` | built from `platform/` | Runs EF Core migrations, then exits |
| `platform` | built from `platform/` | Shared services API |
| `novawallet` | built from `products/novawallet/` | Product API |
| `otel-collector` | `otel/opentelemetry-collector-contrib` | Receives telemetry |
| `jaeger` | `jaegertracing/all-in-one` | Trace UI |
| `prometheus` | `prom/prometheus` | Metrics |
| `grafana` | `grafana/grafana` | Dashboards |
| `k6` | `grafana/k6` | Load tests, under a `loadtest` profile so it does not start by default |

Rules:
- `depends_on` with `condition: service_healthy` for postgres, redis and redpanda, and `service_completed_successfully` for migrator.
- Named volumes for data. No host bind mounts for application data.
- Credentials from `.env` (git-ignored). `.env.example` committed with placeholder values.
- Expose only the two APIs and Grafana to the host. Keep databases on the internal network.

---

## 15. CI/CD and real-time deployment

### 15.1 Continuous integration (GitHub Actions, on every pull request)

1. Restore, build with warnings as errors.
2. Format check: `dotnet format --verify-no-changes`.
3. Unit tests.
4. Integration tests with Testcontainers (PostgreSQL and Redis) on the runner.
5. Concurrency and idempotency tests (these must run on every PR, not only nightly).
6. Code scanning: CodeQL.
7. Dependency scan: `dotnet list package --vulnerable --include-transitive` must have no high or critical findings.
8. Build the Docker images, scan with Trivy (fail on high or critical), generate an SBOM with Syft.
9. Start the full Compose stack in CI and run the smoke test (section 15.4).

### 15.2 Continuous delivery (on merge to `main`)

1. Build and push images to GitHub Container Registry (GHCR), tagged with the git SHA.
2. Deploy to staging automatically.
3. Run migrations as a job before the app rollout.
4. Run the smoke test against staging.
5. Production deployment requires a manual approval step (GitHub Environments with required reviewers). Use the canary steps in section 13.

### 15.3 Infrastructure as code

- `infra/` holds Terraform (or Bicep) for the cloud target: resource group, container apps environment or AKS, PostgreSQL flexible server (zone-redundant in production), Redis, Key Vault, container registry, log analytics.
- Remote state, versioned, locked. No manual changes in the portal after the first apply.

### 15.4 Smoke test (a script, runs in CI and after each deployment)

`scripts/smoke.sh` (or `.ps1`) that:
1. Gets a dev token.
2. Creates two wallets, credits the first with ₦10,000.
3. Transfers ₦2,500 from the first to the second, with an idempotency key.
4. Replays the same request and checks the response is identical with `Idempotent-Replayed: true`.
5. Reads both balances and checks the arithmetic.
6. Reads the statement and checks the two journal entries sum to zero.
7. Checks `/health/ready` on both services.
8. Exits non-zero on any failure, and prints the correlation ID of the failing request.

### 15.5 Deploying for real-time testing

Two options. Start with A; do B only after A is stable.

- **Option A (fastest, for the interview):** One small Linux VM (Azure or any provider). Install Docker. Clone the repo. Put `.env` on the server. Run `docker compose up -d`. Put Caddy in front for HTTPS with a real domain or the VM's public IP. Expose `/docs` (OpenAPI), the NovaWallet API, and Grafana behind a password. Deploy via GitHub Actions over SSH with the image tag as input.
- **Option B (cloud-native):** Azure Container Apps for the two services, Azure Database for PostgreSQL, Azure Cache for Redis, Event Hubs with the Kafka endpoint (or managed Kafka), Key Vault for secrets, managed identity for the app. Defined in `infra/`.

Cost: keep the VM or the Container Apps environment small and stop it after the interview if it is not needed.

---

## 16. Testing strategy

| Level | What | Tools | Must pass before merge |
|---|---|---|---|
| Unit | Money arithmetic, validation rules, midnight WAT boundary, idempotency hash canonicalisation, error mapping | xUnit | Yes |
| Integration | Each endpoint against real PostgreSQL and Redis | xUnit, Testcontainers, WebApplicationFactory | Yes |
| Concurrency | 50 parallel transfers from one wallet with insufficient total balance; final balance never negative; sum across wallets unchanged | xUnit with `Task.WhenAll` | Yes |
| Idempotency | 50 parallel requests with one key; exactly one transfer row; all responses equal | xUnit | Yes |
| Idempotency conflict | Same key, different payload, returns 422 | xUnit | Yes |
| Double-entry | Every transfer has DR and CR summing to zero | xUnit plus SQL check | Yes |
| Authorization | Customer cannot transfer from another customer's wallet; missing scope returns 403 | xUnit | Yes |
| Error handling | Every row of the table in section 7.1 returns the right status and Problem Details shape | xUnit | Yes |
| Resilience | Stop the database mid-test; the API returns 503 with Retry-After; no negative balance after restart | Testcontainers | Yes |
| Retry | Injected transient fault succeeds on retry; business error is not retried | xUnit with a fake handler | Yes |
| Contract | NovaWallet's client against the platform's OpenAPI (Pact optional) | xUnit | Recommended |
| Load | k6 scripts in section 10.3 | k6 | Run before each release, not on every PR |
| Smoke | Section 15.4 | Bash or PowerShell | Yes, after every deployment |

Rules:
- Tests use real PostgreSQL. No in-memory database for the money path.
- Each test creates its own data and cleans up.
- Concurrency tests must be deterministic enough to fail when the locking is removed. Prove this once by temporarily removing `FOR UPDATE` and confirming the test fails. Record the result in the README.

---

## 17. Code structure

```text
repo/
  platform/
    src/
      Platform.Api/             HTTP endpoints, auth, error handling, OpenAPI
      Platform.Ledger/          domain and application logic: transfers, journal, balances
      Platform.Persistence/     EF Core, Npgsql raw SQL, migrations
      Platform.Audit/           audit writer
      Platform.Limits/          daily limit rule
      Platform.Customers/       customer and KYC storage, tokenisation
      Platform.Outbox/          outbox writer and relay (hosted service)
      Platform.Integrations/    NIP mock, sanctions stub, bureau stub
      Platform.Shared/          Money, Result types, correlation, errors, configuration
    tests/
      Platform.UnitTests/
      Platform.IntegrationTests/
      Platform.ConcurrencyTests/
    Dockerfile
  products/
    novawallet/
      src/
        NovaWallet.Api/         customer API, auth, error mapping
        NovaWallet.Application/ product rules and orchestration
        NovaWallet.PlatformClient/  typed client, resilience pipeline, contracts
      tests/
        NovaWallet.UnitTests/
        NovaWallet.IntegrationTests/
      Dockerfile
  infra/
    compose/                    docker-compose overrides if needed
    postgres/init.sql           roles and grants
    otel/otel-collector.yaml
    prometheus/prometheus.yml, alerts.yml
    grafana/                    dashboards as JSON
    terraform/ or bicep/        cloud target (phase 3)
  loadtest/                     k6 scripts
  scripts/                      smoke test, helper scripts
  docs/
    README.md                   architecture, decisions, trade-offs, how to run and test
    AI_USAGE.md                 see section 18
    adr/                        one file per decision
    ASSUMPTIONS.md
    ROADMAP.md
    PERFORMANCE.md
    PRIVACY.md
    DATA_RETENTION.md
    STATUS.md                   Built, Stubbed, Designed
  openapi/                      exported openapi.json snapshots per version
  .github/workflows/            ci.yml, cd-staging.yml, cd-production.yml
  docker-compose.yml
  .env.example
  .dockerignore
  .gitignore
  README.md
```

Dependency rules (enforce with a test or an analyser):
- `Platform.Ledger` must not reference `Platform.Api`, EF Core or Npgsql.
- `NovaWallet.Application` must not reference the platform's persistence project. It talks to the platform through `NovaWallet.PlatformClient` only.
- No project references the Api project of another service.

---

## 18. AI usage (required by the brief)

Create `docs/AI_USAGE.md` with:

1. Each AI tool used and what it was used for (design review, code generation, test generation, documentation).
2. Two or three concrete prompts and what came back, pasted in full or summarised with the key output.
3. At least one specific case where the AI's output was wrong, unsafe or naive for a financial system. Describe how it was caught and what was changed. Examples to look for in the code: a balance check outside the lock, a float used for money, a retry on a non-idempotent call, a missing ownership check.
4. The rules used for AI-assisted work: no secrets or real personal data in prompts; money-path code needs human review and tests; generated tests must include edge cases, not only happy paths.

Do not write this section from memory. Record it as the work happens.

---

## 19. README requirements

`README.md` must contain:

1. What the system is, in one paragraph.
2. A diagram (copy from the design deck or regenerate with Mermaid or Graphviz).
3. How to run: `cp .env.example .env` then `docker compose up --build`. URLs for the APIs, OpenAPI, Grafana, Jaeger.
4. How to test: unit, integration, concurrency, load, smoke.
5. Key decisions and trade-offs (link to ADRs).
6. What is built, what is stubbed, what is designed only (link to `docs/STATUS.md`).
7. Assumptions (link to `docs/ASSUMPTIONS.md`).
8. Known limitations and what to do next.
9. The result of the concurrency test with the `FOR UPDATE` removed (section 16).

---

## 20. OpenAPI

- Generate the OpenAPI document from the running service.
- Serve it at `/openapi/v1.json`, and show it through Scalar at `/docs`.
- Commit a snapshot in `openapi/` for each release and fail CI if an endpoint changes without a version bump (a simple diff check is enough).

---

## 21. Phases and acceptance criteria

Build in this order. Each phase ends with a demo and a passing test run.

### Phase 0: ledger core (MVP, required for the interview)

Scope: platform Ledger, Audit, Limits (daily), Customers (minimal), Identity dev issuer, NovaWallet API (create wallet, balance, credit, transfer, statement), global error handling, idempotency, the locked transaction, JWT, OpenAPI, Docker Compose with Postgres and the two services, unit and integration tests, the concurrency and idempotency tests, `docs/` (README, AI_USAGE, STATUS, ASSUMPTIONS, ADR for the top decisions).

Acceptance:
- `docker compose up --build` starts everything with no manual steps.
- Every endpoint in section 6 and section 7.1 behaves as the tables say.
- Concurrency test passes; removing `FOR UPDATE` makes it fail.
- Idempotency test passes.
- Smoke script passes locally.
- OpenAPI is served.
- CI runs build and tests on every PR.

### Phase 1: product boundary and resilience

Scope: NovaWallet calls the platform through the typed client with the full resilience pipeline (section 7.2). Redis for rate limiting and the idempotency fast path. Health endpoints. Structured logging with correlation IDs.

Acceptance:
- Stopping the platform causes NovaWallet to return 503 with Retry-After; the circuit opens; it recovers when the platform returns.
- Injected transient faults succeed on retry; business errors are not retried.
- Rate limit returns 429 with Retry-After.

### Phase 2: events and observability

Scope: outbox table and relay, Redpanda in Compose, `wallet.transfer.posted.v1` published, a notification consumer that logs the event, DLQ after 10 attempts. OpenTelemetry to the Collector, Jaeger traces across HTTP and Kafka, Prometheus metrics, Grafana dashboards, alert rules, the synthetic probe.

Acceptance:
- A transfer produces exactly one event on the topic (test with a consumer).
- Killing Redpanda does not lose transfers; events arrive after recovery.
- A trace shows NovaWallet, the platform and the Kafka consumer under one trace ID.
- Business metrics in section 11.2 appear in Prometheus.
- The negative-balance monitoring query returns zero in the load test.

### Phase 3: CI/CD, load and real-time deployment

Scope: GitHub Actions CI and CD as in section 15, Trivy and SBOM, staging deployment, k6 load tests, `docs/PERFORMANCE.md`, Option A deployment (VM with Caddy), then Option B if time allows.

Acceptance:
- Merge to main deploys to staging automatically and the smoke test passes there.
- Production deployment requires approval.
- Load test meets the targets in section 10.1, or `docs/PERFORMANCE.md` records the gap and the next step.
- A public HTTPS URL serves the API and `/docs`.

### Phase 4 (designed only, do not build now)

NovaSave, NovaLend, NovaBiz, the remittance corridor, USSD, Temporal workflows, full sanctions screening, real NIP integration, data residency region selection, managed HSM for PIN material. Each goes in `docs/ROADMAP.md` with its dependencies on the platform.

---

## 22. Definition of done (every feature)

- Code compiles with warnings as errors.
- Unit and integration tests cover the happy path, each error in the table, and the edge cases.
- Money-path changes have a concurrency or invariant test.
- OpenAPI updated and the diff check passes.
- Structured logs and metrics added where the feature changes behaviour.
- README and `docs/STATUS.md` updated. Assumptions recorded.
- No secrets, no real personal data, no stack traces in responses.
- Docker image builds and passes the smoke test.

---

## 23. Ground rules for the coding agent

- Read this whole document before writing code. Ask one clear question if something is ambiguous, then continue with the most reasonable assumption and record it in `docs/ASSUMPTIONS.md`.
- Do not add features outside the phases without asking.
- Do not mark anything as Built in `STATUS.md` until a test or a run proves it.
- Prefer boring, explicit code over clever abstractions in the money path.
- Keep each commit small. Use conventional commit messages.
- Show the user a summary after each phase: what was built, what passed, what is stubbed, what failed and why.
