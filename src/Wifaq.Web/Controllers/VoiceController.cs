using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Mvc;
using Wifaq.Web.Ai;
using Wifaq.Web.Core;
using Wifaq.Web.Infrastructure;

namespace Wifaq.Web.Controllers;

/// <summary>صوت «سند»: /api/voice/health ، /api/voice/tts (نطق) ، /api/voice/stt (استماع).</summary>
[ApiController]
[Route("api/voice")]
public class VoiceController(VoiceService voice, RateLimiter limiter, ILogger<VoiceController> log) : ControllerBase
{
    private static readonly string[] Tones = ["cheerful", "warm", "calm", "curious", "gentle"];

    [HttpGet("health"), HttpPost("health")]
    public IActionResult Health() => Ok(new
    {
        stt = voice.SttCloud ? "ready" : "off",
        tts = voice.TtsCloud ? "ok" : "off",
        cloud = new { tts = voice.TtsCloud ? "elevenlabs" : "local", stt = voice.SttCloud ? "openrouter" : "local" }
    });

    /// <summary>{text, tone, align?} ← صوت mp3، أو JSON فيه الصوت وتوقيت الكلمات إن طُلب align.</summary>
    [HttpPost("tts")]
    [RequestSizeLimit(4_000)]
    public async Task<IActionResult> Tts([FromBody] JsonObject? b, CancellationToken ct)
    {
        if (limiter.Limited(HttpContext, 400)) return StatusCode(429, new { error = "rate_limited" });
        if (!voice.TtsCloud) return StatusCode(503, new { error = "voice_off" });
        var text = Js.Slice(Js.Trim(Js.Truthy(b?["text"]) ? Js.Str(b!["text"]) : ""), 400);
        var tone = Js.AsString(b?["tone"]) is { } t && Tones.Contains(t) ? t : "warm";
        if (text.Length == 0) return BadRequest(new { error = "empty" });
        try
        {
            var a = await voice.SpeakAsync(text, tone, ct);
            Response.Headers.CacheControl = "no-store";
            if (Js.Truthy(b?["align"]))
                return Content(new JsonObject { ["audio"] = Convert.ToBase64String(a.Audio), ["type"] = a.Type, ["words"] = a.Words?.DeepClone() }.ToJsonString(), "application/json; charset=utf-8");
            return File(a.Audio, a.Type);
        }
        catch (Exception e)
        {
            log.LogWarning("[tts] {Msg}", e.Message);
            return StatusCode(502, new { error = "tts_failed" });
        }
    }

    /// <summary>جسم الطلب هو الصوت نفسه (audio/wav أو webm…) ← {text}</summary>
    [HttpPost("stt")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> Stt(CancellationToken ct)
    {
        if (limiter.Limited(HttpContext, 400)) return StatusCode(429, new { error = "rate_limited" });
        if (!voice.SttCloud) return StatusCode(503, new { error = "voice_off" });
        using var ms = new MemoryStream();
        await Request.Body.CopyToAsync(ms, ct);
        try
        {
            var text = await voice.TranscribeAsync(ms.ToArray(), Request.ContentType, null, ct);
            return Ok(new { text });
        }
        catch (Exception e)
        {
            log.LogWarning("[stt] {Msg}", e.Message);
            return StatusCode(503, new { error = "voice_off" });
        }
    }
}
