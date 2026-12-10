using System.Windows;
using System.Windows.Controls;
using System.Data;
using System.Windows.Media;
namespace ParkingApp;
public partial class SpotsPage:Page
{
    public record SpotItem(int Id,string Number,string SpotType,string Status,string Zone,Visibility BtnRequestVisibility,Visibility BtnFreeVisibility,Visibility BtnDeleteVisibility,Visibility BtnEditVisibility);
    List<SpotItem> spots=new(); bool loading;
    public SpotsPage(){InitializeComponent();BtnAdd.Visibility=AppSession.RoleId==1?Visibility.Visible:Visibility.Collapsed;
        StatusFilter.ItemsSource=new[]{"Все статусы","Свободно","Занято","Зарезервировано"};StatusFilter.SelectedIndex=0;
        TxtSpotSearch.TextChanged+=(_,_)=>Filter();StatusFilter.SelectionChanged+=(_,_)=>Filter();ZoneFilter.SelectionChanged+=(_,_)=>Filter();
        Ui.Run(LoadData);ShowMap(true);
    }
    private void LoadData(){
        var rows=ParkingData.Read("SELECT Id,Number,SpotType,Status,Zone FROM ParkingSpots ORDER BY Number");
        var list=rows.Rows.Cast<DataRow>().Select(r=>{
            string s=(string)r["Status"];bool staff=AppSession.RoleId is 1 or 2;
            return new SpotItem((int)r["Id"],(string)r["Number"],(string)r["SpotType"],s,Convert.ToString(r["Zone"])??"",
                Visible(AppSession.RoleId==3&&s=="Свободно"),Visible(staff&&s is "Занято" or "Зарезервировано"),Visible(AppSession.RoleId==1&&s=="Свободно"),Visible(AppSession.RoleId==1));
        }).ToList();
        spots=list;loading=true;var previous=ZoneFilter.SelectedItem as string;
        var zones=new[]{"Все зоны"}.Concat(spots.Select(s=>string.IsNullOrWhiteSpace(s.Zone)?"Без зоны":s.Zone).Distinct().OrderBy(z=>z)).ToArray();
        ZoneFilter.ItemsSource=zones;ZoneFilter.SelectedItem=zones.Contains(previous)?previous:zones[0];loading=false;Filter();
    }
    void Filter()
    {
        if(loading)return;var term=TxtSpotSearch.Text.Trim();var status=StatusFilter.SelectedItem as string;var zone=ZoneFilter.SelectedItem as string;
        var found=spots.Where(s=>(status==null||status=="Все статусы"||s.Status==status)&&(zone==null||zone=="Все зоны"||(string.IsNullOrWhiteSpace(s.Zone)?"Без зоны":s.Zone)==zone)&&new[]{s.Number,s.Zone,s.SpotType}.Any(x=>x.Contains(term,StringComparison.CurrentCultureIgnoreCase))).ToList();
        LvSpots.ItemsSource=found;MapPanel.Children.Clear();MapPanel.Children.Add(Ui.Label($"Найдено мест: {found.Count}"));
        foreach(var group in found.GroupBy(s=>string.IsNullOrWhiteSpace(s.Zone)?"Без зоны":s.Zone)){
            var zonePanel=new StackPanel();zonePanel.Children.Add(Ui.Heading("Зона: "+group.Key));var wrap=new WrapPanel();
            foreach(var s in group){var tile=new StackPanel();tile.Children.Add(new TextBlock{Text=s.Number,FontSize=19,FontWeight=FontWeights.Bold,HorizontalAlignment=HorizontalAlignment.Center});tile.Children.Add(new TextBlock{Text=s.Status=="Зарезервировано"?"Резерв":s.Status,FontSize=11,HorizontalAlignment=HorizontalAlignment.Center});
                var button=Ui.Button("",()=>MapDetail(s));button.Content=tile;button.Width=94;button.Height=69;button.Margin=new Thickness(3);button.Padding=new Thickness(4);button.ToolTip=$"{s.Number} · {s.SpotType} · {s.Status}";
                (string bg,string fg)=s.Status switch {"Занято"=>("#475569","#FFFFFF"),"Зарезервировано"=>("#FEF0C7","#854D0E"),_=>("#D1FAE5","#166534")};
                button.Background=(Brush)new BrushConverter().ConvertFromString(bg)!;button.Foreground=(Brush)new BrushConverter().ConvertFromString(fg)!;wrap.Children.Add(button);
            }
            zonePanel.Children.Add(wrap);MapPanel.Children.Add(Ui.Card(zonePanel));
        }
        if(found.Count==0)MapPanel.Children.Add(Ui.Label("Места не найдены."));
    }
    void ShowMap(bool map){MapScroll.Visibility=map?Visibility.Visible:Visibility.Collapsed;LvSpots.Visibility=map?Visibility.Collapsed:Visibility.Visible;}
    private void BtnMap_Click(object sender,RoutedEventArgs e)=>ShowMap(true);
    private void BtnList_Click(object sender,RoutedEventArgs e)=>ShowMap(false);
    private void BtnRefresh_Click(object sender,RoutedEventArgs e)=>Ui.Run(LoadData);
    void MapDetail(SpotItem s)=>Ui.Form($"Место {s.Number}",(p,w)=>{
        p.Children.Add(Ui.Label($"{s.SpotType} · {s.Zone}\nСтатус: {s.Status}"));
        if(s.BtnRequestVisibility==Visibility.Visible)p.Children.Add(Ui.Button("Забронировать",()=>{w.Close();RequestSpot(s.Id);}));
        if(s.BtnFreeVisibility==Visibility.Visible)p.Children.Add(Ui.Button("Освободить",()=>{w.Close();FreeSpot(s.Id);}));
        if(s.BtnEditVisibility==Visibility.Visible)p.Children.Add(Ui.Button("Изменить",()=>{w.Close();Edit(s.Id);},"Secondary"));
        if(s.BtnDeleteVisibility==Visibility.Visible)p.Children.Add(Ui.Button("Удалить",()=>{w.Close();DeleteSpot(s.Id);},"Danger"));
        p.Children.Add(Ui.Button("Закрыть",()=>w.Close(),"Secondary"));
    });
    static Visibility Visible(bool value)=>value?Visibility.Visible:Visibility.Collapsed;
    private void BtnRequestSpot_Click(object sender,RoutedEventArgs e)=>Ui.Run(()=>RequestSpot(Ui.Id(sender)));
    void RequestSpot(int id){new BookingWindow(id).ShowDialog();LoadData();}
    private void BtnFreeSpot_Click(object sender,RoutedEventArgs e)=>Ui.Run(()=>FreeSpot(Ui.Id(sender)));
    void FreeSpot(int id){
        var table=ParkingData.Read("SELECT Status FROM ParkingSpots WHERE Id=@id",("@id",id));
        if(table.Rows.Count==0)return;
        if((string)table.Rows[0]["Status"]=="Зарезервировано"){if(Ui.Confirm("Отменить бронирование?")){ParkingData.CancelReservation(id);LoadData();}return;}
        var active=ParkingData.Read("SELECT Id FROM ParkingSessions WHERE SpotId=@id AND Status=N'Активна'",("@id",id));
        if(active.Rows.Count!=1)throw new InvalidOperationException("Для места нет единственной активной сессии. Проверьте данные.");
        Ui.Payment((int)active.Rows[0]["Id"],LoadData);
    }
    private void BtnDeleteSpot_Click(object sender,RoutedEventArgs e)=>Ui.Run(()=>DeleteSpot(Ui.Id(sender)));
    void DeleteSpot(int id){if(Ui.Confirm("Удалить свободное место?")){ParkingData.DeleteSpot(id);LoadData();}}
    private void BtnAdd_Click(object sender,RoutedEventArgs e)=>Ui.Run(()=>Edit(null));
    private void BtnEdit_Click(object sender,RoutedEventArgs e)=>Ui.Run(()=>Edit(Ui.Id(sender)));
    void Edit(int? id){
        DataRowView? row=id.HasValue?ParkingData.Read("SELECT Number,SpotType,Zone FROM ParkingSpots WHERE Id=@id",("@id",id)).DefaultView.Cast<DataRowView>().FirstOrDefault():null;
        Ui.Form(id.HasValue?"Изменить место":"Добавить место",(p,w)=>{
            var num=Ui.Field(p,"Номер",Ui.Text(row,"Number"));var type=Ui.Field(p,"Тип",Ui.Text(row,"SpotType"));var zone=Ui.Field(p,"Зона",Ui.Text(row,"Zone"));
            p.Children.Add(Ui.Button("Сохранить",()=>{ParkingData.SaveSpot(id,num.Text,type.Text,zone.Text);w.Close();LoadData();}));
        });
    }
}
