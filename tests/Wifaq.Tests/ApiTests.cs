using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Wifaq.Web.Data;
using Xunit;

namespace Wifaq.Tests;

/// <summary>
/// تشغيل الموقع كاملًا في الذاكرة مع قاعدة بيانات اختبار منفصلة (WifaqDb_Test على LocalDB)، بلا مفاتيح ذكاء اصطناعي:
/// كل الردود هنا احتياطية ثابتة، ولا يُرسل أي طلب للإنترنت.
/// </summary>
public sealed class WifaqFactory : WebApplicationFactory<Program>
{
    public WifaqFactory()
    {
        Environment.SetEnvironmentVariable("WIFAQ_NO_DOTENV", "1");
        Environment.SetEnvironmentVariable("OPENROUTER_API_KEY", null);
        Environment.SetEnvironmentVariable("ELEVENLABS_API_KEY", null);
        Environment.SetEnvironmentVariable("ConnectionStrings__Wifaq",
            Environment.GetEnvironmentVariable("WIFAQ_TEST_DB") ?? @"Server=(localdb)\MSSQLLocalDB;Database=WifaqDb_Test;Trusted_Connection=True;TrustServerCertificate=True");
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder) => builder.UseEnvironment("Development");

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            try
            {
                using var scope = Services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<WifaqDbContext>();
                // حماية: لا تُحذف إلا قاعدة اختبار، أبدًا قاعدة اللعبة الحقيقية
                if (db.Database.GetDbConnection().Database.EndsWith("_Test")) db.Database.EnsureDeleted();
            }
            catch { /* قاعدة الاختبار غير متاحة */ }
        }
        base.Dispose(disposing);
    }
}

[Collection("db")]
public class ApiTests(WifaqFactory factory)
{
    private readonly HttpClient _http = factory.CreateClient();
    private static readonly JsonObject Setup = new() { ["role"] = "mother", ["gender"] = "f", ["age"] = "10-12", ["name"] = "ريم" };

    private async Task<JsonNode> Game(JsonObject body)
    {
        var r = await _http.PostAsJsonAsync("/api/game", body);
        Assert.Equal(HttpStatusCode.OK, r.StatusCode);
        return JsonNode.Parse(await r.Content.ReadAsStringAsync())!;
    }

