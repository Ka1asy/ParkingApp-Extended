using System.Windows;
namespace ParkingApp;
public partial class MainWindow : Window
{
    readonly System.Windows.Threading.DispatcherTimer watcher=new(){Interval=TimeSpan.FromSeconds(10)};
    public MainWindow(){
        InitializeComponent();TxtHeader.Text=AppSession.UserName;
        var staff=AppSession.RoleId is 1 or 2;
        BtnRequests.Visibility=BtnSessions.Visibility=BtnDirectory.Visibility=staff?Visibility.Visible:Visibility.Collapsed;
        BtnAdmin.Visibility=AppSession.RoleId==1?Visibility.Visible:Visibility.Collapsed;
        Navigate(AppSession.RoleId==1?new AdminPage():new SpotsPage());
        watcher.Tick+=(_,_)=>{
            if(AppSession.UserId==0)return;
            try{if(!ParkingData.SessionActive()){watcher.Stop();AppSession.Clear();Ui.Notify("Ваш аккаунт заблокирован. Выполнен выход из системы.");new LoginWindow().Show();Close();}}catch(Microsoft.Data.SqlClient.SqlException){}
        };
        Loaded+=(_,_)=>watcher.Start();Closed+=(_,_)=>watcher.Stop();
    }
    private void BtnTheme_Click(object sender,RoutedEventArgs e)=>Theme.Toggle();
    void Navigate(System.Windows.Controls.Page p){MainFrame.Navigate(p);}
    private void BtnSpots_Click(object sender,RoutedEventArgs e)=>Ui.Run(()=>Navigate(new SpotsPage()));
    private void BtnRequests_Click(object sender,RoutedEventArgs e)=>Ui.Run(()=>{if(AppSession.RoleId is 1 or 2)Navigate(new RequestsPage());});
    private void BtnSessions_Click(object sender,RoutedEventArgs e)=>Ui.Run(()=>{if(AppSession.RoleId is 1 or 2)Navigate(new SessionsPage());});
    private void BtnDirectory_Click(object sender,RoutedEventArgs e)=>Ui.Run(()=>{if(AppSession.RoleId is 1 or 2)Navigate(new DirectoryPage());});
    private void BtnAdmin_Click(object sender,RoutedEventArgs e)=>Ui.Run(()=>{if(AppSession.RoleId==1)Navigate(new AdminPage());});
    private void BtnRecovery_Click(object sender,RoutedEventArgs e)=>Ui.Run(()=>Ui.Form("Новый код восстановления",(p,w)=>{
        p.Children.Add(new System.Windows.Controls.TextBlock { Style=(Style)Application.Current.FindResource("BodyText"),Text="Новый код заменит прежний. Введите текущий пароль для подтверждения.",TextWrapping=TextWrapping.Wrap});
        var password=Ui.PasswordField(p,"Текущий пароль");
        p.Children.Add(Ui.Button("Получить новый код",()=>{
            var code=ParkingData.IssueRecoveryCode(password.Password)!; w.Close(); Ui.RecoveryCode(code,"Новый код готов.");
        }));
        p.Children.Add(Ui.Button("Отмена",()=>w.Close(),"Secondary"));
    }));
    private void BtnLogout_Click(object sender,RoutedEventArgs e){
        if(!Ui.Confirm("Выйти из аккаунта?"))return;
        watcher.Stop();AppSession.Clear();
        new LoginWindow().Show();Close();
    }
}
