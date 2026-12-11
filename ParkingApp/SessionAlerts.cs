using System.Data;

namespace ParkingApp;

internal static partial class ParkingData
{
    public record SessionAlert(int SessionId,string Kind,DateTime Time,string Plate,string Spot,bool Read)
    {
        public string Title=>Kind=="due"?"Плановое время парковки истекло":"Парковочная сессия завершена";
        public string Message=>$"Автомобиль {Plate} · место {Spot} · {Time:g}";
    }
    static void ValidateDuration(int minutes)=>Require(minutes is >=15 and <=1440,"Укажите срок парковки от 15 минут до 24 часов.");
    public static List<SessionAlert> Notifications(bool sync=true)
    {
        Require(SessionActive(),"Войдите в действующий аккаунт.");
        int user=AppSession.UserId; bool staff=AppSession.RoleId is 1 or 2;
        if(sync)Tx((c,t)=>{
            // Record each event once for this recipient, even after a restart.
            Change(c,t,@"INSERT INTO SessionNotifications(SessionId,UserId,Kind,EventTime)
                SELECT s.Id,@u,N'due',s.ExpectedEnd FROM ParkingSessions s
                WHERE s.ExpectedEnd<=SYSDATETIME() AND (s.Status=N'Активна' OR s.TimeOut>=s.ExpectedEnd)
                  AND (@staff=1 OR s.GuestUserId=@u)
                  AND NOT EXISTS(SELECT 1 FROM SessionNotifications n WITH(UPDLOCK,HOLDLOCK) WHERE n.SessionId=s.Id AND n.UserId=@u AND n.Kind=N'due')",("@u",user),("@staff",staff));
            Change(c,t,@"INSERT INTO SessionNotifications(SessionId,UserId,Kind,EventTime)
                SELECT s.Id,@u,N'closed',s.TimeOut FROM ParkingSessions s
                WHERE s.Status=N'Закрыта' AND s.ExpectedEnd IS NOT NULL AND s.TimeOut IS NOT NULL AND (@staff=1 OR s.GuestUserId=@u)
                  AND NOT EXISTS(SELECT 1 FROM SessionNotifications n WITH(UPDLOCK,HOLDLOCK) WHERE n.SessionId=s.Id AND n.UserId=@u AND n.Kind=N'closed')",("@u",user),("@staff",staff)); return 0;
        });
        return Read(@"SELECT TOP(300) n.SessionId,n.Kind,n.EventTime,v.PlateNumber,p.Number,n.ReadAt FROM SessionNotifications n JOIN ParkingSessions s ON s.Id=n.SessionId JOIN Vehicles v ON v.Id=s.VehicleId JOIN ParkingSpots p ON p.Id=s.SpotId WHERE n.UserId=@u AND (@staff=1 OR s.GuestUserId=@u) ORDER BY CASE WHEN n.ReadAt IS NULL THEN 0 ELSE 1 END,n.EventTime DESC,n.SessionId DESC",("@u",user),("@staff",staff))
            .Rows.Cast<DataRow>().Select(r=>new SessionAlert((int)r[0],(string)r[1],(DateTime)r[2],(string)r[3],(string)r[4],!r.IsNull(5))).ToList();
    }
    public static void ReadNotifications(int? session=null,string? kind=null)
    {
        Require(SessionActive(),"Войдите в действующий аккаунт.");
        Tx((c,t)=>{Change(c,t,"UPDATE SessionNotifications SET ReadAt=SYSDATETIME() WHERE UserId=@u AND ReadAt IS NULL AND (@s IS NULL OR SessionId=@s) AND (@k IS NULL OR Kind=@k)",("@u",AppSession.UserId),("@s",session),("@k",kind));return 0;});
    }
}
