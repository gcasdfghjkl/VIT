using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Rectangle=System.Drawing.Rectangle;
using Screen=System.Windows.Forms.Screen;

namespace LocalWatch
{
    // Keep display lifetimes independent of the single audio player's cooldowns.
    sealed class EdgeItem
    {
        public readonly string Title,Detail,Label,Distance;
        public string Color {get{return CueColor(CueKind,Level);}}
        public readonly Cue CueKind;
        public readonly int Level;
        public readonly long Until;
        public readonly bool Urgent,Flash;
        public readonly string Link,BackupLink;
        public readonly bool IsBattle;
        public readonly string[] Pilots;
        internal string ReportKey;
        static string BattleLink(string value)
        {
            Uri uri;
            if(!Uri.TryCreate(value,UriKind.Absolute,out uri) || uri.Scheme!=Uri.UriSchemeHttps ||
                !uri.IsDefaultPort || uri.UserInfo.Length!=0 || (uri.Host!="br.evetools.org" && uri.Host!="warbeacon.net"))return null;
            return uri.AbsoluteUri;
        }
        public EdgeItem(long now,Cue cue,int level,string title,string detail,long killId=0,Settings settings=null,string primary=null,string backup=null,string distance=null,string label=null,string[] pilots=null)
        {
            Pilots=pilots;CueKind=cue;Level=level;
            Distance=distance;
            Title=title;Detail=(detail??"").Replace('\r',' ').Replace('\n',' ');
            Flash=cue==Cue.Local || cue==Cue.MassEntry;
            IsBattle=cue==Cue.BattleReport;
            if(IsBattle){Link=BattleLink(primary);BackupLink=BattleLink(backup);}
            if(cue==Cue.BigLoss && killId>0)Link=new Battle{Id=killId}.Link;
            int seconds=Flash?(settings==null?8:settings.EntrySeconds):(cue==Cue.BigLoss || IsBattle)?(settings==null?12:settings.LossSeconds):(settings==null?5:settings.EdgeSeconds);
            Until=now+seconds*1000L;
            Urgent=Flash || cue==Cue.Confirmed || cue==Cue.Suspected || cue==Cue.Horkkisen || level==3;
            switch(cue){
                case Cue.Local:Label="本地进人";break;
                case Cue.MassEntry:Label="人数激增";break;
                case Cue.Horkkisen:Label="霍尔吉森";break;
                case Cue.Suspected:Label="疑似隐投";break;
                case Cue.Confirmed:Label=PilotWatch.HistoryLabel;break;
                case Cue.Clear:Label="解除警报";break;
                case Cue.KillBurst:Label="战报激增";break;
                case Cue.BigLoss:Label="乐子提醒";break;
                case Cue.BattleReport:Label="创建战报中";break;
                case Cue.NotablePilot:Label="知名角色";break;
                case Cue.FavoritePilot:Label="特别关注";break;
                case Cue.Wormhole:Label="虫洞活动";break;
                case Cue.KillReport:Label="击毁消息";break;
                case Cue.OwnLoss:Label="队友自损";break;
                default:Label=cue==Cue.Details?"情报补充":level==3?"近距预警":level==2?"中距预警":"远距预警";
                    break;
            }
            if(!String.IsNullOrEmpty(label))Label=label;
        }
        static string CueColor(Cue cue,int level)
        {
            var p=Themes.Current;
            switch(cue){
                case Cue.Local:case Cue.MassEntry:return p.Danger;
                case Cue.Confirmed:case Cue.Suspected:case Cue.Horkkisen:return p.Covert;
                case Cue.Clear:return p.Success;
                case Cue.BigLoss:case Cue.BattleReport:case Cue.KillBurst:case Cue.OwnLoss:return p.Warning;
                case Cue.NotablePilot:case Cue.KillReport:return p.Info;
                case Cue.FavoritePilot:return p.Gold;
                case Cue.Wormhole:return p.AccentSoft;
                default:return level==3?p.Danger:level==2?p.Warning:p.Info;
            }
        }
    }
    sealed class EdgeQueue
    {
        public const int Capacity=5;
        public readonly List<EdgeItem> Items=new List<EdgeItem>();
        public int Folded {get;private set;}
        public void Clear(){Items.Clear();Folded=0;}
        public bool Expire(long now)
        {
            bool changed=Items.RemoveAll(e=>now>=e.Until+200)>0;
            if(Items.Count==0)Folded=0;
            return changed;
        }
        public void Add(EdgeItem item,long now)
        {
            Expire(now);
            if(item.Pilots!=null && item.Pilots.Length>0)
                Items.RemoveAll(e=>e.Pilots!=null && e.Pilots.Length>0 && e.Pilots.All(n=>item.Pilots.Contains(n,StringComparer.OrdinalIgnoreCase)));
            Items.Add(item);
            if(Items.Count<=Capacity)return;
            int index=Items.FindIndex(e=>!e.Urgent);
            Items.RemoveAt(index<0?0:index);Folded++;
        }
    }

