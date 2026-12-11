namespace ParkingApp;
internal static partial class ParkingData
{
    public static WireLogin Authenticate(string login,string password)
    {
        login=login.Trim();if(login.Length is <1 or >128||password.Length is <1 or >128)throw new ArgumentException("Введите логин и пароль.");
        var rows=Read("SELECT Id,FullName,RoleId,PasswordHash,IsBlocked FROM Users WHERE Login=@l",("@l",login));
        if(rows.Rows.Count!=1||!Verify(password,(string)rows.Rows[0]["PasswordHash"]))throw new InvalidOperationException("Неверный логин или пароль.");
        var row=rows.Rows[0];if((bool)row["IsBlocked"])throw new InvalidOperationException("Аккаунт заблокирован. Обратитесь к администратору.");
        var id=(int)row["Id"];var name=(string)row["FullName"];var role=(int)row["RoleId"];
        if(role is not (1 or 2 or 3))throw new InvalidOperationException("Некорректная роль.");
        AppSession.UserId=id;AppSession.UserName=name;AppSession.RoleId=role;
        var stored=(string)row["PasswordHash"];
        if(!stored.StartsWith("pbkdf2$")){using var c=Open();using var cmd=Command(c,null,"UPDATE Users SET PasswordHash=@h WHERE Id=@id AND PasswordHash=@old",("@h",Hash(password)),("@id",id),("@old",stored));cmd.ExecuteNonQuery();}
        var recovery=IssueRecoveryCode(password,true);RecordLogin();return new(id,name,role,recovery,null);
    }
    public static void CloudComplete(Charge quote,string method)
    {
        Role();var now=ParkingClock.Now;
        Require(quote.Out<=now.AddSeconds(3)&&quote.Out>=now.AddMinutes(-2),"Срок расчёта истёк. Повторите расчёт.");
        using var c=Open();var verified=Quote(c,null,quote.SessionId,quote.Out);
        Require(verified.Amount==quote.Amount&&verified.In==quote.In,"Данные изменились, повторите расчёт.");Complete(verified,method);
    }
}
