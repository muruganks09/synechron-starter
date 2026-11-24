# Card Control API

.NET 10 ASP.NET Core API for locking and unlocking partner-managed corporate cards.

## Contract

- `POST /cards/lock`
- `POST /cards/unlock`
- Header: `X-Initiating-User: <person ID, 1-128 characters>`
- Bearer token: `CardControl.Write` role required
- JSON body:
  ```json
  {
    "encryptedPan": "<compact JWE>",
    "corporateId": "CORP-1001"
  }
  ```

Errors use RFC 9457 Problem Details and include a machine-readable `code` extension.

## Run locally

Requires the .NET 10 SDK.

```powershell
# From the Starter directory
dotnet run tools/jwe-tool.cs -- keygen

dotnet run --project mock-identity-provider --urls http://localhost:5090
dotnet run --project tokenisation-stub --urls http://localhost:5070
dotnet run --project card-platform-stub --urls http://localhost:5080
dotnet run --project card-control-api --urls http://localhost:5060
```

Get a token and JWE:

```powershell
$TOKEN = (Invoke-RestMethod -Method Post -Uri http://localhost:5090/oauth2/token -Body @{
  grant_type='client_credentials'
  client_id='partner-app'
  client_secret='dev-only-partner-app-secret'
  scope='api://card-control/.default'
}).access_token

$PAN_JWE = dotnet run tools/jwe-tool.cs -- encrypt --key .dev-keys/bank-dev-1.public.pem 4111111111111111

$body = @{ encryptedPan=$PAN_JWE; corporateId="CORP-1001" } | ConvertTo-Json
Invoke-RestMethod -Method Post -Uri http://localhost:5060/cards/lock `
  -Headers @{ Authorization="Bearer $TOKEN"; "X-Initiating-User"="jane.smith@acme.example" } `
  -ContentType "application/json" -Body $body
```

## Assumptions

- The partner API contract uses a POST body for JWE and corporate ID, with action in the route.
- Channel passed to the card platform is `partner-api`; it cannot contain PAN or sensitive data.
- The configured entitlement list is the source of truth. Corporate ID and card corporate ID must both match.
- Development uses plain HTTP for local stubs and HTTPS metadata validation is disabled only by configuration.

## Security and logging

JWT signature, issuer, audience, lifetime, algorithm, and `CardControl.Write` role are validated. JWE must use
`RSA-OAEP-256`, `A256GCM`, and key ID `bank-dev-1`. The PAN exists only in memory and is not logged or returned.
Downstream Problem Details are mapped to API Problem Details with only their machine-readable code and safe detail.

## Tests

```powershell
dotnet test card-control-api.Tests
```

## Shortcuts and future work

No resilience policy, distributed caching, persistent audit, secret vault integration, or production TLS termination
is implemented; the exercise stubs are in-memory. Future work should add retry/circuit-breaker policies, key rotation
support, OpenTelemetry, key storage in Azure Key Vault, mTLS/downstream identities, per-partner entitlement
configuration, idempotency keys, and integration tests for every card-platform outcome.

Time spent: approximately 45 minutes for implementation, tests, and live verification.

AI usage: GitHub Copilot CLI assisted with scaffolding, implementation, and tests.
