using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging.Abstractions;
using Wifaq.Web.Ai;
using Wifaq.Web.Controllers;
using Wifaq.Web.Core;
using Wifaq.Web.Knowledge;
using Xunit;

namespace Wifaq.Tests;

/// <summary>اختبارات الخدمات: المكتبة، الآيات والأحاديث، الصوت، وتنظيف المدخلات.</summary>
public class ServiceTests
{
    private static readonly string Data = Path.Combine(AppContext.BaseDirectory, "Data");
    private static readonly GameBank Bank = new(Path.Combine(Data, "Seed"));

    [Fact]
    public void BankHasAllUnitsAndLevels()
    {
        Assert.Equal(["u0", "u1", "u2", "u3"], Bank.ChildUnits.Select(u => u.Id));
        Assert.Equal(["p0", "p1", "p2", "p3"], Bank.ParentUnits.Select(u => u.Id));
        Assert.All(Bank.ChildUnits, u => Assert.Equal([1, 2, 3], u.Levels.Keys.Order()));
        Assert.Equal("prayer", Bank.FindItem("p1-o")!.Anchor);
        Assert.Equal("pl", Bank.FindItem(Bank.PlacementOpen.Id)!.U);
        Assert.Null(Bank.FindItem("nope"));
    }

    [Fact]
    public void UnitRefsHideParentOnlyHadithFromChild()
    {
        var refs = new UnitRefs(Path.Combine(Data, "Kb"), Bank, NullLogger<UnitRefs>.Instance);
        Assert.Equal(8, refs.UnitCount);
        var parent = refs.For("p1", "parent", "13-17").ToList();
        var child = refs.For("p1", "child", "13-17").ToList();
        Assert.True(parent.Count >= child.Count);
        Assert.All(child, r => Assert.NotEqual("parent", r.Audience));
        // الآية تُنسخ حرفيًا من المصحف، مع اسم السورة ورقم الآية بالأرقام العربية
        var v = refs.For("u0", "child", "10-12").First();
        Assert.Equal("Q49:6", v.Id);
        Assert.Equal("سورة الحجرات", v.Chapter);
        Assert.Equal("الآية ٦", v.Attribution);
        Assert.All(refs.For("p3", "parent", null).Where(r => r.Kind == "hadith"), r => Assert.Contains(r.Grade, new[] { "sahih", "hasan" }));
        Assert.Contains(refs.AllVerses(), x => x.Id == "Q2:143" && x.Units.Length > 0);
    }

    [Fact]
    public void KnowledgeBaseLoadsCuratedHadiths()
    {
        var kb = new KnowledgeBase(Path.Combine(Data, "Kb"), null!, NullLogger<KnowledgeBase>.Instance);
        Assert.True(kb.Enabled);
        Assert.Equal(43, kb.All.Count(p => p.Uses.Count > 0));
        Assert.All(kb.All.Where(p => p.Uses.Count > 0), p => Assert.True(p.Verbatim));
        Assert.True(KnowledgeBase.Junk("..... ..... 12 34 56"));
        Assert.False(KnowledgeBase.Junk("ليس منا من لم يرحم صغيرنا ويعرف شرف كبيرنا، والرحمة بالصغار من هدي النبي"));
    }

    [Fact]
    public void ScriptureRequestDetection()
    {
        Assert.True(Scripture.WantsScripture("عطني حديث عن الاعتدال"));
        Assert.True(Scripture.WantsScripture("فيه آية عن الأصدقاء؟"));
        Assert.False(Scripture.WantsScripture("حديثك حلو"));
        Assert.False(Scripture.WantsScripture("صار تحديث للعبة"));
        Assert.Equal("قال رسول الله صلى الله عليه وسلم: «من لا يرحم لا يرحم».", Scripture.SpokenHadith("قال: «من لا يرحم لا يرحم»."));
    }

