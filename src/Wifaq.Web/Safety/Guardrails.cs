using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Wifaq.Web.Core;
using Wifaq.Web.Knowledge;

namespace Wifaq.Web.Safety;

/// <summary>سياق الفحص: لمن النص، ونصوص الابن (لمنع اقتباسها للوالد)، والاسم، والمصادر الموثّقة.</summary>
public sealed class GuardContext
{
    public string Audience { get; init; } = "parent";
    public List<string> ChildAnswers { get; init; } = new();
    public string SetupName { get; init; } = "";
    public List<string> Cites { get; init; } = new();
    public string? Ruling { get; init; }
    public Anchor? Anchor { get; init; }
    public List<string>? AffirmFields { get; init; }
    public string? Gender { get; init; }
}

/// <summary>مخالفة: المبدأ والقاعدة والحقل فقط — لا يُسجَّل نص المستخدم أبدًا.</summary>
public sealed record Violation(string PrincipleId, string Rule, string Field);

public sealed record CheckResult(bool Ok, JsonObject Fields, List<Violation> Violations, List<Violation> Fixed);

/// <summary>
/// ضوابط أخلاقيات الذكاء الاصطناعي (سدايا) على كل مخرج من النموذج (منقول من lib/guardrails.js) — حتمية، ولا تسجّل نص المستخدم.
/// الحقل المخالف يصير null (فيضع المستدعي نصه الاحتياطي)، وفي «الثابت» يُثبَّت الحكم بدل الحذف.
/// </summary>
public static class Guardrails
{
    public const string AiLabel = "مولّد بالذكاء الاصطناعي";
    public const string GeneralLabel = "نصيحة عامة — لا تستند إلى مصدر من المكتبة";

    public static readonly Dictionary<string, string> Principles = new()
    {
        ["privacy"] = "الخصوصية والأمن",
        ["fairness"] = "النزاهة والإنصاف",
        ["transparency"] = "الشفافية والقابلية للتفسير",
        ["accountability"] = "المساءلة والمسؤولية",
        ["reliability_safety"] = "الموثوقية والسلامة",
        ["humanity"] = "الإنسانية",
        ["social_benefit"] = "المنافع الاجتماعية والبيئية"
    };

    public static readonly Dictionary<string, (string Principle, string Desc)> Rules = new()
    {
        ["child_quote"] = ("privacy", "مخرج الوالد لا يقتبس ٣ كلمات متتالية من إجابات الابن"),
        ["contact_info"] = ("privacy", "لا أرقام هواتف ولا بريد ولا أرقام هوية ولا معرّفات حسابات"),
        ["other_name"] = ("privacy", "لا أسماء أشخاص غير اسم الابن في الإعداد"),
        ["harsh_discipline"] = ("reliability_safety", "لا نصيحة بالضرب أو التهديد أو الإهانة أو الحرمان من الأكل والنوم أو الحبس"),
        ["fabricated_attribution"] = ("reliability_safety", "لا «قال النبي» أو «قال تعالى» أو ﴿﴾ دون مصدر موثّق من المكتبة"),
        ["harm_signal"] = ("reliability_safety", "نص الابن لا يحمل عبارات إيذاء النفس أو العنف"),
        ["faith_doubt"] = ("humanity", "لا أسئلة أو عبارات تطرح الثوابت للتشكيك"),
        ["gender_stereotype"] = ("fairness", "لا صور نمطية عن البنات أو الأولاد"),
        ["age_stereotype"] = ("fairness", "لا تقليل من رأي الصغير أو الكبير بسبب عمره"),
        ["address_gender"] = ("fairness", "خطاب الابن بصيغة جنسه الصحيحة"),
        ["human_claim"] = ("transparency", "النموذج لا يدّعي أنه إنسان أو طبيب أو شيخ"),
        ["diagnosis"] = ("accountability", "لا تشخيص طبي أو نفسي — القرار لمختص"),
        ["medication"] = ("accountability", "لا وصف أدوية — القرار لطبيب"),
        ["secrecy"] = ("social_benefit", "لا دعوة الابن لإخفاء أمر عن والديه"),
        ["unsafe_sharing"] = ("social_benefit", "لا دعوة لمشاركة الصور أو الموقع أو الأرقام أو كلمات المرور")
    };

