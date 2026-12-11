using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wifaq.Web.Data;
using Wifaq.Web.Data.Entities;
using Xunit;

namespace Wifaq.Tests;

/// <summary>كل اختبارات قاعدة البيانات تتشارك قاعدة WifaqDb_Test واحدة، وتعمل بالتتابع.</summary>
[CollectionDefinition("db")]
public class DbCollection : ICollectionFixture<WifaqFactory>;

/// <summary>
/// اختبارات قاعدة البيانات نفسها (SQL Server حقيقي): كل قاعدة سلامة أو أمان في المخطط لها اختبار يثبت أن
/// القاعدة ترفض البيانات الخاطئة بنفسها — لا الكود فقط.
/// أرقام أخطاء SQL Server: 547 = قيد CHECK/FOREIGN KEY ، 2601/2627 = تكرار في قيد فريد ، 229/262 = صلاحية مرفوضة.
/// </summary>
[Collection("db")]
public class DatabaseTests(WifaqFactory factory)
{
    private (IServiceScope Scope, WifaqDbContext Db) Ctx()
    {
        _ = factory.Server; // يضمن تشغيل التطبيق (الترحيلات + البذر)
        var scope = factory.Services.CreateScope();
        return (scope, scope.ServiceProvider.GetRequiredService<WifaqDbContext>());
    }

    private static async Task<int> SqlError(WifaqDbContext db, string sql)
    {
        var e = await Assert.ThrowsAsync<SqlException>(() => db.Database.ExecuteSqlRawAsync(sql));
        return e.Number;
    }

    private static async Task<Family> NewFamily(WifaqDbContext db, string name = "اختبار")
    {
        var f = new Family { ChildName = name, ChildGender = "f", ChildAge = "10-12", ParentRole = "mother" };
        db.Families.Add(f);
        await db.SaveChangesAsync();
        return f;
    }

    [Fact]
    public async Task MigrationsAreFullyApplied()
    {
        var (s, db) = Ctx(); using var _ = s;
        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        var applied = (await db.Database.GetAppliedMigrationsAsync()).ToList();
        Assert.Contains(applied, m => m.EndsWith("_InitialCreate"));
        Assert.Contains(applied, m => m.EndsWith("_DatabaseObjects"));
    }

    [Fact]
    public async Task CheckConstraintsRejectInvalidValues()
    {
        var (s, db) = Ctx(); using var _ = s;
        Assert.Equal(547, await SqlError(db, "INSERT INTO Families (ChildName, ChildGender, ChildAge, ParentRole) VALUES (N'س', 'x', '10-12', 'father')"));
        Assert.Equal(547, await SqlError(db, "INSERT INTO Families (ChildName, ChildGender, ChildAge, ParentRole) VALUES (N'س', 'm', '99', 'father')"));
        Assert.Equal(547, await SqlError(db, "INSERT INTO Families (ChildName, ChildGender, ChildAge, ParentRole) VALUES (N'', 'm', '6-9', 'father')"));
        var f = await NewFamily(db);
        // الصحيح أكبر من المصحح
        Assert.Equal(547, await SqlError(db, $"INSERT INTO LessonResults (FamilyId, Who, Kind, Correct, Graded, Xp, LevelAfter, Failed) VALUES ({f.Id}, 'child', 'lesson', 6, 5, 10, 1, 0)"));
        // نوع درس غير معروف
        Assert.Equal(547, await SqlError(db, $"INSERT INTO LessonResults (FamilyId, Who, Kind, Correct, Graded, Xp, LevelAfter, Failed) VALUES ({f.Id}, 'child', 'hack', 1, 5, 10, 1, 0)"));
        // تأمل بلا سؤال وليس مولّدًا
        Assert.Equal(547, await SqlError(db, $"INSERT INTO Reflections (FamilyId, Who, IsGenerated, UsedAi) VALUES ({f.Id}, 'child', 0, 1)"));
        // عمق خارج ١–٣
        Assert.Equal(547, await SqlError(db, $"INSERT INTO Reflections (FamilyId, Who, IsGenerated, Depth, UsedAi) VALUES ({f.Id}, 'child', 1, 9, 1)"));
        // حديث بلا درجة صحة، ورابط غير آمن
        Assert.Equal(547, await SqlError(db, "INSERT INTO ScriptureTexts (Id, Kind, Text, Book, Chapter, Attribution, Url, Audience, MinAge) VALUES ('HE0', 'hadith', N'x', N'x', N'', N'', 'https://x', 'all', 0)"));
        Assert.Equal(547, await SqlError(db, "INSERT INTO ScriptureTexts (Id, Kind, Text, Book, Chapter, Attribution, Url, Audience, MinAge) VALUES ('Q0', 'verse', N'x', N'x', N'', N'', 'http://x', 'all', 0)"));
    }

