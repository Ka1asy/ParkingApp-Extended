using System.Data;
namespace ParkingApp;
internal static class ParkingClient
{
    public static string RegisterGuest(string fullName,string login,string password,string email="") => CloudApi.Enabled ? CloudApi.Call<string>("RegisterGuest",new {fullName,login,password,email})! : ParkingData.RegisterGuest(fullName,login,password,email);
    public static string ResetPassword(string login,string code,string password) => CloudApi.Enabled ? CloudApi.Call<string>("ResetPassword",new {login,code,password})! : ParkingData.ResetPassword(login,code,password);
    public static string ResetPasswordByEmail(string login,string input,string code,string password) => CloudApi.Enabled ? CloudApi.Call<string>("ResetPasswordByEmail",new {login,input,code,password})! : ParkingData.ResetPasswordByEmail(login,input,code,password);
    public static string? IssueRecoveryCode(string currentPassword,bool onlyIfMissing=false) => CloudApi.Enabled ? CloudApi.Call<string?>("IssueRecoveryCode",new {currentPassword,onlyIfMissing}) : ParkingData.IssueRecoveryCode(currentPassword,onlyIfMissing);
    public static ParkingData.EmailProfile CurrentEmail() => CloudApi.Enabled ? CloudApi.Call<ParkingData.EmailProfile>("CurrentEmail",new {})! : ParkingData.CurrentEmail();
    public static void ConfirmEmail(string password,string input,string code) { if(CloudApi.Enabled) CloudApi.Call<bool>("ConfirmEmail",new {password,input,code}); else ParkingData.ConfirmEmail(password,input,code); }
    public static bool SessionActive() => CloudApi.Enabled ? CloudApi.Call<bool>("SessionActive",new {})! : ParkingData.SessionActive();
    public static void Request(int spot,string plate,string phone,int plannedMinutes=120) { if(CloudApi.Enabled) CloudApi.Call<bool>("Request",new {spot,plate,phone,plannedMinutes}); else ParkingData.Request(spot,plate,phone,plannedMinutes); }
    public static void ProcessRequest(int id,bool approve) { if(CloudApi.Enabled) CloudApi.Call<bool>("ProcessRequest",new {id,approve}); else ParkingData.ProcessRequest(id,approve); }
    public static void CancelReservation(int spot) { if(CloudApi.Enabled) CloudApi.Call<bool>("CancelReservation",new {spot}); else ParkingData.CancelReservation(spot); }
    public static void SaveClient(int? id,string name,string phone,int discount) { if(CloudApi.Enabled) CloudApi.Call<bool>("SaveClient",new {id,name,phone,discount}); else ParkingData.SaveClient(id,name,phone,discount); }
    public static void SaveVehicle(int? id,int client,string plate,string brand,string model) { if(CloudApi.Enabled) CloudApi.Call<bool>("SaveVehicle",new {id,client,plate,brand,model}); else ParkingData.SaveVehicle(id,client,plate,brand,model); }
    public static void SaveSpot(int? id,string number,string type,string zone) { if(CloudApi.Enabled) CloudApi.Call<bool>("SaveSpot",new {id,number,type,zone}); else ParkingData.SaveSpot(id,number,type,zone); }
    public static void DeleteSpot(int id) { if(CloudApi.Enabled) CloudApi.Call<bool>("DeleteSpot",new {id}); else ParkingData.DeleteSpot(id); }
    public static void SaveTariff(int? id,string name,decimal hour,decimal day,int grace) { if(CloudApi.Enabled) CloudApi.Call<bool>("SaveTariff",new {id,name,hour,day,grace}); else ParkingData.SaveTariff(id,name,hour,day,grace); }
    public static void Start(int vehicle,int spot,int tariff,int plannedMinutes=0) { if(CloudApi.Enabled) CloudApi.Call<bool>("Start",new {vehicle,spot,tariff,plannedMinutes}); else ParkingData.Start(vehicle,spot,tariff,plannedMinutes); }
    public static ParkingData.Charge Quote(int id) => CloudApi.Enabled ? CloudApi.Call<ParkingData.Charge>("Quote",new {id})! : ParkingData.Quote(id);
    public static void Complete(ParkingData.Charge quote,string method) { if(CloudApi.Enabled) CloudApi.Call<bool>("Complete",new {quote,method}); else ParkingData.Complete(quote,method); }
    public static string CreateOperator(string fullName,string login,string password,string email="") => CloudApi.Enabled ? CloudApi.Call<string>("CreateOperator",new {fullName,login,password,email})! : ParkingData.CreateOperator(fullName,login,password,email);
    public static string ResetOperatorPassword(int id,string password) => CloudApi.Enabled ? CloudApi.Call<string>("ResetOperatorPassword",new {id,password})! : ParkingData.ResetOperatorPassword(id,password);
    public static List<ParkingData.OperatorAccount> OperatorAccounts() => CloudApi.Enabled ? CloudApi.Call<List<ParkingData.OperatorAccount>>("OperatorAccounts",new {})! : ParkingData.OperatorAccounts();
    public static void SetOperatorBlocked(int id,bool blocked) { if(CloudApi.Enabled) CloudApi.Call<bool>("SetOperatorBlocked",new {id,blocked}); else ParkingData.SetOperatorBlocked(id,blocked); }
    public static DataTable AuditHistory(string search="") => CloudApi.Enabled ? CloudApi.Call<WireTable>("AuditHistory",new {search})!.ToTable() : ParkingData.AuditHistory(search);
    public static List<ParkingData.LiveSession> LiveSessions() => CloudApi.Enabled ? CloudApi.Call<List<ParkingData.LiveSession>>("LiveSessions",new {})! : ParkingData.LiveSessions();
    public static List<ParkingData.ReportRow> Report(string period) => CloudApi.Enabled ? CloudApi.Call<List<ParkingData.ReportRow>>("Report",new {period})! : ParkingData.Report(period);
    public static List<ParkingData.Choice> RecentReceipts() => CloudApi.Enabled ? CloudApi.Call<List<ParkingData.Choice>>("RecentReceipts",new {})! : ParkingData.RecentReceipts();
    public static ParkingData.PaymentReceipt Receipt(int session) => CloudApi.Enabled ? CloudApi.Call<ParkingData.PaymentReceipt>("Receipt",new {session})! : ParkingData.Receipt(session);
    public static List<ParkingData.Choice> AvailableSpots() => CloudApi.Enabled ? CloudApi.Call<List<ParkingData.Choice>>("AvailableSpots",new {})! : ParkingData.AvailableSpots();
    public static List<ParkingData.Choice> Tariffs() => CloudApi.Enabled ? CloudApi.Call<List<ParkingData.Choice>>("Tariffs",new {})! : ParkingData.Tariffs();
    public static List<ParkingData.Choice> Clients() => CloudApi.Enabled ? CloudApi.Call<List<ParkingData.Choice>>("Clients",new {})! : ParkingData.Clients();
    public static List<ParkingData.Choice> Vehicles() => CloudApi.Enabled ? CloudApi.Call<List<ParkingData.Choice>>("Vehicles",new {})! : ParkingData.Vehicles();
    public static List<ParkingData.BackupAlert> BackupAlerts() => CloudApi.Enabled ? CloudApi.Call<List<ParkingData.BackupAlert>>("BackupAlerts",new {})! : ParkingData.BackupAlerts();
    public static void ReadBackupAlerts(long? auditId=null) { if(CloudApi.Enabled) CloudApi.Call<bool>("ReadBackupAlerts",new {auditId}); else ParkingData.ReadBackupAlerts(auditId); }
    public static ParkingData.SessionDetail SessionDetails(int sessionId) => CloudApi.Enabled ? CloudApi.Call<ParkingData.SessionDetail>("SessionDetails",new {sessionId})! : ParkingData.SessionDetails(sessionId);
    public static List<ParkingData.SessionAlert> Notifications(bool sync=true) => CloudApi.Enabled ? CloudApi.Call<List<ParkingData.SessionAlert>>("Notifications",new {sync})! : ParkingData.Notifications(sync);
    public static void ReadNotifications(int? session=null,string? kind=null) { if(CloudApi.Enabled) CloudApi.Call<bool>("ReadNotifications",new {session,kind}); else ParkingData.ReadNotifications(session,kind); }
    public static DataTable Spots() => CloudApi.Enabled ? CloudApi.Call<WireTable>("Spots",new {})!.ToTable() : ParkingData.Spots();
    public static DataTable SpotStatus(int id) => CloudApi.Enabled ? CloudApi.Call<WireTable>("SpotStatus",new {id})!.ToTable() : ParkingData.SpotStatus(id);
    public static DataTable SpotActive(int id) => CloudApi.Enabled ? CloudApi.Call<WireTable>("SpotActive",new {id})!.ToTable() : ParkingData.SpotActive(id);
    public static DataTable SpotEdit(int? id) => CloudApi.Enabled ? CloudApi.Call<WireTable>("SpotEdit",new {id})!.ToTable() : ParkingData.SpotEdit(id);
    public static DataTable DirectoryClients(string term) => CloudApi.Enabled ? CloudApi.Call<WireTable>("DirectoryClients",new {term})!.ToTable() : ParkingData.DirectoryClients(term);
    public static DataTable DirectoryVehicles(string term) => CloudApi.Enabled ? CloudApi.Call<WireTable>("DirectoryVehicles",new {term})!.ToTable() : ParkingData.DirectoryVehicles(term);
    public static DataTable DirectoryTariffs(string term) => CloudApi.Enabled ? CloudApi.Call<WireTable>("DirectoryTariffs",new {term})!.ToTable() : ParkingData.DirectoryTariffs(term);
    public static DataTable PendingRequests() => CloudApi.Enabled ? CloudApi.Call<WireTable>("PendingRequests",new {})!.ToTable() : ParkingData.PendingRequests();
    public static DataTable AdminSummary() => CloudApi.Enabled ? CloudApi.Call<WireTable>("AdminSummary",new {})!.ToTable() : ParkingData.AdminSummary();
    public static DataTable RecentPayments() => CloudApi.Enabled ? CloudApi.Call<WireTable>("RecentPayments",new {})!.ToTable() : ParkingData.RecentPayments();
}
