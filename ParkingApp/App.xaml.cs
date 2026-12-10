using System.Windows;
using System.Runtime.InteropServices;

namespace ParkingApp
{
    public partial class App : Application
    {
        internal static bool SkipStartupWindow { get; set; }
        [DllImport("shell32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
        static extern int SetCurrentProcessExplicitAppUserModelID(string appId);
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            if(SkipStartupWindow)return;
            Theme.Load();
            _ = SetCurrentProcessExplicitAppUserModelID("Ka1asy.ParkingApp.Extended.v4");
            LoginWindow login = new LoginWindow();
            login.Show();
        }
    }
}
