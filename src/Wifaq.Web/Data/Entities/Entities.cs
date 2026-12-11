using System.ComponentModel.DataAnnotations;

namespace Wifaq.Web.Data.Entities;

// ============================================================================================
//  مخطط قاعدة بيانات «وفاق» — بالصيغة الطبيعية الثالثة (3NF):
//  • المحتوى (للقراءة فقط وقت التشغيل): Units ← Questions ← QuestionOptions ، ScriptureTexts ↔ Units
//  • المرجعيات: SafetyPrinciples ← SafetyRules (مبادئ سدايا وقواعدها)
//  • بيانات الاستخدام: Families ← LessonResults / Reflections / SanadCalls ، GuardrailEvents (سجل تدقيق للإضافة فقط)
//  الخصوصية بالتصميم: لا يُخزَّن أي نص كتبه الابن أو قاله، ولا بريد ولا رقم ولا كلمة مرور.
// ============================================================================================

/// <summary>أسرة تلعب «وفاق» على هذا الجهاز — فقط ما يلزم لصياغة الخطاب (الاسم، الجنس، الفئة العمرية، الأب/الأم).</summary>
public class Family
{
    public int Id { get; set; }
    /// <summary>المعرّف الذي يحفظه المتصفح؛ رقم الصف الداخلي لا يُكشف خارج الخادم</summary>
    public Guid PublicId { get; set; } = Guid.NewGuid();
    [MaxLength(24)] public string ChildName { get; set; } = "";
    /// <summary>m | f</summary>
    [MaxLength(1)] public string ChildGender { get; set; } = "m";
    /// <summary>6-9 | 10-12 | 13-17 | 18+</summary>
    [MaxLength(5)] public string ChildAge { get; set; } = "13-17";
    /// <summary>father | mother</summary>
    [MaxLength(6)] public string ParentRole { get; set; } = "father";
    public DateTime CreatedAt { get; set; }
    public DateTime LastSeenAt { get; set; }

    public List<LessonResult> Lessons { get; set; } = new();
    public List<Reflection> Reflections { get; set; } = new();
    public List<SanadCall> SanadCalls { get; set; } = new();
}

/// <summary>وحدة تعليمية من بنك الأسئلة.</summary>
public class Unit
{
    [MaxLength(8)] public string Id { get; set; } = "";
    [MaxLength(80)] public string Title { get; set; } = "";
    [MaxLength(300)] public string Description { get; set; } = "";
    [MaxLength(16)] public string Color { get; set; } = "";
    /// <summary>child | parent</summary>
    [MaxLength(6)] public string Audience { get; set; } = "child";
    public int SortOrder { get; set; }

    public List<Question> Questions { get; set; } = new();
    public List<UnitScripture> Scriptures { get; set; } = new();
}

/// <summary>سؤال: صح/خطأ أو اختيار من متعدد (له خيارات) أو تأمل مفتوح (بلا خيارات).</summary>
public class Question
{
    [MaxLength(16)] public string Id { get; set; } = "";
    [MaxLength(8)] public string UnitId { get; set; } = "";
    public Unit? Unit { get; set; }
    /// <summary>المستوى ١–٣ للابن، و٠ للوالد وتحديد المستوى</summary>
    public byte Level { get; set; }
    /// <summary>tf | mc | open</summary>
    [MaxLength(4)] public string Type { get; set; } = "";
    [MaxLength(400)] public string Text { get; set; } = "";
    [MaxLength(600)] public string? Explanation { get; set; }
    [MaxLength(120)] public string? Focus { get; set; }
    /// <summary>مرتكز شرعي لأسئلة الثوابت: prayer | see</summary>
    [MaxLength(8)] public string? Anchor { get; set; }
    public int SortOrder { get; set; }

    public List<QuestionOption> Options { get; set; } = new();
}

/// <summary>خيار في سؤال مغلق. قيد فريد يضمن إجابة صحيحة واحدة على الأكثر لكل سؤال.</summary>
public class QuestionOption
{
    public int Id { get; set; }
    [MaxLength(16)] public string QuestionId { get; set; } = "";
    public Question? Question { get; set; }
    /// <summary>ترتيب الخيار (يبدأ من ٠) كما يرسله المتصفح</summary>
    public byte OptionIndex { get; set; }
    [MaxLength(300)] public string Text { get; set; } = "";
    public bool IsCorrect { get; set; }
}

/// <summary>آية بنصها الحرفي من المصحف، أو حديث صحيح/حسن من HadeethEnc.</summary>
public class ScriptureText
{
    [MaxLength(16)] public string Id { get; set; } = "";
    /// <summary>verse | hadith</summary>
    [MaxLength(6)] public string Kind { get; set; } = "";
    [MaxLength(4000)] public string Text { get; set; } = "";
    [MaxLength(80)] public string Book { get; set; } = "";
    [MaxLength(80)] public string Chapter { get; set; } = "";
    [MaxLength(200)] public string Attribution { get; set; } = "";
    /// <summary>sahih | hasan (للأحاديث فقط)</summary>
    [MaxLength(5)] public string? Grade { get; set; }
    [MaxLength(200)] public string Url { get; set; } = "";
    /// <summary>all | parent</summary>
    [MaxLength(6)] public string Audience { get; set; } = "all";
    public byte MinAge { get; set; }

    public List<UnitScripture> Units { get; set; } = new();
}

