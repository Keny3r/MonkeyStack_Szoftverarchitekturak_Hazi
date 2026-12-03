using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ConfigurationEngine.Storage.Migrations
{
    /// <inheritdoc />
    public partial class AddJumpAction : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "AnimationSource",
                columns: new[] { "Id", "Columns", "FrameCount", "FrameHeight", "FrameWidth", "Name", "Path", "Rows", "SourceType" },
                values: new object[,]
                {
                    { 135, null, null, null, null, "Kagyló v2 – Ugrás (guggol)", "characters/kagylo/v2/actions/ugras_elo", null, "ImageFolder" },
                    { 136, null, null, null, null, "Kagyló v2 – Ugrás (repül)", "characters/kagylo/v2/actions/ugras", null, "ImageFolder" },
                    { 137, null, null, null, null, "Kagyló v2 – Ugrás (landol)", "characters/kagylo/v2/actions/ugras_le", null, "ImageFolder" }
                });

            migrationBuilder.InsertData(
                table: "CharacterAction",
                columns: new[] { "Id", "ChancePercent", "CooldownSeconds", "FramesPerSecond", "InactivityMinutes", "IsEnabled", "Kind", "MaxDurationSeconds", "MinDurationSeconds", "Name" },
                values: new object[] { 5, 25, 15, 12.0, 0, false, "Jump", 1, 1, "Ugrás másik ablakra" });

            migrationBuilder.InsertData(
                table: "CharacterActionAnimation",
                columns: new[] { "CharacterActionId", "Phase", "AnimationSourceId" },
                values: new object[,]
                {
                    { 5, "End", 137 },
                    { 5, "Loop", 136 },
                    { 5, "Start", 135 }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "CharacterActionAnimation",
                keyColumns: new[] { "CharacterActionId", "Phase" },
                keyValues: new object[] { 5, "End" });

            migrationBuilder.DeleteData(
                table: "CharacterActionAnimation",
                keyColumns: new[] { "CharacterActionId", "Phase" },
                keyValues: new object[] { 5, "Loop" });

            migrationBuilder.DeleteData(
                table: "CharacterActionAnimation",
                keyColumns: new[] { "CharacterActionId", "Phase" },
                keyValues: new object[] { 5, "Start" });

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 135);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 136);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 137);

            migrationBuilder.DeleteData(
                table: "CharacterAction",
                keyColumn: "Id",
                keyValue: 5);
        }
    }
}