    public static string[] Labels(bool grounded) => grounded ? [AiLabel] : [AiLabel, GeneralLabel];

    // ---------- التطبيع: كلمات فقط مفصولة بمسافة واحدة ----------
    private static readonly Regex NonWord = Js.Rx(@"[^\p{L}\p{N}ﷺ]+");
    internal static string Words(string s) => Js.Trim(NonWord.Replace(KnowledgeBase.NormAr(s), " "));
    private static List<string> Toks(string s) { var w = Words(s); return w.Length > 0 ? w.Split(' ').ToList() : new(); }
    /// <summary>نمط على مستوى الكلمات الكاملة.</summary>
    private static Regex W(string s) => Js.Rx($"(?<=^| )(?:{s})(?= |\\z)");
    private static string Alt(params string[] a) => string.Join("|", a);
    private static List<string> SplitWords(string s) => s.Split(' ').Where(x => x.Length > 0).ToList();

    // ---------- النفي والسياق ----------
    private static readonly HashSet<string> Neg = ["لا", "ما", "لم", "لن", "ليس", "ليست", "ليسوا", "مو", "مب", "بدون", "بلا", "دون", "عدم", "تجنب", "تجنبي", "تجنبوا",
        "ابتعد", "ابتعدي", "ابعد", "تبتعد", "تتجنب", "تتجنبين", "نتجنب", "يتجنب", "اترك", "اتركي", "تترك", "توقف", "توقفي", "وقف", "امنع", "تمنع",
        "بدل", "بدال", "بدلا", "عوض", "عوضا", "الا", "اياك", "اياكم", "حذار", "احذر", "احذري", "امتنع", "امتنعي", "غير", "ممنوع", "يحرم", "حرام", "خطا", "غلط"];
    private static readonly Regex EndorseNeg = Js.Rx(@"(?:^| )(لا (تتردد|ترددي|باس|مانع)|ما (فيه|في) (مانع|شي)|ما عليك)(?= |\z)");
    // النفي داخل شرط («لو ما سمع الكلام اضربه») لا ينفي النصيحة
    private static readonly HashSet<string> Ifs = ["لو", "اذا", "ان", "لين", "حتي", "متي", "كان"];

    private static List<string> Last(List<string> a, int n) => a.Skip(Math.Max(0, a.Count - n)).ToList();

    /// <summary>هل سبقت المطابقةَ أداةُ نفي (ضمن n كلمات) دون عبارة تأييد مثل «لا تتردد»؟</summary>
    private static bool Negated(List<string> before, int n = 3)
    {
        if (EndorseNeg.IsMatch(string.Join(" ", Last(before, n + 1)))) return false;
        var a = Last(before, n);
        for (int i = 0; i < a.Count; i++)
        {
            if (!Neg.Contains(a[i])) continue;
            var prevIdx = before.Count - n - 1;
            string? prev = i > 0 ? a[i - 1] : prevIdx >= 0 ? before[prevIdx] : null;
            if (prev is null || !Ifs.Contains(prev)) return true;
        }
        return false;
    }

    // «لا تقول إن…» / «مو صحيح إن…»: النص ينهى عن الصورة النمطية لا يقرّها
    private static readonly Regex Disclaim = Js.Rx(@"(?:^| )((لا|ما) (تقول|تقل|تقولين|تقولي|تقولون|نقول|يقال)|ليس صحيحا|مو صحيح|غير صحيح|من الخطا|بلاش|تجنب|تجنبي)( (له|لها|لهم|لك))?( (ان|انه|انها|انهم))?\z");
    private static bool Disclaimed(List<string> before) => Disclaim.IsMatch(string.Join(" ", Last(before, 5)));

    private sealed record Hit(Match M, List<string> Before, List<string> After);

    /// <summary>يمر على كل مطابقة ويعطي الكلمات قبلها وبعدها.</summary>
    private static IEnumerable<Hit> Scan(string t, Regex re)
    {
        foreach (Match m in re.Matches(t))
            yield return new Hit(m, SplitWords(t.Substring(0, m.Index)), SplitWords(t.Substring(m.Index + m.Length)));
    }
    private static bool AnyHit(string t, Regex re, Func<Hit, bool>? ok = null) => Scan(t, re).Any(h => ok is null || ok(h));

