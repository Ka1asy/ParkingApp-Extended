using System.IO;
using System.Windows;
using System.Windows.Media;

namespace ParkingApp;

internal static class Theme
{
    public static bool IsDark{get;private set;}
    static string Setting=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ParkingApp","theme.txt");
    public static void Load(){try{Apply(File.Exists(Setting)&&File.ReadAllText(Setting).Trim()=="dark");}catch(IOException){Apply(false);}catch(UnauthorizedAccessException){Apply(false);}}
    public static void Toggle(){Apply(!IsDark);try{Directory.CreateDirectory(Path.GetDirectoryName(Setting)!);File.WriteAllText(Setting,IsDark?"dark":"light");}catch(IOException){}catch(UnauthorizedAccessException){}}
    public static void Apply(bool dark)
    {
        IsDark=dark;
        var resources=Application.Current.Resources;
        void Set(string key,string light,string darkColor)=>resources[key]=(SolidColorBrush)new BrushConverter().ConvertFromString(dark?darkColor:light)!;
        Set("CanvasBrush","#F3F5F8","#101827"); Set("InkBrush","#162236","#F1F5F9");Set("MutedBrush","#66758B","#A9B7CA");
        Set("BlueBrush","#1764ED","#246BDF");Set("LineBrush","#E2E8F0","#38465A");Set("CardBrush","#FFFFFF","#1C2A3D");Set("FieldBrush","#F5F7FA","#26364C");
        Set("SecondaryBrush","#E9F0FE","#283E5E");Set("SecondaryInk","#1764ED","#B9D4FF");Set("DangerBrush","#FDEBEC","#4A2530");Set("DangerInk","#B42335","#FFBBC3");
        Set("FreeInk","#167451","#6EE7B7");
    }
}
