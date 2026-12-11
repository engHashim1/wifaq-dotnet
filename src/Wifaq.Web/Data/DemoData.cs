using Microsoft.EntityFrameworkCore;
using Wifaq.Web.Data.Entities;

namespace Wifaq.Web.Data;

/// <summary>
/// بيانات تجريبية وهمية لعرض لوحة الإدارة (أسماء غير حقيقية). تُضاف فقط عند التشغيل بـ:
/// dotnet run --project src/Wifaq.Web -- --seed-demo
/// حتمية (بذرة ثابتة) كي تعطي النتائج نفسها في كل مرة.
/// </summary>
public static class DemoData
{
    private static readonly (string Name, string G, string Age, string Role)[] Families =
    [
        ("فيصل", "m", "10-12", "father"), ("سارة", "f", "13-17", "mother"), ("عبدالله", "m", "6-9", "mother"),
        ("ريم", "f", "10-12", "father"), ("خالد", "m", "13-17", "father"), ("نورة", "f", "6-9", "mother"),
        ("تركي", "m", "18+", "father"), ("لمى", "f", "13-17", "mother")
    ];
    private static readonly string[] Skills = ["التثبّت", "التعليل", "الموازنة", "التعاطف", "الحل العملي", "طرح الأسئلة"];
    private static readonly string[] Themes = ["التثبت من الأخبار", "الصحبة الطيبة", "الاعتدال في الجوال", "احترام الرأي الآخر", "الإشاعات في القروبات", "الحوار مع الوالدين"];
    private static readonly string[] Sources = ["ai", "ai", "ai", "ai", "ai", "fallback", "scripture", "vetted"];

    public static async Task<int> SeedAsync(WifaqDbContext db)
    {
        if (await db.Families.AnyAsync(f => f.ChildName == "لمى" && f.Lessons.Any())) return 0;
        var rnd = new Random(42);
        var now = DateTime.UtcNow;
        var childUnits = await db.Units.Where(u => u.Audience == "child" && u.Id != "pl").Select(u => u.Id).ToListAsync();
        var parentUnits = await db.Units.Where(u => u.Audience == "parent").Select(u => u.Id).ToListAsync();
        var openQuestions = await db.Questions.Where(q => q.Type == "open").Select(q => new { q.Id, q.UnitId }).ToListAsync();
        var rules = await db.SafetyRules.Select(r => r.Id).ToListAsync();

        foreach (var (name, g, age, role) in Families)
        {
            var created = now.AddDays(-rnd.Next(10, 40)).AddMinutes(-rnd.Next(0, 600));
            var f = new Family { ChildName = name, ChildGender = g, ChildAge = age, ParentRole = role, CreatedAt = created, LastSeenAt = created };
            db.Families.Add(f);
            var level = (byte)rnd.Next(1, 3);
            var t = created;
            int lessons = rnd.Next(4, 14);
            for (int i = 0; i < lessons; i++)
            {
                t = t.AddHours(rnd.Next(10, 50));
                if (t > now) t = now.AddMinutes(-rnd.Next(5, 300));
                var parent = rnd.NextDouble() < 0.3;
                var unit = parent ? parentUnits[rnd.Next(parentUnits.Count)] : childUnits[rnd.Next(childUnits.Count)];
                var graded = (byte)rnd.Next(4, 7);
                var correct = (byte)Math.Min(graded, rnd.Next(graded / 2, graded + 1));
                if (!parent && correct * 1.0 / graded >= 0.8 && level < 3 && rnd.NextDouble() < 0.4) level++;
                f.Lessons.Add(new LessonResult
                {
                    Who = parent ? "parent" : "child", Kind = i == 0 && !parent ? "placement" : "lesson", UnitId = i == 0 && !parent ? null : unit,
                    Node = i == 0 && !parent ? null : (byte)rnd.Next(0, 4), Correct = correct, Graded = graded,
                    Xp = 10 * correct + 15 + (correct == graded ? 10 : 0), LevelAfter = level, CompletedAt = t
                });
                var q = openQuestions.Where(x => x.UnitId == unit).Select(x => x.Id).FirstOrDefault();
                if (q is not null && rnd.NextDouble() < 0.8)
                    f.Reflections.Add(new Reflection
                    {
                        Who = parent ? "parent" : "child", QuestionId = q, UnitId = unit, Depth = (byte)rnd.Next(1, 4),
                        Skill = parent ? null : Skills[rnd.Next(Skills.Length)], Theme = Themes[rnd.Next(Themes.Length)], UsedAi = rnd.NextDouble() < 0.9, CreatedAt = t
                    });
                for (int k = 0, n = rnd.Next(1, 6); k < n; k++)
                    f.SanadCalls.Add(new SanadCall
                    {
                        Who = parent ? "parent" : "child", Phase = k == 0 ? "open" : k == n - 1 && n > 2 ? "close" : "reply",
                        Source = k == 0 ? "ai" : Sources[rnd.Next(Sources.Length)], Voice = rnd.NextDouble() < 0.6, LatencyMs = rnd.Next(700, 4200), CreatedAt = t.AddSeconds(30 * (k + 1))
                    });
            }
            f.LastSeenAt = t > f.CreatedAt ? t : f.CreatedAt;
            await db.SaveChangesAsync();
            for (int k = 0, n = rnd.Next(0, 3); k < n; k++)
                db.GuardrailEvents.Add(new GuardrailEvent
                {
                    FamilyId = f.Id, RuleId = rules[rnd.Next(rules.Count)], Endpoint = rnd.NextDouble() < 0.5 ? "game.sanad" : "game.reflect",
                    Field = rnd.NextDouble() < 0.5 ? "say" : "praise", CreatedAt = f.LastSeenAt
                });
        }
        await db.SaveChangesAsync();
        return Families.Length;
    }
}
