using System.Data;
using System.Windows;
using System.Windows.Controls;

namespace ParkingApp;

public sealed class DirectoryPage : Page
{
    readonly StackPanel content=new();
    readonly TextBox search=new();
    readonly ComboBox section=new();
    public DirectoryPage(bool tariff=false)
    {
        var grid=new Grid{Margin=new Thickness(18,20,18,8)};grid.SetResourceReference(Grid.BackgroundProperty,"CanvasBrush");
        grid.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
        grid.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
        var top=new StackPanel();
        top.Children.Add(Ui.Heading("Справочники"));
        section.ItemsSource=AppSession.RoleId==1?new[]{"Клиенты","Автомобили","Тарифы"}:new[]{"Клиенты","Автомобили"};
        section.Height=44;section.SelectedIndex=tariff&&AppSession.RoleId==1?2:0;
        top.Children.Add(section);top.Children.Add(Ui.Label("Поиск по названию или номеру"));top.Children.Add(search);
        top.Children.Add(Ui.Button("＋ Добавить запись",()=>Edit(null)));
        var scroll=new ScrollViewer{Content=content,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Margin=new Thickness(0,12,0,0)};
        Grid.SetRow(scroll,1);grid.Children.Add(top);grid.Children.Add(scroll);Content=grid;
        section.SelectionChanged+=(_,_)=>Ui.Run(Load);search.TextChanged+=(_,_)=>Ui.Run(Load);
        Ui.Run(Load);
    }
    void Load()
    {
        if(AppSession.RoleId is not (1 or 2))return;
        content.Children.Clear(); string term="%"+search.Text.Trim()+"%";
        var tables=section.SelectedIndex switch {
            0=>ParkingData.Read("SELECT Id,FullName,Phone,Discount FROM Clients WHERE FullName LIKE @q OR Phone LIKE @q ORDER BY FullName",("@q",term)),
            1=>ParkingData.Read("SELECT v.Id,v.ClientId,v.PlateNumber,v.Brand,v.Model,c.FullName FROM Vehicles v JOIN Clients c ON c.Id=v.ClientId WHERE v.PlateNumber LIKE @q OR c.FullName LIKE @q OR v.Brand LIKE @q OR v.Model LIKE @q ORDER BY v.PlateNumber",("@q",term)),
            _=>ParkingData.Read("SELECT Id,Name,HourPrice,DayPrice,GraceMinutes FROM Tariffs WHERE Name LIKE @q ORDER BY Name",("@q",term))
        };
        foreach(DataRowView row in tables.DefaultView)
        {
            var p=new StackPanel();
            string title=Ui.Text(row,section.SelectedIndex==0?"FullName":section.SelectedIndex==1?"PlateNumber":"Name");
            p.Children.Add(new TextBlock{ Style=(Style)Application.Current.FindResource("BodyText"),Text=title,FontSize=17,FontWeight=FontWeights.Bold,TextWrapping=TextWrapping.Wrap});
            string detail=section.SelectedIndex switch {
                0=>$"Тел.: {Ui.Text(row,"Phone")} · скидка {row["Discount"]}%",
                1=>$"{Ui.Text(row,"Brand")} {Ui.Text(row,"Model")}\nВладелец: {row["FullName"]}",
                _=>$"{row["HourPrice"]} ₽/ч · {row["DayPrice"]} ₽/сутки\nЛьготное время: {row["GraceMinutes"]} мин"
            };
            p.Children.Add(new TextBlock{Text=detail,Style=(Style)Application.Current.FindResource("Caption"),Margin=new Thickness(0,4,0,8)});
            p.Children.Add(Ui.Button("Редактировать",()=>Edit(row),"Secondary"));
            content.Children.Add(Ui.Card(p));
        }
        if(tables.Rows.Count==0)content.Children.Add(Ui.Label("Записи не найдены."));
    }
    void Edit(DataRowView? row)
    {
        int? id=row==null?null:(int)row["Id"]; var index=section.SelectedIndex;
        Ui.Form(id.HasValue?"Редактирование":"Новая запись",(p,w)=>{
            if(index==0){
                var n=Ui.Field(p,"ФИО",Ui.Text(row,"FullName"));var ph=Ui.Field(p,"Телефон",Ui.Text(row,"Phone"));var d=Ui.Field(p,"Скидка, %",row==null?"0":Ui.Text(row,"Discount"));
                p.Children.Add(Ui.Button("Сохранить",()=>{ParkingData.SaveClient(id,n.Text,ph.Text,Ui.Integer(d.Text));w.Close();Load();}));
            }else if(index==1){
                p.Children.Add(Ui.Label("Владелец"));var client=Ui.Combo(ParkingData.Clients(),row==null?null:(int)row["ClientId"]);p.Children.Add(client);
                var number=Ui.Field(p,"Госномер",Ui.Text(row,"PlateNumber"));var brand=Ui.Field(p,"Марка",Ui.Text(row,"Brand"));var model=Ui.Field(p,"Модель",Ui.Text(row,"Model"));
                p.Children.Add(Ui.Button("Сохранить",()=>{ParkingData.SaveVehicle(id,Ui.Selected(client),number.Text,brand.Text,model.Text);w.Close();Load();}));
            }else{
                var n=Ui.Field(p,"Название",Ui.Text(row,"Name"));var h=Ui.Field(p,"Цена в час, ₽",Ui.Text(row,"HourPrice"));var d=Ui.Field(p,"Цена в сутки, ₽",Ui.Text(row,"DayPrice"));var g=Ui.Field(p,"Бесплатные минуты",row==null?"0":Ui.Text(row,"GraceMinutes"));
                p.Children.Add(Ui.Button("Сохранить",()=>{ParkingData.SaveTariff(id,n.Text,Ui.Money(h.Text),Ui.Money(d.Text),Ui.Integer(g.Text));w.Close();Load();}));
            }
        });
    }
}
