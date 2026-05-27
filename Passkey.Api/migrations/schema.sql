-- ============================================================
--  Passkey Login — PostgreSQL Schema
--  Run this against your existing passkey_db database
--  psql -U postgres -d passkey_db -f schema.sql
-- ============================================================
 
-- Enable UUID generation (built-in since PostgreSQL 13)
CREATE EXTENSION IF NOT EXISTS "pgcrypto";
 
-- ── 1. USERS ─────────────────────────────────────────────────────────────────
-- One row per registered user
CREATE TABLE IF NOT EXISTS users (
    id          UUID        PRIMARY KEY DEFAULT gen_random_uuid(),
    username    VARCHAR(100) NOT NULL,
    email       VARCHAR(320) NOT NULL,
    created_at  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
 
    CONSTRAINT uq_users_username UNIQUE (username),
    CONSTRAINT uq_users_email    UNIQUE (email)
);


-- ── 2. PASSKEY CREDENTIALS ────────────────────────────────────────────────────
-- One row per registered device (phone, laptop, security key, etc.)
-- A single user can have many credentials
CREATE TABLE IF NOT EXISTS passkey_credentials (
    id            UUID        PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id       UUID        NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    credential_id BYTEA       NOT NULL,     -- unique ID the device uses to identify itself
    public_key    BYTEA       NOT NULL,     -- COSE-encoded public key stored here, never the private key
    sign_count    BIGINT      NOT NULL DEFAULT 0, -- increments on every login (replay attack protection)
    aa_guid       VARCHAR(36) NOT NULL DEFAULT '', -- authenticator model identifier
    device_label  VARCHAR(100),            -- optional friendly name e.g. "iPhone 15"
    created_at    TIMESTAMPTZ NOT NULL DEFAULT NOW(),
    last_used_at  TIMESTAMPTZ,
 
    CONSTRAINT uq_passkey_credentials_credential_id UNIQUE (credential_id)
);
CREATE INDEX IF NOT EXISTS idx_passkey_credentials_user_id
    ON passkey_credentials(user_id);
 
-- ── 3. AUTH CHALLENGES ────────────────────────────────────────────────────────
-- Short-lived random challenges issued by the server during WebAuthn ceremonies.
-- Stored in DB so the API stays stateless (works across multiple servers).
-- Rows expire after 5 minutes and are purged by a background job.
CREATE TABLE IF NOT EXISTS auth_challenges (
    id          UUID        PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id     UUID        REFERENCES users(id) ON DELETE CASCADE, -- NULL for discoverable logins
    challenge   BYTEA       NOT NULL,   -- random bytes the device must sign
    options_json TEXT,                  -- full serialized CredentialCreateOptions or AssertionOptions JSON
    type        VARCHAR(20) NOT NULL,   -- 'Registration' or 'Authentication'
    expires_at  TIMESTAMPTZ NOT NULL,   -- NOW() + 5 minutes
    used        BOOLEAN     NOT NULL DEFAULT false, -- true after first use (prevents replay)
 
    CONSTRAINT chk_auth_challenges_type CHECK (type IN ('Registration', 'Authentication'))
);
 
-- Index used by the background purge job: DELETE WHERE expires_at < NOW()
CREATE INDEX IF NOT EXISTS idx_auth_challenges_expires_at
    ON auth_challenges(expires_at);
 
-- ── 4. REFRESH TOKENS (optional but recommended) ─────────────────────────────
-- Stores long-lived refresh tokens so users stay logged in without re-authenticating.
-- Access tokens (JWT) are short-lived (15 min); refresh tokens are 30 days.
CREATE TABLE IF NOT EXISTS refresh_tokens (
    id          UUID        PRIMARY KEY DEFAULT gen_random_uuid(),
    user_id     UUID        NOT NULL REFERENCES users(id) ON DELETE CASCADE,
    token       VARCHAR(256) NOT NULL,  -- random base64 string
    expires_at  TIMESTAMPTZ NOT NULL,
    revoked     BOOLEAN     NOT NULL DEFAULT false,
    created_at  TIMESTAMPTZ NOT NULL DEFAULT NOW(),
 
    CONSTRAINT uq_refresh_tokens_token UNIQUE (token)
);
 
CREATE INDEX IF NOT EXISTS idx_refresh_tokens_user_id
    ON refresh_tokens(user_id);
 
-- ============================================================
--  Verify: list all created tables
-- ============================================================
SELECT table_name
FROM information_schema.tables
WHERE table_schema = 'public'
ORDER BY table_name;