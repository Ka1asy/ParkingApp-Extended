using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Text;
using System.Xml;

namespace ParkingApp;

internal static class ReportFiles
{
    public static void Excel(string path,IReadOnlyList<ParkingData.ReportRow> rows,string period)
    {
        using var file=File.Create(path);using var zip=new ZipArchive(file,ZipArchiveMode.Create);
        void Entry(string name,string body){using var writer=new StreamWriter(zip.CreateEntry(name).Open(),new UTF8Encoding(false));writer.Write(body);}
        Entry("[Content_Types].xml","""
        <?xml version="1.0" encoding="UTF-8"?><Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/><Default Extension="xml" ContentType="application/xml"/><Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/><Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/><Override PartName="/xl/styles.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml"/></Types>
        """);
        Entry("_rels/.rels","""
        <?xml version="1.0" encoding="UTF-8"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/></Relationships>
        """);
        Entry("xl/workbook.xml","""
        <?xml version="1.0" encoding="UTF-8"?><workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets><sheet name="Отчёт ParkingApp" sheetId="1" r:id="rId1"/></sheets></workbook>
        """);
        Entry("xl/_rels/workbook.xml.rels","""
        <?xml version="1.0" encoding="UTF-8"?><Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships"><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/><Relationship Id="rId2" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/styles" Target="styles.xml"/></Relationships>
        """);
        Entry("xl/styles.xml","""
        <?xml version="1.0" encoding="UTF-8"?><styleSheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main"><fonts count="2"><font><sz val="11"/><name val="Calibri"/></font><font><b/><color rgb="FFFFFFFF"/><sz val="11"/><name val="Calibri"/></font></fonts><fills count="3"><fill><patternFill patternType="none"/></fill><fill><patternFill patternType="gray125"/></fill><fill><patternFill patternType="solid"><fgColor rgb="FF1764ED"/><bgColor indexed="64"/></patternFill></fill></fills><borders count="1"><border><left/><right/><top/><bottom/><diagonal/></border></borders><cellStyleXfs count="1"><xf numFmtId="0" fontId="0" fillId="0" borderId="0"/></cellStyleXfs><cellXfs count="3"><xf numFmtId="0" fontId="0" fillId="0" borderId="0" xfId="0"/><xf numFmtId="0" fontId="1" fillId="2" borderId="0" xfId="0" applyFill="1" applyFont="1"/><xf numFmtId="4" fontId="0" fillId="0" borderId="0" xfId="0" applyNumberFormat="1"/></cellXfs><cellStyles count="1"><cellStyle name="Normal" xfId="0" builtinId="0"/></cellStyles></styleSheet>
        """);
        using var stream=zip.CreateEntry("xl/worksheets/sheet1.xml").Open();
        using var xml=XmlWriter.Create(stream,new XmlWriterSettings{Encoding=new UTF8Encoding(false)});
        const string ns="http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        xml.WriteStartDocument();xml.WriteStartElement("worksheet",ns);
        xml.WriteStartElement("cols",ns);for(int i=1;i<=4;i++){xml.WriteStartElement("col",ns);xml.WriteAttributeString("min",i.ToString());xml.WriteAttributeString("max",i.ToString());xml.WriteAttributeString("width",i==1?"22":"20");xml.WriteAttributeString("customWidth","1");xml.WriteEndElement();}xml.WriteEndElement();
        xml.WriteStartElement("sheetData",ns);
        int index=1;
        void Text(string column,string value,int style=0){xml.WriteStartElement("c",ns);xml.WriteAttributeString("r",column+index);xml.WriteAttributeString("t","inlineStr");xml.WriteAttributeString("s",style.ToString());xml.WriteStartElement("is",ns);xml.WriteElementString("t",ns,value);xml.WriteEndElement();xml.WriteEndElement();}
        void Number(string column,decimal value,int style=0){xml.WriteStartElement("c",ns);xml.WriteAttributeString("r",column+index);xml.WriteAttributeString("s",style.ToString());xml.WriteElementString("v",ns,value.ToString(CultureInfo.InvariantCulture));xml.WriteEndElement();}
        void Row(Action cells){xml.WriteStartElement("row",ns);xml.WriteAttributeString("r",index.ToString());cells();xml.WriteEndElement();index++;}
        Row(()=>{Text("A","Период",1);Text("B","Выручка, ₽",1);Text("C","Заезды",1);Text("D","Оплаты",1);});
        foreach(var r in rows)Row(()=>{Text("A",FormatPeriod(r.Period,period));Number("B",r.Revenue,2);Number("C",r.Visits);Number("D",r.Payments);});
        Row(()=>{Text("A","ИТОГО",1);Number("B",rows.Sum(x=>x.Revenue),2);Number("C",rows.Sum(x=>x.Visits));Number("D",rows.Sum(x=>x.Payments));});
        xml.WriteEndElement();xml.WriteEndElement();xml.WriteEndDocument();
    }
    public static string FormatPeriod(DateTime date,string period)=>date.ToString(period=="day"?"dd.MM.yyyy":period=="month"?"MM.yyyy":"yyyy",CultureInfo.InvariantCulture);
    public static string ReceiptText(ParkingData.PaymentReceipt r)=>$"PARKINGAPP · КВИТАНЦИЯ №{r.Id}\nОплата парковочной услуги (не фискальный чек)\n\nАвтомобиль: {r.Plate}\nМесто: {r.Spot}\nЗаезд: {r.In:g}\nВыезд: {r.Out:g}\nОплата: {r.Paid:g}\nСпособ: {r.Method}\nОператор: {r.Operator}\n\nИТОГО: {r.Amount:N2} ₽\n\nСпасибо за посещение!";
    public static void ReceiptHtml(string path,ParkingData.PaymentReceipt r)
    {
        var text=WebUtility.HtmlEncode(ReceiptText(r));
        File.WriteAllText(path,$"<!doctype html><html lang='ru'><head><meta charset='utf-8'><title>ParkingApp · Квитанция {r.Id}</title><style>body{{font-family:Segoe UI,Arial,sans-serif;margin:32px;color:#162236}}main{{max-width:540px;margin:auto;border:1px solid #dbe4ef;border-radius:16px;padding:28px}}pre{{font:inherit;white-space:pre-wrap;line-height:1.6}}@media print{{main{{border:0;padding:0}}}}</style></head><body><main><pre>{text}</pre></main></body></html>",new UTF8Encoding(false));
    }
}
