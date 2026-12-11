using Microsoft.Data.SqlClient;
using System.Data;
using System.Globalization;
using System.Net.Mail;
using System.Security.Cryptography;

namespace ParkingApp;

internal static partial class ParkingData
{
    public record EmailChallenge(long Id,string Address,string Code);
    public record EmailProfile(string Address,bool Verified);
    internal static string? NormalizeEmail(string input,bool optional=false)
    {
        var value=input.Trim();if(optional&&value.Length==0)return null;
        Require(value.Length is >0 and <=254&&MailAddress.TryCreate(value,out var address)&&string.Equals(value,address.Address,StringComparison.OrdinalIgnoreCase),"Введите корректный адрес электронной почты.");
        return value.ToLowerInvariant();
    }
    public static EmailProfile CurrentEmail()
    {
        Require(SessionActive(),"Войдите в аккаунт.");var r=Read("SELECT Email,EmailVerified FROM Users WHERE Id=@id",("@id",AppSession.UserId)).Rows[0];return new(r.IsNull(0)?"":(string)r[0],(bool)r[1]);
    }
    static bool PasswordMatches(SqlConnection c,SqlTransaction t,int id,string password)
    {
        var hash=Scalar(c,t,"SELECT PasswordHash FROM Users WITH(UPDLOCK,HOLDLOCK) WHERE Id=@id AND IsBlocked=0",("@id",id)) as string;
        return hash!=null&&Verify(password,hash);
    }
    static void InvalidateEmailCodes(SqlConnection c,SqlTransaction t,int user)=>Change(c,t,"UPDATE EmailCodes SET UsedAt=SYSDATETIME() WHERE UserId=@u AND UsedAt IS NULL",("@u",user));
    static EmailChallenge? IssueEmailCode(SqlConnection c,SqlTransaction t,int user,string purpose,string address)
    {
        var recent=(int)Scalar(c,t,"SELECT COUNT(*) FROM EmailCodes WHERE UserId=@u AND Purpose=@p AND RequestedAt>=DATEADD(second,-60,SYSDATETIME())",("@u",user),("@p",purpose))!;
        var hourly=(int)Scalar(c,t,"SELECT COUNT(*) FROM EmailCodes WHERE UserId=@u AND Purpose=@p AND RequestedAt>=DATEADD(hour,-1,SYSDATETIME())",("@u",user),("@p",purpose))!;
        if(recent>0||hourly>=5)return null;
        Change(c,t,"UPDATE EmailCodes SET UsedAt=SYSDATETIME() WHERE UserId=@u AND Purpose=@p AND UsedAt IS NULL",("@u",user),("@p",purpose));
        var code=RandomNumberGenerator.GetInt32(0,100_000_000).ToString("D8",CultureInfo.InvariantCulture);
        var id=(long)Scalar(c,t,"INSERT EmailCodes(UserId,Purpose,Email,CodeHash,ExpiresAt,RequestedAt) OUTPUT INSERTED.Id VALUES(@u,@p,@e,@h,DATEADD(minute,10,SYSDATETIME()),SYSDATETIME())",("@u",user),("@p",purpose),("@e",address),("@h",Hash(code)))!;
        return new(id,address,code);
    }
    public static EmailChallenge BeginEmailVerification(string password,string input)
    {
        Require(SessionActive(),"Войдите в аккаунт.");var address=NormalizeEmail(input)!;int user=AppSession.UserId;
        var challenge=Tx((c,t)=>{Require(PasswordMatches(c,t,user,password),"Неверный текущий пароль.");return IssueEmailCode(c,t,user,"verify",address);});
        return challenge??throw new InvalidOperationException("Код уже запрашивался. Подождите минуту; максимум пять запросов за час.");
    }
    public static EmailChallenge? BeginEmailReset(string login,string input)
    {
        var address=NormalizeEmail(input)!;login=login.Trim();if(login.Length is <1 or >50)return null;
        return Tx<EmailChallenge?>((c,t)=>{
            var user=Scalar(c,t,"SELECT Id FROM Users WITH(UPDLOCK,HOLDLOCK) WHERE Login=@l AND Email=@e AND EmailVerified=1 AND IsBlocked=0",("@l",login),("@e",address));
            return user is int id?IssueEmailCode(c,t,id,"reset",address):null;
        });
    }
    // Invalidate an undelivered code; keep the request row for rate limiting.
    public static void EmailDeliveryFailed(long id)=>Tx((c,t)=>{Change(c,t,"UPDATE EmailCodes SET UsedAt=SYSDATETIME() WHERE Id=@id AND UsedAt IS NULL",("@id",id));return 0;});
    static bool ConsumeEmailCode(SqlConnection c,SqlTransaction t,int user,string purpose,string address,string code)
    {
        long id;string hash;
        using(var cmd=Command(c,t,@"SELECT TOP(1) Id,CodeHash FROM EmailCodes WITH(UPDLOCK,HOLDLOCK) WHERE UserId=@u AND Purpose=@p AND Email=@e AND UsedAt IS NULL AND ExpiresAt>SYSDATETIME() AND AttemptsRemaining>0 ORDER BY Id DESC",("@u",user),("@p",purpose),("@e",address)))
        using(var r=cmd.ExecuteReader()){if(!r.Read())return false;id=r.GetInt64(0);hash=r.GetString(1);}
        code=code.Trim();if(code.Length!=8||!code.All(c=>c>='0'&&c<='9')||!Verify(code,hash)){
            Change(c,t,"UPDATE EmailCodes SET AttemptsRemaining=AttemptsRemaining-1 WHERE Id=@id",("@id",id));return false;
        }
        return Change(c,t,"UPDATE EmailCodes SET UsedAt=SYSDATETIME() WHERE Id=@id AND UsedAt IS NULL",("@id",id))==1;
    }
    public static void ConfirmEmail(string password,string input,string code)
    {
        Require(SessionActive(),"Войдите в аккаунт.");var address=NormalizeEmail(input)!;int user=AppSession.UserId;
        bool ok=Tx((c,t)=>{
            Require(PasswordMatches(c,t,user,password),"Неверный текущий пароль.");if(!ConsumeEmailCode(c,t,user,"verify",address,code))return false;
            Change(c,t,"UPDATE Users SET Email=@e,EmailVerified=1 WHERE Id=@id",("@e",address),("@id",user));InvalidateEmailCodes(c,t,user);Audit(c,t,"Почта подтверждена","Адрес не записан в журнал");return true;
        });Require(ok,"Код неверен, просрочен или уже использован.");
    }
    public static string ResetPasswordByEmail(string login,string input,string code,string password)
    {
        ValidatePassword(password);var address=NormalizeEmail(input)!;login=login.Trim();
        const string invalid="Логин, почта или код неверны, код просрочен или уже использован.";
        var next=Tx<string?>((c,t)=>{
            var user=Scalar(c,t,"SELECT Id FROM Users WITH(UPDLOCK,HOLDLOCK) WHERE Login=@l AND Email=@e AND EmailVerified=1 AND IsBlocked=0",("@l",login),("@e",address));
            if(user is not int id||!ConsumeEmailCode(c,t,id,"reset",address,code))return null;
            var recovery=NewRecoveryCode();Change(c,t,"UPDATE Users SET PasswordHash=@p,RecoveryHash=@r WHERE Id=@id",("@p",Hash(password)),("@r",RecoveryHash(recovery)),("@id",id));InvalidateEmailCodes(c,t,id);Audit(c,t,"Восстановление пароля по почте",login);return recovery;
        });return next??throw new InvalidOperationException(invalid);
    }
}
