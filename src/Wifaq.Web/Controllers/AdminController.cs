using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Wifaq.Web.Data;
using Wifaq.Web.Data.Entities;

namespace Wifaq.Web.Controllers;

/// <summary>لوحة الإدارة متاحة من الجهاز نفسه فقط (localhost) — لا تُفتح من الشبكة.</summary>
public sealed class LocalOnlyAttribute : ActionFilterAttribute
{
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        if (!StatusController.IsLocal(context.HttpContext)) context.Result = new NotFoundResult();
    }
}

public sealed record CountRow(string Label, int Count);

/// <summary>نصوص العرض في لوحة الإدارة.</summary>
public static class AdminText
{
    private static readonly System.Text.RegularExpressions.Regex Child = new(@"\[([^|\[\]]*)\|([^\[\]]*)\]");
    private static readonly System.Text.RegularExpressions.Regex Parent = new(@"\{\{([^|{}]*)\|([^{}]*)\}\}");

    /// <summary>صيغة محايدة لنص فيه قوالب الجنس: [ابني|ابنتي] ← ابني/ابنتي ، {C} ← الابن.</summary>
    public static string Plain(string s) =>
        Parent.Replace(Child.Replace(s, m => m.Groups[1].Value.Length > 0 && m.Groups[2].Value.Length > 0 ? $"{m.Groups[1].Value}/{m.Groups[2].Value}" : m.Groups[1].Value), m => m.Groups[1].Value)
            .Replace("{C}", "الابن").Replace("{P}", "الوالد");

    public static string Source(string s) => s switch
    {
        "ai" => "الذكاء الاصطناعي", "fallback" => "رد احتياطي ثابت", "scripture" => "نص شرعي من المكتبة",
        "vetted" => "رد ديني ثابت موثّق", "risk" => "دعم عند إشارة أذى", "silent" => "مقطع صامت", _ => s
    };

    public static string Kind(string k) => k switch { "lesson" => "درس", "placement" => "تحديد المستوى", "demo" => "تجربة", "fam" => "تحدي الأسرة", _ => k };
}

public sealed class DashboardVm
{
    public int Families { get; init; }
    public int Lessons { get; init; }
    public int Reflections { get; init; }
    public int SanadCalls { get; init; }
    public int Violations { get; init; }
    public double? AvgDepth { get; init; }
    public int? AiShare { get; init; }
    public List<UnitAccuracyRow> Units { get; init; } = new();
    public List<CountRow> Skills { get; init; } = new();
    public List<CountRow> SanadSources { get; init; } = new();
    public List<FamilySummaryRow> Recent { get; init; } = new();
}

public sealed class FamilyVm
{
    public required Family F { get; init; }
    public FamilySummaryRow? Summary { get; init; }
    public List<LessonResult> Lessons { get; init; } = new();
    public List<Reflection> Reflections { get; init; } = new();
    public List<CountRow> Sanad { get; init; } = new();
    public int? AvgLatencyMs { get; init; }
}

public sealed class SafetyVm
{
    public List<(string PrincipleName, string Rule, string Desc, int Count)> Rows { get; init; } = new();
    public List<GuardrailEvent> Recent { get; init; } = new();
}

// صفوف فهرس النظام (sys.*) لصفحة «قاعدة البيانات»
public sealed record TableInfo(string Name, long RowCount, int Columns, int ForeignKeys, int CheckConstraints, int Indexes);
public sealed record ConstraintInfo(string TableName, string Name, string Kind, string Definition);
public sealed record IndexInfo(string TableName, string Name, bool IsUnique, string Columns, string? FilterDefinition);
public sealed record ObjectInfo(string Name, string Kind);
public sealed record PermissionInfo(string Principal, string Permission, string State, string ObjectName);
public sealed record MigrationInfo(string MigrationId, string ProductVersion);

public sealed class DatabaseVm
{
    public string Server { get; init; } = "";
    public string Database { get; init; } = "";
    public List<TableInfo> Tables { get; init; } = new();
    public List<ConstraintInfo> Constraints { get; init; } = new();
    public List<IndexInfo> Indexes { get; init; } = new();
    public List<ObjectInfo> Objects { get; init; } = new();
    public List<PermissionInfo> Permissions { get; init; } = new();
    public List<MigrationInfo> Migrations { get; init; } = new();
    public string? Message { get; init; }
}

