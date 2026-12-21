using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Drawing;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
using Brush=System.Windows.Media.Brush;
using Image=System.Windows.Controls.Image;
using Color=System.Windows.Media.Color;
using Rectangle=System.Drawing.Rectangle;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly: AssemblyTitle("Vale Intel Tool")]
[assembly: AssemblyProduct("Vale Intel Tool (VIT)")]
[assembly: AssemblyVersion("3.0.1.0")]
[assembly: AssemblyFileVersion("3.0.1.2")]
[assembly: AssemblyInformationalVersion("3.0.1-beta.2")]

namespace LocalWatch
{
    static class UI
    {
        public static T Get<T>(this FrameworkElement owner,string id) where T:FrameworkElement
        {
            return (T)owner.FindName(id);
        }
        public static T Read<T>(string file) where T:FrameworkElement
        {
            using(var input=Assembly.GetExecutingAssembly().GetManifestResourceStream(file))
                return (T)XamlReader.Load(input);
        }
        static readonly ConcurrentDictionary<string, Brush> inks=new ConcurrentDictionary<string, Brush>(StringComparer.OrdinalIgnoreCase);
        public static Brush Ink(string hex)
        {
            return inks.GetOrAdd(hex,key=>{
                var brush=new SolidColorBrush((Color)System.Windows.Media.ColorConverter.ConvertFromString(key));
                brush.Freeze();return brush;
            });
        }
        public static BitmapSource Source(Bitmap bmp,bool mini)
        {
            int width=mini?Math.Min(92,bmp.Width):bmp.Width,height=mini?Math.Min(48,bmp.Height):bmp.Height;
            var data=bmp.LockBits(new Rectangle(0,0,width,height),System.Drawing.Imaging.ImageLockMode.ReadOnly,System.Drawing.Imaging.PixelFormat.Format32bppRgb);
            try
            {
                var result=BitmapSource.Create(width,height,96,96,PixelFormats.Bgr32,null,data.Scan0,(height-1)*data.Stride+4*width,data.Stride);
                result.Freeze();return result;
            }
            finally { bmp.UnlockBits(data); }
        }
    }

    class Calibration
    {
        public readonly Window Dialog=UI.Read<Window>("Tune.xaml");
        public Calibration(Window main,Bitmap bmp,Zone z,string letter,bool redOnly)
        {
            Dialog.Resources=main.Resources;
            if(main.IsVisible) Dialog.Owner=main;
            Dialog.MaxHeight=Math.Max(480,SystemParameters.WorkArea.Height-15);
            var image=Dialog.Get<Image>("Preview");
            var split=Dialog.Get<Slider>("Split");
            var light=Dialog.Get<Slider>("Light");
            var reset=Dialog.Get<Button>("ResetSelf");
            var note=Dialog.Get<TextBlock>("Note");
            Dialog.Get<TextBlock>("Caption").Text="区域 "+letter+" 校准预览";
            double scale=Math.Max(1,Math.Min(3,418.0/z.Width));
            image.Width=scale*z.Width;image.Height=scale*z.Height;
            split.Maximum=Math.Min(240,z.Width-22);
            split.Value=z.NameStart;light.Value=z.Light;
            if(redOnly) Dialog.Get<TextBlock>("Unknown").Foreground=UI.Ink("#8596AD");
            var countHint=Dialog.Get<TextBlock>("CountHint");
            var outline=Dialog.Get<System.Windows.Shapes.Rectangle>("NumberRect");
            bool selecting=false;
            System.Windows.Point? anchor=null;
            Reading reading=null;
            string cachedKey=null;
            int? cachedPopulation=null;
            Action refresh=()=>{
                z.NameStart=(int)split.Value;z.Light=(int)light.Value;
                Dialog.Get<TextBlock>("SplitLabel").Text="名字起点     "+z.NameStart+" px";
                Dialog.Get<TextBlock>("LightLabel").Text="文字亮度门槛     "+z.Light;
                reading=Reader.Scan(bmp,z);
                if(cachedKey!=reading.CountKey){
                    cachedKey=reading.CountKey;cachedPopulation=null;
                    if(!reading.CountBox.IsEmpty)try{
                        using(var crop=bmp.Clone(reading.CountBox,System.Drawing.Imaging.PixelFormat.Format32bppRgb))
                            cachedPopulation=RosterCount.Recognize(crop);
                    }catch{cachedPopulation=null;}
                }
                reading.Population=cachedPopulation>=reading.Rows.Count?cachedPopulation:null;
                countHint.Text=z.NoPopulation?"仅识别角色名单":reading.CountBox.IsEmpty?"未找到小人头图标，可手动框选旁边的第一个数字。":
                    (z.Population==null?"自动识别":"手动框选")+" "+(reading.Population.HasValue?"本地 "+reading.Population+" 人":"人数未读出，请核对青色框。");
                using(var canvas=(Bitmap)bmp.Clone())
                {
                    Reader.Annotate(canvas,reading,z,redOnly);image.Source=UI.Source(canvas,false);
                }
                Dialog.Get<TextBlock>("Summary").Text=reading.Description()+"  ·  背景 "+reading.BackgroundLight+(reading.BrightBackground?"（偏亮）":"");
                reset.IsEnabled=!String.IsNullOrEmpty(z.SelfHash);
                note.Text=reading.Rows.Count>0?"当前规则会提醒 "+reading.Count(redOnly)+" 人。此处显示框选时的静态画面。":"未找到名单，请调整蓝线、亮度或重新框选。";
            };
            RoutedPropertyChangedEventHandler<double> changed=(s,e)=>{z.SelfHash="";refresh();};
            split.ValueChanged+=changed;light.ValueChanged+=changed;
            Action finish=()=>{
                selecting=false;anchor=null;outline.Visibility=Visibility.Collapsed;image.ReleaseMouseCapture();
                Dialog.Get<Button>("Done").IsEnabled=true;
                Dialog.Get<Button>("PickNumber").Content="框选人数";
                refresh();
            };
            Dialog.Get<Button>("AutoNumber").Click+=delegate{z.Population=null;z.NoPopulation=false;finish();};
            Dialog.Get<Button>("NoNumber").Click+=delegate{z.Population=null;z.NoPopulation=true;finish();};
            Dialog.Get<Button>("PickNumber").Click+=delegate{
                if(selecting){finish();return;}
                selecting=true;Dialog.Get<Button>("Done").IsEnabled=false;
                Dialog.Get<Button>("PickNumber").Content="取消框选";
                countHint.Text="在左图拖框，只含小人头旁第一个数字，留出位数增加的空间。";
            };
            image.MouseLeftButtonDown+=(s,e)=>{
                var p=e.GetPosition(image);
                if(!selecting){split.Value=Math.Round(p.X/scale);return;}
                anchor=p;image.CaptureMouse();e.Handled=true;
            };
            Func<System.Windows.Point,Rect> boxAt=p=>new Rect(anchor.Value,new System.Windows.Point(Math.Max(0,Math.Min(image.Width,p.X)),Math.Max(0,Math.Min(image.Height,p.Y))));
            image.MouseMove+=(s,e)=>{
                if(!anchor.HasValue)return;
                var box=boxAt(e.GetPosition(image));outline.Visibility=Visibility.Visible;
                Canvas.SetLeft(outline,box.Left);Canvas.SetTop(outline,box.Top);
                outline.Width=box.Width;outline.Height=box.Height;
            };
            image.MouseLeftButtonUp+=(s,e)=>{
                if(!anchor.HasValue)return;
                var box=boxAt(e.GetPosition(image));
                int left=(int)(box.Left/scale),top=(int)(box.Top/scale);
                var manual=new PopulationBox{X=left,Y=top,Width=Math.Min(bmp.Width,(int)Math.Ceiling(box.Right/scale))-left,
                    Height=Math.Min(bmp.Height,(int)Math.Ceiling(box.Bottom/scale))-top};
                if(!manual.Fits(bmp.Width,bmp.Height) || manual.Y+manual.Height>=bmp.Height-4){
                    finish();countHint.Text="请只框住人数，数字框下方须留出角色名单。";return;
                }
                z.NoPopulation=false;z.Population=manual;finish();
            };
            image.MouseRightButtonDown+=(s,e)=>{
                if(selecting){finish();return;}
                double y=e.GetPosition(image).Y/scale;
                var row=reading.Rows.FirstOrDefault(r=>r.Top-1<=y && r.Bottom+1>=y);
                if(row==null || row.Kind!=Relation.Unknown) {note.Text="只能选择中立或未知的名字行。";return;}
                z.SelfHash=row.Signature;refresh();
            };
            reset.Click+=delegate{z.SelfHash="";refresh();};
            Dialog.Get<Button>("Done").Click+=delegate{
                z.HasHeader=!z.NoPopulation && z.Population==null && !reading.CountBox.IsEmpty;
                Dialog.DialogResult=true;
            };
            refresh();
        }
    }

    class RegionView
    {
        public readonly Border Card=UI.Read<Border>("Slot.xaml");
        public readonly Zone Zone;
        public Alarm Alarm=new Alarm();
        public LocalDelay Delay=new LocalDelay();
        public RosterGuard Guard=new RosterGuard();
        public string Paused="";
        internal bool infoHot;
        string infoText="";
        public IntPtr Source;
        public string ClientSystem="";
        public void InvalidateReading()
        {
            Delay.Reset();Alarm=new Alarm();Live=null;Stable=false;Previous="";
        }
        public bool Failed;
        public Locator Locator=new Locator();
        public RosterCount Counter=new RosterCount();
        public Reading Live;
        public string Previous="";
        public bool Stable;
        public RegionView(Zone zone) { Zone=zone; }
        public string Label {get{return "区域 "+Zone.Id;}}
        public void Clear()
        {
            Counter=new RosterCount();InvalidateReading();Guard=new RosterGuard();Failed=false;Paused="";Source=IntPtr.Zero;ClientSystem="";
            Card.Get<TextBlock>("Number").Text="#"+Zone.Id;
            Card.Get<TextBlock>("Device").Text="屏幕 "+Zone.Device.Replace(@"\\.\DISPLAY","");
            Card.Get<TextBlock>("Title").Text="待定位";
            Card.Get<TextBlock>("DeleteDetails").Text=Zone.Width+" × "+Zone.Height+" px     ("+Zone.X+", "+Zone.Y+")";
            Card.Get<TextBlock>("Title").ToolTip=Zone.Device+"  ("+Zone.X+", "+Zone.Y+")";
            Card.Get<CheckBox>("Enable").IsChecked=Zone.Enabled;
            Card.Get<Image>("Shot").Source=null;
            Info(Zone.Enabled?"已保存 等待监控":"已停用",false);
        }
        public void Info(string text,bool hot)
        {
            var block=Card.Get<TextBlock>("Info");
            block.Text=text;block.ToolTip=text;
            infoHot=hot;
            infoText=text;
            block.SetResourceReference(TextBlock.ForegroundProperty,hot?"WarnFg":"Dim");
            Card.SetResourceReference(Border.BorderBrushProperty,hot?"WarnLine":"LineBrush");
        }
    }

