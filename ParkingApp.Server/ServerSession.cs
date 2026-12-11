namespace ParkingApp;
internal static class AppSession
{
    sealed class State { public int Id;public int Role;public string Name=""; }
    static readonly AsyncLocal<State?> Current=new();
    static State Value=>Current.Value??=new();
    public static int UserId {get=>Value.Id;set=>Value.Id=value;}
    public static int RoleId {get=>Value.Role;set=>Value.Role=value;}
    public static string UserName {get=>Value.Name;set=>Value.Name=value;}
    public static string ConnectionString {get;set;}="";
    public static void Clear()=>Current.Value=null;
}
