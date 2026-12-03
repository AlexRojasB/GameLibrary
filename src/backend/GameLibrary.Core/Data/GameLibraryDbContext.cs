using GameLibrary.Core.Games;
using GameLibrary.Core.CoverUploads;
using GameLibrary.Core.CurrentlyPlaying;
using GameLibrary.Core.Libraries;
using GameLibrary.Core.PlayLog;
using GameLibrary.Core.Platforms;
using GameLibrary.Core.RandomPicker;
using GameLibrary.Core.Steam;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace GameLibrary.Core.Data;

public class GameLibraryDbContext : DbContext
{
    private readonly DbContextOptions<GameLibraryDbContext> _options;
    public GameLibraryDbContext(DbContextOptions<GameLibraryDbContext> options)
        : base(options)
    {
        _options = options;
    }

    // A separate connection/tracker is required for bootstrap and unknown-COMMIT reconciliation.
    internal GameLibraryDbContext CreatePrimaryContext() => new(_options);

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ValidateSteamLinkTransitions();
        ValidateCoverReceipts();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ValidateSteamLinkTransitions();
        ValidateCoverReceipts();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void ValidateSteamLinkTransitions()
    {
        foreach (var entry in ChangeTracker.Entries<SteamLinkRequest>().Where(e => e.State == EntityState.Modified
                     && e.OriginalValues.GetValue<short>(nameof(SteamLinkRequest.ProtocolVersion)) == 2))
        {
            foreach (var name in new[] { nameof(SteamLinkRequest.LibraryId), nameof(SteamLinkRequest.ProtocolVersion),
                         nameof(SteamLinkRequest.InitiatingUserId), nameof(SteamLinkRequest.BrowserBindingHash),
                         nameof(SteamLinkRequest.StateHash), nameof(SteamLinkRequest.CreatedAt), nameof(SteamLinkRequest.ExpiresAt) })
            {
                var property = entry.Property(name);
                var equal = property.OriginalValue is byte[] original && property.CurrentValue is byte[] current
                    ? original.AsSpan().SequenceEqual(current) : Equals(property.OriginalValue, property.CurrentValue);
                if (!equal) throw new InvalidOperationException("Steam linking creation fields are immutable.");
            }
            foreach (var name in new[] { nameof(SteamLinkRequest.VerifiedSteamId64), nameof(SteamLinkRequest.AssertionAcceptedAt),
                         nameof(SteamLinkRequest.ConsumedAt), nameof(SteamLinkRequest.LinkedAccountId), nameof(SteamLinkRequest.CancelledAt) })
            {
                var property = entry.Property(name);
                if (property.OriginalValue is not null && !Equals(property.OriginalValue, property.CurrentValue))
                    throw new InvalidOperationException("Steam linking transitions are write-once.");
                if ((entry.OriginalValues.GetValue<DateTimeOffset?>(nameof(SteamLinkRequest.CancelledAt)) is not null
                     || entry.OriginalValues.GetValue<DateTimeOffset?>(nameof(SteamLinkRequest.ConsumedAt)) is not null)
                    && property.IsModified && !Equals(property.OriginalValue, property.CurrentValue))
                    throw new InvalidOperationException("Terminal Steam linking transactions cannot change.");
            }
        }
    }

    private void ValidateCoverReceipts()
    {
        foreach (var entry in ChangeTracker.Entries<CoverUpload>().Where(e => e.State == EntityState.Modified))
        {
            var receipt = entry.Property(u => u.ClaimedGameId);
            var retired = entry.Property(u => u.RetiredAt);
            var state = entry.Property(u => u.State);
            if (receipt.OriginalValue is not null && receipt.CurrentValue != receipt.OriginalValue
                || retired.OriginalValue is not null && retired.CurrentValue != retired.OriginalValue
                || state.OriginalValue == CoverUploadState.DeletePending && state.CurrentValue != CoverUploadState.DeletePending)
                throw new InvalidOperationException("Cover claim receipts and retirement are immutable.");
        }
    }

    public DbSet<CoverUpload> CoverUploads => Set<CoverUpload>();

    public DbSet<Library> Libraries => Set<Library>();

    public DbSet<Platform> Platforms => Set<Platform>();

    public DbSet<Game> Games => Set<Game>();