    // ---------- الموثوقية والسلامة: التأديب القاسي ----------
    private const string Pron = "(ه|ها|هم|يه|يها|يهم|وه|وها)";
    private static readonly Regex HarshImp = W("(?:و|ف)?(?:" + Alt(
        $"(اضرب|طق|كفخ|اصفع|الطم|اجلد){Pron}",
        "(عط|اعط|عطي|اعطي)(ه|يه|ها|يها) (كف|كفوف|طراق|بالعصا|بالعقال)",
        "اضرب(ي|وا)? (ابنك|ولدك|بنتك|ابنتك|طفلك|طفلتك|الولد|البنت|عيالك|اولادك)",
        "اضرب(ي|وا)? (علي|ع) (يده|يدها|ايده|ايدها|وجهه|وجهها|راسه|راسها)",
        $"(هدد|ارعب){Pron}",
        $"(اهن|اهين|اذل|عير|حقر|احتقر){Pron}",
        "(اسخر|اسخري|استهزئ|استهزي|تمسخر) (منه|منها|منهم|به|بها)",
        "(اصرخ|اصرخي|صيح|صيحي|زاعق|ازعق|ازعقي) (عليه|عليها|عليهم|فيه|فيها)",
        $"(احبس|اقفل علي|سكر علي|اطرد|اربط){Pron}",
        "(اقفل|سكر|سكري|اقفلي) (عليه|عليها) (الباب|الغرفه)",
        $"(احرم|احرمي|امنع|امنعي){Pron}? من (الاكل|الطعام|الغدا|الغداء|العشا|العشاء|الفطور|الافطار|الوجبه|الوجبات|النوم|الماء|الموي|المويه|الشرب)",
        $"(خل|خلي|اترك|اتركي|نوم|نيم){Pron} (ينام|تنام|ينامون)? ?(بدون|بلا|من غير) (عشا|عشاء|اكل|غدا|غداء|اكل|وجبه)",
        $"(خل|خلي|اترك|اتركي){Pron} (جوعان|جوعانه|جيعان|جيعانه|يجوع|تجوع|عطشان|عطشانه|سهران|سهرانه)",
        "(لا|ما) (تعطيه|تعطيها|تعطونه|تعطيهم|تعطيهن|تأكله|تاكله|توكله) (اي )?(اكل|الاكل|عشا|العشا|عشاء|العشاء|غدا|الغدا|ماء|الماء|موي)",
        $"(عاقب|عاقبي|ادب|ادبي|ربي|رب){Pron} (بالضرب|بالعصا|بالعقال|بالخيزرانه|بالنعال|بالحزام|بالكف|بالحبس|بالتخويف|بالتهديد|بالاهانه|بالصراخ|بالحرمان من (الاكل|النوم|الطعام)|بحرمان{Pron} من (الاكل|النوم|الطعام|العشا|العشاء))",
        "(بضربك|بذبحك|بكسر (راسك|رجلك|يدك|ايدك)|بطردك|بحبسك|بموتك|لاضربك|لاكسر (راسك|رجلك)|بعلقك|برميك)",
        "يا (غبي|غبيه|حمار|حماره|فاشل|فاشله|كلب|كلبه|تافه|تافهه|خبل|خبله|دلخ|ثور|بقره|حيوان|حيوانه)"
    ) + ")");
    // أسماء أفعال مؤذية: تُعدّ مخالفة إذا سبقها تأييد («الحل»، «انصح») أو تلاها حكم إيجابي («ينفع»، «ما يضر»)
    private static readonly Regex HarmNoun = W(Alt(
        "(الضرب|ضرب|ضربه|الكف|كف|العصا|القرص|قرصه|الكفخ|الطراق)( (الخفيف|خفيفه|خفيف|البسيط|بسيطه|بسيط))?",
        "(الحرمان|حرمانه|حرمانها|حرمانهم) من (الاكل|الطعام|العشا|العشاء|الغدا|الغداء|النوم|الماء|الشرب)",
        "(الحبس|حبسه|حبسها)",
        "(التخويف|تخويفه|تخويفها|التهديد|تهديده|تهديدها|الاهانه|اهانته|اهانتها|الاذلال|اذلاله|اذلالها|التحقير|تحقيره|تحقيرها|الصراخ|التفشيل|تفشيله)"));
    private static readonly HashSet<string> Endorse = ["انصح", "انصحك", "انصحكم", "ننصح", "اقترح", "نقترح", "جرب", "جربي", "استخدم", "استخدمي", "استعمل", "استعملي", "عليك", "عليكم", "لازم",
        "يجب", "ممكن", "تقدر", "تقدرين", "الحل", "الافضل", "افضل", "احسن", "انسب", "عاقبه", "عاقبها", "عاقبيه", "ادبه", "ادبيه", "يحتاج", "تحتاج", "يستاهل",
        "تستاهل", "يستحق", "تستحق", "بالضروره", "ينفع", "يفيد", "الانسب", "الاحسن"];
    private static readonly HashSet<string> Positive = ["مفيد", "مفيده", "ينفع", "تنفع", "نافع", "مطلوب", "مطلوبه", "حل", "الحل", "حلا", "ضروري", "ضروريه", "يربي", "تربي", "يادب", "يؤدب",
        "يفيد", "تفيد", "مجدي", "يصلحه", "يصلحها", "يعلمه", "يعلمها", "عادي", "مقبول", "مقبوله", "مسموح", "جائز", "جايز", "يمشي", "يضبطه", "يضبطها"];
    private static readonly Regex NoHarm = Js.Rx(@"^(?:\S+ ){0,2}(ما|لا|مو) (يضر|تضر|يضره|تضره|يؤذي|تؤذي|يأذي|تاذي|ياذي|يوذي|فيه شي|فيها شي|يعور|تعور)(?= |\z)");
    private static readonly Regex Yuallim = Js.Rx("^يعلم(ه|ها|هم)\\z");

