using Npgsql;

namespace LinguaChat.Api.Common;

public static class CloudConfig
{
    /// <summary>
    /// แปลง postgresql://user:pass@host/db?sslmode=require (แบบที่ Neon/Render ให้มา)
    /// เป็น connection string แบบ key=value ที่ Npgsql ใช้
    /// </summary>
    public static string FromDatabaseUrl(string url)
    {
        var uri = new Uri(url);
        var userInfo = uri.UserInfo.Split(':', 2);
        var host = uri.Host;
        // EF Migrations ใช้ advisory lock ซึ่งไม่ทำงานผ่าน connection pooler ของ Neon จึงต่อตรงแทน
        if (host.Contains("-pooler.")) host = host.Replace("-pooler.", ".");
        return new NpgsqlConnectionStringBuilder
        {
            Host = host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = uri.AbsolutePath.TrimStart('/'),
            Username = Uri.UnescapeDataString(userInfo[0]),
            Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : null,
            SslMode = SslMode.Require,
        }.ConnectionString;
    }
}
