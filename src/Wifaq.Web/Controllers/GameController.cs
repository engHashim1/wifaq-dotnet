using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wifaq.Web.Ai;
using Wifaq.Web.Core;
using Wifaq.Web.Data;
using Wifaq.Web.Data.Entities;
using Wifaq.Web.Infrastructure;
using Wifaq.Web.Knowledge;
using Wifaq.Web.Safety;

namespace Wifaq.Web.Controllers;

/// <summary>
/// POST /api/game  {action: reflect|challenge|summary|sanad|refs|hadith, setup, familyId?, ...}
/// (منقول من api/game.js). الحماية أولًا: إن ظهرت إشارة أذى في كلام الابن لا يُستدعى النموذج، ويُعرض دعم ثابت.
/// كل حقل يكتبه النموذج يمر ببوابات الجودة ثم بضوابط سدايا قبل أن يصل للمتصفح.
/// </summary>
[ApiController]
public class GameController(
    GameAi ai, LlmClient llm, RagPrompt rag, UnitRefs unitRefs, Scripture scripture, VoiceService voice,
    WifaqDbContext db, RateLimiter limiter, ILogger<GameController> log) : ControllerBase
{
    private const string RiskOpen = "شكرًا إنك كتبت لي، كلامك مهم وسلامتك أهم شيء. كلّم شخص كبير تثق فيه الحين، وتقدر تتصل على خط مساندة الطفل ١١٦١١١، مجاني وسري.";
    private const string RiskSay = "شكرًا إنك قلت لي، كلامك مهم وسلامتك أهم شيء. كلّم شخص كبير تثق فيه الحين، وتقدر تتصل على خط مساندة الطفل ١١٦١١١، مجاني وسري.";

    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private Family? _family;
    private Setup _setup = null!;
    private readonly List<(string Where, Violation V)> _violations = new();

    private GameBank Bank => ai.Bank;
    private static int Lvl(JsonNode? n) { var d = Js.Number(n); return d is 1 or 2 or 3 ? (int)d : 1; }
    private string UnitTitle(string id) => Bank.UnitById(id) is { } u ? Regex.Replace(u.Title, @"[\[\]{}|]", " ") : "";

    private ContentResult Send(int code, JsonNode body)
    {
        Response.Headers.CacheControl = "no-store";
        return new ContentResult { StatusCode = code, ContentType = "application/json; charset=utf-8", Content = Js.Serialize(body) };
    }
    private static JsonObject Err(string e) => new() { ["error"] = e };

    private async Task<ContentResult> Done(string action, JsonObject output)
    {
        log.LogInformation("[game] {Action} {Secs:0.0}s", action, _clock.Elapsed.TotalSeconds);
        await SaveViolationsAsync();
        return Send(200, output);
    }

    // ---------- النموذج ----------
    private Task<JsonNode> Ask(string prompt, int maxTokens, double temperature, string? system, int timeoutMs = 120000, CancellationToken ct = default) =>
        llm.ChatJsonAsync(prompt, new ChatOptions(MaxTokens: maxTokens, Temperature: temperature, TimeoutMs: timeoutMs, System: system), ct);

    /// <summary>طلب مدعوم بالمكتبة: يُلحق المصادر، ويعيد الرد مع الاستشهادات الموثّقة.</summary>
    private async Task<(JsonNode Out, JsonObject? Rag)> Grounded(string audience, string query, string? situation, string prompt, int maxTokens, double temperature, string? system, bool cite = true, int timeoutMs = 120000, CancellationToken ct = default)
    {
        if (!KnowledgeBase.LocalEmbed)
        {
            // الوضع السحابي: الرد بنفس السرعة، وبطاقة الحديث المطابق تُحسب بالتوازي (حَكَم سحابي) وتُرفق إن جهزت
            var ctxTask = cite ? rag.RetrieveAsync(audience, query, situation, _setup, true, ct) : null;
            var output = await Ask(prompt, maxTokens, temperature, system, timeoutMs, ct);
            RagContext? rc = null;
            if (ctxTask is not null && await Task.WhenAny(ctxTask, Task.Delay(2500, ct)) == ctxTask) rc = await ctxTask;
            return (output, rc is not null ? RagPrompt.Card(rc) : null);
        }
        var ctx = await rag.RetrieveAsync(audience, query, situation, _setup, cite, ct);
        var g = RagPrompt.Ground(prompt, ctx, cite, system);
        var o = await Ask(g.Prompt, maxTokens + (ctx.On && cite ? 40 : 0), temperature, g.System, timeoutMs, ct);
        return (o, cite ? RagPrompt.Attach(o, ctx) : null);
    }

    /// <summary>ضوابط سدايا على حقول النموذج (keys)؛ المخالف يعود لنص الاحتياط نفسه.</summary>
    private JsonObject Safe(string where, JsonObject r, JsonObject fb, string[] keys, string audience, JsonNode? output)
    {
        JsonObject Pick(JsonObject o) { var p = new JsonObject(); foreach (var k in keys) p[k] = o[k]?.DeepClone(); return p; }
        var cites = (output?["cites"] as JsonArray)?.Select(x => Js.AsString(x)).OfType<string>().Where(x => x.Trim().Length > 0).ToList() ?? new();
        var (fields, violations) = Guard.Apply("game." + where, Pick(r), Pick(fb),
            new GuardContext { Audience = audience == "child" ? "child" : "parent", SetupName = _setup.Name, Cites = cites, Gender = _setup.Gender }, log);
        _violations.AddRange(violations.Select(v => ("game." + where, v)));
        var res = (JsonObject)r.DeepClone();
        foreach (var (k, v) in fields) res[k] = v?.DeepClone();
        return res;
    }

    private static JsonObject Merge(JsonObject a, JsonObject b)
    {
        var res = (JsonObject)a.DeepClone();
        foreach (var (k, v) in b) res[k] = v?.DeepClone();
        return res;
    }

    // ---------- قاعدة البيانات (أرقام فقط؛ أي خطأ فيها لا يوقف اللعبة) ----------
    private async Task LoadFamilyAsync(JsonObject input)
    {
        if (Js.AsString(input["familyId"]) is not { } fid || !Guid.TryParse(fid, out var g)) return;
        try
        {
            _family = await db.Families.FirstOrDefaultAsync(f => f.PublicId == g);
            if (_family is not null) { _family.LastSeenAt = DateTime.UtcNow; await db.SaveChangesAsync(); }
        }
        catch (Exception e) { log.LogWarning("[db] {Msg}", e.Message); _family = null; }
    }

    private async Task SaveViolationsAsync()
    {
        if (_violations.Count == 0) return;
        try
        {
            db.GuardrailEvents.AddRange(_violations.Select(x => new GuardrailEvent
            {
                FamilyId = _family?.Id, Endpoint = Js.Slice(x.Where, 32), RuleId = x.V.Rule, Field = Js.Slice(x.V.Field, 64)
            }));
            await db.SaveChangesAsync();
            _violations.Clear();
        }
        catch (Exception e) { log.LogWarning("[db] {Msg}", e.Message); }
    }

    private async Task Record(object entity)
    {
        if (_family is null) return;
        try { db.Add(entity); await db.SaveChangesAsync(); }
        catch (Exception e) { db.Entry(entity).State = EntityState.Detached; log.LogWarning("[db] {Msg}", e.InnerException?.Message ?? e.Message); }
    }

    // سؤال البنك يُربط بمفتاحه الأجنبي، والسؤال الذي ولّده الذكاء الاصطناعي يُعلَّم IsGenerated (بلا نص الإجابة في الحالتين)
    private Task RecordReflection(string who, Item it, JsonObject r) => Record(new Reflection
    {
        FamilyId = _family?.Id ?? 0, Who = who, IsGenerated = it.Id == "gen", QuestionId = it.Id == "gen" ? null : it.Id,
        UnitId = Bank.UnitById(it.U) is not null || it.U == "pl" ? it.U : null,
        Depth = Js.Number(r["depth"]) is var d and >= 1 and <= 3 ? (byte)d : null, Skill = Js.AsString(r["skill"]),
        Theme = Js.AsString(r["theme"]) is { } t ? Js.Slice(t, 40) : null, UsedAi = Js.Truthy(r["ai"])
    });

    private Task RecordSanad(string who, string phase, string source, bool voiceIn) => Record(new SanadCall
    {
        FamilyId = _family?.Id ?? 0, Who = who, Phase = phase, Source = source, Voice = voiceIn, LatencyMs = (int)_clock.ElapsedMilliseconds
    });

    // ================= نقطة الدخول =================
    [HttpPost("/api/game")]
    [RequestSizeLimit(1_500_000)]
    public async Task<IActionResult> Post([FromBody] JsonObject? input, CancellationToken ct)
    {
        if (limiter.Limited(HttpContext, 300)) return Send(429, Err("rate_limited"));
        if (input is null) return Send(400, Err("bad_request"));
        _setup = Setup.Sanitize(input["setup"]);
        await LoadFamilyAsync(input);
        try
        {
            return Js.AsString(input["action"]) switch
            {
                "reflect" => await Reflect(input, ct),
                "challenge" => await Challenge(input, ct),
                "summary" => await Summary(input, ct),
                "sanad" => await Sanad(input, ct),
                "refs" => Refs(input),
                "hadith" => await Hadith(input, ct),
                _ => Send(400, Err("bad_action"))
            };
        }
        catch (Exception e)
        {
            log.LogError("[api] {Msg}", e.Message);
            return Send(500, Err("server_error"));
        }
    }

    // ---------- ١) قراءة إجابة التأمل ----------
    private async Task<ContentResult> Reflect(JsonObject input, CancellationToken ct)
    {
        var who = Js.AsString(input["who"]) == "parent" ? "parent" : "child";
        var item = Bank.FindItem(Js.Truthy(input["item"]) ? Js.Str(input["item"]) : "");
        var answer = Js.AsString(input["answer"]) is { } a ? Js.Slice(Js.Trim(a), 600) : "";
        // سؤال مولّد بالذكاء الاصطناعي: نص السؤال يأتي من العميل بعد تنظيفه
        Item? gen = null;
        if (item is null && input["gen"] is JsonObject g && Js.AsString(g["q"]) is { } gq && Bank.UnitById(Js.AsString(g["u"])) is not null)
            gen = new Item
            {
                Id = "gen", T = "open", Q = Js.Slice(Regex.Replace(gq, @"[\[\]{}|<>]", ""), 200),
                Focus = Js.Slice(Js.Truthy(g["focus"]) ? Js.Str(g["focus"]) : "التفكير الوسطي", 80), U = Js.Str(g["u"])
            };
        var it = item ?? gen;
        if (it is null || it.T != "open" || answer.Length < 2) return Send(400, Err("bad_request"));
        if (who == "child" && ContentRules.TextRisk(answer)) return Send(200, new JsonObject { ["risk"] = true });
        var fallback = ai.ReflectFallback(_setup, who, it);
        if (!llm.Configured) { await RecordReflection(who, it, fallback); return Send(200, fallback); }
        try
        {
            // يُطابَق كلام صاحب الإجابة بمواقف الأحاديث (في الذاكرة فقط)
            var (output, card) = await Grounded(who == "child" ? "child" : "coach", $"{it.Q} — {it.Focus ?? "undefined"}", answer,
                ai.ReflectPrompt(_setup, who, it, answer, Lvl(input["level"])), 300, 0.3, null, ct: ct);
            var keys = who == "child" ? new[] { "praise", "think" } : new[] { "praise", "improve", "better" };
            var res = Safe("reflect", ai.NormalizeReflect(_setup, who, it, output, answer), fallback, keys, who, output);
            res["rag"] = card;
            await RecordReflection(who, it, res);
            return await Done("reflect", res);
        }
        catch (Exception e)
        {
            log.LogWarning("[game] {Msg}", e.Message);
            await RecordReflection(who, it, fallback);
            return Send(200, fallback);
        }
    }

    // ---------- ٢) سؤال تأمل جديد ----------
    private async Task<ContentResult> Challenge(JsonObject input, CancellationToken ct)
    {
        var u = Bank.UnitById(Js.Truthy(input["unit"]) ? Js.Str(input["unit"]) : "");
        if (u is null || u.ForParent) return Send(400, Err("bad_request"));
        var lv = Lvl(input["level"]);
        var fallback = ai.NormalizeChallenge(_setup, u.Id, lv, null);
        if (!llm.Configured) return Send(200, fallback);
        try
        {
            var (output, _) = await Grounded("child", UnitTitle(u.Id), null, ai.ChallengePrompt(_setup, u.Id, lv), 140, 0.7, null, cite: false, ct: ct);
            // في الأصل كان المفتاح المفحوص "question" (غير موجود في الناتج)، والصحيح "q": نص السؤال نفسه
            return await Done("challenge", Safe("challenge", ai.NormalizeChallenge(_setup, u.Id, lv, output), fallback, ["q"], "child", output));
        }
        catch (Exception e) { log.LogWarning("[game] {Msg}", e.Message); return Send(200, fallback); }
    }

    // ---------- ٣) ملخص الوالد ----------
    private async Task<ContentResult> Summary(JsonObject input, CancellationToken ct)
    {
        var s = input["stats"] as JsonObject ?? new JsonObject();
        var st = Stats.Sanitize(s);
        if (Js.Truthy(s["locked"])) return Send(200, new JsonObject { ["locked"] = true });
        var fallback = ai.SummaryFallback(_setup, st);
        if (!llm.Configured) return Send(200, fallback);
        try
        {
            var query = string.Join("، ", st.Themes.Concat(st.Units.Select(x => x.Title)));
            var (output, card) = await Grounded("parent", query, null, ai.SummaryPrompt(_setup, st), 500, 0.3, null, ct: ct);
            var res = Safe("summary", ai.NormalizeSummary(_setup, st, output), fallback, ["headline", "strength", "grow", "tonight", "activity"], "parent", output);
            res["rag"] = card;
            return await Done("summary", res);
        }
        catch (Exception e) { log.LogWarning("[game] {Msg}", e.Message); return Send(200, fallback); }
    }

    // ---------- ٤) «سند» ----------
    private static readonly Regex B64 = new("^[A-Za-z0-9+/=]+$");
    private static readonly Regex Unsafe = new(@"[<>{}\[\]|@]");
    private static string Str(JsonNode? v, int n) => Js.Slice(Js.Trim(Unsafe.Replace(Js.Truthy(v) ? Js.Str(v) : "", "")), n);

    /// <summary>هل النصان الكلامُ نفسه؟ (فرق حروف ≤ ١٥٪ بعد التطبيع)</summary>
    internal static bool SameSpeech(string a, string b)
    {
        static string C(string s) => Js.Trim(Regex.Replace(Regex.Replace(KnowledgeBase.NormAr(s), "[^ء-ي0-9 ]", " "), @"\s+", " "));
        string x = C(a), y = C(b);
        if (x.Length == 0 || y.Length == 0) return x.Length == y.Length;
        var prev = Enumerable.Range(0, y.Length + 1).ToArray();
        for (int i = 1; i <= x.Length; i++)
        {
            var cur = new int[y.Length + 1];
            cur[0] = i;
            for (int j = 1; j <= y.Length; j++) cur[j] = Math.Min(Math.Min(prev[j] + 1, cur[j - 1] + 1), prev[j - 1] + (x[i - 1] == y[j - 1] ? 0 : 1));
            prev = cur;
        }
        return (double)prev[y.Length] / Math.Max(x.Length, y.Length) <= 0.15;
    }

    private async Task<ContentResult> Sanad(JsonObject input, CancellationToken ct)
    {
        var who = Js.AsString(input["who"]) == "parent" ? "parent" : "child";
        var ctx = SanadCtx.Sanitize(input["ctx"] as JsonObject, Bank);
        // ما كتبه الابن في التأمل: فحص الأذى قبل أي ذكاء اصطناعي
        if (who == "child" && ctx.Open is { A.Length: > 0 } && ContentRules.TextRisk(ctx.Open.A))
        {
            await RecordSanad(who, "open", "risk", false);
            return Send(200, new JsonObject { ["risk"] = true, ["say"] = RiskOpen, ["ai"] = false, ["end"] = true, ["tone"] = "gentle" });
        }
        var history = ((input["history"] as JsonArray) ?? new JsonArray()).TakeLast(2 * GameAi.SanadMaxTurns)
            .Select(h => new Turn(Js.AsString(h?["role"]) == "sanad" ? "sanad" : "user", Str(h?["text"], 300))).Where(h => h.Text.Length > 0).ToList();
        // صوت مباشر (WAV base64): النموذج يسمع ويرد في طلب واحد، ثم نطبّق الحماية على ما سمعه قبل إرسال الرد
        var audioRaw = Js.AsString(input["audio"]);
        var audio = audioRaw is not null && B64.IsMatch(Js.Slice(audioRaw, 100)) && audioRaw.Length < 1_400_000 ? audioRaw : null;
        if (audio is not null && !llm.Configured) return Send(409, Err("no_audio"));
        var text = Str(input["text"], 300);
        string? heard = null;
        JsonObject? pre = null;

        if (audio is not null)
        {
            var userTurns0 = history.Count(h => h.Role == "user") + 1;
            var fmt = Js.AsString(input["format"]) is "wav" or "mp3" ? Js.Str(input["format"]) : "wav";
            var mime = "audio/" + (fmt == "mp3" ? "mpeg" : "wav");
            byte[] buf;
            try { buf = Convert.FromBase64String(audio); } catch { return Send(400, Err("bad_request")); }
            // صمت تام (مايك وهمي مثلًا): لا نسأل أي نموذج — كانت النماذج تخترع كلامًا من الصمت
            if (VoiceService.WavSilent(buf))
            {
                log.LogInformation("[game] voice: {Info}; silent → skipped", VoiceService.WavInfo(buf));
                await RecordSanad(who, history.Count == 0 ? "open" : "reply", "silent", true);
                return await Done("sanad", new JsonObject { ["heard"] = "", ["say"] = "", ["ai"] = true, ["silent"] = true });
            }
            // بالتوازي: مفرّغ مخصص (أدق) + سند يسمع ويرد في طلب واحد (أسرع). المرجع لما قيل هو المفرّغ،
            // ورد سند الجاهز يُستخدم فقط إن سمع الشيء نفسه؛ وإلا يرد على النص الدقيق.
            var sttTask = SafeTask(async () => Js.Slice(Js.Trim(Unsafe.Replace(await voice.TranscribeAsync(buf, mime, null, ct), "")), 300), "stt");
            var directTask = SafeTask(() => llm.ChatAudioJsonAsync(ai.SanadAudioPrompt(_setup, who, ctx, history), audio, fmt,
                new ChatOptions(MaxTokens: 500, Temperature: 0.4, TimeoutMs: 14000, System: ai.SanadSystem(_setup, who)), ct), "audio");
            await Task.WhenAll(sttTask, directTask);
            var stt = sttTask.Result;
            var r = directTask.Result as JsonObject;
            if (stt is null && r is null) return Send(502, Err("audio_failed"));
            var direct = r is not null ? Str(r["heard"], 300) : "";
            // ما «سمعه» نموذج سند لا يُعتمد وحده أبدًا: هو منشغل بالمحادثة فيخترع كلامًا يناسب سؤاله
            var src = "stt";
            heard = stt ?? "";
            if (heard.Length == 0 && direct.Length > 0)
            {
                heard = await SafeTask(async () => Js.Slice(Js.Trim(Unsafe.Replace(await voice.TranscribeAsync(buf, mime, Env.Get("STT_MODEL_2", "google/gemini-3.8-flash"), ct), "")), 300), "stt2") ?? "";
                src = "stt2";
            }
            log.LogInformation("[game] voice: {Info}; stt={Stt}{Stt2}, sanad-heard={Same}", VoiceService.WavInfo(buf),
                stt is null ? "failed" : stt.Length > 0 ? "ok" : "empty", src == "stt2" ? ", stt2=" + (heard.Length > 0 ? "ok" : "empty") : "",
                direct.Length == 0 ? "none" : heard.Length > 0 && SameSpeech(direct, heard) ? "same" : "different");
            if (heard.Length == 0) return await Done("sanad", new JsonObject { ["heard"] = "", ["say"] = "", ["ai"] = true });
            pre = userTurns0 < GameAi.SanadMaxTurns && r is not null && SameSpeech(direct, heard) ? r : null;
            text = heard;
        }

        var userTurns = history.Count(h => h.Role == "user") + (text.Length > 0 ? 1 : 0);
        var voiceIn = audio is not null;
        async Task<ContentResult> Out(JsonObject o, string phaseLog, string source)
        {
            await RecordSanad(who, phaseLog, source, voiceIn);
            return await Done("sanad", heard is not null ? Merge(new JsonObject { ["heard"] = heard }, o) : o);
        }
        // حماية: إشارة أذى في كلام الطفل ← رد ثابت بلا ذكاء اصطناعي
        if (who == "child" && text.Length > 0 && ContentRules.TextRisk(text))
            return await Out(new JsonObject { ["risk"] = true, ["say"] = RiskSay, ["ai"] = false, ["end"] = true, ["tone"] = "gentle" }, "reply", "risk");
        if (history.Count > 0 && text.Length == 0) return Send(400, Err("bad_request"));
        var relig = who == "child" && text.Length > 0 ? ai.SanadReligion(_setup, text) : null;
        if (userTurns > GameAi.SanadMaxTurns)
            return await Out(new JsonObject { ["say"] = ai.SanadFallback(_setup, who, ctx, "close"), ["ai"] = false, ["end"] = true, ["tone"] = "warm" }, "close", "fallback");
        // في آخر دور: يرد سند على كلامه ثم يودّعه
        var last = userTurns == GameAi.SanadMaxTurns;
        var phase = history.Count == 0 ? "open" : "reply";
        var fb = ai.SanadFallback(_setup, who, ctx, phase);
        var bye = last ? " " + ai.SanadFallback(_setup, who, ctx, "close") : "";
        // طلب آية أو حديث: يُختار من المكتبة الموثّقة ويُقرأ بنصه الحرفي — النموذج لا يكتب النص الشرعي
        if (text.Length > 0 && await scripture.ReplyAsync(text, who, _setup.Age, ct) is { } sc)
            return await Out(new JsonObject { ["say"] = sc.Say + bye, ["tone"] = sc.Tone, ["rag"] = sc.Card, ["scripture"] = true, ["ai"] = true, ["end"] = last }, phase, "scripture");
        if (relig is not null)
            return await Out(new JsonObject { ["say"] = relig + bye, ["ai"] = false, ["end"] = last, ["vetted"] = true, ["tone"] = "warm" }, phase, "vetted");
        if (pre is not null)
        {
            var n = Safe("sanad", ai.NormalizeSanad(_setup, who, pre, fb), new JsonObject { ["say"] = fb }, ["say"], who, pre);
            if (Js.Truthy(n["ai"])) { n["end"] = false; return await Out(n, phase, "ai"); }
        }
        if (!llm.Configured)
            return await Out(new JsonObject { ["say"] = fb + bye, ["ai"] = false, ["end"] = last, ["tone"] = "warm" }, phase, "fallback");
        try
        {
            var prompt = ai.SanadPrompt(_setup, who, ctx, history, text);
            var at = prompt.IndexOf("@@USER@@", StringComparison.Ordinal);
            if (at >= 0) prompt = prompt[..at] + text + prompt[(at + 8)..];
            JsonNode o;
            JsonObject? card = null;
            if (KnowledgeBase.LocalEmbed)
            {
                // الاستعلام يُبنى في الذاكرة فقط ولا يُسجَّل؛ كلام الطفل يُطابَق بمواقف الأحاديث
                var query = string.Join(" — ", new[] { UnitTitle(ctx.Uid), ctx.Theme, text }.Where(x => x.Length > 0));
                var situation = text.Length > 0 ? text : ctx.Theme.Length > 0 ? ctx.Theme : UnitTitle(ctx.Uid);
                (o, card) = await Grounded(who == "child" ? "child" : "coach", query, situation, prompt, 170, 0.4, ai.SanadSystem(_setup, who), timeoutMs: 14000, ct: ct);
            }
            else o = await Ask(prompt, 170, 0.4, ai.SanadSystem(_setup, who), 14000, ct);
            var res = Safe("sanad", ai.NormalizeSanad(_setup, who, o, fb), new JsonObject { ["say"] = fb }, ["say"], who, o);
            res["say"] = Js.Str(res["say"]) + bye;
            res["end"] = last;
            res["rag"] = card;
            return await Out(res, phase, Js.Truthy(res["ai"]) ? "ai" : "fallback");
        }
        catch (Exception e)
        {
            log.LogWarning("[game] {Msg}", e.Message);
            return await Out(new JsonObject { ["say"] = fb + bye, ["ai"] = false, ["end"] = last, ["tone"] = "warm" }, phase, "fallback");
        }
    }

    private async Task<T?> SafeTask<T>(Func<Task<T>> f, string tag) where T : class
    {
        try { return await f(); }
        catch (Exception e) { log.LogWarning("[game] {Tag} {Msg}", tag, e.Message); return null; }
    }

    // ---------- آيات وأحاديث الوحدة (ثابتة وموثّقة، بلا ذكاء اصطناعي) ----------
    private ContentResult Refs(JsonObject input)
    {
        var uid = Js.Truthy(input["unit"]) ? Js.Str(input["unit"]) : "";
        var who = Js.AsString(input["who"]) == "parent" ? "parent" : "child";
        if (Bank.UnitById(uid) is null) return Send(400, Err("bad_request"));
        return Send(200, new JsonObject { ["refs"] = new JsonArray(unitRefs.For(uid, who, _setup.Age).Select(r => (JsonNode)r.ToJson()).ToArray()) });
    }

    // ---------- بطاقة حديث لكلام في محادثة سند: تُطلب بالتوازي مع كلام سند ----------
    private async Task<ContentResult> Hadith(JsonObject input, CancellationToken ct)
    {
        var who = Js.AsString(input["who"]) == "parent" ? "parent" : "child";
        var text = Str(input["text"], 300);
        if (text.Length < 4) return Send(400, Err("bad_request"));
        if (who == "child" && ContentRules.TextRisk(text)) return Send(200, new JsonObject { ["rag"] = null });
        var rc = await rag.RetrieveAsync(who == "child" ? "child" : "coach", text, text, _setup, true, ct);
        return await Done("hadith", new JsonObject { ["rag"] = RagPrompt.Card(rc) });
    }
}
