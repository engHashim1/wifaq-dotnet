using System.Net;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wifaq.Web.Ai;
using Wifaq.Web.Data;
using Wifaq.Web.Knowledge;

namespace Wifaq.Web.Controllers;

/// <summary>GET /api/status — للعامة: هل يعمل فقط؛ والتفاصيل لمن على الجهاز نفسه.</summary>
[ApiController]
public class StatusController(LlmClient llm, KnowledgeBase kb, WifaqDbContext db) : ControllerBase
{
    /// <summary>طلب من الجهاز نفسه (لا عبر بروكسي). عنوان فارغ = اختبار داخل العملية نفسها.</summary>
    public static bool IsLocal(HttpContext ctx) =>
        !ctx.Request.Headers.ContainsKey("X-Forwarded-For") && (ctx.Connection.RemoteIpAddress is not { } ip || IPAddress.IsLoopback(ip));

    [HttpGet("/api/status")]
    public async Task<IActionResult> Get()
    {
        if (!IsLocal(HttpContext)) return Ok(new { ok = true, ready = true });
        bool dbOk;
        try { dbOk = await db.Database.CanConnectAsync(); } catch { dbOk = false; }
        return Ok(new
        {
            provider = "openrouter", model = LlmClient.Model, ready = llm.Configured,
            rag = new { passages = kb.Count, vectors = kb.Vectors, mode = KnowledgeBase.LocalEmbed ? "openrouter-embeddings" : "cloud-judge" },
            database = dbOk ? "connected" : "unavailable",
            families = dbOk ? await db.Families.CountAsync() : (int?)null
        });
    }
}
