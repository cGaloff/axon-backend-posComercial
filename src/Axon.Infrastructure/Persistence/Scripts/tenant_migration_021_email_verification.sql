-- Migración 021: verificación de email para usuarios internos.
--
-- Agrega columna is_email_verified a users (default true para retrocompatibilidad
-- con usuarios existentes) y tabla email_verification_codes para el flujo de
-- verificación por código de 6 dígitos.
--
-- Es IDEMPOTENTE: columnas con IF NOT EXISTS, tablas con IF NOT EXISTS.

-- 1. Columna nueva en users.
ALTER TABLE {SCHEMA_NAME}.users
    ADD COLUMN IF NOT EXISTS is_email_verified BOOLEAN NOT NULL DEFAULT true;

-- 2. Tabla de códigos de verificación.
CREATE TABLE IF NOT EXISTS {SCHEMA_NAME}.email_verification_codes (
    id UUID PRIMARY KEY,
    user_id UUID NOT NULL REFERENCES {SCHEMA_NAME}.users(id) ON DELETE CASCADE,
    code_hash VARCHAR(64) NOT NULL,
    purpose VARCHAR(50) NOT NULL,
    failed_attempts INT NOT NULL DEFAULT 0,
    expires_at TIMESTAMPTZ NOT NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT now(),
    consumed_at TIMESTAMPTZ
);
CREATE INDEX IF NOT EXISTS idx_email_verification_codes_user_purpose
    ON {SCHEMA_NAME}.email_verification_codes (user_id, purpose);
