using Microsoft.Data.SqlClient;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Globalization;

namespace ParkingApp;

internal static class BackupAutomation
{
    public const int RetainedCopies=3;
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
            string Rotate()
            {
                // Only our own dated .bak files for this database, directly inside the automatic folder.
                var root=Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory));var pattern=new Regex("^"+Regex.Escape(database)+@"_Auto_(?<day>\d{4}-\d{2}-\d{2})(?:_[0-9a-f]{32})?\.bak$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
                var candidates=new List<(FileInfo File,DateTime Day)>();
                foreach(var file in new DirectoryInfo(root).EnumerateFiles("*.bak",SearchOption.TopDirectoryOnly))
                {
                    if((file.Attributes&FileAttributes.ReparsePoint)!=0||!string.Equals(Path.GetDirectoryName(file.FullName),root,StringComparison.OrdinalIgnoreCase))continue;
                    var m=pattern.Match(file.Name);if(m.Success&&DateTime.TryParseExact(m.Groups["day"].Value,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var day))candidates.Add((file,day));
                }
                var ordered=candidates.OrderByDescending(x=>x.Day).ThenByDescending(x=>x.File.LastWriteTimeUtc).ThenByDescending(x=>x.File.Name,StringComparer.OrdinalIgnoreCase).ToList();
                if(ordered.Count<=RetainedCopies)return $"Автоматических копий: {ordered.Count}/{RetainedCopies}.";
                // Never remove an older backup unless all three newer backups can be verified.
                try{foreach(var item in ordered.Take(RetainedCopies))Execute("RESTORE VERIFYONLY FROM DISK=@p",item.File.FullName);}
                catch(SqlException){return "Ротация отложена: не удалось проверить три новые копии; старые сохранены.";}
                int removed=0;bool failed=false;
                foreach(var item in ordered.Skip(RetainedCopies)){
                    try{File.Delete(item.File.FullName);removed++;}catch(IOException){failed=true;}catch(UnauthorizedAccessException){failed=true;}
                }
                return failed?$"Удалено старых: {removed}. Некоторые старые копии сохранены из-за ошибки доступа.":$"Удалено старых: {removed}. Сохранены {RetainedCopies} последние копии.";
            }
            string RotateSafely(){try{return Rotate();}catch(IOException){return "Ротация отложена: ошибка доступа к папке; старые копии сохранены.";}catch(UnauthorizedAccessException){return "Ротация отложена: нет доступа к папке; старые копии сохранены.";}}
            var path=Path.Combine(directory,$"{database}_Auto_{date:yyyy-MM-dd}.bak");
            if(File.Exists(path)){
                try{Execute("RESTORE VERIFYONLY FROM DISK=@p",path);Save("Копия за этот день уже проверена: "+Path.GetFileName(path)+". "+RotateSafely());return path;}catch(SqlException){path=Path.Combine(directory,$"{database}_Auto_{date:yyyy-MM-dd}_{Guid.NewGuid():N}.bak");}
            }
            Execute($"BACKUP DATABASE [{database}] TO DISK=@p WITH COPY_ONLY,CHECKSUM",path);Execute("RESTORE VERIFYONLY FROM DISK=@p",path);
            var rotation=RotateSafely();
            using(var db=new SqlConnection(cs.ConnectionString)){db.Open();using var log=new SqlCommand("INSERT AuditLog(Actor,Action,Details) VALUES(N'Автоматизация',N'Автоматическая резервная копия',@d)",db);log.Parameters.AddWithValue("@d",Path.GetFileName(path)+" · "+rotation);log.ExecuteNonQuery();}
            Save("Успешно: "+Path.GetFileName(path)+". "+rotation);return path;
        }catch(Exception ex){Save("Ошибка: "+ex.Message);throw;}finally{if(taken)mutex.ReleaseMutex();}
    }
}
