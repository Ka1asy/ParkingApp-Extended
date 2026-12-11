using System.Windows;
namespace ParkingApp;
public partial class BookingWindow : Window
{
    readonly int spotId;
    public BookingWindow(int spotId){InitializeComponent();this.spotId=spotId;Duration.ItemsSource=Ui.Durations(false);Duration.DisplayMemberPath="Label";Duration.SelectedValuePath="Id";Duration.SelectedValue=120; Ui.SetupPopup(this,"Забронировать место",(FrameworkElement)Content);}
    private void BtnSend_Click(object sender,RoutedEventArgs e)=>Ui.Run(()=>{
        ParkingClient.Request(spotId,TxtPlate.Text,TxtPhone.Text,Ui.Selected(Duration));
        Ui.Notify("Заявка отправлена! Ожидайте подтверждения оператора.");Close();
    });
}
