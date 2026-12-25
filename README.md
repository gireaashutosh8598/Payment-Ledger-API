# Automated Financial Ledger API

A .NET 8 Web API for account-to-account payments backed by a SQL Server double-entry ledger. Every posted payment is committed atomically with equal debit and credit totals, and historical posted entries are not edited in place.

## Architecture

```mermaid
flowchart LR
    Client[Web client / API consumer] --> Controllers[ASP.NET Core controllers]
    Controllers --> Services[Application services]
    Services --> Rules[Domain financial rules]
    Services --> EF[EF Core / SQL Server]
    EF --> Tables[(Ledger tables)]
    Tables --> Trigger[SQL Server posted-journal trigger]
    Services --> Ops[Reconciliation and anomaly services]
```

The backend is organized into controllers, DTOs, application concerns, domain entities/rules, infrastructure data access, and services. Controllers only coordinate HTTP concerns; payment and ledger rules live in services and the domain layer.

## Technology

- C# / ASP.NET Core 8 Web API
- Entity Framework Core 8 and SQL Server
- JWT Bearer authentication with `Admin` and `User` roles
- BCrypt password hashing
- Serilog structured request logging
- Swagger/OpenAPI
- xUnit unit tests and SQL Server integration tests
- React/Vite frontend in `frontend/`

## Data model

```mermaid
erDiagram
    Users ||--o{ UserRoles : has
    Roles ||--o{ UserRoles : grants
    Users ||--o{ AccountMembers : owns
    Accounts ||--o{ AccountMembers : permits
    Accounts ||--o{ LedgerEntries : receives
    LedgerTransactions ||--|| JournalEntries : contains
    JournalEntries ||--|{ LedgerEntries : balances
    Payments ||--|| LedgerTransactions : creates
    Users ||--o{ Payments : requests
    IdempotencyRecords }o--|| Payments : replays
    ReconciliationRuns ||--o{ ReconciliationResults : produces
    Accounts ||--o{ ReconciliationResults : checked
    Payments ||--o{ AnomalyFlags : flags
```

Important database protections include unique account/reference/idempotency keys, decimal(19,4) monetary columns, foreign keys, rowversion concurrency columns, positive-amount checks, and a SQL Server trigger that rejects a posted journal without at least one debit, one credit, equal totals, and matching ledger-line sums.

## API endpoints

| Method | Endpoint | Purpose | Authorization |
|---|---|---|---|
| POST | `/api/auth/register` | Register a user | Anonymous |
| POST | `/api/auth/login` | Issue a JWT | Anonymous |
| GET | `/api/auth/me` | Current profile | User/Admin |
| POST | `/api/accounts` | Create an account and optional opening balance | Admin |
| GET | `/api/accounts` | List visible accounts | User/Admin |
| GET | `/api/accounts/{id}/balance` | Read a balance snapshot | User/Admin |
| GET | `/api/accounts/{id}/transactions` | Read posted account entries | User/Admin |
| POST | `/api/payments/transfer` | Post an account transfer | User/Admin |
| GET | `/api/payments/{id}` | Read a payment | User/Admin |
| GET | `/api/payments?page=1&pageSize=50` | Paginated payments | User/Admin |
| POST | `/api/payments/{id}/reverse` | Create a compensating reversal | Admin |
| GET | `/api/ledger/entries` | Read posted ledger lines | User/Admin |
| GET | `/api/ledger/transactions/{id}` | Read a journal and its lines | User/Admin |
| POST | `/api/admin/reconciliation/run` | Run reconciliation | Admin |
| GET | `/api/admin/reconciliation` | Read reconciliation history | Admin |
| GET | `/api/admin/anomalies` | Read anomaly flags | Admin |
| GET | `/health` | Process health check | Anonymous |

`POST /api/payments/transfer` requires an `Idempotency-Key` header. Reusing the key with the same payload returns the original result; reusing it with a different payload returns a conflict.

## Local setup

Prerequisites:

- .NET 8 SDK
- SQL Server, SQL Server Express, LocalDB, or another SQL Server-compatible instance
- Node.js 20+ for the frontend

1. Set a private connection string and JWT key through user secrets, environment variables, or an untracked local settings file. The JWT key must be at least 32 bytes.

