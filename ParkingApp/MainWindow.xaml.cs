using System.Windows;
namespace ParkingApp;
public partial class MainWindow : Window
{
    readonly System.Windows.Threading.DispatcherTimer watcher=new(){Interval=TimeSpan.FromSeconds(10)};
    bool desktop;
    bool polling,closed;
    ParkingData.SessionAlert? latestAlert;
    ParkingData.BackupAlert? latestBackup;
    public MainWindow(){
        InitializeComponent();TxtHeader.Text=AppSession.UserName;
        var staff=AppSession.RoleId is 1 or 2;
        BtnRequests.Visibility=BtnSessions.Visibility=BtnDirectory.Visibility=staff?Visibility.Visible:Visibility.Collapsed;
        BtnAdmin.Visibility=AppSession.RoleId==1?Visibility.Visible:Visibility.Collapsed;
        ApplyLayout(staff);
        Navigate(AppSession.RoleId==1?new AdminPage():new SpotsPage());
        watcher.Tick+=async(_,_)=>{
            if(AppSession.UserId==0||polling||closed)return;
            polling=true;
            try{
                if(CloudApi.Enabled){
                    var active=await Task.Run(ParkingClient.SessionActive);if(closed)return;
                    if(!active){EndExpiredSession();return;}
                    var role=AppSession.RoleId;
                    var data=await Task.Run(()=>(ParkingClient.Notifications().Where(n=>!n.Read).ToList(),role==1?ParkingClient.BackupAlerts().Where(n=>!n.Read).ToList():new List<ParkingData.BackupAlert>()));
                    if(!closed)ApplyAlerts(data.Item1,data.Item2);
                }else{if(!ParkingClient.SessionActive()){EndExpiredSession();return;}RefreshAlerts();}
            }catch(Microsoft.Data.SqlClient.SqlException){}catch(InvalidOperationException){}finally{polling=false;}
        };
        Loaded+=(_,_)=>{watcher.Start();Ui.Run(RefreshAlerts);};Closed+=(_,_)=>{closed=true;watcher.Stop();};
    }
    void EndExpiredSession(){watcher.Stop();CloudApi.Logout();AppSession.Clear();Ui.Notify("Сеанс завершён. Войдите в аккаунт снова.");new LoginWindow().Show();Close();}
    internal void ApplyLayout(bool wide)
    {
        desktop=wide;var work=SystemParameters.WorkArea;
        Width=Math.Min(wide?1100:430,Math.Max(320,work.Width-32));Height=Math.Min(wide?800:820,Math.Max(480,work.Height-32));
        SidebarColumn.Width=new GridLength(wide?176:0);
        System.Windows.Controls.Grid.SetColumn(NavigationPanel,wide?0:1);System.Windows.Controls.Grid.SetRow(NavigationPanel,wide?2:3);
        NavigationGrid.Rows=wide?0:1;NavigationGrid.Columns=wide?1:0;NavigationGrid.VerticalAlignment=wide?VerticalAlignment.Top:VerticalAlignment.Center;
        NavigationPanel.BorderThickness=wide?new Thickness(0,0,1,0):new Thickness(0,1,0,0);
        BtnLayout.Content=wide?"Мобильный вид":"Десктоп";
        if(IsLoaded){Left=work.Left+(work.Width-Width)/2;Top=work.Top+(work.Height-Height)/2;}
    }
    private void BtnLayout_Click(object sender,RoutedEventArgs e)=>ApplyLayout(!desktop);
    void RefreshAlerts()
    {
        var pending=ParkingClient.Notifications().Where(n=>!n.Read).ToList();
        var backups=AppSession.RoleId==1?ParkingClient.BackupAlerts().Where(n=>!n.Read).ToList():new List<ParkingData.BackupAlert>();
        ApplyAlerts(pending,backups);
    }
    void ApplyAlerts(List<ParkingData.SessionAlert> pending,List<ParkingData.BackupAlert> backups)
    {
        var count=pending.Count+backups.Count;BtnNotifications.Content=count==0?"Уведомления":$"Уведомления ({count})";NoticeBanner.Visibility=count==0?Visibility.Collapsed:Visibility.Visible;
        latestAlert=pending.FirstOrDefault();latestBackup=backups.FirstOrDefault();
        if(latestBackup!=null&&(latestAlert==null||latestBackup.Time>=latestAlert.Time)){
            latestAlert=null;NoticeText.Text=$"{latestBackup.Title}\n{latestBackup.Message}";NoticeOpenButton.Content="К копиям";
        }else if(latestAlert!=null){latestBackup=null;NoticeText.Text=$"{latestAlert.Title}\n{latestAlert.Message}";NoticeOpenButton.Content="К сессии";}
    }
    private void BtnOpenAlert_Click(object sender,RoutedEventArgs e)=>Ui.Run(()=>{if(latestBackup is { } b)OpenBackupAlert(b);else if(latestAlert is { } n)OpenAlert(n);});
    void OpenBackupAlert(ParkingData.BackupAlert alert)
    {
        ParkingClient.ReadBackupAlerts(alert.AuditId);RefreshAlerts();ExtendedUi.ShowBackups();
    }
    void OpenAlert(ParkingData.SessionAlert alert)
    {
        var detail=ParkingClient.SessionDetails(alert.SessionId);
        ParkingClient.ReadNotifications(alert.SessionId,alert.Kind);RefreshAlerts();
        Ui.ShowSessionDetails(detail,()=>{RefreshAlerts();if(AppSession.RoleId is 1 or 2 && MainFrame.Content is SessionsPage)Navigate(new SessionsPage());});
    }
    private void BtnNotifications_Click(object sender,RoutedEventArgs e)=>Ui.Run(()=>{
        Ui.Form("Уведомления",(p,w)=>{
            void Refresh(){p.Children.Clear();var rows=ParkingClient.Notifications();var backups=AppSession.RoleId==1?ParkingClient.BackupAlerts():new List<ParkingData.BackupAlert>();
                var unread=rows.Count(n=>!n.Read)+backups.Count(n=>!n.Read);p.Children.Add(Ui.Label($"Непрочитанных: {unread}"));
                if(unread>0)p.Children.Add(Ui.Button("Отметить все прочитанными",()=>{ParkingClient.ReadNotifications();if(AppSession.RoleId==1)ParkingClient.ReadBackupAlerts();Refresh();RefreshAlerts();},"Secondary"));
                var cards=new List<(DateTime Time,bool Read,UIElement Card)>();
                foreach(var n in rows){var card=new System.Windows.Controls.StackPanel();card.Children.Add(Ui.Heading(n.Title));card.Children.Add(Ui.Label(n.Message));
                    card.Children.Add(Ui.Button("Открыть сессию",()=>{OpenAlert(n);Refresh();}));
                    if(!n.Read)card.Children.Add(Ui.Button("Прочитано",()=>{ParkingClient.ReadNotifications(n.SessionId,n.Kind);Refresh();RefreshAlerts();},"Secondary"));
                    cards.Add((n.Time,n.Read,Ui.Card(card)));}
                foreach(var n in backups){var card=new System.Windows.Controls.StackPanel();card.Children.Add(Ui.Heading(n.Title));card.Children.Add(Ui.Label(n.Message));card.Children.Add(Ui.Button("Открыть резервные копии",()=>{OpenBackupAlert(n);Refresh();}));
                    if(!n.Read)card.Children.Add(Ui.Button("Прочитано",()=>{ParkingClient.ReadBackupAlerts(n.AuditId);Refresh();RefreshAlerts();},"Secondary"));cards.Add((n.Time,n.Read,Ui.Card(card)));}
                foreach(var item in cards.OrderBy(x=>x.Read).ThenByDescending(x=>x.Time))p.Children.Add(item.Card);
                if(cards.Count==0)p.Children.Add(Ui.Label("Пока нет уведомлений."));
            } Refresh();
        });RefreshAlerts();
    });
    private void BtnTheme_Click(object sender,RoutedEventArgs e)=>Theme.Toggle();
    void Navigate(System.Windows.Controls.Page p){MainFrame.Navigate(p);}
    private void BtnSpots_Click(object sender,RoutedEventArgs e)=>Ui.Run(()=>Navigate(new SpotsPage()));
    private void BtnRequests_Click(object sender,RoutedEventArgs e)=>Ui.Run(()=>{if(AppSession.RoleId is 1 or 2)Navigate(new RequestsPage());});
    private void BtnSessions_Click(object sender,RoutedEventArgs e)=>Ui.Run(()=>{if(AppSession.RoleId is 1 or 2)Navigate(new SessionsPage());});
    private void BtnDirectory_Click(object sender,RoutedEventArgs e)=>Ui.Run(()=>{if(AppSession.RoleId is 1 or 2)Navigate(new DirectoryPage());});
    private void BtnAdmin_Click(object sender,RoutedEventArgs e)=>Ui.Run(()=>{if(AppSession.RoleId==1)Navigate(new AdminPage());});
    private void BtnRecovery_Click(object sender,RoutedEventArgs e)=>Ui.Run(()=>Ui.Form("Безопасность аккаунта",(p,w)=>{
        var profile=ParkingClient.CurrentEmail();p.Children.Add(Ui.Label(profile.Verified?"Почта подтверждена":"Почта не подтверждена"));
        p.Children.Add(Ui.Button("Электронная почта",()=>{w.Close();EmailUi.ShowBind();}));
        p.Children.Add(Ui.Button("Новый секретный код восстановления",()=>{w.Close();ShowRecoveryCodeDialog();},"Secondary"));
    }));
    void ShowRecoveryCodeDialog()=>Ui.Form("Новый код восстановления",(p,w)=>{
        p.Children.Add(new System.Windows.Controls.TextBlock { Style=(Style)Application.Current.FindResource("BodyText"),Text="Новый код заменит прежний. Введите текущий пароль для подтверждения.",TextWrapping=TextWrapping.Wrap});
        var password=Ui.PasswordField(p,"Текущий пароль");
        p.Children.Add(Ui.Button("Получить новый код",()=>{
            var code=ParkingClient.IssueRecoveryCode(password.Password)!; w.Close(); Ui.RecoveryCode(code,"Новый код готов.");
        }));
        p.Children.Add(Ui.Button("Отмена",()=>w.Close(),"Secondary"));
    });
    private void BtnLogout_Click(object sender,RoutedEventArgs e){
        if(!Ui.Confirm("Выйти из аккаунта?"))return;
        watcher.Stop();CloudApi.Logout();AppSession.Clear();
        new LoginWindow().Show();Close();
    }
}
