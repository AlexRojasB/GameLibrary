-- REVIEW ONLY: one missing privilege for unlink on the migrated schema.
-- Never an activation grant. Execute only after exact-target approval.
BEGIN;
SET LOCAL lock_timeout='5s';
SET LOCAL statement_timeout='10s';
SET LOCAL transaction_timeout='15s';
DO $guard$
BEGIN
  IF current_database()<>'neondb' OR current_user<>'neondb_owner' OR pg_is_in_recovery() THEN
    RAISE EXCEPTION 'Unexpected primary database or role';
  END IF;
  IF NOT EXISTS(SELECT 1 FROM public."__EFMigrationsHistory"
      WHERE "MigrationId"='20261124041656_AddSteamSecureLinkTransactions') THEN
    RAISE EXCEPTION 'Required reviewed EF migration is missing';
  END IF;
END $guard$;
GRANT UPDATE(cancelled_at) ON public.steam_link_requests TO game_library_qa_runtime;
COMMIT;
