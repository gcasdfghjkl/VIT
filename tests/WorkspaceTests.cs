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
        static void DeleteChecks()
        {
            var cfg=new Settings();
            var board=new Dashboard(cfg,false);
            var w=board.Main;
            w.Width=1618;w.Height=960;
            Action<string> click=name=>w.Get<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(!w.Get<Button>("DeleteZones").IsEnabled,"empty delete disabled");
            var columns=w.Get<Grid>("Modules").ColumnDefinitions;
            var testLayout=new Settings{Sidebar=900,LookupWidth=100,FeedShare=80,RosterHeight=480};
            var custom=new Dashboard(testLayout,false);
            Check(testLayout.Sidebar==476 && testLayout.LookupWidth==374 && testLayout.FeedShare==70 && testLayout.RosterHeight==425,"limits protect map and lists");
            custom.Main.Get<Button>("ResetLayout").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(testLayout.Sidebar==408 && testLayout.LookupWidth==400 && testLayout.FeedShare==50 && testLayout.RosterHeight==253,"reset module sizes");
            Check(columns[0].Width.Value==408 && w.Get<Border>("Drawer").Width==400,"workspace defaults");
            var manager=w.Get<StackPanel>("ZoneManager");
            Check(manager.Visibility==Visibility.Visible && w.Get<Border>("Drawer").Visibility==Visibility.Collapsed,"first setup opens only zone management");
            var zones=Enumerable.Range(0,7).Select(i=>board.Commit(null,new Zone{
                X=i==0?-300:i*184,Y=80,Width=168,Height=174,NameStart=18,Device=@"\\.\DISPLAY"+(i==0?2:1),
                Enabled=i!=2,Location=new Place{Manual=i<2?"NFM-0V":"H-5GUI"}})).ToArray();
            cfg.LocalPreview=cfg.PreviewAccepted=cfg.LocalRiskAccepted=true;
            click("Mute");board.StartOnce(z=>Sample(1));
            board.Poll(z=>Sample(1));
            Render(w,"delete-before");
            RenderPanel(w,"delete-entry");
            double mapWidth=board.Tactical.Chart.ActualWidth;
            click("ManageZones");((FrameworkElement)w.Content).UpdateLayout();
            Check(board.Tactical.Chart.ActualWidth==mapWidth,"zone list never occupies map");
            click("LookupTab");
            Check(manager.Visibility==Visibility.Collapsed && w.Get<Border>("Drawer").Visibility==Visibility.Visible,"lookup independent from zone list");
            click("LookupTab");
            click("ManageZones");
            Check(manager.Visibility==Visibility.Visible && w.Get<Border>("Drawer").Visibility==Visibility.Collapsed,"manage without lookup");
            click("DeleteZones");
            var list=w.Get<StackPanel>("ZoneList");
            var marks=zones.Select(z=>z.Card.Get<CheckBox>("MarkDelete")).ToArray();
            Check(list.Children.Count==7 && marks.All(c=>c.Visibility==Visibility.Visible) && !w.Get<Button>("ConfirmDelete").IsEnabled,"delete includes disabled and duplicate systems with no implicit choice");
            marks[1].IsChecked=true;
            marks[2].IsChecked=true;
            RenderPanel(w,"delete-select");
            Check(w.Get<ScrollViewer>("ZoneScroll").ScrollableHeight>0 && w.Get<Button>("ConfirmDelete").IsEnabled,"scrollable selection");
            click("CancelDelete");
            Check(cfg.Zones.Count==7 && board.Areas.Count==7 && list.Children.Count==7 && marks.All(c=>c.Visibility==Visibility.Collapsed && c.IsChecked==false),"cancel keeps all");
            zones[1].Card.Get<Button>("Remove").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(marks.Count(c=>c.IsChecked==true)==1 && marks[1].IsChecked==true,"row preselects exact zone");
            marks[2].IsChecked=true;
            click("ConfirmDelete");
            var restored=Settings.Parse(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(cfg));
            Check(restored.Zones.Select(z=>z.Id).SequenceEqual(new[]{1,4,5,6,7}) &&
                board.Areas[0]==zones[0] && zones[0].Alarm.Level==3 && w.Get<StackPanel>("ZoneList").Children.Count==5,
                "delete exact enabled and disabled zones, other monitor uninterrupted");
            click("DeleteZones");
            foreach(var a in board.Areas)a.Card.Get<CheckBox>("MarkDelete").IsChecked=true;
            click("ConfirmDelete");
            Check(!w.Get<Button>("DeleteZones").IsEnabled && (string)w.Get<Button>("Toggle").Content=="开始监控" &&
                board.Areas.Count==0 && cfg.Zones.Count==0 && !w.Get<Button>("CopyAlert").IsEnabled,"last deletion stops monitor");
            var pending=new SelectionBatch(new Zone[0]);
            pending.Items.AddRange(zones.Take(3).Select(a=>a.Zone));
            Check(!pending.DeleteAt(new System.Drawing.Point(-280,90)) && pending.DeleteAt(new System.Drawing.Point(-140,88))
                && pending.Items.Count==2 && pending.Items[0]==zones[1].Zone,"delete pending non-last on negative screen");
        }
        static void LaunchChecks()
        {
            var defaults=Settings.Parse("{\"Version\":2}");
            Check(defaults.AutoMonitor && !defaults.LocalAllowed() && Launch.ReadyText(defaults).Contains("关闭"),"old config requires explicit preview enablement");
            defaults.LocalPreview=defaults.PreviewAccepted=defaults.LocalRiskAccepted=true;
            var art=new SplashArt();
            var splash=Launch.Create(art);
            Check(splash.Content==art && splash.WindowStyle==WindowStyle.None && splash.AllowsTransparency,"borderless splash");
            splash.Content=null;
            var box=new System.Windows.Size(SplashArt.W,SplashArt.H);
            byte[] previous=null;
            foreach(double phase in new[]{0.0,.45,.95}){
                art.Frame(phase,Launch.ReadyText(defaults),true);
                art.Measure(box);art.Arrange(new Rect(box));art.UpdateLayout();
                var frame=new RenderTargetBitmap(SplashArt.W,SplashArt.H,96,96,System.Windows.Media.PixelFormats.Pbgra32);
                frame.Render(art);
                var pixels=new byte[SplashArt.W*SplashArt.H*4];
                frame.CopyPixels(pixels,4*SplashArt.W,0);
                Check(pixels.Any(v=>v!=0) && (previous==null || !pixels.SequenceEqual(previous)),"radar motion "+phase);
                previous=pixels;
            }
            var opts=new Settings{FirstRunSeen=true,LocalRiskAccepted=true};
            var automatic=new Dashboard(opts,false);
            Check(!opts.LocalAllowed() && !automatic.Main.Get<CheckBox>("AutoMonitor").IsEnabled,"old acceptance does not opt in");
            Check(Settings.Parse("{\"FirstRunSeen\":true,\"LocalRiskAccepted\":true,\"AutoMonitor\":false}").LocalAllowed(),"upgrade keeps prior consent");
            Check(!Settings.Parse("{\"FirstRunSeen\":true,\"LocalRiskAccepted\":true,\"LocalPreview\":false}").LocalAllowed(),"preserve explicitly disabled preview");
            Check(!automatic.SetLocalPreview(true,n=>n==1) && !opts.LocalAllowed(),"preview cancellation");
            int prompts=0;
            Check(automatic.SetLocalPreview(true,n=>{prompts++;return true;}) && prompts==2 && opts.LocalAllowed(),"two explicit preview steps");
            automatic.Main.Get<Button>("Mute").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            automatic.Commit(null,new Zone{Device="one",Width=168,Height=174,Location=new Place{Manual="Jita"}});
            automatic.Commit(null,new Zone{Device="two",Width=168,Height=174,Location=new Place{Manual="Amarr"}});
            automatic.Commit(null,new Zone{Device="unused",Width=168,Height=174,Enabled=false});
            int calls=0;
            Func<Zone,Bitmap> capture=z=>{calls++;return Sample(1);};
            Check(Launch.ReadyText(opts).Contains("2 个"),"splash counts enabled regions");
            automatic.StartOnce(capture);
            Check(calls==2 && (string)automatic.Main.Get<Button>("Toggle").Content=="停止监控" && automatic.Areas[2].Live==null,"auto start enabled areas only");
            automatic.StartOnce(capture);
            Check(calls==2,"no second start");
            automatic.Poll(capture);
            Check(automatic.Areas[0].Alarm.Level==3 && automatic.Areas[1].Alarm.Level==3,"automatic monitoring runs actual scan");
            automatic.SetLocalPreview(false,n=>false);automatic.Poll(capture);
            Check(!opts.LocalAllowed() && calls==4 && opts.Zones.Count==3 && automatic.Areas.All(a=>a.Live==null),"preview off stops capture but preserves zones");
            Check(automatic.SetLocalPreview(true,n=>false) && opts.LocalAllowed(),"accepted preview can be re-enabled");
            automatic.StartOnce(capture);
            Check(calls==4 && automatic.Areas.All(a=>a.Live==null) && (string)automatic.Main.Get<Button>("Toggle").Content=="开始监控","manual stop survives redisplay");
            var auto=automatic.Main.Get<CheckBox>("AutoMonitor");
            auto.IsChecked=false;auto.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var codec=new System.Web.Script.Serialization.JavaScriptSerializer();
            var off=Settings.Parse(codec.Serialize(opts));
            var disabled=new Dashboard(off,false);
            disabled.StartOnce(capture);
            Check(!off.AutoMonitor && calls==4 && Launch.ReadyText(off).Contains("关闭"),"remember disabled option");
            off.AutoMonitor=true;
            foreach(var z in off.Zones)z.Enabled=false;
            var none=new Dashboard(off,false);
            none.StartOnce(capture);
            Check(calls==4 && none.Main.Get<StackPanel>("ZoneManager").Visibility==Visibility.Visible && none.Main.Get<Border>("Drawer").Visibility==Visibility.Collapsed,"only disabled regions");
            var empty=new Dashboard(defaults,false);
            empty.StartOnce(capture);
            Check(calls==4 && empty.Main.Get<TextBlock>("State").Text=="等待框选","first run guidance");
            var failed=new Dashboard(opts,false);opts.AutoMonitor=true;
            failed.StartOnce(z=>{throw new InvalidOperationException("No screen");});
            Check(failed.Areas[0].Failed && !failed.Main.Get<Button>("CopyAlert").IsEnabled,"unavailable monitor no false report");
            var work=new Rectangle(-1920,0,1920,1080);
            var window=new Rectangle(-1770,60,1618,960);
            var area=new Rectangle(-246,10,206,780);
            var adjusted=Dashboard.PlaceWindow(window,work,1000,640,new[]{area});
            Check(work.Contains(adjusted) && !area.IntersectsWith(adjusted) && adjusted.Size==window.Size,"non-overlap without resize on left monitor");
            var left=new Rectangle(-1920,0,260,618);
            adjusted=Dashboard.PlaceWindow(window,work,1000,640,new[]{area,left});
            Check(adjusted.Width>=1000 && adjusted.Width<1618 && work.Contains(adjusted) && !left.IntersectsWith(adjusted) && !area.IntersectsWith(adjusted),"fit between two zones");
            Check(Dashboard.PlaceWindow(window,work,1000,640,new[]{work})==window,"no room for window");
        }
    }
}