```powershell
$env:ConnectionStrings__DefaultConnection = 'Server=(localdb)\mssqllocaldb;Database=FinancialLedgerDb;Trusted_Connection=True;TrustServerCertificate=True;'
$env:Jwt__Key = 'replace-with-a-long-development-only-secret-key'
$env:Jwt__Issuer = 'AutomatedFinancialLedgerAPI'
$env:Jwt__Audience = 'AutomatedFinancialLedgerClient'
```

2. Apply migrations explicitly:

```powershell
cd AutomatedFinancialLedgerAPI
dotnet ef database update --context LedgerDbContext
```

The application does not silently migrate production databases on startup. The migrations seed the `Admin` and `User` roles, anomaly rules, and account `9999` as the opening-balance equity account.

3. Run the API:

```powershell
dotnet run --project .\AutomatedFinancialLedgerAPI\AutomatedFinancialLedgerAPI.csproj
```

Swagger is available in Development at `/swagger`.

4. Run the frontend:

```powershell
cd frontend
npm install
npm run dev
```

Configure the Vite proxy in `frontend/vite.config.ts` if the API is not running on its configured local port.

## Configuration

| Setting | Purpose |
|---|---|
| `ConnectionStrings:DefaultConnection` | SQL Server connection string |
| `Jwt:Key` | Signing secret, minimum 32 bytes |
| `Jwt:Issuer` / `Jwt:Audience` | JWT validation boundaries |
| `Jwt:ExpirationMinutes` | Token lifetime |
| `Cors:AllowedOrigins` | Explicit browser origins |
| `AdminBootstrap:Enabled` | Disabled by default; enables one-time admin bootstrap |
| `AdminBootstrap:Email` / `Password` / `FullName` | Bootstrap credentials supplied through secret storage |

Never commit production secrets or enable the bootstrap credentials in a shared environment without a controlled secret rotation process.

## Sample requests

Register and log in:

```http
POST /api/auth/register
Content-Type: application/json

{"fullName":"Ada Lovelace","email":"ada@example.com","password":"A-strong-password-12"}
```

```http
POST /api/auth/login
Content-Type: application/json

{"email":"ada@example.com","password":"A-strong-password-12"}
```

Transfer:

```http
POST /api/payments/transfer
Authorization: Bearer eyJ...
Idempotency-Key: transfer-2026-0001
Content-Type: application/json

{
  "sourceAccountId": 2,
  "destinationAccountId": 3,
  "amount": 125.50,
  "currency": "USD",
  "description": "Invoice settlement"
}
```

## Testing

Run backend build and unit tests:

```powershell
dotnet build .\AutomatedFinancialLedgerAPI\AutomatedFinancialLedgerAPI.csproj
dotnet test .\tests\AutomatedFinancialLedgerAPI.UnitTests\AutomatedFinancialLedgerAPI.UnitTests.csproj
```

The integration test uses a real SQL Server-compatible database. Set `SQLSERVER_TEST_CONNECTION` to a disposable test database before running it:

```powershell
$env:SQLSERVER_TEST_CONNECTION = 'Server=localhost;Database=FinancialLedger_Integration;User Id=sa;Password=...;TrustServerCertificate=True;'
dotnet test .\tests\AutomatedFinancialLedgerAPI.IntegrationTests\AutomatedFinancialLedgerAPI.IntegrationTests.csproj
```

Without that variable, the integration test is explicitly skipped rather than pretending to validate SQL Server behavior.

## Engineering decisions

- Money is represented with `decimal`; floating-point types are not used for financial values.
- Transfers use a SQL Server `Serializable` transaction and deterministic account ordering to reduce overspending races.
- Explicit account, payment-reversal, payment-transfer, and reconciliation transactions execute through SQL Server's retry strategy so transient failures do not bypass transaction safety.
- Idempotency is protected by a database unique index and request-payload SHA-256 hash.
- Posted journals are immutable in normal workflows. Corrections are compensating reversal transactions.
- Opening balances are posted as balanced journals against the system opening-balance equity account.
- Reconciliation recalculates balances from posted ledger lines and stores run/result history.
- Anomaly detection is rule-based only: configured large-transfer and rapid-repeated-attempt rules create flags; it is not described as machine learning or fraud proof.
- API errors are returned through centralized exception handling with a correlation trace ID, without passwords or secrets in logs/responses.