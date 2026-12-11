using System.Text.Json;
using System.Text.Json.Nodes;
using Wifaq.Web.Ai;
using Wifaq.Web.Core;
using Xunit;

namespace Wifaq.Tests;

/// <summary>
/// اختبارات التكافؤ: كل دالة نُقلت من JavaScript إلى C# يجب أن تعطي المخرج نفسه حرفيًا.
/// المخرجات المتوقعة صُدّرت من المشروع الأصلي (Node.js) بأداة tools/export-fixtures.mjs إلى Fixtures/js-golden.json.
/// </summary>
public class GoldenTests
{
    private static readonly GameBank Bank = new(Path.Combine(AppContext.BaseDirectory, "Data", "Seed"));
    private static readonly GameAi Ai = new(Bank);

    public static IEnumerable<object[]> Cases()
    {
        var all = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "js-golden.json")))!.AsArray();
        for (int i = 0; i < all.Count; i++) yield return [i, Js.Str(all[i]!["fn"])];
    }

    private static readonly Lazy<JsonArray> Golden = new(() =>
        JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "js-golden.json")))!.AsArray());

    private static JsonNode? Run(string fn, JsonArray a)
    {
        Setup S(int i) => Setup.FromJson(a[i]);
        Item It(int i) => Bank.FindItem(Js.Str(a[i]))!;
        string Str(int i) => Js.Str(a[i]);
        int Int(int i) => (int)Js.Number(a[i]);
        List<Turn> Hist(int i) => a[i]!.AsArray().Select(h => new Turn(Js.Str(h!["role"]), Js.Str(h["text"]))).ToList();
        return fn switch
        {
            "t" => ContentRules.T(Str(0), S(1)),
            "sanitizeSetup" => Setup.Sanitize(a[0]).ToJson(),
            "textRisk" => ContentRules.TextRisk(Str(0)),
            "latinBad" => ContentRules.LatinBad(Str(0)),
            "who2" => Who.Of(S(0)).ToJson(),
            "reflectPrompt" => Ai.ReflectPrompt(S(0), Str(1), It(2), Str(3), Int(4)),
            "reflectFallback" => Ai.ReflectFallback(S(0), Str(1), It(2)),
            "normalizeReflect" => Ai.NormalizeReflect(S(0), Str(1), It(2), a[3], Str(4)),
            "challengePrompt" => Ai.ChallengePrompt(S(0), Str(1), Int(2)),
            "normalizeChallenge" => Ai.NormalizeChallenge(S(0), Str(1), Int(2), a[3]),
            "summaryPrompt" => Ai.SummaryPrompt(S(0), Stats.FromJson(a[1]!)),
            "summaryFallback" => Ai.SummaryFallback(S(0), Stats.FromJson(a[1]!)),
            "normalizeSummary" => Ai.NormalizeSummary(S(0), Stats.FromJson(a[1]!), a[2]),
            "sanadSystem" => Ai.SanadSystem(S(0), Str(1)),
            "sanadPrompt" => Ai.SanadPrompt(S(0), Str(1), SanadCtx.FromJson(a[2]!), Hist(3), Str(4)),
            "sanadAudioPrompt" => Ai.SanadAudioPrompt(S(0), Str(1), SanadCtx.FromJson(a[2]!), Hist(3)),
            "sanadFallback" => Ai.SanadFallback(S(0), Str(1), SanadCtx.FromJson(a[2]!), Str(3)),
            "normalizeSanad" => Ai.NormalizeSanad(S(0), Str(1), a[2], Str(3)),
            "sanadReligion" => Ai.SanadReligion(S(0), Str(1)),
            "parseJSON" => ContentRules.ParseJson(Str(0)),
            "stripCitations" => Faith.StripCitations(Str(0)),
            _ => throw new NotSupportedException(fn)
        };
    }

    /// <summary>مقارنة JSON بلا اعتبار لترتيب المفاتيح.</summary>
    internal static bool Same(JsonNode? a, JsonNode? b)
    {
        if (a is null || b is null) return a is null && b is null;
        if (a is JsonObject oa && b is JsonObject ob)
            return oa.Count == ob.Count && oa.All(kv => ob.ContainsKey(kv.Key) && Same(kv.Value, ob[kv.Key]));
        if (a is JsonArray aa && b is JsonArray ab)
            return aa.Count == ab.Count && aa.Zip(ab).All(p => Same(p.First, p.Second));
        if (a is JsonValue va && b is JsonValue vb)
        {
            var ka = va.GetValueKind(); var kb = vb.GetValueKind();
            if (ka != kb) return false;
            return ka == JsonValueKind.Number ? Js.Num(va) == Js.Num(vb) : va.ToJsonString() == vb.ToJsonString();
        }
        return false;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void MatchesJavaScript(int index, string fn)
    {
        var c = Golden.Value[index]!;
        var expected = c["out"];
        // نمرّر الناتج عبر JSON كما يفعل الخادم
        var actual = JsonNode.Parse(Js.Serialize(Run(fn, c["args"]!.AsArray())));
        Assert.True(Same(expected, actual), $"{fn}#{index}\nالمتوقع:\n{expected?.ToJsonString(Js.JsonOut)}\nالناتج:\n{actual?.ToJsonString(Js.JsonOut)}");
    }
}
