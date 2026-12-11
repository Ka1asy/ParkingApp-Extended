using System.Data;
using System.Text.Json;

namespace ParkingApp;
internal static class WireJson { internal static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web); }
internal record WireLogin(int Id,string Name,int Role,string? Recovery,string? Token);
internal record WireColumn(string Name,string Type);
internal record WireTable(WireColumn[] Columns,JsonElement[][] Rows)
{
    static Type Resolve(string type) => type switch { "Int32"=>typeof(int),"Int64"=>typeof(long),"Decimal"=>typeof(decimal),"Boolean"=>typeof(bool),"DateTime"=>typeof(DateTime),"String"=>typeof(string),"Double"=>typeof(double),"Int16"=>typeof(short),"Byte"=>typeof(byte),_=>throw new InvalidOperationException("Unsupported table type") };
    public static WireTable From(DataTable table)=>new(table.Columns.Cast<DataColumn>().Select(c=>new WireColumn(c.ColumnName,c.DataType.Name)).ToArray(), table.Rows.Cast<DataRow>().Select(r=>r.ItemArray.Select(v=>JsonSerializer.SerializeToElement(v is DBNull?null:v,WireJson.Options)).ToArray()).ToArray());
    public DataTable ToTable(){var table=new DataTable();foreach(var c in Columns)table.Columns.Add(c.Name,Resolve(c.Type));foreach(var row in Rows){var values=row.Select((v,i)=>v.ValueKind==JsonValueKind.Null?DBNull.Value:v.Deserialize(Resolve(Columns[i].Type),WireJson.Options)??DBNull.Value).ToArray();table.Rows.Add(values);}return table;}
}
