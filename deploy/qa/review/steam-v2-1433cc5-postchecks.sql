-- READ ONLY, AFTER the separately authorized migration/grant.
BEGIN ISOLATION LEVEL REPEATABLE READ READ ONLY;
SET LOCAL statement_timeout='10s';
SET LOCAL lock_timeout='3s';
SELECT column_name,data_type,is_nullable,column_default FROM information_schema.columns
WHERE table_schema='public' AND table_name='steam_link_requests' ORDER BY ordinal_position;
SELECT conname,convalidated,pg_get_constraintdef(oid) FROM pg_constraint
WHERE conrelid='public.steam_link_requests'::regclass ORDER BY conname;
SELECT c.relname,i.indisunique,i.indisvalid,i.indisready,pg_get_indexdef(i.indexrelid)
FROM pg_index i JOIN pg_class c ON c.oid=i.indexrelid
WHERE i.indrelid='public.steam_link_requests'::regclass ORDER BY c.relname;
SELECT protocol_version,count(*) AS rows,
 count(*) FILTER(WHERE initiating_user_id IS NOT NULL OR browser_binding_hash IS NOT NULL
 OR verified_steam_id64 IS NOT NULL OR assertion_accepted_at IS NOT NULL
 OR cancelled_at IS NOT NULL OR linked_account_id IS NOT NULL) AS rows_with_v2_metadata
FROM steam_link_requests GROUP BY protocol_version ORDER BY protocol_version;
SELECT count(*) AS outstanding_v2 FROM steam_link_requests
WHERE protocol_version=2 AND consumed_at IS NULL AND cancelled_at IS NULL;
SELECT column_name,has_column_privilege('game_library_qa_runtime','public.steam_link_requests',column_name,'UPDATE') AS runtime_update
FROM information_schema.columns WHERE table_schema='public' AND table_name='steam_link_requests' ORDER BY ordinal_position;
SELECT has_table_privilege('game_library_qa_runtime','public.steam_link_requests','UPDATE') AS forbidden_blanket_update,
 has_table_privilege('game_library_qa_runtime','public.steam_accounts','UPDATE') AS forbidden_identity_update,
 has_table_privilege('game_library_qa_runtime','public."__EFMigrationsHistory"','SELECT') AS forbidden_history_read,
 has_schema_privilege('game_library_qa_runtime','public','CREATE') AS forbidden_ddl;
COMMIT;