    public DbSet<LibraryEntry> LibraryEntries => Set<LibraryEntry>();

    public DbSet<CurrentlyPlayingSlot> CurrentlyPlayingSlots => Set<CurrentlyPlayingSlot>();

    public DbSet<PickerRound> PickerRounds => Set<PickerRound>();

    public DbSet<PickerHistoryRound> PickerHistoryRounds => Set<PickerHistoryRound>();

    public DbSet<PickerSuggestion> PickerSuggestions => Set<PickerSuggestion>();

    public DbSet<Genre> Genres => Set<Genre>();

    public DbSet<GameGenre> GameGenres => Set<GameGenre>();

    public DbSet<GamePlatform> GamePlatforms => Set<GamePlatform>();

    public DbSet<PlayLogEntry> PlayLogEntries => Set<PlayLogEntry>();

    public DbSet<SteamAccount> SteamAccounts => Set<SteamAccount>();

    public DbSet<SteamLinkRequest> SteamLinkRequests => Set<SteamLinkRequest>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Library>(entity =>
        {
            entity.ToTable("libraries");
            entity.HasKey(l => l.Id);

            entity.Property(l => l.Id)
                .HasColumnName("id");

            entity.Property(l => l.UserId)
                .HasColumnName("user_id")
                .HasColumnType("text")
                .IsRequired();

            entity.HasIndex(l => l.UserId)
                .IsUnique()
                .HasDatabaseName("ix_libraries_user_id");

            entity.HasMany(l => l.Platforms)
                .WithOne(p => p.Library)
                .HasForeignKey(p => p.LibraryId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasMany(l => l.LibraryEntries)
                .WithOne(le => le.Library)
                .HasForeignKey(le => le.LibraryId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(l => l.SteamAccount)
                .WithOne(a => a.Library)
                .HasForeignKey<SteamAccount>(a => a.LibraryId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(l => l.SteamLinkRequests)
                .WithOne(r => r.Library)
                .HasForeignKey(r => r.LibraryId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Platform>(entity =>
        {
            entity.ToTable("platforms");
            entity.HasKey(p => p.Id);

            entity.Property(p => p.Id)
                .HasColumnName("id");

            entity.Property(p => p.LibraryId)
                .HasColumnName("library_id");

            entity.Property(p => p.Name)
                .HasColumnName("name")
                .HasMaxLength(PlatformService.MaxNameLength)
                .IsRequired();

            entity.Property(p => p.NameNormalized)
                .HasColumnName("name_normalized")
                .HasColumnType("text")
                .IsRequired()
                .HasComputedColumnSql("lower(name)", stored: true);

            entity.HasIndex(p => new { p.LibraryId, p.NameNormalized })
                .IsUnique()
                .HasDatabaseName("ix_platforms_library_id_name_normalized");
        });

        modelBuilder.Entity<Game>(entity =>
        {
            entity.ToTable("games");
            entity.HasKey(g => g.Id);

            entity.Property(g => g.Id)
                .HasColumnName("id");

            entity.Property(g => g.GameType)
                .HasColumnName("game_type")
                .HasConversion<string>()
                .HasMaxLength(20);

            entity.Property(g => g.Name)
                .HasColumnName("name")
                .HasMaxLength(VideoGameRules.MaxNameLength)
                .IsRequired();

            entity.Property(g => g.CoverImageUrl)
                .HasColumnName("cover_image_url");

            entity.Property(g => g.CoverUploadId).HasColumnName("cover_upload_id");
            entity.HasOne<CoverUpload>().WithOne().HasForeignKey<Game>(g => g.CoverUploadId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(g => g.CoverUploadId).IsUnique().HasFilter("cover_upload_id IS NOT NULL")
                .HasDatabaseName("ix_games_cover_upload_id");

            entity.Property(g => g.IsFamilyFriendly)
                .HasColumnName("is_family_friendly")
                .HasDefaultValue(false);

            entity.Property(g => g.MinimumPlayers)
                .HasColumnName("minimum_players");

            entity.Property(g => g.MaximumPlayers)
                .HasColumnName("maximum_players");

            entity.Property(g => g.ApproximateDuration)
                .HasColumnName("approximate_duration");

            entity.Property(g => g.InteractionType)
                .HasColumnName("interaction_type")
                .HasConversion<string>()
                .HasMaxLength(20);

            entity.Property(g => g.CreatedAt)
                .HasColumnName("created_at");

            entity.ToTable(t =>
            {
                t.HasCheckConstraint("ck_games_cover_exclusive", "cover_image_url IS NULL OR cover_upload_id IS NULL");
                t.HasCheckConstraint(
                    "ck_games_game_type",
                    "game_type IN ('VideoGame', 'BoardGame')");
                t.HasCheckConstraint(
                    "ck_games_minimum_players",
                    "minimum_players IS NULL OR minimum_players >= 1");
                t.HasCheckConstraint(
                    "ck_games_maximum_players",
                    "minimum_players IS NULL OR maximum_players IS NULL OR maximum_players >= minimum_players");
                t.HasCheckConstraint(
                    "ck_games_approximate_duration",
                    "approximate_duration IS NULL OR approximate_duration > 0");
                t.HasCheckConstraint(
                    "ck_games_interaction_type",
                    "interaction_type IS NULL OR interaction_type IN ('Cooperative', 'Competitive')");
                t.HasCheckConstraint(
                    "ck_games_board_players_required",
                    "game_type = 'VideoGame' OR (minimum_players IS NOT NULL AND maximum_players IS NOT NULL)");
                t.HasCheckConstraint(
                    "ck_games_board_columns_video_null",
                    "game_type = 'BoardGame' OR (approximate_duration IS NULL AND interaction_type IS NULL)");
                t.HasCheckConstraint(
                    "ck_games_video_players_both_or_neither",
                    "game_type = 'BoardGame' OR ((minimum_players IS NULL AND maximum_players IS NULL) OR (minimum_players IS NOT NULL AND maximum_players IS NOT NULL))");
            });

            entity.HasMany(g => g.GameGenres)
                .WithOne(gg => gg.Game)
                .HasForeignKey(gg => gg.GameId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CoverUpload>(entity =>
        {
            entity.ToTable("cover_uploads", t =>
            {
                t.HasCheckConstraint("ck_cover_uploads_byte_size", "byte_size BETWEEN 1 AND 2097152");
                t.HasCheckConstraint("ck_cover_uploads_state", "state IN ('Uploading', 'Ready', 'Attached', 'DeletePending')");
                t.HasCheckConstraint("ck_cover_uploads_shape", "(state IN ('Uploading', 'Ready') AND cleanup_after IS NOT NULL AND retired_at IS NULL AND claimed_game_id IS NULL) OR (state = 'Attached' AND claimed_game_id IS NOT NULL AND cleanup_after IS NULL AND retired_at IS NULL) OR (state = 'DeletePending' AND cleanup_after IS NOT NULL AND retired_at IS NOT NULL)");
                t.HasCheckConstraint("ck_cover_uploads_dates", "(cleanup_after IS NULL OR cleanup_after >= created_at) AND (retired_at IS NULL OR retired_at >= created_at)");
                t.HasCheckConstraint("ck_cover_uploads_locator", "char_length(storage_namespace) > 0 AND char_length(object_key) > 0");
            });
            entity.HasKey(u => u.Id);
            entity.Property(u => u.Id).HasColumnName("id");
            entity.Property(u => u.LibraryId).HasColumnName("library_id");
            entity.Property(u => u.StorageNamespace).HasColumnName("storage_namespace").HasMaxLength(2048).IsRequired();
            entity.Property(u => u.ObjectKey).HasColumnName("object_key").HasMaxLength(100).IsRequired();
            entity.Property(u => u.ByteSize).HasColumnName("byte_size");
            entity.Property(u => u.State).HasColumnName("state").HasConversion<string>().HasMaxLength(20);
            entity.Property(u => u.CreatedAt).HasColumnName("created_at");
            entity.Property(u => u.CleanupAfter).HasColumnName("cleanup_after");
            entity.Property(u => u.RetiredAt).HasColumnName("retired_at");
            entity.Property(u => u.ClaimedGameId).HasColumnName("claimed_game_id");
            entity.HasOne<Library>().WithMany().HasForeignKey(u => u.LibraryId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(u => u.LibraryId).HasDatabaseName("ix_cover_uploads_library_id");
            entity.HasIndex(u => new { u.StorageNamespace, u.ObjectKey }).IsUnique().HasDatabaseName("ix_cover_uploads_locator");
            entity.HasIndex(u => new { u.CleanupAfter, u.Id }).HasFilter("state <> 'Attached'").HasDatabaseName("ix_cover_uploads_due");
            foreach (var name in new[] { nameof(CoverUpload.LibraryId), nameof(CoverUpload.StorageNamespace), nameof(CoverUpload.ObjectKey), nameof(CoverUpload.ByteSize), nameof(CoverUpload.CreatedAt) })
                entity.Property(name).Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Throw);
        });

        modelBuilder.Entity<LibraryEntry>(entity =>
        {
            entity.ToTable("library_entries");
            entity.HasKey(le => le.Id);

            entity.Property(le => le.Id)
                .HasColumnName("id");

            entity.Property(le => le.LibraryId)
                .HasColumnName("library_id");

            entity.Property(le => le.GameId)
                .HasColumnName("game_id");

            entity.HasAlternateKey(le => new { le.Id, le.LibraryId })
                .HasName("ak_library_entries_id_library_id");

            entity.Property(le => le.AcquisitionStatus)
                .HasColumnName("acquisition_status")
                .HasConversion<string>()
                .HasMaxLength(20);

            entity.Property(le => le.Rating)
                .HasColumnName("rating");

            entity.Property(le => le.IsExcludedFromPicker)
                .HasColumnName("is_excluded_from_picker")
                .HasDefaultValue(false);

            entity.Property(le => le.Notes)
                .HasColumnName("notes");

            entity.Property(le => le.GameStatus)
                .HasColumnName("game_status")
                .HasConversion<string>()
                .HasMaxLength(20);

            entity.Property(le => le.ProgressPercentage)
                .HasColumnName("progress_percentage");

            entity.Property(le => le.SteamAppId)
                .HasColumnName("steam_app_id");

            entity.Property(le => le.SteamPlaytimeMinutes)
                .HasColumnName("steam_playtime_minutes");

            entity.HasIndex(le => le.LibraryId)
                .HasDatabaseName("ix_library_entries_library_id");

            entity.HasIndex(le => le.GameId)
                .IsUnique()
                .HasDatabaseName("ix_library_entries_game_id");

            entity.HasIndex(le => new { le.LibraryId, le.SteamAppId })
                .IsUnique()
                .HasFilter("steam_app_id IS NOT NULL")
                .HasDatabaseName("ix_library_entries_library_id_steam_app_id");

            entity.ToTable(t =>
            {
                t.HasCheckConstraint("ck_library_entries_rating", "rating IS NULL OR (rating BETWEEN 1 AND 5)");
                t.HasCheckConstraint(
                    "ck_library_entries_progress_percentage",
                    "progress_percentage IS NULL OR (progress_percentage BETWEEN 0 AND 100)");
                t.HasCheckConstraint(
                    "ck_library_entries_owned_status_progress",
                    "acquisition_status = 'Owned' OR (game_status IS NULL AND progress_percentage IS NULL)");
                t.HasCheckConstraint(
                    "ck_library_entries_steam_app_id",
                    "steam_app_id IS NULL OR (steam_app_id BETWEEN 1 AND 4294967295)");
                t.HasCheckConstraint(
                    "ck_library_entries_steam_playtime_minutes",
                    "steam_playtime_minutes IS NULL OR steam_playtime_minutes >= 0");
            });

            entity.HasOne(le => le.Library)
                .WithMany(l => l.LibraryEntries)
                .HasForeignKey(le => le.LibraryId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(le => le.Game)
                .WithOne(g => g.LibraryEntry)
                .HasForeignKey<LibraryEntry>(le => le.GameId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasMany(le => le.GamePlatforms)
                .WithOne(gp => gp.LibraryEntry)
                .HasForeignKey(gp => gp.LibraryEntryId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(le => le.PlayLogEntries)
                .WithOne(entry => entry.LibraryEntry)
                .HasForeignKey(entry => entry.LibraryEntryId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PickerRound>(entity =>
        {
            entity.ToTable("picker_rounds", t =>
            {
                t.HasCheckConstraint("ck_picker_rounds_mode", "mode IN ('All', 'VideoGames', 'BoardGames')");
                t.HasCheckConstraint("ck_picker_rounds_state", "state IS NULL OR state IN ('Success', 'NoCandidates', 'AllAlreadyShown')");
                t.HasCheckConstraint("ck_picker_rounds_revision", "revision > 0");
                t.HasCheckConstraint("ck_picker_rounds_filters", "jsonb_typeof(filters) = 'object'");
                t.HasCheckConstraint("ck_picker_rounds_operation", "last_operation_id <> '00000000-0000-0000-0000-000000000000'::uuid AND last_operation_hash ~ '^[a-f0-9]{64}$'");
            });
            entity.HasKey(r => new { r.LibraryId, r.Mode }).HasName("pk_picker_rounds");
            entity.Property(r => r.LibraryId).HasColumnName("library_id");
            entity.Property(r => r.Mode).HasColumnName("mode").HasConversion<string>().HasMaxLength(20);
            entity.Property(r => r.Revision).HasColumnName("revision");
            entity.Property(r => r.FiltersJson).HasColumnName("filters").HasColumnType("jsonb");
            entity.Property(r => r.State).HasColumnName("state").HasConversion<string>().HasMaxLength(20);
            entity.Property(r => r.CurrentLibraryEntryId).HasColumnName("current_library_entry_id");
            entity.Property(r => r.HistoryLibraryEntryIds).HasColumnName("history_library_entry_ids");
            entity.Property(r => r.ShownLibraryEntryIds).HasColumnName("shown_library_entry_ids");
            entity.Property(r => r.LastOperationId).HasColumnName("last_operation_id");
            entity.Property(r => r.LastOperationHash).HasColumnName("last_operation_hash").HasMaxLength(64);
            entity.Property(r => r.HistoryRoundId).HasColumnName("history_round_id");
            entity.HasOne(r => r.Library).WithMany().HasForeignKey(r => r.LibraryId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<PickerHistoryRound>().WithMany().HasForeignKey(r => r.HistoryRoundId)
                .HasConstraintName("fk_picker_rounds_history_round").OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<PickerHistoryRound>(entity =>
        {
            entity.ToTable("picker_history_rounds", t =>
            {
                t.HasCheckConstraint("ck_picker_history_rounds_mode", "mode IN ('All', 'VideoGames', 'BoardGames')");
                t.HasCheckConstraint("ck_picker_history_rounds_outcome",
                    "(ended_at IS NULL AND outcome IS NULL) OR (ended_at IS NOT NULL AND outcome IN ('Selected', 'StartedOver'))");
                t.HasCheckConstraint("ck_picker_history_rounds_filters", "jsonb_typeof(filters) = 'object'");
            });
            entity.HasKey(r => r.Id).HasName("pk_picker_history_rounds");
            entity.Property(r => r.Id).HasColumnName("id");
            entity.Property(r => r.LibraryId).HasColumnName("library_id");
            entity.Property(r => r.Mode).HasColumnName("mode").HasConversion<string>().HasMaxLength(20);
            entity.Property(r => r.StartedAt).HasColumnName("started_at");
            entity.Property(r => r.EndedAt).HasColumnName("ended_at");
            entity.Property(r => r.Outcome).HasColumnName("outcome").HasConversion<string>().HasMaxLength(20);
            entity.Property(r => r.FiltersJson).HasColumnName("filters").HasColumnType("jsonb");
            entity.HasIndex(r => new { r.LibraryId, r.StartedAt, r.Id })
                .HasDatabaseName("ix_picker_history_rounds_library_started").IsDescending(false, true, true);
            // At most one open round per mode.
            entity.HasIndex(r => new { r.LibraryId, r.Mode }).IsUnique().HasFilter("ended_at IS NULL")
                .HasDatabaseName("ux_picker_history_rounds_open");
            entity.HasOne(r => r.Library).WithMany().HasForeignKey(r => r.LibraryId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(r => r.Suggestions).WithOne(s => s.Round).HasForeignKey(s => s.RoundId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PickerSuggestion>(entity =>
        {
            entity.ToTable("picker_suggestions", t =>
            {
                t.HasCheckConstraint("ck_picker_suggestions_attempt", "attempt >= 1");
                t.HasCheckConstraint("ck_picker_suggestions_game_type", "game_type IN ('VideoGame', 'BoardGame')");
                t.HasCheckConstraint("ck_picker_suggestions_disposition",
                    "(disposition = 'Pending' AND resolved_at IS NULL) OR (disposition IN ('Skipped', 'Selected', 'Dismissed') AND resolved_at IS NOT NULL)");
            });
            entity.HasKey(s => s.Id).HasName("pk_picker_suggestions");
            entity.Property(s => s.Id).HasColumnName("id");
            entity.Property(s => s.RoundId).HasColumnName("round_id");
            entity.Property(s => s.LibraryId).HasColumnName("library_id");
            entity.Property(s => s.Attempt).HasColumnName("attempt");
            entity.Property(s => s.LibraryEntryId).HasColumnName("library_entry_id");
            entity.Property(s => s.GameId).HasColumnName("game_id");
            entity.Property(s => s.GameType).HasColumnName("game_type").HasConversion<string>().HasMaxLength(20);
            entity.Property(s => s.GameName).HasColumnName("game_name").HasColumnType("text");
            entity.Property(s => s.SuggestedAt).HasColumnName("suggested_at");
            entity.Property(s => s.ResolvedAt).HasColumnName("resolved_at");
            entity.Property(s => s.Disposition).HasColumnName("disposition").HasConversion<string>().HasMaxLength(20);
            entity.HasIndex(s => new { s.RoundId, s.Attempt }).IsUnique().HasDatabaseName("ux_picker_suggestions_round_attempt");
            entity.HasIndex(s => s.RoundId, "ux_picker_suggestions_one_pending").IsUnique().HasFilter("disposition = 'Pending'");
            entity.HasIndex(s => s.RoundId, "ux_picker_suggestions_one_selected").IsUnique().HasFilter("disposition = 'Selected'");
            entity.HasIndex(s => new { s.LibraryId, s.LibraryEntryId }).HasDatabaseName("ix_picker_suggestions_library_entry");
            entity.HasOne<Library>().WithMany().HasForeignKey(s => s.LibraryId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CurrentlyPlayingSlot>(entity =>
        {
            entity.ToTable("currently_playing", t =>
                t.HasCheckConstraint("ck_currently_playing_game_type", "game_type IN ('VideoGame', 'BoardGame')"));
            entity.HasKey(s => new { s.LibraryId, s.GameType }).HasName("pk_currently_playing");
            entity.Property(s => s.LibraryId).HasColumnName("library_id");
            entity.Property(s => s.GameType).HasColumnName("game_type").HasConversion<string>().HasMaxLength(20);
            entity.Property(s => s.LibraryEntryId).HasColumnName("library_entry_id");
            entity.HasIndex(s => new { s.LibraryEntryId, s.LibraryId })
                .HasDatabaseName("ix_currently_playing_library_entry_id_library_id");
            entity.HasOne(s => s.Library).WithMany().HasForeignKey(s => s.LibraryId)
                .OnDelete(DeleteBehavior.Cascade);
            // Composite FK prevents even a persisted slot from referencing another Library.
            entity.HasOne(s => s.LibraryEntry).WithMany()
                .HasForeignKey(s => new { s.LibraryEntryId, s.LibraryId })
                .HasPrincipalKey(e => new { e.Id, e.LibraryId })
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PlayLogEntry>(entity =>
        {
            entity.ToTable("play_log_entries");
            entity.HasKey(entry => entry.Id)
                .HasName("pk_play_log_entries");

            entity.Property(entry => entry.Id)
                .HasColumnName("id");

            entity.Property(entry => entry.LibraryEntryId)
                .HasColumnName("library_entry_id");

            entity.Property(entry => entry.PlayedAt)
                .HasColumnName("played_at");

            entity.Property(entry => entry.CreatedAt)
                .HasColumnName("created_at");

            entity.Property(entry => entry.DurationMinutes)
                .HasColumnName("duration_minutes");

            entity.ToTable(t =>
            {
                t.HasCheckConstraint(
                    "ck_play_log_entries_duration_minutes_positive",
                    "duration_minutes IS NULL OR duration_minutes > 0");
            });

            entity.HasIndex(entry => entry.LibraryEntryId)
                .HasDatabaseName("ix_play_log_entries_library_entry_id");

            entity.HasOne(entry => entry.LibraryEntry)
                .WithMany(le => le.PlayLogEntries)
                .HasForeignKey(entry => entry.LibraryEntryId)
                .HasConstraintName("fk_play_log_entries_library_entries_library_entry_id")
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Genre>(entity =>
        {
            entity.ToTable("genres");
            entity.HasKey(g => g.Id);

            entity.Property(g => g.Id)
                .HasColumnName("id");

            entity.Property(g => g.Name)
                .HasColumnName("name")
                .HasMaxLength(50)
                .IsRequired();

            entity.HasIndex(g => g.Name)
                .IsUnique()
                .HasDatabaseName("ix_genres_name");

            entity.HasData(GenresCatalog.All);
        });

        modelBuilder.Entity<GameGenre>(entity =>
        {
            entity.ToTable("game_genres");
            entity.HasKey(gg => new { gg.GameId, gg.GenreId });

            entity.Property(gg => gg.GameId)
                .HasColumnName("game_id");

            entity.Property(gg => gg.GenreId)
                .HasColumnName("genre_id");

            entity.HasIndex(gg => gg.GameId)
                .HasDatabaseName("ix_game_genres_game_id");

            entity.HasIndex(gg => gg.GenreId)
                .HasDatabaseName("ix_game_genres_genre_id");

            entity.HasOne(gg => gg.Game)
                .WithMany(g => g.GameGenres)
                .HasForeignKey(gg => gg.GameId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(gg => gg.Genre)
                .WithMany(g => g.GameGenres)
                .HasForeignKey(gg => gg.GenreId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<GamePlatform>(entity =>
        {
            entity.ToTable("game_platforms");
            entity.HasKey(gp => new { gp.LibraryEntryId, gp.PlatformId });

            entity.Property(gp => gp.LibraryEntryId)
                .HasColumnName("library_entry_id");

            entity.Property(gp => gp.PlatformId)
                .HasColumnName("platform_id");

            entity.HasIndex(gp => gp.PlatformId)
                .HasDatabaseName("ix_game_platforms_platform_id");

            entity.HasOne(gp => gp.LibraryEntry)
                .WithMany(le => le.GamePlatforms)
                .HasForeignKey(gp => gp.LibraryEntryId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(gp => gp.Platform)
                .WithMany()
                .HasForeignKey(gp => gp.PlatformId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SteamAccount>(entity =>
        {
            entity.ToTable("steam_accounts");
            entity.HasKey(a => a.Id)
                .HasName("pk_steam_accounts");

            entity.Property(a => a.Id)
                .HasColumnName("id");

            entity.Property(a => a.LibraryId)
                .HasColumnName("library_id");

            entity.Property(a => a.SteamId64)
                .HasColumnName("steam_id64")
                .HasColumnType("text")
                .IsRequired();

            entity.Property(a => a.LinkedAt)
                .HasColumnName("linked_at");

            entity.HasIndex(a => a.LibraryId)
                .IsUnique()
                .HasDatabaseName("ix_steam_accounts_library_id");

            entity.HasIndex(a => a.SteamId64)
                .IsUnique()
                .HasDatabaseName("ix_steam_accounts_steam_id64");
        });

        modelBuilder.Entity<SteamLinkRequest>(entity =>
        {
            SteamLinkPersistence.Configure(entity);
            entity.ToTable("steam_link_requests");
            entity.HasKey(r => r.Id)
                .HasName("pk_steam_link_requests");

            entity.Property(r => r.Id)
                .HasColumnName("id");

            entity.Property(r => r.LibraryId)
                .HasColumnName("library_id");

            entity.Property(r => r.StateHash)
                .HasColumnName("state_hash")
                .HasMaxLength(64)
                .IsRequired();

            entity.Property(r => r.CreatedAt)
                .HasColumnName("created_at");

            entity.Property(r => r.ExpiresAt)
                .HasColumnName("expires_at");

            entity.Property(r => r.ConsumedAt)
                .HasColumnName("consumed_at");

            entity.HasIndex(r => r.StateHash)
                .IsUnique()
                .HasDatabaseName("ix_steam_link_requests_state_hash");

            entity.HasIndex(r => r.LibraryId)
                .HasDatabaseName("ix_steam_link_requests_library_id");

            entity.ToTable(t =>
            {
                t.HasCheckConstraint(
                    "ck_steam_link_requests_state_hash",
                    "char_length(state_hash) = 64");
                t.HasCheckConstraint(
                    "ck_steam_link_requests_expires_at",
                    "expires_at > created_at");
            });
        });
    }
}
