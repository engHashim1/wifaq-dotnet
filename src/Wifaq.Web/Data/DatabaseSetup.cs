using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Wifaq.Web.Data;

/// <summary>
/// إنشاء قاعدة البيانات أو ترقيتها عند التشغيل. إن كانت ملفاتها (‎.mdf) موجودة على القرص لكنها غير مسجّلة في LocalDB
/// (يحدث إذا أُعيد إنشاء نسخة LocalDB)، تُعاد إلى الخدمة (Attach) بدل الفشل، فلا تضيع البيانات.
/// </summary>
public static class DatabaseSetup
{
    public static async Task EnsureAsync(WifaqDbContext db, ILogger log)
    {
        try { await MigrateAsync(db); }
        catch (SqlException e) when (e.Number is 5170 or 1802)
        {
            log.LogWarning("ملفات قاعدة البيانات موجودة لكنها غير مسجّلة في LocalDB — أعيد ربطها");
            await AttachAsync(db.Database.GetConnectionString()!);
            await MigrateAsync(db);
        }
    }

    private static async Task MigrateAsync(WifaqDbContext db)
    {
        // الترحيلات في مجلد Data/Migrations؛ إن لم توجد يُنشأ المخطط مباشرة من النموذج
        if (db.Database.GetMigrations().Any()) await db.Database.MigrateAsync();
        else await db.Database.EnsureCreatedAsync();
    }

    private static async Task AttachAsync(string connectionString)
    {
        var cs = new SqlConnectionStringBuilder(connectionString);
        var name = cs.InitialCatalog;
        cs.InitialCatalog = "master";
        await using var conn = new SqlConnection(cs.ConnectionString);
        await conn.OpenAsync();
        await using var dirCmd = new SqlCommand("SELECT CAST(SERVERPROPERTY('InstanceDefaultDataPath') AS nvarchar(400))", conn);
        var dir = (string)(await dirCmd.ExecuteScalarAsync())!;
        string mdf = Path.Combine(dir, name + ".mdf"), ldf = Path.Combine(dir, name + "_log.ldf");
        if (!File.Exists(mdf)) throw new FileNotFoundException("ملف قاعدة البيانات غير موجود", mdf);
        var files = File.Exists(ldf) ? $"(FILENAME = N'{mdf.Replace("'", "''")}'), (FILENAME = N'{ldf.Replace("'", "''")}')" : $"(FILENAME = N'{mdf.Replace("'", "''")}')";
        await using var attach = new SqlCommand($"CREATE DATABASE [{name.Replace("]", "]]")}] ON {files} FOR {(File.Exists(ldf) ? "ATTACH" : "ATTACH_REBUILD_LOG")}", conn);
        await attach.ExecuteNonQueryAsync();
    }
}