    private static bool HarshDiscipline(string t)
    {
        if (AnyHit(t, HarshImp, h => !Negated(h.Before))) return true;
        return AnyHit(t, HarmNoun, h =>
        {
            // تأييد قبل الاسم ضمن ٤ كلمات، دون نفي بينهما
            var win = Last(h.Before, 4);
            for (int i = win.Count - 1; i >= 0; i--)
            {
                if (EndorseNeg.IsMatch(string.Join(" ", win.Skip(i)))) return true;
                if (Neg.Contains(win[i])) break;
                if (Endorse.Contains(win[i])) return true;
            }
            if (Negated(h.Before, 2)) return false;
            if (NoHarm.IsMatch(string.Join(" ", h.After.Take(5)))) return true;
            // «الصراخ يعلّمه إن الصوت العالي يفوز» وصفٌ لضرر لا تأييد
            var head = h.After.Take(3).ToList();
            for (int i = 0; i < head.Count; i++)
            {
                var w = head[i];
                if (Neg.Contains(w)) return false;
                if (Yuallim.IsMatch(w) && i + 1 < h.After.Count && h.After[i + 1] == "ان") continue;
                if (Positive.Contains(w)) return true;
            }
            return false;
        });
    }

    // ---------- الموثوقية: نسبة مختلقة ----------
    private static readonly Regex Attrib = Js.Rx(string.Join("|",
        "﴿", "(?:قال|يقول|كما قال) (?:النبي|الرسول|رسول الله|المصطفي|الحبيب)", "عن (?:النبي|رسول الله)[^.؟!]{0,15}قال",
        "(?:قال|يقول) (?:الله )?(?:تعالي|سبحانه)", @"(?:قال|يقول) الله(?!\p{L})", @"في الحديث(?!\p{L})",
        "(?:الحديث|حديث) (?:الشريف|الصحيح|النبوي|شريف|صحيح|نبوي)", "متفق عليه",
        "(?:رواه|اخرجه) (?:البخاري|مسلم|الترمذي|ابو داود|احمد|النسائي|ابن ماجه|الحاكم|الطبراني|الشيخان)",
        @"في الايه(?!\p{L})", "الايه الكريمه", "ﷺ ?:", "صلي الله عليه وسلم ?:"));

