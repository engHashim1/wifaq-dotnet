using System.ComponentModel.DataAnnotations;

namespace Wifaq.Web.Data.Entities;

/// <summary>أسرة تلعب «وفاق» على هذا الجهاز. لا بريد ولا رقم ولا كلمة مرور — فقط ما يلزم لصياغة الخطاب.</summary>
public class Family
{
    public int Id { get; set; }
    /// <summary>المعرّف الذي يحفظه المتصفح (لا يُكشف رقم الصف الداخلي)</summary>
    public Guid PublicId { get; set; } = Guid.NewGuid();
    [MaxLength(24)] public string ChildName { get; set; } = "";
    /// <summary>m | f</summary>
    [MaxLength(1)] public string ChildGender { get; set; } = "m";
    /// <summary>6-9 | 10-12 | 13-17 | 18+</summary>
    [MaxLength(8)] public string ChildAge { get; set; } = "13-17";
    /// <summary>father | mother</summary>
    [MaxLength(8)] public string ParentRole { get; set; } = "father";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime LastSeenAt { get; set; } = DateTime.UtcNow;

    public List<LessonResult> Lessons { get; set; } = new();
    public List<Reflection> Reflections { get; set; } = new();
    public List<SanadCall> SanadCalls { get; set; } = new();
}

/// <summary>وحدة تعليمية (من بنك الأسئلة).</summary>
public class Unit
{
    [MaxLength(8)] public string Id { get; set; } = "";
    [MaxLength(80)] public string Title { get; set; } = "";
    [MaxLength(300)] public string Description { get; set; } = "";
    [MaxLength(16)] public string Color { get; set; } = "";
    /// <summary>child | parent</summary>
    [MaxLength(8)] public string Audience { get; set; } = "child";
    public int SortOrder { get; set; }

    public List<Question> Questions { get; set; } = new();
    public List<UnitScripture> Scriptures { get; set; } = new();
}

/// <summary>سؤال في الوحدة: صح/خطأ، اختيار من متعدد، أو تأمل مفتوح.</summary>
public class Question
{
    [MaxLength(16)] public string Id { get; set; } = "";
    [MaxLength(8)] public string UnitId { get; set; } = "";
    public Unit? Unit { get; set; }
    /// <summary>المستوى ١–٣ للابن، و٠ للوالد</summary>
    public int Level { get; set; }
    /// <summary>tf | mc | open</summary>
    [MaxLength(8)] public string Type { get; set; } = "";
    [MaxLength(400)] public string Text { get; set; } = "";
    /// <summary>الخيارات مفصولة بسطر جديد (للأسئلة المغلقة)</summary>
    public string? Options { get; set; }
    public int? CorrectIndex { get; set; }
    public string? Explanation { get; set; }
    [MaxLength(120)] public string? Focus { get; set; }
    [MaxLength(16)] public string? Anchor { get; set; }
    public int SortOrder { get; set; }
}

/// <summary>آية أو حديث موثّق (نص حرفي من المصحف أو من HadeethEnc، صحيح أو حسن).</summary>
public class ScriptureText
{
    [MaxLength(16)] public string Id { get; set; } = "";
    /// <summary>verse | hadith</summary>
    [MaxLength(8)] public string Kind { get; set; } = "";
    public string Text { get; set; } = "";
    [MaxLength(80)] public string Book { get; set; } = "";
    [MaxLength(80)] public string Chapter { get; set; } = "";
    [MaxLength(200)] public string Attribution { get; set; } = "";
    [MaxLength(8)] public string? Grade { get; set; }
    [MaxLength(200)] public string Url { get; set; } = "";
    /// <summary>all | parent</summary>
    [MaxLength(8)] public string Audience { get; set; } = "all";
    public int MinAge { get; set; }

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

/// <summary>نتيجة درس مكتمل — أرقام فقط.</summary>
public class LessonResult
{
    public int Id { get; set; }
    public int FamilyId { get; set; }
    public Family? Family { get; set; }
    /// <summary>child | parent</summary>
    [MaxLength(8)] public string Who { get; set; } = "child";
    /// <summary>lesson | placement | demo | fam</summary>
    [MaxLength(12)] public string Kind { get; set; } = "lesson";
    [MaxLength(8)] public string? UnitId { get; set; }
    public Unit? Unit { get; set; }
    public int? Node { get; set; }
    public int Correct { get; set; }
    public int Graded { get; set; }
    public int Xp { get; set; }
    public int LevelAfter { get; set; }
    public bool Failed { get; set; }
    public DateTime CompletedAt { get; set; } = DateTime.UtcNow;

    /// <summary>الدقة كنسبة مئوية (محسوبة، لا تُخزَّن)</summary>
    public int? AccuracyPercent => Graded > 0 ? (int)Math.Round(100.0 * Correct / Graded) : null;
}

/// <summary>قراءة الذكاء الاصطناعي لإجابة تأمل: العمق والمهارة والموضوع فقط — نص الإجابة لا يُحفظ أبدًا.</summary>
public class Reflection
{
    public int Id { get; set; }
    public int FamilyId { get; set; }
    public Family? Family { get; set; }
    [MaxLength(8)] public string Who { get; set; } = "child";
    [MaxLength(16)] public string QuestionId { get; set; } = "";
    [MaxLength(8)] public string? UnitId { get; set; }
    public int? Depth { get; set; }
    [MaxLength(32)] public string? Skill { get; set; }
    [MaxLength(40)] public string? Theme { get; set; }
    public bool UsedAi { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>دور في مكالمة «سند»: من أين جاء الرد وكم استغرق — بلا نص المحادثة.</summary>
public class SanadCall
{
    public int Id { get; set; }
    public int FamilyId { get; set; }
    public Family? Family { get; set; }
    [MaxLength(8)] public string Who { get; set; } = "child";
    /// <summary>open | reply | close</summary>
    [MaxLength(8)] public string Phase { get; set; } = "reply";
    /// <summary>ai | fallback | scripture | vetted | risk | silent</summary>
    [MaxLength(12)] public string Source { get; set; } = "ai";
    public bool Voice { get; set; }
    public int LatencyMs { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>مخالفة لضوابط سدايا منعتها البوابات: المبدأ والقاعدة والحقل فقط.</summary>
public class GuardrailEvent
{
    public int Id { get; set; }
    public int? FamilyId { get; set; }
    public Family? Family { get; set; }
    [MaxLength(32)] public string Endpoint { get; set; } = "";
    [MaxLength(32)] public string PrincipleId { get; set; } = "";
    [MaxLength(32)] public string Rule { get; set; } = "";
    [MaxLength(64)] public string Field { get; set; } = "";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
