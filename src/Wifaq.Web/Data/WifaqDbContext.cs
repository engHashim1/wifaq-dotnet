using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Wifaq.Web.Data.Entities;
using Wifaq.Web.Safety;

namespace Wifaq.Web.Data;

/// <summary>
/// قاعدة بيانات «وفاق» المحلية (SQL Server) عبر Entity Framework Core.
/// السلامة على مستوى القاعدة نفسها لا الكود فقط: مفاتيح أجنبية، قيود CHECK و UNIQUE، قيم افتراضية من الخادم،
/// وحذف متتالٍ محسوب (حذف الأسرة يحذف بياناتها، أما المحتوى المرجعي فلا يُحذف ما دام مستخدمًا).
/// </summary>
public class WifaqDbContext(DbContextOptions<WifaqDbContext> options) : DbContext(options)
{
    public DbSet<Family> Families => Set<Family>();
    public DbSet<Unit> Units => Set<Unit>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<QuestionOption> QuestionOptions => Set<QuestionOption>();
    public DbSet<ScriptureText> ScriptureTexts => Set<ScriptureText>();
    public DbSet<UnitScripture> UnitScriptures => Set<UnitScripture>();
    public DbSet<SafetyPrinciple> SafetyPrinciples => Set<SafetyPrinciple>();
    public DbSet<SafetyRule> SafetyRules => Set<SafetyRule>();
    public DbSet<LessonResult> LessonResults => Set<LessonResult>();
    public DbSet<Reflection> Reflections => Set<Reflection>();
    public DbSet<SanadCall> SanadCalls => Set<SanadCall>();
    public DbSet<GuardrailEvent> GuardrailEvents => Set<GuardrailEvent>();

    /// <summary>عرض SQL: الدقة لكل وحدة.</summary>
    public DbSet<UnitAccuracyRow> UnitAccuracy => Set<UnitAccuracyRow>();
    /// <summary>عرض SQL: ملخص كل أسرة.</summary>
    public DbSet<FamilySummaryRow> FamilySummaries => Set<FamilySummaryRow>();

    private const string Now = "SYSUTCDATETIME()";

