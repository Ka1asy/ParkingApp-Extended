using System.Data;
using System.Security.Cryptography;
using System.Text;
using ParkingApp;
internal static class CloudSessions
{
    static string Hash(string value)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
    public static WireLogin Login(string login,string password)
    {
        var identity=ParkingData.Authenticate(login,password);
        var rows=ParkingData.Read("SELECT PasswordHash FROM Users WHERE Id=@id AND IsBlocked=0",("@id",identity.Id));
        if(rows.Rows.Count!=1||!ParkingData.Verify(password,(string)rows.Rows[0][0]))throw new InvalidOperationException("Вход не выполнен. Повторите попытку.");
        var fingerprint=Hash((string)rows.Rows[0][0]);var token=Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        using var c=ParkingData.Open();using var cmd=ParkingData.Command(c,null,"DELETE FROM CloudSessions WHERE ExpiresAt<=SYSUTCDATETIME(); INSERT INTO CloudSessions(TokenHash,UserId,PasswordFingerprint,ExpiresAt) VALUES(@t,@id,@p,DATEADD(hour,12,SYSUTCDATETIME()))",("@t",Hash(token)),("@id",identity.Id),("@p",fingerprint));cmd.ExecuteNonQuery();
        return identity with {Token=token};
    }
    static string? Token(HttpContext context)
    {
        var value=context.Request.Headers.Authorization.ToString();
        if(!value.StartsWith("Bearer ",StringComparison.Ordinal)||value.Length!=71)return null;
        var token=value[7..];return token.All(Uri.IsHexDigit)?token:null;
    }
    public static bool Authenticate(HttpContext context)
    {
        var token=Token(context);if(token==null)return false;
        var rows=ParkingData.Read(@"SELECT u.Id,u.FullName,u.RoleId,u.PasswordHash,s.PasswordFingerprint FROM CloudSessions s JOIN Users u ON u.Id=s.UserId WHERE s.TokenHash=@t AND s.ExpiresAt>SYSUTCDATETIME() AND u.IsBlocked=0",("@t",Hash(token)));
        if(rows.Rows.Count!=1)return false;var row=rows.Rows[0];
        if(!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Hash((string)row[3])),Encoding.ASCII.GetBytes((string)row[4])))return false;
        AppSession.UserId=(int)row[0];AppSession.UserName=(string)row[1];AppSession.RoleId=(int)row[2];return AppSession.RoleId is 1 or 2 or 3;
    }
    public static void Logout(HttpContext ctx){var token=Token(ctx);if(token==null)return;using var c=ParkingData.Open();using var cmd=ParkingData.Command(c,null,"DELETE FROM CloudSessions WHERE TokenHash=@t",("@t",Hash(token)));cmd.ExecuteNonQuery();}
}
