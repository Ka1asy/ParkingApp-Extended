using Microsoft.Win32;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace ParkingApp;

internal static class ExtendedUi
{
    static TextBlock Caption(string text)=>new(){Text=text,TextWrapping=TextWrapping.Wrap,Style=(Style)Application.Current.FindResource("Caption"),Margin=new Thickness(0,3,0,8)};
    static Brush BrushOf(string hex)=>(Brush)new BrushConverter().ConvertFromString(hex)!;
    public static void ShowReports()=>Ui.Form("Отчёты и статистика",(p,w)=>{
        var period=new ComboBox {ItemsSource=new[]{"По дням · 14 дней","По месяцам · 12 месяцев","По годам · 5 лет"},SelectedIndex=0,Height=44};p.Children.Add(period);
        var charts=new StackPanel {Margin=new Thickness(0,12,0,0)};p.Children.Add(charts);
        string Current()=>period.SelectedIndex==0?"day":period.SelectedIndex==1?"month":"year";
        List<ParkingData.ReportRow> rows=new();
        void Refresh(){
            rows=ParkingClient.Report(Current());charts.Children.Clear();
            var summary=new StackPanel();summary.Children.Add(Ui.Heading($"{rows.Sum(r=>r.Revenue):N2} ₽"));
            summary.Children.Add(Caption($"Заездов: {rows.Sum(r=>r.Visits)} · Оплат: {rows.Sum(r=>r.Payments)}"));charts.Children.Add(Ui.Card(summary));
            charts.Children.Add(Ui.Button("Экспорт в Excel (.xlsx)",()=>{
                var dialog=new SaveFileDialog {Filter="Книга Excel (*.xlsx)|*.xlsx",FileName=$"ParkingApp_{Current()}_{ParkingClock.Today:yyyyMMdd}.xlsx",DefaultExt="xlsx"};
                if(dialog.ShowDialog(w)==true){ReportFiles.Excel(dialog.FileName,rows,Current());Ui.Notify("Отчёт сохранён.");}
            }));
            charts.Children.Add(Caption("Синий — выручка, зелёный — количество заездов. Пустые периоды также показаны."));
            var maxRevenue=Math.Max(1,rows.Max(r=>(double)r.Revenue));var maxVisits=Math.Max(1,rows.Max(r=>r.Visits));
            foreach(var r in rows.AsEnumerable().Reverse()){
                var card=new StackPanel(); card.Children.Add(Ui.Label(ReportFiles.FormatPeriod(r.Period,Current())));
                card.Children.Add(Caption($"{r.Revenue:N2} ₽ · {r.Payments} оплат"));
                card.Children.Add(new ProgressBar{Height=8,Maximum=maxRevenue,Value=(double)r.Revenue,Foreground=BrushOf("#1764ED"),Margin=new Thickness(0,0,0,8)});
                card.Children.Add(Caption($"{r.Visits} заездов"));card.Children.Add(new ProgressBar{Height=8,Maximum=maxVisits,Value=r.Visits,Foreground=BrushOf("#22AE77")});
                charts.Children.Add(Ui.Card(card));
            }
        }
        period.SelectionChanged+=(_,_)=>Ui.Run(Refresh);Refresh();
    });
    public static void ShowAudit()=>Ui.Form("Журнал действий",(p,w)=>{
        var search=Ui.Field(p,"Поиск по сотруднику, действию или детали");
        var items=new StackPanel();p.Children.Add(items);
        void Refresh(){items.Children.Clear();var rows=ParkingClient.AuditHistory(search.Text);items.Children.Add(Caption($"Последние записи: {rows.Rows.Count} (до 500)"));
            foreach(DataRow r in rows.Rows){var card=new StackPanel();card.Children.Add(Ui.Label((string)r["Action"]));card.Children.Add(Caption($"{r["OccurredAt"]:dd.MM.yyyy HH:mm:ss} · {r["Actor"]}\n{r["Details"]}"));items.Children.Add(Ui.Card(card));}
        }
        search.TextChanged+=(_,_)=>Ui.Run(Refresh);Refresh();
    });
    public static void ShowReceipts()=>Ui.Form("История оплат и чеки",(p,w)=>{
        var search=Ui.Field(p,"Поиск по номеру чека или авто");var items=new StackPanel();p.Children.Add(items);var rows=ParkingClient.RecentReceipts();
        void Refresh(){items.Children.Clear();foreach(var r in rows.Where(r=>r.Label.Contains(search.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)))items.Children.Add(Ui.Button(r.Label,()=>ShowReceipt(r.Id),"Secondary"));if(items.Children.Count==0)items.Children.Add(Caption("Оплаты не найдены."));}
        search.TextChanged+=(_,_)=>Refresh();Refresh();
    });
    public static void ShowReceipt(int session)=>Ui.Form("Квитанция об оплате",(p,w)=>{
        var receipt=ParkingClient.Receipt(session);var message=ReportFiles.ReceiptText(receipt);
        p.Children.Add(new TextBlock { Style=(Style)Application.Current.FindResource("BodyText"),Text=message,TextWrapping=TextWrapping.Wrap,FontSize=15,LineHeight=24,Margin=new Thickness(0,0,0,12)});
        p.Children.Add(Ui.Button("Сохранить электронный чек",()=>{
            var dialog=new SaveFileDialog {Filter="HTML-документ (*.html)|*.html",FileName=$"ParkingApp_Receipt_{receipt.Id}.html"};if(dialog.ShowDialog(w)==true){ReportFiles.ReceiptHtml(dialog.FileName,receipt);Ui.Notify("Квитанция сохранена.");}
        }));
        p.Children.Add(Ui.Button("Распечатать / сохранить в PDF",()=>{
            var dialog=new PrintDialog();if(dialog.ShowDialog()!=true)return;
            var doc=new FlowDocument(new Paragraph(new Run(message))) {FontSize=13,PagePadding=new Thickness(30),PageWidth=dialog.PrintableAreaWidth,PageHeight=dialog.PrintableAreaHeight,ColumnWidth=Math.Max(1,dialog.PrintableAreaWidth-60)};
            dialog.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator,$"ParkingApp · Квитанция {receipt.Id}");
        },"Secondary"));
        p.Children.Add(Ui.Button("Закрыть",()=>w.Close(),"Secondary"));
    });
    public static void ShowBackups()=>Ui.Form("Резервные копии",(p,w)=>{
        if(CloudApi.Enabled){p.Children.Add(Caption("Облачная SQL-база: резервное копирование и восстановление выполняются в панели хостинга. На бесплатном тарифе ежедневные копии провайдером не включены. Локальный планировщик не копирует облачную базу."));p.Children.Add(Ui.Button("Закрыть",()=>w.Close(),"Secondary"));return;}
        p.Children.Add(Caption($"Текущая база: {ParkingData.CurrentDatabase}. Восстановление создаёт отдельную базу, не перезаписывая рабочую."));
        var automatic=new StackPanel();automatic.Children.Add(Ui.Heading("Вечернее копирование"));automatic.Children.Add(Caption("Планировщик Windows: ежедневно в 21:00. Копируется основная локальная ParkingDB даже при закрытом приложении, если пользователь вошёл в Windows. После проверки новой копии хранятся три последние автоматические копии; ручные копии не удаляются."));
        var last=Caption(BackupAutomation.LastStatus);automatic.Children.Add(last);automatic.Children.Add(Caption("Папка: "+BackupAutomation.Folder));
        automatic.Children.Add(Ui.Button("Создать автоматическую копию сейчас",()=>{if(AppSession.RoleId!=1||!ParkingClient.SessionActive())throw new InvalidOperationException("Требуется администратор.");try{BackupAutomation.RunPrimary();Ui.Notify("Резервная копия проверена.");}finally{last.Text=BackupAutomation.LastStatus;}},"Secondary"));p.Children.Add(Ui.Card(automatic));
        p.Children.Add(Ui.Button("Создать резервную копию (.bak)",()=>{
            var dialog=new SaveFileDialog {Filter="Резервная копия SQL Server (*.bak)|*.bak",FileName=$"ParkingApp_{ParkingClock.Now:yyyyMMdd_HHmmss}.bak"};
            if(dialog.ShowDialog(w)==true){ParkingData.Backup(dialog.FileName);Ui.Notify("Резервная копия создана.");}
        }));
        var list=new StackPanel();
        void Switch(string database){
            if(!Ui.Confirm($"Переключиться на базу {database}? Потребуется войти заново. Исходная база останется без изменений."))return;
            var main=Application.Current.Windows.OfType<MainWindow>().FirstOrDefault(x=>x.IsVisible);
            AppSession.SwitchDatabase(database); w.Close();
            new LoginWindow().Show();main?.Close();
        }
        void Refresh(){list.Children.Clear();if(!AppSession.CanSwitchDatabase){list.Children.Add(Caption("Переключение доступно только для локальной базы без внешней строки подключения."));return;}
            if(ParkingData.CurrentDatabase!="ParkingDB")list.Children.Add(Ui.Button("Вернуться к основной базе ParkingDB",()=>Switch("ParkingDB"),"Secondary"));
            list.Children.Add(Ui.Label("Восстановленные базы"));foreach(var db in ParkingData.RestoredDatabases()){if(db==ParkingData.CurrentDatabase)continue;list.Children.Add(new TextBlock{ Style=(Style)Application.Current.FindResource("BodyText"),Text=db,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,0)});list.Children.Add(Ui.Button("Открыть восстановленную базу",()=>Switch(db),"Secondary"));}
        }
        p.Children.Add(Ui.Button("Восстановить из копии",()=>{
            var dialog=new OpenFileDialog {Filter="Резервная копия SQL Server (*.bak)|*.bak",CheckFileExists=true};
            if(dialog.ShowDialog(w)==true && Ui.Confirm("Создать отдельную базу из выбранной копии? Рабочие данные не будут перезаписаны.")){var name=ParkingData.RestoreBackup(dialog.FileName);Refresh();Ui.Notify($"База {name} восстановлена. Её можно открыть из списка.");}
        },"Secondary"));p.Children.Add(list);Refresh();
    });
}
