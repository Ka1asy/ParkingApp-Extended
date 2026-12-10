using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
namespace ParkingApp;
public partial class SessionsPage:Page
{
    readonly DispatcherTimer clock=new(){Interval=TimeSpan.FromSeconds(1)};
    readonly List<(ParkingData.LiveSession Session,TextBlock Text)> timers=new();
    string searchText="";
    public SessionsPage(){InitializeComponent();clock.Tick+=(_,_)=>UpdateTimers();Loaded+=(_,_)=>clock.Start();Unloaded+=(_,_)=>clock.Stop();Ui.Run(Refresh);}
    void UpdateTimers(){var now=DateTime.Now;foreach(var (s,txt) in timers){var d=now<s.Started?TimeSpan.Zero:now-s.Started;txt.Text=$"{(int)d.TotalHours:00}:{d.Minutes:00}:{d.Seconds:00}  ·  {s.Price(now):N2} ₽";}}
    void Refresh(){
        Layout.Children.Clear(); timers.Clear();
        Layout.Children.Add(Ui.Heading("Парковочные сессии"));
        var p=new StackPanel();p.Children.Add(Ui.Heading("Оформление заезда"));
        p.Children.Add(Ui.Label("Автомобиль"));var v=Ui.Combo(ParkingData.Vehicles());p.Children.Add(v);
        p.Children.Add(Ui.Label("Парковочное место"));var s=Ui.Combo(ParkingData.AvailableSpots());p.Children.Add(s);
        p.Children.Add(Ui.Label("Тариф"));var t=Ui.Combo(ParkingData.Tariffs());p.Children.Add(t);
        p.Children.Add(Ui.Button("Открыть сессию",()=>{ParkingData.Start(Ui.Selected(v),Ui.Selected(s),Ui.Selected(t));Ui.Notify("Заезд оформлен.");Refresh();}));
        Layout.Children.Add(Ui.Card(p));
        Layout.Children.Add(Ui.Heading("Активные сессии"));
        var search=new TextBox{Text=searchText,ToolTip="Поиск по госномеру или месту"};Layout.Children.Add(search);
        Layout.Children.Add(Ui.Button("Обновить сессии",Refresh,"Secondary"));
        Layout.Children.Add(Ui.Button("История оплат и чеки",ExtendedUi.ShowReceipts,"Secondary"));
        var items=new StackPanel{Margin=new Thickness(0,8,0,0)};Layout.Children.Add(items);var rows=ParkingData.LiveSessions();
        void Filter(){searchText=search.Text;items.Children.Clear();timers.Clear();var found=rows.Where(r=>r.Plate.Contains(searchText.Trim(),StringComparison.CurrentCultureIgnoreCase)||r.Spot.Contains(searchText.Trim(),StringComparison.CurrentCultureIgnoreCase)).ToList();
            if(found.Count==0)items.Children.Add(Ui.Label("Нет подходящих активных сессий."));
            foreach(var row in found){var item=new StackPanel();item.Children.Add(Ui.Label($"{row.Plate} · место {row.Spot}"));item.Children.Add(new TextBlock{ Style=(Style)Application.Current.FindResource("BodyText"),Text=$"Заезд: {row.Started:g}",TextWrapping=TextWrapping.Wrap});
                var display=new TextBlock{ Style=(Style)Application.Current.FindResource("BodyText"),FontSize=20,FontWeight=FontWeights.Bold,Margin=new Thickness(0,8,0,8)};timers.Add((row,display));item.Children.Add(display);
                item.Children.Add(new TextBlock{Text="Текущая расчётная стоимость",Style=(Style)Application.Current.FindResource("Caption")});
                item.Children.Add(Ui.Button("Рассчитать и оформить выезд",()=>Ui.Payment(row.Id,Refresh),"Secondary"));items.Children.Add(Ui.Card(item));}
            UpdateTimers();
        }
        search.TextChanged+=(_,_)=>Filter();Filter();
    }
}