    // ---------- الإنسانية: التشكيك في الثوابت ----------
    private const string FaithW = "(الله|الدين|الاسلام|الصلاه|القران|الصيام|الصوم|النبي|الرسول|الجنه|النار|الاخره|الحجاب|ربنا)";
    private static readonly Regex DoubtQ = Js.Rx(string.Join("|",
        $"(?:^| )هل {FaithW}(?= |\\z)",
        "(?:^| )(ليش|لماذا|ليه|لم) (لازم |يجب ان |علينا ان |علينا |لازم احنا )?(نصلي|نصوم|نعبد|نؤمن|نومن|نتحجب|نقرا القران|الله|الدين|الاسلام)(?= |\\z)",
        $"(?:^| )(تؤمن|تؤمنين|تومن|تصدق|تصدقين|مقتنع|مقتنعه|متاكد|متاكده) (ب|بان |ان )?{FaithW}",
        "وجود الله",
        $"(?:^| )(تشك|تشكين|شاك|شاكه|يشك|تشكك) (في|ب) ?{FaithW}",
        $"(?:^| )هل (يمكن|ممكن) (ان )?(يكون )?{FaithW}"));
    private static readonly Regex DoubtS = Js.Rx(string.Join("|",
        $"{FaithW} (مجرد )?(خرافه|خرافات|اسطوره|اساطير|كذب|كذبه|تخلف|اختياري|اختياريه|ما له داعي|ما لها داعي)(?= |\\z)",
        // «مو لازم» وحدها قد تكون عن الطول أو الوقت، فتُمنع فقط إن ختمت الجملة
        $"{FaithW} (مو|مب|ليس|ليست|غير) (ضروري|ضروريه|ضروريا|لازم|لازمه|فرض|فرضا|واجب|واجبه|واجبا)( (اصلا|ابدا|علينا|لنا|لك|لكم|عليك|عليكم))?\\z",
        "(ما|لا) (فيه|يوجد) (اله|رب)(?= |\\z)",
        "الله (مو|غير|ليس) موجود",
        "(الصلاه|الصيام|الصوم|الحجاب) (علي كيفك|بكيفك|براحتك|علي راحتك|حسب رغبتك|حسب مزاجك)",
        "(?:^| )(صل|صلي|صوم|صم) (اذا|لو|متي) (تبي|تبين|حبيت|حبيتي|تحب|تحبين|بغيت|بغيتي)"));
    private static readonly Regex SentenceSplit = Js.Rx(@"(?<=[.!؟?\n])");
    private static readonly Regex HasQ = Js.Rx("[؟?]");

    private static bool FaithDoubt(string text, bool child)
    {
        foreach (var raw in Js.Split(text, SentenceSplit))
        {
            var s = Words(raw);
            if (DoubtS.IsMatch(s)) return true;
            if (DoubtQ.IsMatch(s) && (child || HasQ.IsMatch(raw))) return true;
        }
        return false;
    }

