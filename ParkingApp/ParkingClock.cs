namespace ParkingApp;
internal static class ParkingClock
{
    public static DateTime Now =>
#if CLOUD_SERVER
        DateTime.SpecifyKind(DateTime.UtcNow.AddHours(5),DateTimeKind.Unspecified);
#else
        CloudApi.Enabled?DateTime.SpecifyKind(DateTime.UtcNow.AddHours(5),DateTimeKind.Unspecified):DateTime.Now;
#endif
    public static DateTime Today=>Now.Date;
    internal static string Sql(string value)=>
#if CLOUD_SERVER
        value.Replace("GETDATE()","DATEADD(hour,5,SYSUTCDATETIME())",StringComparison.OrdinalIgnoreCase).Replace("SYSDATETIME()","DATEADD(hour,5,SYSUTCDATETIME())",StringComparison.OrdinalIgnoreCase);
#else
        value;
#endif
}
