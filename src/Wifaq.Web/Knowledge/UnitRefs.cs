using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Wifaq.Web.Core;

namespace Wifaq.Web.Knowledge;

/// <summary>آية أو حديث موثّق في مسار وحدة.</summary>
public sealed class RefItem
{
    public string Kind { get; init; } = "";   // verse | hadith
    public string Id { get; init; } = "";
    public string Text { get; init; } = "";
    public string Book { get; init; } = "";
    public string Chapter { get; init; } = "";
    public string Attribution { get; init; } = "";
    public string? Grade { get; init; }
    public string Url { get; init; } = "";
    public string Audience { get; init; } = "all";
    public int MinAge { get; init; }
    public string Units { get; set; } = "";

    /// <summary>الشكل المرسل للمتصفح (بلا audience/min_age).</summary>
    public JsonObject ToJson()
    {
        var o = new JsonObject { ["kind"] = Kind, ["id"] = Id, ["text"] = Text, ["book"] = Book, ["chapter"] = Chapter, ["attribution"] = Attribution };
        if (Kind == "hadith") o["grade"] = Grade;
        o["url"] = Url;
        return o;
    }
}

/// <summary>
/// آيات وأحاديث كل وحدة (منقول من lib/unit-refs.js) — بلا ذكاء اصطناعي ولا شبكة.
/// الآيات تُنسخ حرفيًا من نص المصحف برقمها، والأحاديث من الملحق المنقّح (HadeethEnc) فقط، صحيحة أو حسنة.
/// </summary>
public class UnitRefs
{
    private static readonly Dictionary<string, string> Sura = new()
    {
        ["2"] = "البقرة", ["3"] = "آل عمران", ["6"] = "الأنعام", ["7"] = "الأعراف", ["16"] = "النحل", ["17"] = "الإسراء", ["18"] = "الكهف", ["20"] = "طه",
        ["24"] = "النور", ["25"] = "الفرقان", ["31"] = "لقمان", ["37"] = "الصافات", ["43"] = "الزخرف", ["49"] = "الحجرات", ["66"] = "التحريم"
    };
    private static string Ar(string n) => string.Concat(n.Select(c => c is >= '0' and <= '9' ? "٠١٢٣٤٥٦٧٨٩"[c - '0'] : c));
    private static readonly Regex Waqf = Js.Rx(@"\s*[ۖۗۚۛۜ۞]\s*\z");

    private readonly Dictionary<string, List<RefItem>> _refs = new();
    private readonly GameBank _bank;
    public IReadOnlyList<JsonObject> Hadiths { get; } = new List<JsonObject>();

