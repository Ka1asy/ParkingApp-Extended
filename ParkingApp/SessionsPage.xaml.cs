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
    void UpdateTimers(){var now=ParkingClock.Now;foreach(var (s,txt) in timers){var d=now<s.Started?TimeSpan.Zero:now-s.Started;var suffix=s.ExpectedEnd is DateTime end?(now>=end?"\nПлановое время истекло":$"\nДо окончания: {Math.Ceiling((end-now).TotalMinutes):0} мин"):"";txt.Text=$"{(int)d.TotalHours:00}:{d.Minutes:00}:{d.Seconds:00}  ·  {s.Price(now):N2} ₽"+suffix;}}
    void Refresh(){
        Layout.Children.Clear(); timers.Clear();
        Layout.Children.Add(Ui.Heading("Парковочные сессии"));
        var responsive=new Grid();responsive.ColumnDefinitions.Add(new ColumnDefinition());responsive.ColumnDefinitions.Add(new ColumnDefinition());responsive.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});responsive.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        var left=new StackPanel();var right=new StackPanel();responsive.Children.Add(left);responsive.Children.Add(right);Layout.Children.Add(responsive);
        void Arrange(){bool wide=ActualWidth>=720;responsive.ColumnDefinitions[0].Width=new GridLength(wide?0.9:1,GridUnitType.Star);responsive.ColumnDefinitions[1].Width=wide?new GridLength(1.2,GridUnitType.Star):new GridLength(0);Grid.SetColumn(right,wide?1:0);Grid.SetRow(right,wide?0:1);right.Margin=wide?new Thickness(12,0,0,0):new Thickness(0,10,0,0);}
        responsive.SizeChanged+=(_,_)=>Arrange();Arrange();
        var p=new StackPanel();p.Children.Add(Ui.Heading("Оформление заезда"));
        p.Children.Add(Ui.Label("Автомобиль"));var v=Ui.Combo(ParkingClient.Vehicles());p.Children.Add(v);
        p.Children.Add(Ui.Label("Парковочное место"));var s=Ui.Combo(ParkingClient.AvailableSpots());p.Children.Add(s);
        p.Children.Add(Ui.Label("Тариф"));var t=Ui.Combo(ParkingClient.Tariffs());p.Children.Add(t);
        p.Children.Add(Ui.Label("Планируемый срок"));var duration=Ui.Combo(Ui.Durations(true),0);p.Children.Add(duration);
        p.Children.Add(Ui.Button("Открыть сессию",()=>{ParkingClient.Start(Ui.Selected(v),Ui.Selected(s),Ui.Selected(t),Ui.Selected(duration));Ui.Notify("Заезд оформлен.");Refresh();}));
        left.Children.Add(Ui.Card(p));
        right.Children.Add(Ui.Heading("Активные сессии"));
        var search=new TextBox{Text=searchText,ToolTip="Поиск по госномеру или месту"};right.Children.Add(search);
        right.Children.Add(Ui.Button("Обновить сессии",Refresh,"Secondary"));
        right.Children.Add(Ui.Button("История оплат и чеки",ExtendedUi.ShowReceipts,"Secondary"));
        var items=new StackPanel{Margin=new Thickness(0,8,0,0)};right.Children.Add(items);var rows=ParkingClient.LiveSessions();
        void Filter(){searchText=search.Text;items.Children.Clear();timers.Clear();var found=rows.Where(r=>r.Plate.Contains(searchText.Trim(),StringComparison.CurrentCultureIgnoreCase)||r.Spot.Contains(searchText.Trim(),StringComparison.CurrentCultureIgnoreCase)).ToList();
            if(found.Count==0)items.Children.Add(Ui.Label("Нет подходящих активных сессий."));
            foreach(var row in found){var item=new StackPanel();item.Children.Add(Ui.Label($"{row.Plate} · место {row.Spot}"));item.Children.Add(new TextBlock{ Style=(Style)Application.Current.FindResource("BodyText"),Text=$"Заезд: {row.Started:g}",TextWrapping=TextWrapping.Wrap});
                var display=new TextBlock{ Style=(Style)Application.Current.FindResource("BodyText"),FontSize=20,FontWeight=FontWeights.Bold,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,8)};timers.Add((row,display));item.Children.Add(display);
                item.Children.Add(new TextBlock{Text="Текущая расчётная стоимость",Style=(Style)Application.Current.FindResource("Caption")});
                item.Children.Add(Ui.Button("Рассчитать и оформить выезд",()=>Ui.Payment(row.Id,Refresh),"Secondary"));items.Children.Add(Ui.Card(item));}
            UpdateTimers();
        }
        search.TextChanged+=(_,_)=>Filter();Filter();
    }
}
