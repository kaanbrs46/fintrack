# FinTrack

FinTrack is a local personal finance app for recording income and expenses and tracking monthly spending. It uses Turkish lira (TRY).

## What you can do

- Add, edit, and delete income and expense entries.
- See total income, expenses, and balance for a selected month.
- Set a monthly spending limit and track your remaining budget and expenses by category.

## How it works

A React interface talks to an ASP.NET Core API backed by PostgreSQL. Amounts are stored as integer kuruş, the smallest unit of TRY. Each account has its own entries and budgets. The app runs locally with Docker Compose.

See the [README](README.md) for setup and testing instructions.
