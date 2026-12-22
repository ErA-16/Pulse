<div align="center">

<img src="web/public/images/pulse-mark.svg" width="72" alt="Pulse mark" />

# Pulse

**Samples in motion. Decisions in confidence.**

A hospital-first dispatch system for time-critical blood and lab samples in Lagos.

**Live web app:** https://pulse-web-eza.pages.dev/
**Live API:** https://pulse-api-pmwe.onrender.com

[![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![React 19](https://img.shields.io/badge/React-19-61DAFB?style=for-the-badge&logo=react&logoColor=0B0B0B)](https://react.dev/)
[![PostgreSQL](https://img.shields.io/badge/PostgreSQL-Neon-4169E1?style=for-the-badge&logo=postgresql&logoColor=white)](https://neon.tech/)
[![Auth0](https://img.shields.io/badge/Auth0-EB5424?style=for-the-badge&logo=auth0&logoColor=white)](https://auth0.com/)
![Status](https://img.shields.io/badge/status-live-2E7D5B?style=for-the-badge)

<img src="web/public/images/handover-moment.jpg" width="100%" alt="A sealed sample box being handed over" />

</div>

---

## 🩺 Why Pulse

A medical sample is not a parcel. It has a deadline, a temperature range, and a chain of custody. If the record is incomplete, the delivery is not really finished.

Pulse is built around that idea. A hospital creates an order, a rider accepts it, the sample moves, its temperature is recorded, and the receiving site makes a decision. The design assumes Lagos traffic, weak networks, late readings, and retries that arrive twice.

I did not want to build another CRUD app with a map on top. I wanted the parts that are hard to fake: one winner per offer, retries that do not duplicate an order, tenant isolation, and an audit trail that cannot be quietly edited.

## ✨ What it does

**1. Order with a deadline**  
A hospital saves its site, chooses a pickup and drop-off, picks a priority, and sees the price and deadline before the order exists. Order creation requires an idempotency key, so a retry does not create a second order.

**2. Dispatch without a race**  
A background worker offers pending orders to available riders. An order has one open offer at a time, an offer expires, and the order moves on. Database constraints protect the rules that two requests could otherwise break at the same time.

**3. A handover you can prove**  
Riders move the order through pickup, transit, delivery, failure, or the cancellation return. The hospital sees the latest rider position, temperature readings, notifications, and a final record. Flagged samples are accepted or rejected by the receiving site, never by the system alone.

**4. Sign in without exposing tokens**  
Auth0 checks the password. The browser receives an HttpOnly session cookie, not an access token. Unsafe requests also need a matching CSRF cookie and header.

## 🧭 How I built it

I started with the backend because that was the part I could not fake.

Authentication, tenant isolation, the order state machine, dispatch, retries, and audit all came before the screens. I built the API in vertical slices, and each slice ended with a proof: two riders accepting at once, the same request arriving twice, a rider jumping an illegal status, or Auth0 being unavailable during signup.

The frontend came last. By then the API could already survive a bad day. The hospital app is the visible part, but the interesting work is underneath: conditional updates, unique constraints, transactional outbox rows, append-only audit, and rate limits.

That is the journey this project records. Not a pitch deck. A series of decisions about what happens when two things are true at once, or when a process stops halfway.

## 🧱 What is real today

| Part | Status |
| --- | --- |
| Hospital web app | ✅ Working |
| API, Auth0 identity, cookie sessions, tenant isolation | ✅ Working |
| Hospital site, quote, order, cancel | ✅ Working |
| Dispatch and rider simulation | ✅ Working, with demo fault scenarios (late, offline, and out-of-range temperature) |
| Versioned delivery pricing | ✅ Stored in the database and seeded by migration |
| Map, tracking, temperature decisions | ✅ Working |
| In-app notifications and optional email | ✅ Working |
| Admin API and append-only audit | ✅ Working; no admin UI yet |
| Rider app | ⛔ Not built; the rider side is simulated |
| Testing | ✅ Unit tests, build, lint, and typecheck pass; integration and E2E still need a post-auth run |
| Production deployment | ✅ Live at https://pulse-web-eza.pages.dev/ with API at https://pulse-api-pmwe.onrender.com |

## ✅ Verification

| Check | How to run | What it covers |
| --- | --- | --- |
| Backend tests | `dotnet test Pulse.Tests/Pulse.Tests.csproj` | 300+ xUnit tests: 216 integration tests plus unit tests. Integration suites cover auth sessions and CSRF, the authorization matrix, idempotent orders, single-winner dispatch, notifications, admin audit and startup safety |
| Web checks | `npm --prefix web run typecheck`, `npm --prefix web run lint`, `npm --prefix web run build` | TypeScript typecheck, lint and production build |
| Browser flows | `npx playwright test` in `web/` | Specs in [`web/e2e`](web/e2e) for hospital, rider, dispatch, notification and admin journeys |

Integration tests run against a real PostgreSQL database ([`DatabaseFixture.cs`](Pulse.Tests/Support/DatabaseFixture.cs)) with fake Auth0 and Resend handlers. Unit tests, build, lint and typecheck pass; the integration and E2E suites still need a post-auth run (see the status table above).

## 🗺️ Under the hood

```mermaid
flowchart LR
    Web["Hospital web<br/>React"] -->|"HttpOnly cookie + CSRF"| API["Pulse API<br/>ASP.NET Core"]
    API --> DB[("PostgreSQL<br/>Neon")]
    API --> A0["Auth0"]
    API --> ORS["OpenRouteService"]
    API -. optional .-> Mail["Resend"]
    API --> Workers["Background workers<br/>Dispatch · notifications · demo"]
    Workers --> DB
    Rider["Rider app<br/>next"] -.-> API
```

PostgreSQL is the source of truth. Auth0 owns identity. The browser keeps only an HttpOnly session cookie, and PostgreSQL stores a hash of the session key. A state change and its outbox event are saved in one transaction. Background workers read the outbox: one creates notifications, and the others advance dispatch and the demo. The workers currently run inside the API process.

## 🛠️ Built with

| Layer | Tools |
| --- | --- |
| API | .NET 10, ASP.NET Core, EF Core |
| Data | PostgreSQL, Neon |
| Identity | Auth0, HttpOnly cookie sessions, CSRF protection |
| Web | React 19, TypeScript, Vite, Tailwind CSS, MapLibre GL |
| Tests | xUnit, Playwright |
| Edge | Cloudflare Workers, Wrangler |

## 🧠 What this project taught me

- **The database is the last line of defence.** Application checks are not enough when two requests arrive together.
- **Idempotency is a product feature.** A retry should return the same answer, not create a second order.
- **Two users can always do the same thing at the same moment.** The design has to say who wins and how the loser is told.
- **The failure path is where the real design lives.** A crash, timeout, or duplicate message teaches you more than the happy path.
- **An authentication provider is better than building my own.** I used Auth0 instead of writing password handling. Auth0 owns identity, and Pulse owns roles, hospital access, and rules. The browser never sees the access token; it gets an HttpOnly session cookie, and the database stores only a hash of the session key.
- **Not everything should be cached.** Live order state, the winner of an offer, and the result of a retry must come from the source of truth. Stale data can make a wrong answer look safe.
- **Error responses need a shape.** A consistent response with the right status code and a safe message makes the app easier to trust. Real details belong in logs, not on the screen.
- **Background work is a flow, not one job.** Workers, the transactional outbox, retries, and late events taught me how work can move without losing the order record.

## 🚀 Run it locally

<details>
<summary>Local setup</summary>

Pulse is not a one-command demo. You need the API, PostgreSQL, Auth0, and the web app running together.

### Prerequisites

- .NET 10 SDK
- Node.js 24
- PostgreSQL (Neon or a local server)
- Auth0 tenant with an API audience and two applications

Create an Auth0 API with the identifier `https://pulse-api`. Create a login application with the `Password` grant enabled, and a machine-to-machine application allowed to call the Auth0 Management API with `read:users`, `create:users`, `update:users`, `delete:users`, and `create:user_tickets`. Pulse stores no passwords; Auth0 owns identity.

Add an Auth0 Action that writes these claims into the access token:

- `https://pulse.app/pulse_user_id`
- `https://pulse.app/hospital_id`
- `https://pulse.app/user_name`
- `https://pulse.app/roles` with values such as `hospital`, `rider`, or `admin`

### API

```bash
dotnet user-secrets --project Pulse set "ConnectionStrings:DefaultConnection" "<your-postgres-connection>"
dotnet user-secrets --project Pulse set "Auth0:Authority" "https://<your-tenant>.auth0.com/"
dotnet user-secrets --project Pulse set "Auth0:Audience" "https://pulse-api"
dotnet user-secrets --project Pulse set "Auth0:ClientId" "<your-login-client-id>"
dotnet user-secrets --project Pulse set "Auth0:ClientSecret" "<your-login-client-secret>"
dotnet user-secrets --project Pulse set "Auth0:ManagementClientId" "<your-management-client-id>"
dotnet user-secrets --project Pulse set "Auth0:ManagementClientSecret" "<your-management-client-secret>"
dotnet user-secrets --project Pulse set "Demo:RiderPassword" "<strong-demo-rider-password>"
dotnet ef database update --project Pulse
dotnet run --project Pulse
```

`Demo:RiderPassword` is optional for normal use but is needed when the demo seeder creates rider accounts in Auth0. Use 15–72 characters and avoid 3 or more repeated or sequential characters.

Delivery prices come from the active `pricing_rules` row in the database. The migration seeds the first rule (NGN 2000 base, NGN 250/km, Stat 2.0 / Urgent 1.5 / Routine 1.0, 2–8°C).

Optional email:

```bash
dotnet user-secrets --project Pulse set "Email:Enabled" "true"
dotnet user-secrets --project Pulse set "Email:Resend:ApiKey" "<your-resend-api-key>"
dotnet user-secrets --project Pulse set "Email:Resend:FromAddress" "<your-verified-from-address>"
```

### Web

```bash
cd web
npm install
npm run dev
```

The web app defaults to `http://localhost:5235` for the API. Set `VITE_API_BASE_URL` if your API runs elsewhere.

### Checks

```bash
dotnet test Pulse.Tests/Pulse.Tests.csproj
npm --prefix web run typecheck
npm --prefix web run lint
npm --prefix web run build
cd web
npx playwright test
```

The Playwright specs in `web/e2e` cover the main hospital, rider, dispatch, notification, and admin flows. They need a running API, Auth0, and the local E2E settings file. That file stays out of Git. The auth helper still needs to move from fake tokens to the cookie session flow before the full suite will pass.

</details>

## 📍 The next chapter

- Build the rider app and replace the simulation worker.
- Deploy the API and web app, with Auth0, Neon, and Cloudflare, then add the public URL here.
- Explore a payments and settlement system for orders.
- Onboard real hospitals and run the operational workflows with real data.

## ✍️ A note from me

Pulse is still growing. The backend taught me more than the screens ever could, and the parts I am proudest of are the ones nobody sees: the constraints, the retries, and the record that survives a failure.

If you are building something similar, start with the state machine and the failure paths. The UI can wait.

**— ErA-16**
