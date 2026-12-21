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
        static int passed;
        static void Check(bool test,string name)
        {
            if(!test)throw new Exception("Failed: "+name);
            passed++;
        }
        static Bitmap Sample(double scale,Color? background=null)
        {
            string[] pilots={"Azure Pilot","Fleet One","Green Light","No Standing","Neutral Two","War Target","Orange Sky","My Capsule"};
            Color[] tags={Color.FromArgb(29,91,192), Color.FromArgb(156,55,188), Color.FromArgb(38,158,82),
                Color.White,Color.Gray,Color.Red,Color.FromArgb(237,115,14),Color.Empty};
            var bmp=new Bitmap((int)(168*scale),(int)(8*21*scale+6),PixelFormat.Format32bppRgb);
            using(var graphics=Graphics.FromImage(bmp))
            using(var font=new Font("Segoe UI",(float)(13*scale),System.Drawing.FontStyle.Regular,GraphicsUnit.Pixel))
            {
                graphics.Clear(background??Color.FromArgb(19,26,38));
                graphics.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                for(int i=0;i<pilots.Length;i++){
                    int y=(int)((i*21+2)*scale);
                    if(!tags[i].IsEmpty)using(var b=new SolidBrush(tags[i]))
                    {
                        graphics.FillRectangle(b,2,y+(int)(3*scale),(int)(12*scale),(int)(12*scale));
                        graphics.DrawLine(Pens.White,(int)(4*scale),y+(int)(9*scale),(int)(10*scale),y+(int)(9*scale));
                    }
                    graphics.DrawString(pilots[i],font,Brushes.Gainsboro,(int)(18*scale),y);
                }
            }
            return bmp;
        }
        // Opt-in diagnostics for localized labels; do not report intentionally
        // ellipsized rows, scroll viewports or the mock game roster as errors.
        static readonly System.Collections.Generic.HashSet<string> uiWarnings=new System.Collections.Generic.HashSet<string>();
        static void InspectUi(DependencyObject node,string file)
        {
            var element=node as UIElement;
            if(element!=null && (element.Visibility!=Visibility.Visible || element is StackPanel && ((StackPanel)element).Name=="WithHeader"))return;
            var t=node as TextBlock;
            if(t!=null && t.ActualWidth>0 && t.TextTrimming==TextTrimming.None && t.TextWrapping==TextWrapping.NoWrap && !String.IsNullOrEmpty(t.Text)){
                var clip=System.Windows.Controls.Primitives.LayoutInformation.GetLayoutClip(t);
                if(clip!=null && (clip.Bounds.Width+2<t.ActualWidth || clip.Bounds.Height+2<t.ActualHeight) && uiWarnings.Add(t.Text))
                    Console.WriteLine("UI clip {0} {1:F0}x{2:F0}/{3:F0}x{4:F0}: {5}",file,t.ActualWidth,t.ActualHeight,clip.Bounds.Width,clip.Bounds.Height,t.Text.Substring(0,Math.Min(45,t.Text.Length)));
            }
            var visual=System.Windows.Media.VisualTreeHelper.GetChildrenCount(node);
            for(int i=0;i<visual;i++)InspectUi(System.Windows.Media.VisualTreeHelper.GetChild(node,i),file);
        }
        static void Render(Window w,string file)
        {
            var content=(FrameworkElement)w.Content;
            var size=new System.Windows.Size(w.Width-18,w.Height-40);
            content.Measure(size);content.Arrange(new Rect(size));content.UpdateLayout();
            if(Environment.GetEnvironmentVariable("VIT_UI_AUDIT")=="1")InspectUi(content,file);
            var bitmap=new RenderTargetBitmap((int)size.Width,(int)size.Height,96,96,System.Windows.Media.PixelFormats.Pbgra32);
            bitmap.Render(content);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
            using(var output=File.Create("check/"+file+".png"))png.Save(output);
        }
        static void CollectText(DependencyObject node,System.Text.StringBuilder output)
        {
            var label=node as TextBlock;
            if(label!=null)output.AppendLine(new System.Windows.Documents.TextRange(label.ContentStart,label.ContentEnd).Text);
            int count=System.Windows.Media.VisualTreeHelper.GetChildrenCount(node);
            for(int i=0;i<count;i++)CollectText(System.Windows.Media.VisualTreeHelper.GetChild(node,i),output);
        }
        static void RenderPanel(Window window,string file)
        {
            var panel=window.Get<Border>("IntelPanel");
            ((FrameworkElement)window.Content).UpdateLayout();
            var bitmap=new RenderTargetBitmap((int)panel.ActualWidth,(int)panel.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);
            bitmap.Render(panel);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
            using(var output=File.Create("check/"+file+".png"))png.Save(output);
        }
        const string ExpectedVersion="3.0.1-beta.1";
        static void reject(Action call)
        {
            try{call();Check(false,"accepted invalid report");}catch(FormatException){passed++;}
        }
        [STAThread] public static int Main(string[] args)
        {
            try{
                bool live=args.Contains("online",StringComparer.OrdinalIgnoreCase);
                string selected=args.Where(a=>!a.Equals("online",StringComparison.OrdinalIgnoreCase)).SingleOrDefault();
                var atlas=new Lazy<Universe>(()=>new Universe());
                var suites=new System.Collections.Generic.List<Tuple<string,Action>>();
                Action<string,Action> add=(name,run)=>suites.Add(Tuple.Create(name,run));
                add("Location",LocationChecks);
                add("Threat",()=>ThreatChecks(live));
                add("Sound",()=>{AlarmChecks();AudioPreview();SoundChecks();ActivityChecks(atlas.Value);KillLinkChecks(atlas.Value);});
                add("Edge",EdgeChecks);
                add("Workspace",()=>{LaunchChecks();DeleteChecks();});
                add("OCR",()=>{RosterChecks();GuardChecks();VerifyColor(atlas.Value);});
                add("Map",()=>DiagramChecks(atlas.Value));
                add("Intel",()=>{
                    HistoryChecks(atlas.Value);QuietPeriodChecks(atlas.Value);
                    VerifyChannelEvents(atlas.Value);CheckHullMemory(atlas.Value);
                });
                add("DScan",()=>VerifyScans(atlas.Value));
                add("Bridges",()=>CheckAuthorBridges(atlas.Value));
                add("Overlay",()=>{OverlayChecks(atlas.Value);BucketChecks(atlas.Value);});
                add("Welcome",()=>{
                    var settings=new Settings();var board=new Dashboard(settings,false,atlas.Value);
                    WelcomeChecks(board,settings);board.Main.Close();
                });
                add("Integration",()=>IntegrationChecks(live));
                add("Covert",()=>{CovertChecks(atlas.Value);StatsChecks();KillChecks(atlas.Value);CovertSoundChecks(atlas.Value);LedgerChecks(atlas.Value);CovertRenderChecks(atlas.Value);});
                add("Update",()=>{DownloadTests();UpdateChecks(atlas.Value);});
                add("Favorites",()=>{WatchEditorChecks();FavoriteChecks(atlas.Value);});
                new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                foreach(var suite in suites){
                    if(selected!=null && !suite.Item1.Equals(selected,StringComparison.OrdinalIgnoreCase))continue;
                    Console.WriteLine("Testing "+suite.Item1);
                    int before=passed;
                    suite.Item2();
                    if(passed==before)throw new Exception("No checks in "+suite.Item1);
                }
                if(passed==0)throw new ArgumentException("Unknown module: "+selected);
                Console.WriteLine("PASSED "+passed+" checks"+(selected==null?" + XAML render":" ["+selected+"]"));return 0;
            }catch(Exception e){Console.WriteLine(e);return 1;}
        }
    }
}
