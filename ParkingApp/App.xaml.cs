using System.Windows;

namespace ParkingApp
{
    public partial class App : Application
    {
        internal static bool SkipStartupWindow { get; set; }
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            if(SkipStartupWindow)return;
            Theme.Load();
            LoginWindow login = new LoginWindow();
            login.Show();
        }
    }
}
