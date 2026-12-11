using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Wifaq.Web.Core;
using Wifaq.Web.Infrastructure;

namespace Wifaq.Web.Ai;

/// <summary>جزء من رسالة للنموذج: نص أو مقطع صوتي (base64).</summary>
public sealed record Part(string? Text = null, string? Audio = null, string Format = "wav");

/// <summary>خيارات طلب JSON من النموذج.</summary>
public sealed record ChatOptions(int MaxTokens = 900, double Temperature = 0.4, int TimeoutMs = 180000, string? Model = null, string? System = null);

/// <summary>
/// عميل OpenRouter (منقول من lib/llm.js): طلب JSON منظّف، وطلب يسمع الصوت ويرد، والتضمين (embeddings).
/// نرفض المزوّدين الذين يحتفظون بالبيانات للتدريب، ونستعمل نماذج احتياطية عند حد الطلبات.
/// </summary>
public class LlmClient(HttpClient http, ILogger<LlmClient> log)
{
    private static volatile bool _strict = true;

    public virtual bool Configured => Env.Get("OPENROUTER_API_KEY") is not null;
    public static string Model => Env.Get("OPENROUTER_MODEL", "google/gemini-3.8-flash");
    private static string BaseUrl => Env.Get("OPENROUTER_URL", "https://openrouter.ai/api/v1");

    private static List<string> Fallbacks(string m) =>
        (Environment.GetEnvironmentVariable("OPENROUTER_FALLBACKS") ?? "google/gemini-3.7-flash,google/gemini-3.6-flash")
        .Split(',').Select(x => x.Trim()).Where(x => x.Length > 0 && x != m).ToList();

    // التفكير يبطئ المحادثة: Gemini لا يقبل الإيقاف الكامل فنعطيه أدنى جهد، وغيره نوقفه
    private static JsonObject Reasoning(string m) => new()
    {
        ["effort"] = Env.Get("OPENROUTER_REASONING") ?? (m.StartsWith("google/") ? "minimal" : "none"),
        ["exclude"] = true
    };

    /// <summary>طلب خام إلى /chat/completions ويعيد نص الرد.</summary>
    public virtual async Task<string> GenerateAsync(IReadOnlyList<Part> parts, string? system, int maxTokens, double temperature, bool json, string? model, CancellationToken ct)
    {
        var m = model ?? Model;
        var content = new JsonArray(parts.Select(p => (JsonNode)(p.Audio is not null
            ? new JsonObject { ["type"] = "input_audio", ["input_audio"] = new JsonObject { ["data"] = p.Audio, ["format"] = p.Format } }
            : new JsonObject { ["type"] = "text", ["text"] = p.Text })).ToArray());

        JsonObject Body(bool strict)
        {
            var messages = new JsonArray();
            if (system is not null) messages.Add(new JsonObject { ["role"] = "system", ["content"] = system });
            messages.Add(new JsonObject { ["role"] = "user", ["content"] = content.DeepClone() });
            var b = new JsonObject { ["model"] = m, ["temperature"] = temperature, ["max_tokens"] = maxTokens };
            var fb = Fallbacks(m);
            if (fb.Count > 0) b["models"] = new JsonArray(new[] { m }.Concat(fb).Select(x => (JsonNode)x).ToArray());
            b["messages"] = messages;
            if (json) b["response_format"] = new JsonObject { ["type"] = "json_object" };
            if (strict)
            {
                b["reasoning"] = Reasoning(m);
                b["provider"] = new JsonObject { ["data_collection"] = "deny", ["sort"] = "latency" };
            }
            else b["provider"] = new JsonObject { ["sort"] = "latency" };
            return b;
        }

        async Task<HttpResponseMessage> Call(bool strict)
        {
            var req = new HttpRequestMessage(HttpMethod.Post, BaseUrl + "/chat/completions")
            {
                Content = new StringContent(Body(strict).ToJsonString(), Encoding.UTF8, "application/json")
            };
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Env.Get("OPENROUTER_API_KEY") ?? "");
            req.Headers.Add("HTTP-Referer", "https://github.com/engHashim1/wifaq");
            req.Headers.Add("X-Title", "Wifaq");
            return await http.SendAsync(req, ct);
        }

