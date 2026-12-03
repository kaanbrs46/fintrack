# FinTrack

A full-stack personal finance dashboard for tracking income, expenses, categories and monthly budgets. ASP.NET Core minimal API, PostgreSQL and React. All monetary calculations use integer minor units (kuruş), avoiding binary floating-point accumulation.

## Run locally with Docker Compose

Requires Docker with Compose. Copy `.env.example` to `.env` and choose a local alphanumeric database password. Then run:

```bash
docker compose up --build
```

Open http://127.0.0.1:8080. Register a demo account with a password of at least ten characters; add income and expenses, edit or delete entries, set a budget and change the reporting month. PostgreSQL data persists in a named volume. The application is bound to localhost.

## Architecture

React/Vite → REST API → Npgsql → PostgreSQL. User records contain ASP.NET Core password hashes. Login returns an opaque random bearer token; the database stores only its SHA-256 hash and an eight-hour expiry. The frontend retains the token in memory (refresh requires login). Each entry or budget query is scoped to the authenticated user.

| Method | Endpoint | Purpose |
|---|---|---|
| POST | `/api/auth/register`, `/api/auth/login`, `/api/auth/logout` | Authentication |
| GET | `/api/entries?month=2026-12` | List monthly entries |
| POST | `/api/entries` | Create entry |
| PUT / DELETE | `/api/entries/{id}` | Update / remove entry |
| GET / PUT | `/api/budget` | Read / set monthly budget |

## Development and tests

Run the database, set `ConnectionStrings__Database` to its connection string, then run `dotnet run --project backend --urls http://localhost:5080`. For native development, expose PostgreSQL on a local port using a Compose override or use a local PostgreSQL installation. In `frontend/`, run `npm ci`, `npm run dev`, `npm test`, and `npm run build`.

Frontend unit tests cover exact currency parsing, invalid amounts and category aggregation. CI is configured to compile the .NET backend, run the Node tests and build the React frontend. A backend integration test suite against PostgreSQL is the next milestone.

## Limitations

Local educational demo, not an internet-ready financial product. No email verification, password reset, rate limiting, MFA, migrations, HTTPS termination or bank integration. The initial SQL schema is created on startup. Currency is TRY only. GitHub Actions builds the backend and frontend and runs a Docker Compose integration check covering registration, transactions, budgets and account isolation.
