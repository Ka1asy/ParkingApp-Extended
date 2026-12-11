using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.IO;
namespace ParkingApp;
internal static class CloudApi
{
    static readonly Uri? Endpoint=LoadEndpoint();
    static readonly HttpClient Http=new(new HttpClientHandler { AllowAutoRedirect=false }){Timeout=TimeSpan.FromSeconds(35)};
    static string? token;
    public static bool Enabled=>Endpoint!=null;
    static Uri? LoadEndpoint()
    {
        var value=Environment.GetEnvironmentVariable("PARKINGAPP_API_URL");
        if(string.IsNullOrWhiteSpace(value)) { var file=Path.Combine(AppContext.BaseDirectory,"parkingapp-cloud.txt"); if(File.Exists(file))value=File.ReadAllText(file).Trim(); }
        if(string.IsNullOrWhiteSpace(value))value=typeof(CloudApi).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute),false).Cast<System.Reflection.AssemblyMetadataAttribute>().FirstOrDefault(x=>x.Key=="ParkingAppCloudEndpoint")?.Value;
        if(string.IsNullOrWhiteSpace(value))return null;
        if(!Uri.TryCreate(value.TrimEnd('/')+"/",UriKind.Absolute,out var url)||!string.IsNullOrEmpty(url.UserInfo)||!string.IsNullOrEmpty(url.Query)||!string.IsNullOrEmpty(url.Fragment)||!(url.Scheme=="https"||(url.Scheme=="http"&&url.IsLoopback)))throw new InvalidOperationException("Облачный адрес должен использовать HTTPS.");
        return url;
    }
    public static T? Call<T>(string operation,object args)=>CallAsync<T>(operation,args).GetAwaiter().GetResult();
    public static async Task<T?> CallAsync<T>(string operation,object args)
    {
        if(Endpoint==null)throw new InvalidOperationException("Облачный сервер не настроен.");
        try {
            using var request=new HttpRequestMessage(HttpMethod.Post,new Uri(Endpoint,"api/v1/"+operation));
            request.Content=JsonContent.Create(args,options:WireJson.Options);
            if(token!=null)request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);
            using var response=await Http.SendAsync(request).ConfigureAwait(false);
            if(response.StatusCode==HttpStatusCode.Unauthorized){if(operation=="SessionActive"&&typeof(T)==typeof(bool))return (T)(object)false;throw new InvalidOperationException("Вход не выполнен или срок действия сеанса закончился.");}
            if(!response.IsSuccessStatusCode){string error="Сервер временно недоступен. Повторите попытку.";try{var document=await response.Content.ReadFromJsonAsync<JsonElement>().ConfigureAwait(false);if(document.TryGetProperty("error",out var e))error=e.GetString()??error;}catch(JsonException){}throw new InvalidOperationException(error);}
            return await response.Content.ReadFromJsonAsync<T>(WireJson.Options).ConfigureAwait(false);
        } catch(HttpRequestException){throw new InvalidOperationException("Нет связи с облачным сервером. Проверьте интернет.");}catch(TaskCanceledException){throw new InvalidOperationException("Сервер не ответил вовремя. Повторите попытку.");}
    }
    public static WireLogin Login(string login,string password){var result=Call<WireLogin>("Login",new{login,password})??throw new InvalidOperationException("Сервер не вернул данные входа.");token=result.Token??throw new InvalidOperationException("Сервер не выдал сеанс.");return result;}
    public static void Logout(){if(token==null)return;try{Call<bool>("Logout",new{});}catch(InvalidOperationException){}finally{token=null;}}
}
