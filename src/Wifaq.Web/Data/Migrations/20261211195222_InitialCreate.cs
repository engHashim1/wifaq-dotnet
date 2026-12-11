using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wifaq.Web.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Families",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ChildName = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ChildGender = table.Column<string>(type: "nvarchar(1)", maxLength: 1, nullable: false),
                    ChildAge = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    ParentRole = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    LastSeenAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Families", x => x.Id);
                    table.CheckConstraint("CK_Family_Gender", "[ChildGender] IN ('m','f')");
                    table.CheckConstraint("CK_Family_Role", "[ParentRole] IN ('father','mother')");
                });

            migrationBuilder.CreateTable(
                name: "ScriptureTexts",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    Text = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Book = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Chapter = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Attribution = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Grade = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: true),
                    Url = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Audience = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    MinAge = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScriptureTexts", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Units",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Color = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    Audience = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Units", x => x.Id);
                    table.CheckConstraint("CK_Unit_Audience", "[Audience] IN ('child','parent')");
                });

            migrationBuilder.CreateTable(
                name: "GuardrailEvents",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FamilyId = table.Column<int>(type: "int", nullable: true),
                    Endpoint = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    PrincipleId = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Rule = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false),
                    Field = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_GuardrailEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_GuardrailEvents_Families_FamilyId",
                        column: x => x.FamilyId,
                        principalTable: "Families",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "Reflections",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FamilyId = table.Column<int>(type: "int", nullable: false),
                    Who = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    QuestionId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    UnitId = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: true),
                    Depth = table.Column<int>(type: "int", nullable: true),
                    Skill = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    Theme = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    UsedAi = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reflections", x => x.Id);
                    table.CheckConstraint("CK_Reflection_Depth", "[Depth] IS NULL OR [Depth] BETWEEN 1 AND 3");
                    table.ForeignKey(
                        name: "FK_Reflections_Families_FamilyId",
                        column: x => x.FamilyId,
                        principalTable: "Families",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SanadCalls",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FamilyId = table.Column<int>(type: "int", nullable: false),
                    Who = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    Phase = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    Source = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    Voice = table.Column<bool>(type: "bit", nullable: false),
                    LatencyMs = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SanadCalls", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SanadCalls_Families_FamilyId",
                        column: x => x.FamilyId,
                        principalTable: "Families",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "LessonResults",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FamilyId = table.Column<int>(type: "int", nullable: false),
                    Who = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    Kind = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    UnitId = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: true),
                    Node = table.Column<int>(type: "int", nullable: true),
                    Correct = table.Column<int>(type: "int", nullable: false),
                    Graded = table.Column<int>(type: "int", nullable: false),
                    Xp = table.Column<int>(type: "int", nullable: false),
                    LevelAfter = table.Column<int>(type: "int", nullable: false),
                    Failed = table.Column<bool>(type: "bit", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LessonResults", x => x.Id);
                    table.CheckConstraint("CK_Lesson_Score", "[Correct] >= 0 AND [Graded] >= 0 AND [Correct] <= [Graded]");
                    table.ForeignKey(
                        name: "FK_LessonResults_Families_FamilyId",
                        column: x => x.FamilyId,
                        principalTable: "Families",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_LessonResults_Units_UnitId",
                        column: x => x.UnitId,
                        principalTable: "Units",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "Questions",
                columns: table => new
                {
                    Id = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    UnitId = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    Level = table.Column<int>(type: "int", nullable: false),
                    Type = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    Text = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    Options = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    CorrectIndex = table.Column<int>(type: "int", nullable: true),
                    Explanation = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Focus = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Anchor = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Questions", x => x.Id);
                    table.CheckConstraint("CK_Question_Level", "[Level] BETWEEN 0 AND 3");
                    table.CheckConstraint("CK_Question_Type", "[Type] IN ('tf','mc','open')");
                    table.ForeignKey(
                        name: "FK_Questions_Units_UnitId",
                        column: x => x.UnitId,
                        principalTable: "Units",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "UnitScriptures",
                columns: table => new
                {
                    UnitId = table.Column<string>(type: "nvarchar(8)", maxLength: 8, nullable: false),
                    ScriptureId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_UnitScriptures", x => new { x.UnitId, x.ScriptureId });
                    table.ForeignKey(
                        name: "FK_UnitScriptures_ScriptureTexts_ScriptureId",
                        column: x => x.ScriptureId,
                        principalTable: "ScriptureTexts",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_UnitScriptures_Units_UnitId",
                        column: x => x.UnitId,
                        principalTable: "Units",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Families_PublicId",
                table: "Families",
                column: "PublicId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_GuardrailEvents_CreatedAt",
                table: "GuardrailEvents",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_GuardrailEvents_FamilyId",
                table: "GuardrailEvents",
                column: "FamilyId");

            migrationBuilder.CreateIndex(
                name: "IX_LessonResults_FamilyId_CompletedAt",
                table: "LessonResults",
                columns: new[] { "FamilyId", "CompletedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_LessonResults_UnitId",
                table: "LessonResults",
                column: "UnitId");

            migrationBuilder.CreateIndex(
                name: "IX_Questions_UnitId_Level_SortOrder",
                table: "Questions",
                columns: new[] { "UnitId", "Level", "SortOrder" });

            migrationBuilder.CreateIndex(
                name: "IX_Reflections_FamilyId_CreatedAt",
                table: "Reflections",
                columns: new[] { "FamilyId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_SanadCalls_FamilyId_CreatedAt",
                table: "SanadCalls",
                columns: new[] { "FamilyId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_UnitScriptures_ScriptureId",
                table: "UnitScriptures",
                column: "ScriptureId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "GuardrailEvents");

            migrationBuilder.DropTable(
                name: "LessonResults");

            migrationBuilder.DropTable(
                name: "Questions");

            migrationBuilder.DropTable(
                name: "Reflections");

            migrationBuilder.DropTable(
                name: "SanadCalls");

            migrationBuilder.DropTable(
                name: "UnitScriptures");

            migrationBuilder.DropTable(
                name: "Families");

            migrationBuilder.DropTable(
                name: "ScriptureTexts");

            migrationBuilder.DropTable(
                name: "Units");
        }
    }
}
