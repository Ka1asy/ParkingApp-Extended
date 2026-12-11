using Microsoft.Data.SqlClient;
using System.Data;
using System.IO;

namespace ParkingApp;

internal static partial class ParkingData
{
    public record OperatorAccount(int Id,string Label,bool Blocked);
    public record LiveSession(int Id,string Plate,string Spot,DateTime Started,decimal Hour,decimal Day,int Grace,int Discount,DateTime? ExpectedEnd)
    {
        public decimal Price(DateTime now)=>CalculatePrice(now<Started?TimeSpan.Zero:now-Started,Hour,Day,Grace,Discount);
    }
    public record ReportRow(DateTime Period,decimal Revenue,int Visits,int Payments);
    public record PaymentReceipt(int Id,int SessionId,string Plate,string Spot,DateTime In,DateTime Out,DateTime Paid,decimal Amount,string Method,string Operator);

    public static bool SessionActive()
    {
        if(AppSession.UserId<=0)return false;
        using var c=Open(); using var cmd=Command(c,null,"SELECT COUNT(*) FROM Users WHERE Id=@id AND RoleId=@r AND IsBlocked=0",("@id",AppSession.UserId),("@r",AppSession.RoleId));
        return (int)cmd.ExecuteScalar()! == 1;
    }
    static void Audit(SqlConnection c,SqlTransaction t,string action,string details)
    {
        Change(c,t,"INSERT INTO AuditLog(UserId,Actor,Action,Details,OccurredAt) SELECT u.Id,LEFT(COALESCE(u.FullName+N' ('+u.Login+N')',N'Без входа'),150),@a,@d,SYSDATETIME() FROM (SELECT 1 AS X) AS x LEFT JOIN Users u ON u.Id=@id",("@id",AppSession.UserId),("@a",action),("@d",details.Length>500?details[..500]:details));
    }
    public static void RecordLogin()=>Tx((c,t)=>{Audit(c,t,"Вход в систему","");return 0;});
    public static List<OperatorAccount> OperatorAccounts()
    {
        Role(true);
        return Read("SELECT Id,FullName+N' · '+Login AS Label,IsBlocked FROM Users WHERE RoleId=2 ORDER BY FullName,Login").Rows.Cast<DataRow>()
            .Select(r=>new OperatorAccount((int)r[0],(string)r[1],(bool)r[2])).ToList();
    }
    public static void SetOperatorBlocked(int id,bool blocked)
    {
        Role(true); Tx((c,t)=>{
            Require(Change(c,t,"UPDATE Users SET IsBlocked=@b WHERE Id=@id AND RoleId=2",("@b",blocked),("@id",id))==1,"Оператор не найден.");
            Audit(c,t,blocked?"Оператор заблокирован":"Оператор разблокирован",$"Аккаунт #{id}");return 0;
        });
    }
    public static DataTable AuditHistory(string search="")
    {
        Role(true); return Read("SELECT TOP 500 OccurredAt,Actor,Action,Details FROM AuditLog WHERE Actor LIKE @q OR Action LIKE @q OR Details LIKE @q ORDER BY OccurredAt DESC,Id DESC",("@q","%"+search.Trim()+"%"));
    }
    public static List<LiveSession> LiveSessions()
    {
        Role(); return Read(@"SELECT s.Id,v.PlateNumber,p.Number,s.TimeIn,t.HourPrice,t.DayPrice,t.GraceMinutes,c.Discount,s.ExpectedEnd FROM ParkingSessions s JOIN Vehicles v ON v.Id=s.VehicleId JOIN Clients c ON c.Id=v.ClientId JOIN ParkingSpots p ON p.Id=s.SpotId JOIN Tariffs t ON t.Id=s.TariffId WHERE s.Status=N'Активна' ORDER BY s.TimeIn")
            .Rows.Cast<DataRow>().Select(r=>new LiveSession((int)r[0],(string)r[1],(string)r[2],(DateTime)r[3],(decimal)r[4],(decimal)r[5],(int)r[6],(int)r[7],r.IsNull(8)?null:(DateTime)r[8])).ToList();
    }
    public static List<ReportRow> Report(string period)
    {
        Role(true);var today=ParkingClock.Today;
        var first=period switch {"day"=>today.AddDays(-13),"month"=>new DateTime(today.Year,today.Month,1).AddMonths(-11),"year"=>new DateTime(today.Year-4,1,1),_=>throw new ArgumentException("Неизвестный период")};
        DateTime Bucket(DateTime d)=>period switch {"day"=>d.Date,"month"=>new DateTime(d.Year,d.Month,1),_=>new DateTime(d.Year,1,1)};
        DateTime Next(DateTime d)=>period switch {"day"=>d.AddDays(1),"month"=>d.AddMonths(1),_=>d.AddYears(1)};
        var end=Next(Bucket(today)); var rows=new SortedDictionary<DateTime,ReportRow>();
        for(var d=first;d<end;d=Next(d))rows[d]=new ReportRow(d,0,0,0);
        var payments=Read("SELECT CAST(PayDate AS date) AS Day,SUM(Amount) AS Revenue,COUNT(*) AS N FROM Payments WHERE Status=N'Оплачено' AND PayDate>=@a AND PayDate<@b GROUP BY CAST(PayDate AS date)",("@a",first),("@b",end));
        foreach(DataRow r in payments.Rows){var k=Bucket((DateTime)r[0]);var row=rows[k];rows[k]=row with {Revenue=row.Revenue+Convert.ToDecimal(r[1]),Payments=row.Payments+(int)r[2]};}
        var visits=Read("SELECT CAST(TimeIn AS date) AS Day,COUNT(*) AS N FROM ParkingSessions WHERE TimeIn>=@a AND TimeIn<@b GROUP BY CAST(TimeIn AS date)",("@a",first),("@b",end));
        foreach(DataRow r in visits.Rows){var k=Bucket((DateTime)r[0]);var row=rows[k];rows[k]=row with {Visits=row.Visits+(int)r[1]};}
        return rows.Values.ToList();
    }
    public static List<Choice> RecentReceipts()
    {
        Role(); return Choices("SELECT TOP 200 pay.SessionId,N'Чек #'+CONVERT(nvarchar(30),pay.Id)+N' · '+v.PlateNumber+N' · '+CONVERT(nvarchar(30),pay.Amount)+N' ₽' FROM Payments pay JOIN ParkingSessions s ON s.Id=pay.SessionId JOIN Vehicles v ON v.Id=s.VehicleId WHERE pay.Status=N'Оплачено' ORDER BY pay.PayDate DESC,pay.Id DESC");
    }
    public static PaymentReceipt Receipt(int session)
    {
        Role(); var rows=Read(@"SELECT pay.Id,pay.SessionId,v.PlateNumber,p.Number,s.TimeIn,s.TimeOut,pay.PayDate,pay.Amount,pay.PayMethod,COALESCE((SELECT TOP 1 Actor FROM AuditLog WHERE Action=N'Выезд и оплата' AND Details LIKE N'Сессия #'+CONVERT(nvarchar(20),s.Id)+N';%' ORDER BY Id DESC),N'Не зафиксирован') FROM Payments pay JOIN ParkingSessions s ON s.Id=pay.SessionId JOIN Vehicles v ON v.Id=s.VehicleId JOIN ParkingSpots p ON p.Id=s.SpotId WHERE pay.SessionId=@id AND pay.Status=N'Оплачено'",("@id",session));
        Require(rows.Rows.Count==1,"Оплаченный чек не найден.");var r=rows.Rows[0];
        return new PaymentReceipt((int)r[0],(int)r[1],(string)r[2],(string)r[3],(DateTime)r[4],(DateTime)r[5],(DateTime)r[6],(decimal)r[7],(string)r[8],(string)r[9]);
    }