    // A single layered tool window clips the animation at the selected edge,
    // even when the next monitor is immediately adjacent. Never activate it.
    sealed class EdgeWindow : Window
    {
        const int CardWidth=292,CompactHeight=54,Gap=6,FoldHeight=30;
        const int StackHeight=(CompactHeight+Gap)*EdgeQueue.Capacity+FoldHeight;
        Window mainWindow;
        Settings preferences;
        double scale=1;
        readonly bool fromLeft;
        const int ExStyle=-20,TransparentStyle=0x20,ToolWindow=0x80,NoActivate=0x08000000;
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd,int index);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hwnd,int index,int value);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,uint flags);
        readonly Canvas panel=new Canvas{ClipToBounds=true,Width=CardWidth,Height=StackHeight};
        readonly EdgeQueue queue=new EdgeQueue();
        readonly Dictionary<EdgeItem,Border> views=new Dictionary<EdgeItem,Border>();
        readonly Dictionary<EdgeItem,Popup> links=new Dictionary<EdgeItem,Popup>();
        readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(50)};
        readonly TextBlock fold=Text("",12,Themes.Current.Sub);
        readonly System.Diagnostics.Stopwatch clock=System.Diagnostics.Stopwatch.StartNew();
        public EdgeWindow(bool fromLeft=false)
        {
            this.fromLeft=fromLeft;
            WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;
            Background=Brushes.Transparent;ShowActivated=false;Focusable=false;ShowInTaskbar=false;
            Topmost=true;IsHitTestVisible=false;Width=CardWidth;Height=StackHeight;
            panel.HorizontalAlignment=fromLeft?HorizontalAlignment.Left:HorizontalAlignment.Right;
            panel.VerticalAlignment=VerticalAlignment.Top;
            Content=panel;fold.Background=UI.Ink(Themes.Current.Raised);fold.Padding=new Thickness(10,3,10,3);
            if(fromLeft)Canvas.SetLeft(fold,0);else Canvas.SetRight(fold,0);
            panel.Children.Add(fold);
            SourceInitialized+=delegate{
                var hwnd=new WindowInteropHelper(this).Handle;
                SetWindowLong(hwnd,ExStyle,GetWindowLong(hwnd,ExStyle)|TransparentStyle|ToolWindow|NoActivate);
            };
            timer.Tick+=delegate{
                UpdateLinks();
                if(!queue.Expire(clock.ElapsedMilliseconds))return;
                LayoutCards();
            };
            Closed+=delegate{timer.Stop();CloseLinks();};
        }
        static TextBlock Text(string value,double size,string color)
        {
            return new TextBlock{Text=value,FontSize=size,Foreground=UI.Ink(color),FontFamily=Themes.ActiveUiFontFamily,
                TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center};
        }
        static void AddLink(StackPanel strip,string caption,string url)
        {
            if(url==null)return;
            var link=Text(caption,12,Themes.Current.Info);link.TextDecorations=TextDecorations.Underline;
            link.Height=20;link.Padding=new Thickness(5,0,0,0);link.Tag=url;strip.Children.Add(link);
        }
        static void Wrap(TextBlock text,int lines,double lineHeight)
        {
            text.TextWrapping=TextWrapping.Wrap;
            text.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
            text.LineHeight=lineHeight;text.MaxHeight=lines*lineHeight;
        }
        internal static Border Card(EdgeItem item,bool left=false)
        {
            const double inner=CardWidth-4-20;
            var unconstrained=new Size(double.PositiveInfinity,double.PositiveInfinity);
            var body=new StackPanel{Margin=new Thickness(10,0,10,0),VerticalAlignment=VerticalAlignment.Center};
            var heading=new DockPanel();
            var badge=Text(item.Label,12,item.Color);badge.FontWeight=FontWeights.Bold;badge.Margin=new Thickness(0,0,10,0);
            var name=Text(item.Title,14,Themes.Current.Text);name.FontWeight=FontWeights.SemiBold;
            heading.Children.Add(badge);
            if(item.Label==PilotWatch.HistoryLabel){
                badge.Margin=new Thickness(0);
                var help=new StackPanel{Orientation=Orientation.Horizontal};
                var mark=Text(" ? ",12,item.Color);mark.Height=20;help.Children.Add(mark);
                heading.Children.Add(help);body.Tag=help;
            }
            heading.Children.Add(name);
            if(!String.IsNullOrEmpty(item.Distance)){
                var distance=Text(item.Distance,12,Themes.Current.Sub);distance.Margin=new Thickness(5,0,0,0);
                heading.Measure(unconstrained);distance.Measure(unconstrained);
                if(heading.DesiredSize.Width+distance.DesiredSize.Width>inner){
                    distance.HorizontalAlignment=HorizontalAlignment.Right;
                    DockPanel.SetDock(distance,Dock.Top);heading.Children.Insert(0,distance);
                }else{
                    DockPanel.SetDock(distance,Dock.Right);heading.Children.Insert(heading.Children.Count-1,distance);
                }
            }
            Wrap(name,3,20);body.Children.Add(heading);
            var row=new DockPanel{Margin=new Thickness(0,2,0,0)};
            var detail=Text(item.Detail,12,Themes.Current.Sub);
            if(item.Link!=null || item.BackupLink!=null){
                var strip=new StackPanel{Orientation=Orientation.Horizontal};
                AddLink(strip,item.IsBattle?"主站 ↗":"打开 zKB ↗",item.Link);
                AddLink(strip,"备用入口 ↗",item.BackupLink);
                strip.Measure(unconstrained);detail.Measure(unconstrained);
                if(strip.DesiredSize.Width+detail.DesiredSize.Width>inner){
                    strip.HorizontalAlignment=HorizontalAlignment.Right;DockPanel.SetDock(strip,Dock.Bottom);
                }else DockPanel.SetDock(strip,Dock.Right);
                row.Children.Add(strip);body.Tag=strip;
            }
            Wrap(detail,5,18);row.Children.Add(detail);body.Children.Add(row);
            body.Measure(new Size(CardWidth-4,double.PositiveInfinity));
            double height=Math.Max(CompactHeight,Math.Ceiling(body.DesiredSize.Height)+12);
            return new Border{Width=CardWidth,Height=height,Background=UI.Ink(Themes.Current.Card),CornerRadius=new CornerRadius(1),
                BorderThickness=left?new Thickness(0,0,4,0):new Thickness(4,0,0,0),BorderBrush=UI.Ink(item.Color),Child=body};
        }
        // The stack stays WS_EX_TRANSPARENT. Only the settled link strip gets its own
        // tiny non-activating popup; never intercept a game click during animation.
        void CloseLinks()
        {
            foreach(var link in links.Values)link.IsOpen=false;
            links.Clear();
        }
        void UpdateLinks()
        {
            if(!IsVisible)return;
            double next=0;
            foreach(var item in queue.Items){
                var card=views[item];double y=next;next+=card.Height+Gap;
                if(item.Link==null && item.BackupLink==null && item.Label!=PilotWatch.HistoryLabel)continue;
                Popup old;
                if(item.Until<=clock.ElapsedMilliseconds){
                    if(links.TryGetValue(item,out old)){old.IsOpen=false;links.Remove(item);}continue;
                }
                if(links.ContainsKey(item))continue;
                var shift=(TranslateTransform)card.RenderTransform;
                if(shift.X!=0 || shift.Y!=y)continue;
                var anchor=(StackPanel)((StackPanel)card.Child).Tag;
                if(anchor.ActualWidth<1)continue;
                // PlacementTarget supplies the transformed origin, not the size of this separate HWND.
                var hits=new StackPanel{Orientation=Orientation.Horizontal,LayoutTransform=new ScaleTransform(scale,scale)};
                foreach(TextBlock link in anchor.Children){
                    string url=(string)link.Tag;
                    var hit=new Border{Width=link.ActualWidth,Height=link.ActualHeight,Background=UI.Ink("#01000000"),
                        ToolTip=url??PilotWatch.HistoryHelp,Cursor=url==null?Cursors.Help:Cursors.Hand};
                    if(url!=null)hit.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;Tactical.Open(url);};
                    hits.Children.Add(hit);
                }
                var popup=new Popup{PlacementTarget=anchor,Placement=PlacementMode.Relative,Child=hits,
                    AllowsTransparency=true,StaysOpen=true,Focusable=false};
                links[item]=popup;popup.IsOpen=true;
            }
        }
        static DoubleAnimation Slide(double to,int ms)
        {
            return new DoubleAnimation(to,TimeSpan.FromMilliseconds(ms)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};
        }
        void LayoutCards(bool reveal=false)
        {
            CloseLinks();
            foreach(var key in views.Keys.Except(queue.Items).ToList()){panel.Children.Remove(views[key]);views.Remove(key);}
            fold.Visibility=queue.Folded>0?Visibility.Visible:Visibility.Collapsed;
            fold.Text="已折叠  "+queue.Folded+"  条较早提醒";
            double next=0;
            foreach(var item in queue.Items){
                double y=next;
                Border card;
                if(views.TryGetValue(item,out card)){
                    next+=card.Height+Gap;
                    var shift=(TranslateTransform)card.RenderTransform;
                    if(shift.Y!=y){
                        var move=Slide(y,160);move.From=shift.Y;
                        shift.BeginAnimation(TranslateTransform.YProperty,move);
                    }
                    continue;
                }
                views[item]=card=Card(item,fromLeft);panel.Children.Add(card);
                next+=card.Height+Gap;
                double offset=fromLeft?-CardWidth:CardWidth;
                var transform=new TranslateTransform(offset,y);card.RenderTransform=transform;
                var hold=TimeSpan.FromMilliseconds(Math.Max(200,item.Until-clock.ElapsedMilliseconds));
                var path=new DoubleAnimationUsingKeyFrames();
                path.KeyFrames.Add(new EasingDoubleKeyFrame(0,TimeSpan.FromMilliseconds(200),new CubicEase{EasingMode=EasingMode.EaseOut}));
                path.KeyFrames.Add(new DiscreteDoubleKeyFrame(0,hold));
                path.KeyFrames.Add(new EasingDoubleKeyFrame(offset,hold+TimeSpan.FromMilliseconds(200),new CubicEase{EasingMode=EasingMode.EaseIn}));
                transform.BeginAnimation(TranslateTransform.XProperty,path);
                if(item.Flash && SystemParameters.ClientAreaAnimation){
                    var pulse=new DoubleAnimation(1,.64,TimeSpan.FromMilliseconds(360)){AutoReverse=true,RepeatBehavior=new RepeatBehavior(7)};
                    card.BeginAnimation(OpacityProperty,pulse);
                }
            }
            Canvas.SetTop(fold,next);
            if(queue.Items.Count==0){timer.Stop();Hide();return;}
            double height=next+(queue.Folded>0?FoldHeight:-Gap);
            bool resized=panel.Height!=height;
            panel.Height=height;
            if(mainWindow!=null && (reveal || (IsVisible && resized)))Position(mainWindow,preferences);
        }
        internal void RefreshTheme()
        {
            CloseLinks();
            fold.Foreground=UI.Ink(Themes.Current.Sub);fold.Background=UI.Ink(Themes.Current.Raised);
            foreach(var item in queue.Items){
                Border old;
                if(!views.TryGetValue(item,out old))continue;
                var card=Card(item,fromLeft);card.RenderTransform=old.RenderTransform;
                card.Opacity=old.Opacity;
                card.BeginAnimation(UIElement.OpacityProperty,null);
                int index=panel.Children.IndexOf(old);
                if(index>=0)panel.Children[index]=card;
                views[item]=card;
            }
            if(IsVisible)UpdateLinks();
        }
        internal static Screen Destination(string device,IntPtr main)
        {
            return Screen.AllScreens.FirstOrDefault(s=>s.DeviceName==device)??Screen.FromHandle(main);
        }
        internal void Retract(HashSet<string> keys)
        {
            if(queue.Items.RemoveAll(i=>i.ReportKey!=null && keys.Contains(i.ReportKey))==0)return;
            LayoutCards();
        }
        internal static double FitScale(int percent,Rectangle work,DpiScale dpi,double height=StackHeight)
        {
            return Math.Min(percent/100.0,Math.Min(work.Width/(CardWidth*dpi.DpiScaleX),work.Height/(height*dpi.DpiScaleY)));
        }
        bool Suppress()
        {
            // Never revive a rejected stack on expiry or on the next notification.
            queue.Clear();LayoutCards();return false;
        }
        internal bool Position(Window main,Settings settings)
        {
            CloseLinks();
            var screen=Destination(settings.EdgeScreen,new WindowInteropHelper(main).Handle);
            var work=screen.WorkingArea;
            var hwnd=new WindowInteropHelper(this).EnsureHandle();
            // Let Windows send WM_DPICHANGED on the target monitor while hidden.
            if(IsVisible && Screen.FromHandle(hwnd).DeviceName!=screen.DeviceName)Hide();
            if(!IsVisible && !SetWindowPos(hwnd,IntPtr.Zero,work.Left,work.Top,1,1,0x0014))return Suppress();
            var dpi=VisualTreeHelper.GetDpi(this);
            scale=FitScale(settings.EdgeScale,work,dpi,panel.Height);
            int w=Math.Min(work.Width,(int)Math.Ceiling(CardWidth*scale*dpi.DpiScaleX));
            int h=Math.Min(work.Height,(int)Math.Ceiling(panel.Height*scale*dpi.DpiScaleY));
            var desired=new Rectangle(fromLeft?work.Left:work.Right-w,Math.Min(work.Top+12,work.Bottom-h),w,h);
            var zones=settings.Zones.Where(z=>z.Enabled).SelectMany(z=>new[]{z,z.Location==null?null:z.Location.Box})
                .Concat(new[]{settings.LogZone}).Where(z=>z!=null && z.Configured()).Select(z=>z.Bounds()).ToArray();
            var target=Dashboard.PlaceWindow(desired,work,w,h,zones);
            if(!work.Contains(target) || zones.Any(z=>z.IntersectsWith(target)))return Suppress();
            panel.LayoutTransform=new ScaleTransform(scale,scale);
            Width=CardWidth*scale;Height=panel.Height*scale;
            if(!SetWindowPos(hwnd,new IntPtr(-1),target.X,target.Y,w,h,0x0010))return Suppress();
            if(!IsVisible){
                Show();
                // WPF may reapply its startup coordinates when first shown.
                if(!SetWindowPos(hwnd,new IntPtr(-1),target.X,target.Y,w,h,0x0010))return Suppress();
            }
            return true;
        }
        public void Push(Window main,Settings settings,Cue cue,int level,string title,string detail,long killId,string primary=null,string backup=null,string distance=null,string label=null,string[] pilots=null,string reportKey=null)
        {
            mainWindow=main;preferences=settings;
            Enqueue(cue,level,title,detail,killId,settings,primary,backup,distance,label,pilots,reportKey);
        }
        internal void Enqueue(Cue cue,int level,string title,string detail,long killId=0,Settings settings=null,string primary=null,string backup=null,string distance=null,string label=null,string[] pilots=null,string reportKey=null)
        {
            long now=clock.ElapsedMilliseconds;
            queue.Add(new EdgeItem(now,cue,level,title,detail,killId,settings,primary,backup,distance,label,pilots){ReportKey=reportKey},now);
            LayoutCards(true);if(queue.Items.Count>0)timer.Start();
        }
    }

    partial class Dashboard
    {
        EdgeWindow edge;
        internal Window EdgeTimingDialog()
        {
            var theme=Themes.Current;
            var page=new StackPanel{Margin=new Thickness(22,18,22,18)};
            var win=new Window{Title="桌面浮条 · 时长与大小",Width=510,SizeToContent=SizeToContent.Height,
                Owner=Main.IsVisible?Main:null,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                Resources=Main.Resources,Icon=Brand.Mark,ResizeMode=ResizeMode.NoResize,Content=page,
                Background=UI.Ink(theme.Canvas),Foreground=UI.Ink(theme.Text),FontFamily=Main.FontFamily};
            page.Children.Add(new TextBlock{Text="浮条停留时间与大小",FontSize=18,FontWeight=FontWeights.Bold});
            page.Children.Add(new TextBlock{Text="时长为 1–60 秒，仅影响新浮条。大小保存后立即生效。",
                Foreground=UI.Ink(theme.Sub),FontSize=12,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,6)});
            Func<string,int,int,int,string,Slider> row=(caption,value,min,max,unit)=>{
                var head=new DockPanel{Margin=new Thickness(0,14,0,6)};
                var readout=new TextBlock{Foreground=UI.Ink(theme.Accent),FontWeight=FontWeights.Bold,Text=value+unit};
                DockPanel.SetDock(readout,Dock.Right);head.Children.Add(readout);
                head.Children.Add(new TextBlock{Text=caption,FontSize=13,FontWeight=FontWeights.SemiBold});
                var slider=new Slider{Minimum=min,Maximum=max,TickFrequency=1,SmallChange=1,LargeChange=5,
                    IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,Value=value,Height=24};
                System.Windows.Automation.AutomationProperties.SetName(slider,caption);
                slider.ValueChanged+=delegate{readout.Text=(int)slider.Value+unit;};
                page.Children.Add(head);page.Children.Add(slider);return slider;
            };
            var normal=row("普通预警与情报补充",config.EdgeSeconds,1,60," 秒");
            var entry=row("本地进人和人数激增",config.EntrySeconds,1,60," 秒");
            var loss=row("乐子提醒 · 可点击战报",config.LossSeconds,1,60," 秒");
            var size=row("浮条整体大小",config.EdgeScale,75,150,"%");
            var sample=EdgeWindow.Card(new EdgeItem(0,Cue.Initial,2,"4-HWWF","预览  ·  发现目标 2 人",distance:"距我 3 跳"),config.EdgeLeft);
            sample.HorizontalAlignment=config.EdgeLeft?HorizontalAlignment.Left:HorizontalAlignment.Right;
            sample.VerticalAlignment=VerticalAlignment.Center;
            Action preview=()=>sample.LayoutTransform=new ScaleTransform(size.Value/100,size.Value/100);
            size.ValueChanged+=delegate{preview();};preview();
            page.Children.Add(new Grid{Height=82,Margin=new Thickness(0,10,0,0),Children={sample}});
            var actions=new DockPanel{Margin=new Thickness(0,20,0,0)};
            var reset=new Button{Content="恢复默认",Height=30,Width=88,HorizontalAlignment=HorizontalAlignment.Left};
            var cancel=new Button{Content="取消",IsCancel=true,Height=30,Width=68,Margin=new Thickness(0,0,8,0)};
            var save=new Button{Content="保存",IsDefault=true,Width=76,Height=30,Foreground=UI.Ink(theme.Accent)};
            reset.Click+=delegate{normal.Value=5;entry.Value=8;loss.Value=12;size.Value=100;};
            save.Click+=delegate{
                config.EdgeSeconds=(int)normal.Value;config.EntrySeconds=(int)entry.Value;config.LossSeconds=(int)loss.Value;
                bool resized=config.EdgeScale!=(int)size.Value;
                config.EdgeScale=(int)size.Value;
                if(resized && edge!=null && edge.IsVisible)edge.Position(Main,config);
                Save();win.Close();
            };
            foreach(var button in new[]{save,cancel,reset}){DockPanel.SetDock(button,Dock.Right);actions.Children.Add(button);}
            page.Children.Add(actions);return win;
        }
        void SetupEdgeScreens()
        {
            var picker=Main.Get<ComboBox>("EdgeScreen");
            bool loading=false;
            Action refresh=()=>{
                loading=true;
                var items=new Dictionary<string,string>{{"","屏幕 · 跟随主窗口"}};
                foreach(var screen in Screen.AllScreens){
                    string number=screen.DeviceName.Replace(@"\\.\DISPLAY","");
                    items[screen.DeviceName]="屏幕 "+number+(screen.Primary?" 主屏":"")+"  ·  "+screen.Bounds.Width+"×"+screen.Bounds.Height;
                }
                string id=config.EdgeScreen??"";
                if(!items.ContainsKey(id))items[id]="离线 · 暂跟随主窗口";
                picker.ItemsSource=items;picker.SelectedValue=id;loading=false;
            };
            picker.DisplayMemberPath="Value";picker.SelectedValuePath="Key";
            refresh();picker.DropDownOpened+=delegate{refresh();};
            picker.SelectionChanged+=delegate{
                if(loading || picker.SelectedValue==null)return;
                config.EdgeScreen=(string)picker.SelectedValue;
                if(edge!=null){edge.Close();edge=null;}Save();
            };
        }
        readonly BigLossFilter losses=new BigLossFilter();
        readonly Dictionary<string,long> specialEdges=new Dictionary<string,long>();
        Dictionary<string,SoundSite> previousSites=new Dictionary<string,SoundSite>();
        void CloseEdges()
        {
            if(edge!=null){edge.Close();edge=null;}
            previousSites.Clear();specialEdges.Clear();
        }
        internal void ShowBattleEdge(string title,string detail,string primary,string backup)
        {
            ShowEdge(Cue.BattleReport,1,title,detail,primary:primary,backup:backup);
        }
        void ShowEdge(Cue cue,int tone,string title,string detail,string key=null,long killId=0,string primary=null,string backup=null,string distance=null,string label=null,string[] pilots=null,string reportKey=null)
        {
            if(!interactive || !startupHandled || !config.EdgeAlerts || exiting || editing)return;
            if(key!=null){
                long now=watch.ElapsedMilliseconds;
                foreach(var old in specialEdges.Where(p=>p.Value<=now).Select(p=>p.Key).ToArray())specialEdges.Remove(old);
                if(specialEdges.ContainsKey(key))return;
                specialEdges[key]=now+190000;
            }
            try{
                if(edge==null)edge=new EdgeWindow(config.EdgeLeft);
                edge.Push(Main,config,cue,tone,title,detail,killId,primary,backup,distance,label,pilots,reportKey);
            }catch(Exception e){CloseEdges();Log("桌面滑条显示失败："+e.Message,true);}
        }
        void ShowReports(List<SoundSite> sites)
        {
            if(!config.EdgeAlerts)return;
            var announced=SoundSite.KnownGroups(previousSites.Values);
            foreach(var site in sites.OrderBy(s=>s.Hops).ThenBy(s=>s.Place)){
                SoundSite old;previousSites.TryGetValue(site.Place,out old);
                if(site.LocalCount>(old==null?0:old.LocalCount))
                    ShowEdge(Cue.Local,3,site.Place,"本地名单  ·  预警目标 "+site.LocalCount+" 人");
                var report=site.Report;
                if(report==null || report.SpecialWatch)continue;
                int change=site.ChangeSince(old,announced);
                announced.UnionWith(site.Groups);
                if(change==0 && (site.GroupEcho(old) || site.Restored(old) ||
                    (old!=null && old.Report!=null && old.Report.BubbleKey==report.BubbleKey && site.Facts.IsSubsetOf(old.Facts))))continue;
                Cue cue=change>=3?Cue.Confirmed:change>0?Cue.Suspected:change<0?Cue.Initial:old!=null && old.Report!=null?Cue.Details:Cue.Initial;
                string message=change>0?String.Join("、",site.Evidence):report.Brief;
                var pilots=site.Groups.Concat(site.Ranks.Keys).Concat(report.Targets).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                ShowEdge(cue,config.RangeTone(site.Hops),report.Place,message,distance:Tactical.AlertDistance(site.Place,site.Hops),
                    label:change==0?null:site.Reason(change),pilots:pilots,reportKey:report.BubbleKey);
            }
            previousSites=sites.ToDictionary(s=>s.Place);
        }
        internal void NotifyLoss(Battle hit,DateTime now)
        {
            if(!config.BigLossAlerts || exiting || editing || (interactive && !startupHandled) || !losses.Accept(hit,now))return;
            Star star;string place=Tactical.Map.Stars.TryGetValue(hit.SystemId,out star)?star.DisplayName:"星系 #"+hit.SystemId;
            string ship=String.IsNullOrWhiteSpace(hit.Ship)?"舰型 #"+hit.ShipId:hit.Ship;
            string amount=hit.Amount+" ISK";
            ShowEdge(Cue.BigLoss,1,ship+"  /  "+amount,place+"  ·  "+hit.Attackers+" 名攻击者",killId:hit.Id);
            Log("[乐子提醒] "+place+"  "+ship+"  损失 "+amount+"  "+hit.Link,false);
            RecordSound(1,-1,false,"乐子提醒 "+amount,new SoundSite(place,-1),place+"  "+ship+"  "+amount+"\n"+hit.Link,primary:hit.Link);
            long ms=watch.ElapsedMilliseconds;
            if(muted || !soundPolicy.CanPlayCue(Cue.BigLoss,ms))return;
            if(interactive && !Play(1,Cue.BigLoss))return;
            soundPolicy.RecordCue(Cue.BigLoss,1,ms);
        }
    }
}
