# login_passkey
Passkey Login — Passwordless Authentication - Complete Step-by-Step Guide

system using **WebAuthn / Passkeys**, built with **.NET 8**, **PostgreSQL**, and **React + TypeScript**.
 
---

Registration (enroll a new device)

## How Passkeys Work
 
### Registration (enroll a new device)
 
```
Browser                     API                        Device (Touch ID / Face ID)
  │                           │                                │
  ├─ POST /attestation/options ►                               │
  │                           │ generate random challenge      │
  │                           │ store in auth_challenges (5min TTL)
  │◄─ { challenge, rpId } ────┤                                │
  │                           │                                │
  ├─ navigator.credentials.create() ────────────────────────► │
  │                                                            │ user touches sensor
  │◄──────────────── { credentialId, publicKey } ─────────────┤
  │                           │                                │
  ├─ POST /attestation/result ►                               │
  │                           │ verify signature (Fido2 v4)    │
  │                           │ save publicKey to DB           │
  │◄─ { accessToken } ────────┤                                │
```
 
### Authentication (sign in)
 
```
Browser                     API                        Device
  │                           │                                │
  ├─ POST /assertion/options ──►                               │
  │                           │ generate challenge             │
  │                           │ look up user's credentialIds   │
  │◄─ { challenge, allowCredentials } ──────────────────────  │
  │                           │                                │
  ├─ navigator.credentials.get() ────────────────────────────►│
  │                                                            │ device signs challenge
  │◄──────────── { signature, authenticatorData } ────────────┤
  │                           │                                │
  ├─ POST /assertion/result ──►                               │
  │                           │ verify signature against stored publicKey
  │                           │ check counter > stored (replay protection)
  │◄─ { accessToken } ────────┤                                │
```
 
**Security model:** The server stores only a **public key** — never a password or biometric. The private key never leaves the device.
 
---

 
 ## Tech Stack
 
| Layer | Technology |
|---|---|
| Frontend | React 18 + TypeScript + Vite |
| Backend | .NET 8 Web API |
| WebAuthn | Fido2 v4.0.1 + Fido2.AspNet v4.0.1 |
| Database | PostgreSQL 15+ |
| ORM | EF Core 8 + Npgsql |
| Auth Tokens | JWT (access) + random refresh token |
| API Docs | Swagger / OpenAPI |
 
---
 


## Project Structure
```
Passkey.Api/
├── src/
│   ├── Domain/
│   │   └── Entities/
│   │       ├── User.cs
│   │       └── PasskeyCredential.cs   ← also contains AuthChallenge
│   ├── Application/
│   │   ├── Interfaces/
│   │   │   └── IRepositories.cs       ← all interfaces in one file
│   │   ├── DTOs/
│   │   │   └── PasskeyDtos.cs
│   │   └── Services/
│   │       └── PasskeyService.cs      ← WebAuthn ceremony orchestration
│   ├── Infrastructure/
│   │   ├── AppDbContext.cs
│   │   └── Repositories.cs            ← all repos + JwtTokenService
│   └── API/
│       └── Controllers/
│           └── PasskeyController.cs
├── Program.cs                      ← DI wiring, middleware pipeline
├── appsettings.json
└── Passkey.Api.csproj
```
 
---
## Architecture
This project follows **Clean Architecture** with **SOLID**, **KISS**, and **DRY** principles.
```
┌─────────────────────────────────────────────┐
│              React Frontend                  │
│  AuthContext → usePasskey → authService      │
│         navigator.credentials API            │
└─────────────────┬───────────────────────────┘
                  │ HTTP (JSON)
┌─────────────────▼───────────────────────────┐
│           .NET 8 Web API                     │
│                                              │
│  PasskeyController  (HTTP adapter only)      │
│         │                                    │
│  IPasskeyService / PasskeyService            │
│     Fido2 v4 ceremony orchestration          │
│         │                                    │
│  IUserRepository  ICredentialRepository      │
│  IChallengeRepository  ITokenService         │
│         │                                    │
│  EF Core + Npgsql                            │
└─────────────────┬───────────────────────────┘
                  │
┌─────────────────▼───────────────────────────┐
│              PostgreSQL                      │
│  users · passkey_credentials                 │
│  auth_challenges · refresh_tokens            │
└─────────────────────────────────────────────┘
```

 ### Design Principles Applied
 
| Principle | Where |
|---|---|
| **SRP** | Controller handles HTTP only; PasskeyService handles ceremonies only |
| **OCP** | Add authenticators by implementing `IPasskeyService`, not modifying |
| **LSP** | All repository implementations are drop-in substitutable |
| **ISP** | `IUserRepository`, `ICredentialRepository`, `IChallengeRepository` are separate |
| **DIP** | API/Application depend on interfaces; Infrastructure provides concrete classes |
| **KISS** | No CQRS, no MediatR — 4 endpoints, 1 service, done |
| **DRY** | `base64url` helpers defined once in `authService.ts`, used everywhere |                              │

## Prerequisites
 
```bash
# .NET 8 SDK
dotnet --version   # 8.x or 10.x
 
# Node 18+
node --version
 
# PostgreSQL 15+
psql --version
 
# EF Core CLI (one-time global install)
dotnet tool install --global dotnet-ef
```
 
---

## Getting Started
 
### 1. PostgreSQL — Create the database
 
```bash
psql -U postgres
```
 
