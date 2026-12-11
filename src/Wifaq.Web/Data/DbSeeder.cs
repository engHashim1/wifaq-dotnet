using Microsoft.EntityFrameworkCore;
using Wifaq.Web.Core;
using Wifaq.Web.Data.Entities;
using Wifaq.Web.Knowledge;

namespace Wifaq.Web.Data;

/// <summary>
/// يملأ جداول المحتوى (الوحدات، الأسئلة وخياراتها، النصوص الشرعية) من بنك الأسئلة والمكتبة الموثّقة عند أول تشغيل،
/// داخل معاملة واحدة: إما أن يُبذر المحتوى كاملًا أو لا شيء.
/// (مبادئ سدايا وقواعدها تُبذر داخل الترحيل نفسه عبر HasData.)
/// </summary>
public static class DbSeeder
{
    public static async Task SeedAsync(WifaqDbContext db, GameBank bank, UnitRefs refs, ILogger log)
    {
        if (await db.Units.AnyAsync()) return;
        await using var tx = await db.Database.BeginTransactionAsync();

        int unitOrder = 0;
        var placement = new GameUnit("pl", "تحديد المستوى", "أسئلة قصيرة تحدد مستوى تفكير الابن في البداية", "coral", false, [bank.PlacementOpen]);
        var all = bank.ChildUnits.Select(u => new GameUnit(u.Id, u.Title, u.Desc, u.Color, false, u.AllItems().ToList()))
            .Append(placement)
            .Concat(bank.ParentUnits.Select(u => new GameUnit(u.Id, u.Title, u.Desc, u.Color, true, u.AllItems().ToList())));

        foreach (var u in all)
        {
            var unit = new Entities.Unit { Id = u.Id, Title = u.Title, Description = u.Desc, Color = u.Color, Audience = u.ForParent ? "parent" : "child", SortOrder = unitOrder++ };
            int q = 0;
            foreach (var it in u.Items)
            {
                var question = new Question
                {
                    Id = it.Id, Level = (byte)it.Lv, Type = it.T, Text = it.Q, Explanation = it.Why, Focus = it.Focus, Anchor = it.Anchor, SortOrder = q++
                };
                for (int i = 0; i < (it.Opts?.Count ?? 0); i++)
                    question.Options.Add(new QuestionOption { OptionIndex = (byte)i, Text = it.Opts![i], IsCorrect = it.A == i });
                unit.Questions.Add(question);
            }
            db.Units.Add(unit);
        }

        var texts = new Dictionary<string, ScriptureText>();
        foreach (var u in bank.ChildUnits.Concat(bank.ParentUnits))
        {
            int i = 0;
            foreach (var r in refs.For(u.Id, "parent", null))
            {
                if (!texts.ContainsKey(r.Id))
                {
                    var s = new ScriptureText
                    {
                        Id = r.Id, Kind = r.Kind, Text = r.Text, Book = r.Book, Chapter = r.Chapter, Attribution = r.Attribution,
                        Grade = r.Kind == "hadith" ? r.Grade : null, Url = r.Url, Audience = r.Audience, MinAge = (byte)r.MinAge
                    };
                    texts[r.Id] = s;
                    db.ScriptureTexts.Add(s);
                }
                db.UnitScriptures.Add(new UnitScripture { UnitId = u.Id, ScriptureId = r.Id, SortOrder = i++ });
            }
        }

        await db.SaveChangesAsync();
        await tx.CommitAsync();
        log.LogInformation("قاعدة البيانات: أُضيفت {Units} وحدات و{Questions} سؤالًا و{Options} خيارًا و{Texts} نصًا موثّقًا",
            await db.Units.CountAsync(), await db.Questions.CountAsync(), await db.QuestionOptions.CountAsync(), texts.Count);
    }

    private sealed record GameUnit(string Id, string Title, string Desc, string Color, bool ForParent, List<Item> Items);
}