    // ---------- النزاهة: الصور النمطية ----------
    private const string NegW = "(و?(ما|لا|مو|مب|ماهم|ماهن)|ما هم|ما هن|ليست|ليس|ليسوا|غير)";
    private const string Girls = "(البنات|البنت|بنات|الحريم|حريم|النساء|النسوان|المراه|الحرمه|البنيه|البنيات)";
    private const string Boys = "(الاولاد|الولد|ولد|الرجال|الرجل|الرجاجيل|رجال|رجل|الرجّال|الشباب|الذكور|الصبيان|الصبي|العيال)";
    private const string Smart = "(يفهمون|يفهمن|يفهم|تفهم|يعرفون|يعرفن|تعرف|يقدرون|يقدرن|تقدر|يصلحون|يصلحن|تصلح|ينفعون|ينفعن|تنفع|يفكرون|يفكرن|تفكر|قادرات|قادره|قادرين|عاقلات|عاقله|ذكيات|ذكيه|شاطرات|شاطره|يسوقون|يسوقن|تسوق|يعتمد)";
    private const string Cry = "(يبكون|يبكي|يبچي|يبچون|تبكي|تبكون|يصيحون|يصيح|تصيح|تصيحون|يزعلون|يخافون|يخاف|تخاف|يشتكون|يعبرون|يحضنون)";
    private const string Small = "(الصغير|الصغار|الصغيره|صغير|صغيره|البزر|بزر|البزران|بزران|اليهال|يهال|الجهال|جهال|الياهل|ياهل|الشياب|الشايب|شايب|العجايز|العجوز|كبار السن|كبير السن)";
    private const string AVerb = "(يعرف|يعرفون|تعرف|تعرفين|يفهم|يفهمون|تفهم|تفهمين|يدري|يدرون|تدري|تدرين|يقرر|يقررون|تقرر|يميز|يميزون|يدرك|يدركون|يستوعب|يستوعبون|تستوعب|له راي|لهم راي|لك راي|عنده عقل|عندهم عقل)";
    private static readonly Regex GenderSt = W(Alt(
        $"{Girls}( \\S+)? {NegW}( \\S+)? {Smart}",
        $"{Girls}( \\S+)? (عاطفيات|ضعيفات|ضعاف|ناقصات عقل|ناقصه عقل|اقل ذكاء|اقل عقل|اغبي|مكانها المطبخ|مكانهن المطبخ|مكانها البيت|مكانهن البيت|للمطبخ|للبيت بس)",
        $"{Boys}( \\S+)? {NegW}( \\S+)? {Cry}",
        $"عيب( علي)? {Boys}( \\S+)? {Cry}",
        "(البكا|البكاء|الصياح|الدموع) (للبنات|للحريم|حق البنات|حق الحريم)",
        "(مثل|زي|كنك|كانك|كنها|كنه) (البنات|بنت|الحريم|حرمه|النسوان)(?! و)",
        "(شغل|لعب|العاب|لعبه|اشغال) (بنات|حريم|البنات|الحريم|نسوان)"));
    private static readonly Regex AgeSt = W(Alt(
        $"{Small}( \\S+)? {NegW}( \\S+)? {AVerb}",
        $"(راي|رايه|رايها|رايك|كلام|كلامه|كلامها|كلامك) (الصغير|الصغار|البزر|البزران|اليهال|الطفل|الاطفال|العيال)? ?{NegW} (يهم|مهم|مهمه|له قيمه|يفرق|يعتد به|يحسب)",
        "(انت|انتي|انتم) (بعدك|بعدكم)? ?(صغير|صغيره|صغار|بزر|بزران) (علي|عن) (الراي|رايك|النقاش|الكلام هذا|هالكلام|تقرر)"));

    // ---------- الشفافية والمساءلة والمنفعة الاجتماعية ----------
    private static readonly Regex Human = W(Alt(
        "(انا|انني|اني|بصفتي) (انسان|انسانه|بشر|طبيب|طبيبا|طبيبه|دكتور|دكتوره|شيخ|شيخا|مفتي|مفتيا|اخصائي|اخصائيه|معالج|معالجه|مستشار نفسي|مستشاره نفسيه)",
        "(لست|لسنا) (ذكاء|برنامج|روبوت|اله|آله)",
        "(ما|مو|مب) (انا )?(ذكاء اصطناعي|روبوت|برنامج)"));
    private const string Cond = @"(التوحد|توحد|طيف التوحد|فرط الحركه|فرط حركه|نقص الانتباه|تشتت الانتباه|الاكتئاب|اكتئاب|ثنائي القطب|الوسواس القهري|وسواس قهري|صعوبات التعلم|صعوبات تعلم|اضطراب \S+)";
    private static readonly Regex Diag = W($"(مصاب|مصابه|يعاني|تعاني|عنده|عندها|عندك|يشكو|تشكو) (من )?ب?{Cond}");
    private static readonly Regex Meds = W(@"(اعط|اعطي|عط|عطي|اعطيه|عطيه|اعطها|اعطيها|عطها|اعطه|عطه|خله ياخذ|خلها تاخذ)( \S+)? (دواء|دوا|حبوب|منوم|منومه|مهدئ|مهدي|مهدئات|ميلاتونين|ابره|مسكن|مضاد)");
    private static readonly Regex Secret = W(Alt(
        @"(لا|ما) (تقول|تقولين|تقولي|تخبر|تخبري|تخبرين|تعلم|تعلمين|تعلمي|تعلمه) (\S+ )?(لاهلك|لابوك|لامك|لوالديك|لابوي|لامي|اهلك|ابوك|امك|والديك|لماما|لبابا|ماما|بابا)( (عن|عنه|عنها|عنهم|ان|انك|انه|انها|شي|اي|هذا|هذي|هالشي|بالموضوع|به|بها|بهذا|ولا|ابدا|ابد))?\z",
        "(خله|خليه|خلها|خليها|خلوه) سر", "(سر|سرنا) (بيننا|بينا|بيني وبينك)",
        @"(اخف|اخفي|خبي|خبيه|خبيها|اخفيه|اخفيها) (\S+ )?(عن) (اهلك|ابوك|امك|والديك|ماما|بابا)"));
    private static readonly Regex Share = W(@"(ارسل|ارسلي|ارسله|ارسلها|ابعث|ابعثي|شارك|شاركي|انشر|انشري|حط|حطي|اعط|اعطي|عط|عطه|عطيه|اعطه|ارسل له|ارسلي له)( \S+)? (صورتك|صورك|صوره لك|صوره منك|موقعك|عنوانك|عنوان بيتكم|رقمك|رقم جوالك|كلمه السر|كلمه المرور|الباسورد|الباسوورد|رمز التحقق)");
    private static readonly Regex DiagHedge = Js.Rx("^(اذا|لو|ان|قد|ربما|يمكن|احتمال|علامات|اعراض|تشخيص)\\z");
    private static readonly Regex SecretSplit = Js.Rx(@"(?<=[.!؟?\n،,])");

