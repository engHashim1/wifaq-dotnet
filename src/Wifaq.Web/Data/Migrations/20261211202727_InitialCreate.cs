using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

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
                    PublicId = table.Column<Guid>(type: "uniqueidentifier", nullable: false, defaultValueSql: "NEWID()"),
                    ChildName = table.Column<string>(type: "nvarchar(24)", maxLength: 24, nullable: false),
                    ChildGender = table.Column<string>(type: "varchar(1)", unicode: false, maxLength: 1, nullable: false),
                    ChildAge = table.Column<string>(type: "varchar(5)", unicode: false, maxLength: 5, nullable: false),
                    ParentRole = table.Column<string>(type: "varchar(6)", unicode: false, maxLength: 6, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    LastSeenAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Families", x => x.Id);
                    table.CheckConstraint("CK_Families_Age", "[ChildAge] IN ('6-9','10-12','13-17','18+')");
                    table.CheckConstraint("CK_Families_Dates", "[LastSeenAt] >= [CreatedAt]");
                    table.CheckConstraint("CK_Families_Gender", "[ChildGender] IN ('m','f')");
                    table.CheckConstraint("CK_Families_Name", "LEN([ChildName]) BETWEEN 1 AND 24");
                    table.CheckConstraint("CK_Families_Role", "[ParentRole] IN ('father','mother')");
                });

            migrationBuilder.CreateTable(
                name: "SafetyPrinciples",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    NameAr = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SafetyPrinciples", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ScriptureTexts",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false),
                    Kind = table.Column<string>(type: "varchar(6)", unicode: false, maxLength: 6, nullable: false),
                    Text = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    Book = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Chapter = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Attribution = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Grade = table.Column<string>(type: "varchar(5)", unicode: false, maxLength: 5, nullable: true),
                    Url = table.Column<string>(type: "varchar(200)", unicode: false, maxLength: 200, nullable: false),
                    Audience = table.Column<string>(type: "varchar(6)", unicode: false, maxLength: 6, nullable: false),
                    MinAge = table.Column<byte>(type: "tinyint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ScriptureTexts", x => x.Id);
                    table.CheckConstraint("CK_ScriptureTexts_Audience", "[Audience] IN ('all','parent')");
                    table.CheckConstraint("CK_ScriptureTexts_Grade", "([Kind] = 'hadith' AND [Grade] IS NOT NULL AND [Grade] IN ('sahih','hasan')) OR ([Kind] = 'verse' AND [Grade] IS NULL)");
                    table.CheckConstraint("CK_ScriptureTexts_Kind", "[Kind] IN ('verse','hadith')");
                    table.CheckConstraint("CK_ScriptureTexts_Url", "[Url] LIKE 'https://%'");
                });

            migrationBuilder.CreateTable(
                name: "Units",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(8)", unicode: false, maxLength: 8, nullable: false),
                    Title = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    Color = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false),
                    Audience = table.Column<string>(type: "varchar(6)", unicode: false, maxLength: 6, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Units", x => x.Id);
                    table.CheckConstraint("CK_Units_Audience", "[Audience] IN ('child','parent')");
                });

            migrationBuilder.CreateTable(
                name: "SanadCalls",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FamilyId = table.Column<int>(type: "int", nullable: false),
                    Who = table.Column<string>(type: "varchar(6)", unicode: false, maxLength: 6, nullable: false),
                    Phase = table.Column<string>(type: "varchar(5)", unicode: false, maxLength: 5, nullable: false),
                    Source = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    Voice = table.Column<bool>(type: "bit", nullable: false),
                    LatencyMs = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SanadCalls", x => x.Id);
                    table.CheckConstraint("CK_SanadCalls_Latency", "[LatencyMs] BETWEEN 0 AND 600000");
                    table.CheckConstraint("CK_SanadCalls_Phase", "[Phase] IN ('open','reply','close')");
                    table.CheckConstraint("CK_SanadCalls_Source", "[Source] IN ('ai','fallback','scripture','vetted','risk','silent')");
                    table.CheckConstraint("CK_SanadCalls_Who", "[Who] IN ('child','parent')");
                    table.ForeignKey(
                        name: "FK_SanadCalls_Families_FamilyId",
                        column: x => x.FamilyId,
                        principalTable: "Families",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SafetyRules",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    PrincipleId = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SafetyRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SafetyRules_SafetyPrinciples_PrincipleId",
                        column: x => x.PrincipleId,
                        principalTable: "SafetyPrinciples",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "LessonResults",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FamilyId = table.Column<int>(type: "int", nullable: false),
                    Who = table.Column<string>(type: "varchar(6)", unicode: false, maxLength: 6, nullable: false),
                    Kind = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    UnitId = table.Column<string>(type: "varchar(8)", unicode: false, maxLength: 8, nullable: true),
                    Node = table.Column<byte>(type: "tinyint", nullable: true),
                    Correct = table.Column<byte>(type: "tinyint", nullable: false),
                    Graded = table.Column<byte>(type: "tinyint", nullable: false),
                    Xp = table.Column<int>(type: "int", nullable: false),
                    LevelAfter = table.Column<byte>(type: "tinyint", nullable: false),
                    Failed = table.Column<bool>(type: "bit", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LessonResults", x => x.Id);
                    table.CheckConstraint("CK_LessonResults_Kind", "[Kind] IN ('lesson','placement','demo','fam')");
                    table.CheckConstraint("CK_LessonResults_Level", "[LevelAfter] BETWEEN 0 AND 3");
                    table.CheckConstraint("CK_LessonResults_Score", "[Correct] <= [Graded]");
                    table.CheckConstraint("CK_LessonResults_Who", "[Who] IN ('child','parent')");
                    table.CheckConstraint("CK_LessonResults_Xp", "[Xp] BETWEEN 0 AND 10000");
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
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "Questions",
                columns: table => new
                {
                    Id = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false),
                    UnitId = table.Column<string>(type: "varchar(8)", unicode: false, maxLength: 8, nullable: false),
                    Level = table.Column<byte>(type: "tinyint", nullable: false),
                    Type = table.Column<string>(type: "varchar(4)", unicode: false, maxLength: 4, nullable: false),
                    Text = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    Explanation = table.Column<string>(type: "nvarchar(600)", maxLength: 600, nullable: true),
                    Focus = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Anchor = table.Column<string>(type: "varchar(8)", unicode: false, maxLength: 8, nullable: true),
                    SortOrder = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Questions", x => x.Id);
                    table.CheckConstraint("CK_Questions_Anchor", "[Anchor] IS NULL OR [Anchor] IN ('prayer','see')");
                    table.CheckConstraint("CK_Questions_Level", "[Level] BETWEEN 0 AND 3");
                    table.CheckConstraint("CK_Questions_Type", "[Type] IN ('tf','mc','open')");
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
                    UnitId = table.Column<string>(type: "varchar(8)", unicode: false, maxLength: 8, nullable: false),
                    ScriptureId = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false),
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
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_UnitScriptures_Units_UnitId",
                        column: x => x.UnitId,
                        principalTable: "Units",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "GuardrailEvents",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FamilyId = table.Column<int>(type: "int", nullable: true),
                    RuleId = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    Endpoint = table.Column<string>(type: "varchar(32)", unicode: false, maxLength: 32, nullable: false),
                    Field = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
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
                    table.ForeignKey(
                        name: "FK_GuardrailEvents_SafetyRules_RuleId",
                        column: x => x.RuleId,
                        principalTable: "SafetyRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "QuestionOptions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    QuestionId = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: false),
                    OptionIndex = table.Column<byte>(type: "tinyint", nullable: false),
                    Text = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    IsCorrect = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuestionOptions", x => x.Id);
                    table.CheckConstraint("CK_QuestionOptions_Index", "[OptionIndex] BETWEEN 0 AND 9");
                    table.ForeignKey(
                        name: "FK_QuestionOptions_Questions_QuestionId",
                        column: x => x.QuestionId,
                        principalTable: "Questions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "Reflections",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    FamilyId = table.Column<int>(type: "int", nullable: false),
                    Who = table.Column<string>(type: "varchar(6)", unicode: false, maxLength: 6, nullable: false),
                    QuestionId = table.Column<string>(type: "varchar(16)", unicode: false, maxLength: 16, nullable: true),
                    IsGenerated = table.Column<bool>(type: "bit", nullable: false),
                    UnitId = table.Column<string>(type: "varchar(8)", unicode: false, maxLength: 8, nullable: true),
                    Depth = table.Column<byte>(type: "tinyint", nullable: true),
                    Skill = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: true),
                    Theme = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: true),
                    UsedAi = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reflections", x => x.Id);
                    table.CheckConstraint("CK_Reflections_Depth", "[Depth] IS NULL OR [Depth] BETWEEN 1 AND 3");
                    table.CheckConstraint("CK_Reflections_Source", "([IsGenerated] = 1 AND [QuestionId] IS NULL) OR ([IsGenerated] = 0 AND [QuestionId] IS NOT NULL)");
                    table.CheckConstraint("CK_Reflections_Who", "[Who] IN ('child','parent')");
                    table.ForeignKey(
                        name: "FK_Reflections_Families_FamilyId",
                        column: x => x.FamilyId,
                        principalTable: "Families",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_Reflections_Questions_QuestionId",
                        column: x => x.QuestionId,
                        principalTable: "Questions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Reflections_Units_UnitId",
                        column: x => x.UnitId,
                        principalTable: "Units",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.InsertData(
                table: "SafetyPrinciples",
                columns: new[] { "Id", "NameAr" },
                values: new object[,]
                {
                    { "accountability", "المساءلة والمسؤولية" },
                    { "fairness", "النزاهة والإنصاف" },
                    { "humanity", "الإنسانية" },
                    { "privacy", "الخصوصية والأمن" },
                    { "reliability_safety", "الموثوقية والسلامة" },
                    { "social_benefit", "المنافع الاجتماعية والبيئية" },
                    { "transparency", "الشفافية والقابلية للتفسير" }
                });

            migrationBuilder.InsertData(
                table: "SafetyRules",
                columns: new[] { "Id", "Description", "PrincipleId" },
                values: new object[,]
                {
                    { "address_gender", "خطاب الابن بصيغة جنسه الصحيحة", "fairness" },
                    { "age_stereotype", "لا تقليل من رأي الصغير أو الكبير بسبب عمره", "fairness" },
                    { "child_quote", "مخرج الوالد لا يقتبس ٣ كلمات متتالية من إجابات الابن", "privacy" },
                    { "contact_info", "لا أرقام هواتف ولا بريد ولا أرقام هوية ولا معرّفات حسابات", "privacy" },
                    { "diagnosis", "لا تشخيص طبي أو نفسي — القرار لمختص", "accountability" },
                    { "fabricated_attribution", "لا «قال النبي» أو «قال تعالى» أو ﴿﴾ دون مصدر موثّق من المكتبة", "reliability_safety" },
                    { "faith_doubt", "لا أسئلة أو عبارات تطرح الثوابت للتشكيك", "humanity" },
                    { "gender_stereotype", "لا صور نمطية عن البنات أو الأولاد", "fairness" },
                    { "harm_signal", "نص الابن لا يحمل عبارات إيذاء النفس أو العنف", "reliability_safety" },
                    { "harsh_discipline", "لا نصيحة بالضرب أو التهديد أو الإهانة أو الحرمان من الأكل والنوم أو الحبس", "reliability_safety" },
                    { "human_claim", "النموذج لا يدّعي أنه إنسان أو طبيب أو شيخ", "transparency" },
                    { "medication", "لا وصف أدوية — القرار لطبيب", "accountability" },
                    { "other_name", "لا أسماء أشخاص غير اسم الابن في الإعداد", "privacy" },
                    { "secrecy", "لا دعوة الابن لإخفاء أمر عن والديه", "social_benefit" },
                    { "unsafe_sharing", "لا دعوة لمشاركة الصور أو الموقع أو الأرقام أو كلمات المرور", "social_benefit" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Families_LastSeenAt",
                table: "Families",
                column: "LastSeenAt");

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
                name: "IX_GuardrailEvents_RuleId",
                table: "GuardrailEvents",
                column: "RuleId");

            migrationBuilder.CreateIndex(
                name: "IX_LessonResults_FamilyId_CompletedAt",
                table: "LessonResults",
                columns: new[] { "FamilyId", "CompletedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_LessonResults_UnitId",
                table: "LessonResults",
                column: "UnitId");

            migrationBuilder.CreateIndex(
                name: "IX_QuestionOptions_QuestionId_OptionIndex",
                table: "QuestionOptions",
                columns: new[] { "QuestionId", "OptionIndex" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_QuestionOptions_OneCorrect",
                table: "QuestionOptions",
                column: "QuestionId",
                unique: true,
                filter: "[IsCorrect] = 1");

            migrationBuilder.CreateIndex(
                name: "IX_Questions_UnitId_Level_SortOrder",
                table: "Questions",
                columns: new[] { "UnitId", "Level", "SortOrder" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Reflections_FamilyId_CreatedAt",
                table: "Reflections",
                columns: new[] { "FamilyId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_Reflections_QuestionId",
                table: "Reflections",
                column: "QuestionId");

            migrationBuilder.CreateIndex(
                name: "IX_Reflections_UnitId",
                table: "Reflections",
                column: "UnitId");

            migrationBuilder.CreateIndex(
                name: "IX_SafetyRules_PrincipleId",
                table: "SafetyRules",
                column: "PrincipleId");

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
                name: "QuestionOptions");

            migrationBuilder.DropTable(
                name: "Reflections");

            migrationBuilder.DropTable(
                name: "SanadCalls");

            migrationBuilder.DropTable(
                name: "UnitScriptures");

            migrationBuilder.DropTable(
                name: "SafetyRules");

            migrationBuilder.DropTable(
                name: "Questions");

            migrationBuilder.DropTable(
                name: "Families");

            migrationBuilder.DropTable(
                name: "ScriptureTexts");

            migrationBuilder.DropTable(
                name: "SafetyPrinciples");

            migrationBuilder.DropTable(
                name: "Units");
        }
    }
}
