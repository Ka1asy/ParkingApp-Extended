using System.Windows;
using System.Windows.Controls;
using System.Data;
namespace ParkingApp;
public partial class RequestsPage : Page
{
    public record RequestItem(int Id,string Info,string Phone);
    public RequestsPage(){InitializeComponent();Ui.Run(LoadData);}
    private void LoadData(){
        if(AppSession.RoleId is not (1 or 2))return;
        var rows=ParkingClient.PendingRequests();
        LvRequests.ItemsSource=rows.Rows.Cast<DataRow>().Select(r=>new RequestItem((int)r["Id"],$"Место: {r["Number"]} | Авто: {r["PlateNumber"]}",$"Тел.: {r["Phone"]} · срок {r["PlannedMinutes"]} мин")).ToList();
    }
    private void BtnApprove_Click(object sender,RoutedEventArgs e)=>Ui.Run(()=>{ParkingClient.ProcessRequest(Ui.Id(sender),true);LoadData();});
    private void BtnReject_Click(object sender,RoutedEventArgs e)=>Ui.Run(()=>{ParkingClient.ProcessRequest(Ui.Id(sender),false);LoadData();});
}
