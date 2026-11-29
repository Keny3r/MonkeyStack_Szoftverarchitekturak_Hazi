using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ConfigurationEngine.Storage.Migrations
{
    /// <inheritdoc />
    public partial class AddCharacterActions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "CharacterAction",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Name = table.Column<string>(type: "TEXT", maxLength: 64, nullable: false),
                    IsEnabled = table.Column<bool>(type: "INTEGER", nullable: false),
                    Kind = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    ChancePercent = table.Column<int>(type: "INTEGER", nullable: false),
                    CooldownSeconds = table.Column<int>(type: "INTEGER", nullable: false),
                    MinDurationSeconds = table.Column<int>(type: "INTEGER", nullable: false),
                    MaxDurationSeconds = table.Column<int>(type: "INTEGER", nullable: false),
                    FramesPerSecond = table.Column<double>(type: "REAL", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CharacterAction", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "CharacterActionAnimation",
                columns: table => new
                {
                    CharacterActionId = table.Column<int>(type: "INTEGER", nullable: false),
                    Phase = table.Column<string>(type: "TEXT", maxLength: 32, nullable: false),
                    AnimationSourceId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CharacterActionAnimation", x => new { x.CharacterActionId, x.Phase });
                    table.ForeignKey(
                        name: "FK_CharacterActionAnimation_AnimationSource_AnimationSourceId",
                        column: x => x.AnimationSourceId,
                        principalTable: "AnimationSource",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_CharacterActionAnimation_CharacterAction_CharacterActionId",
                        column: x => x.CharacterActionId,
                        principalTable: "CharacterAction",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.InsertData(
                table: "AnimationSource",
                columns: new[] { "Id", "Columns", "FrameCount", "FrameHeight", "FrameWidth", "Name", "Path", "Rows", "SourceType" },
                values: new object[,]
                {
                    { 101, null, null, null, null, "Kagyló v1 – Idle", "characters/kagylo/v1/idle", null, "ImageFolder" },
                    { 102, null, null, null, null, "Kagyló v1 – Walking", "characters/kagylo/v1/walking", null, "ImageFolder" },
                    { 103, null, null, null, null, "Kagyló v1 – Falling", "characters/kagylo/v1/falling", null, "ImageFolder" },
                    { 104, null, null, null, null, "Kagyló v1 – Dragging", "characters/kagylo/v1/dragging", null, "ImageFolder" },
                    { 105, null, null, null, null, "Kagyló v2 – Idle", "characters/kagylo/v2/idle", null, "ImageFolder" },
                    { 106, null, null, null, null, "Kagyló v2 – Walking", "characters/kagylo/v2/walking", null, "ImageFolder" },
                    { 107, null, null, null, null, "Kagyló v2 – Falling", "characters/kagylo/v2/falling", null, "ImageFolder" },
                    { 108, null, null, null, null, "Kagyló v2 – Dragging", "characters/kagylo/v2/dragging", null, "ImageFolder" },
                    { 109, null, null, null, null, "Kagyló – Gőz", "characters/kagylo/overlays/goz", null, "ImageFolder" },
                    { 110, null, null, null, null, "Kagyló – Kagylókupac", "characters/kagylo/overlays/kagylokupac", null, "ImageFolder" },
                    { 111, null, null, null, null, "Kagyló – Hínárpokróc", "characters/kagylo/overlays/hinarpokroc", null, "ImageFolder" },
                    { 112, null, null, null, null, "Kagyló – Buborékok", "characters/kagylo/overlays/buborekok", null, "ImageFolder" },
                    { 113, null, null, null, null, "Kagyló – Tengeri csillag", "characters/kagylo/overlays/tengericsillag", null, "ImageFolder" },
                    { 114, null, null, null, null, "Kagyló v2 – Elejtés", "characters/kagylo/v2/actions/elejt", null, "ImageFolder" },
                    { 115, null, null, null, null, "Kagyló v2 – Megrémül", "characters/kagylo/v2/actions/megremul", null, "ImageFolder" },
                    { 116, null, null, null, null, "Kagyló v2 – Rohan", "characters/kagylo/v2/actions/rohan", null, "ImageFolder" },
                    { 117, null, null, null, null, "Kagyló v2 – Szomorú", "characters/kagylo/v2/actions/szomoru", null, "ImageFolder" },
                    { 118, null, null, null, null, "Kagyló v2 – Felveszi", "characters/kagylo/v2/actions/felvesz", null, "ImageFolder" },
                    { 119, null, null, null, null, "Kagyló v2 – Kagyló a földön", "characters/kagylo/v2/actions/kagylo_foldon", null, "ImageFolder" },
                    { 120, null, null, null, null, "Kagyló v2 – Idle kagyló nélkül", "characters/kagylo/v2/actions/ures_idle", null, "ImageFolder" },
                    { 121, null, null, null, null, "Kagyló v2 – Walking kagyló nélkül", "characters/kagylo/v2/actions/ures_walking", null, "ImageFolder" },
                    { 122, null, null, null, null, "Kagyló v2 – Falling kagyló nélkül", "characters/kagylo/v2/actions/ures_falling", null, "ImageFolder" },
                    { 123, null, null, null, null, "Kagyló v2 – Dragging kagyló nélkül", "characters/kagylo/v2/actions/ures_dragging", null, "ImageFolder" },
                    { 124, null, null, null, null, "Kagyló v2 – Medence elő", "characters/kagylo/v2/actions/medence_elo", null, "ImageFolder" },
                    { 125, null, null, null, null, "Kagyló v2 – Úszik", "characters/kagylo/v2/actions/medence_uszik", null, "ImageFolder" },
                    { 126, null, null, null, null, "Kagyló v2 – Medence el", "characters/kagylo/v2/actions/medence_el", null, "ImageFolder" }
                });

            migrationBuilder.InsertData(
                table: "CharacterAction",
                columns: new[] { "Id", "ChancePercent", "CooldownSeconds", "FramesPerSecond", "IsEnabled", "Kind", "MaxDurationSeconds", "MinDurationSeconds", "Name" },
                values: new object[,]
                {
                    { 1, 15, 60, 10.0, false, "PropDrop", 20, 5, "Kagylóelhagyás" },
                    { 2, 20, 90, 10.0, false, "Pool", 12, 6, "Medencézés" }
                });

            migrationBuilder.InsertData(
                table: "CharacterActionAnimation",
                columns: new[] { "CharacterActionId", "Phase", "AnimationSourceId" },
                values: new object[,]
                {
                    { 1, "Drop", 114 },
                    { 1, "EmptyDragging", 123 },
                    { 1, "EmptyFalling", 122 },
                    { 1, "EmptyIdle", 120 },
                    { 1, "EmptyWalking", 121 },
                    { 1, "PickUp", 118 },
                    { 1, "Prop", 119 },
                    { 1, "Run", 116 },
                    { 1, "Sad", 117 },
                    { 1, "Startle", 115 },
                    { 2, "End", 126 },
                    { 2, "Loop", 125 },
                    { 2, "Start", 124 }
                });

            migrationBuilder.CreateIndex(
                name: "IX_CharacterActionAnimation_AnimationSourceId",
                table: "CharacterActionAnimation",
                column: "AnimationSourceId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "CharacterActionAnimation");

            migrationBuilder.DropTable(
                name: "CharacterAction");

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 101);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 102);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 103);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 104);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 105);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 106);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 107);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 108);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 109);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 110);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 111);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 112);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 113);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 114);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 115);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 116);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 117);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 118);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 119);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 120);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 121);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 122);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 123);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 124);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 125);

            migrationBuilder.DeleteData(
                table: "AnimationSource",
                keyColumn: "Id",
                keyValue: 126);
        }
    }
}
