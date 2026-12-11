using Microsoft.EntityFrameworkCore;
using Wifaq.Web.Core;
using Wifaq.Web.Data.Entities;
using Wifaq.Web.Knowledge;

namespace Wifaq.Web.Data;

/// <summary>يملأ جداول المحتوى (الوحدات، الأسئلة، النصوص الشرعية) من بنك الأسئلة والمكتبة الموثّقة عند أول تشغيل.</summary>
public static class DbSeeder
{
    public static async Task SeedAsync(WifaqDbContext db, GameBank bank, UnitRefs refs, ILogger log)
    {
        if (await db.Units.AnyAsync()) return;

        int unitOrder = 0;
        foreach (var u in bank.ChildUnits.Concat(bank.ParentUnits))
        {
            var unit = new Entities.Unit
            {
                Id = u.Id, Title = u.Title, Description = u.Desc, Color = u.Color,
                Audience = u.ForParent ? "parent" : "child", SortOrder = unitOrder++
            };
            int q = 0;
            foreach (var it in u.AllItems())
                unit.Questions.Add(new Question
                {
                    Id = it.Id, Level = it.Lv, Type = it.T, Text = it.Q,
                    Options = it.Opts is null ? null : string.Join("\n", it.Opts),
                    CorrectIndex = it.A, Explanation = it.Why, Focus = it.Focus, Anchor = it.Anchor, SortOrder = q++
                });
            db.Units.Add(unit);
        }

        var texts = new Dictionary<string, ScriptureText>();
        foreach (var u in bank.ChildUnits.Concat(bank.ParentUnits))
        {
            int i = 0;
            foreach (var r in refs.For(u.Id, "parent", null))
            {
                if (!texts.TryGetValue(r.Id, out var s))
                {
                    s = new ScriptureText
                    {
                        Id = r.Id, Kind = r.Kind, Text = r.Text, Book = r.Book, Chapter = r.Chapter, Attribution = r.Attribution,
                        Grade = r.Grade, Url = r.Url, Audience = r.Audience, MinAge = r.MinAge
                    };
                    texts[r.Id] = s;
                    db.ScriptureTexts.Add(s);
                }
                db.UnitScriptures.Add(new UnitScripture { UnitId = u.Id, ScriptureId = r.Id, SortOrder = i++ });
            }
        }

        await db.SaveChangesAsync();
        log.LogInformation("قاعدة البيانات: أُضيفت {Units} وحدات و{Questions} سؤالًا و{Texts} نصًا موثّقًا",
            await db.Units.CountAsync(), await db.Questions.CountAsync(), texts.Count);
    }
}
