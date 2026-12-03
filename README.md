# SmartSchool API

Backend for the SmartSchool application. It currently provides the authentication foundation:
JWT login, refresh-token rotation, and password changes on top of PostgreSQL.

## Stack

| Concern | Choice |
| --- | --- |
| Runtime | .NET 10 |
| Web | ASP.NET Core controllers |
| Data | EF Core 10 + Npgsql (PostgreSQL) |
| Auth | JWT bearer access tokens + opaque refresh tokens |
| API exploration | Microsoft.AspNetCore.OpenApi + Scalar (Development only) |
| Tests | NUnit 4 + EF Core InMemory |

## Repository layout

```
backend/SmartSchool/
├── SmartSchool.API/
│   ├── Configurations/   # EF Core entity configurations
│   ├── Contracts/        # Request/response DTOs
│   ├── Controllers/      # HTTP endpoints
│   ├── Data/             # ApplicationDbContext
│   ├── Migrations/       # EF Core migrations
│   ├── Models/           # Persistence entities
│   ├── Options/          # Strongly typed configuration (JwtSettings)
│   └── Services/         # AuthService, TokenService
├── SmartSchool.Tests/    # NUnit tests
└── SmartSchool.slnx
```

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- PostgreSQL (local instance or container)
- `dotnet-ef` CLI tool if you apply migrations from the command line:
  `dotnet tool install --global dotnet-ef`

## Configuration

`appsettings.json` intentionally contains no secrets: the connection string and signing key are
empty. Both must be configured; the API refuses to start when `Jwt:SigningKey` is missing or shorter
than 32 bytes, and database-backed endpoints fail until a valid connection string is supplied. The
API project has a `UserSecretsId`, so user secrets are the simplest way to configure a development
machine:

```powershell
cd backend/SmartSchool

dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Host=localhost;Database=smartschool;Username=postgres;Password=your-password" --project SmartSchool.API
dotnet user-secrets set "Jwt:SigningKey" "<at-least-32-bytes-of-random-text>" --project SmartSchool.API
```

| Key | Required | Default | Notes |
| --- | --- | --- | --- |
| `ConnectionStrings:DefaultConnection` | Yes | – | Npgsql connection string |
| `Jwt:SigningKey` | Yes | – | HMAC-SHA256 key, at least 32 bytes |
| `Jwt:Issuer` | No | `SmartSchool.API` | Written to and required from access tokens |
| `Jwt:Audience` | No | `SmartSchool.Client` | Written to and required from access tokens |
| `Jwt:AccessTokenExpiryMinutes` | No | `15` | Access token lifetime |
| `Jwt:RefreshTokenExpiryDays` | No | `30` | Refresh token lifetime |
| `Seed:PlatformAdmin:Email` | For `--seed` | – | Email of the platform admin created by the seeder |
| `Seed:PlatformAdmin:Password` | For `--seed` | – | Initial password (min. 12 chars); never overwrites an existing account |

For CI or containers, use environment variables with a double underscore, for example
`ConnectionStrings__DefaultConnection` and `Jwt__SigningKey`.

## Running the API

```powershell
cd backend/SmartSchool

# Create/update the database schema
dotnet ef database update --project SmartSchool.API

# Seed roles and the platform admin (idempotent; exits without starting the server)
dotnet run --project SmartSchool.API -- --seed

# Start the API (http profile, http://localhost:5220)
dotnet run --project SmartSchool.API
```

`dotnet ef` boots the application's `Program.cs` (there is no design-time factory), so the JWT
settings must be configured before running migration commands as well.

In Development the OpenAPI document is served at `/openapi/v1.json` and the Scalar UI at
`/scalar/v1`.

## Endpoints

