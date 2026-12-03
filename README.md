# FinTrack

[![CI](https://github.com/kaanbrs46/fintrack/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/kaanbrs46/fintrack/actions/workflows/ci.yml)

[English introduction](INTRO.en.md) · [Türkçe tanıtım](INTRO.tr.md)

Personal finance dashboard for TRY transactions, monthly budgets, and category totals.

## Screenshots

### Dashboard

The running application with sample income, expenses, and a monthly budget.

![FinTrack dashboard showing monthly totals, a budget, and seven sample transactions](docs/dashboard.png)

### Sign-in

![FinTrack sign-in screen](docs/screenshot.png)

## Architecture

```mermaid
flowchart LR
    Browser[React dashboard] --> API[ASP.NET Core API]
    API --> Auth[Authentication and rate limiter]
    API --> Finance[Transactions and budgets]
    Auth --> DB[(PostgreSQL)]
    Finance --> DB
    Migrations[Versioned SQL migrations] --> DB
```

## Run locally

Install Docker with Compose, copy `.env.example` to `.env`, and set a local database password. Run `docker compose up --build` and open http://127.0.0.1:8080. Create a test account to add transactions and set a budget. PostgreSQL data persists in the Compose volume.

For development, start PostgreSQL, set `ConnectionStrings__Database`, and run `dotnet run --project backend --urls http://localhost:5080`. In `frontend/`, run `npm ci` and `npm run dev`.

## Design notes

Auth and finance endpoints are grouped separately. Database migrations are versioned SQL resources applied in a transaction with a PostgreSQL advisory lock. Existing tables are retained by the initial migration. Login and registration share a per-IP request limit. Passwords are hashed, sessions are scoped to the account, and money is stored as integer kuruş.

## Tests

Run `npm test` and `npm run build` in `frontend/`. With the Compose stack running, `python3 backend/smoke_test.py` exercises login, transactions, budgets, account isolation, and rate limiting. Run this against a fresh test stack because it creates test accounts and consumes the authentication request quota.

## License

[MIT](LICENSE)