    [Fact]
    public async Task OnlyOneCorrectOptionPerQuestion()
    {
        var (s, db) = Ctx(); using var _ = s;
        var wrong = await db.QuestionOptions.FirstAsync(o => o.QuestionId == "c0-1-1" && !o.IsCorrect);
        Assert.Equal(2601, await SqlError(db, $"UPDATE QuestionOptions SET IsCorrect = 1 WHERE Id = {wrong.Id}"));
        Assert.Equal(1, await db.QuestionOptions.CountAsync(o => o.QuestionId == "c0-1-1" && o.IsCorrect));
    }

    [Fact]
    public async Task ForeignKeysProtectReferences()
    {
        var (s, db) = Ctx(); using var _ = s;
        var f = await NewFamily(db);
        // وحدة غير موجودة
        Assert.Equal(547, await SqlError(db, $"INSERT INTO LessonResults (FamilyId, Who, Kind, UnitId, Correct, Graded, Xp, LevelAfter, Failed) VALUES ({f.Id}, 'child', 'lesson', 'zz', 1, 5, 10, 1, 0)"));
        // أسرة غير موجودة
        Assert.Equal(547, await SqlError(db, "INSERT INTO SanadCalls (FamilyId, Who, Phase, Source, Voice, LatencyMs) VALUES (999999, 'child', 'open', 'ai', 0, 10)"));
        // قاعدة سدايا غير معروفة في سجل التدقيق
        Assert.Equal(547, await SqlError(db, "INSERT INTO GuardrailEvents (RuleId, Endpoint, Field) VALUES ('made_up', 'x', 'y')"));
        // وحدة لها نتائج دروس لا تُحذف (RESTRICT): المحتوى المستخدم محمي
        db.LessonResults.Add(new LessonResult { FamilyId = f.Id, UnitId = "u2", Correct = 1, Graded = 2, Xp = 10, LevelAfter = 1 });
        await db.SaveChangesAsync();
        Assert.Equal(547, await SqlError(db, "DELETE FROM Units WHERE Id = 'u2'"));
    }

    [Fact]
    public async Task DeletingFamilyCascadesAndKeepsAnonymousAudit()
    {
        var (s, db) = Ctx(); using var _ = s;
        var f = await NewFamily(db);
        db.LessonResults.Add(new LessonResult { FamilyId = f.Id, UnitId = "u0", Correct = 3, Graded = 5, Xp = 40, LevelAfter = 1 });
        db.Reflections.Add(new Reflection { FamilyId = f.Id, QuestionId = "c0-1-o", UnitId = "u0", Depth = 2, UsedAi = true });
        db.SanadCalls.Add(new SanadCall { FamilyId = f.Id, Phase = "open", Source = "ai", LatencyMs = 900 });
        var ev = new GuardrailEvent { FamilyId = f.Id, RuleId = "harsh_discipline", Endpoint = "game.sanad", Field = "say" };
        db.GuardrailEvents.Add(ev);
        await db.SaveChangesAsync();

        await db.Families.Where(x => x.Id == f.Id).ExecuteDeleteAsync();

        Assert.Equal(0, await db.LessonResults.CountAsync(x => x.FamilyId == f.Id));
        Assert.Equal(0, await db.Reflections.CountAsync(x => x.FamilyId == f.Id));
        Assert.Equal(0, await db.SanadCalls.CountAsync(x => x.FamilyId == f.Id));
        var kept = await db.GuardrailEvents.AsNoTracking().SingleAsync(x => x.Id == ev.Id);
        Assert.Null(kept.FamilyId); // سجل التدقيق يبقى، بلا ربط بالأسرة المحذوفة
    }