    public UnitRefs(string kbDir, GameBank bank, ILogger<UnitRefs> log)
    {
        _bank = bank;
        string cfgFile = Path.Combine(kbDir, "unit-refs.config.json"), qFile = Path.Combine(kbDir, "quran", "quran-simple.txt"), hFile = Path.Combine(kbDir, "supplements", "hadeethenc.jsonl");
        if (File.Exists(hFile))
            Hadiths = File.ReadLines(hFile).Where(l => !string.IsNullOrWhiteSpace(l)).Select(l => JsonNode.Parse(l)!.AsObject()).ToList();
        if (!File.Exists(cfgFile) || !File.Exists(qFile)) return;
        var q = new Dictionary<string, string>();
        foreach (var l in File.ReadLines(qFile))
        {
            var parts = l.Split('|');
            if (parts.Length >= 3 && parts[2].Length > 0) q[$"{parts[0]}:{parts[1]}"] = parts[2];
        }
        var h = Hadiths.ToDictionary(x => Js.Str(x["id"]));
        var cfg = JsonNode.Parse(File.ReadAllText(cfgFile))!.AsObject();
        foreach (var (uid, c) in cfg)
        {
            if (uid.StartsWith('_')) continue;
            var items = new List<RefItem>();
            foreach (var v in c?["verses"]?.AsArray() ?? new JsonArray())
            {
                var arr = v!.AsArray();
                var reference = Js.Str(arr[0]);
                if (!q.TryGetValue(reference, out var full)) { log.LogWarning("[refs] آية غير موجودة {Uid} {Ref}", uid, reference); continue; }
                var w = full.Split(' ');
                int a = arr.Count > 1 && arr[1] is not null ? (int)Js.Number(arr[1]) : 0, b = arr.Count > 2 && arr[2] is not null ? (int)Js.Number(arr[2]) : w.Length;
                if (a < 0 || b > w.Length || a >= b) { log.LogWarning("[refs] مدى كلمات خاطئ {Uid} {Ref}", uid, reference); continue; }
                var sn = reference.Split(':');
                items.Add(new RefItem
                {
                    Kind = "verse", Id = "Q" + reference, Text = Waqf.Replace(string.Join(" ", w[a..b]), ""), Book = "القرآن الكريم",
                    Chapter = "سورة " + Sura.GetValueOrDefault(sn[0], sn[0]), Attribution = "الآية " + Ar(sn[1]) + (a > 0 || b < w.Length ? " (جزء منها)" : ""),
                    Url = $"https://quran.com/{sn[0]}/{sn[1]}"
                });
            }
            foreach (var idNode in c?["hadiths"]?.AsArray() ?? new JsonArray())
            {
                var id = Js.Str(idNode);
                if (!h.TryGetValue(id, out var x) || Js.AsString(x["grade"]) is not ("sahih" or "hasan") || !Js.Truthy(x["verbatim"]))
                { log.LogWarning("[refs] حديث لم يجتز التحقق {Uid} {Id}", uid, id); continue; }
                items.Add(new RefItem
                {
                    Kind = "hadith", Id = id, Text = Js.Str(x["text"]), Book = Js.Str(x["book_title"]), Attribution = Js.AsString(x["attribution"]) ?? "",
                    Grade = Js.Str(x["grade"]), Url = Js.Str(x["url"]), Audience = Js.AsString(x["audience"]) ?? "all", MinAge = Js.Truthy(x["min_age"]) ? (int)Js.Number(x["min_age"]) : 0
                });
            }
            _refs[uid] = items;
        }
    }

    public int UnitCount => _refs.Count;

    /// <summary>المراجع لوحدة ومشاهد: الابن/البنت لا يرى ما هو «للوالد فقط» ولا ما فوق عمره.</summary>
    public IEnumerable<RefItem> For(string uid, string viewer, string? age)
    {
        var minAge = age is not null && int.TryParse(new string(age.TakeWhile(char.IsAsciiDigit).ToArray()), out var n) ? n : 0;
        return _refs.GetValueOrDefault(uid, new()).Where(r => !(viewer == "child" && (r.Audience == "parent" || (r.MinAge > 0 && minAge > 0 && minAge < r.MinAge))));
    }

    private static readonly Regex ChildForm = Js.Rx(@"\[([^|\]]*)\|[^\]]*\]");

    /// <summary>كل آيات الوحدات بلا تكرار، مع عناوين وحداتها (يستعملها سند حين يُطلب منه آية).</summary>
    public List<RefItem> AllVerses()
    {
        var m = new Dictionary<string, RefItem>();
        var order = new List<string>();
        foreach (var (uid, items) in _refs)
        {
            var u = _bank.UnitById(uid);
            var t = u is null ? "" : ChildForm.Replace($"{u.Title} ({u.Desc})", "$1").Replace("{", "").Replace("}", "");
            foreach (var it in items.Where(i => i.Kind == "verse"))
            {
                if (!m.TryGetValue(it.Id, out var v))
                {
                    v = new RefItem { Kind = it.Kind, Id = it.Id, Text = it.Text, Book = it.Book, Chapter = it.Chapter, Attribution = it.Attribution, Url = it.Url };
                    m[it.Id] = v; order.Add(it.Id);
                }
                v.Units = string.Join("، ", new[] { v.Units, t }.Where(x => x.Length > 0));
            }
        }
        return order.Select(id => m[id]).ToList();
    }
}
