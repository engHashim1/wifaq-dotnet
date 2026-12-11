using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Wifaq.Web.Data.Migrations
{
    /// <summary>
    /// كائنات SQL لا يولّدها EF تلقائيًا: عرضان (Views)، وإجراء مخزّن لسياسة الاحتفاظ بالبيانات،
    /// ودور بأقل صلاحيات لحساب التطبيق في الإنتاج.
    /// </summary>
    public partial class DatabaseObjects : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // ---------- العروض ----------
            migrationBuilder.Sql("""
                CREATE OR ALTER VIEW dbo.vw_UnitAccuracy AS
                SELECT u.Id AS UnitId, u.Title, u.Audience, u.SortOrder,
                       COUNT(l.Id) AS Lessons,
                       CAST(ROUND(100.0 * SUM(CAST(l.Correct AS int)) / NULLIF(SUM(CAST(l.Graded AS int)), 0), 0) AS int) AS AccuracyPercent
                FROM dbo.Units AS u
                LEFT JOIN dbo.LessonResults AS l ON l.UnitId = u.Id AND l.Graded > 0
                GROUP BY u.Id, u.Title, u.Audience, u.SortOrder;
                """);

            migrationBuilder.Sql("""
                CREATE OR ALTER VIEW dbo.vw_FamilySummary AS
                SELECT f.Id AS FamilyId, f.ChildName, f.ChildGender, f.ChildAge, f.ParentRole, f.CreatedAt, f.LastSeenAt,
                       ISNULL(l.Lessons, 0) AS Lessons, ISNULL(l.TotalXp, 0) AS TotalXp, l.AccuracyPercent, r.AvgDepth, l.LastLessonAt
                FROM dbo.Families AS f
                OUTER APPLY (
                    SELECT COUNT(*) AS Lessons, SUM(x.Xp) AS TotalXp,
                           CAST(ROUND(100.0 * SUM(CAST(x.Correct AS int)) / NULLIF(SUM(CAST(x.Graded AS int)), 0), 0) AS int) AS AccuracyPercent,
                           MAX(x.CompletedAt) AS LastLessonAt
                    FROM dbo.LessonResults AS x WHERE x.FamilyId = f.Id) AS l
                OUTER APPLY (
                    SELECT CAST(AVG(CAST(y.Depth AS decimal(4, 2))) AS decimal(3, 2)) AS AvgDepth
                    FROM dbo.Reflections AS y WHERE y.FamilyId = f.Id AND y.Depth IS NOT NULL) AS r;
                """);

            // ---------- سياسة الاحتفاظ: حذف الأسر غير النشطة (يُحذف كل ما يتبعها بالحذف المتتالي) ----------
            migrationBuilder.Sql("""
                CREATE OR ALTER PROCEDURE dbo.usp_PurgeInactiveFamilies
                    @Days int,
                    @Deleted int OUTPUT
                AS
                BEGIN
                    SET NOCOUNT ON;
                    SET XACT_ABORT ON;
                    IF @Days IS NULL OR @Days < 1
                        THROW 50001, N'@Days must be 1 or more', 1;
                    BEGIN TRANSACTION;
                        DELETE FROM dbo.Families WHERE LastSeenAt < DATEADD(day, -@Days, SYSUTCDATETIME());
                        SET @Deleted = @@ROWCOUNT;
                    COMMIT TRANSACTION;
                END
                """);

            // ---------- أقل صلاحيات: دور حساب التطبيق ----------
            // يقرأ كل شيء، ويكتب في بيانات الاستخدام فقط. لا يعدّل المحتوى ولا المرجعيات،
            // ولا يعدّل أو يحذف نتائج الدروس وسجل التدقيق (للإضافة فقط)، ولا يملك أي صلاحية DDL.
            migrationBuilder.Sql("IF DATABASE_PRINCIPAL_ID(N'wifaq_app') IS NULL CREATE ROLE wifaq_app;");
            migrationBuilder.Sql("GRANT SELECT ON SCHEMA::dbo TO wifaq_app;");
            migrationBuilder.Sql("GRANT INSERT, UPDATE, DELETE ON dbo.Families TO wifaq_app;");
            migrationBuilder.Sql("GRANT INSERT ON dbo.LessonResults TO wifaq_app;");
            migrationBuilder.Sql("GRANT INSERT ON dbo.Reflections TO wifaq_app;");
            migrationBuilder.Sql("GRANT INSERT ON dbo.SanadCalls TO wifaq_app;");
            migrationBuilder.Sql("GRANT INSERT ON dbo.GuardrailEvents TO wifaq_app;");
            migrationBuilder.Sql("GRANT EXECUTE ON dbo.usp_PurgeInactiveFamilies TO wifaq_app;");
            // مستخدم بلا تسجيل دخول لاختبار الصلاحيات (EXECUTE AS USER)، ويُربط بحساب الخدمة في الإنتاج
            migrationBuilder.Sql("IF DATABASE_PRINCIPAL_ID(N'wifaq_app_user') IS NULL CREATE USER wifaq_app_user WITHOUT LOGIN;");
            migrationBuilder.Sql("ALTER ROLE wifaq_app ADD MEMBER wifaq_app_user;");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("IF DATABASE_PRINCIPAL_ID(N'wifaq_app_user') IS NOT NULL DROP USER wifaq_app_user;");
            migrationBuilder.Sql("IF DATABASE_PRINCIPAL_ID(N'wifaq_app') IS NOT NULL DROP ROLE wifaq_app;");
            migrationBuilder.Sql("DROP PROCEDURE IF EXISTS dbo.usp_PurgeInactiveFamilies;");
            migrationBuilder.Sql("DROP VIEW IF EXISTS dbo.vw_FamilySummary;");
            migrationBuilder.Sql("DROP VIEW IF EXISTS dbo.vw_UnitAccuracy;");
        }
    }
}