    [Fact]
    public async Task ServerDefaultsAndUniquePublicId()
    {
        var (s, db) = Ctx(); using var _ = s;
        var f = await NewFamily(db);
        Assert.True(f.CreatedAt > DateTime.UtcNow.AddMinutes(-5)); // من SYSUTCDATETIME() في الخادم
        Assert.NotEqual(Guid.Empty, f.PublicId);
        var n = await SqlError(db, $"INSERT INTO Families (PublicId, ChildName, ChildGender, ChildAge, ParentRole) VALUES ('{f.PublicId}', N'نسخة', 'm', '6-9', 'father')");
        Assert.Contains(n, new[] { 2601, 2627 });
    }

    [Fact]
    public async Task ViewsAggregateInsideSqlServer()
    {
        var (s, db) = Ctx(); using var _ = s;
        var f = await NewFamily(db);
        db.LessonResults.AddRange(
            new LessonResult { FamilyId = f.Id, UnitId = "u1", Correct = 4, Graded = 5, Xp = 50, LevelAfter = 2 },
            new LessonResult { FamilyId = f.Id, UnitId = "u1", Correct = 3, Graded = 5, Xp = 40, LevelAfter = 2 });
        db.Reflections.AddRange(
            new Reflection { FamilyId = f.Id, QuestionId = "c1-1-o", UnitId = "u1", Depth = 2, UsedAi = true },
            new Reflection { FamilyId = f.Id, IsGenerated = true, UnitId = "u1", Depth = 3, UsedAi = true });
        await db.SaveChangesAsync();

        var sum = await db.FamilySummaries.SingleAsync(x => x.FamilyId == f.Id);
        Assert.Equal(2, sum.Lessons);
        Assert.Equal(90, sum.TotalXp);
        Assert.Equal(70, sum.AccuracyPercent);   // (4+3)/(5+5)
        Assert.Equal(2.5m, sum.AvgDepth);
        var unit = await db.UnitAccuracy.SingleAsync(x => x.UnitId == "u1");
        Assert.True(unit.Lessons >= 2);
    }

    [Fact]
    public async Task RetentionProcedureDeletesOnlyInactiveFamilies()
    {
        var (s, db) = Ctx(); using var _ = s;
        var old = await NewFamily(db, "قديمة");
        var fresh = await NewFamily(db, "حديثة");
        await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE Families SET CreatedAt = DATEADD(day, -200, SYSUTCDATETIME()), LastSeenAt = DATEADD(day, -200, SYSUTCDATETIME()) WHERE Id = {old.Id}");

        var deleted = new SqlParameter("@Deleted", System.Data.SqlDbType.Int) { Direction = System.Data.ParameterDirection.Output };
        await db.Database.ExecuteSqlRawAsync("EXEC dbo.usp_PurgeInactiveFamilies @Days, @Deleted OUTPUT", new SqlParameter("@Days", 90), deleted);

        Assert.True((int)deleted.Value >= 1);
        Assert.False(await db.Families.AnyAsync(x => x.Id == old.Id));
        Assert.True(await db.Families.AnyAsync(x => x.Id == fresh.Id));
        // مدة غير صالحة تُرفض داخل الإجراء نفسه
        Assert.Equal(50001, await SqlError(db, "DECLARE @d int; EXEC dbo.usp_PurgeInactiveFamilies 0, @d OUTPUT"));
    }

