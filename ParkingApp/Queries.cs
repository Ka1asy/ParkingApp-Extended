using System.Data;
namespace ParkingApp;
internal static partial class ParkingData
{
    public static DataTable Spots(){Require(SessionActive(),"Войдите в систему.");return Read("SELECT Id,Number,SpotType,Status,Zone FROM ParkingSpots ORDER BY Number");}
    public static DataTable SpotStatus(int id){Role();return Read("SELECT Status FROM ParkingSpots WHERE Id=@id",("@id",id));}
    public static DataTable SpotActive(int id){Role();return Read("SELECT Id FROM ParkingSessions WHERE SpotId=@id AND Status=N'Активна'",("@id",id));}
    public static DataTable SpotEdit(int? id){Role(true);return Read("SELECT Number,SpotType,Zone FROM ParkingSpots WHERE Id=@id",("@id",id));}
    public static DataTable DirectoryClients(string term){Role();return Read("SELECT Id,FullName,Phone,Discount FROM Clients WHERE FullName LIKE @q OR Phone LIKE @q ORDER BY FullName",("@q",term));}
    public static DataTable DirectoryVehicles(string term){Role();return Read("SELECT v.Id,v.ClientId,v.PlateNumber,v.Brand,v.Model,c.FullName FROM Vehicles v JOIN Clients c ON c.Id=v.ClientId WHERE v.PlateNumber LIKE @q OR c.FullName LIKE @q OR v.Brand LIKE @q OR v.Model LIKE @q ORDER BY v.PlateNumber",("@q",term));}
    public static DataTable DirectoryTariffs(string term){Role();return Read("SELECT Id,Name,HourPrice,DayPrice,GraceMinutes FROM Tariffs WHERE Name LIKE @q ORDER BY Name",("@q",term));}
    public static DataTable PendingRequests(){Role();return Read("SELECT r.Id,r.PlateNumber,r.Phone,s.Number,r.PlannedMinutes FROM BookingRequests r JOIN ParkingSpots s ON r.SpotId=s.Id WHERE r.Status=N'Ожидает' ORDER BY r.RequestDate");}
    public static DataTable AdminSummary(){Role(true);return Read(@"SELECT
        (SELECT ISNULL(SUM(Amount),0) FROM Payments WHERE Status=N'Оплачено') Revenue,
        (SELECT COUNT(*) FROM ParkingSpots) Total,
        (SELECT COUNT(*) FROM ParkingSpots WHERE Status=N'Свободно') Free,
        (SELECT COUNT(*) FROM ParkingSpots WHERE Status=N'Занято') Occupied,
        (SELECT COUNT(*) FROM ParkingSpots WHERE Status=N'Зарезервировано') Reserved,
        (SELECT COUNT(*) FROM ParkingSessions WHERE Status=N'Активна') Active,
        (SELECT ISNULL(SUM(Amount),0) FROM Payments WHERE Status=N'Оплачено' AND PayDate>=CAST(GETDATE() AS date)) Today");}
    public static DataTable RecentPayments(){Role(true);return Read("SELECT TOP 50 p.PayDate,v.PlateNumber,p.Amount,p.PayMethod FROM Payments p JOIN ParkingSessions s ON s.Id=p.SessionId JOIN Vehicles v ON v.Id=s.VehicleId ORDER BY p.PayDate DESC");}
}
