using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wifaq.Web.Core;
using Wifaq.Web.Data;
using Wifaq.Web.Data.Entities;
using Wifaq.Web.Infrastructure;

namespace Wifaq.Web.Controllers;

/// <summary>تسجيل الأسرة ونتائج الدروس في قاعدة البيانات المحلية — أرقام فقط، لا نصوص.</summary>
[ApiController]
public class FamiliesController(WifaqDbContext db, RateLimiter limiter) : ControllerBase
{
    /// <summary>POST /api/families {name, gender, age, role} ← {id}</summary>
    [HttpPost("/api/families")]
    [RequestSizeLimit(4_000)]
    public async Task<IActionResult> Create([FromBody] JsonObject? body)
    {
        if (limiter.Limited(HttpContext, 30)) return StatusCode(429, new { error = "rate_limited" });
        var s = Setup.Sanitize(body);
        var f = new Family { ChildName = s.Name, ChildGender = s.Gender, ChildAge = s.Age, ParentRole = s.Role };
        db.Families.Add(f);
        await db.SaveChangesAsync();
        return Ok(new { id = f.PublicId });
    }

    /// <summary>POST /api/progress {familyId, who, kind, unit, node, correct, graded, xp, level, failed}</summary>
    [HttpPost("/api/progress")]
    [RequestSizeLimit(4_000)]
    public async Task<IActionResult> Progress([FromBody] JsonObject? body)
    {
        if (limiter.Limited(HttpContext, 300)) return StatusCode(429, new { error = "rate_limited" });
        if (body is null || !Guid.TryParse(Js.AsString(body["familyId"]), out var fid)) return BadRequest(new { error = "bad_request" });
        var family = await db.Families.FirstOrDefaultAsync(f => f.PublicId == fid);
        if (family is null) return NotFound(new { error = "not_found" });

        int Int(string k, int min, int max) { var d = Js.Number(body[k]); return double.IsNaN(d) ? min : (int)Math.Clamp(Math.Round(d), min, max); }
        var kind = Js.AsString(body["kind"]) is "lesson" or "placement" or "demo" or "fam" ? Js.Str(body["kind"]) : "lesson";
        var unitId = Js.AsString(body["unit"]);
        if (unitId is not null && !await db.Units.AnyAsync(u => u.Id == unitId)) unitId = null;
        var graded = Int("graded", 0, 100);
        family.LastSeenAt = DateTime.UtcNow;
        db.LessonResults.Add(new LessonResult
        {
            FamilyId = family.Id, Who = Js.AsString(body["who"]) == "parent" ? "parent" : "child", Kind = kind, UnitId = unitId,
            Node = body["node"] is null ? null : (byte)Int("node", 0, 100), Correct = (byte)Math.Min(Int("correct", 0, 100), graded), Graded = (byte)graded,
            Xp = Int("xp", 0, 10_000), LevelAfter = (byte)Int("level", 0, 3), Failed = Js.Truthy(body["failed"])
        });
        await db.SaveChangesAsync();
        return Ok(new { ok = true });
    }
}
