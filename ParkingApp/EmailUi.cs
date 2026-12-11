using System.Windows;
using System.Windows.Controls;

namespace ParkingApp;

internal static class EmailUi
{
    static TextBlock Caption(string text)=>new(){Text=text,Style=(Style)Application.Current.FindResource("Caption"),TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,8)};
    public static void ShowGmailConfig()=>Ui.Form("Настройка Gmail",(p,w)=>{
        if(CloudApi.Enabled){p.Children.Add(Caption(CloudApi.Call<bool>("GmailStatus",new{})?"Gmail настроен на сервере.":"Gmail ещё не настроен на сервере."));p.Children.Add(Caption("Общий отправитель настраивается только в защищённой конфигурации сервера."));p.Children.Add(Ui.Button("Закрыть",()=>w.Close(),"Secondary"));return;}
        p.Children.Add(Caption("Для отправки Google требует двухэтапную аутентификацию и отдельный пароль приложения. Обычный пароль почты не используется. Настройки шифруются Windows и остаются на этом компьютере."));
        var sender=Ui.Field(p,"Адрес отправителя Gmail",GmailMailer.SenderForAdmin());var secret=Ui.PasswordField(p,"Пароль приложения Google (16 символов)");
        var status=Caption(GmailMailer.IsConfigured?"Отправитель настроен.":"Отправитель ещё не настроен.");p.Children.Add(status);
        p.Children.Add(Ui.Button("Сохранить настройки",()=>{GmailMailer.Save(sender.Text,secret.Password);secret.Clear();status.Text="Настройки сохранены.";Ui.Notify("Настройки Gmail сохранены на этом компьютере.");}));
        p.Children.Add(Ui.AsyncButton("Отправить тест на адрес отправителя",async()=>{await GmailMailer.TestSender();status.Text="Gmail принял тестовое письмо.";Ui.Notify("Тестовое письмо отправлено на адрес отправителя.");},"Secondary"));
        p.Children.Add(Ui.Button("Закрыть",()=>w.Close(),"Secondary"));
    });
    public static void ShowBind()=>Ui.Form("Подтверждение почты",(p,w)=>{
        var profile=ParkingClient.CurrentEmail();var status=Caption(profile.Verified?"Текущая почта подтверждена.":"Почта пока не подтверждена.");p.Children.Add(status);
        p.Children.Add(Caption("Подтверждённый адрес позволит восстановить пароль по электронной почте. Для изменения адреса потребуется текущий пароль и код из письма."));
        var email=Ui.Field(p,"Электронная почта",profile.Address);var password=Ui.PasswordField(p,"Текущий пароль");
        p.Children.Add(Ui.AsyncButton("Отправить код подтверждения",async()=>{if(CloudApi.Enabled)await CloudApi.CallAsync<bool>("BeginEmailVerification",new{password=password.Password,input=email.Text});else{GmailMailer.EnsureConfigured();var challenge=ParkingData.BeginEmailVerification(password.Password,email.Text);await GmailMailer.SendChallenge(challenge,false);}status.Text="Код отправлен. Введите восемь цифр из письма.";}));
        var code=Ui.Field(p,"Код из письма (8 цифр)");code.MaxLength=8;
        p.Children.Add(Ui.Button("Подтвердить почту",()=>{ParkingClient.ConfirmEmail(password.Password,email.Text,code.Text);password.Clear();w.Close();Ui.Notify("Почта подтверждена. Теперь её можно использовать для восстановления пароля.");}));
        p.Children.Add(Ui.Button("Закрыть",()=>w.Close(),"Secondary"));
    });
    public static void ShowReset(string initialLogin,Action<string> onSuccess)=>Ui.Form("Восстановление по почте",(p,w)=>{
        p.Children.Add(Caption("Введите логин и ранее подтверждённую почту. Одноразовый код действует 10 минут."));
        var login=Ui.Field(p,"Логин",initialLogin);var email=Ui.Field(p,"Подтверждённая почта");var status=Caption("");p.Children.Add(status);
        p.Children.Add(Ui.AsyncButton("Получить код на почту",async()=>{if(CloudApi.Enabled)await CloudApi.CallAsync<bool>("BeginEmailReset",new{login=login.Text,input=email.Text});else{GmailMailer.EnsureConfigured();var challenge=ParkingData.BeginEmailReset(login.Text,email.Text);
            if(challenge!=null){try{await GmailMailer.SendChallenge(challenge,true);}catch(InvalidOperationException){/* Do not disclose whether the account exists through delivery errors. */}}}
            status.Text="Если данные совпадают и почтовый сервис доступен, письмо поступит на указанный адрес. Проверьте также папку «Спам». Повторный запрос — через минуту.";}));
        var code=Ui.Field(p,"Код из письма (8 цифр)");code.MaxLength=8;var pass=Ui.PasswordField(p,"Новый пароль (от 8 символов)");var repeat=Ui.PasswordField(p,"Повторите пароль");
        p.Children.Add(Ui.Button("Сменить пароль",()=>{if(pass.Password!=repeat.Password)throw new ArgumentException("Пароли не совпадают.");var recovery=ParkingClient.ResetPasswordByEmail(login.Text,email.Text,code.Text,pass.Password);w.Close();onSuccess(login.Text.Trim());Ui.RecoveryCode(recovery,"Пароль изменён. Сохраните новый запасной код восстановления.");}));
        p.Children.Add(Ui.Button("Отмена",()=>w.Close(),"Secondary"));
    });
}
