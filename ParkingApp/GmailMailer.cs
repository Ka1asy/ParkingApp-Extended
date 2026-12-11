using System.IO;
using System.Net;
using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ParkingApp;

internal static class GmailMailer
{
    internal record Settings(string Sender,string AppPassword);
    static string ConfigPath=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ParkingApp","gmail.dpapi");
    internal static byte[] Protect(Settings value)
    {
        var raw=JsonSerializer.SerializeToUtf8Bytes(value);try{return ProtectedData.Protect(raw,null,DataProtectionScope.CurrentUser);}finally{CryptographicOperations.ZeroMemory(raw);}
    }
    internal static Settings Unprotect(byte[] bytes)
    {
        var raw=ProtectedData.Unprotect(bytes,null,DataProtectionScope.CurrentUser);
        try{return JsonSerializer.Deserialize<Settings>(raw)??throw new InvalidOperationException("Почта не настроена.");}finally{CryptographicOperations.ZeroMemory(raw);}
    }
    static Settings? Load()
    {
        try{return File.Exists(ConfigPath)?Unprotect(File.ReadAllBytes(ConfigPath)):null;}
        catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or CryptographicException or JsonException){return null;}
    }
    public static bool IsConfigured=>Load()!=null;
    public static string SenderForAdmin(){RequireAdmin();return Load()?.Sender??"";}
    static void RequireAdmin(){if(AppSession.RoleId!=1||!ParkingData.SessionActive())throw new InvalidOperationException("Требуется администратор.");}
    public static void Save(string email,string appPassword)
    {
        RequireAdmin();var address=ParkingData.NormalizeEmail(email)!;var secret=new string(appPassword.Where(c=>!char.IsWhiteSpace(c)).ToArray());
        if(secret.Length!=16||!secret.All(char.IsAsciiLetterOrDigit))throw new ArgumentException("Введите 16-символьный пароль приложения Google, не обычный пароль Gmail.");
        var path=ConfigPath;Directory.CreateDirectory(Path.GetDirectoryName(path)!);File.WriteAllBytes(path,Protect(new(address,secret)));
    }
    public static void EnsureConfigured(){if(!IsConfigured)throw new InvalidOperationException("Отправитель Gmail ещё не настроен администратором. Используйте секретный код восстановления или обратитесь к администратору.");}
    static async Task Send(string recipient,string subject,string body)
    {
        var cfg=Load()??throw new InvalidOperationException("Отправитель Gmail не настроен.");
        using var message=new MailMessage(new MailAddress(cfg.Sender,"ParkingApp"),new MailAddress(recipient)){Subject=subject,Body=body,SubjectEncoding=Encoding.UTF8,BodyEncoding=Encoding.UTF8};
        using var smtp=new SmtpClient("smtp.gmail.com",587){EnableSsl=true,UseDefaultCredentials=false,Credentials=new NetworkCredential(cfg.Sender,cfg.AppPassword),DeliveryMethod=SmtpDeliveryMethod.Network};
        using var cancel=new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try{await smtp.SendMailAsync(message,cancel.Token);}
        catch(Exception ex) when(ex is SmtpException or OperationCanceledException or IOException){throw new InvalidOperationException("Gmail не смог отправить письмо. Проверьте интернет, адрес отправителя и пароль приложения Google.");}
    }
    public static async Task SendChallenge(ParkingData.EmailChallenge challenge,bool reset)
    {
        try{await Send(challenge.Address,reset?"ParkingApp — восстановление пароля":"ParkingApp — подтверждение почты",$"Ваш одноразовый код: {challenge.Code}\n\nКод действует 10 минут, не передавайте его другим людям. Если вы не запрашивали код, проигнорируйте письмо.");}
        catch{ParkingData.EmailDeliveryFailed(challenge.Id);throw;}
    }
    public static async Task TestSender(){RequireAdmin();var cfg=Load()??throw new InvalidOperationException("Сохраните настройки Gmail.");await Send(cfg.Sender,"ParkingApp — проверка Gmail","Настройка отправки писем ParkingApp работает. Это тестовое сообщение, код восстановления не запрашивался.");}
}
