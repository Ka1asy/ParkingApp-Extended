using System.Windows;
using System.Windows.Controls;
using System.IO;
namespace ParkingApp;
public partial class LoginWindow : Window
{
    public LoginWindow()
    {
        InitializeComponent();
        if(CloudApi.Enabled) { Title="ParkingApp 6.0 | Cloud"; TxtMode.Text="ParkingApp 6.0  •  Облачный режим"; return; }
        TxtMode.Text="ParkingApp 6.0  •  Локальный режим";
        if(!CloudApi.Enabled&&AppSession.CanSwitchDatabase&&ParkingData.CurrentDatabase!="ParkingDB")BtnPrimaryDb.Visibility=Visibility.Visible;
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ParkingApp", "demo-accounts.txt");
        try
        {
            if (File.Exists(path))
            {
                DemoCredentials.Text = File.ReadAllText(path);
                DemoCard.Visibility = Visibility.Visible;
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
    private void BtnPrimaryDb_Click(object sender,RoutedEventArgs e)=>Ui.Run(()=>{
        AppSession.SwitchDatabase("ParkingDB");BtnPrimaryDb.Visibility=Visibility.Collapsed;TxtLogin.Clear();TxtPassword.Clear();Ui.Notify("Основная база подключена.");
    });
    private void BtnTheme_Click(object sender,RoutedEventArgs e)=>Theme.Toggle();
    private void BtnRegister_Click(object sender, RoutedEventArgs e)
    {
        Ui.Form("Регистрация гостя", (p,w) =>
        {
            p.Children.Add(new TextBlock { Style=(Style)Application.Current.FindResource("BodyText"), Text = "Создайте аккаунт гостя для просмотра мест и бронирования.", TextWrapping = TextWrapping.Wrap });
            var name = Ui.Field(p,"ФИО");
            var login = Ui.Field(p,"Логин");
            var email=Ui.Field(p,"Электронная почта (необязательно)");
            p.Children.Add(Ui.Label("Пароль (от 8 символов)"));
            var password = new PasswordBox(); p.Children.Add(password);
            p.Children.Add(Ui.Label("Повторите пароль"));
            var repeat = new PasswordBox(); p.Children.Add(repeat);
            p.Children.Add(Ui.Button("Зарегистрироваться", () =>
            {
                if (password.Password != repeat.Password) throw new ArgumentException("Пароли не совпадают.");
                var recovery=ParkingClient.RegisterGuest(name.Text, login.Text, password.Password,email.Text);
                TxtLogin.Text = login.Text.Trim(); TxtPassword.Clear();
                w.Close();
                Ui.RecoveryCode(recovery,"Аккаунт создан. Войдите под своим логином и паролем. Почту можно подтвердить в разделе «Аккаунт».");
                TxtPassword.Focus();
            }));
            p.Children.Add(Ui.Button("Отмена", () => w.Close(), "Secondary"));
        });
    }
    private void BtnForgot_Click(object sender,RoutedEventArgs e)
    {
        Ui.Form("Восстановление пароля",(p,w)=>{
            p.Children.Add(Ui.Label("Выберите способ восстановления доступа."));
            p.Children.Add(Ui.Button("Получить одноразовый код по почте",()=>{w.Close();EmailUi.ShowReset(TxtLogin.Text,login=>{TxtLogin.Text=login;TxtPassword.Clear();TxtPassword.Focus();});}));
            p.Children.Add(Ui.Button("Использовать секретный код",()=>{w.Close();ShowSecretRecovery();},"Secondary"));
        });
    }
    void ShowSecretRecovery()
    {
        Ui.Form("Восстановление пароля",(p,w)=>{
            p.Children.Add(new TextBlock { Style=(Style)Application.Current.FindResource("BodyText"),Text="Введите логин и секретный код, полученный при регистрации, выдаче аккаунта или в настройках. Если код утерян, оператор может обратиться к администратору.",TextWrapping=TextWrapping.Wrap});
            var login=Ui.Field(p,"Логин",TxtLogin.Text);
            var code=Ui.Field(p,"Код восстановления");
            var password=Ui.PasswordField(p,"Новый пароль (от 8 символов)");
            var repeat=Ui.PasswordField(p,"Повторите пароль");
            p.Children.Add(Ui.Button("Сменить пароль",()=>{
                if(password.Password!=repeat.Password)throw new ArgumentException("Пароли не совпадают.");
                var next=ParkingClient.ResetPassword(login.Text,code.Text,password.Password);
                TxtLogin.Text=login.Text.Trim(); TxtPassword.Clear(); w.Close();
                Ui.RecoveryCode(next,"Пароль изменён. Старый код больше не действует.");
                TxtPassword.Focus();
            }));
            p.Children.Add(Ui.Button("Отмена",()=>w.Close(),"Secondary"));
        });
    }
    private void BtnLogin_Click(object sender,RoutedEventArgs e)=>Ui.Run(()=>{
        var login=TxtLogin.Text.Trim();var password=TxtPassword.Password;
        if(login==""||password=="")throw new ArgumentException("Введите логин и пароль.");
        var identity=CloudApi.Enabled?CloudApi.Login(login,password):ParkingData.Authenticate(login,password);
        AppSession.UserId=identity.Id;AppSession.RoleId=identity.Role;AppSession.UserName=identity.Name;var recovery=identity.Recovery;
        if(recovery!=null)Ui.RecoveryCode(recovery,"Первоначальный код восстановления вашего аккаунта.");
        var w=new MainWindow();w.Show();Close();
    });
}