    /// <summary>رموز ثابتة (u0، child، sahih…) تُخزَّن varchar لا nvarchar: أصغر وأسرع في الفهارس.</summary>
    private static void Codes<T>(EntityTypeBuilder<T> e, params string[] props) where T : class
    {
        foreach (var p in props) e.Property(p).IsUnicode(false);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        // ---------------- المحتوى ----------------
        b.Entity<Unit>(e =>
        {
            Codes(e, nameof(Unit.Id), nameof(Unit.Color), nameof(Unit.Audience));
            e.HasMany(x => x.Questions).WithOne(x => x.Unit!).HasForeignKey(x => x.UnitId).OnDelete(DeleteBehavior.Cascade);
            e.ToTable(t => t.HasCheckConstraint("CK_Units_Audience", "[Audience] IN ('child','parent')"));
        });

        b.Entity<Question>(e =>
        {
            Codes(e, nameof(Question.Id), nameof(Question.UnitId), nameof(Question.Type), nameof(Question.Anchor));
            e.HasIndex(x => new { x.UnitId, x.Level, x.SortOrder }).IsUnique();
            e.HasMany(x => x.Options).WithOne(x => x.Question!).HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Cascade);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Questions_Type", "[Type] IN ('tf','mc','open')");
                t.HasCheckConstraint("CK_Questions_Level", "[Level] BETWEEN 0 AND 3");
                t.HasCheckConstraint("CK_Questions_Anchor", "[Anchor] IS NULL OR [Anchor] IN ('prayer','see')");
            });
        });

        b.Entity<QuestionOption>(e =>
        {
            Codes(e, nameof(QuestionOption.QuestionId));
            e.HasIndex(x => new { x.QuestionId, x.OptionIndex }).IsUnique();
            // إجابة صحيحة واحدة على الأكثر لكل سؤال — يفرضها فهرس فريد مُرشَّح على مستوى القاعدة
            e.HasIndex(x => x.QuestionId).IsUnique().HasFilter("[IsCorrect] = 1").HasDatabaseName("UX_QuestionOptions_OneCorrect");
            e.ToTable(t => t.HasCheckConstraint("CK_QuestionOptions_Index", "[OptionIndex] BETWEEN 0 AND 9"));
        });

        b.Entity<ScriptureText>(e =>
        {
            Codes(e, nameof(ScriptureText.Id), nameof(ScriptureText.Kind), nameof(ScriptureText.Grade), nameof(ScriptureText.Url), nameof(ScriptureText.Audience));
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_ScriptureTexts_Kind", "[Kind] IN ('verse','hadith')");
                // الحديث يجب أن يكون صحيحًا أو حسنًا، والآية بلا درجة
                // IS NOT NULL صريحة: في SQL مقارنة NULL تعطي UNKNOWN، والقيد يقبل UNKNOWN — فبدونها يمر حديث بلا درجة
                t.HasCheckConstraint("CK_ScriptureTexts_Grade", "([Kind] = 'hadith' AND [Grade] IS NOT NULL AND [Grade] IN ('sahih','hasan')) OR ([Kind] = 'verse' AND [Grade] IS NULL)");
                t.HasCheckConstraint("CK_ScriptureTexts_Audience", "[Audience] IN ('all','parent')");
                t.HasCheckConstraint("CK_ScriptureTexts_Url", "[Url] LIKE 'https://%'");
            });
        });

        b.Entity<UnitScripture>(e =>
        {
            Codes(e, nameof(UnitScripture.UnitId), nameof(UnitScripture.ScriptureId));
            e.HasKey(x => new { x.UnitId, x.ScriptureId });
            e.HasOne(x => x.Unit).WithMany(x => x.Scriptures).HasForeignKey(x => x.UnitId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Scripture).WithMany(x => x.Units).HasForeignKey(x => x.ScriptureId).OnDelete(DeleteBehavior.Restrict);
        });

        // ---------------- المرجعيات: مبادئ سدايا وقواعدها (بيانات مرجعية داخل الترحيل نفسه) ----------------
        b.Entity<SafetyPrinciple>(e =>
        {
            Codes(e, nameof(SafetyPrinciple.Id));
            e.HasData(Guardrails.Principles.Select(p => new SafetyPrinciple { Id = p.Key, NameAr = p.Value }));
        });
        b.Entity<SafetyRule>(e =>
        {
            Codes(e, nameof(SafetyRule.Id), nameof(SafetyRule.PrincipleId));
            e.HasOne(x => x.Principle).WithMany(x => x.Rules).HasForeignKey(x => x.PrincipleId).OnDelete(DeleteBehavior.Restrict);
            e.HasData(Guardrails.Rules.Select(r => new SafetyRule { Id = r.Key, PrincipleId = r.Value.Principle, Description = r.Value.Desc }));
        });

        // ---------------- بيانات الاستخدام ----------------
        b.Entity<Family>(e =>
        {
            Codes(e, nameof(Family.ChildGender), nameof(Family.ChildAge), nameof(Family.ParentRole));
            e.HasIndex(x => x.PublicId).IsUnique();
            e.HasIndex(x => x.LastSeenAt);
            e.Property(x => x.PublicId).HasDefaultValueSql("NEWID()");
            e.Property(x => x.CreatedAt).HasDefaultValueSql(Now);
            e.Property(x => x.LastSeenAt).HasDefaultValueSql(Now);
            e.HasMany(x => x.Lessons).WithOne(x => x.Family!).HasForeignKey(x => x.FamilyId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Reflections).WithOne(x => x.Family!).HasForeignKey(x => x.FamilyId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.SanadCalls).WithOne(x => x.Family!).HasForeignKey(x => x.FamilyId).OnDelete(DeleteBehavior.Cascade);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Families_Gender", "[ChildGender] IN ('m','f')");
                t.HasCheckConstraint("CK_Families_Age", "[ChildAge] IN ('6-9','10-12','13-17','18+')");
                t.HasCheckConstraint("CK_Families_Role", "[ParentRole] IN ('father','mother')");
                t.HasCheckConstraint("CK_Families_Name", "LEN([ChildName]) BETWEEN 1 AND 24");
                t.HasCheckConstraint("CK_Families_Dates", "[LastSeenAt] >= [CreatedAt]");
            });
        });

        b.Entity<LessonResult>(e =>
        {
            Codes(e, nameof(LessonResult.Who), nameof(LessonResult.Kind), nameof(LessonResult.UnitId));
            e.HasOne(x => x.Unit).WithMany().HasForeignKey(x => x.UnitId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.FamilyId, x.CompletedAt });
            e.HasIndex(x => x.UnitId);
            e.Property(x => x.CompletedAt).HasDefaultValueSql(Now);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_LessonResults_Who", "[Who] IN ('child','parent')");
                t.HasCheckConstraint("CK_LessonResults_Kind", "[Kind] IN ('lesson','placement','demo','fam')");
                t.HasCheckConstraint("CK_LessonResults_Score", "[Correct] <= [Graded]");
                t.HasCheckConstraint("CK_LessonResults_Xp", "[Xp] BETWEEN 0 AND 10000");
                t.HasCheckConstraint("CK_LessonResults_Level", "[LevelAfter] BETWEEN 0 AND 3");
            });
        });

        b.Entity<Reflection>(e =>
        {
            Codes(e, nameof(Reflection.Who), nameof(Reflection.QuestionId), nameof(Reflection.UnitId));
            e.HasOne(x => x.Question).WithMany().HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Unit).WithMany().HasForeignKey(x => x.UnitId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.FamilyId, x.CreatedAt });
            e.Property(x => x.CreatedAt).HasDefaultValueSql(Now);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Reflections_Who", "[Who] IN ('child','parent')");
                t.HasCheckConstraint("CK_Reflections_Depth", "[Depth] IS NULL OR [Depth] BETWEEN 1 AND 3");
                // سؤال من البنك له رقم، والسؤال المولّد بلا رقم — لا الاثنان ولا لا شيء
                t.HasCheckConstraint("CK_Reflections_Source", "([IsGenerated] = 1 AND [QuestionId] IS NULL) OR ([IsGenerated] = 0 AND [QuestionId] IS NOT NULL)");
            });
        });

        b.Entity<SanadCall>(e =>
        {
            Codes(e, nameof(SanadCall.Who), nameof(SanadCall.Phase), nameof(SanadCall.Source));
            e.HasIndex(x => new { x.FamilyId, x.CreatedAt });
            e.Property(x => x.CreatedAt).HasDefaultValueSql(Now);
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_SanadCalls_Who", "[Who] IN ('child','parent')");
                t.HasCheckConstraint("CK_SanadCalls_Phase", "[Phase] IN ('open','reply','close')");
                t.HasCheckConstraint("CK_SanadCalls_Source", "[Source] IN ('ai','fallback','scripture','vetted','risk','silent')");
                t.HasCheckConstraint("CK_SanadCalls_Latency", "[LatencyMs] BETWEEN 0 AND 600000");
            });
        });

        b.Entity<GuardrailEvent>(e =>
        {
            Codes(e, nameof(GuardrailEvent.RuleId), nameof(GuardrailEvent.Endpoint), nameof(GuardrailEvent.Field));
            e.HasOne(x => x.Family).WithMany().HasForeignKey(x => x.FamilyId).OnDelete(DeleteBehavior.SetNull);
            e.HasOne(x => x.Rule).WithMany().HasForeignKey(x => x.RuleId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.CreatedAt);
            e.HasIndex(x => x.RuleId);
            e.Property(x => x.CreatedAt).HasDefaultValueSql(Now);
        });

        // ---------------- العروض (Views): تُنشأ في ترحيل DatabaseObjects ----------------
        b.Entity<UnitAccuracyRow>(e => { e.HasNoKey(); e.ToView("vw_UnitAccuracy"); });
        b.Entity<FamilySummaryRow>(e => { e.HasNoKey(); e.ToView("vw_FamilySummary"); e.Property(x => x.AvgDepth).HasPrecision(3, 2); });
    }
}
