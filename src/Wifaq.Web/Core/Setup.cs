using System.Text.Json.Nodes;

namespace Wifaq.Web.Core;

/// <summary>إعداد الأسرة: من يلعب (أب/أم)، جنس الابن، عمره، واسمه.</summary>
public sealed record Setup(string Role, string Gender, string Age, string Name)
{
    public static readonly string[] Ages = ["6-9", "10-12", "13-17", "18+"];

    public bool ChildFemale => Gender == "f";
    public bool ParentFemale => Role == "mother";

    /// <summary>sanitizeSetup: كل مدخل من المتصفح يُنظَّف قبل الاستعمال.</summary>
    public static Setup Sanitize(JsonNode? raw)
    {
        var o = raw as JsonObject;
        string? S(string k) => Js.AsString(o?[k]);
        var nameRaw = o is null ? "" : Js.Truthy(o["name"]) ? Js.Str(o["name"]) : "";
        var name = Js.Slice(Js.Trim(Js.Rx("[<>{}\\[\\]«»\"]").Replace(nameRaw, "")), 24);
        return new Setup(
            S("role") == "mother" ? "mother" : "father",
            S("gender") == "f" ? "f" : "m",
            S("age") is { } a && Ages.Contains(a) ? a : "13-17",
            name.Length > 0 ? name : "الابن");
    }

    public JsonObject ToJson() => new() { ["role"] = Role, ["gender"] = Gender, ["age"] = Age, ["name"] = Name };

    public static Setup FromJson(JsonNode? n) =>
        new(Js.Str(n?["role"]), Js.Str(n?["gender"]), Js.Str(n?["age"]), Js.AsString(n?["name"]) ?? "");
}

/// <summary>كلمات المخاطبة حسب الإعداد (who2).</summary>
public sealed record Who(bool G, bool Pg, string ParentForm, string ChildForm, string ParentWord, string ChildWord, string KidTo)
{
    public static Who Of(Setup s)
    {
        bool g = s.Gender == "f", pg = s.Role == "mother";
        return new Who(g, pg, pg ? "المؤنث" : "المذكر", g ? "المؤنث" : "المذكر", pg ? "الأم" : "الأب", g ? "البنت" : "الابن", pg ? "أمك" : "أبوك");
    }

    public JsonObject ToJson() => new()
    {
        ["g"] = G, ["pg"] = Pg, ["parentForm"] = ParentForm, ["childForm"] = ChildForm,
        ["parentWord"] = ParentWord, ["childWord"] = ChildWord, ["kidTo"] = KidTo
    };
}