    partial class Dashboard
    {
        public readonly Window Main=UI.Read<Window>("Main.xaml");
        public readonly List<RegionView> Areas=new List<RegionView>();
        internal readonly Tactical Tactical;
        readonly Settings config;
        readonly bool interactive;
        readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(550)};
        readonly Stopwatch watch=Stopwatch.StartNew();
        readonly Chime sound=new Chime();
        readonly WindowGuard windows=new WindowGuard();
        bool running,muted,editing,busy,exiting;
        Updater.ReleaseInfo latestRelease;
        IntPtr handle;
        TextBox input;
        ListBox results;
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd,int id,uint modifiers,uint key);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd,int id);
        [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out NativeRect rect);
        [StructLayout(LayoutKind.Sequential)] struct NativeRect { public int Left,Top,Right,Bottom; }

        public const string SmtUrl="https://github.com/Slazanger/SMT";
        public const string CcpPolicyUrl="https://support.eveonline.com/hc/en-us/articles/8564030965660-Third-Party-Policies";
        static void OpenLink(string url)
        {
            try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}catch{}
        }
        public static Window CreateWelcome(Window main,Action onAccept=null)
        {
            var win=UI.Read<Window>("Welcome.xaml");
            if(main!=null){win.Resources=main.Resources;if(main.IsVisible)win.Owner=main;}
            win.Icon=Brand.Mark;
            win.Get<Image>("WelcomeLogo").Source=Brand.Mark;
            win.Get<TextBlock>("WelcomeVersion").Text=Updater.CurrentVersion;
            win.Get<Button>("WelcomeSmtLink").Click+=delegate{OpenLink(SmtUrl);};
            win.Get<Button>("WelcomePolicyLink").Click+=delegate{OpenLink(CcpPolicyUrl);};
            RiskNotice.Populate(win.Get<StackPanel>("RiskNoticeBody"));
            var accept=win.Get<Button>("AcceptWelcome");
            if(onAccept!=null){
                var elapsed=new Stopwatch();
                var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
                object label=accept.Content;
                accept.IsEnabled=false;accept.Content="请阅读账号风险（5 秒）";
                win.ContentRendered+=delegate{if(!elapsed.IsRunning){elapsed.Start();timer.Start();}};
                timer.Tick+=delegate{
                    int left=LocalRiskDialog.Remaining(elapsed.ElapsedMilliseconds);
                    if(left>0){accept.Content="请阅读账号风险（"+left+" 秒）";return;}
                    timer.Stop();accept.Content=label;accept.IsEnabled=true;
                };
                win.Closed+=delegate{timer.Stop();};
            }
            accept.Click+=delegate{
                if(!accept.IsEnabled)return;
                if(onAccept!=null)onAccept();
                win.Close();
            };
            return win;
        }
        void MarkWelcomeSeen()
        {
            if(config.FirstRunSeen)return;
            config.FirstRunSeen=true;
            config.LastSeenVersion=Updater.CurrentVersion;
            Save();
        }
        internal static Window CreateChanges(Window owner)
        {
            var win=UI.Read<Window>("Changes.xaml");
            win.Resources=owner.Resources;win.Icon=Brand.Mark;
            win.MaxHeight=Math.Max(win.MinHeight,SystemParameters.WorkArea.Height-24);
            if(owner.IsVisible)win.Owner=owner;
            win.Get<Button>("CloseChanges").Click+=delegate{win.Close();};
            win.Get<Button>("OpenRiskNotice").Click+=delegate{RiskNotice.Show(win);};
            return win;
        }
        internal void ShowChangesOnce(Action<Window> display)
        {
            if(!config.NeedsUpdateNotice())return;
            display(CreateChanges(Main));
            config.LastSeenVersion=Updater.CurrentVersion;
            Save();
        }
        internal Window CreateWelcomeDialog(){return CreateWelcome(Main,config.FirstRunSeen?null:(Action)MarkWelcomeSeen);}
        internal void ShowWelcomeDialog(){CreateWelcomeDialog().ShowDialog();}
        public static Window CreateAbout(Window main,Updater.ReleaseInfo latest=null,Action openWelcome=null)
        {
            var win=UI.Read<Window>("About.xaml");
            win.Resources=main.Resources;win.Icon=Brand.Mark;
            if(main.IsVisible)win.Owner=main;
            win.Get<Image>("AboutLogo").Source=Brand.Mark;
            var status=win.Get<TextBlock>("AboutUpdate");
            if(latest!=null && latest.IsNewer){
                status.Text="发现新版本 "+latest.Tag+"（当前 "+Updater.CurrentVersion+"）";
                status.SetResourceReference(TextBlock.ForegroundProperty,"WarnFg");
            }else if(latest!=null && !String.IsNullOrEmpty(latest.Version)){
                status.Text="已是最新版本 "+Updater.CurrentVersion;
            }else status.Text="当前版本 "+Updater.CurrentVersion;
            win.Get<Button>("OpenReleases").Click+=delegate{OpenLink(Updater.ReleasesPageUrl);};
            win.MaxHeight=Math.Max(350,SystemParameters.WorkArea.Height-24);
            win.Get<Button>("OpenChanges").Click+=delegate{CreateChanges(win).ShowDialog();};
            win.Get<Button>("OpenRiskNotice").Click+=delegate{RiskNotice.Show(win);};
            win.Get<Button>("OpenSmt").Click+=delegate{OpenLink(SmtUrl);};
            win.Get<Button>("OpenWelcome").Click+=delegate{
                if(openWelcome!=null)openWelcome();
                else CreateWelcome(win.IsVisible?win:main).ShowDialog();
            };
            win.Get<Button>("CloseAbout").Click+=delegate{win.Close();};
            return win;
        }
        internal Window CreateAboutDialog()
        {
            Window about=null;
            about=CreateAbout(Main,latestRelease,delegate{
                var guide=CreateWelcomeDialog();
                if(about.IsVisible)guide.Owner=about;
                guide.ShowDialog();
            });
            BindUpdateControls(about);
            return about;
        }
        public static Window Sample(Window main)
        {
            var demo=UI.Read<Window>("Sample.xaml");
            demo.Resources=main.Resources;
            var tag=demo.Get<Border>("Tag");
            string[] ids={"Good","White","Missing","Yellow","Orange","Red"};
            string[] colors={"#206FC9","#DBDEE5","#141B27","#FBDD14","#EF791B","#DB2121"};
            for(int i=0;i<ids.Length;i++)
            {
                int k=i;
                demo.Get<Button>(ids[i]).Click+=delegate{
                    tag.Background=UI.Ink(colors[k]);
                    demo.Get<TextBlock>("Symbol").Text=k==2?"":k==0?"+":"−";
                };
            }
            return demo;
        }
        public Dashboard(Settings initial,bool interactive,Universe atlas=null)
        {
            config=initial;this.interactive=interactive;
            if(interactive)Lookup.ConfigureMemory(config,delegate{
                if(Main.Dispatcher.CheckAccess())Save();
                else Main.Dispatcher.BeginInvoke(new Action(Save));
            });
            DisplayTime.Local=config.LocalTime;
            Main.Icon=Brand.Mark;Main.Get<Image>("Logo").Source=Brand.Mark;
            Main.Get<Image>("TitleLogo").Source=Brand.Mark;
            Main.Get<Image>("Wordmark").Source=Brand.Wordmark;
            Main.Get<Button>("WinMin").Click+=delegate{Main.WindowState=WindowState.Minimized;};
            Main.Get<Button>("WinMax").Click+=delegate{Main.WindowState=Main.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized;};
            Main.Get<Button>("WinClose").Click+=delegate{Main.Close();};
            Main.Get<Button>("UpdateBadge").Click+=delegate{UpdateClicked(Main);};
            RenderUpdate();
            SetupWindowSize();
            Main.Get<Button>("TimeMode").Click+=delegate{ToggleTime();};
            var viewport=Main.Get<Grid>("WindowArea");
            var workspace=Main.Get<Grid>("Workspace");
            viewport.SizeChanged+=(s,e)=>{
                var size=e.NewSize;
                if(size.Width<1 || size.Height<1)return;
                double scale=Math.Min(1,Math.Min(size.Width/1600,size.Height/920));
                workspace.Width=Math.Max(1600,Math.Floor(size.Width/scale));
                workspace.Height=Math.Max(920,Math.Floor(size.Height/scale));
            };
            foreach(var z in config.Zones)Attach(z);
            UpdateAreas();
            Main.Get<Button>("AddZones").Click+=delegate{Edit(null,true);};
            Main.Get<Button>("DeleteZones").Click+=delegate{ShowDeletion(null);};
            Main.Get<Button>("CancelDelete").Click+=delegate{CloseDeletion();};
            Main.Get<Button>("ConfirmDelete").Click+=delegate{
                var chosen=SelectedForDeletion();
                if(chosen.Length>0)Remove(chosen);
            };
            Main.PreviewKeyDown+=(sender,e)=>{
                if(e.Key!=System.Windows.Input.Key.Escape)return;
                if(Main.Get<Border>("ReviewPanel").Visibility==Visibility.Visible)Main.Get<Border>("ReviewPanel").Visibility=Visibility.Collapsed;
                else if(Main.Get<Border>("ScreenFieldsPanel").Visibility==Visibility.Visible)Main.Get<Button>("ScreenFieldsButton").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                else if(Main.Get<Grid>("DeletePanel").Visibility==Visibility.Visible)CloseDeletion();
                else if(Main.Get<Grid>("OptionsBar").Visibility==Visibility.Visible)Main.Get<Grid>("OptionsBar").Visibility=Visibility.Collapsed;
                else if(Main.Get<Border>("Drawer").Visibility==Visibility.Visible)SetDrawer(false);
                else if(Zoning)SetZones(false);
                else return;
                e.Handled=true;
            };
            Main.Get<Button>("Toggle").Click+=delegate{Toggle();};
            var auto=Main.Get<CheckBox>("AutoMonitor");
            auto.IsChecked=config.AutoMonitor;
            auto.Click+=delegate{config.AutoMonitor=auto.IsChecked==true;Save();};
            var preview=Main.Get<CheckBox>("LocalPreview");
            preview.Click+=delegate{
                bool enable=preview.IsChecked==true;
                preview.IsChecked=config.LocalAllowed();
                SetLocalPreview(enable,step=>new LocalRiskDialog(Main,step).ShowDialog()==true);
            };
            UpdatePreviewControls();
            Main.Get<Button>("Mute").Click+=delegate{Mute();};
            Main.Get<Button>("ClearLog").Click+=delegate{Main.Get<StackPanel>("Log").Children.Clear();};
            SetupRange();
            SetupEdgeScreens();
            Main.Get<Button>("EdgeTiming").Click+=delegate{EdgeTimingDialog().ShowDialog();};
            var edgeToggle=Main.Get<CheckBox>("EdgeAlerts");
            edgeToggle.IsChecked=config.EdgeAlerts;
            edgeToggle.Click+=delegate{config.EdgeAlerts=edgeToggle.IsChecked==true;if(!config.EdgeAlerts)CloseEdges();Save();};
            var left=Main.Get<CheckBox>("EdgeLeft");
            left.IsChecked=config.EdgeLeft;
            left.Click+=delegate{config.EdgeLeft=left.IsChecked==true;if(edge!=null){edge.Close();edge=null;}Save();};
             var scans=Main.Get<CheckBox>("DScanEnabled");
             scans.IsChecked=config.DScanEnabled;
             scans.Click+=delegate{config.DScanEnabled=scans.IsChecked==true;Tactical.ResetScans();Save();};
             var covertReview=Main.Get<CheckBox>("AutoCovertReview");
             covertReview.IsChecked=config.AutoCovertReview;
             covertReview.Click+=delegate{config.AutoCovertReview=covertReview.IsChecked==true;Save();Tactical.UpdateOverlay();};
             Main.Get<Button>("TestWormhole").Click+=delegate{Play(1,Cue.Wormhole);ShowEdge(Cue.Wormhole,1,"4-HWWF  /  试听","侦察员  ·  发现虫洞");};
            var lossToggle=Main.Get<CheckBox>("BigLossAlerts");
            lossToggle.IsChecked=config.BigLossAlerts;
            lossToggle.Click+=delegate{config.BigLossAlerts=lossToggle.IsChecked==true;Save();};
            Main.Get<Button>("TestLocal").Click+=delegate{Play(3,Cue.Local);ShowEdge(Cue.Local,3,"4-HWWF  /  试听","本地名单  ·  预警目标 1 人");};
            Main.Get<Button>("TestLoss").Click+=delegate{Play(1,Cue.BigLoss);ShowEdge(Cue.BigLoss,1,"夜神级  /  13.70 B ISK","吉他  ·  试听示例，非真实 KM");};
            Main.Get<Button>("HistoryToggle").Click+=delegate{SetHistory(!config.ShowHistory);};
            Main.Get<Button>("TestDetails").Click+=delegate{Play(2,Cue.Details);};
            Main.Get<Button>("TestSuspect").Click+=delegate{Play(2,Cue.Suspected);};
            Main.Get<Button>("TestConfirmed").Click+=delegate{Play(2,Cue.Confirmed);};
            Main.Get<Button>("TestConfirmed").ToolTip=PilotWatch.HistoryHelp;
            Main.Get<Button>("TestClear").Click+=delegate{Play(1,Cue.Clear);};
            Main.Get<Button>("TestBurst").Click+=delegate{Play(2,Cue.KillBurst);};
            Main.Get<Button>("TestSpike").Click+=delegate{Play(3,Cue.MassEntry);ShowEdge(Cue.MassEntry,3,"4-HWWF  /  试听","短时间大量进人  ·  +20 人");};
            Main.Get<Button>("TestHork").Click+=delegate{Play(3,Cue.Horkkisen);};
            Main.Get<Button>("TestWhite").Click+=delegate{Play(1);};
            Main.Get<Button>("ThemeButton").Click+=delegate{OpenThemeMenu();};
            SetupSpikeSettings();
            Main.Get<Button>("TestOrange").Click+=delegate{Play(2);};
            Main.Get<Button>("TestRed").Click+=delegate{Play(3);};
            Main.Get<Slider>("Vol").Value=config.Volume;
            Main.Get<TextBlock>("VolLabel").Text=config.Volume+"%";
            Main.Get<Slider>("Vol").ValueChanged+=(s,e)=>{
                config.Volume=(int)Math.Round(e.NewValue);
                Main.Get<TextBlock>("VolLabel").Text=config.Volume+"%";
            };
            Main.Get<CheckBox>("Pin").Click+=delegate{Main.Topmost=Main.Get<CheckBox>("Pin").IsChecked==true;};
            Main.Get<CheckBox>("RedOnly").IsChecked=config.RedOnly;
            Main.Get<CheckBox>("RedOnly").Click+=delegate{
                config.RedOnly=Main.Get<CheckBox>("RedOnly").IsChecked==true;
                foreach(var area in Areas)area.Clear();
                UpdateRule();Save();RefreshReport();
            };
            Main.Get<Button>("Less").Click+=delegate{Adjust(-5);};
            Main.Get<Button>("More").Click+=delegate{Adjust(5);};
            Main.Get<Button>("Demo").Click+=delegate{
                var demo=Sample(Main);
                IntPtr demoHandle=IntPtr.Zero;
                demo.SourceInitialized+=delegate{demoHandle=new WindowInteropHelper(demo).Handle;windows.Demos.Add(demoHandle);};
                demo.Closed+=delegate{windows.Demos.Remove(demoHandle);};
                var area=SystemParameters.WorkArea;
                demo.Left=Main.Left>area.Left+demo.Width && Main.Left<area.Right?Main.Left-demo.Width-4:area.Right-demo.Width;
                demo.Top=area.Top+32;demo.Show();
            };
            Main.Get<Button>("About").Click+=delegate{
                var about=CreateAboutDialog();
                about.ShowDialog();
            };
            Main.Get<Button>("OpenManual").Click+=delegate{OpenManual();};
            Main.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.F1){e.Handled=true;OpenManual();}};
            Main.Get<Button>("Help").Click+=delegate{
                MessageBox.Show(Main,
                    "1. 无需开启监控即可在「快速预警」手填、编辑和复制。点「插入星系」插入星图选中的星系，未选择时使用当前位置。\n\n"+
                    "2. 自动读屏有封号风险。若决定使用，请在齿轮中勾选「启用本地预警功能（灰度）」并完成两次风险确认。保持 EVE 窗口化或无边框，打开本地紧凑成员列表。在「选区管理」点「新增选区」，连续框选顶部人数、色标和名字。右键撤销，回车完成，Esc 取消。逐个校准名字起点并保存。无图标按本人排除，务必保留完整图标列。蓝绿紫为友方，白黄橙红计入非友善。\n\n"+
                    "3. 在同一选区列表点「删除」或「批量删除」，勾选后确认。可在列表上方关闭「启动时监控」。切窗或遮挡时自动暂缓，恢复后本地目标持续可见约 2.2 秒再响。颜色和文字识别可能误报或漏报，未显示的成员无法检测。\n\n"+
                    "4. 点选区的「设星系」，框选英文星系名，或清除框选后手填。无需绑定账号。情报按星系分组，在名单下方编辑后点「复制预警」。请先核对地名和角色名。\n\n"+
                    "5. 在游戏名单内 Ctrl+A、Ctrl+C，再按 Ctrl+Alt+L 查询。查询时向国际服 ESI 提交名字。点击数字复制 ID，点击 zKB 查看战绩，点击「☆ 关注」加入特别关注。点击「分析名单」会在 LocalThreat 创建可通过链接查看的报告，并查询 zKB。\n\n"+
                    "6. 点击左上监控星系切换名单和预警，地图跟随定位。三个战报分页和附近低安每星系 2 分钟内 6 条 PvP 舰船损失触发 BR，其他星系 15 条，不受不预警星系设置影响。左侧栏可打开「角色查询」。\n\n"+
                    "7. 左下角「预警规则」可填多个频道名片段和可选正文关键词，逗号分隔。左侧栏可框选聊天正文，用链接颜色增强已匹配日志。请禁用游戏频道的「浅色背景」。气泡显示近期报告，星系名旁的 * 表示推断位置。悬停列表查看原文，箭头表示同名目标的连续报点。气泡名字可打开 zKB。隐投关注会自动查询 ESI 和 zKB，按舰型、诱导装配与近期损失分级，普通星门两跳内可与轻拦联判。名单与最后目击在本机保存，可能误报。按 F1 查阅使用手册。左侧齿轮「声音与预警设置」可开关桌面滑条、试听进人音效及启用全宇宙 ≥10B ISK 乐子提醒。\n\n"+
                    "8. 星图悬停预览路线，单击固定并显示从当前位置到目标的直线光年，右键星系取消选择。「我的位置」选中当前星系。点「跳桥」可重读程序目录下的 JumpBridges.txt、选择作者版或订阅在线表，勾选「使用跳桥」加入寻路。选中星系点「设为基准点」，可选泰坦 6 光年或黑隐 8 光年。4-H 距离环常显星门，悬停高亮直连出口；静/特/对全图沿星门就近显示低安。全宇宙内可聚焦周边。单星域及北部、西部联合图可切换星门拓扑与官方 2D。官方坐标按区域宽高铺开，密集处请放大。4-H 距离环按真实光年分层，图上间距不代表距离。气泡右上角可关闭本条提示。拖动模块分隔线调整布局。\n\n9. 声音设置可输入跳数，或试听补充情报和隐投音。同一轮普通预警最多响两次，新增情报单独提醒。点击顶部时钟切换本地时间与 UTC。最小化后点托盘图标恢复。左侧栏「事件记录」显示本次运行最近 200 条事件，静音时仍记录。单击或按 Enter 查看详情，再点「星图定位」；BR 可重开主站或备用入口。\n\n"+
                    "点事件记录中的星系名可定位并重看气泡，霍尔吉森活动在 4-H 伞图提示。", "使用说明");
            };
            UpdateRule();
            SetUpWorkspace();SetUpLookup();SetUpIntel();
            Tactical=new Tactical(this,config,interactive,atlas);
            ApplyTheme(config.Theme,false);
            DisplaySpikeSettings();
            timer.Tick+=delegate{Poll(Reader.Capture);};
            if(config.LocalAllowed()){
                if(!AnyZone())Log("框选并校准本地名单后，点击「开始监控」。",false);
                Log("自动读屏预警有账号风险，请先查看 CCP 第三方政策。",true);
            }
            Main.Closed+=delegate{names.Dispose();};
            if(!interactive)return;
            // Block input and global hotkeys even before the first render callback.
            Main.IsEnabled=config.FirstRunSeen;
            Main.ContentRendered+=OnFirstDisplay;
            Main.SourceInitialized+=delegate{
                handle=new WindowInteropHelper(Main).Handle;
                SetupTray();
                HwndSource.FromHwnd(handle).AddHook(Hook);
                bool l=RegisterHotKey(handle,1,0x4003,0x4c),m=RegisterHotKey(handle,2,0x4003,0x4d);
                Main.Get<TextBlock>("KeysHelp").Text=l?"Ctrl+Alt+L  查询剪贴板名单":"查询热键被占用";
                Main.Get<Button>("Mute").ToolTip=m?"Ctrl+Alt+M  静音":"静音热键被占用";
            };
            Main.Closed+=delegate{
                exiting=true;StopUpdate();timer.Stop();sound.Dispose();CloseEdges();if(historyWindow!=null)historyWindow.Close();
                if(handle!=IntPtr.Zero){UnregisterHotKey(handle,1);UnregisterHotKey(handle,2);}
                Save();
            };
        }
        IntPtr Hook(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled)
        {
            // WM_ACTIVATE supplies the window that just lost focus, including brief switches between polls.
            if(msg==6 && (wp.ToInt64()&0xffff)!=0 && config.FirstRunSeen){
                ObserveClient(lp);
                if(selectClient && !editing && !exiting)RefreshReport();
            }
            if(msg==0x0312 && !editing && Main.IsEnabled)
            {
                handled=true;
                if(wp.ToInt32()==2) Mute();
                if(wp.ToInt32()==1 && !busy)
                {
                    RestoreMain();SetDrawer(true);if(!busy && Paste()) Search();
                }
            }
            return IntPtr.Zero;
        }

        public void Log(string msg,bool warn)
        {
            var panel=Main.Get<StackPanel>("Log");
            var stamp=DateTime.UtcNow;
            var t=new TextBlock{Tag=stamp,ToolTip=DisplayTime.Both(stamp),Text=DisplayTime.Clock(stamp)+"     "+msg,FontSize=13,
                Margin=new Thickness(0,2,0,3),TextWrapping=TextWrapping.Wrap};
            t.SetResourceReference(TextBlock.ForegroundProperty,warn?"WarnFg":"SubText");
            panel.Children.Insert(0,t);
            if(panel.Children.Count>100)panel.Children.RemoveAt(100);
            Main.Get<ScrollViewer>("History").ScrollToTop();
        }
        internal void Save()
        {
            if(!interactive || !config.FirstRunSeen)return;
            try{config.Save();}catch(Exception e){Log("设置未保存 "+e.Message,true);}
        }
        void RenderZoneCount()
        {
            Main.Get<TextBlock>("ZoneCount").Text=Areas.Count==0?"支持跨屏连续框选":
                "已启用 "+Areas.Count(a=>a.Zone.Enabled)+" / "+Areas.Count+"   "+Areas.Select(a=>a.Zone.Device).Distinct().Count()+" 块屏幕";
        }
        void UpdateAreas()
        {
            Main.Get<Button>("DeleteZones").IsEnabled=Areas.Count>0;
            Main.Get<StackPanel>("NoZones").Visibility=Areas.Count==0?Visibility.Visible:Visibility.Collapsed;
            RenderZoneCount();
            if(running && !AnyZone())Toggle();
            if(intelReady){SizeRoster();RefreshReport();}
        }
        RegionView Attach(Zone z)
        {
            var area=new RegionView(z);
            Areas.Add(area);
            var card=area.Card;
            Main.Get<StackPanel>("ZoneList").Children.Add(card);
            card.Get<CheckBox>("Enable").Click+=delegate{
                z.Enabled=card.Get<CheckBox>("Enable").IsChecked==true;
                area.Clear();UpdateAreas();Save();
            };
            card.Get<Button>("Select").Click+=delegate{Edit(area,true);};
            card.Get<Button>("Place").Click+=delegate{ConfigurePlace(area);};
            card.Get<Button>("Tune").Click+=delegate{Edit(area,false);};
            card.Get<Button>("Remove").Click+=delegate{ShowDeletion(area);};
            var mark=card.Get<CheckBox>("MarkDelete");
            mark.Checked+=delegate{UpdateDeletion();};
            mark.Unchecked+=delegate{UpdateDeletion();};
            area.Clear();
            return area;
        }
        RegionView[] SelectedForDeletion()
        {
            return Areas.Where(a=>a.Card.Get<CheckBox>("MarkDelete").IsChecked==true).ToArray();
        }
        void UpdateDeletion()
        {
            if(Main.Get<Grid>("DeletePanel").Visibility!=Visibility.Visible)return;
            int count=SelectedForDeletion().Length;
            Main.Get<TextBlock>("DeleteSummary").Text="已选 "+count+" / "+Areas.Count;
            var confirm=Main.Get<Button>("ConfirmDelete");
            confirm.IsEnabled=count>0;
            confirm.Content=count>0?"确认删除 "+count+" 个":"确认删除";
        }
        void ShowDeletion(RegionView initial)
        {
            if(editing || !config.LocalAllowed() || Areas.Count==0)return;
            if(!Zoning)SetZones(true);
            SetDeletionMode(true,initial);
            if(initial!=null)initial.Card.BringIntoView();
            Main.Get<Button>("CancelDelete").Focus();
        }
        void CloseDeletion()
        {
            if(Main.Get<Grid>("DeletePanel").Visibility==Visibility.Visible)SetDeletionMode(false,null);
        }
        void SetDeletionMode(bool deleting,RegionView initial)
        {
            var normal=deleting?Visibility.Collapsed:Visibility.Visible;
            var selection=deleting?Visibility.Visible:Visibility.Collapsed;
            Main.Get<Grid>("ZoneTools").Visibility=normal;
            Main.Get<Button>("Demo").Visibility=normal;
            Main.Get<Grid>("DeletePanel").Visibility=selection;
            foreach(var area in Areas){
                var card=area.Card;
                var check=card.Get<CheckBox>("MarkDelete");
                check.Visibility=selection;
                check.IsChecked=deleting && initial==area;
                card.Get<Grid>("Actions").Visibility=normal;
                card.Get<TextBlock>("DeleteDetails").Visibility=selection;
                card.Get<CheckBox>("Enable").Visibility=normal;
            }
            if(deleting){
                Main.Get<TextBlock>("ZoneCount").Text="删除后会一并清除所选区域的校准和定位设置";
                UpdateDeletion();
            }else RenderZoneCount();
        }
        internal void Remove(params RegionView[] selectedAreas)
        {
            var removed=selectedAreas.Where(Areas.Contains).Distinct().ToArray();
            if(removed.Length==0)return;
            CloseDeletion();
            foreach(var area in removed){
                Areas.Remove(area);
                config.Zones.Remove(area.Zone);
                Main.Get<StackPanel>("ZoneList").Children.Remove(area.Card);
            }
            feedbackUntil=0;
            UpdateAreas();Save();
            Tactical.RefreshHome();
            Log("已删除选区 "+String.Join("、",removed.Select(a=>"#"+a.Zone.Id)),false);
        }
        internal RegionView Commit(RegionView target,Zone candidate)
        {
            if(target==null)
            {
                candidate.Id=config.NextId();
                config.Zones.Add(candidate);
                target=Attach(candidate);
                Main.Get<ScrollViewer>("ZoneScroll").ScrollToEnd();
            }
            else
            {
                // Keep the stable ID, enable switch and existing event bindings.
                var z=target.Zone;
                z.X=candidate.X;z.Y=candidate.Y;z.Width=candidate.Width;z.Height=candidate.Height;
                z.Population=candidate.Population;z.NoPopulation=candidate.NoPopulation;z.HasHeader=candidate.HasHeader;
                z.Device=candidate.Device;z.NameStart=candidate.NameStart;z.Light=candidate.Light;z.SelfHash=candidate.SelfHash;
                target.Clear();
            }
            UpdateAreas();Save();
            Log(target.Label+" 已保存 "+candidate.Width+" × "+candidate.Height,false);
            return target;
        }
        async void Edit(RegionView target,bool select)
        {
            if(editing || !ConfirmLocalRisk())return;
            CloseDeletion();
            editing=true;timer.Stop();CloseEdges();if(historyWindow!=null)historyWindow.Hide();Main.Hide();
            try
            {
                await Task.Delay(260);
                List<Zone> pending;
                if(select)
                {
                    var saved=config.Zones.Where(z=>target==null || z!=target.Zone);
                    using(var p=new Picker(target==null,saved))
                    {
                        p.ShowDialog();if(p.Result==null)return;
                        pending=p.Result;
                    }
                }
                else pending=new List<Zone>{target.Zone.Copy()};
                for(int i=0;i<pending.Count && !exiting;i++)
                {
                    var z=pending[i];
                    Main.Hide();
                    await Task.Delay(200);
                    if(exiting)return;
                    try
                    {
                        using(var bmp=Reader.Capture(z))
                        {
                            Main.Show();Main.Activate();
                            string number=(target==null?config.NextId():target.Zone.Id).ToString();
                            var calibration=new Calibration(Main,bmp,z,number,config.RedOnly);
                            if(pending.Count>1)
                            {
                                calibration.Dialog.Get<TextBlock>("Caption").Text="校准名单    "+(i+1)+" / "+pending.Count;
                                calibration.Dialog.Get<Button>("Cancel").Content="跳过此区";
                                if(i+1<pending.Count)calibration.Dialog.Get<Button>("Done").Content="保存并继续";
                            }
                            if(calibration.Dialog.ShowDialog()!=true)continue;
                            var area=Commit(target,z);SetZones(true);
                            if(area.Zone.Enabled)ShowReading(area,bmp,Reader.Scan(bmp,z),false);
                        }
                    }
                    catch(Exception ex){Log("第 "+(i+1)+" 个选区失败 "+ex.Message,true);}
                }
            }
            catch(Exception ex){Log("选区失败 "+ex.Message,true);}
            finally{
                if(!exiting){Main.Show();Main.Activate();if(config.ShowHistory)SetHistory(true);if(running)timer.Start();}
                editing=false;ResetIntel();
            }
        }
        void UpdateRule()
        {
            Main.Get<TextBlock>("Delay").Text=config.Repeat==0?"不重复":config.Repeat+" 秒";
        }
        void Adjust(int by)
        {
            config.Repeat=Math.Max(0,Math.Min(120,config.Repeat+by));UpdateRule();Save();
            foreach(var area in Areas)area.Alarm=new Alarm();
        }
        internal void ApplyTheme(string id,bool persist=true)
        {
            var palette=Themes.Find(id);
            Themes.Current=palette;
            config.Theme=palette.Id;
            string fontId=config.EffectiveFontStyle();
            config.FontStyle=fontId;
            config.CuteFont=fontId!="default";
            Themes.ApplyResources(Main.Resources,palette,fontId);
            if(historyWindow!=null){
                Themes.ApplyResources(historyWindow.Resources,palette,fontId);
                historyWindow.FontFamily=Themes.ActiveUiFontFamily;
                historyWindow.Get<ListBox>("HistoryRows").Items.Refresh();
            }
            Main.FontFamily=Themes.ActiveUiFontFamily;
            var wmBadge=Main.FindName("WordmarkBadge") as Border;
            if(wmBadge!=null)wmBadge.Background=palette.Light?UI.Ink("#18181B"):System.Windows.Media.Brushes.Transparent;
            var themeBtn=Main.Get<Button>("ThemeButton");
            var fontOpt=Themes.FindFont(fontId);
            themeBtn.ToolTip="界面配色 当前："+palette.Name+" / "+fontOpt.Name+"\n点击切换 "+Themes.All.Length+" 套配色与 "+Themes.Fonts.Length+" 款字体";
            var toggle=Main.Get<Button>("Toggle");
            toggle.Background=UI.Ink(running?"#FDA4AF":palette.PrimaryBg);
            toggle.Foreground=UI.Ink(running?"#09090B":palette.PrimaryFg);
            Main.Get<Button>("ManageZones").Background=UI.Ink(Zoning?palette.Active:"Transparent");
            Main.Get<Button>("LookupTab").Background=UI.Ink(Main.Get<Border>("Drawer").Visibility==Visibility.Visible?palette.Active:"Transparent");
            Main.Get<Button>("HistoryToggle").Background=UI.Ink(config.ShowHistory?palette.Active:"Transparent");
            if(Tactical!=null){
                Tactical.Chart.ApplyTheme(palette);
                Tactical.RefreshTheme();
            }
            stripStamp=null;
            Main.Get<ListBox>("Roster").Items.Refresh();
            if(intelReady)RefreshReport();
            foreach(var area in Areas){
                var info=area.Card.Get<TextBlock>("Info");
                area.Info(info.Text,area.infoHot);
            }
            if(edge!=null)edge.RefreshTheme();
            if(persist)Save();
        }
        internal void ApplyFontStyle(string fontId,bool persist=true)
        {
            var opt=Themes.FindFont(fontId);
            config.FontStyle=opt.Id;
            config.CuteFont=opt.Id!="default";
            ApplyTheme(config.Theme,persist);
        }
        internal void ApplyCuteFont(bool enabled,bool persist=true)
        {
            ApplyFontStyle(enabled?"cute":"default",persist);
        }
        void OpenThemeMenu()
        {
            var anchor=Main.Get<Button>("ThemeButton");
            var menu=new ContextMenu{PlacementTarget=anchor,Placement=System.Windows.Controls.Primitives.PlacementMode.Right};
            menu.Items.Add(new MenuItem{Header="界面配色方案",IsEnabled=false});
            menu.Items.Add(new Separator());
            foreach(var theme in Themes.All){
                var choice=theme;
                var row=new StackPanel{Orientation=Orientation.Horizontal};
                var swatch=new Border{Width=16,Height=16,CornerRadius=new CornerRadius(3),Margin=new Thickness(0,0,8,0),
                    Background=UI.Ink(choice.Card),BorderBrush=UI.Ink(choice.Accent),BorderThickness=new Thickness(1.5),
                    Child=new System.Windows.Shapes.Ellipse{Width=6,Height=6,Fill=UI.Ink(choice.AccentSoft)}};
                row.Children.Add(swatch);
                row.Children.Add(new TextBlock{Text=choice.Name,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,8,0)});
                var description=new TextBlock{Text=choice.Description,FontSize=11.5};description.SetResourceReference(TextBlock.ForegroundProperty,"Dim");row.Children.Add(description);
                var item=new MenuItem{Header=row,IsChecked=String.Equals(config.Theme,choice.Id,StringComparison.OrdinalIgnoreCase)};
                item.Click+=delegate{
                    ApplyTheme(choice.Id,true);
                    Log("已切换界面配色 "+choice.Name,false);
                };
                menu.Items.Add(item);
            }
            menu.Items.Add(new Separator());
            menu.Items.Add(new MenuItem{Header="界面字体",IsEnabled=false});
            string activeFont=config.EffectiveFontStyle();
            foreach(var f in Themes.Fonts){
                var fontChoice=f;
                var fRow=new StackPanel{Orientation=Orientation.Horizontal};
                fRow.Children.Add(new TextBlock{Text=fontChoice.Name,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,8,0)});
                var description=new TextBlock{Text=fontChoice.Description,FontSize=11.5};description.SetResourceReference(TextBlock.ForegroundProperty,"Dim");fRow.Children.Add(description);
                var fItem=new MenuItem{Header=fRow,IsChecked=String.Equals(activeFont,fontChoice.Id,StringComparison.OrdinalIgnoreCase)};
                fItem.Click+=delegate{
                    ApplyFontStyle(fontChoice.Id,true);
                    Log("已切换界面字体 "+fontChoice.Name,false);
                };
                menu.Items.Add(fItem);
            }
            menu.IsOpen=true;
        }
        void SetupSpikeSettings()
        {
            var toggle=Main.Get<CheckBox>("SpikeAlert");
            toggle.IsChecked=config.SpikeAlert;
            toggle.Click+=delegate{config.SpikeAlert=toggle.IsChecked==true;if(!config.SpikeAlert)Spikes.Clear();DisplaySpikeSettings();Save();};
            var field=Main.Get<TextBox>("SpikeLimit");
            field.GotKeyboardFocus+=delegate{field.SelectAll();};
            field.LostKeyboardFocus+=delegate{ApplySpikeLimit(field.Text);};
            field.KeyDown+=(s,e)=>{
                if(e.Key==System.Windows.Input.Key.Enter || e.Key==System.Windows.Input.Key.Escape){
                    e.Handled=true;
                    if(e.Key==System.Windows.Input.Key.Enter)ApplySpikeLimit(field.Text);else DisplaySpikeSettings();
                    field.SelectAll();
                }
            };
            Main.Get<Button>("SpikeLess").Click+=delegate{AdjustSpikeLimit(-1);};
            Main.Get<Button>("SpikeMore").Click+=delegate{AdjustSpikeLimit(1);};
            Main.Get<Button>("ManageExcluded").Click+=delegate{OpenExcludedSystemsDialog();};
        }
        internal void ApplySpikeLimit(string text)
        {
            int n;
            if(!Int32.TryParse((text??"").Trim(),out n)||n<3||n>200){
                DisplaySpikeSettings();Main.Get<TextBlock>("RangeInfo").Text="大量进人阈值请输入 3 到 200 之间的整数。";return;
            }
            config.SpikeThreshold=n;DisplaySpikeSettings();Save();
        }
        void AdjustSpikeLimit(int by)
        {
            config.SpikeThreshold=Math.Max(3,Math.Min(200,config.SpikeThreshold+by));
            DisplaySpikeSettings();Save();
        }
        internal void DisplaySpikeSettings()
        {
            Main.Get<CheckBox>("SpikeAlert").IsChecked=config.SpikeAlert;
            Main.Get<TextBox>("SpikeLimit").Text=config.SpikeThreshold.ToString();
            Main.Get<Button>("ManageExcluded").Content="不预警星系 ("+config.ExcludedSystems.Count+")";
            var preview=Main.Get<TextBlock>("ExcludedPreview");
            preview.Text=config.ExcludedSystems.Count==0?"无不预警星系":"不报白(>"+config.ExcludedSpikeThreshold+"人报)："+String.Join("、",config.ExcludedSystems)+(config.ExcludedMuteAll?" 全静音":"");
            preview.ToolTip=preview.Text;
        }
        internal string AddExcludedSystem(string raw)
        {
            string input=(raw??"").Trim();
            if(input=="")return "请输入英文或中文星系名";
            var star=Tactical==null?null:Tactical.Map.Find(input);
            string name=star!=null?star.Name:Place.Clean(input);
            if(name=="")return "未找到匹配的星系名（例如 4-HWWF 或 吉他）";
            if(config.ExcludedSystems.Any(s=>String.Equals(s,name,StringComparison.OrdinalIgnoreCase)))return name+" 已在列表中";
            config.ExcludedSystems.Add(name);
            Spikes.Reset(name);
            DisplaySpikeSettings();Save();
            return "";
        }
        internal bool RemoveExcludedSystem(string name)
        {
            int removed=config.ExcludedSystems.RemoveAll(s=>String.Equals(s,name,StringComparison.OrdinalIgnoreCase));
            if(removed>0){DisplaySpikeSettings();Save();}
            return removed>0;
        }
        void OpenExcludedSystemsDialog()
        {
            var win=new Window{Title="不预警星系列表",Width=470,Height=505,Owner=Main.IsVisible?Main:null,
                WindowStartupLocation=WindowStartupLocation.CenterOwner,ResizeMode=ResizeMode.NoResize,
                Resources=Main.Resources,Icon=Brand.Mark,Background=UI.Ink(Themes.Current.Canvas),
                Foreground=UI.Ink(Themes.Current.Text),FontFamily=Main.FontFamily};
            var root=new DockPanel{Margin=new Thickness(20,16,20,16)};
            var footer=new DockPanel{Margin=new Thickness(0,12,0,0)};
            DockPanel.SetDock(footer,Dock.Bottom);
            var reset=new Button{Content="恢复默认 (4-HWWF)",Height=30,Padding=new Thickness(10,0,10,0)};
            var done=new Button{Content="完成",IsCancel=true,IsDefault=true,Width=84,Height=30};
            DockPanel.SetDock(done,Dock.Right);
            footer.Children.Add(done);footer.Children.Add(reset);
            root.Children.Add(footer);
            var bottomOpts=new StackPanel{Margin=new Thickness(0,10,0,0)};
            DockPanel.SetDock(bottomOpts,Dock.Bottom);
            var exSpikeRow=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,0,0,8)};
            var exPrefix=new TextBlock{Text="不预警星系突然增长超过",FontSize=12.5,VerticalAlignment=VerticalAlignment.Center};
            exPrefix.SetResourceReference(TextBlock.ForegroundProperty,"SubText");exSpikeRow.Children.Add(exPrefix);
            var exSpikeBox=new TextBox{Text=config.ExcludedSpikeThreshold.ToString(),Width=46,Height=26,Margin=new Thickness(6,0,6,0),
                VerticalContentAlignment=VerticalAlignment.Center,TextAlignment=TextAlignment.Center,FontFamily=new System.Windows.Media.FontFamily("Consolas"),MaxLength=3};
            exSpikeRow.Children.Add(exSpikeBox);
            var exSuffix=new TextBlock{Text="人时仍报告「人数大量增长，请注意观察。」",FontSize=12.5,VerticalAlignment=VerticalAlignment.Center};
            exSuffix.SetResourceReference(TextBlock.ForegroundProperty,"SubText");exSpikeRow.Children.Add(exSuffix);
            bottomOpts.Children.Add(exSpikeRow);
            var muteAll=new CheckBox{Content="同时静音红橙与频道预警（默认仅不报白名，不影响 BR 战报）",IsChecked=config.ExcludedMuteAll,FontSize=12.5};
            bottomOpts.Children.Add(muteAll);
            root.Children.Add(bottomOpts);
            var top=new StackPanel{Margin=new Thickness(0,0,0,10)};
            DockPanel.SetDock(top,Dock.Top);
            top.Children.Add(new TextBlock{Text="不预警星系管理",FontSize=17,FontWeight=FontWeights.Bold});
            var note=new TextBlock{Text="列表中的星系（默认 4-HWWF）不预警本地扫描到的白名；但短时增长超过下方阈值（默认 20 人）仍会立刻报告「人数大量增长，请注意观察。」",
                FontSize=12.5,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,10)};
            note.SetResourceReference(TextBlock.ForegroundProperty,"Dim");top.Children.Add(note);
            var addBar=new DockPanel();
            var addBtn=new Button{Content="添加星系",Width=88,Height=30,Margin=new Thickness(8,0,0,0)};
            DockPanel.SetDock(addBtn,Dock.Right);
            var inputBox=new TextBox{Height=30,Padding=new Thickness(8,0,8,0),VerticalContentAlignment=VerticalAlignment.Center,MaxLength=40};
            addBar.Children.Add(addBtn);addBar.Children.Add(inputBox);
            top.Children.Add(addBar);
            var errText=new TextBlock{FontSize=12,Margin=new Thickness(0,5,0,0)};
            errText.SetResourceReference(TextBlock.ForegroundProperty,"DangerFg");
            top.Children.Add(errText);
            root.Children.Add(top);
            var listPanel=new StackPanel();
            var scroll=new ScrollViewer{VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=listPanel};
            var listBorder=new Border{Background=UI.Ink(Themes.Current.Card),BorderBrush=UI.Ink(Themes.Current.SubtleLine),
                BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(5),Padding=new Thickness(8),Child=scroll};
            root.Children.Add(listBorder);
            Action rebuild=null;
            rebuild=()=>{
                listPanel.Children.Clear();
                if(config.ExcludedSystems.Count==0){
                    var empty=new TextBlock{Text="当前无不预警星系，所有监测星系均启用大量进人预警。",
                        FontSize=12.5,Margin=new Thickness(4,12,4,12),TextAlignment=TextAlignment.Center};
                    empty.SetResourceReference(TextBlock.ForegroundProperty,"Dim");listPanel.Children.Add(empty);
                    return;
                }
                foreach(string sys in config.ExcludedSystems.ToArray()){
                    string currentSys=sys;
                    var star=Tactical==null?null:Tactical.Map.Find(currentSys);
                    var row=new DockPanel{Margin=new Thickness(2,3,2,3)};
                    var del=new Button{Content="移除",Height=24,Padding=new Thickness(8,0,8,0),FontSize=12,
                        Background=UI.Ink(Themes.Current.OverlayDanger),BorderBrush=UI.Ink(Themes.Current.Danger),Foreground=UI.Ink(Themes.Current.Danger)};
                    DockPanel.SetDock(del,Dock.Right);
                    del.Click+=delegate{RemoveExcludedSystem(currentSys);rebuild();};
                    row.Children.Add(del);
                    var info=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
                    info.Children.Add(new TextBlock{Text=currentSys,FontWeight=FontWeights.SemiBold,FontFamily=new System.Windows.Media.FontFamily("Consolas, Microsoft YaHei UI"),FontSize=13.5});
                    if(star!=null){var region=new TextBlock{Text="  "+star.Region+" ("+star.Sec+")",FontSize=12};region.SetResourceReference(TextBlock.ForegroundProperty,"Dim");info.Children.Add(region);}
                    row.Children.Add(info);
                    listPanel.Children.Add(new Border{BorderBrush=UI.Ink(Themes.Current.Divider),BorderThickness=new Thickness(0,0,0,1),Padding=new Thickness(4,4,4,5),Child=row});
                }
            };
            Action doAdd=()=>{
                string msg=AddExcludedSystem(inputBox.Text);
                errText.Text=msg;
                if(msg==""){inputBox.Clear();rebuild();}
            };
            addBtn.Click+=delegate{doAdd();};
            inputBox.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;doAdd();}};
            Action applyExSpike=()=>{
                int v;
                if(Int32.TryParse(exSpikeBox.Text.Trim(),out v) && v>=5 && v<=500){
                    config.ExcludedSpikeThreshold=v;DisplaySpikeSettings();Save();
                }else exSpikeBox.Text=config.ExcludedSpikeThreshold.ToString();
            };
            exSpikeBox.LostKeyboardFocus+=delegate{applyExSpike();};
            exSpikeBox.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;applyExSpike();}};
            muteAll.Click+=delegate{config.ExcludedMuteAll=muteAll.IsChecked==true;DisplaySpikeSettings();Save();};
            reset.Click+=delegate{
                config.ExcludedSystems=new List<string>{"4-HWWF"};
                config.ExcludedSpikeThreshold=20;exSpikeBox.Text="20";
                config.ExcludedMuteAll=false;muteAll.IsChecked=false;
                errText.Text="";DisplaySpikeSettings();Save();rebuild();
            };
            rebuild();
            win.Content=root;
            win.ShowDialog();
        }
        void SetupRange()
        {
            var toggle=Main.Get<CheckBox>("ChannelSound");
            toggle.IsChecked=config.ChannelSound;
            toggle.Click+=delegate{config.ChannelSound=toggle.IsChecked==true;DisplayRange();Save();};
            var outbound=Main.Get<CheckBox>("ShowOutbound");
            outbound.IsChecked=config.ShowOutbound;
            outbound.Click+=delegate{
                config.ShowOutbound=outbound.IsChecked==true;
                Tactical.RefreshJumpDisplay();
                if(historyWindow!=null)historyWindow.Get<ListBox>("HistoryRows").Items.Refresh();
                Save();
            };
            foreach(string id in new[]{"Urgent","Medium","Sound"}){
                var field=Main.Get<TextBox>(id+"Limit");
                field.GotKeyboardFocus+=delegate{field.SelectAll();};
                field.LostKeyboardFocus+=delegate{ApplyLimit(id,field.Text);};
                field.KeyDown+=(s,e)=>{
                    if(e.Key==System.Windows.Input.Key.Enter || e.Key==System.Windows.Input.Key.Escape){
                        e.Handled=true;
                        if(e.Key==System.Windows.Input.Key.Enter)ApplyLimit(id,field.Text);else DisplayRange();
                        field.SelectAll();
                    }
                };
                Main.Get<Button>(id+"Less").Click+=delegate{AdjustRange(id,-1);};
                Main.Get<Button>(id+"More").Click+=delegate{AdjustRange(id,1);};
            }
            Main.Get<Button>("DefaultRange").Click+=delegate{
                config.ResetBands();DisplayRange();Save();
            };
            DisplayRange();
        }
        internal void ApplyLimit(string id,string text)
        {
            int n;
            if(!Int32.TryParse(text.Trim(),out n)||n<0||n>50){
                DisplayRange();Main.Get<TextBlock>("RangeInfo").Text="请输入 0 到 50 之间的整数，已恢复之前的范围。";return;
            }
            int old=id=="Urgent"?config.UrgentJumps:id=="Medium"?config.MediumJumps:config.SoundJumps;
            if(old!=n)AdjustRange(id,n-old);else DisplayRange();
        }
        void AdjustRange(string id,int by)
        {
            if(id=="Urgent")config.UrgentJumps+=by;
            if(id=="Medium"){
                config.MediumJumps+=by;
                config.UrgentJumps=Math.Min(config.UrgentJumps,config.MediumJumps);
            }
            if(id=="Sound"){
                config.SoundJumps+=by;
                config.MediumJumps=Math.Min(config.MediumJumps,config.SoundJumps);
                config.UrgentJumps=Math.Min(config.UrgentJumps,config.MediumJumps);
            }
            config.ClampRanges();DisplayRange();Save();
        }
        void DisplayRange()
        {
            Main.Get<TextBox>("UrgentLimit").Text=config.UrgentJumps.ToString();
            Main.Get<TextBox>("MediumLimit").Text=config.MediumJumps.ToString();
            Main.Get<TextBox>("SoundLimit").Text=config.SoundJumps.ToString();
            string info="本地"+(config.UrgentJumps>0?"至 "+config.UrgentJumps+" 跳":"")+"紧急";
            if(config.MediumJumps>config.UrgentJumps)info+=" / "+(config.UrgentJumps+1)+"–"+config.MediumJumps+" 跳中档";
            if(config.SoundJumps>config.MediumJumps)info+=" / "+(config.MediumJumps+1)+"–"+config.SoundJumps+" 跳轻提示";
            Main.Get<TextBlock>("RangeInfo").Text=config.ChannelSound?info+" / 更远只显示（按「距我」星门跳数，不计跳桥）":"频道静音 本地选区仍使用紧急音";
        }
        internal void CheckChannelAudio(){if(!running)CheckAudio();}
        void CheckAudio()
        {
            if(!interactive||exiting||editing||!startupHandled||confirmingLocalRisk)return;
            var now=watch.ElapsedMilliseconds;
            var sites=ActiveSounds(true);
            RecordSiteEvents(sites);
            ShowReports(sites);
            if(!config.ChannelSound)sites=ActiveSounds();
            var notice=soundPolicy.Next(config,muted?new List<SoundSite>():sites,now);
            if(notice==null||muted||!Play(notice.Tone,notice.Cue))return;
            soundPolicy.Played(notice,now);
        }
        bool Play(int level,Cue cue=Cue.Initial)
        {
            try{sound.Play(level,config.Volume,cue);return true;}catch(Exception e){Log("声音失败 "+e.Message,true);return false;}
        }
        void Mute()
        {
            muted=!muted;
            if(muted)sound.Dispose();
            else foreach(var area in Areas){area.Alarm=new Alarm();area.Delay.Reset();}
            Main.Get<Button>("Mute").Content=muted?"\uE74F":"\uE767";
            var muteButton=Main.Get<Button>("Mute");
            if(muted){
                muteButton.SetResourceReference(Control.BackgroundProperty,"WarnBg");
                muteButton.SetResourceReference(Control.ForegroundProperty,"WarnFg");
            }else{
                muteButton.ClearValue(Control.BackgroundProperty);
                muteButton.ClearValue(Control.ForegroundProperty);
            }
            muteButton.ToolTip=muted?"恢复声音 (Ctrl+Alt+M)":"静音 (Ctrl+Alt+M)";
            Log(muted?"已静音，继续显示预警。":"已恢复声音。",muted);
        }
        bool AnyZone() {return config.Zones.Any(z=>z.Enabled && z.Configured());}
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr window,IntPtr after,int x,int y,int width,int height,uint flags);
        // All coordinates here are physical pixels, including monitors left of the desktop origin.
        internal static Rectangle PlaceWindow(Rectangle window,Rectangle work,int minWidth,int minHeight,IEnumerable<Rectangle> zones)
        {
            var blocks=zones.Where(b=>b.IntersectsWith(work)).Select(b=>Rectangle.Inflate(b,6,6)).ToArray();
            if(!blocks.Any(b=>b.IntersectsWith(window)))return window;
            var best=window;double bestScore=double.NegativeInfinity;
            // Every largest free rectangle is bounded by a screen edge or by a capture edge.
            foreach(int left in blocks.Select(b=>b.Right).Concat(new[]{work.Left}).Distinct())
            foreach(int right in blocks.Select(b=>b.Left).Concat(new[]{work.Right}).Distinct())
            {
                if(right-left<minWidth)continue;
                int top=work.Top;
                var edges=blocks.Where(b=>b.Left<right && b.Right>left).OrderBy(b=>b.Top)
                    .Concat(new[]{new Rectangle(work.Left,work.Bottom,0,0)});
                foreach(var edge in edges){
                    int w=Math.Min(window.Width,right-left),h=Math.Min(window.Height,edge.Top-top);
                    if(h>=minHeight){
                        int x=Math.Max(left,Math.Min(window.Left,right-w));
                        int y=Math.Max(top,Math.Min(window.Top,edge.Top-h));
                        double score=(double)w*h-Math.Abs(window.X-x)-Math.Abs(window.Y-y);
                        if(score>bestScore){bestScore=score;best=new Rectangle(x,y,w,h);}
                    }
                    top=Math.Max(top,edge.Bottom);
                }
            }
            return best;
        }
        void AvoidCaptureAreas()
        {
            NativeRect r;
            if(Main.WindowState!=WindowState.Normal || !GetWindowRect(handle,out r))return;
            var rect=Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom);
            var work=System.Windows.Forms.Screen.FromHandle(handle).WorkingArea;
            var dpi=VisualTreeHelper.GetDpi(Main);
            var zones=config.Zones.Where(z=>z.Enabled && z.Configured())
                .SelectMany(z=>new[]{z,z.Location==null?null:z.Location.Box}).Where(z=>z!=null && z.OnScreen()).Select(z=>z.Bounds());
            var target=PlaceWindow(rect,work,(int)Math.Ceiling(Main.MinWidth*dpi.DpiScaleX),(int)Math.Ceiling(Main.MinHeight*dpi.DpiScaleY),zones);
            if(target!=rect)SetWindowPos(handle,IntPtr.Zero,target.X,target.Y,target.Width,target.Height,0x0014);
        }
        bool startupHandled;
        void OnFirstDisplay(object sender,EventArgs e)
        {
            Main.ContentRendered-=OnFirstDisplay;
            if(!config.FirstRunSeen)ShowWelcomeDialog();
            if(exiting)return;
            if(!config.FirstRunSeen){Main.Close();return;}
            Main.IsEnabled=true;
            Tactical.StartServices();
            StartOnce(Reader.Capture);
            if(config.ShowHistory)SetHistory(true);
            CheckForUpdatesAsync();
            // A release note is informational; never wait for it before monitoring.
            if(!exiting)ShowChangesOnce(win=>win.Show());
        }
        internal void StartOnce(Func<Zone,Bitmap> capture)
        {
            if(startupHandled || exiting || (interactive && !config.FirstRunSeen))return;
            startupHandled=true;
            if(!config.LocalAllowed()){UpdatePreviewControls();return;}
            if(!config.AutoMonitor || running || editing)return;
            if(!AnyZone()){
                SetState(Areas.Count==0?"等待框选":"区域未启用","#FFBE76");
                SetZones(true);
                return;
            }
            Toggle(capture);
        }
        void Toggle(Func<Zone,Bitmap> capture=null)
        {
            if(interactive && !config.FirstRunSeen)return;
            startupHandled=true;
            if(!running && !ConfirmLocalRisk())return;
            if(!running && !AnyZone()){SetZones(true);Log("请先框选并启用至少一个区域。",true);return;}
            if(!running && interactive && capture!=null)AvoidCaptureAreas();
            running=!running;
            foreach(var area in Areas)area.Clear();
            var b=Main.Get<Button>("Toggle");
            b.Content=running?"停止监控":"开始监控";
            b.Background=UI.Ink(running?"#FDA4AF":Themes.Current.PrimaryBg);
            b.Foreground=UI.Ink(running?"#09090B":Themes.Current.PrimaryFg);
            ResetIntel();
            if(running){
                if(interactive)timer.Start();
                Poll(capture??Reader.Capture);
                Log("监控已启动 请保持选区可见。",false);
            }
            else{timer.Stop();sound.Dispose();CloseEdges();SetState("未启动","#99ABC4");Log("监控已停止。",false);}
        }
        void SetState(string text,string color)
        {
            Main.Get<TextBlock>("State").Text=text;Main.Get<TextBlock>("State").ToolTip=text;Main.Get<System.Windows.Shapes.Ellipse>("Lamp").Fill=UI.Ink(color);
        }
        bool Covered(Zone z)
        {
            NativeRect r;
            return Main.IsVisible && Main.WindowState!=WindowState.Minimized && GetWindowRect(handle,out r)
                && Rectangle.FromLTRB(r.Left,r.Top,r.Right,r.Bottom).IntersectsWith(z.Bounds());
        }
        void ShowReading(RegionView area,Bitmap bmp,Reading reading,bool live)
        {
            bool redOnly=config.RedOnly || IsExcludedSystem(GroupKey(area));
            if(!live || Main.WindowState!=WindowState.Minimized)
            {
                Reader.Annotate(bmp,reading,area.Zone,redOnly);
                area.Card.Get<Image>("Shot").Source=UI.Source(bmp,true);
            }
            int n=reading.Count(redOnly);
            var own=reading.Rows.Where(r=>r.Kind==Relation.Self).ToArray();
            string self=own.Length==0?"":own.Length==1?"  本人 "+(names.Name(own[0].Signature)??""):"  无图标 "+own.Length;
            var info=reading.Rows.Count==0?"未识别，请校准":(live?"":"预览 ")+(reading.Population.HasValue?"本地 "+reading.Population+"  ":"")+"可见 "+reading.Rows.Count+"  预警 "+n+self;
            if(reading.BrightBackground)info+="  ·  亮背景补偿 "+reading.BackgroundLight;
            area.Info(info,n>0 || reading.Rows.Count==0 || own.Length>1);
            if(own.Length>1)area.Card.Get<TextBlock>("Info").ToolTip=info+"\n多个名字缺少图标，请确认图标列未被截掉。";
        }
        void PauseArea(RegionView area,string reason)
        {
            area.InvalidateReading();
            if(area.Paused==reason)return;
            area.Paused=reason;area.Failed=true;
            area.Card.Get<Image>("Shot").Source=null;
            area.Info("暂缓 "+reason+"，可见后自动恢复",true);
        }
        internal void Poll(Func<Zone,Bitmap> capture)
        {
            if(!config.LocalAllowed() || (interactive && (!config.FirstRunSeen || !running)))return;
            int highest=0,alertAreas=0,bad=0,paused=0;
            bool desktop=capture==new Func<Zone,Bitmap>(Reader.Capture);
            bool switching=desktop && windows.Switching(watch.ElapsedMilliseconds);
            if(desktop && !switching)ObserveClient(WindowGuard.Foreground);
            names.Begin(watch.ElapsedMilliseconds);
            foreach(var area in Areas)
            {
                var z=area.Zone;if(!z.Enabled || !z.Configured())continue;
                try
                {
                    area.Locator.Tick(z.Location,box=>Covered(box)||(desktop&&(switching||windows.Visible(box)==IntPtr.Zero)),Save);
                    if(switching){PauseArea(area,"正在切换窗口");paused++;continue;}
                    if(desktop&&!z.OnScreen())throw new InvalidOperationException("显示器或布局已变，请重新框选");
                    var root=desktop?windows.Visible(z):IntPtr.Zero;
                    if(Covered(z)||(desktop&&root==IntPtr.Zero)){
                        PauseArea(area,"选区被遮挡或 EVE 不可见");paused++;continue;
                    }
                    if(area.Source!=root){
                        area.Source=root;area.ClientSystem="";area.InvalidateReading();area.Guard=new RosterGuard();
                    }
                    if(desktop){
                        var location=z.Location;
                        var star=location==null || (location.Box==null && String.IsNullOrWhiteSpace(location.Manual))
                            ?Tactical.PilotLocation(windows.ClientPilot(root)):null;
                        area.ClientSystem=star==null?"":star.Name;
                    }
                    using(var bmp=capture(z))
                    {
                        if(desktop&&(windows.Switching(watch.ElapsedMilliseconds)||windows.Visible(z)!=root)){
                            PauseArea(area,"窗口正在变化");paused++;continue;
                        }
                        var read=Reader.Scan(bmp,z);
                        string reason=area.Guard.Inspect(z,read);
                        if(reason!=null){PauseArea(area,reason);paused++;continue;}
                        area.Paused="";
                        area.Counter.Update(bmp,read,watch.ElapsedMilliseconds);
                        Observe(area,bmp,read);
                        ShowReading(area,bmp,read,true);
                        if(area.Failed)Log(area.Label+"恢复识别。",false);
                        area.Failed=false;
                        bool redOnly=config.RedOnly || IsExcludedSystem(GroupKey(area));
                        int n=read.Count(redOnly);
                        area.Delay.Tick(n,watch.ElapsedMilliseconds);
                        if(area.Delay.Audible>0)Tactical.NoteAreaWarning(Tactical.Map.Find(GroupKey(area)),DateTime.UtcNow);
                        int was=area.Alarm.Confirmed;
                        if(area.Alarm.Tick(n,read.Level(redOnly),watch.ElapsedMilliseconds,config.Repeat))
                        {
                            Log(area.Label+" "+read.Description()+(muted?" 静音":""),true);
                        }
                        if(was>0 && area.Alarm.Confirmed==0)Log(area.Label+"当前可见行已无预警。",false);
                        if(area.Alarm.Confirmed>0)alertAreas++;
                        highest=Math.Max(highest,area.Alarm.Level);
                    }
                }
                catch(Exception e)
                {
                    bad++;area.InvalidateReading();area.Paused="";
                    area.Card.Get<Image>("Shot").Source=null;
                    area.Info(e.Message,true);
                    if(!area.Failed)Log(area.Label+" "+e.Message,true);
                    area.Failed=true;
                }
            }
            CheckAudio();
            names.Submit();RefreshReport();
            string state=alertAreas>0?(highest==3?"红色":highest==2?"橙色":"白色")+"预警 "+alertAreas+" 区":"监控中";
            if(bad>0)state=(alertAreas>0?state+" ":"")+bad+" 区待检查";
            if(paused>0)state=(alertAreas+bad>0?state+" ":"")+paused+" 区暂缓";
            SetState(state,highest==3?"#FF576B":highest==2?"#FF9B35":highest==1?"#E2EAF7":bad+paused>0?"#FFC16D":"#6EE7B7");
        }

        internal void ShowLookupResults(IEnumerable<Pilot> rows)
        {
            results.ItemsSource=rows;
            RefreshLookupFavorites();
            Main.Get<StackPanel>("Empty").Visibility=Visibility.Collapsed;
        }
        internal void RefreshLookupFavorites()
        {
            foreach(var p in results.Items.OfType<Pilot>())p.Favorite=p.Found && config.Favorites.ContainsKey(p.Name);
        }
        void SetUpLookup()
        {
            input=Main.Get<TextBox>("Input");results=Main.Get<ListBox>("Pilots");
            Main.Get<Button>("Analyze").Click+=delegate{if(query!=null)query.Cancel();else AnalyzeNames();};
            Main.Closed+=delegate{if(query!=null)query.Cancel();};
            input.TextChanged+=delegate{
                reportURL=null;Main.Get<Button>("Local").Content="复制并打开网页 ↗";
                results.ItemsSource=null;Main.Get<StackPanel>("Empty").Visibility=Visibility.Visible;
                Main.Get<Button>("CopyAll").IsEnabled=false;
                Status("查询 ID 仅使用 ESI，分析名单会创建外部报告",false);
            };
            Main.Get<Button>("Paste").Click+=delegate{Paste();};
            Main.Get<Button>("Search").Click+=delegate{Search();};
            Main.Get<Button>("ClearNames").Click+=delegate{input.Clear();};
            Main.Get<Button>("CopyAll").Click+=delegate{
                var ids=results.Items.Cast<Pilot>().Where(p=>p.Found).Select(p=>p.Number).ToArray();
                Copy(String.Join(Environment.NewLine,ids),"已复制 "+ids.Length+" 个已匹配的 ID");
            };
            results.AddHandler(Button.ClickEvent,new RoutedEventHandler((s,e)=>{
                var b=e.OriginalSource as Button;
                var p=b==null?null:b.DataContext as Pilot;
                if(p==null || !p.Found)return;
                if((string)b.Tag=="Copy")Copy(p.Number,"已复制 "+p.Name+" 的 ID");
                else if((string)b.Tag=="Zkb")Browse(p.Link());
                else if((string)b.Tag=="Favorite"){
                    var message=Tactical.ToggleFavorite(p.Name,p.Number);
                    Main.Get<TextBlock>("Hover").Text=message;
                    Status(message,false);
                    e.Handled=true;
                }
            }));
            Main.Get<Button>("Local").Click+=delegate{
                if(reportURL!=null){Browse(reportURL);return;}
                try{
                    var names=Lookup.Names(input.Text);
                    if(Copy(String.Join(Environment.NewLine,names),"已复制名单，请在 LocalThreat 按 Ctrl+V"))Browse("https://localthreat.xyz/");
                }catch(Exception ex){Status(ex.Message,true);}
            };
        }
        void Status(string msg,bool warn)
        {
            var t=Main.Get<TextBlock>("LookupState");t.Text=msg;t.ToolTip=msg;
            t.SetResourceReference(TextBlock.ForegroundProperty,warn?"WarnFg":"SubText");
        }
        void Browse(string url)
        {
            try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
            catch{Status("无法启动浏览器，请检查默认浏览器设置",true);}
        }
        bool Copy(string text,string message)
        {
            try{Clipboard.SetText(text);Status(message,false);return true;}
            catch{Status("剪贴板忙，请重试",true);return false;}
        }
        bool Paste()
        {
            try
            {
                input.Text=String.Join(Environment.NewLine,Lookup.Names(Clipboard.GetText()));
                return true;
            }
            catch(Exception ex){Status(ex.Message,true);return false;}
        }
        async void Search()
        {
            if(busy)return;
            try
            {
                string[] names=Lookup.Names(input.Text);
                Busy(true);Status("正在查询 "+names.Length+" 个角色…",false);
                var list=await Lookup.Resolve(names);
                ShowLookupResults(list);
                int count=list.Count(p=>p.Found);
                Main.Get<Button>("CopyAll").IsEnabled=count>0;
                Status("已匹配 "+count+" / "+list.Count+" 人  点击 ID 复制",count<list.Count);
            }
            catch(TaskCanceledException){Status("ESI 响应超时，请稍后再试",true);}
            catch(System.Net.Http.HttpRequestException){Status("无法连接 ESI，请检查网络后重试",true);}
            catch(Exception ex){Status(ex.Message,true);}
            finally{Busy(false);}
        }
        void Busy(bool active)
        {
            busy=active;input.IsReadOnly=active;
            Main.Get<Button>("Analyze").Content=query==null?"分析名单":"停止分析";
            Main.Get<Button>("Analyze").IsEnabled=!active||query!=null;
            foreach(string key in new[]{"Search","ClearNames","Paste","Local"})Main.Get<Button>(key).IsEnabled=!active;
        }
    }

    static class Program
    {
        [STAThread]
        public static void Main()
        {
            try
            {
                NetConfig.Init();
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                app.Startup+=Launch.Start;
                app.Run();
            }
            catch(Exception e){MessageBox.Show(e.GetBaseException().Message,"Vale Intel Tool 启动失败");}
        }
    }
}
