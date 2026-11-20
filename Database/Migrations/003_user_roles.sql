-- Add explicit account roles without changing existing accounts.
-- Run this against the same database configured in DoughTrack/appsettings.json.
-- Existing accounts are assigned Admin by default, preserving current access.

USE doughtrack_db;

SET @role_column_exists = (
  SELECT COUNT(*) FROM information_schema.columns
  WHERE table_schema = DATABASE()
    AND table_name = 'users'
    AND column_name = 'role'
);
SET @role_sql = IF(
  @role_column_exists = 0,
  'ALTER TABLE users ADD COLUMN role ENUM(''Admin'',''Cashier'') NOT NULL DEFAULT ''Admin'' AFTER full_name',
  'SELECT ''users.role already exists'' AS migration_status'
);
PREPARE role_stmt FROM @role_sql;
EXECUTE role_stmt;
DEALLOCATE PREPARE role_stmt;
