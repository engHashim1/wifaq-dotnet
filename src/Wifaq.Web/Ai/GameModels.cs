using System.Text.Json.Nodes;
using Wifaq.Web.Core;

namespace Wifaq.Web.Ai;

/// <summary>وحدة في ملخص الوالد: عنوانها ودقة الابن فيها (null = لم يبدأها).</summary>
public sealed record UnitStat(string Title, double? Acc);

/// <summary>أرقام تقدّم الابن التي يُبنى منها ملخص الوالد (لا نصوص تأملات).</summary>
public sealed class Stats
{
    public int Level { get; init; } = 1;
    public double Xp { get; init; }
    public double Streak { get; init; }
    public double Lessons { get; init; }
    public List<UnitStat> Units { get; init; } = new();
    public List<string> Themes { get; init; } = new();
    /// <summary>متوسط العمق بنص منزلة عشرية واحدة (مثل "2.0") أو null</summary>
    public string? Depth { get; init; }
    public List<KeyValuePair<string, double>> Skills { get; init; } = new();

    private static double Num(JsonNode? v, double max) => Math.Max(0, Math.Min(max, Js.Round(Js.Number(v) is var d && double.IsNaN(d) ? 0 : d)));

    /// <summary>من طلب المتصفح بعد التنظيف (كما في api/game.js).</summary>
    public static Stats Sanitize(JsonObject? s)
    {
        s ??= new JsonObject();
        var units = (s["units"] as JsonArray)?.Take(4).Select(u => new UnitStat(
            Js.Slice(Js.Truthy(u?["title"]) ? Js.Str(u!["title"]) : "", 40),
            u?["acc"] is null ? null : Num(u["acc"], 100))).ToList() ?? new();
        var themes = (s["themes"] as JsonArray)?.TakeLast(8).Select(x => Js.Slice(Js.Rx(@"[<>{}\[\]]").Replace(Js.Str(x), ""), 40)).ToList() ?? new();
        string? depth = null;
        if (s["depth"] is not null)
        {
            var d = Js.Number(s["depth"]);
            if (double.IsNaN(d) || d == 0) d = 1;
            depth = Math.Max(1, Math.Min(3, d)).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
        }
        var skills = (s["skills"] as JsonObject)?.Where(k => GameAi.ChildSkills.Contains(k.Key))
            .Select(k => new KeyValuePair<string, double>(k.Key, Num(k.Value, 1000))).ToList() ?? new();
        var lv = Js.Number(s["level"]);
        return new Stats
        {
            Level = lv is 1 or 2 or 3 ? (int)lv : 1,
            Xp = Num(s["xp"], 1e6), Streak = Num(s["streak"], 3650), Lessons = Num(s["lessons"], 1e4),
            Units = units, Themes = themes, Depth = depth, Skills = skills
        };
    }

    /// <summary>بلا تنظيف (للاختبارات).</summary>
    public static Stats FromJson(JsonNode n) => new()
    {
        Level = (int)Js.Number(n["level"]), Xp = Js.Number(n["xp"]), Streak = Js.Number(n["streak"]), Lessons = Js.Number(n["lessons"]),
        Units = n["units"]!.AsArray().Select(u => new UnitStat(Js.Str(u!["title"]), u["acc"] is null ? null : Js.Number(u["acc"]))).ToList(),
        Themes = n["themes"]!.AsArray().Select(x => Js.Str(x)).ToList(),
        Depth = n["depth"] is null ? null : Js.Str(n["depth"]),
        Skills = (n["skills"] as JsonObject)?.Select(k => new KeyValuePair<string, double>(k.Key, Js.Number(k.Value))).ToList() ?? new()
    };
}

/// <summary>إجابة سؤال في الدرس: رقم السؤال والاختيار.</summary>
public sealed record AnswerPick(string Id, int Pick);

/// <summary>إجابة سؤال التأمل في الدرس.</summary>
public sealed record OpenAnswer(string Id, string A);

/// <summary>سياق مكالمة «سند»: الدرس الذي انتهى (أو مكالمة حرة).</summary>
public sealed class SanadCtx
{
    public string Uid { get; init; } = "u0";
    public int Level { get; init; } = 1;
    public double Acc { get; init; }
    public List<string> Wrong { get; init; } = new();
    public string Theme { get; init; } = "";
    public string Praise { get; init; } = "";
    public bool Free { get; init; }
    public double Lessons { get; init; }
    public List<AnswerPick>? Answers { get; init; }
    public OpenAnswer? Open { get; init; }

    private static string StrClean(JsonNode? v, int n) =>
        Js.Slice(Js.Trim(Js.Rx(@"[<>{}\[\]|@]").Replace(Js.Truthy(v) ? Js.Str(v) : "", "")), n);

    /// <summary>من طلب المتصفح بعد التنظيف (كما في api/game.js).</summary>
    public static SanadCtx Sanitize(JsonObject? c, GameBank bank)
    {
        c ??= new JsonObject();
        var uid = Js.Truthy(c["uid"]) ? Js.Str(c["uid"]) : "";
        var lv = Js.Number(c["level"]);
        var acc = Js.Number(c["acc"]); if (double.IsNaN(acc)) acc = 0;
        var lessons = Js.Number(c["lessons"]); if (double.IsNaN(lessons)) lessons = 0;
        return new SanadCtx
        {
            Uid = bank.UnitById(uid) is not null ? uid : "u0",
            Level = lv is 1 or 2 or 3 ? (int)lv : 1,
            Acc = Math.Max(0, Math.Min(100, Js.Round(acc))),
            Wrong = (c["wrong"] as JsonArray)?.Select(x => Js.Str(x)).Take(3).ToList() ?? new(),
            Theme = StrClean(c["theme"], 40),
            Praise = StrClean(c["praise"], 160),
            Free = c["free"] is JsonValue fv && fv.GetValueKind() == System.Text.Json.JsonValueKind.True,
            Lessons = Math.Max(0, Math.Min(1e4, Js.Round(lessons))),
            Answers = (c["answers"] as JsonArray)?.Take(5).Select(a =>
            {
                var p = Js.Number(a?["pick"]); if (double.IsNaN(p)) p = 0;
                return new AnswerPick(StrClean(a?["id"], 30), (int)Math.Max(0, Math.Min(5, Js.Round(p))));
            }).ToList(),
            Open = c["open"] is JsonObject o ? new OpenAnswer(StrClean(o["id"], 30), StrClean(o["a"], 300)) : null
        };
    }

    /// <summary>بلا تنظيف (للاختبارات).</summary>
    public static SanadCtx FromJson(JsonNode n) => new()
    {
        Uid = Js.Str(n["uid"]), Level = (int)Js.Number(n["level"]), Acc = Js.Number(n["acc"]),
        Wrong = n["wrong"]?.AsArray().Select(x => Js.Str(x)).ToList() ?? new(),
        Theme = Js.AsString(n["theme"]) ?? "", Praise = Js.AsString(n["praise"]) ?? "",
        Free = n["free"] is JsonValue v && v.GetValueKind() == System.Text.Json.JsonValueKind.True,
        Lessons = Js.Number(n["lessons"]),
        Answers = n["answers"]?.AsArray().Select(a => new AnswerPick(Js.Str(a!["id"]), (int)Js.Number(a["pick"]))).ToList(),
        Open = n["open"] is JsonObject o ? new OpenAnswer(Js.Str(o["id"]), Js.Str(o["a"])) : null
    };
}

/// <summary>سطر في سجل المكالمة.</summary>
public sealed record Turn(string Role, string Text);
