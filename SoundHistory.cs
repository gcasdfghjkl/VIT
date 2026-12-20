using System;
using System.Linq;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Input;
using Rectangle=System.Drawing.Rectangle;

namespace LocalWatch
{
    sealed class SoundEntry
    {
        public DateTime Time;
        public string Clock {get{return DisplayTime.Clock(Time);}}
        public string Source {get;set;}
        public string Place {get;set;}
        public Settings Preferences;
        public int Inbound=-1,Outbound=-1;
        public string DistanceFallback;
        public string Distance {get{return DistanceFallback??Signal.DistanceLabel(Inbound,Outbound,Preferences!=null && Preferences.ShowOutbound);}}
        public string DistanceRows {get{return Distance.Replace(" / ","\n");}}
        public string Level {get;set;}
        public string DarkTint,LightTint;
        public string Tint {get{return Themes.Current.Light?LightTint:DarkTint;}}
        public string Cause {get;set;}
        public string Caption {get{return Cause==PilotWatch.HistoryLabel?Cause+"  ?":Cause;}}
        public string Note;
        public bool HasSystem {get;set;}
        readonly string primary;
        public readonly string Backup;
        public string Primary {get{return primary??(Kill==null?null:Kill.Link);}}
        internal KillMatch Kill;
        internal string MessageKey,Preview,OriginalPlace,ReportKey;
        internal bool Enhanced;
        internal string[] Pilots;
        internal string Snapshot;
        internal SoundEntry(string primary=null,string backup=null)
        {
            this.primary=ReportLink(primary);Backup=ReportLink(backup);
        }
        // Only explicit report links are actionable. Never extract links from chat or notes.
        static string ReportLink(string url)
        {
            Uri uri;
            if(String.IsNullOrEmpty(url) || url.Any(Char.IsWhiteSpace) || url.Contains("\\") ||
                !Uri.TryCreate(url,UriKind.Absolute,out uri) || uri.Scheme!=Uri.UriSchemeHttps ||
                !uri.IsDefaultPort || uri.UserInfo!="" || !uri.IsWellFormedOriginalString())return null;
            return uri.Host=="br.evetools.org" || uri.Host=="warbeacon.net" || uri.Host=="zkillboard.com"?uri.AbsoluteUri:null;
        }
        public string Detail {get{return DisplayTime.Both(Time)+(Inbound>=0?"    "+Distance:"")+"\n"+Note+"\n"+
            (Cause==PilotWatch.HistoryLabel?PilotWatch.HistoryHelp+"\n":"")+"单击或按 Enter 查看详情";}}
        public string Body {get{return "时间　"+DisplayTime.Convert(Time).ToString("yyyy-MM-dd HH:mm:ss")+"  "+DisplayTime.Zone+"    ·    来源  "+Source+
            "\n星系　"+(HasSystem?Place:"未指定单一星系  ·  "+Place)+"    ·    距离  "+Distance+
            "\n原因　"+Cause+"    ·    "+Level+"\n\n"+(Snapshot??Note)+
            (Cause==PilotWatch.HistoryLabel?"\n\n"+PilotWatch.HistoryHelp:"")+(Kill==null?"":"\n\nzKB　"+Kill.Status);}}
    }
    partial class Dashboard
    {
        internal readonly ObservableCollection<SoundEntry> History=new ObservableCollection<SoundEntry>();
        Window historyWindow;
        SoundEntry historyDetail;
        // Snapshot changes independently of playback quotas, mute and edge visibility.
        Dictionary<string,SoundSite> eventSites=new Dictionary<string,SoundSite>();
        internal void RecordSiteEvents(List<SoundSite> sites)
        {
            sites=JournalSites(sites);
            var announced=SoundSite.KnownGroups(eventSites.Values);
            foreach(var site in sites.OrderBy(s=>s.Hops).ThenBy(s=>s.Place)){
                SoundSite old;eventSites.TryGetValue(site.Place,out old);
                if(site.LocalCount>(old==null?0:old.LocalCount))
                    RecordSound(3,0,true,"本地进人",site,site.Place+"    本地预警目标 "+site.LocalCount+" 人");
                var report=site.Report??site.EssAlert;
                // Dedicated channel and Horkkisen notices already own these events.
                if(report==null || report.SpecialWatch || report.Wormhole || report.KillReport)continue;
                var previous=old==null?null:old.Report??old.EssAlert;
                bool first=previous==null;
                int change=site.ChangeSince(old,announced);
                announced.UnionWith(site.Groups);
                bool increase=!first && !site.Local && !old.Local && site.Count>old.Count;
                if(change==0 && (site.GroupEcho(old) || site.Restored(old) ||
                    (!increase && !first && previous.BubbleKey==report.BubbleKey && site.Facts.IsSubsetOf(old.Facts))))continue;
                string cause=change!=0?site.Reason(change):report.EssTheft?"ESS 预警":first?"首次":increase?"人数增加":"补充详情";
                if(!ShouldRecordSite(report,change))continue;
                RecordSound(config.RangeTone(site.Hops),site.Hops,false,cause,site);
            }
            eventSites=sites.ToDictionary(s=>s.Place);
        }
        // Freeze evidence now: a later log rescan can change a Signal or its site in place.
        static string HistorySnapshot(SoundSite site,string note)
        {
            var lines=new List<string>();
            var report=site.Report??site.EssAlert;
            bool original=report!=null && !String.IsNullOrWhiteSpace(report.Text);
            if(!String.IsNullOrWhiteSpace(note) && (!original || note!=report.Channel+"  ·  "+report.Detail))lines.Add(note);
            if(original){
                var by=String.Join("  ·  ",new[]{report.Channel,report.Pilot,report.Time==DateTime.MinValue?null:report.Time.ToString("HH:mm:ss")+" UTC"}.Where(x=>!String.IsNullOrWhiteSpace(x)));
                lines.Add("频道原报　"+by+"\n"+report.Text);
            }
            var pilots=site.Facts.Where(x=>x.StartsWith("pilot/")).Select(x=>x.Substring(6));
            var ships=site.Facts.Where(x=>x.StartsWith("ship/")).Select(x=>x.Substring(5));
            var evidence=site.Evidence.AsEnumerable();
            if(report!=null){
                pilots=pilots.Concat(report.Targets);
                ships=ships.Concat(report.Hull.Split(new[]{" / "},StringSplitOptions.RemoveEmptyEntries));
                if(!String.IsNullOrWhiteSpace(report.Quantity))lines.Add("数量　"+report.Quantity);
                if(report.Inferred)lines.Add("星系由上下文推断");
                if(report.HullMemoryAt!=DateTime.MinValue)lines.Add("舰型沿用同频道原报  ·  "+report.HullMemoryAt.ToString("HH:mm:ss")+" UTC");
                if(!String.IsNullOrWhiteSpace(report.WatchReason))evidence=evidence.Concat(new[]{report.WatchReason});
            }
            Action<string,IEnumerable<string>> add=(label,values)=>{
                string value=String.Join("、",values.Where(v=>!String.IsNullOrWhiteSpace(v)).Distinct(StringComparer.OrdinalIgnoreCase));
                if(value!="")lines.Add(label+"　"+value);
            };
            add("角色",pilots.Concat(site.Suspects).Concat(site.Confirmed));
            add("舰型",ships);
            add("补充",site.Facts.Where(x=>x.StartsWith("tag/") || x.StartsWith("scan/")).Select(x=>x.Substring(x.IndexOf('/')+1)));
            add("判定依据",evidence);
            // Do not put marker provenance into the list tooltip or floating alerts.
            lines.AddRange(site.Details.Distinct(StringComparer.OrdinalIgnoreCase));
            return String.Join("\n",lines);
        }
        internal void RecordSound(int tone,int hops,bool local,string cause,SoundSite site=null,string note=null,string source=null,bool hasSystem=true,string primary=null,string backup=null)
        {
            string place,detail;
            if(site!=null && note!=null){place=site.Place;detail=note;}
            else if(site!=null){
                place=site.Place;
                detail=local?place+"    本地 "+site.LocalCount+" 人":
                    place+"    我方："+(Tactical.Chart.Home==null?"未定位":Tactical.Chart.Home.Name);
                detail+="\n"+cause+"  "+String.Join(" ",site.Facts.Select(x=>x.Substring(x.IndexOf('/')+1)));
                var report=site.Report??site.EssAlert;
                if(report!=null && !String.IsNullOrEmpty(report.Quantity))detail+="  数量 "+report.Quantity;
                if(site.Evidence.Count>0)detail+="\n现场预警："+String.Join("、",site.Evidence);
            }else if(local){
                var active=Areas.Where(a=>a.Zone.Enabled && a.Delay.Audible>0).ToList();
                place=String.Join(" / ",active.Select(GroupKey).Distinct());
                detail=String.Join("\n",active.Select(a=>a.Label+"    "+GroupKey(a)+"    "+a.Delay.Audible+" 人"));
            }else{
                var star=Tactical.NearestStar;
                place=star==null?"未知星系":star.Name;
                detail=place+"    我方："+(Tactical.Chart.Home==null?"未定位":Tactical.Chart.Home.Name);
            }
            var now=DateTime.UtcNow;
            bool clear=cause=="解除警报" || cause=="安全报告";
            bool burst=cause.StartsWith("战报激增");
            bool loss=cause.StartsWith("乐子提醒");
            bool spike=cause.StartsWith("大量进人") || cause=="人数大量增长";
            var signal=site==null || local?null:site.Report??site.EssAlert;
            bool km=signal!=null && signal.KillReport;
            if(km)primary=KillMatch.ExplicitLink(signal);
            var system=hasSystem && !burst && Tactical!=null?Tactical.Map.Find(place):null;
            var entry=new SoundEntry(primary,backup){Time=now,Place=place,Source=source??(burst||loss?"zKB":local?"本地":"频道"),
                MessageKey=km?ChannelEventKey(signal):null,OriginalPlace=place,
                ReportKey=signal==null?null:signal.BubbleKey,Enhanced=signal!=null && signal.Colored,
                Preview=signal==null?detail:signal.Text,Pilots=signal==null?null:(string[])signal.Targets.Clone(),
                Snapshot=site==null?null:HistorySnapshot(site,note??(local?"本地 "+site.LocalCount+" 人":"我方星系　"+(Tactical.Chart.Home==null?"未定位":Tactical.Chart.Home.Name))),
                HasSystem=system!=null && system.Plotted,
                Preferences=config,Inbound=hops,Outbound=hops<0?-1:local?0:Tactical.OutboundJumps(place),
                DistanceFallback=loss?"全宇宙":hops<0?(burst?"外围":"—"):null,
                Level=loss?"乐子":clear?"安全":burst?"激增":spike?"进人":tone==3?"紧急":tone==2?"中档":"轻提示",Cause=cause,
                LightTint=loss?"#854D0E":clear?"#047857":burst?"#9A3412":spike||tone==3?"#B91C1C":tone==2?"#92400E":"#1D4ED8",
                DarkTint=loss?"#FFDA76":clear?"#6AE6C5":burst?"#FDBA74":spike?"#FF576B":tone==3?"#FF8493":tone==2?"#FFBA6F":"#A9D6FC",Note=detail};
            if(km && entry.Primary==null)entry.Kill=new KillMatch(signal);
            History.Insert(0,entry);
            if(History.Count>200)History.RemoveAt(200);
            if(system!=null && system.Id==ChannelIntel.HorkkisenId)Tactical.Chart.ShowEvent(system,entry,false);
            RefreshHistory();
        }
        // A confirmed correction supersedes provisional pilot claims. Remove
        // derived alerts too, then let the normal journal rebuild the valid row.
        internal void RetractHistory(IEnumerable<Signal> removed)
        {
            var keys=new HashSet<string>(removed.Select(r=>r.BubbleKey));
            if(keys.Count==0)return;
            foreach(var entry in History.Where(e=>e.ReportKey!=null && keys.Contains(e.ReportKey)).ToArray()){
                if(entry==historyDetail)BackToHistory(false);
                Tactical.Chart.RetractEvent(entry);
                History.Remove(entry);
                journalSeen.Remove(entry.MessageKey??entry.ReportKey);
            }
            RefreshHistory();
        }
        void RefreshHistory()
        {
            if(historyWindow==null)return;
            historyWindow.Get<TextBlock>("Count").Text=History.Count+" 条";
            historyWindow.Get<TextBlock>("HistoryEmpty").Visibility=History.Count==0?Visibility.Visible:Visibility.Collapsed;
        }
        internal bool SelectHistory(SoundEntry entry)
        {
            if(entry==null || !entry.HasSystem || Tactical==null)return false;
            var target=Tactical.Map.Find(entry.Place);
            if(target==null || !target.Plotted)return false;
            if(interactive)RestoreMain();
            Tactical.LocateEvent(target);
            Tactical.Chart.ShowEvent(target,entry,true);
            return true;
        }
        internal bool ShowHistoryDetail(SoundEntry entry)
        {
            if(entry==null)return false;
            var win=PrepareHistory();
            historyDetail=entry;
            var rows=win.Get<ListBox>("HistoryRows");
            rows.SelectedItem=entry;rows.Visibility=Visibility.Collapsed;
            win.Get<Grid>("HistoryDetail").Visibility=Visibility.Visible;
            RefreshHistoryDetail();
            var scroll=(ScrollViewer)win.Get<TextBlock>("HistoryBody").Parent;scroll.ScrollToTop();scroll.Focus();
            return true;
        }
        void RefreshHistoryDetail()
        {
            var win=historyWindow;var entry=historyDetail;
            if(entry==null || win==null)return;
            win.Get<Button>("HistoryLocate").Visibility=entry.HasSystem?Visibility.Visible:Visibility.Collapsed;
            var primary=win.Get<Button>("HistoryPrimary");var backup=win.Get<Button>("HistoryBackup");
            primary.Content=entry.Primary!=null && entry.Primary.StartsWith("https://zkillboard.com/",StringComparison.Ordinal)?"打开 zKB":"主站";
            primary.ToolTip=entry.Primary;backup.ToolTip=entry.Backup;
            primary.Visibility=entry.Primary==null?Visibility.Collapsed:Visibility.Visible;
            backup.Visibility=entry.Backup==null?Visibility.Collapsed:Visibility.Visible;
            var body=win.Get<TextBlock>("HistoryBody");body.Text=entry.Body;
        }
        void BackToHistory(bool focus)
        {
            if(historyDetail==null)return;
            var entry=historyDetail;historyDetail=null;
            historyWindow.Get<Grid>("HistoryDetail").Visibility=Visibility.Collapsed;
            historyWindow.Get<TextBlock>("HistoryBody").Text="";
            historyWindow.Get<Button>("HistoryPrimary").ToolTip=historyWindow.Get<Button>("HistoryBackup").ToolTip=null;
            var rows=historyWindow.Get<ListBox>("HistoryRows");rows.Visibility=Visibility.Visible;
            if(!focus || !History.Contains(entry))return;
            rows.SelectedItem=entry;rows.ScrollIntoView(entry);rows.UpdateLayout();
            var row=rows.ItemContainerGenerator.ContainerFromItem(entry) as ListBoxItem;
            if(row!=null)row.Focus();
        }
        internal Window PrepareHistory()
        {
            if(historyWindow!=null)return historyWindow;
            var win=UI.Read<Window>("SoundHistory.xaml");historyWindow=win;
            win.Resources=Main.Resources;win.Icon=Brand.Mark;
            var time=win.Get<Button>("HistoryTime");
            time.Content=DisplayTime.Zone+"  ⇄";time.Click+=delegate{ToggleTime();};
            var rows=win.Get<ListBox>("HistoryRows");rows.ItemsSource=History;
            // Both clocks and the outbound-distance preference refresh the list view.
            ((INotifyCollectionChanged)rows.Items).CollectionChanged+=(s,e)=>{
                if(e.Action==NotifyCollectionChangedAction.Reset && historyDetail!=null)
                    win.Get<TextBlock>("HistoryBody").Text=historyDetail.Body;
            };
            // Activate only on direct input, never when new events change the list.
            rows.AddHandler(Button.ClickEvent,new RoutedEventHandler((s,e)=>{
                var link=e.OriginalSource as Button;
                if(link!=null)e.Handled=SelectHistory(link.DataContext as SoundEntry);
            }));
            rows.PreviewMouseLeftButtonDown+=(s,e)=>{
                for(var node=e.OriginalSource as System.Windows.Media.Visual;node!=null && node!=rows;node=System.Windows.Media.VisualTreeHelper.GetParent(node) as System.Windows.Media.Visual)
                    if(node is Button)return;
                var row=ItemsControl.ContainerFromElement(rows,e.OriginalSource as DependencyObject) as ListBoxItem;
                if(row!=null)e.Handled=ShowHistoryDetail(row.Content as SoundEntry);
            };
            rows.PreviewKeyDown+=(s,e)=>{
                if(e.Key==Key.Enter && !e.IsRepeat && !(e.OriginalSource is Button))e.Handled=ShowHistoryDetail(rows.SelectedItem as SoundEntry);
            };
            win.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape && historyDetail!=null){e.Handled=true;BackToHistory(true);}};
            win.Get<Button>("HistoryBack").Click+=delegate{BackToHistory(true);};
            win.Get<Button>("HistoryLocate").Click+=delegate{SelectHistory(historyDetail);};
            win.Get<Button>("HistoryPrimary").Click+=delegate{if(historyDetail!=null && historyDetail.Primary!=null)OpenLink(historyDetail.Primary);};
            win.Get<Button>("HistoryBackup").Click+=delegate{if(historyDetail!=null && historyDetail.Backup!=null)OpenLink(historyDetail.Backup);};
            win.Get<StackPanel>("Grip").MouseLeftButtonDown+=(s,e)=>{if(e.LeftButton==MouseButtonState.Pressed)win.DragMove();};
            win.Get<Button>("ClearHistory").Click+=delegate{BackToHistory(false);History.Clear();Tactical.Chart.ClearReplay();RefreshHistory();};
            win.Get<Button>("HideHistory").Click+=delegate{SetHistory(false);};
            win.Closing+=(s,e)=>{if(!exiting){e.Cancel=true;SetHistory(false);}};
            RefreshHistory();return win;
        }
        // PointToScreen includes both the toolbar Viewbox transform and monitor DPI.
        Rectangle HistoryAnchor(Button button)
        {
            if(!Main.IsVisible || Main.WindowState==WindowState.Minimized || !button.IsVisible ||
                button.ActualWidth<=0 || button.ActualHeight<=0 || PresentationSource.FromVisual(button)==null)
                return Rectangle.Empty;
            var a=button.PointToScreen(new Point(0,0));
            var b=button.PointToScreen(new Point(button.ActualWidth,button.ActualHeight));
            return Rectangle.FromLTRB((int)Math.Floor(a.X),(int)Math.Floor(a.Y),(int)Math.Ceiling(b.X),(int)Math.Ceiling(b.Y));
        }
        internal static Rectangle PlaceHistory(Rectangle anchor,Rectangle work,int width,int height,int gap,IEnumerable<Rectangle> zones)
        {
            int w=Math.Min(width,work.Width),h=Math.Min(height,work.Height);
            var blocks=zones.Where(z=>z.Width>0 && z.Height>0 && z.IntersectsWith(work)).ToArray();
            Func<int,int> clampX=x=>Math.Max(work.Left,Math.Min(x,work.Right-w));
            Func<int,int> clampY=y=>Math.Max(work.Top,Math.Min(y,work.Bottom-h));
            if(anchor.Width<=0 || anchor.Height<=0 || !anchor.IntersectsWith(work))
                return PlaceWindow(new Rectangle(clampX(work.Right-w-20),clampY(work.Top+65),w,h),work,w,h,blocks);

            int x0=clampX(anchor.Left),y0=clampY(anchor.Top);
            var candidates=new[]{new Rectangle(anchor.Right+gap,y0,w,h),new Rectangle(anchor.Left-gap-w,y0,w,h),
                                 new Rectangle(x0,anchor.Bottom+gap,w,h),new Rectangle(x0,anchor.Top-gap-h,w,h)};
            foreach(var candidate in candidates)
                if(work.Contains(candidate) && !blocks.Any(z=>Rectangle.Inflate(z,6,6).IntersectsWith(candidate)))return candidate;

            // Prefer keeping the toggle accessible, but never at the expense of a capture area.
            var desired=new Rectangle(clampX(anchor.Right+gap),y0,w,h);
            var target=PlaceWindow(desired,work,w,h,blocks.Concat(new[]{anchor}));
            return target.IntersectsWith(anchor)?PlaceWindow(desired,work,w,h,blocks):target;
        }
        void PositionHistory(IntPtr ptr,Rectangle anchor,Rectangle work,int gap,Rectangle[] zones)
        {
            NativeRect bounds;
            if(!GetWindowRect(ptr,out bounds))return;
            var rect=Rectangle.FromLTRB(bounds.Left,bounds.Top,bounds.Right,bounds.Bottom);
            // Returning from the capture editor is not an explicit open: retain a dragged position if safe.
            var target=editing && work.Contains(rect)?PlaceWindow(rect,work,rect.Width,rect.Height,zones):
                PlaceHistory(anchor,work,rect.Width,rect.Height,gap,zones);
            if(target!=rect)SetWindowPos(ptr,IntPtr.Zero,target.X,target.Y,target.Width,target.Height,0x0014);
        }
        void SetHistory(bool show)
        {
            config.ShowHistory=show;
            var button=Main.Get<Button>("HistoryToggle");
            button.ToolTip=show?"收起事件记录":"事件记录";
            button.Background=UI.Ink(show?Themes.Current.Active:"Transparent");
            if(show){
                var win=PrepareHistory();
                var anchor=HistoryAnchor(button);
                var screen=anchor.IsEmpty?System.Windows.Forms.Screen.FromHandle(handle):System.Windows.Forms.Screen.FromRectangle(anchor);
                var work=screen.WorkingArea;
                int gap=(int)Math.Ceiling(6*System.Windows.Media.VisualTreeHelper.GetDpi(button).DpiScaleX);
                var zones=config.Zones.Where(z=>z.Enabled).SelectMany(z=>new[]{z,z.Location==null?null:z.Location.Box})
                    .Concat(new[]{config.LogZone}).Where(z=>z!=null && z.Configured()).Select(z=>z.Bounds()).ToArray();
                var ptr=new WindowInteropHelper(win).EnsureHandle();
                if(editing)work=System.Windows.Forms.Screen.FromHandle(ptr).WorkingArea;
                // Move while hidden, then remeasure after WPF applies any per-monitor DPI change.
                PositionHistory(ptr,anchor,work,gap,zones);
                win.Show();
                PositionHistory(ptr,anchor,work,gap,zones);
            }else if(historyWindow!=null){BackToHistory(false);historyWindow.Hide();}
            Save();
        }
    }
}
