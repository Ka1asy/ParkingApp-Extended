using System.Windows;
namespace ParkingApp;
public partial class BookingWindow : Window
{
    readonly int spotId;
    public BookingWindow(int spotId){InitializeComponent();this.spotId=spotId; Ui.SetupPopup(this,"Забронировать место",(FrameworkElement)Content);}
    private void BtnSend_Click(object sender,RoutedEventArgs e)=>Ui.Run(()=>{
        ParkingData.Request(spotId,TxtPlate.Text,TxtPhone.Text);
        Ui.Notify("Заявка отправлена! Ожидайте подтверждения оператора.");Close();
    });
}
