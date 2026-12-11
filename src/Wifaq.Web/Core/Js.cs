using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Wifaq.Web.Core;

/// <summary>
/// أدوات صغيرة تحاكي سلوك JavaScript في المشروع الأصلي (Node.js) بدقة،
/// كي تعطي النسخة المكتوبة بـ C# المخرجات نفسها حرفيًا (تتحقق منها اختبارات xUnit).
/// </summary>
public static class Js
{
    public const RegexOptions R = RegexOptions.CultureInvariant;

    public static readonly JsonSerializerOptions JsonOut = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.Never
    };

    public static Regex Rx(string pattern, RegexOptions extra = RegexOptions.None) => new(pattern, R | extra);

    /// <summary>String.prototype.split بتعبير نمطي، بنفس خوارزمية المواصفة (لا عناصر فارغة زائدة في النهاية).</summary>
    public static List<string> Split(string s, Regex re)
    {
        var sticky = new Regex(@"\G(?:" + re + ")", re.Options);
        var output = new List<string>();
        if (s.Length == 0)
        {
            if (!sticky.Match(s, 0).Success) output.Add(s);
            return output;
        }
        int p = 0, q = 0;
        while (q < s.Length)
        {
            var m = sticky.Match(s, q);
            if (!m.Success) { q++; continue; }
            int e = m.Index + m.Length;
            if (e == p) { q++; continue; }
            output.Add(s.Substring(p, q - p));
            p = e; q = p;
        }
        output.Add(s.Substring(p));
        return output;
    }

    /// <summary>String.prototype.slice(0, n)</summary>
    public static string Slice(string s, int n) => s.Length <= n ? s : s.Substring(0, n);

    /// <summary>String.prototype.trim — مسافات JavaScript (تشمل BOM).</summary>
    public static string Trim(string s) => s.Trim(WS);
    public static string TrimEnd(string s) => s.TrimEnd(WS);
    private static readonly char[] WS = Enumerable.Range(0, 0x3001).Select(i => (char)i)
        .Where(c => c != '\u0085' && (char.IsWhiteSpace(c) || c == '﻿')).Append('﻿').Distinct().ToArray();

    /// <summary>Number(x) في JavaScript لقيمة JSON.</summary>
    public static double Number(JsonNode? n)
    {
        if (n is null) return 0;
        if (n is JsonValue v)
        {
            switch (v.GetValueKind())
            {
                case JsonValueKind.Number: return Num(v);
                case JsonValueKind.True: return 1;
                case JsonValueKind.False: return 0;
                case JsonValueKind.Null: return 0;
                case JsonValueKind.String:
                    var s = Trim(v.GetValue<string>());
                    if (s.Length == 0) return 0;
                    return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : double.NaN;
            }
        }
        if (n is JsonArray a) return a.Count == 0 ? 0 : a.Count == 1 ? Number(a[0]) : double.NaN;
        return double.NaN;
    }

    /// <summary>قيمة رقمية أيًا كان نوعها الداخلي (int أو double أو نص JSON محلل).</summary>
    public static double Num(JsonValue v) =>
        v.TryGetValue<double>(out var d) ? d : double.Parse(v.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture);

    /// <summary>String(x) في JavaScript.</summary>
    public static string Str(JsonNode? n)
    {
        if (n is null) return "null";
        if (n is JsonValue v)
        {
            return v.GetValueKind() switch
            {
                JsonValueKind.String => v.GetValue<string>(),
                JsonValueKind.Number => NumStr(Num(v)),
                JsonValueKind.True => "true",
                JsonValueKind.False => "false",
                _ => "null"
            };
        }
        if (n is JsonArray a) return string.Join(",", a.Select(x => x is null ? "" : Str(x)));
        return "[object Object]";
    }

    public static string NumStr(double d)
    {
        if (double.IsNaN(d)) return "NaN";
        if (d == Math.Floor(d) && Math.Abs(d) < 1e15) return ((long)d).ToString(CultureInfo.InvariantCulture);
        return d.ToString("R", CultureInfo.InvariantCulture);
    }

    /// <summary>typeof x === 'string'</summary>
    public static string? AsString(JsonNode? n) =>
        n is JsonValue v && v.GetValueKind() == JsonValueKind.String ? v.GetValue<string>() : null;

    /// <summary>القيمة «صادقة» في JavaScript.</summary>
    public static bool Truthy(JsonNode? n)
    {
        if (n is null) return false;
        if (n is JsonValue v)
        {
            return v.GetValueKind() switch
            {
                JsonValueKind.String => v.GetValue<string>().Length > 0,
                JsonValueKind.Number => Num(v) is var d && d != 0 && !double.IsNaN(d),
                JsonValueKind.True => true,
                _ => false
            };
        }
        return true;
    }

    public static JsonObject? Obj(JsonNode? n) => n as JsonObject;

    /// <summary>Math.round في JavaScript (النصف يُقرَّب للأعلى).</summary>
    public static double Round(double d) => Math.Floor(d + 0.5);

    public static string Serialize(JsonNode? n) => n is null ? "null" : n.ToJsonString(JsonOut);
}
