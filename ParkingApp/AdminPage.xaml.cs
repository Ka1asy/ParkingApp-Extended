using System.Windows;
using System.Windows.Controls;
using System.Data;
namespace ParkingApp;
public partial class AdminPage:Page
{
    public AdminPage(){InitializeComponent();SizeChanged+=(_,_)=>{ActionsGrid.Columns=SummaryGrid.Columns=ActualWidth>=720?2:1;};Ui.Run(LoadRevenue);}
    private void BtnReports_Click(object sender,RoutedEventArgs e)=>Ui.Run(ExtendedUi.ShowReports);
    private void BtnAudit_Click(object sender,RoutedEventArgs e)=>Ui.Run(ExtendedUi.ShowAudit);
    private void BtnBackup_Click(object sender,RoutedEventArgs e)=>Ui.Run(ExtendedUi.ShowBackups);
    private void BtnAccounts_Click(object sender,RoutedEventArgs e)=>Ui.Run(()=>Ui.Form("Операторы",(p,w)=>{
        void Refresh()
        {
            p.Children.Clear();
            p.Children.Add(new TextBlock { Style=(Style)Application.Current.FindResource("BodyText"),Text="У каждого сотрудника собственный логин. Администратор может создать аккаунт и изменить пароль оператора.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,0,0,10)});
            p.Children.Add(Ui.Button("+  Создать оператора",()=>Ui.Form("Новый оператор",(form,dialog)=>{
                var name=Ui.Field(form,"ФИО сотрудника"); var login=Ui.Field(form,"Логин");
                var pass=Ui.PasswordField(form,"Пароль (от 8 символов)"); var repeat=Ui.PasswordField(form,"Повторите пароль");
                form.Children.Add(Ui.Button("Создать аккаунт",()=>{
                    if(pass.Password!=repeat.Password)throw new ArgumentException("Пароли не совпадают.");
                    var code=ParkingData.CreateOperator(name.Text,login.Text,pass.Password); dialog.Close();
                    Refresh(); Ui.RecoveryCode(code,$"Аккаунт оператора {login.Text.Trim()} создан. Передайте сотруднику код лично.");
                }));
                form.Children.Add(Ui.Button("Отмена",()=>dialog.Close(),"Secondary"));
            })));
            var operators=ParkingData.OperatorAccounts();
            p.Children.Add(Ui.Label($"Операторов: {operators.Count}"));
            foreach(var row in operators)
            {
                var item=new StackPanel(); item.Children.Add(Ui.Label(row.Label));
                item.Children.Add(new TextBlock { Style=(Style)Application.Current.FindResource("BodyText"),Text=row.Blocked?"Заблокирован":"Активен",TextWrapping=TextWrapping.Wrap});
                item.Children.Add(Ui.Button(row.Blocked?"Разблокировать":"Заблокировать",()=>{
                    if(Ui.Confirm(row.Blocked?"Разблокировать оператора?":"Заблокировать аккаунт оператора?")){ParkingData.SetOperatorBlocked(row.Id,!row.Blocked);Refresh();}
                },row.Blocked?"Secondary":"Danger"));
                item.Children.Add(Ui.Button("Сбросить пароль",()=>Ui.Form("Сброс пароля оператора",(form,dialog)=>{
                    form.Children.Add(new TextBlock { Style=(Style)Application.Current.FindResource("BodyText"),Text=row.Label,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});
                    var pass=Ui.PasswordField(form,"Новый пароль (от 8 символов)");var repeat=Ui.PasswordField(form,"Повторите пароль");
                    form.Children.Add(Ui.Button("Установить новый пароль",()=>{
                        if(pass.Password!=repeat.Password)throw new ArgumentException("Пароли не совпадают.");
                        var code=ParkingData.ResetOperatorPassword(row.Id,pass.Password);dialog.Close();
                        Ui.RecoveryCode(code,"Пароль оператора изменён. Передайте новый код сотруднику лично.");
                    }));
                    form.Children.Add(Ui.Button("Отмена",()=>dialog.Close(),"Secondary"));
                }),"Secondary"));
                p.Children.Add(Ui.Card(item));
            }
        }
        Refresh();
    }));
    void LoadRevenue(){
        if(AppSession.RoleId!=1)return;
        var report=ParkingData.Read(@"SELECT
            (SELECT ISNULL(SUM(Amount),0) FROM Payments WHERE Status=N'Оплачено') Revenue,
            (SELECT COUNT(*) FROM ParkingSpots) Total,
            (SELECT COUNT(*) FROM ParkingSpots WHERE Status=N'Свободно') Free,
            (SELECT COUNT(*) FROM ParkingSpots WHERE Status=N'Занято') Occupied,
            (SELECT COUNT(*) FROM ParkingSpots WHERE Status=N'Зарезервировано') Reserved,
            (SELECT COUNT(*) FROM ParkingSessions WHERE Status=N'Активна') Active,
            (SELECT ISNULL(SUM(Amount),0) FROM Payments WHERE Status=N'Оплачено' AND PayDate>=CAST(GETDATE() AS date)) Today").Rows[0];
        TxtTotalRevenue.Text=$"{report["Revenue"]:N2} ₽";
        TxtSummary.Text=$"Всего мест: {report["Total"]}\nСвободно: {report["Free"]}\nЗанято: {report["Occupied"]}\nРезерв: {report["Reserved"]}\nАктивных сессий: {report["Active"]}\nВыручка сегодня: {report["Today"]:N2} ₽";
        var payments=ParkingData.Read(@"SELECT TOP 50 p.PayDate,v.PlateNumber,p.Amount,p.PayMethod FROM Payments p JOIN ParkingSessions s ON s.Id=p.SessionId JOIN Vehicles v ON v.Id=s.VehicleId ORDER BY p.PayDate DESC");
        PaymentList.ItemsSource=payments.Rows.Cast<DataRow>().Select(r=>$"{r["PayDate"]:g} · {r["PlateNumber"]}\n{r["Amount"]:N2} ₽ · {r["PayMethod"]}").ToList();
    }
}
