-- READ ONLY: private aggregate evidence; not a backup or global-drain proof.
BEGIN ISOLATION LEVEL REPEATABLE READ READ ONLY;
SET LOCAL statement_timeout='10s';
SET LOCAL lock_timeout='3s';
SET LOCAL TIME ZONE 'GMT';
SELECT clock_timestamp() AS observed_at, current_database(), current_user,
       pg_is_in_recovery(), current_setting('transaction_read_only');
WITH names(table_name) AS (VALUES ('libraries'),('steam_accounts'),('games'),
 ('library_entries'),('platforms'),('game_genres'),('game_platforms'),
 ('play_log_entries'),('cover_uploads'),('genres'),('steam_link_requests'),('__EFMigrationsHistory')),
rows AS (
 SELECT 'libraries' AS table_name,to_jsonb(t) AS body FROM public.libraries t
 UNION ALL SELECT 'steam_accounts',to_jsonb(t) FROM public.steam_accounts t
 UNION ALL SELECT 'games',to_jsonb(t) FROM public.games t
 UNION ALL SELECT 'library_entries',to_jsonb(t) FROM public.library_entries t
 UNION ALL SELECT 'platforms',to_jsonb(t) FROM public.platforms t
 UNION ALL SELECT 'game_genres',to_jsonb(t) FROM public.game_genres t
 UNION ALL SELECT 'game_platforms',to_jsonb(t) FROM public.game_platforms t
 UNION ALL SELECT 'play_log_entries',to_jsonb(t) FROM public.play_log_entries t
 UNION ALL SELECT 'cover_uploads',to_jsonb(t) FROM public.cover_uploads t
 UNION ALL SELECT 'genres',to_jsonb(t) FROM public.genres t
 UNION ALL SELECT 'steam_link_requests',to_jsonb(t) FROM
  (SELECT id,library_id,state_hash,created_at,expires_at,consumed_at FROM public.steam_link_requests) t
 UNION ALL SELECT '__EFMigrationsHistory',to_jsonb(t) FROM public."__EFMigrationsHistory" t)
SELECT n.table_name,count(r.body) AS row_count,
 encode(sha256(convert_to(COALESCE(string_agg(
   encode(sha256(convert_to(r.body::text,'UTF8')),'hex'),'' ORDER BY r.body::text),''),'UTF8')),'hex') AS ordered_rows_sha256
FROM names n LEFT JOIN rows r USING(table_name) GROUP BY n.table_name ORDER BY n.table_name;
SELECT "MigrationId","ProductVersion" FROM public."__EFMigrationsHistory" ORDER BY "MigrationId";
SELECT (SELECT count(*) FROM library_entries WHERE steam_app_id IS NOT NULL) AS imported_entries,
 (SELECT count(*) FROM games WHERE cover_upload_id IS NOT NULL) AS managed_cover_references,
 (SELECT count(*) FROM library_entries e LEFT JOIN libraries l ON l.id=e.library_id WHERE l.id IS NULL) AS orphan_entry_library,
 (SELECT count(*) FROM library_entries e LEFT JOIN games g ON g.id=e.game_id WHERE g.id IS NULL) AS orphan_entry_game,
 (SELECT count(*) FROM games g LEFT JOIN library_entries e ON e.game_id=g.id WHERE e.id IS NULL) AS orphan_games,
 (SELECT count(*) FROM steam_accounts a LEFT JOIN libraries l ON l.id=a.library_id WHERE l.id IS NULL) AS orphan_steam_accounts;
COMMIT;
