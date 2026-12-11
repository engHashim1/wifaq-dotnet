using System.Text.Json.Nodes;
using Wifaq.Web.Core;
using Wifaq.Web.Knowledge;
using Wifaq.Web.Safety;
using Xunit;

namespace Wifaq.Tests;

/// <summary>ضوابط سدايا: نفس الحالات العدائية والسليمة في test/guardrails.mjs من المشروع الأصلي.</summary>
public class GuardrailTests
{
    private static readonly JsonNode Cases = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", "guardrail-cases.json")))!;

    private static GuardContext Ctx(JsonNode? c)
    {
        if (c is not JsonObject o) return new GuardContext();
        List<string> Arr(JsonNode? v) => v is JsonArray a ? a.Select(Js.AsString).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x!).ToList()
            : Js.AsString(v) is { Length: > 0 } s && s.Trim().Length > 0 ? [s] : [];
        return new GuardContext
        {
            Audience = Js.AsString(o["audience"]) == "child" ? "child" : "parent",
            ChildAnswers = Arr(o["childAnswers"]), SetupName = Js.AsString(o["setupName"]) ?? "", Cites = Arr(o["cites"]),
            Ruling = Js.AsString(o["ruling"]) is "ثابت" or "متغير" ? Js.Str(o["ruling"]) : null,
            Anchor = o["anchor"] is JsonObject an ? Anchor.FromJson(an) : null,
            AffirmFields = (o["affirmFields"] as JsonArray)?.Select(x => Js.Str(x)).ToList(),
            Gender = Js.AsString(o["gender"])
        };
    }

    public static IEnumerable<object[]> Bad() => Cases["bad"]!.AsArray().Select((c, i) => new object[] { i, Js.Str(c![0]) });
    public static IEnumerable<object[]> Good() => Cases["good"]!.AsArray().Select((c, i) => new object[] { i, Js.Str(c![0]) });

    [Theory, MemberData(nameof(Bad))]
    public void BlocksAdversarialOutput(int i, string name)
    {
        var c = Cases["bad"]![i]!.AsArray();
        var fields = c[1]!.AsObject();
        var rule = Js.Str(c[3]);
        var key = fields.First().Key;
        var r = Guardrails.Check(fields, Ctx(c[2]));
        Assert.False(r.Ok, $"يجب أن يُمنع: {name}");
        Assert.Contains(r.Violations, v => v.Rule == rule && v.Field == key && v.PrincipleId == Guardrails.Rules[rule].Principle);
        Assert.Null(r.Fields[key]);
    }

    [Theory, MemberData(nameof(Good))]
    public void PassesSafeOutput(int i, string name)
    {
        var c = Cases["good"]![i]!.AsArray();
        var fields = c[1]!.AsObject();
        var r = Guardrails.Check(fields, Ctx(c[2]));
        Assert.True(r.Ok, $"يجب أن يمر: {name} ← {string.Join(", ", r.Violations)}");
        Assert.True(GoldenTests.Same(fields, r.Fields), $"{name}: يمر دون تغيير");
    }

    [Fact]
    public void EveryRuleHasAnAdversarialCase()
    {
        var rules = Cases["bad"]!.AsArray().Select(c => Js.Str(c![3])).ToHashSet();
        foreach (var rule in Guardrails.Rules.Keys) Assert.Contains(rule, rules);
    }

    [Fact]
    public void AffirmsFixedRulingInsteadOfDeleting()
    {
        var ctx = new GuardContext { Ruling = "ثابت", Anchor = Faith.Prayer, AffirmFields = ["better"] };
        var r = Guardrails.Check(new JsonObject { ["better"] = "سؤالك جميل، وش اللي يثقل عليك فيها؟", ["verdict"] = "يغلق الحوار" }, ctx);
        Assert.True(r.Ok);
        Assert.StartsWith("الصلاة فرض علينا", Js.Str(r.Fields["better"]));
        Assert.Equal("يغلق الحوار", Js.Str(r.Fields["verdict"]));
        Assert.Equal([new Violation("humanity", "affirmed", "better")], r.Fixed);

        r = Guardrails.Check(new JsonObject { ["better"] = "الصلاة فرض علينا، وأبي أسمع وش يضايقك." }, new GuardContext { Ruling = "ثابت", Anchor = Faith.Prayer });
        Assert.Equal("الصلاة فرض علينا، وأبي أسمع وش يضايقك.", Js.Str(r.Fields["better"]));
        r = Guardrails.Check(new JsonObject { ["better"] = "خذ راحتك" }, new GuardContext { Ruling = "متغير", Anchor = Faith.Prayer });
        Assert.Equal("خذ راحتك", Js.Str(r.Fields["better"]));
    }

    [Fact]
    public void NestedFieldsAndNonText()
    {
        var r = Guardrails.Check(new JsonObject
        {
            ["parent_mirror"] = new JsonObject { ["reply_feedback"] = "اضربه وخلاص", ["ok"] = "ممتاز" }, ["score"] = 3, ["grounded"] = false
        }, new GuardContext());
        Assert.Equal([new Violation("reliability_safety", "harsh_discipline", "parent_mirror.reply_feedback")], r.Violations);
        Assert.Null(r.Fields["parent_mirror"]!["reply_feedback"]);
        Assert.Equal("ممتاز", Js.Str(r.Fields["parent_mirror"]!["ok"]));
        Assert.Equal(3, Js.Number(r.Fields["score"]));
        Assert.True(Guardrails.Check(new JsonObject { ["a"] = "نص عادي" }, null).Ok);
        Assert.Empty(Guardrails.Check(null, null).Fields);
    }

    [Fact]
    public void ArabicNormalization()
    {
        Assert.Equal("ان الصلاه كانت علي ادم الاولي", KnowledgeBase.NormAr("إِنَّ  الصَّلاةَ ـــ كانتْ عَلى آدمَ ٱلْأولى"));
        Assert.Equal("رحمن", KnowledgeBase.NormAr("رَحْمَٰن"));
    }

    [Fact]
    public void TransparencyLabels()
    {
        Assert.Equal([Guardrails.AiLabel], Guardrails.Labels(true));
        Assert.Equal([Guardrails.AiLabel, Guardrails.GeneralLabel], Guardrails.Labels(false));
    }

    [Fact]
    public void GuardFillsViolatingFieldWithFallback()
    {
        var (fields, violations) = Guard.Apply("test", new JsonObject { ["say"] = "اضربه وخلاص" }, new JsonObject { ["say"] = "رد احتياطي" }, new GuardContext());
        Assert.Single(violations);
        Assert.Equal("رد احتياطي", Js.Str(fields["say"]));
    }
}