/// <summary>ربط متعدد-لمتعدد بين الوحدات والنصوص الشرعية.</summary>
public class UnitScripture
{
    [MaxLength(8)] public string UnitId { get; set; } = "";
    public Unit? Unit { get; set; }
    [MaxLength(16)] public string ScriptureId { get; set; } = "";
    public ScriptureText? Scripture { get; set; }
    public int SortOrder { get; set; }
}

/// <summary>مبدأ من مبادئ أخلاقيات الذكاء الاصطناعي (سدايا).</summary>
public class SafetyPrinciple
{
    [MaxLength(32)] public string Id { get; set; } = "";
    [MaxLength(80)] public string NameAr { get; set; } = "";
    public List<SafetyRule> Rules { get; set; } = new();
}

/// <summary>قاعدة حتمية تفحص مخرجات النموذج، وتتبع مبدأً واحدًا.</summary>
public class SafetyRule
{
    [MaxLength(32)] public string Id { get; set; } = "";
    [MaxLength(32)] public string PrincipleId { get; set; } = "";
    public SafetyPrinciple? Principle { get; set; }
    [MaxLength(200)] public string Description { get; set; } = "";
}

/// <summary>نتيجة درس مكتمل — أرقام فقط.</summary>
public class LessonResult
{
    public long Id { get; set; }
    public int FamilyId { get; set; }
    public Family? Family { get; set; }
    /// <summary>child | parent</summary>
    [MaxLength(6)] public string Who { get; set; } = "child";
    /// <summary>lesson | placement | demo | fam</summary>
    [MaxLength(10)] public string Kind { get; set; } = "lesson";
    [MaxLength(8)] public string? UnitId { get; set; }
    public Unit? Unit { get; set; }
    public byte? Node { get; set; }
    public byte Correct { get; set; }
    public byte Graded { get; set; }
    public int Xp { get; set; }
    public byte LevelAfter { get; set; }
    public bool Failed { get; set; }
    public DateTime CompletedAt { get; set; }

    /// <summary>الدقة كنسبة مئوية (محسوبة، لا تُخزَّن)</summary>
    public int? AccuracyPercent => Graded > 0 ? (int)Math.Round(100.0 * Correct / Graded) : null;
}

/// <summary>قراءة الذكاء الاصطناعي لإجابة تأمل: العمق والمهارة والموضوع — نص الإجابة لا يُحفظ أبدًا.</summary>
public class Reflection
{
    public long Id { get; set; }
    public int FamilyId { get; set; }
    public Family? Family { get; set; }
    [MaxLength(6)] public string Who { get; set; } = "child";
    /// <summary>السؤال من البنك؛ null إن كان سؤالًا ولّده الذكاء الاصطناعي</summary>
    [MaxLength(16)] public string? QuestionId { get; set; }
    public Question? Question { get; set; }
    public bool IsGenerated { get; set; }
    [MaxLength(8)] public string? UnitId { get; set; }
    public Unit? Unit { get; set; }
    public byte? Depth { get; set; }
    [MaxLength(32)] public string? Skill { get; set; }
    [MaxLength(40)] public string? Theme { get; set; }
    public bool UsedAi { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>دور في مكالمة «سند»: مصدر الرد وزمنه — بلا نص المحادثة.</summary>
public class SanadCall
{
    public long Id { get; set; }
    public int FamilyId { get; set; }
    public Family? Family { get; set; }
    [MaxLength(6)] public string Who { get; set; } = "child";
    /// <summary>open | reply | close</summary>
    [MaxLength(5)] public string Phase { get; set; } = "reply";
    /// <summary>ai | fallback | scripture | vetted | risk | silent</summary>
    [MaxLength(10)] public string Source { get; set; } = "ai";
    public bool Voice { get; set; }
    public int LatencyMs { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>سجل تدقيق: مخرج منعته ضوابط سدايا — القاعدة والحقل فقط، للإضافة فقط (لا تعديل ولا حذف).</summary>
public class GuardrailEvent
{
    public long Id { get; set; }
    public int? FamilyId { get; set; }
    public Family? Family { get; set; }
    [MaxLength(32)] public string RuleId { get; set; } = "";
    public SafetyRule? Rule { get; set; }
    [MaxLength(32)] public string Endpoint { get; set; } = "";
    [MaxLength(64)] public string Field { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

// ---------- عروض SQL (Views) للقراءة فقط ----------

/// <summary>vw_UnitAccuracy: الدقة المجمّعة لكل وحدة.</summary>
public class UnitAccuracyRow
{
    public string UnitId { get; set; } = "";
    public string Title { get; set; } = "";
    public string Audience { get; set; } = "";
    public int SortOrder { get; set; }
    public int Lessons { get; set; }
    public int? AccuracyPercent { get; set; }
}

/// <summary>vw_FamilySummary: ملخص كل أسرة.</summary>
public class FamilySummaryRow
{
    public int FamilyId { get; set; }
    public string ChildName { get; set; } = "";
    public string ChildGender { get; set; } = "";
    public string ChildAge { get; set; } = "";
    public string ParentRole { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime LastSeenAt { get; set; }
    public int Lessons { get; set; }
    public int TotalXp { get; set; }
    public int? AccuracyPercent { get; set; }
    public decimal? AvgDepth { get; set; }
    public DateTime? LastLessonAt { get; set; }
}