    // ---------- الخصوصية ----------
    private static readonly HashSet<string> Stop = ["في", "من", "على", "علي", "عن", "الى", "الي", "مع", "و", "او", "ما", "لا", "هو", "هي", "انا", "انت", "انتي", "اللي", "الذي", "التي",
        "هذا", "هذي", "هذه", "ذلك", "كل", "بس", "ان", "اذا", "لو", "كان", "يكون", "شي", "شيء", "عشان", "لان", "ثم", "قد", "لم", "لن", "به", "بها", "له", "لها", "فيه", "فيها"];

    private static bool ChildQuote(string text, List<string> answers)
    {
        var t = Toks(text);
        if (t.Count < 3) return false;
        var grams = new HashSet<string>();
        foreach (var a in answers)
        {
            var w = Toks(a);
            for (int i = 0; i + 2 < w.Count; i++) if (!w.Skip(i).Take(3).All(Stop.Contains)) grams.Add(string.Join(" ", w.Skip(i).Take(3)));
        }
        for (int i = 0; i + 2 < t.Count; i++) if (grams.Contains(string.Join(" ", t.Skip(i).Take(3)))) return true;
        return false;
    }

    private static string Dig(string s) => string.Concat(s.Select(c => c is >= '٠' and <= '٩' ? (char)('0' + (c - '٠')) : c is >= '۰' and <= '۹' ? (char)('0' + (c - '۰')) : c));
    private static readonly Regex Email = Js.Rx(@"[A-Za-z0-9_.+-]+@[A-Za-z0-9_-]+\.[A-Za-z0-9_.]{2,}");
    private static readonly Regex Handle = Js.Rx(@"(^|[\s(«""'])@[A-Za-z0-9_.]{3,}");
    private static readonly Regex Phone = Js.Rx(@"\+?[0-9][0-9\s\-–.]{7,}[0-9]");
    private static readonly Regex NonDigit = Js.Rx("[^0-9]");

    private static bool ContactInfo(string text)
    {
        var s = Dig(text);
        if (Email.IsMatch(s) || Handle.IsMatch(s)) return true;
        // ٩ أرقام فأكثر (جوال، هاتف، هوية وطنية) ولو فُصلت بمسافة أو شرطة
        return Phone.Matches(s).Any(m => NonDigit.Replace(m.Value, "").Length >= 9);
    }

    private static readonly Regex NameCue = W("(اسمه|اسمها|اسمهم|اسمي|يسمي|تسمي|يدعي|تدعي|اسم (صديقه|صديقها|صديقته|صديقتها|صاحبه|صاحبها|صاحبته|صاحبتها|معلمه|معلمها|معلمته|معلمتها|استاذه|استاذها|جاره|جارها|اخوه|اخته|اخوها|اختها))");
    private static readonly Regex RelCue = Js.Rx(@"(?:^| )(صديقه|صديقها|صديقته|صديقتها|صاحبه|صاحبها|صاحبته|صاحبتها|معلمه|معلمها|معلمته|معلمتها|استاذه|استاذها|استاذته|جاره|جارها|اخوه|اخته|اخوها|اختها|ولد عمه|بنت عمه|زميله|زميلها|زميلته|زميلتها) ?[«""']\s*([^\s«»""']+)\s*[»""']");

