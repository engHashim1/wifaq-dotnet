using Microsoft.EntityFrameworkCore;
using Wifaq.Web.Data.Entities;

namespace Wifaq.Web.Data;

/// <summary>قاعدة بيانات «وفاق» المحلية (SQL Server LocalDB) عبر Entity Framework Core.</summary>
public class WifaqDbContext(DbContextOptions<WifaqDbContext> options) : DbContext(options)
{
    public DbSet<Family> Families => Set<Family>();
    public DbSet<Unit> Units => Set<Unit>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<ScriptureText> ScriptureTexts => Set<ScriptureText>();
    public DbSet<UnitScripture> UnitScriptures => Set<UnitScripture>();
    public DbSet<LessonResult> LessonResults => Set<LessonResult>();
    public DbSet<Reflection> Reflections => Set<Reflection>();
    public DbSet<SanadCall> SanadCalls => Set<SanadCall>();
    public DbSet<GuardrailEvent> GuardrailEvents => Set<GuardrailEvent>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Family>(e =>
        {
            e.HasIndex(x => x.PublicId).IsUnique();
            e.HasMany(x => x.Lessons).WithOne(x => x.Family!).HasForeignKey(x => x.FamilyId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Reflections).WithOne(x => x.Family!).HasForeignKey(x => x.FamilyId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.SanadCalls).WithOne(x => x.Family!).HasForeignKey(x => x.FamilyId).OnDelete(DeleteBehavior.Cascade);
            e.ToTable(t => t.HasCheckConstraint("CK_Family_Gender", "[ChildGender] IN ('m','f')"));
            e.ToTable(t => t.HasCheckConstraint("CK_Family_Role", "[ParentRole] IN ('father','mother')"));
        });

        b.Entity<Unit>(e =>
        {
            e.HasMany(x => x.Questions).WithOne(x => x.Unit!).HasForeignKey(x => x.UnitId).OnDelete(DeleteBehavior.Cascade);
            e.ToTable(t => t.HasCheckConstraint("CK_Unit_Audience", "[Audience] IN ('child','parent')"));
        });

        b.Entity<Question>(e =>
        {
            e.HasIndex(x => new { x.UnitId, x.Level, x.SortOrder });
            e.ToTable(t => t.HasCheckConstraint("CK_Question_Type", "[Type] IN ('tf','mc','open')"));
            e.ToTable(t => t.HasCheckConstraint("CK_Question_Level", "[Level] BETWEEN 0 AND 3"));
        });

        b.Entity<UnitScripture>(e =>
        {
            e.HasKey(x => new { x.UnitId, x.ScriptureId });
            e.HasOne(x => x.Unit).WithMany(x => x.Scriptures).HasForeignKey(x => x.UnitId);
            e.HasOne(x => x.Scripture).WithMany(x => x.Units).HasForeignKey(x => x.ScriptureId);
        });

        b.Entity<LessonResult>(e =>
        {
            e.HasOne(x => x.Unit).WithMany().HasForeignKey(x => x.UnitId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => new { x.FamilyId, x.CompletedAt });
            e.ToTable(t => t.HasCheckConstraint("CK_Lesson_Score", "[Correct] >= 0 AND [Graded] >= 0 AND [Correct] <= [Graded]"));
        });

        b.Entity<Reflection>(e =>
        {
            e.HasIndex(x => new { x.FamilyId, x.CreatedAt });
            e.ToTable(t => t.HasCheckConstraint("CK_Reflection_Depth", "[Depth] IS NULL OR [Depth] BETWEEN 1 AND 3"));
        });

        b.Entity<SanadCall>(e => e.HasIndex(x => new { x.FamilyId, x.CreatedAt }));

        b.Entity<GuardrailEvent>(e =>
        {
            e.HasOne(x => x.Family).WithMany().HasForeignKey(x => x.FamilyId).OnDelete(DeleteBehavior.SetNull);
            e.HasIndex(x => x.CreatedAt);
        });
    }
}
