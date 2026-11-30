START TRANSACTION;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261124041656_AddSteamSecureLinkTransactions') THEN
    ALTER TABLE steam_link_requests ADD assertion_accepted_at timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261124041656_AddSteamSecureLinkTransactions') THEN
    ALTER TABLE steam_link_requests ADD browser_binding_hash bytea;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261124041656_AddSteamSecureLinkTransactions') THEN
    ALTER TABLE steam_link_requests ADD cancelled_at timestamp with time zone;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261124041656_AddSteamSecureLinkTransactions') THEN
    ALTER TABLE steam_link_requests ADD initiating_user_id text;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261124041656_AddSteamSecureLinkTransactions') THEN
    ALTER TABLE steam_link_requests ADD linked_account_id uuid;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261124041656_AddSteamSecureLinkTransactions') THEN
    ALTER TABLE steam_link_requests ADD protocol_version smallint NOT NULL DEFAULT 1;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261124041656_AddSteamSecureLinkTransactions') THEN
    ALTER TABLE steam_link_requests ADD verified_steam_id64 text;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261124041656_AddSteamSecureLinkTransactions') THEN
    CREATE INDEX ix_steam_link_requests_expires_at ON steam_link_requests (expires_at);
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261124041656_AddSteamSecureLinkTransactions') THEN
    CREATE UNIQUE INDEX ix_steam_link_requests_v2_live_library ON steam_link_requests (library_id) WHERE protocol_version = 2 AND cancelled_at IS NULL AND consumed_at IS NULL;
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261124041656_AddSteamSecureLinkTransactions') THEN
    ALTER TABLE steam_link_requests ADD CONSTRAINT ck_steam_link_requests_v2_binding CHECK (protocol_version = 1 OR (
        initiating_user_id IS NOT NULL AND char_length(btrim(initiating_user_id)) > 0
        AND browser_binding_hash IS NOT NULL AND octet_length(browser_binding_hash) = 32
        AND state_hash ~ '^[0-9a-f]{64}$'));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261124041656_AddSteamSecureLinkTransactions') THEN
    ALTER TABLE steam_link_requests ADD CONSTRAINT ck_steam_link_requests_v2_dates CHECK (protocol_version = 1 OR (
        (cancelled_at IS NULL OR (consumed_at IS NULL AND cancelled_at >= created_at))
        AND (assertion_accepted_at IS NULL OR
             (assertion_accepted_at >= created_at AND assertion_accepted_at < expires_at))
        AND (consumed_at IS NULL OR
             (consumed_at >= assertion_accepted_at AND consumed_at < expires_at))));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261124041656_AddSteamSecureLinkTransactions') THEN
    ALTER TABLE steam_link_requests ADD CONSTRAINT ck_steam_link_requests_v2_identity CHECK (protocol_version = 1 OR (
        (verified_steam_id64 IS NULL AND assertion_accepted_at IS NULL) OR
        (verified_steam_id64 IS NOT NULL AND assertion_accepted_at IS NOT NULL AND
         CASE WHEN verified_steam_id64 ~ '^[1-9][0-9]{0,19}$'
              THEN verified_steam_id64::numeric BETWEEN 1 AND 18446744073709551615
              ELSE FALSE END)));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261124041656_AddSteamSecureLinkTransactions') THEN
    ALTER TABLE steam_link_requests ADD CONSTRAINT ck_steam_link_requests_v2_phase CHECK (protocol_version = 1 OR (
        (consumed_at IS NULL AND linked_account_id IS NULL) OR
        (consumed_at IS NOT NULL AND linked_account_id IS NOT NULL
         AND verified_steam_id64 IS NOT NULL AND assertion_accepted_at IS NOT NULL)));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261124041656_AddSteamSecureLinkTransactions') THEN
    ALTER TABLE steam_link_requests ADD CONSTRAINT ck_steam_link_requests_version CHECK (protocol_version IN (1, 2));
    END IF;
END $EF$;

DO $EF$
BEGIN
    IF NOT EXISTS(SELECT 1 FROM "__EFMigrationsHistory" WHERE "MigrationId" = '20261124041656_AddSteamSecureLinkTransactions') THEN
    INSERT INTO "__EFMigrationsHistory" ("MigrationId", "ProductVersion")
    VALUES ('20261124041656_AddSteamSecureLinkTransactions', '10.0.11');
    END IF;
END $EF$;
COMMIT;

