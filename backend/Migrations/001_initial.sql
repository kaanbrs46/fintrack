CREATE TABLE IF NOT EXISTS users (id uuid PRIMARY KEY, email text UNIQUE NOT NULL, password_hash text NOT NULL);
    CREATE TABLE IF NOT EXISTS sessions (token_hash text PRIMARY KEY, user_id uuid NOT NULL REFERENCES users(id) ON DELETE CASCADE, expires_at timestamptz NOT NULL);
    CREATE TABLE IF NOT EXISTS entries (id uuid PRIMARY KEY, user_id uuid NOT NULL REFERENCES users(id) ON DELETE CASCADE,
        kind text NOT NULL CHECK(kind IN ('income','expense')), category text NOT NULL, amount_cents bigint NOT NULL CHECK(amount_cents > 0),
        entry_date date NOT NULL, note text NOT NULL);
    CREATE INDEX IF NOT EXISTS entries_user_date ON entries(user_id, entry_date);
    CREATE TABLE IF NOT EXISTS budgets (user_id uuid NOT NULL REFERENCES users(id) ON DELETE CASCADE, month date NOT NULL,
        amount_cents bigint NOT NULL CHECK(amount_cents > 0), PRIMARY KEY(user_id,month));
