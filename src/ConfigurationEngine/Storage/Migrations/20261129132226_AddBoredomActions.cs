using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ConfigurationEngine.Storage.Migrations
{
    /// <inheritdoc />
    public partial class AddBoredomActions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "InactivityMinutes",
                table: "CharacterAction",
                type: "INTEGER",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.InsertData(
                table: "AnimationSource",
                columns: new[] { "Id", "Columns", "FrameCount", "FrameHeight", "FrameWidth", "Name", "Path", "Rows", "SourceType" },
                values: new object[,]
                {
                    { 127, null, null, null, null, "Kagyló v2 – Napozás eleje", "characters/kagylo/v2/actions/napozas_elo", null, "ImageFolder" },
                    { 128, null, null, null, null, "Kagyló v2 – Napozik", "characters/kagylo/v2/actions/napozas", null, "ImageFolder" },
                    { 129, null, null, null, null, "Kagyló v2 – Napozás vége", "characters/kagylo/v2/actions/napozas_el", null, "ImageFolder" },
                    { 130, null, null, null, null, "Kagyló v2 – Függőágy eleje", "characters/kagylo/v2/actions/fuggoagy_elo", null, "ImageFolder" },
                    { 131, null, null, null, null, "Kagyló v2 – Hintázik", "characters/kagylo/v2/actions/fuggoagy", null, "ImageFolder" },
                    { 132, null, null, null, null, "Kagyló v2 – Függőágy vége", "characters/kagylo/v2/actions/fuggoagy_el", null, "ImageFolder" },
                    { 133, null, null, null, null, "Kagyló – Pálmafa (bal)", "characters/kagylo/v2/actions/palma_bal", null, "ImageFolder" },
                    { 134, null, null, null, null, "Kagyló – Pálmafa (jobb)", "characters/kagylo/v2/actions/palma_jobb", null, "ImageFolder" }
                });

            migrationBuilder.UpdateData(
                table: "CharacterAction",
                keyColumn: "Id",
                keyValue: 1,
                column: "InactivityMinutes",
                value: 0);

            migrationBuilder.UpdateData(
                table: "CharacterAction",
                keyColumn: "Id",
                keyValue: 2,
                column: "InactivityMinutes",
                value: 0);

            migrationBuilder.InsertData(
                table: "CharacterAction",
                columns: new[] { "Id", "ChancePercent", "CooldownSeconds", "FramesPerSecond", "InactivityMinutes", "IsEnabled", "Kind", "MaxDurationSeconds", "MinDurationSeconds", "Name" },
                values: new object[,]
                {
                    { 3, 50, 60, 10.0, 5, false, "Sunbathe", 180, 120, "Napozás (unatkozás)" },
                    { 4, 50, 60, 10.0, 5, false, "Hammock", 180, 120, "Függőágy (unatkozás)" }
                });

            migrationBuilder.InsertData(
                table: "CharacterActionAnimation",
                columns: new[] { "CharacterActionId", "Phase", "AnimationSourceId" },
                values: new object[,]
                {
                    { 3, "End", 129 },
                    { 3, "Loop", 128 },
                    { 3, "Start", 127 },
                    { 4, "End", 132 },
                    { 4, "LeftProp", 133 },
                    { 4, "Loop", 131 },
                    { 4, "RightProp", 134 },
                    { 4, "Start", 130 }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "CharacterActionAnimation",
                keyColumns: new[] { "CharacterActionId", "Phase" },
                keyValues: new object[] { 3, "End" });

            migrationBuilder.DeleteData(
                table: "CharacterActionAnimation",
                keyColumns: new[] { "CharacterActionId", "Phase" },
                keyValues: new object[] { 3, "Loop" });

            migrationBuilder.DeleteData(
                table: "CharacterActionAnimation",
                keyColumns: new[] { "CharacterActionId", "Phase" },
                keyValues: new object[] { 3, "Start" });

            migrationBuilder.DeleteData(
                table: "CharacterActionAnimation",
                keyColumns: new[] { "CharacterActionId", "Phase" },
                keyValues: new object[] { 4, "End" });

            migrationBuilder.DeleteData(
                table: "CharacterActionAnimation",
                keyColumns: new[] { "CharacterActionId", "Phase" },
                keyValues: new object[] { 4, "LeftProp" });

            migrationBuilder.DeleteData(
                table: "CharacterActionAnimation",
                keyColumns: new[] { "CharacterActionId", "Phase" },
                keyValues: new object[] { 4, "Loop" });

            migrationBuilder.DeleteData(
                table: "CharacterActionAnimation",
                keyColumns: new[] { "CharacterActionId", "Phase" },
                keyValues: new object[] { 4, "RightProp" });

            migrationBuilder.DeleteData(
                table: "CharacterActionAnimation",
                keyColumns: new[] { "CharacterActionId", "Phase" },
                keyValues: new object[] { 4, "Start" });

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 127);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 128);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 129);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 130);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 131);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 132);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 133);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 134);

            migrationBuilder.DeleteData(
                table: "CharacterAction",
                keyColumn: "Id",
                keyValue: 3);

            migrationBuilder.DeleteData(
                table: "CharacterAction",
                keyColumn: "Id",
                keyValue: 4);

            migrationBuilder.DropColumn(
                name: "InactivityMinutes",
                table: "CharacterAction");
        }
    }
}
