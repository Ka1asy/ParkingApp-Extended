using System.Data;

namespace ParkingApp;

internal static partial class ParkingData
{
    public record SessionAlert(int SessionId,string Kind,DateTime Time,string Plate,string Spot,bool Read)
    {
        public string Title=>Kind=="due"?"Плановое время парковки истекло":"Парковочная сессия завершена";
        public string Message=>$"Автомобиль {Plate} · место {Spot} · {Time:g}";
    }
    public record BackupAlert(long AuditId,DateTime Time,string Details,bool Read)
    {
        public string Title=>"Автоматическая резервная копия создана";
        public string Message=>$"{Time:g} · {Details}";
    }
    public static List<BackupAlert> BackupAlerts()
    {
        Role(true);
        return Read(@"SELECT TOP(300) a.Id,a.OccurredAt,a.Details,r.ReadAt FROM AuditLog a LEFT JOIN BackupNotificationReads r ON r.AuditId=a.Id AND r.UserId=@u
            WHERE a.Action=N'Автоматическая резервная копия' ORDER BY CASE WHEN r.ReadAt IS NULL THEN 0 ELSE 1 END,a.OccurredAt DESC,a.Id DESC",("@u",AppSession.UserId))
            .Rows.Cast<DataRow>().Select(r=>new BackupAlert((long)r[0],(DateTime)r[1],(string)r[2],!r.IsNull(3))).ToList();
    }
    public static void ReadBackupAlerts(long? auditId=null)
    {
        Role(true);
        Tx((c,t)=>{Change(c,t,@"INSERT BackupNotificationReads(AuditId,UserId,ReadAt) SELECT a.Id,@u,SYSDATETIME() FROM AuditLog a WHERE a.Action=N'Автоматическая резервная копия' AND (@id IS NULL OR a.Id=@id)
            AND NOT EXISTS(SELECT 1 FROM BackupNotificationReads r WITH(UPDLOCK,HOLDLOCK) WHERE r.AuditId=a.Id AND r.UserId=@u)",("@u",AppSession.UserId),("@id",auditId));return 0;});
    }
    public record SessionDetail(int Id,string Plate,string Spot,string Tariff,DateTime Started,DateTime? ExpectedEnd,DateTime? Finished,string Status,decimal Amount)
    {
        public bool IsActive=>Status=="Активна";
    }
    public static SessionDetail SessionDetails(int sessionId)
    {
        Require(SessionActive(),"Войдите в действующий аккаунт.");
        var rows=Read(@"SELECT s.Id,v.PlateNumber,p.Number,t.Name,s.TimeIn,s.ExpectedEnd,s.TimeOut,s.Status,s.TotalSum,t.HourPrice,t.DayPrice,t.GraceMinutes,c.Discount
            FROM ParkingSessions s JOIN Vehicles v ON v.Id=s.VehicleId JOIN ParkingSpots p ON p.Id=s.SpotId JOIN Tariffs t ON t.Id=s.TariffId JOIN Clients c ON c.Id=v.ClientId
            WHERE s.Id=@id AND (@staff=1 OR s.GuestUserId=@u)",("@id",sessionId),("@staff",AppSession.RoleId is 1 or 2),("@u",AppSession.UserId));
        Require(rows.Rows.Count==1,"Сессия не найдена или недоступна.");var r=rows.Rows[0];var started=(DateTime)r[4];var status=(string)r[7];
        var amount=status=="Активна"?CalculatePrice(ParkingClock.Now<started?TimeSpan.Zero:ParkingClock.Now-started,(decimal)r[9],(decimal)r[10],(int)r[11],(int)r[12]):(decimal)r[8];
        return new((int)r[0],(string)r[1],(string)r[2],(string)r[3],started,r.IsNull(5)?null:(DateTime)r[5],r.IsNull(6)?null:(DateTime)r[6],status,amount);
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
