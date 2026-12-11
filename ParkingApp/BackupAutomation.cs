using Microsoft.Data.SqlClient;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;

namespace ParkingApp;

internal static class BackupAutomation
{
    public static string Folder=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ParkingApp","Backups","Automatic");
    public static string LastStatus {get {try {var f=Path.Combine(Folder,"last-status.txt");return File.Exists(f)?File.ReadAllText(f):"Ещё не выполнялось.";}catch(IOException){return "Статус недоступен.";}catch(UnauthorizedAccessException){return "Статус недоступен.";}}}
    public static string RunPrimary()=>Run(@"Server=(localdb)\MSSQLLocalDB;Database=ParkingDB;Integrated Security=True;TrustServerCertificate=True;Connect Timeout=15;",Folder,DateTime.Today);
    internal static string Run(string connection,string directory,DateTime date)
    {
        Directory.CreateDirectory(directory);var status=Path.Combine(directory,"last-status.txt");
        void Save(string message){File.WriteAllText(status,$"{DateTime.Now:g} · {message}");}
        using var mutex=new Mutex(false,"Local\\ParkingAppV5AutomaticBackup");bool taken=false;
        try {
            try{taken=mutex.WaitOne(TimeSpan.FromMinutes(3));}catch(AbandonedMutexException){taken=true;}
            if(!taken)throw new InvalidOperationException("Другая резервная копия ещё создаётся.");
            var cs=new SqlConnectionStringBuilder(connection);var database=cs.InitialCatalog;
            if(database!="ParkingDB"&&!Regex.IsMatch(database,@"\AParkingApp_Check_[A-Za-z0-9_]+\z"))throw new InvalidOperationException("Недопустимая база для автоматической копии.");
            using(var db=new SqlConnection(cs.ConnectionString)){db.Open();using var check=new SqlCommand("SELECT COUNT(*) FROM sys.tables WHERE name IN (N'Users',N'ParkingSpots',N'SessionNotifications',N'AuditLog')",db);if((int)check.ExecuteScalar()! !=4)throw new InvalidOperationException("Не найдена схема ParkingApp v5.");}
            var master=new SqlConnectionStringBuilder(cs.ConnectionString){InitialCatalog="master",AttachDBFilename=""};using var c=new SqlConnection(master.ConnectionString);c.Open();
            void Execute(string sql,string path){using var cmd=new SqlCommand(sql,c){CommandTimeout=180};cmd.Parameters.AddWithValue("@p",path);cmd.ExecuteNonQuery();}
            var path=Path.Combine(directory,$"{database}_Auto_{date:yyyy-MM-dd}.bak");
            if(File.Exists(path)){
                try{Execute("RESTORE VERIFYONLY FROM DISK=@p",path);Save("Копия за этот день уже проверена: "+Path.GetFileName(path));return path;}catch(SqlException){path=Path.Combine(directory,$"{database}_Auto_{date:yyyy-MM-dd}_{Guid.NewGuid():N}.bak");}
            }
            Execute($"BACKUP DATABASE [{database}] TO DISK=@p WITH COPY_ONLY,CHECKSUM",path);Execute("RESTORE VERIFYONLY FROM DISK=@p",path);
            using(var db=new SqlConnection(cs.ConnectionString)){db.Open();using var log=new SqlCommand("INSERT AuditLog(Actor,Action,Details) VALUES(N'Автоматизация',N'Автоматическая резервная копия',@d)",db);log.Parameters.AddWithValue("@d",Path.GetFileName(path));log.ExecuteNonQuery();}
            Save("Успешно: "+Path.GetFileName(path));return path;
        }catch(Exception ex){Save("Ошибка: "+ex.Message);throw;}finally{if(taken)mutex.ReleaseMutex();}
    }
}
