using Microsoft.Data.SqlClient;
using System.Data;
using System.Security.Cryptography;
using System.Text;

namespace ParkingApp;

internal static partial class ParkingData
{
    public record Choice(int Id, string Label)
    {
        public override string ToString() => Label;
    }
    public record Charge(int SessionId, int SpotId, string Plate, DateTime In, DateTime Out, string Tariff, int Discount, decimal Amount);
    public static decimal CalculatePrice(TimeSpan duration, decimal hourly, decimal daily, int grace, int discount)
    {
        if (duration < TimeSpan.Zero || hourly < 0 || daily < 0 || grace < 0 || discount is < 0 or > 100)
            throw new ArgumentException("Некорректные параметры расчёта.");
        if (duration.TotalMinutes <= grace) return 0;
        var fullDays = (int)Math.Floor(duration.TotalDays);
        var remainingHours = (decimal)Math.Ceiling((duration - TimeSpan.FromDays(fullDays)).TotalHours);
        var price = fullDays * Math.Min(daily, 24 * hourly) + Math.Min(remainingHours * hourly, daily);
        return Math.Round(price * (100 - discount) / 100, 2, MidpointRounding.AwayFromZero);
    }
    internal static SqlConnection Open()
    {
        var connection = new SqlConnection(AppSession.ConnectionString);
        connection.Open();
        return connection;
    }
    internal static SqlCommand Command(SqlConnection c, SqlTransaction? t, string sql, params (string Key, object? Value)[] args)
    {
        var cmd = new SqlCommand(ParkingClock.Sql(sql), c, t);
        foreach (var (key, value) in args) cmd.Parameters.AddWithValue(key, value ?? DBNull.Value);
        return cmd;
    }
    public static DataTable Read(string sql, params (string, object?)[] args)
    {
        using var c = Open();
        using var cmd = Command(c, null, sql, args);
        using var r = cmd.ExecuteReader();
        var table = new DataTable(); table.Load(r); return table;
    }
    static void Role(bool adminOnly = false)
    {
        if (adminOnly ? AppSession.RoleId != 1 : AppSession.RoleId is not (1 or 2))
            throw new InvalidOperationException("Недостаточно прав для операции.");
        Require(SessionActive(),"Аккаунт заблокирован или сеанс завершён.");
    }
    static void Guest()
    {
        if (AppSession.RoleId != 3) throw new InvalidOperationException("Заявка доступна гостю.");
        Require(SessionActive(),"Аккаунт заблокирован или сеанс завершён.");
    }
    static T Tx<T>(Func<SqlConnection, SqlTransaction, T> action)
    {
        using var c = Open(); using var t = c.BeginTransaction(IsolationLevel.Serializable);
        var result = action(c, t); t.Commit(); return result;
    }
    static int Change(SqlConnection c, SqlTransaction t, string sql, params (string, object?)[] args)
    {
        using var cmd = Command(c, t, sql, args); return cmd.ExecuteNonQuery();
    }
    static object? Scalar(SqlConnection c, SqlTransaction t, string sql, params (string, object?)[] args)
    {
        using var cmd = Command(c, t, sql, args); return cmd.ExecuteScalar();
    }
    static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    public static string Plate(string input)
    {
        var plate = new string(input.Trim().ToUpperInvariant().Where(c => !char.IsWhiteSpace(c) && c != '-').ToArray());
        Require(plate.Length is >= 3 and <= 20 && plate.All(char.IsLetterOrDigit), "Введите корректный госномер (3–20 букв и цифр).");
        return plate;
    }
    static string Required(string input, int max, string name)
    {
        var s = input.Trim();
        Require(s.Length > 0 && s.Length <= max, $"Заполните поле «{name}» (не более {max} символов)."); return s;
    }
    static string Phone(string value, bool required = false)
    {
        string s = value.Trim(); if (!required && s.Length == 0) return s;
        Require(s.Length <= 20 && s.Count(char.IsDigit) is >= 7 and <= 15 && s.All(c => char.IsDigit(c) || "+-() ".Contains(c)), "Введите корректный телефон.");
        return s;
    }
    public static List<Choice> Choices(string sql, params (string, object?)[] args) =>
        Read(sql, args).Rows.Cast<DataRow>().Select(row => new Choice((int)row[0], Convert.ToString(row[1]) ?? "")).ToList();
    public static List<Choice> AvailableSpots() => Choices("SELECT Id, Number + N' · ' + Status FROM ParkingSpots WHERE Status IN (N'Свободно', N'Зарезервировано') ORDER BY Number");
    public static List<Choice> Tariffs() => Choices("SELECT Id, Name + N' · ' + CONVERT(nvarchar(30), HourPrice) + N' ₽/ч' FROM Tariffs ORDER BY Id");
    public static List<Choice> Clients() => Choices("SELECT Id, FullName FROM Clients ORDER BY FullName");
    public static List<Choice> Vehicles() => Choices("SELECT Id, PlateNumber FROM Vehicles ORDER BY PlateNumber");
    public static List<Choice> ActiveSessions() => Choices(@"SELECT s.Id, v.PlateNumber + N' · место ' + p.Number + N' · ' + CONVERT(nvarchar(16), s.TimeIn,120)
        FROM ParkingSessions s JOIN Vehicles v ON v.Id=s.VehicleId JOIN ParkingSpots p ON p.Id=s.SpotId WHERE s.Status=N'Активна' ORDER BY s.TimeIn");
    public static void Request(int spot, string plate, string phone,int plannedMinutes=120)
    {
        Guest(); plate = Plate(plate); phone = Phone(phone, true); ValidateDuration(plannedMinutes);
        Tx((c,t) => {
            Require((string?)Scalar(c,t,"SELECT Status FROM ParkingSpots WITH (UPDLOCK,HOLDLOCK) WHERE Id=@id",("@id",spot)) == "Свободно", "Место уже недоступно.");
            Require((int)Scalar(c,t,"SELECT COUNT(*) FROM BookingRequests WHERE Status=N'Ожидает' AND (SpotId=@id OR PlateNumber=@p)",("@id",spot),("@p",plate))! == 0, "Активная заявка уже существует.");
            Change(c,t,"INSERT INTO BookingRequests (SpotId,PlateNumber,Phone,Status,GuestUserId,PlannedMinutes,RequestDate) VALUES (@id,@p,@ph,N'Ожидает',@g,@m,GETDATE())",("@id",spot),("@p",plate),("@ph",phone),("@g",AppSession.UserId),("@m",plannedMinutes)); Audit(c,t,"Заявка на бронь",$"Место #{spot}; авто {plate}; {plannedMinutes} мин"); return 0;
        });
    }
    public static void ProcessRequest(int id, bool approve)
    {
        Role();
        Tx((c,t) => {
            var spot = Scalar(c,t,"SELECT SpotId FROM BookingRequests WITH (UPDLOCK,HOLDLOCK) WHERE Id=@id AND Status=N'Ожидает'",("@id",id));
            Require(spot is int, "Заявка уже обработана.");
            if (approve)
                Require(Change(c,t,"UPDATE ParkingSpots SET Status=N'Зарезервировано' WHERE Id=@s AND Status=N'Свободно'",("@s",spot)) == 1, "Место уже недоступно.");
            Change(c,t,"UPDATE BookingRequests SET Status=@s WHERE Id=@id",("@s",approve?"Одобрено":"Отклонено"),("@id",id)); Audit(c,t,approve?"Бронь одобрена":"Бронь отклонена",$"Заявка #{id}"); return 0;
        });
    }
    public static void CancelReservation(int spot)
    {
        Role(); Tx((c,t) => {
            Require(Change(c,t,"UPDATE ParkingSpots SET Status=N'Свободно' WHERE Id=@id AND Status=N'Зарезервировано'",("@id",spot)) == 1, "Место не зарезервировано.");
            Change(c,t,"UPDATE BookingRequests SET Status=N'Отменено' WHERE SpotId=@id AND Status=N'Одобрено'",("@id",spot)); Audit(c,t,"Бронь отменена",$"Место #{spot}"); return 0;
        });
    }
    public static void SaveClient(int? id, string name, string phone, int discount)
    {
        Role(); name=Required(name,150,"ФИО"); phone=Phone(phone);
        Require(discount is >=0 and <=100,"Скидка от 0 до 100%.");
        Tx((c,t) => { if(id.HasValue) {
            Require(Change(c,t,"UPDATE Clients SET FullName=@n,Phone=@p,Discount=@d WHERE Id=@id",("@n",name),("@p",phone),("@d",discount),("@id",id))==1,"Клиент не найден.");
        } else Change(c,t,"INSERT INTO Clients(FullName,Phone,Discount) VALUES(@n,@p,@d)",("@n",name),("@p",phone),("@d",discount)); Audit(c,t,id.HasValue?"Клиент изменён":"Клиент добавлен",id.HasValue?$"Клиент #{id}":"Новая запись"); return 0; });
    }
    public static void SaveVehicle(int? id,int client,string plate,string brand,string model)
    {
        Role(); plate=Plate(plate); Require(brand.Length<=50 && model.Length<=50,"Марка и модель — до 50 символов.");
        Tx((c,t) => {
            Require((int)Scalar(c,t,"SELECT COUNT(*) FROM Vehicles WITH (UPDLOCK,HOLDLOCK) WHERE PlateNumber=@p AND (@id IS NULL OR Id<>@id)",("@p",plate),("@id",id))! == 0,"Этот госномер уже зарегистрирован.");
            // Use separate SQL for inserts to avoid passing a NULL client identifier.
            if(id.HasValue) Require(Change(c,t,"UPDATE Vehicles SET ClientId=@c,PlateNumber=@p,Brand=@b,Model=@m WHERE Id=@id",("@c",client),("@p",plate),("@b",brand.Trim()),("@m",model.Trim()),("@id",id))==1,"Автомобиль не найден.");
            else Change(c,t,"INSERT INTO Vehicles(ClientId,PlateNumber,Brand,Model) VALUES(@c,@p,@b,@m)",("@c",client),("@p",plate),("@b",brand.Trim()),("@m",model.Trim())); Audit(c,t,id.HasValue?"Автомобиль изменён":"Автомобиль добавлен",plate); return 0;
        });
    }
    public static void SaveSpot(int? id,string number,string type,string zone)
    {
        Role(true); number=Required(number,10,"Номер"); type=Required(type,50,"Тип"); Require(zone.Length<=50,"Зона — до 50 символов.");
        Tx((c,t) => {
            Require((int)Scalar(c,t,"SELECT COUNT(*) FROM ParkingSpots WITH (UPDLOCK,HOLDLOCK) WHERE Number=@n AND (@id IS NULL OR Id<>@id)",("@n",number),("@id",id))! == 0,"Место с таким номером уже есть.");
            if(id.HasValue) Require(Change(c,t,"UPDATE ParkingSpots SET Number=@n,SpotType=@t,Zone=@z WHERE Id=@id",("@n",number),("@t",type),("@z",zone),("@id",id))==1,"Место не найдено.");
            else Change(c,t,"INSERT INTO ParkingSpots(Number,SpotType,Status,Zone) VALUES(@n,@t,N'Свободно',@z)",("@n",number),("@t",type),("@z",zone)); Audit(c,t,id.HasValue?"Место изменено":"Место добавлено",number); return 0;
        });
    }
    public static void DeleteSpot(int id)
    {
        Role(true); Tx((c,t) => {Require(Change(c,t,"DELETE FROM ParkingSpots WHERE Id=@id AND Status=N'Свободно'",("@id",id))==1,"Удалять можно только свободные места без истории.");Audit(c,t,"Место удалено",$"Место #{id}");return 0;});
    }
    public static void SaveTariff(int? id,string name,decimal hour,decimal day,int grace)
    {
        Role(true); name=Required(name,100,"Название"); Require(hour>=0 && day>=0 && hour<=99999999 && day<=99999999 && grace>=0,"Некорректный тариф.");
        Tx((c,t) => {
            if(id.HasValue) {
                Require((int)Scalar(c,t,"SELECT COUNT(*) FROM ParkingSessions WHERE TariffId=@id AND Status=N'Активна'",("@id",id))! == 0,"Нельзя менять тариф активной сессии.");
                Require(Change(c,t,"UPDATE Tariffs SET Name=@n,HourPrice=@h,DayPrice=@d,GraceMinutes=@g WHERE Id=@id",("@n",name),("@h",hour),("@d",day),("@g",grace),("@id",id))==1,"Тариф не найден.");
            }else Change(c,t,"INSERT INTO Tariffs(Name,HourPrice,DayPrice,GraceMinutes) VALUES(@n,@h,@d,@g)",("@n",name),("@h",hour),("@d",day),("@g",grace)); Audit(c,t,id.HasValue?"Тариф изменён":"Тариф добавлен",name); return 0;
        });
    }
    public static void Start(int vehicle,int spot,int tariff,int plannedMinutes=0)
    {
        Role(); if(plannedMinutes!=0)ValidateDuration(plannedMinutes); Tx((c,t) => {
            var plate = Scalar(c,t,"SELECT PlateNumber FROM Vehicles WHERE Id=@v",("@v",vehicle)) as string;
            Require(plate != null,"Автомобиль не найден.");
            Require((int)Scalar(c,t,"SELECT COUNT(*) FROM ParkingSessions WITH (UPDLOCK,HOLDLOCK) WHERE Status=N'Активна' AND (VehicleId=@v OR SpotId=@s)",("@v",vehicle),("@s",spot))! == 0,"Автомобиль или место уже участвует в активной сессии.");
            var status=Scalar(c,t,"SELECT Status FROM ParkingSpots WITH (UPDLOCK,HOLDLOCK) WHERE Id=@s",("@s",spot)) as string;
            Require(status=="Свободно" || (status=="Зарезервировано" &&
                (int)Scalar(c,t,"SELECT COUNT(*) FROM BookingRequests WHERE SpotId=@s AND PlateNumber=@p AND Status=N'Одобрено'",("@s",spot),("@p",plate))!>0),"Место занято или забронировано для другого автомобиля.");
            var request=Scalar(c,t,"SELECT TOP 1 Id FROM BookingRequests WHERE SpotId=@s AND PlateNumber=@p AND Status IN(N'Одобрено',N'Ожидает') ORDER BY CASE WHEN Status=N'Одобрено' THEN 0 ELSE 1 END,Id DESC",("@s",spot),("@p",plate));
            int? guest=null; int duration=plannedMinutes==0?120:plannedMinutes;
            if(request is int requestId){guest=Scalar(c,t,"SELECT GuestUserId FROM BookingRequests WHERE Id=@id",("@id",requestId)) as int?;if(plannedMinutes==0)duration=(int)Scalar(c,t,"SELECT PlannedMinutes FROM BookingRequests WHERE Id=@id",("@id",requestId))!;}
            Change(c,t,"INSERT INTO ParkingSessions(SpotId,VehicleId,TariffId,UserId,TimeIn,TotalSum,Status,GuestUserId,ExpectedEnd) VALUES(@s,@v,@t,@u,GETDATE(),0,N'Активна',@g,DATEADD(minute,@m,GETDATE()))",("@s",spot),("@v",vehicle),("@t",tariff),("@u",AppSession.UserId),("@g",guest),("@m",duration));
            Change(c,t,"UPDATE ParkingSpots SET Status=N'Занято' WHERE Id=@s",("@s",spot));
            Change(c,t,"UPDATE BookingRequests SET Status=N'Выполнено' WHERE SpotId=@s AND PlateNumber=@p AND Status IN(N'Одобрено',N'Ожидает')",("@s",spot),("@p",plate));
            Change(c,t,"UPDATE BookingRequests SET Status=N'Отклонено' WHERE SpotId=@s AND Status=N'Ожидает'",("@s",spot)); Audit(c,t,"Заезд оформлен",$"Авто {plate}; место #{spot}"); return 0;
        });
    }
    static Charge Quote(SqlConnection c, SqlTransaction? t,int session,DateTime now)
    {
        using var cmd=Command(c,t,@"SELECT s.SpotId,v.PlateNumber,s.TimeIn,t.Name,t.HourPrice,t.DayPrice,t.GraceMinutes,cl.Discount
        FROM ParkingSessions s JOIN Vehicles v ON v.Id=s.VehicleId JOIN Clients cl ON cl.Id=v.ClientId JOIN Tariffs t ON t.Id=s.TariffId
        WHERE s.Id=@id AND s.Status=N'Активна'",("@id",session));
        using var r=cmd.ExecuteReader(); Require(r.Read(),"Сессия уже закрыта или не найдена.");
        var start=r.GetDateTime(2); var discount=r.GetInt32(7);
        return new Charge(session,r.GetInt32(0),r.GetString(1),start,now,r.GetString(3),discount,CalculatePrice(now-start,r.GetDecimal(4),r.GetDecimal(5),r.GetInt32(6),discount));
    }
    public static Charge Quote(int id) { Role();using var c=Open();return Quote(c,null,id,ParkingClock.Now); }
    public static void Complete(Charge quote,string method)
    {
        Role(); Require(method is "Наличные" or "Карта","Выберите способ оплаты.");
        Tx((c,t) => {
            var updated=Quote(c,t,quote.SessionId,quote.Out);
            Require(updated.Amount==quote.Amount && updated.In==quote.In,"Данные изменились, повторите расчёт.");
            Require(Change(c,t,"UPDATE ParkingSessions SET TimeOut=@out,TotalSum=@sum,Status=N'Закрыта' WHERE Id=@id AND Status=N'Активна'",("@out",quote.Out),("@sum",quote.Amount),("@id",quote.SessionId))==1,"Сессия уже закрыта.");
            Change(c,t,"INSERT INTO Payments(SessionId,PayDate,Amount,PayMethod,Status) VALUES(@id,@date,@sum,@method,N'Оплачено')",("@id",quote.SessionId),("@date",quote.Out),("@sum",quote.Amount),("@method",method));
            Change(c,t,"UPDATE ParkingSpots SET Status=N'Свободно' WHERE Id=@s AND Status=N'Занято'",("@s",quote.SpotId)); Audit(c,t,"Выезд и оплата",$"Сессия #{quote.SessionId}; авто {quote.Plate}; {quote.Amount:N2} ₽; {method}"); return 0;
        });
    }
    static void ValidatePassword(string password) => Require(password.Length is >= 8 and <= 128, "Пароль должен содержать от 8 до 128 символов.");
    static string NewRecoveryCode()
    {
        var hex=Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        return string.Join("-",Enumerable.Range(0,4).Select(i=>hex.Substring(i*8,8)));
    }
    static string NormalizeRecovery(string code) => new string(code.Where(c=>!char.IsWhiteSpace(c)&&c!='-').ToArray()).ToUpperInvariant();
    static string RecoveryHash(string code) => Hash(NormalizeRecovery(code));
    static string CreateAccount(string fullName, string login, string password, int role,string email="")
    {
        fullName = Required(fullName, 150, "ФИО");
        login = Required(login, 50, "Логин");
        ValidatePassword(password);var address=NormalizeEmail(email,true);
        var recovery=NewRecoveryCode();
        try { Tx((c,t)=>{Change(c,t,"INSERT INTO Users(Login,PasswordHash,FullName,RoleId,RecoveryHash,Email) VALUES(@l,@p,@n,@r,@h,@e)", ("@l",login),("@p",Hash(password)),("@n",fullName),("@r",role),("@h",RecoveryHash(recovery)),("@e",address));Audit(c,t,role==2?"Оператор создан":"Гость зарегистрирован",login);return 0;}); }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        { throw new InvalidOperationException("Этот логин уже занят.", ex); }
        return recovery;
    }
    public static string RegisterGuest(string fullName,string login,string password,string email="") => CreateAccount(fullName,login,password,3,email);
    public static string CreateOperator(string fullName,string login,string password,string email="")
    {
        Role(true); return CreateAccount(fullName,login,password,2,email);
    }
    public static List<Choice> Operators()
    {
        Role(true); return Choices("SELECT Id, FullName + N' · ' + Login FROM Users WHERE RoleId=2 ORDER BY FullName,Login");
    }
    public static string ResetOperatorPassword(int id,string password)
    {
        Role(true); ValidatePassword(password); var recovery=NewRecoveryCode();
        Tx((c,t)=>{Require(Change(c,t,"UPDATE Users SET PasswordHash=@p,RecoveryHash=@r WHERE Id=@id AND RoleId=2",("@p",Hash(password)),("@r",RecoveryHash(recovery)),("@id",id))==1,"Оператор не найден."); InvalidateEmailCodes(c,t,id);Audit(c,t,"Пароль оператора сброшен",$"Аккаунт #{id}"); return 0;});
        return recovery;
    }
    public static string ResetPassword(string login,string code,string password)
    {
        ValidatePassword(password); login=login.Trim(); code=NormalizeRecovery(code);
        const string invalid="Неверный логин или код восстановления. При утрате кода оператор может обратиться к администратору.";
        Require(login.Length is >=1 and <=50 && code.Length==32 && code.All(Uri.IsHexDigit),invalid);
        return Tx((c,t)=>{
            var stored=Scalar(c,t,"SELECT RecoveryHash FROM Users WITH (UPDLOCK,HOLDLOCK) WHERE Login=@l AND IsBlocked=0",("@l",login)) as string;
            Require(stored!=null && Verify(code,stored),invalid);
            var next=NewRecoveryCode();
            Require(Change(c,t,"UPDATE Users SET PasswordHash=@p,RecoveryHash=@r WHERE Login=@l AND IsBlocked=0",("@p",Hash(password)),("@r",RecoveryHash(next)),("@l",login))==1,invalid);
            Change(c,t,"UPDATE EmailCodes SET UsedAt=SYSDATETIME() WHERE UsedAt IS NULL AND UserId IN(SELECT Id FROM Users WHERE Login=@l)",("@l",login));
            Audit(c,t,"Восстановление пароля",login);
            return next;
        });
    }
    public static string? IssueRecoveryCode(string currentPassword,bool onlyIfMissing=false)
    {
        Require(AppSession.UserId>0,"Войдите в аккаунт.");
        return Tx<string?>((c,t)=>{
            string passwordHash; bool hasRecovery;
            using(var cmd=Command(c,t,"SELECT PasswordHash,RecoveryHash FROM Users WITH (UPDLOCK,HOLDLOCK) WHERE Id=@id AND IsBlocked=0",("@id",AppSession.UserId)))
            using(var r=cmd.ExecuteReader())
            {
                Require(r.Read(),"Аккаунт не найден."); passwordHash=r.GetString(0); hasRecovery=!r.IsDBNull(1);
            }
            Require(Verify(currentPassword,passwordHash),"Неверный текущий пароль.");
            if(onlyIfMissing && hasRecovery) return null;
            var recovery=NewRecoveryCode();
            Change(c,t,"UPDATE Users SET RecoveryHash=@r WHERE Id=@id",("@r",RecoveryHash(recovery)),("@id",AppSession.UserId));
            Audit(c,t,"Код восстановления выдан","Секретный код не записан в журнал");
            return recovery;
        });
    }
    public static string Hash(string password)
    {
        byte[] salt=RandomNumberGenerator.GetBytes(16);
        return "pbkdf2$"+Convert.ToBase64String(salt)+"$"+Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(password,salt,120000,HashAlgorithmName.SHA256,32));
    }
    public static bool Verify(string password,string stored)
    {
        if(!stored.StartsWith("pbkdf2$")) return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(password),Encoding.UTF8.GetBytes(stored));
        try { var parts=stored.Split('$'); return CryptographicOperations.FixedTimeEquals(Convert.FromBase64String(parts[2]),Rfc2898DeriveBytes.Pbkdf2(password,Convert.FromBase64String(parts[1]),120000,HashAlgorithmName.SHA256,32)); } catch { return false; }
    }
}
