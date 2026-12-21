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
        static T FindVisual<T>(DependencyObject root) where T:DependencyObject
        {
            var match=root as T;
            if(match!=null)return match;
            int count=System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
            for(int i=0;i<count;i++){
                var found=FindVisual<T>(System.Windows.Media.VisualTreeHelper.GetChild(root,i));
                if(found!=null)return found;
            }
            return null;
        }
        static T FindAncestor<T>(DependencyObject child) where T:DependencyObject
        {
            for(var parent=System.Windows.Media.VisualTreeHelper.GetParent(child);parent!=null;parent=System.Windows.Media.VisualTreeHelper.GetParent(parent)){
                var match=parent as T;
                if(match!=null)return match;
            }
            return null;
        }
        static void DeleteChecks()
        {
            var cfg=new Settings{FirstRunSeen=true,LocalPreview=true,PreviewAccepted=true,LocalRiskAccepted=true};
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
        static void RestoreChecks()
        {
            var drawerBoard=new Dashboard(new Settings(),false);
            var drawerWindow=drawerBoard.Main;
            drawerWindow.Width=1000;drawerWindow.Height=640;
            var drawer=drawerWindow.Get<Grid>("OptionsBar");drawer.Visibility=Visibility.Visible;
            drawer.MaxHeight=320;
            var drawerRoot=(FrameworkElement)drawerWindow.Content;
            var drawerSize=new System.Windows.Size(drawerWindow.Width-18,drawerWindow.Height-40);
            drawerRoot.Measure(drawerSize);drawerRoot.Arrange(new Rect(drawerSize));drawerRoot.UpdateLayout();
            var region=drawerWindow.Get<Button>("Region");
            var chartGrid=FindAncestor<Grid>(region);
            var regionViewbox=FindAncestor<Viewbox>(region);
            var regionTransform=regionViewbox==null?null:region.TransformToAncestor(regionViewbox);
            var regionScaleY=regionTransform==null?0:regionTransform.Transform(new System.Windows.Point(0,1)).Y-
                regionTransform.Transform(new System.Windows.Point(0,0)).Y;
            Check(chartGrid!=null && chartGrid.RowDefinitions.Count>4 && chartGrid.RowDefinitions[4].ActualHeight>=30 &&
                region.ActualHeight>=25 && regionViewbox!=null && regionScaleY>=.96,
                "constrained dashboard keeps chart row 4 and region control at usable height (row4="+
                (chartGrid==null||chartGrid.RowDefinitions.Count<=4?0:chartGrid.RowDefinitions[4].ActualHeight)+
                ", region="+region.ActualHeight+", scaleY="+regionScaleY+")");
            var drawerScroll=FindVisual<ScrollViewer>(drawer);
            var theme=drawerWindow.Get<Button>("ThemeButton");
            Check(drawerScroll!=null && drawerScroll.ActualWidth>=560 && drawerScroll.ActualHeight>0 &&
                theme.Visibility==Visibility.Visible && drawerScroll.Content is StackPanel,
                "settings drawer fits minimum window and exposes appearance and scrollable content ("+
                drawerScroll.ActualWidth+"x"+drawerScroll.ActualHeight+", theme="+
                theme.Visibility+", content="+
                (drawerScroll.Content==null?"null":drawerScroll.Content.GetType().Name)+")");
            Check(drawerScroll.ScrollableHeight>0 && drawerWindow.Get<CheckBox>("DScanEnabled").Visibility==Visibility.Visible,
                "settings drawer scrolls lower network controls in a constrained panel");
            drawerScroll.ScrollToEnd();drawerWindow.UpdateLayout();
            var dscan=drawerWindow.Get<CheckBox>("DScanEnabled");
            var dscanBounds=dscan.TransformToAncestor(drawerScroll).TransformBounds(new Rect(dscan.RenderSize));
            Check(drawerScroll.VerticalOffset>0 && dscanBounds.Top>=0 && dscanBounds.Bottom<=drawerScroll.ViewportHeight,
                "settings drawer scroll brings final network control into viewport");
            var damaged=Settings.Parse("{\"WindowWidth\":\"NaN\",\"WindowHeight\":null,\"MapAnchor\":9999999999,\"MapPage\":{},\"WindowMaximized\":1,\"ChannelKeys\":\"Fleet\"}");
            Check(damaged.WindowWidth==0 && damaged.WindowHeight==0 && !damaged.WindowMaximized && damaged.MapAnchor==0 && damaged.MapPage=="Projection" && damaged.EffectiveChannels()=="Fleet","damaged view settings preserve channel selection");
            Check(Dashboard.WindowExtent(0,1618,1000,1920)==1618 && Dashboard.WindowExtent(Double.NaN,960,640,768)==760 &&
                Dashboard.WindowExtent(5,960,640,1080)==640 && Dashboard.WindowExtent(5000,1618,1000,1440)==1432,"window defaults and work-area limits");
            var cfg=new Settings();var board=new Dashboard(cfg,false);var map=board.Tactical.Map;
            var codec=new System.Web.Script.Serialization.JavaScriptSerializer();
            Func<Dashboard> reopen=()=>new Dashboard(Settings.Parse(codec.Serialize(cfg)),false,map);
            board.Main.Width=1123;board.Main.Height=707;board.RememberWindowSize();cfg.WindowMaximized=true;
            var restored=reopen();
            Check(restored.Main.WindowState==WindowState.Maximized && restored.Main.Width==Dashboard.WindowExtent(1123,1618,1000,SystemParameters.WorkArea.Width) &&
                restored.Main.Height==Dashboard.WindowExtent(707,960,640,SystemParameters.WorkArea.Height),"maximized startup retains normal dimensions");
            cfg.WindowMaximized=false;
            Check(board.Tactical.Chart.Projecting && board.Tactical.Chart.Selected.Name=="4-HWWF","no saved page opens umbrella");
            Action<string> click=name=>board.Main.Get<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            cfg.WestTopology=false;
            foreach(var index in new[]{1,2,3}){
                board.Tactical.OpenCluster(index);var cluster=reopen().Tactical.Chart;
                Check(cluster.RegionCluster==index && cluster.Topology==(index!=2),"restore cluster and layout "+index);
            }
            var jita=map.Find("Jita");board.Tactical.Select(jita,true);
            var fit=reopen().Tactical.Chart;
            Check(cfg.MapPage=="Fit" && fit.Regional && !fit.Projecting && fit.Selected==jita,"restore fit region using stable system ID");
            click("All");var nearby=reopen().Tactical.Chart;
            Check(cfg.MapPage=="Nearby" && !nearby.Regional && nearby.Selected==jita,"restore nearby center");
            click("UniverseFit");var all=reopen().Tactical.Chart;
            Check(cfg.MapPage=="All" && !all.Regional && all.Selected==null,"restore entire universe without nearby fallback");
            cfg.MapPage="Fit";cfg.MapAnchor=-1;
            Check(reopen().Tactical.Chart.Selected.Name=="4-HWWF","missing fit region falls back to umbrella");
            cfg.MapPage="unknown";Check(reopen().Tactical.Chart.Selected.Name=="4-HWWF","unknown page falls back to umbrella");
            var t=board.Tactical;var chart=t.Chart;
            var options=board.Main.Get<Grid>("OptionsBar");
            options.Visibility=Visibility.Collapsed;
            var panel=board.Main.Get<Border>("ReviewPanel");var body=board.Main.Get<StackPanel>("ReviewBody");
            Check(panel.Visibility==Visibility.Collapsed,"review drawer closed by default");
            chart.ReviewRequested("Ada");
            Check(options.Visibility==Visibility.Collapsed && panel.Visibility==Visibility.Visible && board.Main.Get<TextBlock>("Hover").Text.Contains("开启「自动隐投核验」"),"disabled chart review opens the standalone drawer with guidance");
            chart.ReviewRequested("Ada");
            Check(panel.Visibility==Visibility.Visible && !cfg.AutoCovertReview && board.Main.Get<CheckBox>("AutoCovertReview").IsChecked==false && !t.Candidates().Any(),"repeated disabled click keeps settings open without opt-in or request");
            var count=body.Children.OfType<WrapPanel>().Single().Children.OfType<ComboBox>().Single();
            count.SelectedItem=4;
            Check(cfg.ReviewBareCount==4 && count.Items.Count==4 && !cfg.AutoCovertReview,"choose threshold independently without enabling external queries");
            body.Children.OfType<DockPanel>().Single().Children.OfType<Button>().Single().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(panel.Visibility==Visibility.Collapsed,"review drawer closes independently");
            click("ReviewSettings");Check(panel.Visibility==Visibility.Visible,"settings entry reopens review drawer");
            var master=board.Main.Get<CheckBox>("AutoCovertReview");master.IsChecked=true;master.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            chart.ReviewRequested("Ada");var pending=chart.ReviewOnly["Ada"];chart.ReviewRequested("Ada");
            Check(t.Candidates().Single()=="Ada" && chart.ReviewOnly["Ada"]==pending && chart.PilotHover("Ada").Contains("排队核验") && !cfg.Covert.ContainsKey("Ada"),"review-only request deduplicated without ledger sighting");
            Check(t.ReviewPendingCount()==1 && body.Children.OfType<TextBlock>().Any(x=>x.Text.Contains("Ada") && x.Text.Contains("手动核验")),"drawer includes manual review-only queue and reason");
            var now=DateTime.UtcNow;
            var live=cfg.Covert["Ada"]=new CovertRecord{SeenTicks=now.Ticks,UntilTicks=now.AddMinutes(2).Ticks};
            Check(!t.Candidates().Any() && !chart.ReviewOnly.ContainsKey("Ada"),"real sighting supersedes temporary review");
            chart.ReviewRequested("Ada");Check(live.ManualReview && t.Candidates().Single()=="Ada","active chart review uses manual queue");
        }
        static void LaunchChecks()
        {
            RestoreChecks();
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
            var main=automatic.Main;
            Action<string> press=name=>main.Get<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var monitor=main.Get<StackPanel>("LocalMonitorPanel");
            var manager=main.Get<StackPanel>("ZoneManager");
            var editor=main.Get<TextBox>("Message");
            var split=main.Get<Grid>("Modules").RowDefinitions[1];
            Check(monitor.Visibility==Visibility.Collapsed && manager.Visibility==Visibility.Collapsed &&
                main.Get<Button>("ManageZones").Visibility==Visibility.Collapsed && main.Get<FrameworkElement>("RosterSize").Visibility==Visibility.Collapsed && split.Height.Value==0,
                "preview off reclaims monitor and splitter rows");
            Check(!editor.IsReadOnly && editor.Text=="" && !main.Get<Button>("CopyAlert").IsEnabled && main.Get<Button>("SetPlace").Visibility==Visibility.Visible,
                "empty manual alert is editable but not copyable");
            var fields=main.Get<TextBlock>("ScreenFields");
            var fieldPanel=main.Get<Border>("ScreenFieldsPanel");
            automatic.Tactical.RefreshScreenFields(new[]{new Signal{Time=DateTime.UtcNow,At=automatic.Tactical.Map.Find("Jita"),Channel="Fleet",Hull="剑齿虎级",
                WhiteMask="||||||| just chatting",AmberPilots=new[]{"Sky One"},Targets=new[]{"Sky One","just chatting"}}});
            Check(fields.Text=="" && fieldPanel.Visibility==Visibility.Collapsed,"field preview stays closed by default");
            press("ScreenFieldsButton");Render(main,"screen-fields");
            Check(fieldPanel.Visibility==Visibility.Visible && fields.Text.Contains("Jita") && fields.Text.Contains("剑齿虎级") && fields.Text.Contains("角色　Sky One\n白字　just chatting"),"screen preview separates amber links from chat and inferred targets");
            automatic.Tactical.RefreshScreenFields(null);
            Check(!fields.Text.Contains("Sky One"),"old frame cleared when enhancement unavailable");
            press("ScreenFieldsButton");
            automatic.Tactical.Chart.Selected=automatic.Tactical.Map.Find("Jita");
            editor.Text="nv";editor.Select(0,0);press("SetPlace");automatic.RefreshReport();
            Check(automatic.AlertText()=="Jita nv" && main.Get<Button>("CopyAlert").IsEnabled && opts.Zones.Count==0 && !opts.LocalAllowed(),
                "insert map system without configuring, capturing or overwriting the draft on refresh");
            press("ResetMessage");editor.Text="  ";
            Check(automatic.AlertText()=="" && !main.Get<Button>("CopyAlert").IsEnabled,"blank quick alert blocks clipboard write");
            editor.Text="Jita manual";
            Check(!opts.LocalAllowed() && !automatic.Main.Get<CheckBox>("AutoMonitor").IsEnabled,"old acceptance does not opt in");
            Check(Settings.Parse("{\"FirstRunSeen\":true,\"LocalRiskAccepted\":true,\"AutoMonitor\":false}").LocalAllowed(),"upgrade keeps prior consent");
            Check(!Settings.Parse("{\"FirstRunSeen\":true,\"LocalRiskAccepted\":true,\"LocalPreview\":false}").LocalAllowed(),"preserve explicitly disabled preview");
            Check(!automatic.SetLocalPreview(true,n=>n==1) && !opts.LocalAllowed() && monitor.Visibility==Visibility.Collapsed && automatic.AlertText()=="Jita manual","preview cancellation preserves draft");
            int prompts=0;
            Check(automatic.SetLocalPreview(true,n=>{prompts++;return true;}) && prompts==2 && opts.LocalAllowed(),"two explicit preview steps");
            Check(monitor.Visibility==Visibility.Visible && manager.Visibility==Visibility.Visible && split.Height.Value==9 && editor.IsReadOnly && !editor.CanUndo && automatic.AlertText()=="",
                "consent restores setup, not a manual copy or auto-start");
            Render(main,"local-enabled");
            Check(editor.TranslatePoint(new System.Windows.Point(),monitor).Y>=monitor.ActualHeight,"quick alert below enabled monitor, not on top of it");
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
            press("DeleteZones");automatic.Areas[0].Card.Get<CheckBox>("MarkDelete").IsChecked=true;
            automatic.SetLocalPreview(false,n=>false);automatic.Poll(capture);
            Check(!opts.LocalAllowed() && calls==4 && opts.Zones.Count==3 && automatic.Areas.All(a=>a.Live==null),"preview off stops capture but preserves zones");
            Check(manager.Visibility==Visibility.Collapsed && monitor.Visibility==Visibility.Collapsed && main.Get<Grid>("DeletePanel").Visibility==Visibility.Collapsed &&
                automatic.AlertText()=="Jita manual" && !editor.CanUndo && automatic.Tactical.Chart.Local.Count==0 && !main.Get<Button>("CopyNames").IsEnabled,
                "manual mode restores only the manual draft and drops local selections, counts and undo history");
            Check(automatic.SetLocalPreview(true,n=>false) && opts.LocalAllowed(),"accepted preview can be re-enabled");
            Check(manager.Visibility==Visibility.Collapsed && monitor.Visibility==Visibility.Visible && main.Get<Button>("ManageZones").Visibility==Visibility.Visible &&
                main.Get<FrameworkElement>("RosterSize").Visibility==Visibility.Visible && editor.IsReadOnly && !main.Get<Button>("CopyAlert").IsEnabled,
                "re-enable saved zones without a stale alert or deletion mode");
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
