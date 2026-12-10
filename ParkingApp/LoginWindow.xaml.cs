using System.Windows;
using System.Windows.Controls;
using System.IO;
namespace ParkingApp;
public partial class LoginWindow : Window
{
    public LoginWindow()
    {
        InitializeComponent();
        if(AppSession.CanSwitchDatabase&&ParkingData.CurrentDatabase!="ParkingDB")BtnPrimaryDb.Visibility=Visibility.Visible;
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
            p.Children.Add(Ui.Label("Пароль (от 8 символов)"));
            var password = new PasswordBox(); p.Children.Add(password);
            p.Children.Add(Ui.Label("Повторите пароль"));
            var repeat = new PasswordBox(); p.Children.Add(repeat);
            p.Children.Add(Ui.Button("Зарегистрироваться", () =>
            {
                if (password.Password != repeat.Password) throw new ArgumentException("Пароли не совпадают.");
                var recovery=ParkingData.RegisterGuest(name.Text, login.Text, password.Password);
                TxtLogin.Text = login.Text.Trim(); TxtPassword.Clear();
                w.Close();
                Ui.RecoveryCode(recovery,"Аккаунт создан. Войдите под своим логином и паролем.");
                TxtPassword.Focus();
            }));
            p.Children.Add(Ui.Button("Отмена", () => w.Close(), "Secondary"));
        });
    }
    private void BtnForgot_Click(object sender,RoutedEventArgs e)
    {
        Ui.Form("Восстановление пароля",(p,w)=>{
            p.Children.Add(new TextBlock { Style=(Style)Application.Current.FindResource("BodyText"),Text="Введите логин и секретный код, полученный при регистрации, выдаче аккаунта или в настройках. Если код утерян, оператор может обратиться к администратору.",TextWrapping=TextWrapping.Wrap});
            var login=Ui.Field(p,"Логин",TxtLogin.Text);
            var code=Ui.Field(p,"Код восстановления");
            var password=Ui.PasswordField(p,"Новый пароль (от 8 символов)");
            var repeat=Ui.PasswordField(p,"Повторите пароль");
            p.Children.Add(Ui.Button("Сменить пароль",()=>{
                if(password.Password!=repeat.Password)throw new ArgumentException("Пароли не совпадают.");
                var next=ParkingData.ResetPassword(login.Text,code.Text,password.Password);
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
        var rows=ParkingData.Read("SELECT Id,FullName,RoleId,PasswordHash,IsBlocked FROM Users WHERE Login=@l",("@l",login));
        if(rows.Rows.Count!=1||!ParkingData.Verify(password,(string)rows.Rows[0]["PasswordHash"]))throw new InvalidOperationException("Неверный логин или пароль.");
        var row=rows.Rows[0]; if((bool)row["IsBlocked"])throw new InvalidOperationException("Аккаунт заблокирован. Обратитесь к администратору.");
        AppSession.UserId=(int)row["Id"];AppSession.UserName=(string)row["FullName"];AppSession.RoleId=(int)row["RoleId"];
        if(AppSession.RoleId is not (1 or 2 or 3))throw new InvalidOperationException("Некорректная роль.");
        var stored=(string)row["PasswordHash"];
        if(!stored.StartsWith("pbkdf2$")){
            using var c=ParkingData.Open(); using var cmd=ParkingData.Command(c,null,"UPDATE Users SET PasswordHash=@h WHERE Id=@id AND PasswordHash=@old",("@h",ParkingData.Hash(password)),("@id",AppSession.UserId),("@old",stored));cmd.ExecuteNonQuery();
        }
        var recovery=ParkingData.IssueRecoveryCode(password,true);
        ParkingData.RecordLogin();
        if(recovery!=null)Ui.RecoveryCode(recovery,"Первоначальный код восстановления вашего аккаунта.");
        var w=new MainWindow();w.Show();Close();
    });
}