/// <summary>صفحات الإدارة (Razor): الإحصاءات، الأسر، المحتوى، ضوابط سدايا، وبنية قاعدة البيانات.</summary>
[LocalOnly]
[Route("admin")]
public class AdminController(WifaqDbContext db) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var totalRefl = await db.Reflections.CountAsync();
        var vm = new DashboardVm
        {
            Families = await db.Families.CountAsync(),
            Lessons = await db.LessonResults.CountAsync(),
            Reflections = totalRefl,
            SanadCalls = await db.SanadCalls.CountAsync(),
            Violations = await db.GuardrailEvents.CountAsync(),
            AvgDepth = await db.Reflections.Where(r => r.Depth != null).AverageAsync(r => (double?)r.Depth),
            AiShare = totalRefl == 0 ? null : (int)Math.Round(100.0 * await db.Reflections.CountAsync(r => r.UsedAi) / totalRefl),
            // من العرض vw_UnitAccuracy (التجميع يتم داخل SQL Server)
            Units = await db.UnitAccuracy.Where(u => u.UnitId != "pl").OrderBy(u => u.SortOrder).ToListAsync(),
            Skills = (await db.Reflections.Where(r => r.Skill != null).GroupBy(r => r.Skill!)
                .Select(g => new { g.Key, N = g.Count() }).ToListAsync()).Select(x => new CountRow(x.Key, x.N)).OrderByDescending(x => x.Count).ToList(),
            SanadSources = (await db.SanadCalls.GroupBy(s => s.Source)
                .Select(g => new { g.Key, N = g.Count() }).ToListAsync()).Select(x => new CountRow(x.Key, x.N)).OrderByDescending(x => x.Count).ToList(),
            Recent = await db.FamilySummaries.OrderByDescending(f => f.LastSeenAt).Take(5).ToListAsync()
        };
        return View(vm);
    }

    [HttpGet("families")]
    public async Task<IActionResult> Families() =>
        View(await db.FamilySummaries.OrderByDescending(f => f.LastSeenAt).ToListAsync());

    [HttpGet("families/{id:int}")]
    public async Task<IActionResult> Family(int id)
    {
        var f = await db.Families.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (f is null) return NotFound();
        var vm = new FamilyVm
        {
            F = f,
            Summary = await db.FamilySummaries.FirstOrDefaultAsync(s => s.FamilyId == id),
            Lessons = await db.LessonResults.AsNoTracking().Include(l => l.Unit).Where(l => l.FamilyId == id).OrderByDescending(l => l.CompletedAt).ToListAsync(),
            Reflections = await db.Reflections.AsNoTracking().Include(r => r.Unit).Where(r => r.FamilyId == id).OrderByDescending(r => r.CreatedAt).ToListAsync(),
            Sanad = (await db.SanadCalls.Where(s => s.FamilyId == id).GroupBy(s => s.Source).Select(g => new { g.Key, N = g.Count() }).ToListAsync())
                .Select(x => new CountRow(x.Key, x.N)).ToList(),
            AvgLatencyMs = (int?)await db.SanadCalls.Where(s => s.FamilyId == id && s.Source == "ai").AverageAsync(s => (double?)s.LatencyMs)
        };
        return View(vm);
    }

    /// <summary>حق الحذف: تُحذف الأسرة وكل نتائجها (Cascade)، وتبقى مخالفات سدايا بلا ربط بأسرة (SET NULL).</summary>
    [HttpPost("families/{id:int}/delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteFamily(int id)
    {
        await db.Families.Where(f => f.Id == id).ExecuteDeleteAsync();
        return RedirectToAction(nameof(Families));
    }

    /// <summary>سياسة الاحتفاظ: الإجراء المخزّن usp_PurgeInactiveFamilies يحذف الأسر غير النشطة منذ عدد أيام.</summary>
    [HttpPost("families/purge"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Purge([FromForm] int days)
    {
        days = Math.Clamp(days, 1, 3650);
        var deleted = new SqlParameter("@Deleted", System.Data.SqlDbType.Int) { Direction = System.Data.ParameterDirection.Output };
        await db.Database.ExecuteSqlRawAsync("EXEC dbo.usp_PurgeInactiveFamilies @Days, @Deleted OUTPUT", new SqlParameter("@Days", days), deleted);
        TempData["Message"] = $"حُذفت {deleted.Value} أسرة لم تنشط منذ {days} يومًا.";
        return RedirectToAction(nameof(Families));
    }

    [HttpGet("units")]
    public async Task<IActionResult> Units() =>
        View(await db.Units.AsNoTracking().Include(u => u.Questions).Include(u => u.Scriptures).OrderBy(u => u.SortOrder).AsSplitQuery().ToListAsync());

    [HttpGet("units/{id}")]
    public async Task<IActionResult> UnitDetails(string id)
    {
        var u = await db.Units.AsNoTracking()
            .Include(x => x.Questions).ThenInclude(q => q.Options)
            .Include(x => x.Scriptures).ThenInclude(s => s.Scripture)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == id);
        return u is null ? NotFound() : View(u);
    }

    [HttpGet("safety")]
    public async Task<IActionResult> Safety()
    {
        var counts = await db.GuardrailEvents.GroupBy(e => e.RuleId).Select(g => new { g.Key, N = g.Count() }).ToListAsync();
        var rules = await db.SafetyRules.Include(r => r.Principle).OrderBy(r => r.PrincipleId).ThenBy(r => r.Id).ToListAsync();
        var vm = new SafetyVm
        {
            Rows = rules.Select(r => (r.Principle!.NameAr, r.Id, r.Description, counts.FirstOrDefault(c => c.Key == r.Id)?.N ?? 0)).ToList(),
            Recent = await db.GuardrailEvents.AsNoTracking().OrderByDescending(e => e.CreatedAt).Take(30).ToListAsync()
        };
        return View(vm);
    }

    /// <summary>بنية قاعدة البيانات مقروءة من فهارس النظام (sys.*) مباشرة: الجداول والقيود والفهارس والعروض والصلاحيات.</summary>
    [HttpGet("database")]
    public async Task<IActionResult> Database()
    {
        var conn = db.Database.GetDbConnection();
        var vm = new DatabaseVm
        {
            Server = conn.DataSource, Database = conn.Database,
            Tables = await db.Database.SqlQueryRaw<TableInfo>("""
                SELECT t.name AS Name,
                       CAST((SELECT SUM(p.rows) FROM sys.partitions p WHERE p.object_id = t.object_id AND p.index_id IN (0,1)) AS bigint) AS [RowCount],
                       (SELECT COUNT(*) FROM sys.columns c WHERE c.object_id = t.object_id) AS Columns,
                       (SELECT COUNT(*) FROM sys.foreign_keys f WHERE f.parent_object_id = t.object_id) AS ForeignKeys,
                       (SELECT COUNT(*) FROM sys.check_constraints k WHERE k.parent_object_id = t.object_id) AS CheckConstraints,
                       (SELECT COUNT(*) FROM sys.indexes i WHERE i.object_id = t.object_id AND i.index_id > 0) AS Indexes
                FROM sys.tables t WHERE t.is_ms_shipped = 0 ORDER BY t.name
                """).ToListAsync(),
            Constraints = await db.Database.SqlQueryRaw<ConstraintInfo>("""
                SELECT OBJECT_NAME(k.parent_object_id) COLLATE DATABASE_DEFAULT AS TableName, k.name COLLATE DATABASE_DEFAULT AS Name,
                       N'CHECK' COLLATE DATABASE_DEFAULT AS Kind, k.definition COLLATE DATABASE_DEFAULT AS Definition
                FROM sys.check_constraints k
                UNION ALL
                SELECT OBJECT_NAME(f.parent_object_id) COLLATE DATABASE_DEFAULT, f.name COLLATE DATABASE_DEFAULT, N'FOREIGN KEY' COLLATE DATABASE_DEFAULT,
                       (OBJECT_NAME(f.referenced_object_id) + N' — ON DELETE ' + REPLACE(f.delete_referential_action_desc, '_', ' ')) COLLATE DATABASE_DEFAULT
                FROM sys.foreign_keys f
                ORDER BY TableName, Kind, Name
                """).ToListAsync(),
            Indexes = await db.Database.SqlQueryRaw<IndexInfo>("""
                SELECT OBJECT_NAME(i.object_id) AS TableName, i.name AS Name, i.is_unique AS IsUnique,
                       STRING_AGG(c.name, N', ') WITHIN GROUP (ORDER BY ic.key_ordinal) AS Columns, i.filter_definition AS FilterDefinition
                FROM sys.indexes i
                JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id AND ic.is_included_column = 0
                JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
                JOIN sys.tables t ON t.object_id = i.object_id AND t.is_ms_shipped = 0
                WHERE i.index_id > 0
                GROUP BY i.object_id, i.name, i.is_unique, i.filter_definition
                ORDER BY TableName, Name
                """).ToListAsync(),
            Objects = await db.Database.SqlQueryRaw<ObjectInfo>("""
                SELECT o.name AS Name, CASE o.type WHEN 'V' THEN N'VIEW' WHEN 'P' THEN N'PROCEDURE' END AS Kind
                FROM sys.objects o WHERE o.type IN ('V','P') AND o.is_ms_shipped = 0 ORDER BY o.type DESC, o.name
                """).ToListAsync(),
            Permissions = await db.Database.SqlQueryRaw<PermissionInfo>("""
                SELECT pr.name AS Principal, pe.permission_name AS Permission, pe.state_desc AS State,
                       CASE pe.class WHEN 1 THEN OBJECT_NAME(pe.major_id) COLLATE DATABASE_DEFAULT
                                     WHEN 3 THEN (N'SCHEMA::' + SCHEMA_NAME(pe.major_id)) COLLATE DATABASE_DEFAULT
                                     ELSE N'DATABASE' COLLATE DATABASE_DEFAULT END AS ObjectName
                FROM sys.database_permissions pe JOIN sys.database_principals pr ON pr.principal_id = pe.grantee_principal_id
                WHERE pr.name = N'wifaq_app' ORDER BY ObjectName, Permission
                """).ToListAsync(),
            Migrations = await db.Database.SqlQueryRaw<MigrationInfo>("SELECT MigrationId, ProductVersion FROM dbo.__EFMigrationsHistory ORDER BY MigrationId").ToListAsync()
        };
        return View(vm);
    }
}