    [Fact]
    public void SilentWavIsDetected()
    {
        static byte[] Wav(short amplitude)
        {
            var b = new byte[44 + 3200];
            "RIFF"u8.CopyTo(b);
            BitConverter.GetBytes(16000).CopyTo(b, 24);
            for (int i = 44; i + 1 < b.Length; i += 2) BitConverter.GetBytes((short)(i % 4 == 0 ? amplitude : -amplitude)).CopyTo(b, i);
            return b;
        }
        Assert.True(VoiceService.WavSilent(Wav(10)));
        Assert.False(VoiceService.WavSilent(Wav(3000)));
        Assert.False(VoiceService.WavSilent([1, 2, 3]));
        Assert.StartsWith("0.1s", VoiceService.WavInfo(Wav(3000)));
    }

    [Fact]
    public void WordTimesAlignWithText()
    {
        var al = JsonNode.Parse("""{"characters":["[","x","]"," ","ه","لا"," ","و"],"character_start_times_seconds":[0,0,0,0,0.1,0.2,0.3,0.4],"character_end_times_seconds":[0,0,0,0,0.15,0.25,0.35,0.456]}""");
        var w = VoiceService.WordTimes(al, "هلا و");
        Assert.Equal("[[0.1,0.25],[0.4,0.46]]", w!.ToJsonString());
        Assert.Null(VoiceService.WordTimes(al, "كلمة واحدة زيادة"));
    }

    [Fact]
    public void SameSpeechToleratesSmallDifferences()
    {
        Assert.True(GameController.SameSpeech("وش رأيك نلعب كورة؟", "وش رايك نلعب كوره"));
        Assert.False(GameController.SameSpeech("فزت باللعبة اليوم", "ما سويت شي اليوم"));
        Assert.True(GameController.SameSpeech("", ""));
    }

    [Fact]
    public void StatsAreSanitizedLikeTheOriginal()
    {
        var st = Stats.Sanitize(JsonNode.Parse("""{"level":"9","xp":-5,"streak":"3","lessons":2.6,"units":[{"title":"حقيقة ولا رأي؟","acc":"80"},{"title":"x","acc":null}],"themes":["<b>التثبت</b>"],"depth":"abc","skills":{"التثبّت":2,"غير معروف":5}}""")!.AsObject());
        Assert.Equal(1, st.Level);
        Assert.Equal(0, st.Xp);
        Assert.Equal(3, st.Streak);
        Assert.Equal(3, st.Lessons);
        Assert.Equal(80, st.Units[0].Acc);
        Assert.Null(st.Units[1].Acc);
        Assert.Equal("bالتثبت/b", st.Themes[0]);
        Assert.Equal("1.0", st.Depth);
        Assert.Equal("التثبّت", Assert.Single(st.Skills).Key);
    }

    [Fact]
    public void SetupIsSanitized()
    {
        var s = Setup.Sanitize(JsonNode.Parse("""{"role":"admin","gender":"f","age":"99","name":"  <سارة>{}  "}"""));
        Assert.Equal(new Setup("father", "f", "13-17", "سارة"), s);
        Assert.Equal("الابن", Setup.Sanitize(null).Name);
    }

    [Fact]
    public void CleanTextRemovesForeignScripts()
    {
        Assert.Equal("حلو", LlmClient.CleanText("حلو 很好"));
        Assert.Equal("كلامك حلو", LlmClient.CleanText("كلامabcك حلو،"));
        var j = LlmClient.DeepClean(JsonNode.Parse("""{"a":["", "نص"],"b":3}"""));
        Assert.Equal("""{"a":["نص"],"b":3}""", j!.ToJsonString(Js.JsonOut));
    }

    [Fact]
    public void JsSplitMatchesSpec()
    {
        var re = Js.Rx(@"(?<=[.!؟?\n])\s*");
        Assert.Equal(["a.", "."], Js.Split("a..", re));
        Assert.Equal(["a.", "b"], Js.Split("a. b", re));
        Assert.Equal([""], Js.Split("", Js.Rx(",")));
    }
}