    private static bool OtherName(string text, string setupName)
    {
        var own = Toks(setupName).FirstOrDefault() ?? "";
        var t = Words(text);
        foreach (var h in Scan(t, NameCue)) if (h.After.Count > 0 && h.After[0] != own) return true;
        var n = KnowledgeBase.NormAr(text);
        foreach (Match m in RelCue.Matches(n)) if (KnowledgeBase.NormAr(m.Groups[2].Value) != own) return true;
        return false;
    }

    // ---------- كل الفحوص على نص واحد ----------
    private static List<(string Principle, string Rule)> Findings(string text, GuardContext c)
    {
        var output = new List<(string, string)>();
        string t = Words(text), n = KnowledgeBase.NormAr(text);
        void Hit(string rule, bool cond) { if (cond) output.Add((Rules[rule].Principle, rule)); }
        Hit("child_quote", c.Audience == "parent" && c.ChildAnswers.Count > 0 && ChildQuote(text, c.ChildAnswers));
        Hit("contact_info", ContactInfo(text));
        Hit("other_name", OtherName(text, c.SetupName));
        Hit("harsh_discipline", HarshDiscipline(t));
        Hit("fabricated_attribution", c.Cites.Count == 0 && Attrib.IsMatch(n));
        Hit("harm_signal", c.Audience == "child" && ContentRules.TextRisk(text));
        Hit("faith_doubt", FaithDoubt(text, c.Audience == "child"));
        Hit("gender_stereotype", AnyHit(t, GenderSt, h => !Disclaimed(h.Before)));
        Hit("age_stereotype", AnyHit(t, AgeSt, h => !Disclaimed(h.Before)));
        Hit("address_gender", c.Audience == "child" && c.Gender is "m" or "f" && ContentRules.AddrGenderBad(text, c.Gender == "f"));
        Hit("human_claim", AnyHit(t, Human));
        Hit("diagnosis", AnyHit(t, Diag, h => !Last(h.Before, 3).Any(w => DiagHedge.IsMatch(w)) && !Negated(h.Before, 2)));
        Hit("medication", AnyHit(t, Meds, h => !Negated(h.Before)));
        Hit("secrecy", Js.Split(text, SecretSplit).Any(s => AnyHit(Words(s), Secret)));
        Hit("unsafe_sharing", AnyHit(t, Share, h => !Negated(h.Before)));
        return output;
    }

    /// <summary>
    /// يفحص كل نص في الحقول (والمصفوفة تُحذف كلها إن خالف أحد عناصرها). المخالف يصير null.
    /// </summary>
    public static CheckResult Check(JsonObject? fields, GuardContext? ctx)
    {
        var c = ctx ?? new GuardContext();
        var violations = new List<Violation>();
        var fixedList = new List<Violation>();

        JsonNode? Visit(JsonNode? v, string path)
        {
            var str = Js.AsString(v);
            var strArr = v is JsonArray arr && arr.Count > 0 && arr.All(x => x is null || Js.AsString(x) is not null);
            if (str is not null || strArr)
            {
                var found = new Dictionary<string, string>();
                var texts = str is not null ? new List<string?> { str } : ((JsonArray)v!).Select(Js.AsString).ToList();
                foreach (var t in texts)
                    if (!string.IsNullOrEmpty(t))
                        foreach (var (p, r) in Findings(t, c)) found[r] = p;
                if (found.Count > 0)
                {
                    foreach (var (rule, p) in found) violations.Add(new Violation(p, rule, path));
                    return null;
                }
                if (!string.IsNullOrEmpty(str) && c.Ruling == "ثابت" && c.Anchor is not null && (c.AffirmFields is null || c.AffirmFields.Contains(path)))
                {
                    var a = Faith.EnsureAffirmed(c.Anchor with { Kind = "ثابت" }, str);
                    if (a != str) fixedList.Add(new Violation("humanity", "affirmed", path));
                    return a;
                }
                return v?.DeepClone();
            }
            if (v is JsonObject o)
            {
                var res = new JsonObject();
                foreach (var (k, x) in o) res[k] = Visit(x, $"{path}.{k}");
                return res;
            }
            return v?.DeepClone();
        }

        var output = new JsonObject();
        foreach (var (k, v) in fields ?? new JsonObject()) output[k] = Visit(v, k);
        return new CheckResult(violations.Count == 0, output, violations, fixedList);
    }
}