| Method | Route | Auth | Request | Success | Failures |
| --- | --- | --- | --- | --- | --- |
| GET | `/api/auth/me` | Bearer | – | `200` `CurrentUserResponse` | `401` invalid access token |
| GET | `/api/institutions/me` | Bearer | – | `200` `MyInstitutionsResponse` | `401` invalid access token |
| GET | `/api/users/{userId}/institutions/roles` | Bearer | – | `200` `UserInstitutionRoleResponse[]` | `401` invalid access token, `403` forbidden |
| GET | `/api/users/{userId}/info` | Bearer | – | `200` `UserInfoResponse` | `401` invalid access token, `404` not found or out of scope |
| POST | `/api/auth/login` | Anonymous | `LoginRequest` | `200` `LoginResponse` | `400` validation, `401` invalid credentials, `403` pending activation |
| POST | `/api/auth/refresh` | Anonymous | `RefreshTokenRequest` | `200` `RefreshTokenResponse` | `400` validation, `401` invalid/expired/reused token |
| POST | `/api/auth/logout` | Anonymous | `LogoutRequest` | `204` | `400` validation |
| POST | `/api/auth/magic-link/consume` | Anonymous | `ConsumeMagicLinkRequest` | `204` | `400` invalid/expired token or validation |
| POST | `/api/auth/forgot-password` | Anonymous | `ForgotPasswordRequest` | `204` | `400` validation |
| POST | `/api/auth/reset-password` | Anonymous | `ResetPasswordRequest` | `204` | `400` invalid/expired token or validation |
| POST | `/api/auth/change-password` | Bearer | `ChangePasswordRequest` | `204` | `400` validation, `401` wrong current password or invalid access token, `422` new password matches current |

Error responses use RFC 7807 `ProblemDetails` across both validation failures and service-level or
unhandled errors.

Login failures deliberately return the same message for an unknown email and a wrong password to
avoid disclosing which accounts exist.

## Authentication model

- **Access token**: signed JWT, 15 minutes by default. Carries identity and revocation state only:
  `sub` (user id), `jti`, `iat`, `exp`, and `stamp` (the user's security stamp). `OnTokenValidated`
  checks `stamp` and `IsActivated` against the database on each authenticated request so rotating
  the stamp invalidates issued access tokens immediately. Authorization roles are resolved
  server-side per request and are never embedded in token claims.
- **Refresh token**: random 512-bit value, 30 days by default. Only its SHA-256 hex digest is
  persisted; the raw value is returned to the client once.
- **Rotation**: refreshing revokes the presented token, stores the replacement within the same
  `FamilyId`, and links the two through `ReplacedByTokenId`. Replaying an already-rotated token
  revokes every active token in that `FamilyId` and returns `401`. Concurrent refresh races are
  guarded by PostgreSQL's `xmin` row-version concurrency token.
- **Logout**: anonymous and idempotent (`204`); revokes all active refresh tokens sharing the
  presented token's `FamilyId` without affecting other login sessions or rotating `SecurityStamp`.
- **Activation & recovery**: single-use `MAGIC_LINK` (24h) and `PASSWORD_RESET` (1h) tokens are
  stored as SHA-256 hashes in `VerificationTokens`. Consuming a token sets the password, rotates
  `SecurityStamp`, and revokes active refresh tokens and other open tokens.
- **Password change**: re-hashes the password, rotates `SecurityStamp` (immediately invalidating
  issued access tokens), and revokes every non-revoked refresh token for that user.
- **Emails**: `Users.Email` uses PostgreSQL `citext` with a unique index, and login trims
  surrounding whitespace.

## Tests

```powershell
cd backend/SmartSchool
dotnet test
```

The suite runs entirely in memory; no database, Docker, or network access is required. It covers:

- `AuthService`: login outcomes, email matching, activation checks, refresh-token rotation/revocation,
  password changes, and security-stamp rotation.
- `TokenService`: JWT claims/expiry/signature, refresh-token generation, SHA-256 hashing.
- Auth request validation: required fields, email format, and the 12-character password minimum.

Notes:

- The validation tests validate the record constructor parameters the same way MVC does. Record
  models must keep their validation attributes on the parameters (`[param: ...]`); moving them to
  properties (`[property: ...]`) makes MVC throw at request time.
- EF InMemory does not exercise PostgreSQL-specific SQL, indexes, or `citext`, so an integration
  test against a real PostgreSQL instance is still worth adding.

## Migrations

```powershell
cd backend/SmartSchool

dotnet ef migrations add AddStudentTable --project SmartSchool.API
dotnet ef database update --project SmartSchool.API
```

## Known limitations / next steps

- No background job removes expired or revoked refresh tokens.
- `LoggingAuthEmailSender` logs magic-link and password-reset tokens in Development rather than
  sending emails; SMTP/outbox delivery is deferred to Phase 6.
- No role or institution management endpoints yet.
