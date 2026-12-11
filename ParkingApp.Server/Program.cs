using System.Net;
using System.Text.Json;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Data.SqlClient;
using ParkingApp;

var builder=WebApplication.CreateBuilder(args);
// Hosting account private folder, outside the site's public root. No secrets are committed.
var privateFolder=Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath,"..","private"));
builder.Configuration.AddJsonFile(Path.Combine(privateFolder,"parkingapp-server.json"),optional:true,reloadOnChange:false);
builder.Configuration.AddJsonFile(Path.Combine(privateFolder,"parkingapp-mail.json"),optional:true,reloadOnChange:false);
builder.Configuration.AddJsonFile(Path.Combine(privateFolder,"parkingapp-smoke.json"),optional:true,reloadOnChange:false);
builder.WebHost.ConfigureKestrel(o=>o.Limits.MaxRequestBodySize=32768);
builder.Services.AddRateLimiter(o=>{
    o.RejectionStatusCode=429;
    o.AddPolicy("api",ctx=>{
        var op=ctx.Request.RouteValues["operation"]?.ToString()??"";
        var sensitive=op is "Login" or "RegisterGuest" or "ResetPassword" or "ResetPasswordByEmail" or "BeginEmailReset" or "BeginEmailVerification" or "ConfirmEmail" or "TemporarySmokeCleanup";
        var group=op=="TemporarySmokeCleanup"?":smoke-cleanup":sensitive?":auth":":api";
        return RateLimitPartition.GetFixedWindowLimiter((ctx.Connection.RemoteIpAddress?.ToString()??"unknown")+group,_=>new FixedWindowRateLimiterOptions {PermitLimit=sensitive?12:300,Window=TimeSpan.FromMinutes(1),QueueLimit=0});
    });
});
builder.Services.AddSingleton<ServerMail>();
var app=builder.Build();
AppSession.ConnectionString=builder.Configuration["PARKINGAPP_SERVER_CONNECTION"]??builder.Configuration.GetConnectionString("ParkingDb")??"";
app.Use(async(ctx,next)=>{
    ctx.Response.Headers.CacheControl="no-store";ctx.Response.Headers.XContentTypeOptions="nosniff";
    var healthProbe=HttpMethods.IsGet(ctx.Request.Method)&&ctx.Request.Path=="/health";
    if(!ctx.Request.IsHttps&&!healthProbe&&!(app.Environment.IsDevelopment()&&ctx.Connection.RemoteIpAddress is { } ip&&IPAddress.IsLoopback(ip))){ctx.Response.StatusCode=400;await ctx.Response.WriteAsJsonAsync(new{error="HTTPS required."});return;}
    await next();
});
app.UseRateLimiter();
app.MapGet("/",()=>Results.Ok(new {application="ParkingApp",version="6.0.0"}));
app.MapGet("/health",()=>{
    void Diagnostic(string reason){try{if(Directory.Exists(privateFolder))File.WriteAllText(Path.Combine(privateFolder,"parkingapp-health.log"),$"{DateTime.UtcNow:O} {reason}");}catch(IOException){}catch(UnauthorizedAccessException){}}
    IResult Unavailable(string reason){Diagnostic(reason);return Results.Json(new{status="unavailable"},statusCode:503);}
    if(string.IsNullOrWhiteSpace(AppSession.ConnectionString))return Unavailable("Database connection settings missing.");
    try{using var c=ParkingData.Open();using var cmd=ParkingData.Command(c,null,"SELECT COUNT(*) FROM sys.tables WHERE name IN ('Users','ParkingSpots','CloudSessions')");if((int)cmd.ExecuteScalar()! !=3)return Unavailable("Database schema not ready.");Diagnostic("Database ready.");return Results.Ok(new{status="ready"});}
    catch(SqlException e){var description=e.Message;var reason=description.Contains("certificate",StringComparison.OrdinalIgnoreCase)?"SQL TLS certificate validation failed":e.Number==18456?"SQL authentication failed":e.Number==-2?"SQL connection timed out":$"SQL connection failed (number {e.Number})";return Unavailable(reason);}
    catch(InvalidOperationException){return Unavailable("SQL connection settings invalid.");}
});
app.MapPost("/api/v1/{operation}",async (HttpContext ctx,string operation,JsonElement body,ServerMail mail)=>{
    AppSession.Clear();
    try {
        if(string.IsNullOrWhiteSpace(AppSession.ConnectionString))return Results.Json(new{error="Облачная база ещё не настроена."},statusCode:503);
        if(operation=="TemporarySmokeCleanup"){
            var login=Text("login");if(!TemporarySmoke.Enabled(builder.Configuration,login))return Results.NotFound();
            return Results.Json(TemporarySmoke.Cleanup(login,Text("password")));
        }
        bool anonymous=operation is "Login" or "RegisterGuest" or "ResetPassword" or "ResetPasswordByEmail" or "BeginEmailReset";
        if(!anonymous&&!CloudSessions.Authenticate(ctx))return Results.Json(new{error="Срок действия сеанса закончился."},statusCode:401);
        if(operation=="Login")return Results.Json(CloudSessions.Login(Text("login"),Text("password")),WireJson.Options);
        if(operation=="Logout"){CloudSessions.Logout(ctx);return Results.Json(true);}
        if(operation=="GmailStatus"){if(AppSession.RoleId!=1)return Results.StatusCode(403);return Results.Json(mail.Configured);}
        if(operation=="BeginEmailVerification"){if(!mail.Configured)throw new InvalidOperationException("Отправка Gmail на сервере ещё не настроена.");var challenge=ParkingData.BeginEmailVerification(Text("password"),Text("input"));await mail.Send(challenge,false);return Results.Json(true);}
        if(operation=="BeginEmailReset"){if(mail.Configured){var challenge=ParkingData.BeginEmailReset(Text("login"),Text("input"));if(challenge!=null)try{await mail.Send(challenge,true);}catch(InvalidOperationException){}}return Results.Json(true);}
        return Results.Json(Operations.Invoke(operation,body),WireJson.Options);
    } catch(ForbiddenException){return Results.Json(new{error="Недостаточно прав для операции."},statusCode:403);}
      catch(SqlException){return Results.Json(new{error="Сервис базы данных временно недоступен или данные конфликтуют."},statusCode:503);}
      catch(ArgumentException e){return Results.Json(new{error=e.Message},statusCode:400);}
      catch(InvalidOperationException e){return Results.Json(new{error=e.Message},statusCode:400);}
      catch(JsonException){return Results.Json(new{error="Неверный формат запроса."},statusCode:400);}
      catch(KeyNotFoundException){return Results.Json(new{error="Неполный запрос."},statusCode:400);}
      catch(Exception){return Results.Json(new{error="Ошибка обработки запроса."},statusCode:500);}
    finally {AppSession.Clear();}
    string Text(string name)=>body.GetProperty(name).GetString()??throw new ArgumentException("Заполните обязательные поля.");
}).RequireRateLimiting("api");
app.Run();
