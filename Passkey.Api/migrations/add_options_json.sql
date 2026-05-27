-- Run this against passkey_db to add the options_json column
-- Required by Fido2 v4: the full options object must be stored and restored
-- (v4 MakeNewCredentialAsync/MakeAssertionAsync no longer accept partial options)

ALTER TABLE auth_challenges
    ADD COLUMN IF NOT EXISTS options_json TEXT;