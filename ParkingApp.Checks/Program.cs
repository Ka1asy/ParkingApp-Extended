using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.IO.Compression;
using System.Xml.Linq;
using Microsoft.Data.SqlClient;
using ParkingApp;

class Program
{
    static int count;
    static void Check(bool condition,string label){if(!condition)throw new Exception("FAILED: "+label);count++;Console.WriteLine("PASS: "+label);}
    static void Reject(Action a,string label){try{a();}catch(InvalidOperationException){Check(true,label);return;}throw new Exception("FAILED: "+label);}
    static void Role(int role,int id){AppSession.RoleId=role;AppSession.UserId=id;AppSession.UserName=role==1?"Администратор":role==2?"Оператор":"Гость";}
    static void Execute(string sql,params (string,object?)[] args){using var c=ParkingData.Open();using var cmd=ParkingData.Command(c,null,sql,args);cmd.ExecuteNonQuery();}
    static int Id(string sql)=>Convert.ToInt32(ParkingData.Read(sql).Rows[0][0]);
    [STAThread] static void Main(string[] args)
    {
        Check(ParkingData.CalculatePrice(TimeSpan.FromMinutes(15),100,800,15,0)==0,"grace period");
        Check(ParkingData.CalculatePrice(TimeSpan.FromMinutes(70),100,800,15,0)==200,"hour rounding");
        Check(ParkingData.CalculatePrice(TimeSpan.FromHours(20),100,800,0,0)==800,"daily cap");
        Check(ParkingData.CalculatePrice(TimeSpan.FromHours(25),100,800,0,10)==810,"full day + hour and discount");
        var hash=ParkingData.Hash("local-demo-password");
        Check(ParkingData.Verify("local-demo-password",hash)&&!ParkingData.Verify("wrong",hash),"password verifier");
        var mailCfg=new GmailMailer.Settings("sender@example.invalid","abcdefghijklmnop");var encrypted=GmailMailer.Protect(mailCfg);
        Check(GmailMailer.Unprotect(encrypted)==mailCfg&&!System.Text.Encoding.UTF8.GetString(encrypted).Contains(mailCfg.AppPassword),"Gmail secret protected with Windows DPAPI");
        if(args.Length==0)return;
        if(args[0]=="cloud-client"){
            Check(CloudApi.Enabled,"WPF client in explicit cloud mode");
            var user=CloudApi.Login("cloud-test","cloud-updated-password");AppSession.UserId=user.Id;AppSession.RoleId=user.Role;AppSession.UserName=user.Name;
            Check(user.Role==3&&ParkingClient.SessionActive(),"desktop client authenticates through HTTP API");
            var table=ParkingClient.Spots();Check(table.Rows.Count>0&&table.Columns["Id"]!.DataType==typeof(int)&&table.Columns["Status"]!.DataType==typeof(string),"desktop client rebuilds typed parking table");
            Reject(()=>ParkingClient.AdminSummary(),"desktop cloud guest cannot obtain admin data");
            CloudApi.Logout();AppSession.Clear();Check(!ParkingClient.SessionActive(),"desktop client logout revokes access");
            return;
        }
        using(var c=ParkingData.Open()){if(!c.Database.StartsWith("ParkingApp_Check_"))throw new Exception("Only test DB allowed");}
        if(args[0]=="screenshots"){CaptureAll(args[1]);return;}
        if(args[0]=="restore-legacy"){
            Role(1,Id("SELECT TOP 1 Id FROM Users WHERE RoleId=1"));var name=ParkingData.RestoreBackup(args[1]);
            var cs=new SqlConnectionStringBuilder(AppSession.ConnectionString){InitialCatalog=name};using var c=new SqlConnection(cs.ConnectionString);c.Open();
            using var cmd=new SqlCommand("SELECT COUNT(*) FROM Users WHERE Login=N'legacy-test' AND IsBlocked=0",c);Check((int)cmd.ExecuteScalar()! ==1,"legacy backup restored without losing the account");
            cmd.CommandText="SELECT COUNT(*) FROM sys.tables WHERE name=N'AuditLog'";Check((int)cmd.ExecuteScalar()! ==1,"legacy restored backup upgraded to extended schema");return;
        }
        Execute("INSERT Users(Login,PasswordHash,FullName,RoleId) VALUES(N'demo-admin',@hash,N'Администратор',1),(N'demo-operator',@hash,N'Оператор',2),(N'demo-guest',@hash,N'Гость',3)",("@hash",hash));
        var guestRecovery=ParkingData.RegisterGuest("Регистрация тест", "new-guest", "demo-pass-123");
        var registered=ParkingData.Read("SELECT RoleId,PasswordHash,RecoveryHash FROM Users WHERE Login=N'new-guest'").Rows[0];
        Check((int)registered["RoleId"]==3 && ParkingData.Verify("demo-pass-123",(string)registered["PasswordHash"]),"registration stored as guest with password hash");
        Check(((string)registered["RecoveryHash"]).StartsWith("pbkdf2$") && (string)registered["RecoveryHash"]!=guestRecovery,"recovery code stored as hash");
        Reject(()=>ParkingData.ResetPassword("new-guest",new string('0',32),"new-pass-123"),"wrong recovery code rejected");
        var nextGuestCode=ParkingData.ResetPassword("new-guest",guestRecovery,"new-pass-123");
        Check(ParkingData.Verify("new-pass-123",(string)ParkingData.Read("SELECT PasswordHash FROM Users WHERE Login=N'new-guest'").Rows[0][0]),"recovery changes password");
        Reject(()=>ParkingData.ResetPassword("new-guest",guestRecovery,"another-pass"),"old recovery code rejected");
        Check(nextGuestCode!=guestRecovery,"recovery rotates code");
        Reject(()=>ParkingData.RegisterGuest("Другой пользователь","new-guest","demo-pass-123"),"duplicate login rejected");
        Reject(()=>ParkingData.RegisterGuest("Другой пользователь","short-pass","123"),"short password rejected");
        int admin=Id("SELECT Id FROM Users WHERE RoleId=1"),op=Id("SELECT Id FROM Users WHERE RoleId=2"),guest=Id("SELECT Id FROM Users WHERE Login=N'demo-guest'");
        ParkingData.RegisterGuest("Тест почты","mail-test","mail-pass-123","mail@example.invalid");int mailUser=Id("SELECT Id FROM Users WHERE Login=N'mail-test'");
        Check(ParkingData.BeginEmailReset("mail-test","mail@example.invalid")==null,"unverified email cannot reset password");
        Role(3,mailUser);Reject(()=>ParkingData.BeginEmailVerification("wrong","mail@example.invalid"),"email binding requires current password");
        var verifyCode=ParkingData.BeginEmailVerification("mail-pass-123","mail@example.invalid");Check(verifyCode.Code.Length==8,"eight-digit verification code generated");
        Reject(()=>ParkingData.BeginEmailVerification("mail-pass-123","mail@example.invalid"),"verification resend rate limited");
        Reject(()=>ParkingData.ConfirmEmail("mail-pass-123","mail@example.invalid",verifyCode.Code=="00000000"?"11111111":"00000000"),"wrong verification code rejected");
        Check(Id($"SELECT AttemptsRemaining FROM EmailCodes WHERE Id={verifyCode.Id}")==4,"wrong code decrements persistent attempt count");
        ParkingData.ConfirmEmail("mail-pass-123","mail@example.invalid",verifyCode.Code);Check(ParkingData.CurrentEmail().Verified,"email verified only after valid code");
        Reject(()=>ParkingData.ConfirmEmail("mail-pass-123","mail@example.invalid",verifyCode.Code),"verification code cannot be replayed");
        AppSession.Clear();Check(ParkingData.BeginEmailReset("mail-test","other@example.invalid")==null,"wrong address cannot request email reset");
        var resetEmail=ParkingData.BeginEmailReset("mail-test","mail@example.invalid")!;Check(resetEmail!=null&&resetEmail.Code.Length==8,"verified email can request reset code");
        Check(ParkingData.BeginEmailReset("mail-test","mail@example.invalid")==null,"email reset requests rate limited");
        var storedEmailCode=(string)ParkingData.Read("SELECT CodeHash FROM EmailCodes WHERE Id=@id",("@id",resetEmail!.Id)).Rows[0][0];Check(storedEmailCode!=resetEmail.Code&&ParkingData.Verify(resetEmail.Code,storedEmailCode),"email codes stored as salted hashes");
        Reject(()=>ParkingData.ResetPasswordByEmail("mail-test","mail@example.invalid",resetEmail.Code=="00000000"?"11111111":"00000000","mail-new-pass"),"wrong reset code rejected");
        ParkingData.ResetPasswordByEmail("mail-test","mail@example.invalid",resetEmail.Code,"mail-new-pass");
        Check(ParkingData.Verify("mail-new-pass",(string)ParkingData.Read("SELECT PasswordHash FROM Users WHERE Id=@u",("@u",mailUser)).Rows[0][0]),"email reset updates password");
        Reject(()=>ParkingData.ResetPasswordByEmail("mail-test","mail@example.invalid",resetEmail.Code,"mail-other-pass"),"email reset is single-use");
        Execute("UPDATE EmailCodes SET RequestedAt=DATEADD(minute,-2,SYSDATETIME()) WHERE Id=@id",("@id",resetEmail.Id));var expired=ParkingData.BeginEmailReset("mail-test","mail@example.invalid")!;
        Execute("UPDATE EmailCodes SET ExpiresAt=DATEADD(minute,-1,SYSDATETIME()) WHERE Id=@id",("@id",expired.Id));Reject(()=>ParkingData.ResetPasswordByEmail("mail-test","mail@example.invalid",expired.Code,"mail-other-pass"),"expired reset code rejected");
        Execute("UPDATE EmailCodes SET RequestedAt=DATEADD(minute,-2,SYSDATETIME()) WHERE Id=@id",("@id",expired.Id));var limited=ParkingData.BeginEmailReset("mail-test","mail@example.invalid")!;
        for(int i=0;i<5;i++){try{ParkingData.ResetPasswordByEmail("mail-test","mail@example.invalid",limited.Code=="00000000"?"11111111":"00000000","mail-other-pass");throw new Exception("Wrong code accepted");}catch(InvalidOperationException){}}
        Check(Id($"SELECT AttemptsRemaining FROM EmailCodes WHERE Id={limited.Id}")==0,"email code attempt limit enforced");Reject(()=>ParkingData.ResetPasswordByEmail("mail-test","mail@example.invalid",limited.Code,"mail-other-pass"),"correct code rejected after attempt limit");
        Execute("UPDATE EmailCodes SET RequestedAt=DATEADD(minute,-2,SYSDATETIME()) WHERE Id=@id",("@id",limited.Id));var undelivered=ParkingData.BeginEmailReset("mail-test","mail@example.invalid")!;ParkingData.EmailDeliveryFailed(undelivered.Id);
        Reject(()=>ParkingData.ResetPasswordByEmail("mail-test","mail@example.invalid",undelivered.Code,"mail-other-pass"),"undelivered code invalidated");
        Role(1,admin);
        var adminRecovery=ParkingData.IssueRecoveryCode("local-demo-password",true);
        Check(adminRecovery!=null,"existing administrator receives recovery code");
        Check(ParkingData.IssueRecoveryCode("local-demo-password",true)==null,"existing code not replaced on later login");
        Reject(()=>ParkingData.IssueRecoveryCode("wrong-password"),"reissue requires current password");
        var nextAdminCode=ParkingData.ResetPassword("demo-admin",adminRecovery!,"admin-new-password");
        Check(nextAdminCode!=adminRecovery && ParkingData.Verify("admin-new-password",(string)ParkingData.Read("SELECT PasswordHash FROM Users WHERE Login=N'demo-admin'").Rows[0][0]),"administrator recovery works");
        var issuedCode=ParkingData.CreateOperator("Новый сотрудник","new-operator","operator-new-pass");
        var issued=ParkingData.Read("SELECT Id,RoleId,PasswordHash FROM Users WHERE Login=N'new-operator'").Rows[0];
        int newOperatorId=(int)issued["Id"];
        Check((int)issued["RoleId"]==2 && ParkingData.Verify("operator-new-pass",(string)issued["PasswordHash"]),"administrator creates operator");
        Check(ParkingData.Operators().Any(x=>x.Id==newOperatorId),"operator appears in administrator list");
        Reject(()=>ParkingData.CreateOperator("Другой сотрудник","new-operator","operator-new-pass"),"duplicate operator rejected");
        var resetCode=ParkingData.ResetOperatorPassword(newOperatorId,"operator-reset-pass");
        Check(resetCode!=issuedCode && ParkingData.Verify("operator-reset-pass",(string)ParkingData.Read("SELECT PasswordHash FROM Users WHERE Login=N'new-operator'").Rows[0][0]),"administrator resets operator password and code");
        Reject(()=>ParkingData.ResetOperatorPassword(admin,"operator-reset-pass"),"administrator cannot reset non-operator via operator action");
        Role(2,op);
        Reject(()=>ParkingData.CreateOperator("Не админ","illegal-operator","operator-new-pass"),"operator cannot create accounts");
        Reject(()=>ParkingData.ResetOperatorPassword(newOperatorId,"operator-reset-pass"),"operator cannot reset accounts");
        Role(3,guest);
        Reject(()=>ParkingData.CreateOperator("Гость","illegal-operator","operator-new-pass"),"guest cannot create operator");
        Role(1,admin);
        ParkingData.SaveClient(null,"Иванов Иван","+79990000000",10);
        int client=Id("SELECT Id FROM Clients");
        ParkingData.SaveVehicle(null,client,"А123ВС56","Lada","Vesta");
        ParkingData.SaveVehicle(null,client,"М456ОР56","Toyota","Camry");
        int vehicle=Id("SELECT Id FROM Vehicles WHERE PlateNumber=N'А123ВС56'");
        int vehicle2=Id("SELECT Id FROM Vehicles WHERE PlateNumber=N'М456ОР56'");
        Reject(()=>ParkingData.SaveVehicle(null,client,"а123вс56","",""),"duplicate plate");
        ParkingData.SaveSpot(null,"C01","Стандарт","C");
        Reject(()=>ParkingData.SaveSpot(null,"C01","Стандарт","C"),"duplicate spot");
        ParkingData.SetOperatorBlocked(newOperatorId,true);
        Check(ParkingData.OperatorAccounts().Single(x=>x.Id==newOperatorId).Blocked,"administrator blocks operator");
        Role(2,newOperatorId);Check(!ParkingData.SessionActive(),"blocked operator session is invalid");
        Reject(()=>ParkingData.SaveClient(null,"Blocked","",0),"blocked operator cannot mutate database");
        Role(1,admin);Reject(()=>ParkingData.SetOperatorBlocked(admin,true),"administrator cannot block administrator via operator action");
        ParkingData.SetOperatorBlocked(newOperatorId,false);Role(2,newOperatorId);Check(ParkingData.SessionActive(),"administrator unblocks operator");
        Reject(()=>ParkingData.AuditHistory(),"operator cannot read audit log");
        Role(3,guest);
        Reject(()=>ParkingData.SaveClient(null,"А","",0),"guest denied");
        ParkingData.Request(1,"А123ВС56","+79990000000",60);
        Reject(()=>ParkingData.Request(1,"А123ВС56","+79990000000"),"duplicate request");
        Role(2,op);
        int request=Id("SELECT Id FROM BookingRequests");
        ParkingData.ProcessRequest(request,true);
        Check(Id("SELECT COUNT(*) FROM ParkingSpots WHERE Id=1 AND Status=N'Зарезервировано'")==1,"reservation");
        Reject(()=>ParkingData.Start(vehicle2,1,1),"reservation belonging to other vehicle");
        ParkingData.Start(vehicle,1,1);
        Reject(()=>ParkingData.Start(vehicle,2,1),"duplicate active vehicle");
        int session=Id("SELECT Id FROM ParkingSessions WHERE Status=N'Активна'");
        Check(Id($"SELECT GuestUserId FROM ParkingSessions WHERE Id={session}")==guest,"booking linked to guest account");
        Check(Id($"SELECT DATEDIFF(minute,TimeIn,ExpectedEnd) FROM ParkingSessions WHERE Id={session}")==60,"planned duration inherited from booking");
        Execute("UPDATE ParkingSessions SET TimeIn=DATEADD(minute,-70,GETDATE()),ExpectedEnd=DATEADD(minute,-10,GETDATE()) WHERE Id=@id",("@id",session));
        Check(ParkingData.Notifications().Count(n=>n.SessionId==session&&n.Kind=="due")==1,"operator receives due alert");
        Check(ParkingData.Notifications().Count(n=>n.SessionId==session&&n.Kind=="due")==1,"no duplicate alert on polling");
        Role(1,admin);Check(ParkingData.Notifications().Any(n=>n.SessionId==session&&n.Kind=="due"),"administrator receives due alert");
        Role(3,guest);Check(ParkingData.Notifications().Any(n=>n.SessionId==session&&n.Kind=="due"&&!n.Read),"guest receives own due alert");
        var own=ParkingData.SessionDetails(session);Check(own.IsActive&&own.Id==session&&own.Plate=="А123ВС56"&&own.ExpectedEnd.HasValue,"guest opens exact linked active session");
        ParkingData.ReadNotifications(session,"due");Check(ParkingData.Notifications().Single(n=>n.SessionId==session&&n.Kind=="due").Read,"guest read state persisted");
        Role(3,Id("SELECT Id FROM Users WHERE Login=N'new-guest'"));Check(!ParkingData.Notifications().Any(n=>n.SessionId==session),"other guest cannot see session alerts");Reject(()=>ParkingData.SessionDetails(session),"other guest cannot open related session by ID");
        Role(2,op);Check(!ParkingData.Notifications().Single(n=>n.SessionId==session&&n.Kind=="due").Read,"read state is separate per account");
        Check(ParkingData.SessionDetails(session).IsActive,"operator opens linked session");
        Check(ParkingData.LiveSessions().Single(x=>x.Id==session).Price(DateTime.Now)==180,"live timer price matches tariff and discount");
        var quote=ParkingData.Quote(session);
        Check(quote.Amount==180,"actual session charge including discount");
        ParkingData.Complete(quote,"Карта");
        Check(ParkingData.Notifications().Any(n=>n.SessionId==session&&n.Kind=="closed"),"operator receives completed alert");
        Role(3,guest);Check(ParkingData.Notifications().Any(n=>n.SessionId==session&&n.Kind=="closed"),"guest receives completed alert");var finished=ParkingData.SessionDetails(session);Check(!finished.IsActive&&finished.Finished.HasValue&&finished.Amount==180,"guest opens exact closed session with final payment");Role(2,op);
        Check(Id("SELECT COUNT(*) FROM Payments WHERE Amount=180 AND Status=N'Оплачено'")==1,"payment recorded");
        Check(Id("SELECT COUNT(*) FROM ParkingSpots WHERE Id=1 AND Status=N'Свободно'")==1,"spot released");
        var receipt=ParkingData.Receipt(session);Check(receipt.Amount==180&&receipt.Method=="Карта"&&receipt.Operator.Contains("demo-operator"),"receipt stores actual payment and operator");
        Check(ParkingData.RecentReceipts().Any(r=>r.Id==session),"receipt can be reopened from history");
        Role(1,admin);
        Check(ParkingData.AuditHistory("Выезд и оплата").Rows.Count==1,"payment action recorded in audit log");
        Check(ParkingData.Report("day").Count==14&&ParkingData.Report("day").Sum(r=>r.Revenue)==180,"daily revenue report");
        Check(ParkingData.Report("month").Count==12&&ParkingData.Report("year").Count==5,"monthly and yearly reports");
        var output=args.Length>1?args[1]:Path.Combine(Path.GetTempPath(),"ParkingApp_"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(output);
        var xlsx=Path.Combine(output,"report.xlsx");ReportFiles.Excel(xlsx,ParkingData.Report("day"),"day");
        using(var z=ZipFile.OpenRead(xlsx)){using var sheet=z.GetEntry("xl/worksheets/sheet1.xml")!.Open();var xml=XDocument.Load(sheet);Check(xml.Descendants().Any(e=>e.Name.LocalName=="v"&&decimal.TryParse(e.Value,System.Globalization.NumberStyles.Number,System.Globalization.CultureInfo.InvariantCulture,out var v)&&v==180),"valid XLSX export with numeric revenue");}
        var html=Path.Combine(output,"receipt.html");ReportFiles.ReceiptHtml(html,receipt);Check(File.ReadAllText(html).Contains("180"),"electronic receipt saved");
        if(args.Length>1){
            var autoDir=Path.Combine(output,"automatic");Directory.CreateDirectory(autoDir);var manual=Path.Combine(autoDir,"manual-copy.bak");File.WriteAllText(manual,"test marker");
            var oldest=BackupAutomation.Run(AppSession.ConnectionString,autoDir,DateTime.Today.AddDays(-3));
            var second=BackupAutomation.Run(AppSession.ConnectionString,autoDir,DateTime.Today.AddDays(-2));
            var third=BackupAutomation.Run(AppSession.ConnectionString,autoDir,DateTime.Today.AddDays(-1));
            var auto=BackupAutomation.Run(AppSession.ConnectionString,autoDir,DateTime.Today);Check(File.Exists(auto)&&new FileInfo(auto).Length>0,"automatic backup created and verified");
            Check(!File.Exists(oldest)&&File.Exists(second)&&File.Exists(third)&&File.Exists(auto),"rotation keeps exactly three most recent verified automatic backups");
            Check(File.Exists(manual),"rotation preserves manual backup files");
            var backupAlerts=ParkingData.BackupAlerts();Check(backupAlerts.Count==4&&backupAlerts.All(n=>!n.Read),"administrator receives automatic backup notifications");
            Check(BackupAutomation.Run(AppSession.ConnectionString,autoDir,DateTime.Today)==auto,"daily backup is idempotent");
            Check(ParkingData.BackupAlerts().Count==4,"no duplicate backup notification on repeated run");
            var latestBackup=backupAlerts.First();ParkingData.ReadBackupAlerts(latestBackup.AuditId);Check(ParkingData.BackupAlerts().Single(n=>n.AuditId==latestBackup.AuditId).Read,"backup notification read state saved");
            Role(2,op);Reject(()=>ParkingData.BackupAlerts(),"operator cannot read backup notifications");Reject(()=>ParkingData.ReadBackupAlerts(),"operator cannot mark backup notifications");
            Role(3,guest);Reject(()=>ParkingData.BackupAlerts(),"guest cannot read backup notifications");Role(1,admin);
            var backup=Path.Combine(output,"test_"+Guid.NewGuid().ToString("N")+".bak");ParkingData.Backup(backup);Check(File.Exists(backup)&&new FileInfo(backup).Length>0,"SQL backup created");
            var restored=ParkingData.RestoreBackup(backup);Check(restored.StartsWith("ParkingApp_Check_Restored_"),"backup restored into separate test database");
            var cs=new SqlConnectionStringBuilder(AppSession.ConnectionString){InitialCatalog=restored};using var c=new SqlConnection(cs.ConnectionString);c.Open();using var cmd=new SqlCommand("SELECT COUNT(*) FROM Payments WHERE Amount=180",c);Check((int)cmd.ExecuteScalar()! == 1,"restored database contains payment history");
        }
        Role(2,op);
        Reject(()=>ParkingData.Complete(quote,"Карта"),"duplicate payment");
        Role(3,guest);ParkingData.Request(2,"М456ОР56","+79990000000");
        Role(2,op);ParkingData.Start(vehicle2,3,2); // demo active session for screenshot
        if(args.Length>1)
        {
            CaptureAll(args[1]);
        }
        Console.WriteLine($"All {count} checks passed.");
    }
    static void CaptureAll(string path){
            int admin=Id("SELECT Id FROM Users WHERE RoleId=1"),op=Id("SELECT Id FROM Users WHERE RoleId=2"),guest=Id("SELECT Id FROM Users WHERE Login=N'demo-guest'"); App.SkipStartupWindow=true;var app=new App();app.InitializeComponent();app.ShutdownMode=ShutdownMode.OnExplicitShutdown;Theme.Apply(false);
            Directory.CreateDirectory(path);
            Capture(new LoginWindow(),"01-login",path);
            Role(3,guest);Capture(new MainWindow(),"02-spots",path);
            Capture(new BookingWindow(1),"03-booking",path);
            Role(2,op);Capture(Host(new RequestsPage()),"04-requests",path);
            Capture(Host(new SessionsPage()),"05-sessions",path);
            Capture(Host(new SessionsPage(),930),"05-sessions-desktop",path);
            Capture(Host(new DirectoryPage()),"06-directory",path);
            Role(1,admin);Capture(new MainWindow(),"07-admin-desktop",path);var mobileAdmin=new MainWindow();mobileAdmin.ApplyLayout(false);Capture(mobileAdmin,"07-admin",path);
            CaptureDialog(ExtendedUi.ShowReports,"08-reports",path);
            CaptureDialog(ExtendedUi.ShowAudit,"09-audit",path);
            CaptureDialog(()=>ExtendedUi.ShowReceipt(Id("SELECT TOP 1 SessionId FROM Payments ORDER BY Id DESC")),"10-receipt",path);
            CaptureDialog(ExtendedUi.ShowBackups,"11-backups",path);
            CaptureDialog(()=>Ui.ShowSessionDetails(ParkingData.SessionDetails(Id("SELECT TOP 1 Id FROM ParkingSessions WHERE Status=N'Активна'")),()=>{}),"session-opened-from-alert",path);
            CaptureDialog(()=>EmailUi.ShowReset("demo-guest",_=>{}),"email-recovery",path);
            var notificationOwner=new MainWindow();notificationOwner.Show();notificationOwner.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
            CaptureDialog(()=>((Button)notificationOwner.FindName("BtnNotifications")).RaiseEvent(new RoutedEventArgs(Button.ClickEvent)),"notification-center",path,"Уведомления");notificationOwner.Close();
            Theme.Apply(true);var login=new LoginWindow();((TextBox)login.FindName("TxtLogin")).Text="example-login";((PasswordBox)login.FindName("TxtPassword")).Password="Example123";
            Capture(login,"12-dark-login",path);var darkAdmin=new MainWindow();darkAdmin.ApplyLayout(false);Capture(darkAdmin,"13-dark-admin",path);Role(3,guest);Capture(new MainWindow(),"14-dark-map",path);Theme.Apply(false);
            app.Shutdown();
    }
    static Window Host(Page page,double width=430)=>new Window{Width=width,Height=820,Content=new Frame{Content=page,NavigationUIVisibility=System.Windows.Navigation.NavigationUIVisibility.Hidden}};
    static void Capture(Window w,string name,string path)
    {
        w.WindowStartupLocation=WindowStartupLocation.Manual;w.Left=20;w.Top=20;w.ShowInTaskbar=false;w.Show();
        w.Dispatcher.Invoke(()=>{},DispatcherPriority.ApplicationIdle);
        Render(w,name,path);w.Close();
    }
    static void CaptureDialog(Action show,string name,string path,string? expectedTitle=null)
    {
        Exception? failure=null;
        var timer=new DispatcherTimer(DispatcherPriority.ApplicationIdle){Interval=TimeSpan.FromMilliseconds(200)};
        timer.Tick+=(_,_)=>{
            var w=Application.Current.Windows.OfType<Window>().LastOrDefault(x=>x.IsVisible&&(expectedTitle==null||x.Title==expectedTitle));
            if(w==null)return;timer.Stop();
            try{Render(w,name,path);}catch(Exception ex){failure=ex;}finally{w.Close();}
        };timer.Start();
        show();if(failure!=null)throw failure;
        timer.Stop();
    }
    static void Render(Window w,string name,string path)
    {
        w.UpdateLayout();
        var content=(FrameworkElement)w.Content;
        var rtb=new RenderTargetBitmap((int)Math.Ceiling(content.ActualWidth),(int)Math.Ceiling(content.ActualHeight),96,96,PixelFormats.Pbgra32);rtb.Render(content);
        var composed=new RenderTargetBitmap(rtb.PixelWidth,rtb.PixelHeight,96,96,PixelFormats.Pbgra32); var visual=new DrawingVisual(); using(var dc=visual.RenderOpen()){dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(243,245,248)),null,new Rect(0,0,rtb.PixelWidth,rtb.PixelHeight));dc.DrawImage(rtb,new Rect(0,0,rtb.PixelWidth,rtb.PixelHeight));}composed.Render(visual);
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(composed));using var f=File.Create(Path.Combine(path,name+".png"));png.Save(f);
    }
}
