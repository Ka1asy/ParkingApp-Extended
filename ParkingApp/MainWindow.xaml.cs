using System.Windows;
namespace ParkingApp;
public partial class MainWindow : Window
{
    readonly System.Windows.Threading.DispatcherTimer watcher=new(){Interval=TimeSpan.FromSeconds(10)};
    bool desktop;
    ParkingData.SessionAlert? latestAlert;
    ParkingData.BackupAlert? latestBackup;
    public MainWindow(){
        InitializeComponent();TxtHeader.Text=AppSession.UserName;
        var staff=AppSession.RoleId is 1 or 2;
        BtnRequests.Visibility=BtnSessions.Visibility=BtnDirectory.Visibility=staff?Visibility.Visible:Visibility.Collapsed;
        BtnAdmin.Visibility=AppSession.RoleId==1?Visibility.Visible:Visibility.Collapsed;
        ApplyLayout(staff);
        Navigate(AppSession.RoleId==1?new AdminPage():new SpotsPage());
        watcher.Tick+=(_,_)=>{
            if(AppSession.UserId==0)return;
            try{if(!ParkingData.SessionActive()){watcher.Stop();AppSession.Clear();Ui.Notify("Ваш аккаунт заблокирован. Выполнен выход из системы.");new LoginWindow().Show();Close();return;}RefreshAlerts();}catch(Microsoft.Data.SqlClient.SqlException){}catch(InvalidOperationException){}
        };
        Loaded+=(_,_)=>{watcher.Start();Ui.Run(RefreshAlerts);};Closed+=(_,_)=>watcher.Stop();
    }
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
        var pending=ParkingData.Notifications().Where(n=>!n.Read).ToList();
        var backups=AppSession.RoleId==1?ParkingData.BackupAlerts().Where(n=>!n.Read).ToList():new List<ParkingData.BackupAlert>();
        var count=pending.Count+backups.Count;BtnNotifications.Content=count==0?"Уведомления":$"Уведомления ({count})";NoticeBanner.Visibility=count==0?Visibility.Collapsed:Visibility.Visible;
        latestAlert=pending.FirstOrDefault();latestBackup=backups.FirstOrDefault();
        if(latestBackup!=null&&(latestAlert==null||latestBackup.Time>=latestAlert.Time)){
            latestAlert=null;NoticeText.Text=$"{latestBackup.Title}\n{latestBackup.Message}";NoticeOpenButton.Content="К копиям";
        }else if(latestAlert!=null){latestBackup=null;NoticeText.Text=$"{latestAlert.Title}\n{latestAlert.Message}";NoticeOpenButton.Content="К сессии";}
    }
    private void BtnOpenAlert_Click(object sender,RoutedEventArgs e)=>Ui.Run(()=>{if(latestBackup is { } b)OpenBackupAlert(b);else if(latestAlert is { } n)OpenAlert(n);});
    void OpenBackupAlert(ParkingData.BackupAlert alert)
    {
        ParkingData.ReadBackupAlerts(alert.AuditId);RefreshAlerts();ExtendedUi.ShowBackups();
    }
    void OpenAlert(ParkingData.SessionAlert alert)
    {
        var detail=ParkingData.SessionDetails(alert.SessionId);
        ParkingData.ReadNotifications(alert.SessionId,alert.Kind);RefreshAlerts();
        Ui.ShowSessionDetails(detail,()=>{RefreshAlerts();if(AppSession.RoleId is 1 or 2 && MainFrame.Content is SessionsPage)Navigate(new SessionsPage());});
    }
    private void BtnNotifications_Click(object sender,RoutedEventArgs e)=>Ui.Run(()=>{
        Ui.Form("Уведомления",(p,w)=>{
            void Refresh(){p.Children.Clear();var rows=ParkingData.Notifications();var backups=AppSession.RoleId==1?ParkingData.BackupAlerts():new List<ParkingData.BackupAlert>();
                var unread=rows.Count(n=>!n.Read)+backups.Count(n=>!n.Read);p.Children.Add(Ui.Label($"Непрочитанных: {unread}"));
                if(unread>0)p.Children.Add(Ui.Button("Отметить все прочитанными",()=>{ParkingData.ReadNotifications();if(AppSession.RoleId==1)ParkingData.ReadBackupAlerts();Refresh();RefreshAlerts();},"Secondary"));
                var cards=new List<(DateTime Time,bool Read,UIElement Card)>();
                foreach(var n in rows){var card=new System.Windows.Controls.StackPanel();card.Children.Add(Ui.Heading(n.Title));card.Children.Add(Ui.Label(n.Message));
                    card.Children.Add(Ui.Button("Открыть сессию",()=>{OpenAlert(n);Refresh();}));
                    if(!n.Read)card.Children.Add(Ui.Button("Прочитано",()=>{ParkingData.ReadNotifications(n.SessionId,n.Kind);Refresh();RefreshAlerts();},"Secondary"));
                    cards.Add((n.Time,n.Read,Ui.Card(card)));}
                foreach(var n in backups){var card=new System.Windows.Controls.StackPanel();card.Children.Add(Ui.Heading(n.Title));card.Children.Add(Ui.Label(n.Message));card.Children.Add(Ui.Button("Открыть резервные копии",()=>{OpenBackupAlert(n);Refresh();}));
                    if(!n.Read)card.Children.Add(Ui.Button("Прочитано",()=>{ParkingData.ReadBackupAlerts(n.AuditId);Refresh();RefreshAlerts();},"Secondary"));cards.Add((n.Time,n.Read,Ui.Card(card)));}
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