```sql
CREATE DATABASE passkey_db;
CREATE USER passkey_user WITH PASSWORD 'your_password';
GRANT ALL PRIVILEGES ON DATABASE passkey_db TO passkey_user;
\q
```
### 2. Create the tables
 
```bash
psql -U postgres -d passkey_db -f schema.sql
```
 
The schema creates:
 
| Table | Purpose |
|---|---|
| `users` | Registered users (id, username, email) |
| `passkey_credentials` | Device public keys (credentialId, publicKey, signCount) |
| `auth_challenges` | Short-lived random challenges with 5-min TTL |
| `refresh_tokens` | Long-lived refresh tokens (30 days) |

### 3. Configure the backend
 
Edit `Passkey.Api/appsettings.json`:

# App: http://localhost:5173


### 4. Run the backend
 
```bash
cd Passkey.Api
dotnet run
# API: http://localhost:5029
# Swagger: http://localhost:5029/swagger
```
 
### 5. Configure the frontend
 
```bash
cd frontend
echo "VITE_API_BASE_URL=http://localhost:5029/api" > .env
```
 
### 6. Run the frontend
 
```bash
npm install
npm run dev
# App: http://localhost:5173
```

---
## API Reference
 
Base URL: `http://localhost:5029/api`
 
### Health Check
 
```
GET /health
Response: 200 { "status": "running", "time": "..." }
```

### Registration
 
**Step 1 — Get options**
```
POST /auth/attestation/options
Content-Type: application/json
 
{ "username": "alice", "email": "alice@example.com" }
 
Response 200:
{
  "challengeId": "uuid",
  "challenge": "base64url",
  "rpId": "localhost",
  "rpName": "My Passkey App",
  "userId": "base64url",
  "userName": "alice",
  "displayName": "alice@example.com",
  "requireResidentKey": true,
  "excludeCredentials": []
}
```
 
**Step 2 — Submit device response**
```
POST /auth/attestation/result
Content-Type: application/json
 
{
  "challengeId": "uuid-from-step-1",
  "rawId": "base64url",
  "clientDataJSON": "base64url",
  "attestationObject": "base64url"
}
 
Response 200:
{
  "accessToken": "jwt...",
  "refreshToken": "base64...",
  "username": "alice",
  "userId": "uuid"
}
```
Step 2 — Submit device response
POST /auth/attestation/result
Content-Type: application/json

{
  "challengeId": "uuid-from-step-1",
  "rawId": "base64url",
  "clientDataJSON": "base64url",
  "attestationObject": "base64url"
}

Response 200:
{
  "accessToken": "jwt...",
  "refreshToken": "base64...",
  "username": "alice",
  "userId": "uuid"
}
**Step 2 — Submit signed assertion**
```
POST /auth/assertion/result
Content-Type: application/json
 
{
  "challengeId": "uuid-from-step-1",
  "rawId": "base64url",
  "clientDataJSON": "base64url",
  "authenticatorData": "base64url",
  "signature": "base64url",
  "userHandle": null
}
 
Response 200:
{
  "accessToken": "jwt...",
  "refreshToken": "base64...",
  "username": "alice",
  "userId": "uuid"
}
```


## Postman Testing
 
Import `passkey.postman_collection.json`. You can fully test:
 
| Request | Testable in Postman |
|---|---|
| `GET /health` | ✅ Yes |
| `POST /auth/attestation/options` | ✅ Yes — returns challenge |
| `POST /auth/assertion/options` | ✅ Yes — returns challenge |
| `POST /auth/attestation/result` | ⚠️ Partial — needs real device data for `200`, but `400` confirms route works |
| `POST /auth/assertion/result` | ⚠️ Partial — same as above |

## Common Errors
 
| Error | Cause | Fix |
|---|---|---|
| `404 Not Found` | Wrong route — `[controller]` token used | Ensure controller has `[Route("api/auth")]` |
| `Challenge not found` | Challenge expired (> 5 min) or already used | Restart the flow |
| `NotAllowedError` (browser) | User cancelled or 60s timeout | Try again |
| `InvalidStateError` (browser) | Device already registered | Use a different device |
| CORS error | Origin not in `Fido2:Origins` or `Cors:Origins` | Add exact origin to both lists in `appsettings.json` |
| `rpId` mismatch | `Fido2:ServerDomain` doesn't match browser URL | Must be domain only — `"localhost"` not `"http://localhost:5173"` |
| `NU1102` Fido2NetLib | Wrong package name | Use `Fido2` v4 not `Fido2NetLib` |
| `options_json` is null | Column missing from DB | Run `ALTER TABLE auth_challenges ADD COLUMN options_json TEXT` |
 
---


## NuGet Packages
 
```xml
<PackageReference Include="Fido2" Version="4.0.1" />
<PackageReference Include="Fido2.AspNet" Version="4.0.1" />
<PackageReference Include="Microsoft.AspNetCore.Authentication.JwtBearer" Version="8.0.0" />
<PackageReference Include="Microsoft.EntityFrameworkCore.Design" Version="8.0.0" />
<PackageReference Include="Microsoft.IdentityModel.Tokens" Version="8.10.0" />
<PackageReference Include="Npgsql.EntityFrameworkCore.PostgreSQL" Version="8.0.4" />
<PackageReference Include="Swashbuckle.AspNetCore" Version="6.5.0" />
<PackageReference Include="System.IdentityModel.Tokens.Jwt" Version="8.10.0" />


