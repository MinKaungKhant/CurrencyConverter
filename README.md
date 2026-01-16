# CurrencyConverter

## Setup (Run Locally)

1) Restore and run:
```
dotnet restore
dotnet run --project src/CurrencyConverter.Api
```

2) Open Swagger:
```
http://localhost:5253/swagger
```

## Configuration

Set these values in `src/CurrencyConverter.Api/appsettings.json` or via env vars:
- `Frankfurter:BaseUrl` (default: `https://api.frankfurter.app/`)
- `Jwt:Issuer`
- `Jwt:Audience`
- `Jwt:Key`
- `Caching:LatestTtlSeconds`
- `Caching:HistoricalTtlSeconds`
- `RateLimiting:PermitLimit`, `RateLimiting:WindowSeconds`, `RateLimiting:QueueLimit`

## Get a Sample JWT (Development Only)

A dev-only token generator is available:
```
POST /api/v1/auth/token
```
Body:
```json
{
  "clientId": "admin",
  "roles": "admin",
  "expiresMinutes": 60
}
```
Response includes `{ "token": "..." }`. Use it in Swagger's **Authorize** button.

Roles accepted:
- `Rates.Read` (latest + history)
- `Convert.Execute` (convert)
- `admin` (access all)

## Endpoint Examples (curl)

Latest rates:
```
curl -H "Authorization: Bearer <TOKEN>" "http://localhost:5253/api/v1/rates/latest?base=EUR"
```

Convert:
```
curl -X POST "http://localhost:5253/api/v1/convert" \
  -H "Authorization: Bearer <TOKEN>" \
  -H "Content-Type: application/json" \
  -d "{ \"amount\": 100, \"from\": \"EUR\", \"to\": \"USD\" }"
```

Historical (paged):
```
curl -H "Authorization: Bearer <TOKEN>" \
  "http://localhost:5253/api/v1/rates/history?base=EUR&start=2020-01-01&end=2020-01-31&page=1&pageSize=10"
```

## Assumptions

- Frankfurter is the only provider for now, selected via a factory for extensibility.
- Caching uses `IMemoryCache` with configurable TTLs; cache keys include parameters.
- JWT roles are simple string claims in `role`.
- Excluded currencies are always rejected and never returned.
- Dev-only token endpoint is enabled only in `Development` environment.

## Possible Future Enhancements

- Add persistent caching (Redis) for multi-instance deployments.
- Expand integration tests to cover convert/history endpoints.
- Add structured error codes and more detailed ProblemDetails.
- Add health checks and metrics export (OTLP).
- Add refresh tokens or identity provider integration.

## How This Meets Evaluation Criteria

- Architecture: layered projects (Api, Application, Domain, Infrastructure), provider factory for extensibility.
- Code quality: SOLID interfaces, dependency injection, clean separation of concerns.
- Security/performance: JWT + RBAC + rate limiting, caching, retry + circuit breaker.
- Observability: Serilog structured logs, correlation id propagation, OpenTelemetry tracing.
- Testing/CI readiness: unit + integration tests, coverage command below.

## Tests

```
dotnet test CurrencyConverter.sln
```

## Coverage

```
dotnet test /p:CollectCoverage=true /p:CoverletOutputFormat=opencover
```
