using Microsoft.Data.SqlClient;
using System.IO;
using System.Text.RegularExpressions;

namespace ParkingApp;

public static class AppSession
{
    public static int UserId { get; set; }
    public static string UserName { get; set; } = string.Empty;
    public static int RoleId { get; set; }
    const string LocalConnection=@"Server=(localdb)\MSSQLLocalDB;Database=ParkingDB;Trusted_Connection=True;TrustServerCertificate=True;Connect Timeout=8;";
    static string DatabaseSetting=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ParkingApp","active-db.txt");
    static bool ValidDatabase(string name)=>name=="ParkingDB"||Regex.IsMatch(name,@"\AParkingApp_Restored_[A-Za-z0-9_]+\z");
    public static bool CanSwitchDatabase=>!CloudApi.Enabled&&string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("PARKINGAPP_CONNECTION"));
    public static string ConnectionString=LoadConnection();
    static string LoadConnection()
    {
        var configured=Environment.GetEnvironmentVariable("PARKINGAPP_CONNECTION");if(!string.IsNullOrWhiteSpace(configured))return configured;
        var cs=new SqlConnectionStringBuilder(LocalConnection);
        try{if(File.Exists(DatabaseSetting)){var name=File.ReadAllText(DatabaseSetting).Trim();if(ValidDatabase(name))cs.InitialCatalog=name;}}catch(IOException){}catch(UnauthorizedAccessException){}
        return cs.ConnectionString;
    }
    public static void SwitchDatabase(string database)
    {
        if(!CanSwitchDatabase||!ValidDatabase(database))throw new InvalidOperationException("Нельзя переключить текущую базу.");
        var cs=new SqlConnectionStringBuilder(LocalConnection){InitialCatalog=database};
        using(var c=new SqlConnection(cs.ConnectionString)){c.Open();using var cmd=new SqlCommand("SELECT COUNT(*) FROM sys.tables WHERE name IN (N'Users',N'AuditLog',N'ParkingSpots')",c);if((int)cmd.ExecuteScalar()! !=3)throw new InvalidOperationException("База не содержит требуемую схему ParkingApp.");foreach(var name in new[]{"ParkingApp.Migration_v5.sql","ParkingApp.Migration_Email.sql"}){using var script=typeof(AppSession).Assembly.GetManifestResourceStream(name)??throw new InvalidOperationException("Не найден скрипт обновления.");using var reader=new StreamReader(script);cmd.CommandText=reader.ReadToEnd();cmd.CommandTimeout=120;cmd.ExecuteNonQuery();}}
        Directory.CreateDirectory(Path.GetDirectoryName(DatabaseSetting)!);File.WriteAllText(DatabaseSetting,database);
        ConnectionString=cs.ConnectionString;Clear();
    }
    public static void Clear(){UserId=0;UserName="";RoleId=0;}
}
