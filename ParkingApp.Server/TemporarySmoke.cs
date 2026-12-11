using System.Data;
using System.Text.RegularExpressions;
using ParkingApp;

// Disabled unless an operator sets one exact synthetic login and a short UTC deadline.
// No production account can be deleted through this capability.
internal static class TemporarySmoke
{
    public const string Name="Temporary Cloud Smoke Test";
    public static bool Enabled(IConfiguration config,string login)
    {
        var configured=config["PARKINGAPP_SMOKE_LOGIN"];
        return configured!=null&&Regex.IsMatch(configured,@"\Acloud-smoke-[0-9a-f]{32}\z")&&
            string.Equals(login,configured,StringComparison.Ordinal)&&
            DateTimeOffset.TryParse(config["PARKINGAPP_SMOKE_UNTIL"],out var until)&&
            until>DateTimeOffset.UtcNow&&until<=DateTimeOffset.UtcNow.AddHours(2);
    }
    public static bool Cleanup(string login,string password)
    {
        using var c=ParkingData.Open();using var t=c.BeginTransaction(IsolationLevel.Serializable);
        int id;string hash;
        using(var cmd=ParkingData.Command(c,t,"SELECT Id,PasswordHash,FullName,RoleId,Email FROM Users WITH(UPDLOCK,HOLDLOCK) WHERE Login=@l",("@l",login)))
        using(var row=cmd.ExecuteReader()){
            if(!row.Read()){row.Close();t.Commit();return true;}
            id=row.GetInt32(0);hash=row.GetString(1);
            if(row.GetString(2)!=Name||row.GetInt32(3)!=3||!row.IsDBNull(4)||!ParkingData.Verify(password,hash))throw new ForbiddenException();
        }
        // Unexpected business data must prevent cleanup. SQL foreign keys also protect referenced users.
        using(var check=ParkingData.Command(c,t,@"SELECT (SELECT COUNT(*) FROM ParkingSessions WHERE UserId=@id OR GuestUserId=@id)+(SELECT COUNT(*) FROM BookingRequests WHERE GuestUserId=@id)+(SELECT COUNT(*) FROM EmailCodes WHERE UserId=@id)+(SELECT COUNT(*) FROM SessionNotifications WHERE UserId=@id)+(SELECT COUNT(*) FROM BackupNotificationReads WHERE UserId=@id)",("@id",id)))
            if(Convert.ToInt32(check.ExecuteScalar())!=0)throw new InvalidOperationException("Temporary account has unexpected business records; cleanup canceled.");
        using(var cmd=ParkingData.Command(c,t,@"DELETE FROM CloudSessions WHERE UserId=@id;
            DELETE FROM AuditLog WHERE UserId=@id OR (UserId IS NULL AND Action=N'Гость зарегистрирован' AND Details=@l);
            DELETE FROM Users WHERE Id=@id AND Login=@l AND RoleId=3 AND FullName=@n;",("@id",id),("@l",login),("@n",Name)))cmd.ExecuteNonQuery();
        t.Commit();return true;
    }
}
