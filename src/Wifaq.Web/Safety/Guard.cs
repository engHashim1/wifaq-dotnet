using System.Text.Json.Nodes;

namespace Wifaq.Web.Safety;

/// <summary>
/// تطبيق ضوابط سدايا على مخرجات الواجهات (منقول من lib/guard.js): يُفحص ما كتبه النموذج فقط،
/// والحقل المخالف يُستبدل بنصه الاحتياطي من نفس المسار. يُسجَّل المبدأ والقاعدة فقط، لا النص.
/// </summary>
public static class Guard
{
    private static JsonNode? Fill(JsonNode? v, JsonNode? fb, bool fbDefined)
    {
        if (v is null) return fbDefined ? fb?.DeepClone() : null;
        if (v is JsonObject o)
        {
            var res = new JsonObject();
            foreach (var (k, x) in o)
            {
                var fo = fb as JsonObject;
                res[k] = Fill(x, fo?[k], fo is not null && fo.ContainsKey(k));
            }
            return res;
        }
        return v.DeepClone();
    }

    /// <summary>fields: ما كتبه النموذج؛ fallback: نفس الشكل بالنصوص الاحتياطية.</summary>
    public static (JsonObject Fields, List<Violation> Violations) Apply(string where, JsonObject fields, JsonObject fallback, GuardContext ctx, ILogger? log = null)
    {
        var r = Guardrails.Check(fields, ctx);
        if (r.Violations.Count > 0)
            log?.LogInformation("[sdaia] {Where}: {List}", where, string.Join(" ", r.Violations.Select(v => $"{v.PrincipleId}/{v.Rule}@{v.Field}")));
        var output = new JsonObject();
        foreach (var (k, v) in r.Fields) output[k] = Fill(v, fallback[k], fallback.ContainsKey(k));
        return (output, r.Violations);
    }
}
