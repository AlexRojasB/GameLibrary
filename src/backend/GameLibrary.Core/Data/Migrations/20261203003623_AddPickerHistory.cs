using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace GameLibrary.Core.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddPickerHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "history_round_id",
                table: "picker_rounds",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "picker_history_rounds",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    library_id = table.Column<Guid>(type: "uuid", nullable: false),
                    mode = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ended_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    outcome = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    filters = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_picker_history_rounds", x => x.id);
                    table.CheckConstraint("ck_picker_history_rounds_filters", "jsonb_typeof(filters) = 'object'");
                    table.CheckConstraint("ck_picker_history_rounds_mode", "mode IN ('All', 'VideoGames', 'BoardGames')");
                    table.CheckConstraint("ck_picker_history_rounds_outcome", "(ended_at IS NULL AND outcome IS NULL) OR (ended_at IS NOT NULL AND outcome IN ('Selected', 'StartedOver'))");
                    table.ForeignKey(
                        name: "FK_picker_history_rounds_libraries_library_id",
                        column: x => x.library_id,
                        principalTable: "libraries",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "picker_suggestions",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    round_id = table.Column<Guid>(type: "uuid", nullable: false),
                    library_id = table.Column<Guid>(type: "uuid", nullable: false),
                    attempt = table.Column<int>(type: "integer", nullable: false),
                    library_entry_id = table.Column<Guid>(type: "uuid", nullable: false),
                    game_id = table.Column<Guid>(type: "uuid", nullable: false),
                    game_type = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    game_name = table.Column<string>(type: "text", nullable: false),
                    suggested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    resolved_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    disposition = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_picker_suggestions", x => x.id);
                    table.CheckConstraint("ck_picker_suggestions_attempt", "attempt >= 1");
                    table.CheckConstraint("ck_picker_suggestions_disposition", "(disposition = 'Pending' AND resolved_at IS NULL) OR (disposition IN ('Skipped', 'Selected', 'Dismissed') AND resolved_at IS NOT NULL)");
                    table.CheckConstraint("ck_picker_suggestions_game_type", "game_type IN ('VideoGame', 'BoardGame')");
                    table.ForeignKey(
                        name: "FK_picker_suggestions_libraries_library_id",
                        column: x => x.library_id,
                        principalTable: "libraries",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_picker_suggestions_picker_history_rounds_round_id",
                        column: x => x.round_id,
                        principalTable: "picker_history_rounds",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_picker_rounds_history_round_id",
                table: "picker_rounds",
                column: "history_round_id");

            migrationBuilder.CreateIndex(
                name: "ix_picker_history_rounds_library_started",
                table: "picker_history_rounds",
                columns: new[] { "library_id", "started_at", "id" },
                descending: new[] { false, true, true });

            migrationBuilder.CreateIndex(
                name: "ux_picker_history_rounds_open",
                table: "picker_history_rounds",
                columns: new[] { "library_id", "mode" },
                unique: true,
                filter: "ended_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_picker_suggestions_library_entry",
                table: "picker_suggestions",
                columns: new[] { "library_id", "library_entry_id" });

            migrationBuilder.CreateIndex(
                name: "ux_picker_suggestions_one_pending",
                table: "picker_suggestions",
                column: "round_id",
                unique: true,
                filter: "disposition = 'Pending'");

            migrationBuilder.CreateIndex(
                name: "ux_picker_suggestions_one_selected",
                table: "picker_suggestions",
                column: "round_id",
                unique: true,
                filter: "disposition = 'Selected'");

            migrationBuilder.CreateIndex(
                name: "ux_picker_suggestions_round_attempt",
                table: "picker_suggestions",
                columns: new[] { "round_id", "attempt" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "fk_picker_rounds_history_round",
                table: "picker_rounds",
                column: "history_round_id",
                principalTable: "picker_history_rounds",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_picker_rounds_history_round",
                table: "picker_rounds");

            migrationBuilder.DropTable(
                name: "picker_suggestions");

            migrationBuilder.DropTable(
                name: "picker_history_rounds");

            migrationBuilder.DropIndex(
                name: "IX_picker_rounds_history_round_id",
                table: "picker_rounds");

            migrationBuilder.DropColumn(
                name: "history_round_id",
                table: "picker_rounds");
        }
    }
}
