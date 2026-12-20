using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Image=System.Windows.Controls.Image;
using Rectangle=System.Drawing.Rectangle;

namespace LocalWatch
{
    partial class Tests
    {
        static Report ExampleReport()
        {
            return Report.Merge("Jita",new[]{
                new Contact{Area=1,Name="Chribba",Kind=Relation.Red},
                new Contact{Area=1,Name="PilotTwo",Kind=Relation.Orange},
                new Contact{Area=1,Name="White",Kind=Relation.Unknown},
                new Contact{Area=1,Name="Yellow",Kind=Relation.Yellow},
                new Contact{Area=1,Key="missing",Kind=Relation.Unknown},
                new Contact{Area=2,Name="CHRIBBA",Kind=Relation.Unknown}});
        }
        static void LocationChecks()
        {
            var codec=new System.Web.Script.Serialization.JavaScriptSerializer();
            var migrated=Settings.Parse("{\"ClientId\":\"old-app\",\"BridgePilot\":{\"Character\":123,\"ProtectedRefresh\":\"old-token\"},\"Zones\":[{\"Device\":\"one\",\"Width\":100,\"Height\":100,\"Location\":{\"Manual\":\"Jita\",\"Character\":123,\"Pilot\":\"Old Pilot\",\"Client\":\"old-app\",\"ProtectedRefresh\":\"old-token\"}}]}");
            string saved=codec.Serialize(migrated);
            Check(!saved.Contains("ProtectedRefresh") && !saved.Contains("old-token") && !saved.Contains("ClientId") && !saved.Contains("BridgePilot") && !saved.Contains("Old Pilot"),"legacy account credentials discarded, never serialized");
            Check(migrated.Zones.Single().Location.Manual=="Jita","preserve manual location during account removal");
            Check(EsiLocation.ParseName("[{\"category\":\"solar_system\",\"id\":30000142,\"name\":\"Jita\"}]",30000142)=="Jita","system name");
            Check(Place.Clean("  1DQ1-A ")=="1DQ1-A" && Place.Clean("Jita 0.9")=="","location validation");
            var report=ExampleReport();
            Check(report.Message=="Jita 5人 Chribba PilotTwo nv" && report.Enemies==2,"exact requested format");
            report.Incomplete=true;Check(report.Message=="","partial data");
            var solo=Report.Merge("Amarr",new[]{new Contact{Area=2,Name="Test Pilot",Kind=Relation.Yellow}});
            Check(solo.Message=="Amarr 1人 Test Pilot nv","only one name");
            solo.SystemName="";Check(solo.Message=="","no location");
            Check(Report.Merge("Jita",new Contact[0]).Message=="","no alert for zero");
            var loc=new Locator();
            var pref=new Place{Box=new Zone(),Manual="Jita"};
            loc.ScreenName="Amarr";
            Check(loc.Value(pref)=="Amarr" && loc.Source(pref)=="读屏","screen location priority");
            loc.ScreenName="";Check(loc.Value(pref)=="","no stale manual fallback behind screen selection");
            pref.Box=null;Check(loc.Value(pref)=="Jita" && loc.Source(pref)=="手填","manual location");
            var dialog=UI.Read<Window>("Location.xaml");
            Check(new[]{"Client","Callback","Pilot","Connect","Forget","Portal"}.All(n=>dialog.FindName(n)==null),"location dialog has no account binding controls");
            using(var star=new Bitmap(90,26))
            using(var g=Graphics.FromImage(star))
            using(var font=new Font("Segoe UI",17, System.Drawing.FontStyle.Bold, GraphicsUnit.Pixel))
            {
                g.Clear(Color.FromArgb(17,25,39));
                g.DrawString("Jita",font,Brushes.White,3,1);g.Flush();
                string starName=System.Threading.Tasks.Task.Run(()=>NameOcr.Recognize(new[]{star})[0]).GetAwaiter().GetResult();
                Console.WriteLine("System OCR: "+starName);
                Check(starName=="Jita","system OCR");
            }
        }
    }
}
