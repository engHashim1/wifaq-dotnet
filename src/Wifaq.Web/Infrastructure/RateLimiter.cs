namespace Wifaq.Web.Infrastructure;

/// <summary>
/// حد بسيط للطلبات لكل عنوان IP في نافذة ١٠ دقائق (منقول من lib/http.js).
/// خلف بروكسي يُؤخذ أول عنوان في X-Forwarded-For.
/// </summary>
public class RateLimiter
{
    private readonly Dictionary<string, Queue<long>> _hits = new();
    private readonly object _lock = new();
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(10);

    public static string ClientIp(HttpContext ctx)
    {
        var fwd = ctx.Request.Headers["X-Forwarded-For"].ToString();
        var first = fwd.Split(',')[0].Trim();
        return first.Length > 0 ? first : ctx.Connection.RemoteIpAddress?.ToString() ?? "x";
    }

    /// <summary>هل تجاوز هذا العنوان الحد؟ (كل استدعاء يُحسب طلبًا)</summary>
    public bool Limited(HttpContext ctx, int max)
    {
        var key = ClientIp(ctx) + ":" + max;
        var now = Environment.TickCount64;
        lock (_lock)
        {
            if (!_hits.TryGetValue(key, out var q)) _hits[key] = q = new Queue<long>();
            while (q.Count > 0 && now - q.Peek() >= Window.TotalMilliseconds) q.Dequeue();
            q.Enqueue(now);
            if (_hits.Count > 10_000) foreach (var k in _hits.Where(kv => kv.Value.Count == 0).Select(kv => kv.Key).ToList()) _hits.Remove(k);
            return q.Count > max;
        }
    }
}
