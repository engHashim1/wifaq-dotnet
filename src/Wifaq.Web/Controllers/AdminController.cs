using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Wifaq.Web.Data;
using Wifaq.Web.Data.Entities;
using Wifaq.Web.Safety;

namespace Wifaq.Web.Controllers;

/// <summary>لوحة الإدارة متاحة من الجهاز نفسه فقط (localhost) — لا تُفتح من الشبكة.</summary>
public sealed class LocalOnlyAttribute : ActionFilterAttribute
{
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        if (!StatusController.IsLocal(context.HttpContext)) context.Result = new NotFoundResult();
    }
}

public sealed record UnitAccuracy(string UnitId, string Title, string Audience, int Lessons, int? Accuracy);
public sealed record CountRow(string Label, int Count);

public sealed class DashboardVm
{
    public int Families { get; init; }
    public int Lessons { get; init; }
    public int Reflections { get; init; }
    public int SanadCalls { get; init; }
    public int Violations { get; init; }
    public double? AvgDepth { get; init; }
    public int? AiShare { get; init; }
    public List<UnitAccuracy> Units { get; init; } = new();
    public List<CountRow> Skills { get; init; } = new();
    public List<CountRow> SanadSources { get; init; } = new();
    public List<Family> Recent { get; init; } = new();
}

public sealed record FamilyRow(Family F, int Lessons, int Xp, DateTime? LastLesson);

public sealed class FamilyVm
{
    public required Family F { get; init; }
    public List<LessonResult> Lessons { get; init; } = new();
    public List<Reflection> Reflections { get; init; } = new();
    public List<CountRow> Sanad { get; init; } = new();
    public int? AvgLatencyMs { get; init; }
}

public sealed class SafetyVm
{
    public List<(string Principle, string PrincipleName, string Rule, string Desc, int Count)> Rows { get; init; } = new();
    public List<GuardrailEvent> Recent { get; init; } = new();
}

/// <summary>صفحات الإدارة (Razor): الإحصاءات والأسر والمحتوى وسجل ضوابط سدايا.</summary>
[LocalOnly]
[Route("admin")]
public class AdminController(WifaqDbContext db) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var units = await db.Units.OrderBy(u => u.SortOrder).ToListAsync();
        var lessonStats = await db.LessonResults.Where(l => l.UnitId != null && l.Graded > 0)
            .GroupBy(l => l.UnitId!)
            .Select(g => new { UnitId = g.Key, N = g.Count(), C = g.Sum(x => x.Correct), G = g.Sum(x => x.Graded) })
            .ToListAsync();
        var reflections = db.Reflections.AsQueryable();
        var totalRefl = await reflections.CountAsync();
        var vm = new DashboardVm
        {
            Families = await db.Families.CountAsync(),
            Lessons = await db.LessonResults.CountAsync(),
            Reflections = totalRefl,
            SanadCalls = await db.SanadCalls.CountAsync(),
            Violations = await db.GuardrailEvents.CountAsync(),
            AvgDepth = await reflections.Where(r => r.Depth != null).AverageAsync(r => (double?)r.Depth),
            AiShare = totalRefl == 0 ? null : (int)Math.Round(100.0 * await reflections.CountAsync(r => r.UsedAi) / totalRefl),
            Units = units.Select(u =>
            {
                var s = lessonStats.FirstOrDefault(x => x.UnitId == u.Id);
                return new UnitAccuracy(u.Id, u.Title, u.Audience, s?.N ?? 0, s is null || s.G == 0 ? null : (int)Math.Round(100.0 * s.C / s.G));
            }).ToList(),
            Skills = (await reflections.Where(r => r.Skill != null).GroupBy(r => r.Skill!)
                .Select(g => new { g.Key, N = g.Count() }).ToListAsync()).Select(x => new CountRow(x.Key, x.N)).OrderByDescending(x => x.Count).ToList(),
            SanadSources = (await db.SanadCalls.GroupBy(s => s.Source)
                .Select(g => new { g.Key, N = g.Count() }).ToListAsync()).Select(x => new CountRow(x.Key, x.N)).OrderByDescending(x => x.Count).ToList(),
            Recent = await db.Families.OrderByDescending(f => f.LastSeenAt).Take(5).ToListAsync()
        };
        return View(vm);
    }

    [HttpGet("families")]
    public async Task<IActionResult> Families()
    {
        var rows = await db.Families.OrderByDescending(f => f.LastSeenAt)
            .Select(f => new FamilyRow(f, f.Lessons.Count, f.Lessons.Sum(l => (int?)l.Xp) ?? 0, f.Lessons.Max(l => (DateTime?)l.CompletedAt)))
            .ToListAsync();
        return View(rows);
    }

    [HttpGet("families/{id:int}")]
    public async Task<IActionResult> Family(int id)
    {
        var f = await db.Families.FindAsync(id);
        if (f is null) return NotFound();
        var vm = new FamilyVm
        {
            F = f,
            Lessons = await db.LessonResults.Include(l => l.Unit).Where(l => l.FamilyId == id).OrderByDescending(l => l.CompletedAt).ToListAsync(),
            Reflections = await db.Reflections.Where(r => r.FamilyId == id).OrderByDescending(r => r.CreatedAt).ToListAsync(),
            Sanad = (await db.SanadCalls.Where(s => s.FamilyId == id).GroupBy(s => s.Source).Select(g => new { g.Key, N = g.Count() }).ToListAsync())
                .Select(x => new CountRow(x.Key, x.N)).ToList(),
            AvgLatencyMs = (int?)await db.SanadCalls.Where(s => s.FamilyId == id && s.Source == "ai").AverageAsync(s => (double?)s.LatencyMs)
        };
        return View(vm);
    }

    /// <summary>حق الحذف: تُحذف الأسرة وكل نتائجها (Cascade)، وتبقى مخالفات سدايا بلا ربط بأسرة.</summary>
    [HttpPost("families/{id:int}/delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteFamily(int id)
    {
        var f = await db.Families.FindAsync(id);
        if (f is not null) { db.Families.Remove(f); await db.SaveChangesAsync(); }
        return RedirectToAction(nameof(Families));
    }

    [HttpGet("units")]
    public async Task<IActionResult> Units() =>
        View(await db.Units.Include(u => u.Questions).Include(u => u.Scriptures).OrderBy(u => u.SortOrder).ToListAsync());

    [HttpGet("units/{id}")]
    public async Task<IActionResult> UnitDetails(string id)
    {
        var u = await db.Units.Include(x => x.Questions).Include(x => x.Scriptures).ThenInclude(s => s.Scripture).FirstOrDefaultAsync(x => x.Id == id);
        return u is null ? NotFound() : View(u);
    }

    [HttpGet("safety")]
    public async Task<IActionResult> Safety()
    {
        var counts = await db.GuardrailEvents.GroupBy(e => new { e.PrincipleId, e.Rule }).Select(g => new { g.Key.PrincipleId, g.Key.Rule, N = g.Count() }).ToListAsync();
        var vm = new SafetyVm
        {
            Rows = Guardrails.Rules.Select(r => (r.Value.Principle, Guardrails.Principles[r.Value.Principle], r.Key, r.Value.Desc,
                counts.Where(c => c.Rule == r.Key).Sum(c => c.N))).ToList(),
            Recent = await db.GuardrailEvents.OrderByDescending(e => e.CreatedAt).Take(30).ToListAsync()
        };
        return View(vm);
    }
}