    static SqlConnection Master()
    {
        var builder=new SqlConnectionStringBuilder(AppSession.ConnectionString){InitialCatalog="master",AttachDBFilename=""};
        var c=new SqlConnection(builder.ConnectionString);c.Open();return c;
    }
    static string Identifier(string s)=>"["+s.Replace("]","]]")+"]";
    static string Literal(string s)=>"N'"+s.Replace("'","''")+"'";
    public static void Backup(string path)
    {
        Role(true);path=Path.GetFullPath(path);Require(!File.Exists(path),"Выберите новое имя файла резервной копии.");
        using(var c=Master())
        using(var cmd=Command(c,null,$"BACKUP DATABASE {Identifier(CurrentDatabase)} TO DISK=@path WITH COPY_ONLY,CHECKSUM",("@path",path)))
        {cmd.CommandTimeout=120;cmd.ExecuteNonQuery();}
        Tx((c,t)=>{Audit(c,t,"Резервная копия создана",Path.GetFileName(path));return 0;});
    }
    public static string CurrentDatabase=>new SqlConnectionStringBuilder(AppSession.ConnectionString).InitialCatalog;
    public static string RestoreBackup(string path)
    {
        Role(true);path=Path.GetFullPath(path);Require(File.Exists(path),"Файл копии не найден.");
        using var c=Master();
        DataTable Load(string sql){using var cmd=Command(c,null,sql,("@path",path));cmd.CommandTimeout=120;using var r=cmd.ExecuteReader();var d=new DataTable();d.Load(r);return d;}
        var info=Load("RESTORE HEADERONLY FROM DISK=@path");Require(info.Rows.Count==1,"Выберите файл с одной полной резервной копией.");
        var source=Convert.ToString(info.Rows[0]["DatabaseName"])??"";
        bool isTest=CurrentDatabase.StartsWith("ParkingApp_Check_");
        Require(Convert.ToInt32(info.Rows[0]["BackupType"])==1 && (source=="ParkingDB"||source.StartsWith("ParkingApp_Restored_")||(isTest&&source.StartsWith("ParkingApp_Check_"))),"Резервная копия не относится к ParkingApp.");
        using(var verify=Command(c,null,"RESTORE VERIFYONLY FROM DISK=@path",("@path",path))){verify.CommandTimeout=120;verify.ExecuteNonQuery();}
        var files=Load("RESTORE FILELISTONLY FROM DISK=@path");
        Require(files.Rows.Count==2,"Поддерживаются копии с одним файлом данных и журналом.");
        var data=files.Rows.Cast<DataRow>().SingleOrDefault(r=>Convert.ToString(r["Type"])=="D");
        var log=files.Rows.Cast<DataRow>().SingleOrDefault(r=>Convert.ToString(r["Type"])=="L");
        Require(data!=null&&log!=null,"Неподдерживаемая структура файла базы.");
        var name=(isTest?"ParkingApp_Check_Restored_":"ParkingApp_Restored_")+ParkingClock.Now.ToString("yyyyMMdd_HHmmss")+"_"+Guid.NewGuid().ToString("N")[..8];
        string folder;
        using(var q=Command(c,null,"SELECT CONVERT(nvarchar(4000),SERVERPROPERTY('InstanceDefaultDataPath'))"))folder=Convert.ToString(q.ExecuteScalar())??"";
        Require(!string.IsNullOrWhiteSpace(folder),"SQL Server не сообщил папку базы данных.");
        var dataFile=Path.Combine(folder,name+".mdf");var logFile=Path.Combine(folder,name+"_log.ldf");
        var sql=$"RESTORE DATABASE {Identifier(name)} FROM DISK=@path WITH MOVE {Literal((string)data!["LogicalName"])} TO {Literal(dataFile)}, MOVE {Literal((string)log!["LogicalName"])} TO {Literal(logFile)}, RECOVERY";
        using(var restore=Command(c,null,sql,("@path",path))){restore.CommandTimeout=180;restore.ExecuteNonQuery();}
        var cs=new SqlConnectionStringBuilder(AppSession.ConnectionString){InitialCatalog=name,AttachDBFilename=""};
        using(var restored=new SqlConnection(cs.ConnectionString))
        {
            restored.Open(); using var cmd=Command(restored,null,"SELECT COUNT(*) FROM sys.tables WHERE name IN (N'Users',N'Roles',N'ParkingSpots',N'ParkingSessions',N'Payments',N'Clients',N'Vehicles',N'Tariffs',N'BookingRequests')");
            Require((int)cmd.ExecuteScalar()! ==9,"Копия создана, но в ней нет схемы ParkingApp.");
            // A copy from an earlier ParkingApp release may be upgraded safely in the newly restored database.
            using var stream=typeof(ParkingData).Assembly.GetManifestResourceStream("ParkingApp.Migration_Extended.sql")??throw new InvalidOperationException("Не найден скрипт обновления базы.");
            using var reader=new StreamReader(stream);cmd.CommandText=reader.ReadToEnd();cmd.CommandTimeout=120;cmd.ExecuteNonQuery();
            using var v5=typeof(ParkingData).Assembly.GetManifestResourceStream("ParkingApp.Migration_v5.sql")??throw new InvalidOperationException("Не найден скрипт v5.");
            using var v5reader=new StreamReader(v5);cmd.CommandText=v5reader.ReadToEnd();cmd.ExecuteNonQuery();
            using var emailMigration=typeof(ParkingData).Assembly.GetManifestResourceStream("ParkingApp.Migration_Email.sql")??throw new InvalidOperationException("Не найден скрипт обновления почты.");
            using var emailReader=new StreamReader(emailMigration);cmd.CommandText=emailReader.ReadToEnd();cmd.ExecuteNonQuery();
        }
        Tx((db,t)=>{Audit(db,t,"Копия восстановлена",name);return 0;});return name;
    }
    public static List<string> RestoredDatabases()
    {
        Role(true);using var c=Master();using var cmd=Command(c,null,"SELECT name FROM sys.databases WHERE name LIKE N'ParkingApp[_]Restored[_]%' AND state=0 ORDER BY create_date DESC");using var r=cmd.ExecuteReader();var list=new List<string>();while(r.Read())list.Add(r.GetString(0));return list;
    }
}
