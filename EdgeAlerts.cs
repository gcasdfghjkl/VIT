using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Rectangle=System.Drawing.Rectangle;

namespace LocalWatch
{
    // Keep display lifetimes independent of the single audio player's cooldowns.
    sealed class EdgeItem
    {
        public readonly string Title,Detail,Label,Color;
        public readonly long Until;
        public readonly bool Urgent,Flash;
        public EdgeItem(long now,Cue cue,int level,string title,string detail)
        {
            Title=title;Detail=(detail??"").Replace('\r',' ').Replace('\n',' ');
            Flash=cue==Cue.Local || cue==Cue.MassEntry;
            Until=now+(Flash?6000:3000);
            Urgent=Flash || cue==Cue.Confirmed || cue==Cue.Suspected || cue==Cue.Horkkisen || level==3;
            switch(cue){
                case Cue.Local:Label="本地进人";Color="#FF637C";break;
                case Cue.MassEntry:Label="人数激增";Color="#FF4560";break;
                case Cue.Horkkisen:Label="霍尔吉森";Color="#E1A0FF";break;
                case Cue.Suspected:Label="疑似隐投";Color="#D5A4FF";break;
                case Cue.Confirmed:Label="确认隐投";Color="#FF79C6";break;
                case Cue.Clear:Label="解除警报";Color="#58E4BE";break;
                case Cue.KillBurst:Label="战报激增";Color="#FFAD56";break;
                case Cue.BigLoss:Label="乐子提醒";Color="#FFDA76";break;
                case Cue.Wormhole:Label="虫洞活动";Color="#57E1D9";break;
                case Cue.KillReport:Label="频道击毁";Color="#8BC7FF";break;
                case Cue.OwnLoss:Label="队友自损";Color="#FFB962";break;
                default:Label=cue==Cue.Details?"情报补充":level==3?"近距预警":level==2?"中距预警":"远距预警";
                    Color=level==3?"#FF8493":level==2?"#FFB962":"#76C8FF";break;
            }
        }
    }
    sealed class EdgeQueue
    {
        public const int Capacity=5;
        public readonly List<EdgeItem> Items=new List<EdgeItem>();
        public int Folded {get;private set;}
        public bool Expire(long now)
        {
            bool changed=Items.RemoveAll(e=>now>=e.Until+200)>0;
            if(Items.Count==0)Folded=0;
            return changed;
        }
        public void Add(EdgeItem item,long now)
        {
            Expire(now);Items.Add(item);
            if(Items.Count<=Capacity)return;
            int index=Items.FindIndex(e=>!e.Urgent);
            Items.RemoveAt(index<0?0:index);Folded++;
        }
    }

