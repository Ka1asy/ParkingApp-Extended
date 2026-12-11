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
            if(e.Args.Contains("--automatic-backup"))
            {
                try{BackupAutomation.RunPrimary();Shutdown(0);}catch{Shutdown(1);}return;
            }
            Theme.Load();
            _ = SetCurrentProcessExplicitAppUserModelID("Ka1asy.ParkingApp.Extended.v6");
            LoginWindow login = new LoginWindow();
            login.Show();
        }
    }
}