        var strictNow = _strict;
        var r = await Call(strictNow);
        if (strictNow && (int)r.StatusCode is 400 or 404)
        {
            log.LogWarning("[openrouter] إعادة بلا قيود: {Body}", Js.Slice(await r.Content.ReadAsStringAsync(ct), 160));
            _strict = false;
            r = await Call(false);
        }
        var text = await r.Content.ReadAsStringAsync(ct);
        if (!r.IsSuccessStatusCode) throw new HttpRequestException($"openrouter_{(int)r.StatusCode} {Js.Slice(text, 200)}");
        var d = JsonNode.Parse(text);
        return Js.AsString(d?["choices"]?[0]?["message"]?["content"]) ?? "";
    }

    /// <summary>يرسل طلبًا ويعيد كائن JSON محللًا ومنظفًا، أو يرمي خطأ.</summary>
    public virtual async Task<JsonNode> ChatJsonAsync(string prompt, ChatOptions? o = null, CancellationToken ct = default)
    {
        o ??= new ChatOptions();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(Math.Min(o.TimeoutMs, 45000));
        var model = o.Model is not null && o.Model.Contains('/') ? o.Model : null;
        var raw = await GenerateAsync([new Part(Text: prompt)], o.System ?? ContentRules.Sys, Math.Max(400, o.MaxTokens * 2), o.Temperature, true, model, cts.Token);
        var output = ContentRules.ParseJson(raw) ?? throw new InvalidOperationException("bad_json");
        return DeepClean(output)!;
    }

    /// <summary>طلب واحد يسمع الصوت ويرد: يوفّر خطوة تحويل الكلام لنص.</summary>
    public virtual async Task<JsonNode> ChatAudioJsonAsync(string prompt, string audioB64, string format, ChatOptions o, CancellationToken ct = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(o.TimeoutMs);
        var raw = await GenerateAsync([new Part(Audio: audioB64, Format: format), new Part(Text: prompt)], o.System ?? ContentRules.Sys, o.MaxTokens, o.Temperature, true, null, cts.Token);
        var output = ContentRules.ParseJson(raw) ?? throw new InvalidOperationException("bad_json");
        return DeepClean(output)!;
    }

    /// <summary>متجه bge-m3 مطبَّع (طول ١) عبر OpenRouter.</summary>
    public virtual async Task<float[]> EmbedAsync(string input, string model, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(15000);
        var req = new HttpRequestMessage(HttpMethod.Post, "https://openrouter.ai/api/v1/embeddings")
        {
            Content = new StringContent(new JsonObject { ["model"] = model, ["input"] = input }.ToJsonString(), Encoding.UTF8, "application/json")
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Env.Get("OPENROUTER_API_KEY") ?? "");
        var r = await http.SendAsync(req, cts.Token);
        if (!r.IsSuccessStatusCode) throw new HttpRequestException("embed_" + (int)r.StatusCode);
        var d = JsonNode.Parse(await r.Content.ReadAsStringAsync(cts.Token));
        var v = (d?["data"]?[0]?["embedding"] as JsonArray)?.Select(x => (float)Js.Number(x)).ToArray() ?? [];
        var n = Math.Sqrt(v.Sum(x => (double)x * x));
        if (n == 0) n = 1;
        return v.Select(x => (float)(x / n)).ToArray();
    }

    // ---------- تنظيف النص من اللغات الأخرى (النماذج قد تنزلق إليها) ----------
    private static readonly Regex Foreign = Js.Rx(@"[぀-ヿ㐀-鿿가-힯＀-￯Ͱ-ϿЀ-ԯ֐-׿฀-๿ऀ-ॿ]");
    private static readonly Regex CjkPunct = Js.Rx("[　-〿]");
    private static readonly Regex LatinInArabic = Js.Rx(@"(?<=[؀-ۿ])[A-Za-z]+(?=[؀-ۿ])");
    private static readonly Regex TrailPunct = Js.Rx(@"[\s،,:؛\-–]+\z");

    public static string CleanText(string s)
    {
        var m = Foreign.Match(s);
        if (m.Success) s = s.Substring(0, m.Index);
        s = CjkPunct.Replace(s, ".");
        s = LatinInArabic.Replace(s, "");
        return Js.Trim(TrailPunct.Replace(s, ""));
    }

    public static JsonNode? DeepClean(JsonNode? v)
    {
        switch (v)
        {
            case JsonValue jv when Js.AsString(jv) is { } s: return CleanText(s);
            case JsonArray a:
                return new JsonArray(a.Select(DeepClean).Where(x => !(Js.AsString(x) is { Length: 0 })).Select(x => x?.DeepClone()).ToArray());
            case JsonObject o:
                var res = new JsonObject();
                foreach (var kv in o) res[kv.Key] = DeepClean(kv.Value)?.DeepClone();
                return res;
            default: return v?.DeepClone();
        }
    }
}
