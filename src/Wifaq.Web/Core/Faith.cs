using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Wifaq.Web.Core;

/// <summary>مرجع شرعي موثّق (نص ثابت يُعرض كما هو ولا يولّده الذكاء الاصطناعي).</summary>
public sealed record ScriptureRef(string Text, string Src, string Kind)
{
    public JsonObject ToJson() => new() { ["text"] = Text, ["src"] = Src, ["kind"] = Kind };
}

/// <summary>مرتكز في مسألة من الثوابت: الحكم الذي يجب أن يثبّته أي رد مقترح قبل فتح الحوار.</summary>
public sealed record Anchor(string Q, string Kind, string[] Points, ScriptureRef[] Refs, string Affirm, Regex Must)
{
    public JsonArray RefsJson() => new(Refs.Select(r => (JsonNode)r.ToJson()).ToArray());

    public static Anchor FromJson(JsonNode n) => new(
        Js.Str(n["q"]), Js.Str(n["kind"]),
        n["points"]!.AsArray().Select(x => Js.Str(x)).ToArray(),
        n["refs"]!.AsArray().Select(r => new ScriptureRef(Js.Str(r!["text"]), Js.Str(r["src"]), Js.Str(r["kind"]))).ToArray(),
        Js.Str(n["affirm"]), Js.Rx(Js.Str(n["must"])));
}

/// <summary>المرتكزات الشرعية (منقولة من shared/faith.js).</summary>
public static class Faith
{
    private static ScriptureRef Q(string text, string src) => new(text, src, "آية");
    private static ScriptureRef H(string text, string src) => new(text, src, "حديث");

    public static readonly Anchor Prayer = new(
        "ليش لازم أصلي؟", "ثابت",
        [
            "الصلاة فرض على كل مسلم، وهي الركن الثاني من أركان الإسلام.",
            "هي صلة بين العبد وربه، وراحة للقلب.",
            "الحوار يكون عن «لماذا نحبها وكيف نحافظ عليها»، لا عن «هل هي واجبة»."
        ],
        [
            Q("﴿إِنَّ الصَّلَاةَ كَانَتْ عَلَى الْمُؤْمِنِينَ كِتَابًا مَّوْقُوتًا﴾", "النساء: ١٠٣"),
            H("«يا بلالُ، أقِمِ الصلاةَ، أرِحْنا بها»", "رواه أبو داود، وصححه الألباني")
        ],
        "الصلاة فرض علينا وما نتركها.",
        Js.Rx("فرض|واجب|أمرنا|ركن|ما نتركها|لازم نصلي"));

    public static readonly Anchor SeeAllah = new(
        "ليش ما نشوف الله؟", "ثابت",
        [
            "الله أعظم من أن تحيط به أبصارنا في الدنيا، ونعرفه بآثار خلقه ورحمته.",
            "المؤمنون يرون ربهم في الجنة، وهذا من أعظم النعيم.",
            "جواب قصير قريب من عالم الطفل، مع طمأنته أن سؤاله جميل."
        ],
        [
            Q("﴿لَّا تُدْرِكُهُ الْأَبْصَارُ وَهُوَ يُدْرِكُ الْأَبْصَارَ﴾", "الأنعام: ١٠٣"),
            H("«إنَّكم سترَوْن ربَّكم كما ترَوْن هذا القمرَ، لا تُضامُّون في رؤيتِه»", "متفق عليه")
        ],
        "الله موجود ويرانا ويسمعنا ويحبنا.",
        Js.Rx("الله|ربنا|ربي|الجنة"));

    /// <summary>المرتكز المرتبط بسؤال الوالد الديني حسب العمر.</summary>
    public static Anchor ReplyAnchor(string age) => age == "6-9" ? SeeAllah : Prayer;

    /// <summary>مرتكز سؤال في بنك الأسئلة (anchor: prayer | see).</summary>
    public static Anchor? ByName(string? name) => name switch { "prayer" => Prayer, "see" => SeeAllah, _ => null };

    /// <summary>يضمن أن الرد المقترح في «الثابت» يثبّت الحكم قبل فتح الحوار.</summary>
    public static string EnsureAffirmed(Anchor? anchor, string text)
    {
        if (anchor is null || anchor.Kind != "ثابت" || string.IsNullOrEmpty(text)) return text;
        return anchor.Must.IsMatch(text) ? text : $"{anchor.Affirm} {text}";
    }

    private static readonly Regex Cite = Js.Rx("﴿|﴾|قال تعالى|قوله تعالى|قال الله|يقول الله|رسول الله|قال النبي|النبي ﷺ|صلى الله عليه|رواه|في الحديث|الحديث الشريف|آية");
    private static readonly Regex SentenceEnd = Js.Rx(@"(?<=[.!؟?\n])\s*");

    /// <summary>يحذف أي جملة فيها استشهاد ديني يولّده النموذج (الاستشهاد يُعرض من البنك الموثّق فقط).</summary>
    public static string StripCitations(string text)
    {
        if (!Cite.IsMatch(text)) return text;
        return Js.Trim(string.Join(" ", Js.Split(text, SentenceEnd).Where(s => !Cite.IsMatch(s))));
    }
}
