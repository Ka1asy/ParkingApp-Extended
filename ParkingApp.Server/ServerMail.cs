using System.Net;
using System.Net.Mail;
using ParkingApp;
internal sealed class ServerMail(IConfiguration config)
{
    public bool Configured=>!string.IsNullOrWhiteSpace(config["PARKINGAPP_GMAIL_SENDER"])&&!string.IsNullOrWhiteSpace(config["PARKINGAPP_GMAIL_APP_PASSWORD"]);
    public async Task Send(ParkingData.EmailChallenge challenge,bool reset)
    {
        if(!Configured)throw new InvalidOperationException("Отправка Gmail на сервере ещё не настроена.");
        try {
            var sender=config["PARKINGAPP_GMAIL_SENDER"]!;var secret=config["PARKINGAPP_GMAIL_APP_PASSWORD"]!.Replace(" ","");
            using var message=new MailMessage(sender,challenge.Address){Subject=reset?"ParkingApp — восстановление пароля":"ParkingApp — подтверждение почты",Body=$"Ваш одноразовый код: {challenge.Code}\nКод действует 10 минут. Не сообщайте его другим людям."};
            using var smtp=new SmtpClient("smtp.gmail.com",587){EnableSsl=true,UseDefaultCredentials=false,Credentials=new NetworkCredential(sender,secret),DeliveryMethod=SmtpDeliveryMethod.Network};
            using var deadline=new CancellationTokenSource(TimeSpan.FromSeconds(30));await smtp.SendMailAsync(message,deadline.Token);
        } catch {ParkingData.EmailDeliveryFailed(challenge.Id);throw new InvalidOperationException("Не удалось отправить письмо. Повторите попытку позже.");}
    }
}
