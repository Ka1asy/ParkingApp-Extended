using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Data;

namespace ParkingApp;

internal static class Ui
{
    public static void Run(Action work)
    {
        try { work(); }
        catch (Exception ex) { Alert(ex.Message, "Ошибка", "!", "#B42335", false); }
    }
    public static object? Value(DataRowView? row, string key) => row?[key] is DBNull ? null : row?[key];
    public static string Text(DataRowView? row, string key) => Convert.ToString(Value(row,key)) ?? "";
    public static TextBlock Label(string text) => new() { Text=text, Style=(Style)Application.Current.FindResource("BodyText"), FontWeight=FontWeights.SemiBold, Margin=new Thickness(0,12,0,6), TextWrapping=TextWrapping.Wrap };
    public static Button Button(string title, Action action, string? style=null)
    {
        var b=new Button { Content=title, Margin=new Thickness(0,5,0,0) };
        if(style!=null) b.Style=(Style)Application.Current.FindResource(style);
        b.Click+=(_,_)=>Run(action); return b;
    }
    public static Button AsyncButton(string title,Func<Task> action,string? style=null)
    {
        var button=new Button {Content=title,Margin=new Thickness(0,5,0,0)};if(style!=null)button.Style=(Style)Application.Current.FindResource(style);
        button.Click+=async(_,_)=>{button.IsEnabled=false;try{await action();}catch(Exception ex){Alert(ex.Message,"Ошибка","!","#B42335",false);}finally{button.IsEnabled=true;}};return button;
    }
    public static TextBlock Heading(string title) => new() {Text=title, Style=(Style)Application.Current.FindResource("Heading"), Margin=new Thickness(0,0,0,8),TextWrapping=TextWrapping.Wrap};
    public static Border Card(UIElement content) => new() { Style=(Style)Application.Current.FindResource("Card"), Child=content, Margin=new Thickness(0,0,0,12) };
    public static ComboBox Combo(IEnumerable<ParkingData.Choice> rows,int? selected=null)
    {
        var c = new ComboBox { ItemsSource=rows, Height=44, DisplayMemberPath="Label", SelectedValuePath="Id", VerticalContentAlignment=VerticalAlignment.Center,IsTextSearchEnabled=true };
        if(selected.HasValue)c.SelectedValue=selected.Value; else c.SelectedIndex=c.Items.Count>0?0:-1;
        return c;
    }
    public static int Selected(ComboBox c) => c.SelectedValue is int id ? id : throw new InvalidOperationException("Выберите значение из списка.");
    public static List<ParkingData.Choice> Durations(bool useBooking)
    {
        var list=new List<ParkingData.Choice>();if(useBooking)list.Add(new(0,"По брони / 2 ч по умолчанию"));
        foreach(var m in new[]{15,30,60,120,180,240,360,480,720,1440})list.Add(new(m,m<60?$"{m} мин":$"{m/60} ч"));return list;
    }
    public static int Integer(string s) => int.TryParse(s,out var value) ? value : throw new ArgumentException("Введите целое число.");
    public static decimal Money(string s) => decimal.TryParse(s,out var value) ? value : throw new ArgumentException("Введите число в формате текущей системы.");
    public static int Id(object sender) => sender is Button {Tag:int id} ? id : throw new InvalidOperationException("Не удалось определить запись.");
    static SolidColorBrush Color(string hex) => (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
    internal static void SetupPopup(Window window, string title, FrameworkElement body, double width=430)
    {
        window.Content=null;
        window.Title=title;
        window.Width=width; window.Height=double.NaN; window.MinHeight=0;
        window.MaxHeight=Math.Min(760,SystemParameters.WorkArea.Height-32);
        window.SizeToContent=SizeToContent.Height;
        window.WindowStyle=WindowStyle.None; window.AllowsTransparency=true;
        window.Background=Brushes.Transparent; window.ResizeMode=ResizeMode.NoResize;
        window.ShowInTaskbar=false;
        window.Owner=Application.Current.Windows.OfType<Window>().FirstOrDefault(w=>w!=window&&w.IsActive);
        window.WindowStartupLocation=window.Owner==null?WindowStartupLocation.CenterScreen:WindowStartupLocation.CenterOwner;
        var root=new Grid { Margin=new Thickness(8) };
        root.RowDefinitions.Add(new RowDefinition {Height=GridLength.Auto});
        root.RowDefinitions.Add(new RowDefinition {Height=new GridLength(1,GridUnitType.Star)});
        var shell=new Border { BorderThickness=new Thickness(1), CornerRadius=new CornerRadius(20), Child=root };shell.SetResourceReference(Border.BackgroundProperty,"CardBrush");shell.SetResourceReference(Border.BorderBrushProperty,"LineBrush");
        var header=new Grid {Margin=new Thickness(14,18,14,12), Cursor=Cursors.SizeAll};
        header.ColumnDefinitions.Add(new ColumnDefinition {Width=new GridLength(1,GridUnitType.Star)});
        header.ColumnDefinitions.Add(new ColumnDefinition {Width=GridLength.Auto});
        var heading=Heading(title); heading.FontSize=23; heading.Margin=new Thickness(0); heading.VerticalAlignment=VerticalAlignment.Center;
        header.Children.Add(heading);
        var close=Button("×",()=>window.Close(),"Secondary"); close.Margin=new Thickness(12,0,0,0); close.Width=38; close.Height=38; close.FontSize=20; close.Padding=new Thickness(0); close.ToolTip="Закрыть";
        Grid.SetColumn(close,1); header.Children.Add(close);
        heading.MouseLeftButtonDown+=(_,e)=>{if(e.ButtonState==MouseButtonState.Pressed)window.DragMove();};
        root.Children.Add(header);
        var scroll=new ScrollViewer {Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,Margin=new Thickness(14,0,14,16),MaxHeight=Math.Max(160,window.MaxHeight-100)};
        Grid.SetRow(scroll,1);root.Children.Add(scroll);
        window.Content=shell;
        window.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){e.Handled=true;window.Close();}};
    }
    static bool Alert(string message,string title,string symbol,string hex,bool confirm)
    {
        var window=new Window();
        var panel=new StackPanel();
        var badge=new Border {Width=54,Height=54,HorizontalAlignment=HorizontalAlignment.Left,CornerRadius=new CornerRadius(15),Background=Color(hex),Margin=new Thickness(0,2,0,16),Child=new TextBlock {Text=symbol,FontSize=28,Foreground=Brushes.White,FontWeight=FontWeights.Bold,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center}};
        panel.Children.Add(badge);
        panel.Children.Add(new TextBlock { Style=(Style)Application.Current.FindResource("BodyText"),Text=message,TextWrapping=TextWrapping.Wrap,FontSize=16,LineHeight=24,Margin=new Thickness(0,0,0,20)});
        var accept=Button(confirm?"Подтвердить":"Понятно",()=>window.DialogResult=true); accept.IsDefault=true; panel.Children.Add(accept);
        if(confirm) panel.Children.Add(Button("Отмена",()=>window.DialogResult=false,"Secondary"));
        SetupPopup(window,title,panel,410);
        return window.ShowDialog()==true;
    }
    public static void Notify(string message) => Alert(message,"Готово","✓","#15803D",false);
    public static bool Confirm(string message) => Alert(message,"Подтверждение","?","#1764ED",true);
    public static void Form(string title, Action<StackPanel,Window> render)
    {
        var window=new Window();
        var panel=new StackPanel();
        SetupPopup(window,title,panel);
        render(panel,window); window.ShowDialog();
    }
    public static TextBox Field(StackPanel panel,string label,string text="")
    {
        panel.Children.Add(Label(label)); var box=new TextBox {Text=text}; panel.Children.Add(box); return box;
    }
    public static PasswordBox PasswordField(StackPanel panel,string label)
    {
        panel.Children.Add(Label(label)); var box=new PasswordBox {MaxLength=128}; panel.Children.Add(box); return box;
    }
    public static void RecoveryCode(string code,string message)
    {
        Form("Код восстановления",(p,w)=>{
            p.Children.Add(new TextBlock { Style=(Style)Application.Current.FindResource("BodyText"),Text=message+" Сохраните этот секретный код в надёжном месте. Он показывается один раз и заменяется после использования.",TextWrapping=TextWrapping.Wrap});
            var box=new TextBox {Text=code,IsReadOnly=true,FontFamily=new FontFamily("Consolas"),FontSize=13,Margin=new Thickness(0,16,0,12)};p.Children.Add(box);
            p.Children.Add(Button("Скопировать код",()=>Clipboard.SetText(code),"Secondary"));
            p.Children.Add(Button("Готово",()=>w.Close()));
        });
    }
    public static void Payment(int session,Action refresh)
    {
        var quote=ParkingClient.Quote(session);
        Form("Оформление выезда",(p,w)=>{
            var d=quote.Out-quote.In;
            p.Children.Add(new TextBlock { Style=(Style)Application.Current.FindResource("BodyText"),Text=$"{quote.Plate}\nЗаезд: {quote.In:g}\nВыезд: {quote.Out:g}\nВремя: {(int)d.TotalHours} ч {d.Minutes} мин\nТариф: {quote.Tariff}\nСкидка: {quote.Discount}%",TextWrapping=TextWrapping.Wrap,FontSize=16,LineHeight=28});
            p.Children.Add(Heading($"К оплате: {quote.Amount:N2} ₽"));
            p.Children.Add(Label("Способ оплаты"));
            var method=new ComboBox {ItemsSource=new[]{"Наличные","Карта"},SelectedIndex=0,Height=44};p.Children.Add(method);
            p.Children.Add(Button("Подтвердить оплату и выезд",()=>{ParkingClient.Complete(quote,(string)method.SelectedItem);w.Close();refresh();ExtendedUi.ShowReceipt(session);}));
            p.Children.Add(Button("Отмена",()=>w.Close(),"Secondary"));
        });
    }
    public static void ShowSessionDetails(ParkingData.SessionDetail detail,Action refresh)
    {
        Form($"Сессия №{detail.Id}",(p,w)=>{
            void Render(){
                var d=ParkingClient.SessionDetails(detail.Id);p.Children.Clear();
                p.Children.Add(Heading($"{d.Plate} · {d.Spot}"));
                var status=new TextBlock{Text=d.IsActive?"Активная сессия":"Сессия завершена",FontWeight=FontWeights.Bold,FontSize=16,Margin=new Thickness(0,0,0,10),TextWrapping=TextWrapping.Wrap};status.SetResourceReference(TextBlock.ForegroundProperty,d.IsActive?"SecondaryInk":"FreeInk");p.Children.Add(status);
                var info=new StackPanel();info.Children.Add(Label("Тариф: "+d.Tariff));info.Children.Add(Label($"Заезд: {d.Started:g}"));info.Children.Add(Label($"Плановый выезд: {d.ExpectedEnd?.ToString("g")??"Не указан"}"));
                if(d.Finished is DateTime finished)info.Children.Add(Label($"Фактический выезд: {finished:g}"));
                else if(d.ExpectedEnd is DateTime end)info.Children.Add(Label(end<=ParkingClock.Now?"Плановое время истекло":$"До окончания: {Math.Ceiling((end-ParkingClock.Now).TotalMinutes):0} мин"));
                p.Children.Add(Card(info));p.Children.Add(Heading($"{(d.IsActive?"Текущая стоимость":"Оплачено")}: {d.Amount:N2} ₽"));
                if(AppSession.RoleId is 1 or 2){
                    if(d.IsActive)p.Children.Add(Button("Оформить выезд и оплату",()=>{w.Close();Payment(d.Id,refresh);}));
                    else p.Children.Add(Button("Открыть квитанцию",()=>ExtendedUi.ShowReceipt(d.Id)));
                }
                p.Children.Add(Button("Обновить данные",Render,"Secondary"));p.Children.Add(Button("Закрыть",()=>w.Close(),"Secondary"));
            }Render();
        });
    }
}