    // A single layered tool window clips the animation at the selected edge,
    // even when the next monitor is immediately adjacent. Never activate it.
    sealed class EdgeWindow : Window
    {
        const int CardWidth=292,Stride=60;
        readonly bool fromLeft;
        const int ExStyle=-20,TransparentStyle=0x20,ToolWindow=0x80,NoActivate=0x08000000;
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd,int index);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hwnd,int index,int value);
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,uint flags);
        readonly Canvas panel=new Canvas{ClipToBounds=true};
        readonly EdgeQueue queue=new EdgeQueue();
        readonly Dictionary<EdgeItem,Border> views=new Dictionary<EdgeItem,Border>();
        readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(50)};
        readonly TextBlock fold=Text("",12,"#C6D4E7");
        readonly System.Diagnostics.Stopwatch clock=System.Diagnostics.Stopwatch.StartNew();
        public EdgeWindow(bool fromLeft=false)
        {
            this.fromLeft=fromLeft;
            WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;
            Background=Brushes.Transparent;ShowActivated=false;Focusable=false;ShowInTaskbar=false;
            Topmost=true;IsHitTestVisible=false;Width=CardWidth;Height=Stride*EdgeQueue.Capacity+30;
            Content=panel;fold.Background=UI.Ink("#EB142235");fold.Padding=new Thickness(10,3,10,3);
            if(fromLeft)Canvas.SetLeft(fold,0);else Canvas.SetRight(fold,0);
            panel.Children.Add(fold);
            SourceInitialized+=delegate{
                var hwnd=new WindowInteropHelper(this).Handle;
                SetWindowLong(hwnd,ExStyle,GetWindowLong(hwnd,ExStyle)|TransparentStyle|ToolWindow|NoActivate);
            };
            timer.Tick+=delegate{
                if(!queue.Expire(clock.ElapsedMilliseconds))return;
                LayoutCards();if(queue.Items.Count==0){timer.Stop();Hide();}
            };
            Closed+=delegate{timer.Stop();};
        }
        static TextBlock Text(string value,double size,string color)
        {
            return new TextBlock{Text=value,FontSize=size,Foreground=UI.Ink(color),FontFamily=new FontFamily("Microsoft YaHei UI"),
                TextTrimming=TextTrimming.CharacterEllipsis,VerticalAlignment=VerticalAlignment.Center};
        }
        internal static Border Card(EdgeItem item,bool left=false)
        {
            var body=new StackPanel{Margin=new Thickness(10,0,10,0),VerticalAlignment=VerticalAlignment.Center};
            var heading=new DockPanel();
            var badge=Text(item.Label,12,item.Color);badge.FontWeight=FontWeights.Bold;badge.Margin=new Thickness(0,0,13,0);
            var name=Text(item.Title,14,"#F4F8FF");name.FontWeight=FontWeights.SemiBold;
            heading.Children.Add(badge);heading.Children.Add(name);body.Children.Add(heading);
            var detail=Text(item.Detail,12,"#C8D7E9");detail.Margin=new Thickness(0,2,0,0);body.Children.Add(detail);
            return new Border{Width=CardWidth,Height=54,Background=UI.Ink("#F5111E30"),CornerRadius=left?new CornerRadius(0,6,6,0):new CornerRadius(6,0,0,6),
                BorderThickness=left?new Thickness(0,0,4,0):new Thickness(4,0,0,0),BorderBrush=UI.Ink(item.Color),Child=body};
        }
        static DoubleAnimation Slide(double to,int ms)
        {
            return new DoubleAnimation(to,TimeSpan.FromMilliseconds(ms)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};
        }
        void LayoutCards()
        {
            foreach(var key in views.Keys.Except(queue.Items).ToList()){panel.Children.Remove(views[key]);views.Remove(key);}
            fold.Visibility=queue.Folded>0?Visibility.Visible:Visibility.Collapsed;
            fold.Text="已折叠  "+queue.Folded+"  条较早提醒";
            Canvas.SetBottom(fold,queue.Items.Count*Stride+4);
            for(int i=0;i<queue.Items.Count;i++){
                var item=queue.Items[i];double y=Height-(queue.Items.Count-i)*Stride;
                Border card;
                if(views.TryGetValue(item,out card)){
                    var shift=(TranslateTransform)card.RenderTransform;
                    var move=Slide(y,160);move.From=shift.Y;
                    shift.BeginAnimation(TranslateTransform.YProperty,move);continue;
                }
                views[item]=card=Card(item,fromLeft);panel.Children.Add(card);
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
        }
        public void Push(Window main,Settings settings,Cue cue,int level,string title,string detail)
        {
            if(!IsVisible){
                var work=System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(main).Handle).WorkingArea;
                var dpi=VisualTreeHelper.GetDpi(main);
                int w=(int)Math.Ceiling(Width*dpi.DpiScaleX),h=(int)Math.Ceiling(Height*dpi.DpiScaleY);
                var desired=new Rectangle(fromLeft?work.Left:work.Right-w,work.Bottom-h-12,w,h);
                var zones=settings.Zones.Where(z=>z.Enabled).SelectMany(z=>new[]{z,z.Location==null?null:z.Location.Box})
                    .Concat(new[]{settings.LogZone}).Where(z=>z!=null && z.Configured()).Select(z=>z.Bounds()).ToArray();
                var target=Dashboard.PlaceWindow(desired,work,w,h,zones);
                if(zones.Any(z=>z.IntersectsWith(target)))return;
                Show();
                if(!SetWindowPos(new WindowInteropHelper(this).Handle,new IntPtr(-1),target.X,target.Y,w,h,0x0010)){Hide();return;}
            }
            Enqueue(cue,level,title,detail);
        }
        internal void Enqueue(Cue cue,int level,string title,string detail)
        {
            long now=clock.ElapsedMilliseconds;
            queue.Add(new EdgeItem(now,cue,level,title,detail),now);LayoutCards();timer.Start();
        }
    }

    partial class Dashboard
    {
        EdgeWindow edge;
        readonly BigLossFilter losses=new BigLossFilter();
        readonly Dictionary<string,long> specialEdges=new Dictionary<string,long>();
        Dictionary<string,SoundSite> previousSites=new Dictionary<string,SoundSite>();
        void CloseEdges()
        {
            if(edge!=null){edge.Close();edge=null;}
            previousSites.Clear();specialEdges.Clear();
        }
        void ShowEdge(Cue cue,int tone,string title,string detail,string key=null)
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
                edge.Push(Main,config,cue,tone,title,detail);
            }catch(Exception e){CloseEdges();Log("桌面滑条显示失败："+e.Message,true);}
        }
        void ShowReports(List<SoundSite> sites)
        {
            if(!config.EdgeAlerts)return;
            foreach(var site in sites){
                SoundSite old;previousSites.TryGetValue(site.Place,out old);
                if(site.LocalCount>(old==null?0:old.LocalCount))
                    ShowEdge(Cue.Local,3,site.Place,"本地名单  ·  预警目标 "+site.LocalCount+" 人");
                var report=site.Report;
                if(report==null || report.SpecialWatch)continue;
                bool confirmed=site.Confirmed.Count>0 && (old==null || !site.Confirmed.IsSubsetOf(old.Confirmed));
                bool suspect=site.Suspects.Count>0 && (old==null || !site.Suspects.IsSubsetOf(old.Suspects));
                if(!confirmed && !suspect && old!=null && old.Report!=null && old.Report.BubbleKey==report.BubbleKey && site.Facts.IsSubsetOf(old.Facts))continue;
                Cue cue=confirmed?Cue.Confirmed:suspect?Cue.Suspected:old!=null && old.Report!=null?Cue.Details:Cue.Initial;
                string message=confirmed?String.Join("、",site.Evidence):suspect?String.Join("、",site.Suspects):report.Brief;
                ShowEdge(cue,config.RangeTone(site.Hops),report.Place+"   /   "+site.Hops+" 跳",message);
            }
            previousSites=sites.ToDictionary(s=>s.Place);
        }
        internal void NotifyLoss(Battle hit,DateTime now)
        {
            if(!config.BigLossAlerts || exiting || editing || (interactive && !startupHandled) || !losses.Accept(hit,now))return;
            Star star;string place=Tactical.Map.Stars.TryGetValue(hit.SystemId,out star)?star.DisplayName:"星系 #"+hit.SystemId;
            string ship=String.IsNullOrWhiteSpace(hit.Ship)?"舰型 #"+hit.ShipId:hit.Ship;
            string amount=hit.Amount+" ISK";
            ShowEdge(Cue.BigLoss,1,amount,place+"  ·  "+ship+"  ·  "+hit.Attackers+" 名攻击者");
            Log("[乐子提醒] "+place+"  "+ship+"  损失 "+amount+"  "+hit.Link,false);
            long ms=watch.ElapsedMilliseconds;
            if(muted || !soundPolicy.CanPlayCue(Cue.BigLoss,ms))return;
            if(interactive && !Play(1,Cue.BigLoss))return;
            soundPolicy.RecordCue(Cue.BigLoss,1,ms);
            RecordSound(1,-1,false,"乐子提醒 "+amount,new SoundSite(place,-1));
            History[0].Note=place+"  "+ship+"  "+amount+"\n"+hit.Link;
        }
    }
}
