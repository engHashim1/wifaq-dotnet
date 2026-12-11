// وِفاق — نسخة ASP.NET Core (C#) مع قاعدة بيانات SQL Server محلية.
// التشغيل: dotnet run --project src/Wifaq.Web   ثم افتح http://localhost:3000
// المفاتيح السرية في ملف .env (لا يُرفع إلى GitHub) — انظر .env.example
using Microsoft.EntityFrameworkCore;
using Wifaq.Web.Ai;
using Wifaq.Web.Core;
using Wifaq.Web.Data;
using Wifaq.Web.Infrastructure;
using Wifaq.Web.Knowledge;

var builder = WebApplication.CreateBuilder(args);
var envFile = Env.Get("WIFAQ_NO_DOTENV") is null ? Env.Load(builder.Environment.ContentRootPath) : null; // الاختبارات تعمل بلا مفاتيح
builder.WebHost.UseUrls(Env.Get("ASPNETCORE_URLS") ?? $"http://localhost:{Env.Get("PORT", "3000")}");

var dataDir = Path.Combine(AppContext.BaseDirectory, "Data");
var connection = builder.Configuration.GetConnectionString("Wifaq")
    ?? @"Server=(localdb)\MSSQLLocalDB;Database=WifaqDb;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=True";

builder.Services.AddControllersWithViews();
builder.Services.AddHttpClient();
builder.Services.AddDbContext<WifaqDbContext>(o => o.UseSqlServer(connection));

// الخدمات: كائن واحد لكل تطبيق (البيانات تُحمَّل مرة واحدة في الذاكرة)
builder.Services.AddSingleton(new GameBank(Path.Combine(dataDir, "Seed")));
builder.Services.AddSingleton<GameAi>();
builder.Services.AddSingleton<RateLimiter>();
builder.Services.AddSingleton(sp => new LlmClient(sp.GetRequiredService<IHttpClientFactory>().CreateClient("llm"), sp.GetRequiredService<ILogger<LlmClient>>()));
builder.Services.AddSingleton(sp => new VoiceService(sp.GetRequiredService<IHttpClientFactory>().CreateClient("voice"), sp.GetRequiredService<LlmClient>(),
    sp.GetRequiredService<ILogger<VoiceService>>(), sp.GetRequiredService<IWebHostEnvironment>()));
builder.Services.AddSingleton(sp => new KnowledgeBase(Path.Combine(dataDir, "Kb"), sp.GetRequiredService<LlmClient>(), sp.GetRequiredService<ILogger<KnowledgeBase>>()));
builder.Services.AddSingleton(sp => new UnitRefs(Path.Combine(dataDir, "Kb"), sp.GetRequiredService<GameBank>(), sp.GetRequiredService<ILogger<UnitRefs>>()));
builder.Services.AddSingleton<RagPrompt>();
builder.Services.AddSingleton<Scripture>();

var app = builder.Build();
var log = app.Logger;

// ترويسات أمان لكل الردود، وسياسة المحتوى (CSP) لصفحة اللعبة: لا سكربتات إلا من الموقع نفسه، والخطوط من Google فقط
app.Use(async (ctx, next) =>
{
    var h = ctx.Response.Headers;
    h["X-Content-Type-Options"] = "nosniff";
    h["X-Frame-Options"] = "DENY";
    h["Referrer-Policy"] = "strict-origin-when-cross-origin";
    h["Permissions-Policy"] = "microphone=(self), camera=(), geolocation=(), payment=(), usb=()";
    h["Cross-Origin-Opener-Policy"] = "same-origin";
    await next();
});

const string Csp = "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; font-src 'self' https://fonts.gstatic.com; " +
                   "img-src 'self' data: blob:; media-src 'self' data: blob:; connect-src 'self'; object-src 'none'; base-uri 'self'; form-action 'self'; frame-ancestors 'none'";

// الموقع هو لعبة وِفاق: / ← /play
app.MapGet("/", () => Results.Redirect("/play"));
app.MapGet("/play", async ctx =>
{
    ctx.Response.Headers.ContentSecurityPolicy = Csp;
    ctx.Response.Headers.CacheControl = "no-cache";
    ctx.Response.ContentType = "text/html; charset=utf-8";
    await ctx.Response.SendFileAsync(Path.Combine(app.Environment.WebRootPath, "play.html"));
});
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = c => c.Context.Response.Headers.CacheControl = "no-cache" // كي يصل أي إصلاح فورًا
});
app.MapControllers();

// قاعدة البيانات: تطبيق الترحيلات (Migrations) ثم بذر المحتوى — إن لم تتوفر تعمل اللعبة بدون تسجيل
using (var scope = app.Services.CreateScope())
{
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<WifaqDbContext>();
        // الترحيلات في مجلد Migrations (dotnet ef migrations add ...)؛ إن لم توجد يُنشأ المخطط مباشرة من النموذج
        if (db.Database.GetMigrations().Any()) await db.Database.MigrateAsync();
        else await db.Database.EnsureCreatedAsync();
        await DbSeeder.SeedAsync(db, app.Services.GetRequiredService<GameBank>(), app.Services.GetRequiredService<UnitRefs>(), log);
        log.LogInformation("قاعدة البيانات جاهزة ✓ ({Db})", db.Database.GetDbConnection().Database);
    }
    catch (Exception e)
    {
        log.LogWarning("تعذّر الاتصال بقاعدة البيانات ({Msg}). اللعبة تعمل، لكن بلا تسجيل. تأكد من SQL Server LocalDB: sqllocaldb start MSSQLLocalDB", e.Message);
    }
}

var kb = app.Services.GetRequiredService<KnowledgeBase>();
var llm = app.Services.GetRequiredService<LlmClient>();
app.Lifetime.ApplicationStarted.Register(() =>
{
    foreach (var url in app.Urls) log.LogInformation("وفاق يعمل على {Url}  — لوحة الإدارة: {Url}/admin", url, url);
    log.LogInformation(envFile is null ? "تنبيه: لم يُعثر على ملف .env" : "الإعدادات من {File}", envFile);
    log.LogInformation("المكتبة: {N} مقطعًا، متجهات {V} — مطابقة الأحاديث: {Mode}", kb.Count, kb.Vectors, KnowledgeBase.LocalEmbed ? "متجهات bge-m3" : "حَكَم سحابي");
    log.LogInformation(llm.Configured ? "المزوّد: OpenRouter ({Model}) ✓" : "تنبيه: لم يُضبط OPENROUTER_API_KEY — الردود الاحتياطية الثابتة فقط", LlmClient.Model);
});

app.Run();

/// <summary>ليتمكن مشروع الاختبارات من تشغيل التطبيق في الذاكرة.</summary>
public partial class Program;
