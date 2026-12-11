using System.Text.RegularExpressions;

namespace Wifaq.Web.Infrastructure;

/// <summary>
/// الإعدادات من متغيرات البيئة، مع قراءة ملف .env (المفاتيح السرية لا تُكتب في الكود ولا تُرفع إلى GitHub).
/// </summary>
public static class Env
{
    private static readonly Regex Line = new(@"^\s*([A-Z_][A-Z0-9_]*)\s*=\s*(.*?)\s*$");

    /// <summary>يقرأ أول ملف .env يجده (مجلد المشروع ثم المجلدات الأعلى)؛ المتغيرات الموجودة مسبقًا لا تُستبدل.</summary>
    public static string? Load(string startDir)
    {
        var dir = new DirectoryInfo(startDir);
        for (int i = 0; i < 4 && dir is not null; i++, dir = dir.Parent)
        {
            var file = Path.Combine(dir.FullName, ".env");
            if (!File.Exists(file)) continue;
            foreach (var raw in File.ReadAllLines(file))
            {
                var m = Line.Match(raw);
                if (!m.Success || Environment.GetEnvironmentVariable(m.Groups[1].Value) is { Length: > 0 }) continue;
                Environment.SetEnvironmentVariable(m.Groups[1].Value, Regex.Replace(m.Groups[2].Value, "^[\"']|[\"']$", ""));
            }
            return file;
        }
        return null;
    }

    public static string? Get(string key) => Environment.GetEnvironmentVariable(key) is { Length: > 0 } v ? v : null;
    public static string Get(string key, string fallback) => Get(key) ?? fallback;
    public static double Num(string key, double fallback) =>
        double.TryParse(Get(key), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : fallback;
}
