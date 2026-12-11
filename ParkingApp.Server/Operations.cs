using System.Text.Json;
using ParkingApp;
internal static partial class Operations
{
    static T Get<T>(JsonElement body,string name) => body.GetProperty(name).Deserialize<T>(WireJson.Options)!;
    static void RequireRole(string role)
    {
        if (role switch { "all"=>AppSession.RoleId is 1 or 2 or 3, "staff"=>AppSession.RoleId is 1 or 2, "admin"=>AppSession.RoleId==1, "guest"=>AppSession.RoleId==3, _=>false }) return;
        throw new ForbiddenException();
    }
    public static object? Invoke(string operation,JsonElement body)
    {
        switch(operation)
        {
            case "RegisterGuest": return ParkingData.RegisterGuest(Get<string>(body,"fullName"),Get<string>(body,"login"),Get<string>(body,"password"),Get<string>(body,"email"));
            case "ResetPassword": return ParkingData.ResetPassword(Get<string>(body,"login"),Get<string>(body,"code"),Get<string>(body,"password"));
            case "ResetPasswordByEmail": return ParkingData.ResetPasswordByEmail(Get<string>(body,"login"),Get<string>(body,"input"),Get<string>(body,"code"),Get<string>(body,"password"));
            case "IssueRecoveryCode": RequireRole("all"); return ParkingData.IssueRecoveryCode(Get<string>(body,"currentPassword"),Get<bool>(body,"onlyIfMissing"));
            case "CurrentEmail": RequireRole("all"); return ParkingData.CurrentEmail();
            case "ConfirmEmail": RequireRole("all"); ParkingData.ConfirmEmail(Get<string>(body,"password"),Get<string>(body,"input"),Get<string>(body,"code")); return true;
            case "SessionActive": RequireRole("all"); return ParkingData.SessionActive();
            case "Request": RequireRole("guest"); ParkingData.Request(Get<int>(body,"spot"),Get<string>(body,"plate"),Get<string>(body,"phone"),Get<int>(body,"plannedMinutes")); return true;
            case "ProcessRequest": RequireRole("staff"); ParkingData.ProcessRequest(Get<int>(body,"id"),Get<bool>(body,"approve")); return true;
            case "CancelReservation": RequireRole("staff"); ParkingData.CancelReservation(Get<int>(body,"spot")); return true;
            case "SaveClient": RequireRole("staff"); ParkingData.SaveClient(Get<int?>(body,"id"),Get<string>(body,"name"),Get<string>(body,"phone"),Get<int>(body,"discount")); return true;
            case "SaveVehicle": RequireRole("staff"); ParkingData.SaveVehicle(Get<int?>(body,"id"),Get<int>(body,"client"),Get<string>(body,"plate"),Get<string>(body,"brand"),Get<string>(body,"model")); return true;
            case "SaveSpot": RequireRole("admin"); ParkingData.SaveSpot(Get<int?>(body,"id"),Get<string>(body,"number"),Get<string>(body,"type"),Get<string>(body,"zone")); return true;
            case "DeleteSpot": RequireRole("admin"); ParkingData.DeleteSpot(Get<int>(body,"id")); return true;
            case "SaveTariff": RequireRole("admin"); ParkingData.SaveTariff(Get<int?>(body,"id"),Get<string>(body,"name"),Get<decimal>(body,"hour"),Get<decimal>(body,"day"),Get<int>(body,"grace")); return true;
            case "Start": RequireRole("staff"); ParkingData.Start(Get<int>(body,"vehicle"),Get<int>(body,"spot"),Get<int>(body,"tariff"),Get<int>(body,"plannedMinutes")); return true;
            case "Quote": RequireRole("staff"); return ParkingData.Quote(Get<int>(body,"id"));
            case "Complete": RequireRole("staff"); ParkingData.CloudComplete(Get<ParkingData.Charge>(body,"quote"),Get<string>(body,"method")); return true;
            case "CreateOperator": RequireRole("admin"); return ParkingData.CreateOperator(Get<string>(body,"fullName"),Get<string>(body,"login"),Get<string>(body,"password"),Get<string>(body,"email"));
            case "ResetOperatorPassword": RequireRole("admin"); return ParkingData.ResetOperatorPassword(Get<int>(body,"id"),Get<string>(body,"password"));
            case "OperatorAccounts": RequireRole("admin"); return ParkingData.OperatorAccounts();
            case "SetOperatorBlocked": RequireRole("admin"); ParkingData.SetOperatorBlocked(Get<int>(body,"id"),Get<bool>(body,"blocked")); return true;
            case "AuditHistory": RequireRole("admin"); return WireTable.From(ParkingData.AuditHistory(Get<string>(body,"search")));
            case "LiveSessions": RequireRole("staff"); return ParkingData.LiveSessions();
            case "Report": RequireRole("admin"); return ParkingData.Report(Get<string>(body,"period"));
            case "RecentReceipts": RequireRole("staff"); return ParkingData.RecentReceipts();
            case "Receipt": RequireRole("staff"); return ParkingData.Receipt(Get<int>(body,"session"));
            case "AvailableSpots": RequireRole("staff"); return ParkingData.AvailableSpots();
            case "Tariffs": RequireRole("staff"); return ParkingData.Tariffs();
            case "Clients": RequireRole("staff"); return ParkingData.Clients();
            case "Vehicles": RequireRole("staff"); return ParkingData.Vehicles();
            case "BackupAlerts": RequireRole("admin"); return ParkingData.BackupAlerts();
            case "ReadBackupAlerts": RequireRole("admin"); ParkingData.ReadBackupAlerts(Get<long?>(body,"auditId")); return true;
            case "SessionDetails": RequireRole("all"); return ParkingData.SessionDetails(Get<int>(body,"sessionId"));
            case "Notifications": RequireRole("all"); return ParkingData.Notifications(Get<bool>(body,"sync"));
            case "ReadNotifications": RequireRole("all"); ParkingData.ReadNotifications(Get<int?>(body,"session"),Get<string?>(body,"kind")); return true;
            case "Spots": RequireRole("all"); return WireTable.From(ParkingData.Spots());
            case "SpotStatus": RequireRole("staff"); return WireTable.From(ParkingData.SpotStatus(Get<int>(body,"id")));
            case "SpotActive": RequireRole("staff"); return WireTable.From(ParkingData.SpotActive(Get<int>(body,"id")));
            case "SpotEdit": RequireRole("admin"); return WireTable.From(ParkingData.SpotEdit(Get<int?>(body,"id")));
            case "DirectoryClients": RequireRole("staff"); return WireTable.From(ParkingData.DirectoryClients(Get<string>(body,"term")));
            case "DirectoryVehicles": RequireRole("staff"); return WireTable.From(ParkingData.DirectoryVehicles(Get<string>(body,"term")));
            case "DirectoryTariffs": RequireRole("staff"); return WireTable.From(ParkingData.DirectoryTariffs(Get<string>(body,"term")));
            case "PendingRequests": RequireRole("staff"); return WireTable.From(ParkingData.PendingRequests());
            case "AdminSummary": RequireRole("admin"); return WireTable.From(ParkingData.AdminSummary());
            case "RecentPayments": RequireRole("admin"); return WireTable.From(ParkingData.RecentPayments());
            default: throw new ArgumentException("Неизвестная операция.");
        }
    }
}
internal sealed class ForbiddenException : Exception { }