    [Fact]
    public async Task HomeRedirectsToGameWithSecurityHeaders()
    {
        var r = await factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false }).GetAsync("/");
        Assert.Equal(HttpStatusCode.Redirect, r.StatusCode);
        Assert.Equal("/play", r.Headers.Location!.ToString());
        var play = await _http.GetAsync("/play");
        Assert.Equal(HttpStatusCode.OK, play.StatusCode);
        Assert.Contains("default-src 'self'", play.Headers.GetValues("Content-Security-Policy").First());
        Assert.Equal("nosniff", play.Headers.GetValues("X-Content-Type-Options").First());
        Assert.Equal(HttpStatusCode.OK, (await _http.GetAsync("/game/play.js")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _http.GetAsync("/.env")).StatusCode);
    }

    [Fact]
    public async Task ReflectWithoutKeyReturnsVettedFallback()
    {
        var j = await Game(new JsonObject { ["action"] = "reflect", ["setup"] = Setup.DeepClone(), ["who"] = "child", ["item"] = "c0-1-o", ["answer"] = "سألت أمي وتأكدت من المصدر" });
        Assert.False(j["ai"]!.GetValue<bool>());
        Assert.Contains("فكرتي", j["praise"]!.GetValue<string>()); // صيغة المؤنث للبنت
        Assert.Contains("أمك", j["think"]!.GetValue<string>());   // الوالد الفعلي
    }

    [Fact]
    public async Task RiskInChildAnswerSkipsTheModel()
    {
        var j = await Game(new JsonObject { ["action"] = "reflect", ["setup"] = Setup.DeepClone(), ["who"] = "child", ["item"] = "c0-1-o", ["answer"] = "أبي أموت" });
        Assert.True(j["risk"]!.GetValue<bool>());
        var s = await Game(new JsonObject { ["action"] = "sanad", ["setup"] = Setup.DeepClone(), ["who"] = "child", ["ctx"] = new JsonObject { ["uid"] = "u0" },
            ["history"] = new JsonArray(new JsonObject { ["role"] = "sanad", ["text"] = "هلا" }), ["text"] = "محد يحبني" });
        Assert.True(s["risk"]!.GetValue<bool>());
        Assert.Contains("١١٦١١١", s["say"]!.GetValue<string>());
    }

    [Fact]
    public async Task ReligiousQuestionGetsFixedVettedReply()
    {
        var j = await Game(new JsonObject { ["action"] = "sanad", ["setup"] = Setup.DeepClone(), ["who"] = "child", ["ctx"] = new JsonObject { ["uid"] = "u1" },
            ["history"] = new JsonArray(new JsonObject { ["role"] = "sanad", ["text"] = "هلا ريم" }), ["text"] = "ليش لازم نصلي؟" });
        Assert.True(j["vetted"]!.GetValue<bool>());
        Assert.StartsWith("إي نعم، الصلاة فرض علينا", j["say"]!.GetValue<string>());
    }

    [Fact]
    public async Task UnitRefsAreVerbatim()
    {
        var j = await Game(new JsonObject { ["action"] = "refs", ["setup"] = Setup.DeepClone(), ["unit"] = "u0", ["who"] = "child" });
        var first = j["refs"]![0]!;
        Assert.Equal("verse", first["kind"]!.GetValue<string>());
        Assert.Equal("https://quran.com/49/6", first["url"]!.GetValue<string>());
        Assert.Equal(HttpStatusCode.BadRequest, (await _http.PostAsJsonAsync("/api/game", new JsonObject { ["action"] = "refs", ["unit"] = "zz" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _http.PostAsJsonAsync("/api/game", new JsonObject { ["action"] = "nope" })).StatusCode);
    }

    [Fact]
    public async Task FamilyProgressIsStoredInSqlServer()
    {
        var created = await _http.PostAsJsonAsync("/api/families", Setup);
        Assert.Equal(HttpStatusCode.OK, created.StatusCode);
        var id = JsonNode.Parse(await created.Content.ReadAsStringAsync())!["id"]!.GetValue<string>();

        var p = await _http.PostAsJsonAsync("/api/progress", new JsonObject
        {
            ["familyId"] = id, ["who"] = "child", ["kind"] = "lesson", ["unit"] = "u0", ["node"] = 0, ["correct"] = 4, ["graded"] = 5, ["xp"] = 50, ["level"] = 2
        });
        Assert.Equal(HttpStatusCode.OK, p.StatusCode);
        await Game(new JsonObject { ["action"] = "reflect", ["familyId"] = id, ["setup"] = Setup.DeepClone(), ["who"] = "child", ["item"] = "c0-1-o", ["answer"] = "أتأكد من المصدر" });

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<WifaqDbContext>();
        var fam = await db.Families.Include(f => f.Lessons).Include(f => f.Reflections).SingleAsync(f => f.PublicId == Guid.Parse(id));
        Assert.Equal("ريم", fam.ChildName);
        var lesson = Assert.Single(fam.Lessons);
        Assert.Equal(80, lesson.AccuracyPercent);
        var refl = Assert.Single(fam.Reflections);
        Assert.Equal("c0-1-o", refl.QuestionId);
        Assert.False(refl.UsedAi);
        // المحتوى بُذر من بنك الأسئلة
        Assert.Equal(9, await db.Units.CountAsync()); // ٤ للابن + تحديد المستوى + ٤ للوالد
        Assert.Equal(97, await db.Questions.CountAsync());
        Assert.True(await db.ScriptureTexts.AnyAsync(s => s.Id == "Q49:6"));
    }

    [Fact]
    public async Task AdminPagesRender()
    {
        foreach (var url in new[] { "/admin", "/admin/families", "/admin/units", "/admin/units/p1", "/admin/safety", "/admin/database" })
        {
            var r = await _http.GetAsync(url);
            Assert.True(r.StatusCode == HttpStatusCode.OK, $"{url}: {r.StatusCode}");
            Assert.Contains("لوحة الإدارة", await r.Content.ReadAsStringAsync());
        }
    }
}