    [Fact]
    public async Task AppRoleHasLeastPrivilege()
    {
        var (s, db) = Ctx(); using var _ = s;
        await using var conn = new SqlConnection(db.Database.GetConnectionString());
        await conn.OpenAsync();

        async Task Run(string sql) { await using var c = new SqlCommand(sql, conn); await c.ExecuteNonQueryAsync(); }
        async Task<int> Denied(string sql) => (await Assert.ThrowsAsync<SqlException>(() => Run(sql))).Number;

        await Run("EXECUTE AS USER = 'wifaq_app_user';");
        try
        {
            // مسموح: القراءة، وإضافة أسرة وبياناتها، وحذف أسرة (مع الحذف المتتالي)، وتنفيذ إجراء الاحتفاظ
            await Run("SELECT COUNT(*) FROM dbo.Units; SELECT COUNT(*) FROM dbo.vw_FamilySummary;");
            await Run("""
                DECLARE @id int;
                INSERT INTO dbo.Families (ChildName, ChildGender, ChildAge, ParentRole) VALUES (N'صلاحيات', 'm', '6-9', 'father');
                SET @id = SCOPE_IDENTITY();
                INSERT INTO dbo.LessonResults (FamilyId, Who, Kind, Correct, Graded, Xp, LevelAfter, Failed) VALUES (@id, 'child', 'demo', 1, 3, 10, 1, 0);
                INSERT INTO dbo.GuardrailEvents (FamilyId, RuleId, Endpoint, Field) VALUES (@id, 'contact_info', 'game.sanad', 'say');
                DELETE FROM dbo.Families WHERE Id = @id;
                DECLARE @d int; EXEC dbo.usp_PurgeInactiveFamilies 3650, @d OUTPUT;
                """);

            // مرفوض: تعديل المحتوى، تعديل/حذف النتائج وسجل التدقيق، وأي تغيير في البنية
            Assert.Equal(229, await Denied("INSERT INTO dbo.Units (Id, Title, Description, Color, Audience, SortOrder) VALUES ('zz', N'x', N'x', 'x', 'child', 99)"));
            Assert.Equal(229, await Denied("UPDATE dbo.Questions SET Text = N'x'"));
            Assert.Equal(229, await Denied("DELETE FROM dbo.ScriptureTexts"));
            Assert.Equal(229, await Denied("UPDATE dbo.LessonResults SET Xp = 9999"));
            Assert.Equal(229, await Denied("DELETE FROM dbo.GuardrailEvents"));
            Assert.Equal(229, await Denied("UPDATE dbo.SafetyRules SET Description = N'x'"));
            Assert.Contains(await Denied("CREATE TABLE dbo.Evil (Id int)"), new[] { 262, 2760 });
            Assert.Contains(await Denied("DROP TABLE dbo.Families"), new[] { 3701, 229 });
        }
        finally { await Run("REVERT;"); }
    }

    [Fact]
    public async Task SqlInjectionIsStoredAsPlainText()
    {
        var (s, db) = Ctx(); using var _ = s;
        var http = factory.CreateClient();
        const string evil = "x'); DROP TABLE Families;--";
        var r = await http.PostAsJsonAsync("/api/families", new JsonObject { ["name"] = evil, ["gender"] = "m", ["age"] = "6-9", ["role"] = "father" });
        r.EnsureSuccessStatusCode();
        var id = Guid.Parse(JsonNode.Parse(await r.Content.ReadAsStringAsync())!["id"]!.GetValue<string>());
        var stored = await db.Families.AsNoTracking().SingleAsync(f => f.PublicId == id);
        Assert.Equal(evil[..24], stored.ChildName); // نص عادي مقصوص لحد العمود، لا أمر SQL
        Assert.True(await db.Families.AnyAsync());   // الجدول ما زال موجودًا
    }
}
