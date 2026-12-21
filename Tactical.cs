using System;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.IO;

namespace LocalWatch
{
    class KillRow
    {
        public Battle Kill;
        public string RegionTag {get;set;}
        public string RegionTint {get;set;}
        public string Place {get;set;}
        public string Details {get;set;}
        public string Alliance {get;set;}
        public string Type {get;set;}
        public string Clock {get{return DisplayTime.Clock(Kill.Time);}}
        public string Amount {get{return Kill.Amount+" ISK";}}
    }
    partial class Tactical
    {
        public readonly Window Window;
        public readonly Universe Map;
        public readonly StarChart Chart;
        readonly Dashboard board;
        readonly Settings config;
        readonly LogBook log;
        readonly List<Battle> battles=new List<Battle>();
        readonly Dictionary<long,string> ships=new Dictionary<long,string>();
        readonly HashSet<long> seen=new HashSet<long>();
        readonly Dictionary<string,DateTime> announcedSafe=new Dictionary<string,DateTime>();
        List<Signal> clearOverflow=new List<Signal>();
        // Local and zKB alerts have no channel row. Retain the first and last sample
        // per minute so repeated OCR readings extend quiet time without storing every poll.
        readonly List<Signal> areaWarnings=new List<Signal>();
        internal void NoteAreaWarning(Star at,DateTime now)
        {
            if(at==null)return;
            var cutoff=now.AddSeconds(-IntelFrame.ClearHistorySeconds);
            areaWarnings.RemoveAll(e=>e.Time<=cutoff);
            long minute=now.Ticks/TimeSpan.TicksPerMinute;
            var recent=areaWarnings.Where(e=>e.At==at && e.Time.Ticks/TimeSpan.TicksPerMinute==minute).Take(2).ToArray();
            if(recent.Length==2)recent[1].Time=now;
            else areaWarnings.Add(new Signal{At=at,Time=now,Kind="预警"});
        }
        readonly HashSet<string> announcedHork=new HashSet<string>();
        // A muted or busy cue may be retried over many frames. Its event is final
        // on first observation, even if the user clears history before playback.
        readonly Dictionary<string,DateTime> recordedNotices=new Dictionary<string,DateTime>();
        bool FirstNotice(string key,DateTime expires)
        {
            if(recordedNotices.ContainsKey(key))return false;
            recordedNotices[key]=expires;return true;
        }
        string dismissedHorkKey="";
        static readonly string[][] KbGroups={
            new[]{"静寂谷","特布特","对舞之域"},
            new[]{"血脉","特纳","维纳尔"},
            new[]{"斐德","德克廉","黑渊"}
        };
        static readonly string[] KbGroupTitles={
            "静寂谷 特布特 对舞之域",
            "血脉 特纳 维纳尔",
            "斐德 德克廉 黑渊"
        };
        static string ShortRegionTag(string reg)
        {
            if(String.IsNullOrEmpty(reg))return "—";
            if(reg=="静寂谷")return "谷";
            if(reg=="特纳")return "纳";
            return reg.Substring(0,1);
        }
        internal static string RegionBadgeTint(string reg)
        {
            bool light=Themes.Current.Light;
            if(reg=="静寂谷"||reg=="血脉"||reg=="德克廉")return light?"#0369A1":"#38BDF8";
            if(reg=="特布特"||reg=="维纳尔"||reg=="斐德")return light?"#9A3412":"#F59E0B";
            if(reg=="对舞之域"||reg=="特纳"||reg=="黑渊")return light?"#6D28D9":"#C084FC";
            return Themes.Current.Dim;
        }
        const int OuterBurstThreshold=5;
        const int OuterRefreshSeconds=30;
        const int KillDotMinutes=2;
        int kbTab=0; // 静寂谷核心页
        readonly bool[] kbUnread=new bool[3];
        readonly bool[] kbPendingUnread=new bool[3];
        readonly DateTime[] kbNextSlowSync=new DateTime[3];
        readonly DateTime[] kbBurstAt=new DateTime[3];
        DateTime nextOuterResolve;
        internal Star LastFocusedStar;
        internal Star PilotLocation(string pilot)
        {
            return PositionFor(log.Positions,pilot,DateTime.UtcNow);
        }
        internal static Star PositionFor(IEnumerable<Signal> positions,string pilot,DateTime now)
        {
            if(String.IsNullOrWhiteSpace(pilot))return null;
            var entry=positions.FirstOrDefault(e=>String.Equals(e.Pilot,pilot,StringComparison.OrdinalIgnoreCase));
            if(entry==null || entry.Time>now.AddMinutes(5) || entry.Time<now.AddDays(-1))return null;
            return entry.At;
        }
        internal bool IsFastKbGroup(int groupIndex){return groupIndex==0 || groupIndex==kbTab;}
        readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
        readonly DispatcherTimer logTimer=new DispatcherTimer();
        readonly CancellationTokenSource lifetime=new CancellationTokenSource();
        CancellationTokenSource feed;
        Dictionary<int,int> jumps=new Dictionary<int,int>();
        List<Signal> reports=new List<Signal>(),messages=new List<Signal>(),reportHistory=new List<Signal>();
        readonly ChannelBadges channelBadges=new ChannelBadges();
        string logStatus="";
        bool filter=true,reading,resolving,closed,dirty=true,follow=true;
        int tick;
        string region;
        List<Tuple<string,Star,string>> sources=new List<Tuple<string,Star,string>>();
        string origin="",state="正在连接…",homeLabel="",folder;
        DateTime nextResolve;
        T Get<T>(string name) where T:FrameworkElement{return Window.Get<T>(name);}
        void Write(string name,string text){Get<TextBlock>(name).Text=text;}
        internal static void Open(string url)
        {
            try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
            catch{MessageBox.Show("无法打开浏览器。");}
        }
        public Tactical(Dashboard parent,Settings options,bool interactive,Universe atlas=null)
        {
            board=parent;config=options;Window=parent.Main;Map=atlas??new Universe();
            IndexKbSystems();
            Chart=new StarChart(Map);Get<Border>("Plot").Child=Chart;
            Chart.Chosen=s=>Select(s,false);
            Chart.PilotChosen=OpenPilot;
            Chart.ReviewRequested=ReviewFromChart;
            Chart.IsFavorite=name=>config.Favorites.ContainsKey(name);
            Chart.ToggleFavorite=name=>Write("Hover",ToggleFavorite(name));
            Get<Button>("EditFavorites").Click+=delegate{
                if(new WatchEditor(Window,config).ShowDialog()==true){RefreshFavorites();Write("Hover","特别关注名单已更新");board.Save();}
            };
            RefreshFavorites();
            Chart.Marked.UnionWith(config.MarkedDroppers);
            foreach(var kv in config.PilotTags){
                var parsed=PilotTagSet.Parse(kv.Value);
                if(parsed!=PilotTag.None)Chart.PilotTags[kv.Key]=parsed;
                if((parsed&PilotTag.Dropper)!=0)Chart.Marked.Add(kv.Key);
            }
            foreach(string d in config.MarkedDroppers)Chart.PilotTags[d]=Chart.GetTag(d);
            Chart.ToggleDropper=ToggleDropper;
            Chart.SetPilotTag=SetPilotTag;
            SetupNavigation();
            Chart.Hover=t=>Write("Hover",t);
            log=new LogBook(Map);
            SetupScreenLog();
            Get<Button>("ScreenFieldsButton").Click+=delegate{
                var panel=Get<Border>("ScreenFieldsPanel");
                panel.Visibility=panel.Visibility==Visibility.Visible?Visibility.Collapsed:Visibility.Visible;
                DrawScreenFields();
            };
            folder=String.IsNullOrEmpty(config.LogPath)?LogBook.DefaultPath:config.LogPath;
            Get<Button>("Plus").Click+=delegate{follow=false;Chart.Scale(1.25);};
            Get<Button>("Minus").Click+=delegate{follow=false;Chart.Scale(1/1.25);};
            Get<Button>("All").Click+=delegate{OpenNearby();};
            Get<Button>("UniverseFit").Click+=delegate{follow=false;Chart.All();MapMode("All");};
            Get<Button>("Locate").Click+=delegate{
                if(Chart.Home!=null){
                    var home=Chart.Home;
                    if(!Chart.Regional && home.Plotted){Chart.FocusStar(home);MapMode("All",home);Select(home,false,true);}
                    else if(Chart.InProjection(home)){Select(home,true);follow=true;}
                    else Select(home,true,true);
                }
                else Write("Hover","暂无位置，请设置日志目录或开启星系监控");
            };
            Get<Button>("Nearby").Click+=delegate{OpenNearby();};
            Get<Button>("Find").Click+=delegate{Search();};
            Get<TextBox>("SystemSearch").KeyDown+=(s,e)=>{if(e.Key==Key.Enter)Search();};
            Get<Button>("Origin").Click+=delegate{
                var anchor=Get<Button>("Origin");
                var menu=new ContextMenu{PlacementTarget=anchor,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,
                    Background=UI.Ink(Themes.Current.Raised),BorderBrush=UI.Ink(Themes.Current.Line),Foreground=UI.Ink(Themes.Current.Text)};
                foreach(var location in sources)
                {
                    var choice=location;
                    var item=new MenuItem{Header=location.Item2.Name+"     "+location.Item3,IsChecked=location.Item1==origin,
                        Padding=new Thickness(8,6,8,6)};
                    item.Click+=delegate{origin=choice.Item1;follow=true;ChooseHome(log.Positions,true);};
                    menu.Items.Add(item);
                }
                menu.IsOpen=true;
            };
            Get<Button>("SystemKB").Click+=delegate{if(Chart.Selected!=null)Open("https://zkillboard.com/system/"+Chart.Selected.Id+"/");};
            Get<Button>("Pause").Click+=delegate{
                if(feed!=null){feed.Cancel();Get<Button>("Pause").IsEnabled=false;}
                else StartFeed();
            };
            Get<Button>("Fit").Click+=delegate{RegionMode(config.Dotlan);};
            Get<Button>("Dotlan").Click+=delegate{ToggleLayout();};
            Get<Button>("KbTabCore").Click+=delegate{SelectKbTab(0);};
            Get<Button>("KbTabNorth").Click+=delegate{SelectKbTab(1);};
            Get<Button>("KbTabWest").Click+=delegate{SelectKbTab(2);};
            Get<Button>("Region").Click+=delegate{
                var menu=new ContextMenu{PlacementTarget=Get<Button>("Region"),Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,
                    Background=UI.Ink(Themes.Current.Raised),BorderBrush=UI.Ink(Themes.Current.Line),Foreground=UI.Ink(Themes.Current.Text),MaxHeight=575};
                foreach(var group in Map.Stars.Values.Where(a=>a.Plotted).GroupBy(a=>a.Region).OrderBy(a=>a.Key)){
                    var first=group.First();
                    var item=new MenuItem{Header=group.Key,IsChecked=group.Key==region,Padding=new Thickness(6,4,6,4)};
                    item.Click+=delegate{
                        var home=Chart.Home;
                        Select(home!=null && home.Region==first.Region?home:first,true,false,true);
                    };
                    menu.Items.Add(item);
                }
                menu.IsOpen=true;
            };
            Action<bool> showLog=history=>{
                Get<DockPanel>("Channels").Visibility=Get<Button>("Filter").Visibility=history?Visibility.Collapsed:Visibility.Visible;
                Get<ScrollViewer>("History").Visibility=Get<Button>("ClearLog").Visibility=history?Visibility.Visible:Visibility.Collapsed;
                foreach(string key in new[]{"Intelligence","Records"}){
                    bool active=history==(key=="Records");
                    Get<Button>(key).Background=UI.Ink(active?Themes.Current.Active:"Transparent");
                    Get<Button>(key).Foreground=UI.Ink(active?Themes.Current.Text:Themes.Current.Dim);
                }
            };
            Get<Button>("Records").Click+=delegate{showLog(true);};
            Get<Button>("Intelligence").Click+=delegate{showLog(false);};
            Get<CheckBox>("Pvp").Click+=delegate{PaintFeed(true);};
            Get<Button>("Filter").Click+=delegate{
                filter=!filter;RefreshMessages();
            };
            Get<Button>("Browse").Click+=delegate{
                using(var picker=new System.Windows.Forms.FolderBrowserDialog{Description="选择 EVE 的 Chatlogs 目录",SelectedPath=folder,ShowNewFolderButton=false}){
                    if(picker.ShowDialog()==System.Windows.Forms.DialogResult.OK){folder=config.LogPath=picker.SelectedPath;origin="";board.Save();ResetReports();}
                }
            };
            Get<Button>("Extra").Click+=delegate{ChooseChannel();};
            var kb=Get<ListBox>("Battles");
            kb.MouseLeave+=delegate{dirty=true;};
            kb.SelectionChanged+=delegate{
                var row=kb.SelectedItem as KillRow;Star s;
                if(row!=null && Map.Stars.TryGetValue(row.Kill.SystemId,out s))Select(s,s.Region!=region);
            };
            kb.AddHandler(Button.ClickEvent,new RoutedEventHandler((s,e)=>{
                var button=e.OriginalSource as Button;
                var row=button==null?null:button.DataContext as KillRow;
                if(row!=null)Open(row.Kill.Link);
            }));
            Get<ListBox>("ChannelLog").SelectionChanged+=delegate{
                var entry=Get<ListBox>("ChannelLog").SelectedItem as Signal;
                if(entry!=null && entry.At!=null)Select(entry.At,true);
            };
            Get<Button>("Watchlist").Click+=delegate{OpenWatches();};
            Get<Button>("HorkLocate").Click+=delegate{
                var hork=Map.Find("Horkkisen");
                if(hork==null)return;
                var detail=Get<TextBlock>("HorkText").Text;
                var entry=board.History.FirstOrDefault(e=>e.Note=="霍尔吉森活动报告 "+detail && e.HasSystem);
                if(!board.SelectHistory(entry))LocateEvent(hork);
            };
            Get<Button>("HorkDismiss").Click+=delegate{
                var b=Get<Border>("HorkBanner");
                dismissedHorkKey=b.Tag as string??"";
                b.Visibility=Visibility.Collapsed;
            };
            Window.Closed+=delegate{closed=true;timer.Stop();logTimer.Stop();lifetime.Cancel();if(feed!=null)feed.Cancel();};
            SetupReviewPanel();SetupChannelFilters();SetupSituation();
            follow=false;
            ChooseHome(new List<Signal>(),false);
            RestoreMapPage();
            ShowLog(new List<Signal>(),"读取中…");PaintFeed();
            UpdateClock();
            if(!interactive)return;
            logTimer.Interval=TimeSpan.FromMilliseconds(config.PollMs);
            logTimer.Tick+=delegate{board.ObserveClient(WindowGuard.Foreground);Reload();};
            timer.Tick+=delegate{
                PollScreen();
                UpdateClock();
                tick++;if(tick%300==0)SyncBridges();
                if(tick%15==0 && !reading)ChooseHome(log.Positions,false);
                if(reports.Count!=0 || clearOverflow.Count!=0 || bucketKills.Count!=0 || bucketBubbles.Count!=0)UpdateOverlay();
                else {
                    if(messages.Count!=0 || reportHistory.Count!=0)RefreshMessages();
                    if(Get<Border>("ReviewPanel").Visibility==Visibility.Visible)RefreshReviewPanel();
                }
                board.CheckChannelAudio();
                FlushSlowKbTabs();
                ExpireBattleProgress(DateTime.UtcNow);
                Chart.ExpireKills(DateTime.UtcNow);
                board.ResolveKillVictims();
                if(dirty || tick%5==0)PaintFeed();
                ResolveShips();
            };
        }
        internal bool ServicesRunning {get{return timer.IsEnabled || logTimer.IsEnabled || feed!=null;}}
        internal void StartServices()
        {
            // Dashboard owns the only first-render handler: a modal guide pumps dispatcher events.
            if(closed || !config.FirstRunSeen || ServicesRunning)return;
            verifyWatches=true;
            LoadPersonal(PersonalPath);RebuildRoutes();
            if(Chart.Selected==null && currentMode!="All")OpenNearby();
            timer.Start();logTimer.Start();Reload();StartFeed();SyncBridges();
        }
        void OpenNearby()
        {
            follow=false;
            var at=new[]{Chart.Selected,Chart.Home,Map.Find("4-HWWF")}.FirstOrDefault(s=>s!=null && s.Plotted);
            if(at==null)Chart.All();else Chart.FocusStar(at);
            MapMode("All",at);
            if(at!=null)Select(at,false);
        }
        void ChooseChannel()
        {
            var prompt=new Window{Title="频道预警规则",Width=560,Height=Math.Min(620,SystemParameters.WorkArea.Height),Owner=Window,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                ResizeMode=ResizeMode.NoResize,Resources=Window.Resources,Background=UI.Ink(Themes.Current.Raised),Foreground=UI.Ink(Themes.Current.Text),FontFamily=Window.FontFamily};
            var panel=new StackPanel{Margin=new Thickness(22,16,22,12)};
            Func<string,string,string,TextBox> field=(caption,value,hint)=>{
                panel.Children.Add(new TextBlock{Text=caption,FontSize=15,FontWeight=FontWeights.SemiBold});
                var input=new TextBox{Text=value,Padding=new Thickness(8,6,8,6),Margin=new Thickness(0,6,0,5),
                    Background=UI.Ink(Themes.Current.InputBg),Foreground=UI.Ink(Themes.Current.Text),CaretBrush=UI.Ink(Themes.Current.Accent),BorderBrush=UI.Ink(Themes.Current.Line),MaxLength=280};
                panel.Children.Add(input);
                panel.Children.Add(new TextBlock{Text=hint,Foreground=UI.Ink(Themes.Current.Dim),FontSize=12,Margin=new Thickness(0,0,0,15)});
                return input;
            };
            var channels=field("频道名包含 · 每行一个",config.EffectiveChannels(),"回车新增频道，亦可用逗号分隔。匹配任一片段，留空仅分析本地频道。");
            channels.AcceptsReturn=true;channels.Height=76;channels.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;
            var words=field("正文关键词（可选）",config.IntelWords??"","逗号分隔，留空自动识别报点。明确的安全报告始终可解除警报。");
            panel.Children.Add(new TextBlock{Text="刷新与过期",FontSize=15,FontWeight=FontWeights.SemiBold});
            var timings=new System.Windows.Controls.Primitives.UniformGrid{Columns=4,Margin=new Thickness(0,9,0,8)};
            panel.Children.Add(timings);
            Func<string,int,TextBox> timing=(title,value)=>{
                var col=new StackPanel{Margin=new Thickness(0,0,8,0)};
                col.Children.Add(new TextBlock{Text=title,FontSize=12});
                var box=new TextBox{Text=value.ToString(),MaxLength=4,Foreground=UI.Ink(Themes.Current.Text),Background=UI.Ink(Themes.Current.InputBg),
                    BorderBrush=UI.Ink(Themes.Current.Line),CaretBrush=UI.Ink(Themes.Current.Accent),Padding=new Thickness(7,6,7,6),Margin=new Thickness(0,5,0,0)};
                col.Children.Add(box);timings.Children.Add(col);return box;
            };
            var poll=timing("日志检查（毫秒）",config.PollMs);
            var seconds=timing("气泡（秒）",config.BubbleSeconds);
            var riskTime=timing("普通警报（秒）",config.RiskSeconds);
            timing("隐投（固定秒）",180).IsEnabled=false;
            panel.Children.Add(new TextBlock{Text="日志 250–3000 毫秒    气泡 10–600 秒    警报 15–900 秒    隐投 180 / 300 秒",
                FontSize=12,Foreground=UI.Ink(Themes.Current.Dim)});
            panel.Children.Add(new TextBlock{Text="按报点时间过期，clr 立即解除。单独的探针线索仅标记星系。",
                FontSize=12,Margin=new Thickness(0,5,0,15),Foreground=UI.Ink(Themes.Current.Warning)});
            var motion=new CheckBox{Content="同名角色在相邻星系连续被报告时显示移动轨迹",IsChecked=config.TrackReports};
            panel.Children.Add(motion);
            var row=new DockPanel{Margin=new Thickness(0,20,0,0)};
            var save=new Button{Content="保存并应用",IsDefault=true,Background=UI.Ink(Themes.Current.PrimaryBg),Foreground=UI.Ink(Themes.Current.PrimaryFg),Padding=new Thickness(14,0,14,0)};
            DockPanel.SetDock(save,Dock.Right);row.Children.Add(save);
            var cancel=new Button{Content="取消",IsCancel=true,Margin=new Thickness(0,0,10,0)};
            DockPanel.SetDock(cancel,Dock.Right);row.Children.Add(cancel);
            var warning=new TextBlock{Foreground=UI.Ink(Themes.Current.Danger)};row.Children.Add(warning);
            panel.Children.Add(row);prompt.Content=new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
            save.Click+=delegate{
                int length,period,hold;
                if(!int.TryParse(poll.Text,out period)||period<250||period>3000||
                    !int.TryParse(seconds.Text,out length)||length<10||length>600||
                    !int.TryParse(riskTime.Text,out hold)||hold<15||hold>900){
                    warning.Text="请检查时间范围";return;
                }
                config.PollMs=period;config.RiskSeconds=hold;config.WatchSeconds=600;
                logTimer.Interval=TimeSpan.FromMilliseconds(period);
                config.ChannelKeys=channels.Text.Trim();config.IntelWords=words.Text.Trim();
                config.BubbleSeconds=length;config.TrackReports=motion.IsChecked==true;prompt.DialogResult=true;
            };
            if(prompt.ShowDialog()==true){board.Save();filter=true;ResetReports();}
        }
        Signal[] fieldRows;
        internal void RefreshScreenFields(Signal[] matches)
        {
            fieldRows=matches;
            DrawScreenFields();
        }
        void DrawScreenFields()
        {
            var fields=Get<TextBlock>("ScreenFields");
            if(Get<Border>("ScreenFieldsPanel").Visibility!=Visibility.Visible){fields.Text="";return;}
            if(fieldRows==null || fieldRows.Length==0){
                fields.Text=screenHint+"\n\n框选频道正文并保持可见。只显示与本帧日志匹配的字段。";
                return;
            }
            var lines=new List<string>();
            foreach(var e in fieldRows){
                var names=e.AmberPilots??new string[0];
                string white=String.Join("  ",(e.WhiteMask??"").Split('|').Select(s=>s.Trim()).Where(s=>s.Any(Char.IsLetterOrDigit)));
                lines.Add(e.ShortTime+"  ·  "+e.Channel+"\n星系　"+(e.At==null?"—":e.At.Name)+"     舰型　"+(e.Hull==""?"—":e.Hull)+
                    "\n角色　"+(names.Length==0?"—":String.Join("、",names))+"\n白字　"+(white==""?"—":white));
            }
            fields.Text=String.Join("\n\n",lines);
        }
        int settingsRevision;
        internal static bool ShouldPublishFrame(ScreenFrame captured,ScreenFrame current){return Object.ReferenceEquals(captured,current);}
        void ResetReports()
        {
            settingsRevision++;
            RefreshScreenFields(null);
            ClearScans();
            ShowLog(new List<Signal>(),"重新匹配中…");
            Reload();
        }
        async void Reload()
        {
            if(reading || closed)return;
            reading=true;
            int version=settingsRevision;
            var path=folder;var channel=config.EffectiveChannels();var words=config.IntelWords;
            var frame=screenFrame;
            try{
                bool colorEnabled=config.LogZone!=null && config.LogZone.Enabled;
                var marked=config.MarkedDroppers.Concat(config.PilotTags.Keys).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                await Task.Run(()=>log.Update(path,channel,words,frame,marked,colorEnabled));
                if(closed || version!=settingsRevision)return;
                // A screen capture can arrive while the file scan runs. The
                // LogBook has then computed a valid snapshot for an obsolete
                // frame, which must not be published to the visible chart.
                if(!ShouldPublishFrame(frame,screenFrame))return;
                SetChannelHealth(log.MatchedChannels,log.Status);
                if(frame!=null){
                    ScreenState(frame.Rows.Count==0?"未见彩色链接":log.MatchedRows==0?"等待匹配日志":"已匹配 "+log.MatchedRows+" 行");
                    if(fieldRows!=log.ScreenMatches)RefreshScreenFields(log.ScreenMatches);
                }
                if(log.Retracted.Count>0 || !Object.ReferenceEquals(displayedIntel,log.Intel) || logStatus!=log.Status){
                    bool save=RetractPilots(log.Retracted);
                    if(log.Retracted.Count>0)board.RetractHistory(log.Retracted);
                    ChooseHome(log.Positions,false);SetScanSource(log);DisplayReports();
                    if(save)board.Save();
                    if(log.Retracted.Count>0)board.CorrectReports(log.Retracted,reports);
                }
            }
            catch(Exception e){SetChannelHealth(0,"日志读取失败");RefreshScreenFields(null);Write("Logs","日志读取失败");Get<TextBlock>("Logs").ToolTip=e.Message;return;}
            finally{reading=false;if((version!=settingsRevision || !ShouldPublishFrame(frame,screenFrame)) && !closed)Reload();}
            if(config.DScanEnabled && scanBindings.Count>0 && version==settingsRevision)ReadNextScan();
        }
        Dictionary<int,int> outbound=new Dictionary<int,int>();
        internal int OutboundJumps(string system)
        {
            int d;var at=Map.Find(system);
            return at!=null && outbound.TryGetValue(at.Id,out d)?d:-1;
        }
        internal string AlertDistance(string system,int inbound)
        {
            return Signal.DistanceLabel(inbound,OutboundJumps(system),config.ShowOutbound);
        }
        internal void StampJump(Signal s)
        {
            int d;
            s.Jumps=(s.At!=null && jumps.TryGetValue(s.At.Id,out d))?d:-1;
            s.Outbound=(s.At!=null && outbound.TryGetValue(s.At.Id,out d))?d:-1;
            s.ShowOutbound=config.ShowOutbound;
        }
        internal void RefreshJumpDisplay()
        {
            foreach(var s in reports)StampJump(s);
            foreach(var s in messages)StampJump(s);
            foreach(var s in Chart.Intel.Bubbles)StampJump(s);
            foreach(var s in Chart.Intel.ActiveReports.Values)StampJump(s);
            foreach(var s in Chart.Intel.EssAlerts.Values)StampJump(s);
            foreach(var s in Chart.Intel.MissingReports.Values)StampJump(s);
            foreach(var s in Chart.Intel.SafeConfirmed.Values)StampJump(s);
            foreach(var s in Chart.Losses)StampJump(s);
            RefreshMessages();
            Get<ListBox>("ChannelLog").Items.Refresh();
            UpdateNearest();Chart.InvalidateVisual();dirty=true;
        }
        // A screen correction, ship-name lookup or filter switch is not another arrival.
        readonly Dictionary<string,DateTime> arrivalTimes=new Dictionary<string,DateTime>();
        readonly HashSet<long> incomingKills=new HashSet<long>();
        internal HashSet<string> NewReports(IEnumerable<Signal> source,DateTime now)
        {
            var cutoff=now.AddSeconds(-15);
            foreach(var key in arrivalTimes.Where(p=>p.Value<cutoff).Select(p=>p.Key).ToArray())arrivalTimes.Remove(key);
            var fresh=new HashSet<string>();
            foreach(var e in source){
                if(e.Time<cutoff || e.Time>now || e.IsExpired)continue;
                string key=String.Join("\u001f",e.Time.Ticks.ToString(),e.Channel,e.Pilot,e.Text);
                if(arrivalTimes.ContainsKey(key))continue;
                arrivalTimes[key]=e.Time;
                fresh.Add(e.BubbleKey);
                if(e.At!=null)Chart.PulseArrival(e.At.Id,false);
            }
            return fresh;
        }
        static void AnimateRows(ListBox list,IEnumerable<object> arrivals,bool kill)
        {
            if(!list.IsVisible || !SystemParameters.ClientAreaAnimation)return;
            var batch=arrivals.Take(8).ToArray();
            if(batch.Length==0)return;
            list.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(delegate{
                if(!list.IsVisible || !SystemParameters.ClientAreaAnimation)return;
                foreach(var item in batch){
                    var row=list.ItemContainerGenerator.ContainerFromItem(item) as ListBoxItem;
                    if(row==null || !row.IsVisible || !ReferenceEquals(row.Content,item))continue;
                    var offset=new TranslateTransform();
                    row.RenderTransform=offset;
                    var duration=new Duration(TimeSpan.FromMilliseconds(380));
                    offset.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(kill?12:-10,0,duration){
                        EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
                    row.BeginAnimation(UIElement.OpacityProperty,new DoubleAnimation(.45,1,duration){FillBehavior=FillBehavior.Stop});
                }
            }));
        }
        internal void ShowLog(List<Signal> entries,string status,List<Signal> alerts=null,List<Signal> history=null)
        {
            messages=entries;logStatus=status;
            reports=alerts??entries.Where(e=>e.Kind=="危险" || e.Kind=="安全" || e.PartialDeparture || e.KillReport || e.Wormhole).ToList();
            reportHistory=history??reports;
            var incoming=NewReports(reports,DateTime.UtcNow);
            UpdateOverlay();
            if(incoming.Count!=0){
                var list=Get<ListBox>("ChannelLog");
                AnimateRows(list,list.Items.Cast<Signal>().Where(e=>!e.IsExpired && incoming.Contains(e.BubbleKey)),false);
            }
        }
        Signal ClearView(Signal e)
        {
            Signal view;
            if(e.At!=null && (Chart.Intel.MissingReports.TryGetValue(e.At.Id,out view) || Chart.Intel.SafeConfirmed.TryGetValue(e.At.Id,out view)) &&
                view.Time==e.Time && view.Channel==e.Channel && view.Pilot==e.Pilot && view.Text==e.Text)return view;
            return null;
        }
        void RefreshMessages(DateTime? clockOverride=null)
        {
            Write("Logs",logStatus);
            string channels=config.EffectiveChannels();
            Get<TextBlock>("Logs").ToolTip=logStatus+"\n"+folder+"\n频道  "+(channels==""?"本地":channels);
            Get<Button>("Extra").ToolTip="频道关键词  "+(channels==""?"本地":channels)+"\n气泡停留 "+config.BubbleSeconds+" 秒";
            Get<Button>("Filter").Content=filter?"全部发言":"只看情报";
            var now=clockOverride??DateTime.UtcNow;
            var cleared=reports.Where(c=>c.At!=null && c.Kind=="安全" && c.Time<=now)
                .GroupBy(c=>c.At).ToDictionary(g=>g.Key,g=>g.Max(c=>c.Time));
            var since=now.AddSeconds(-LogBook.DisplaySeconds);
            var sourceRows=(filter?reportHistory:messages).Where(e=>e.Time>since && e.Time<=now);
            var current=new HashSet<Signal>(reports);
            var essCounts=ChannelIntel.ActiveEssCounts(reports,now,config.RiskSeconds);
            var rows=FilterChannelRows(sourceRows.Select(e=>{
                bool report=e.Kind=="危险" || e.Kind=="安全" || e.PartialDeparture || e.KillReport || e.Wormhole;
                var clear=e.Kind=="安全"?ClearView(e):null;
                bool expired=report && (e.Kind=="安全"?clear==null:!current.Contains(e) || (now-e.Time).TotalSeconds>=config.RiskSeconds ||
                    (e.Kind!="战报" && e.Kind!="虫洞" && e.At!=null && cleared.ContainsKey(e.At) && cleared[e.At]>e.Time));
                var view=expired?e.Clone():clear??ChannelIntel.EssView(e,essCounts);
                if(expired)view.IsExpired=true;
                string hint=expired?"":view.BridgeHint(Chart.BridgeEndpoints);
                if(!expired && Chart.Intel.SquadRows.Count!=0 && Chart.Intel.SquadRows.Contains(e.BubbleKey))hint=hint==""?"小队":"小队 · "+hint;
                if(hint!=""){
                    view=view.Clone();
                    view.Summary=hint+" · "+(view.Summary==""?view.Detail:view.Summary);
                }
                channelBadges.Stamp(view);
                StampJump(view);
                return view;
            }).ToList()).ToArray();
            if(logStatus.Contains("条报告"))Write("Logs","近 1 小时  "+rows.Length+(filter?" 条报告":" 条发言"));
            var list=Get<ListBox>("ChannelLog");
            bool same=list.Items.Count==rows.Length && list.Items.Cast<Signal>().Zip(rows,(a,b)=>a.IsExpired==b.IsExpired && a.Time==b.Time && a.Pilot==b.Pilot && a.Text==b.Text && a.Kind==b.Kind && a.Summary==b.Summary && a.SafeAt==b.SafeAt && a.Scan==b.Scan && a.Jumps==b.Jumps && a.ShowOutbound==b.ShowOutbound && a.Outbound==b.Outbound && a.Colored==b.Colored && a.Channel==b.Channel && a.At==b.At).All(x=>x);
            if(!same)SetChannelRows(list,rows);
            var empty=Get<TextBlock>("NoLog");
            empty.Visibility=rows.Length==0?Visibility.Visible:Visibility.Collapsed;
            empty.Text=ChannelFilterActive?"没有匹配的记录，请调整筛选":filter?"等待预警 请点击「预警规则」选择频道":"等待频道日志 请选择 Chatlogs 文件夹";
        }
        void ToggleDropper(string name)
        {
            SetPilotTag(name,PilotTag.Dropper);
        }
        internal void SetPilotTag(string name,PilotTag tag)
        {
            if(String.IsNullOrWhiteSpace(name) || !PilotTagSet.Items.Contains(tag))return;
            bool enable=(Chart.GetTag(name)&tag)==0 && !(tag==PilotTag.Dropper && Chart.AutoDropper(name));
            ApplyPilotTag(name,tag,enable);
            Write("Hover",(enable?"已标记为 "+StarChart.TagName(tag)+" ":"已取消 "+StarChart.TagName(tag)+" 标记 ")+name);
        }
        // Automatic bucket evidence shares the bit, not the manual edit side effects.
        void StorePilotTags(string name,PilotTag next)
        {
            if(next==PilotTag.None){
                Chart.PilotTags.Remove(name);
                config.PilotTags.Remove(name);
            }else{
                Chart.PilotTags[name]=next;
                config.PilotTags[name]=next.ToString();
            }
            if((next&PilotTag.Dropper)!=0?Chart.Marked.Add(name):Chart.Marked.Remove(name))
                config.MarkedDroppers=Chart.Marked.OrderBy(n=>n,StringComparer.OrdinalIgnoreCase).ToList();
        }
        void ApplyPilotTag(string name,PilotTag tag,bool enable,int rank=0)
        {
            var current=Chart.GetTag(name);
            CovertRecord r;
            if(tag==PilotTag.Dropper){
                if(enable)config.UnverifiedMarks.RemoveAll(n=>String.Equals(n,name,StringComparison.OrdinalIgnoreCase));
                if(enable && rank==0)rank=config.Covert.TryGetValue(name,out r) && r.Rank==3?3:2;
                SetIdentity(name,enable?rank:0);
            }else if(tag==PilotTag.Bucket){
                config.AutoBuckets.Remove(name);
                if(!enable){
                    if(!config.Covert.TryGetValue(name,out r))r=config.Covert[name]=new CovertRecord();
                    r.BucketDismissedTicks=DateTime.UtcNow.Ticks;
                }
            }
            StorePilotTags(name,enable?current|tag:current&~tag);
            board.Save();UpdateOverlay();Chart.InvalidateVisual();
        }
        void OpenWatches()
        {
            var menu=new ContextMenu{PlacementTarget=Get<Button>("Watchlist")};
            var manage=new MenuItem{Header="标记管理…"};
            manage.Click+=delegate{OpenTagManager();};menu.Items.Add(manage);menu.Items.Add(new Separator());
            foreach(var w in Chart.Intel.Watches){
                var item=new MenuItem{Header=w.Detail+"    剩余 "+Math.Max(0,(int)(w.Until-DateTime.UtcNow).TotalSeconds)+" 秒",
                    ToolTip=w.Tags.RecordText+"\n"+w.Evidence.Explanation,Padding=new Thickness(8,5,8,5)};
                item.Click+=delegate{Select(w.Latest.At,true);};menu.Items.Add(item);
            }
            AddLedgerMenus(menu);
            if(menu.Items.Count>0)menu.IsOpen=true;
        }
        internal void UpdateOverlay(DateTime? clockOverride=null,long? soundNowMs=null)
        {
            var now=clockOverride??DateTime.UtcNow;
            var previous=Chart.Risk;
            IEnumerable<Signal> extra=clearOverflow;
            if(areaWarnings.Count>0)extra=extra.Concat(areaWarnings);
            bool changed=ObservePilots(reports,now);
            var filtered=FilterCovertKills(reports,now);
            if(filtered.Count!=reports.Count)extra=extra.Concat(reports.Except(filtered).Where(e=>e.Kind=="危险"));
            var frame=IntelFrame.Build(filtered,now,config.BubbleSeconds,config.TrackReports,config.RiskSeconds,config.WatchSeconds,Chart.Marked,Chart.PilotTags,extra,config.Covert);
            AddBucketAlerts(frame,now);
            if(UpdateLedger(frame,filtered,now) || changed)board.Save();
            foreach(var s in frame.Bubbles)StampJump(s);
            foreach(var s in frame.ActiveReports.Values)StampJump(s);
            foreach(var s in frame.EssAlerts.Values)StampJump(s);
            foreach(var s in frame.MissingReports.Values)StampJump(s);
            foreach(var s in frame.SafeConfirmed.Values)StampJump(s);
            Chart.AutoReviewEnabled=config.AutoCovertReview;
            Chart.SetIntel(frame,config.BubbleSeconds);
            RefreshMessages(now);
            board.RecordActivities(reports,frame,now);
            foreach(var key in recordedNotices.Where(p=>p.Value<now).Select(p=>p.Key).ToArray())recordedNotices.Remove(key);
            // Key by the original departure, not a deadline that late evidence can shift.
            foreach(var key in announcedSafe.Where(p=>p.Value<now).Select(p=>p.Key).ToArray())announcedSafe.Remove(key);
            foreach(var kv in frame.SafeConfirmed){
                var safe=kv.Value;
                string key=kv.Key+"|"+safe.Time.Ticks;
                if(announcedSafe.ContainsKey(key))continue;
                var expiry=safe.Time.AddSeconds(IntelFrame.ClearHistorySeconds);
                int h;
                if(jumps.TryGetValue(kv.Key,out h) && config.RangeTone(h)>0 && !(config.ExcludedMuteAll && board.IsExcludedSystem(safe.At.Name))){
                    if(board.NotifyAllClear(safe.At.Name,h,soundNowMs,FirstNotice("clear/"+key,expiry)))announcedSafe[key]=expiry;
                }else{
                    if(FirstNotice("clear/"+key,expiry))board.RecordSound(1,safe.Jumps,false,"解除警报",new SoundSite(safe.At.Name,safe.Jumps){Report=safe});
                    announcedSafe[key]=expiry;
                }
            }
            // Special Horkkisen (霍尔吉森) activity alert: report every activity regardless of jump distance.
            var horkReports=reports.Where(r=>r.SpecialWatch && r.Kind=="危险" && r.Time<=now && (now-r.Time).TotalSeconds<=600)
                .OrderByDescending(r=>r.Time).ToList();
            var latestHork=horkReports.FirstOrDefault();
            if(latestHork!=null){
                string hKey=latestHork.BubbleKey;
                string hTitle=String.IsNullOrEmpty(latestHork.SpecialTag)?"霍尔吉森活动报告":latestHork.SpecialTag;
                string hDetail=hTitle+" "+latestHork.ShortTime+" "+latestHork.Text;
                if(dismissedHorkKey!=hKey){
                    var banner=Get<Border>("HorkBanner");
                    banner.Tag=hKey;
                    Get<TextBlock>("HorkText").Text=hDetail;
                    banner.Visibility=Visibility.Visible;
                }
                if(!announcedHork.Contains(hKey)){
                    if((now-latestHork.Time).TotalSeconds<=180){
                        if(board.NotifyHorkkisen(hTitle,hDetail,soundNowMs,false,"频道"))announcedHork.Add(hKey);
                    }else announcedHork.Add(hKey);
                }
            }else{
                var banner=Get<Border>("HorkBanner");
                if(banner.Tag as string==null || !(banner.Tag as string).StartsWith("kb/"))banner.Visibility=Visibility.Collapsed;
            }
            if(announcedHork.Count>200)announcedHork.Clear();
            board.NotifyChannelReports(filtered,now,soundNowMs);
            var tracked=Chart.Intel.Watches;
            var b=Get<Button>("Watchlist");
            b.Content="角色标记"+(tracked.Count>0?" · 预警 "+tracked.Count:"")+"  ▴";
            b.ToolTip="历史记录或两跳联判可能误报。点击查看最后目击、管理角色标记。\n"+String.Join("\n",tracked.Take(8).Select(w=>w.Detail));
            if(verifyWatches && !checking && Candidates().Any())VerifyNext();
            if(!previous.SetEquals(Chart.Risk)){UpdateNearest();ShowRoute(pointer);}
            RefreshReviewPanel();RefreshSituation();
        }
        internal void RefreshHome(){ChooseHome(log.Positions,false);}
        internal void ChooseHome(List<Signal> positions,bool cycle)
        {
            var options=new List<Tuple<string,Star,string>>();
            var manual=new List<Tuple<string,Star,string>>();
            foreach(var area in board.Areas.Where(a=>a.Zone.Enabled)){
                var star=Map.Find(area.Locator.Value(area.Zone.Location));
                if(star!=null){
                    var source=area.Locator.Source(area.Zone.Location);
                    (source=="手填"?manual:options).Add(Tuple.Create(area.Label,star,source+" "+area.Label));
                }
            }
            foreach(var entry in positions.Where(e=>e.At!=null && e.Time<=DateTime.UtcNow.AddMinutes(5)))
            {
                var age=DateTime.UtcNow-entry.Time;
                options.Add(Tuple.Create("log:"+entry.Pilot,entry.At,
                    entry.Pilot+" "+(age.TotalDays>=1?(int)age.TotalDays+"天前":Math.Max(0,(int)age.TotalMinutes)+"分前")));
            }
            options.AddRange(manual);
            int index=options.FindIndex(p=>p.Item1==origin);
            if(index<0)index=0;
            sources=options;
            var opt=options.ElementAtOrDefault(index);
            origin=opt==null?"":opt.Item1;
            var focus=opt==null?null:opt.Item2;
            homeLabel=opt==null?"等待读屏或本地日志":opt.Item3;
            Write("MyStar",focus==null?"位置未知":focus.DisplayName+" "+focus.Sec+" "+focus.Region);
            Write("Source",homeLabel);Get<TextBlock>("Source").ToolTip=homeLabel;
            Get<Button>("Origin").IsEnabled=options.Count>1;
            Get<Button>("Origin").ToolTip=String.Join("\n",options.Select(o=>o.Item3+"   "+o.Item2.DisplayName));
            if(Chart.Home!=focus || cycle){
                Chart.Home=focus;RebuildRoutes();
                if(follow && focus!=null)Select(focus,true,true);
                dirty=true;Chart.InvalidateVisual();
            }
            if(Chart.Selected==null)Write("Selected","未选择星系");else Describe(Chart.Selected);
        }
        internal void Track(RegionView area)
        {
            if(Map.Find(area.Locator.Value(area.Zone.Location))==null)return;
            origin=area.Label;follow=true;ChooseHome(log.Positions,true);
        }
        void Search()
        {
            string name=Get<TextBox>("SystemSearch").Text.Trim();if(name=="")return;
            Star found=Map.Find(name)??Map.Stars.Values.FirstOrDefault(s=>s.Name.StartsWith(name,StringComparison.OrdinalIgnoreCase) || (!String.IsNullOrEmpty(s.Zh) && s.Zh.StartsWith(name,StringComparison.OrdinalIgnoreCase)));
            if(found!=null)Select(found,true);else Write("Hover","没有匹配的星系");
        }
        void Describe(Star s)
        {
            string jump=Chart.Home==null?"未定位":Network.Distance.ContainsKey(s.Id)?Network.Distance[s.Id]+" 跳":"无已知路线";
            Write("Selected",s.DisplayName+" "+s.Sec+" "+(s==Chart.Home?"当前位置":jump));
        }
        internal void Select(Star s,bool focus,bool auto=false,bool forceRegion=false)
        {
            if(s!=null && s.Id==ChannelIntel.HorkkisenId){
                if(!Chart.Projecting || Chart.InClusterView || Chart.Rally==null || Chart.Rally.Id!=30000240){
                    Chart.FitProjection(Map.Find("4-HWWF"));MapMode("Projection");SelectKbTab(0);
                }
                auto=forceRegion=false;
            }
            follow=auto;Chart.Selected=s;
            Get<Button>("SystemKB").IsEnabled=s!=null;
            if(s==null){
                Get<ListBox>("Battles").SelectedIndex=-1;
                Get<ListBox>("ChannelLog").SelectedIndex=-1;
                pointer=null;ShowRoute(null);
                Write("Selected","未选择星系");Write("Hover","单击星系选中，右键星系取消选择");return;
            }
            LastFocusedStar=s;
            bool changed=region!=s.Region;
            region=s.Region;
            Get<Button>("Region").Content=region+"     ▾";
            bool stays=!auto && !forceRegion && Chart.InProjection(s);
            if(stays && focus)Chart.ResetProjection();
            if(!stays && (focus || (changed && Chart.Regional) || Chart.Projecting))FitMap(s);
            Write("SystemCount",Chart.InClusterView?KbGroupTitles[ClusterKbGroup]+" "+Chart.ActiveSlots.Count+" 星系":
                Chart.Projecting?"跨星域 "+Chart.ActiveSlots.Count+" 星系":Map.Stars.Values.Count(n=>n.Region==region && n.Plotted)+" 个星系");
            ShowRoute(null);
            Describe(s);
            if(!s.Plotted)Write("Hover","此星系没有公开二维坐标");
            else Write("Hover",Chart.InClusterView?KbGroupTitles[ClusterKbGroup]+(Chart.RegionCluster==3?" 全图 · 低安星系分散在相连星门附近":" 联合星图"):
                Chart.Projecting?"按距 4-HWWF 的光年数分层 · 悬停星系高亮相连星门":
                config.Dotlan && Chart.Regional && !Chart.Topology?"此星域缺少拓扑数据，已使用 2D":"滚轮缩放    拖动平移    点击星系查看");
            Chart.InvalidateVisual();if(changed)PaintFeed(true);
        }
        readonly Dictionary<int,int> kbSystems=new Dictionary<int,int>();
        void IndexKbSystems()
        {
            // The core diagram also includes low-sec approaches beyond the entry gate.
            foreach(int id in StarChart.CorePanelIds(true))if(Map.Stars[id].IsLowSec)kbSystems[id]=0;
            for(int g=0;g<KbGroups.Length;g++){
                foreach(var s in Map.Stars.Values.Where(star=>KbGroups[g].Contains(star.Region))){
                    kbSystems[s.Id]=g;
                    foreach(int id in s.Gates){
                        Star adjacent;
                        if(Map.Stars.TryGetValue(id,out adjacent) && adjacent.IsLowSec && !kbSystems.ContainsKey(id))kbSystems.Add(id,g);
                    }
                }
            }
        }
        internal int KbGroupOf(Battle b)
        {
            int group;return kbSystems.TryGetValue(b.SystemId,out group)?group:-1;
        }
        internal void FlushSlowKbTabs(DateTime? clockOverride=null)
        {
            var now=clockOverride??DateTime.UtcNow;
            bool changed=false;
            for(int g=1;g<KbGroups.Length;g++){
                if(IsFastKbGroup(g))continue;
                if(kbPendingUnread[g] && now>=kbNextSlowSync[g]){
                    kbPendingUnread[g]=false;
                    kbUnread[g]=true;
                    kbNextSlowSync[g]=now.AddSeconds(OuterRefreshSeconds);
                    changed=true;
                }
            }
            if(changed)UpdateKbTabs();
        }
        internal void SelectKbTab(int index)
        {
            kbTab=Math.Max(0,Math.Min(2,index));
            kbUnread[kbTab]=false;
            kbPendingUnread[kbTab]=false;
            UpdateKbTabs();
            PaintFeed(true);
            ResolveShips();
        }
        void UpdateKbTabs()
        {
            string[] names={"KbTabCore","KbTabNorth","KbTabWest"};
            for(int i=0;i<names.Length;i++){
                var btn=Get<Button>(names[i]);
                bool active=i==kbTab;
                btn.Background=UI.Ink(active?Themes.Current.Active:"Transparent");
                btn.Foreground=UI.Ink(active?Themes.Current.Text:Themes.Current.Dim);
                btn.ToolTip=KbGroupTitles[i]+(i==0?"（始终实时刷新）":active?"（当前选中 实时刷新）":"（后台慢速刷新 30s 仅大量 KM 提示音）")+
                    (i==0?"\n含静特对和 4-H 伞环图中的低安星系。":"\n包含星门直连的低安星系。");
            }
            Get<System.Windows.Shapes.Ellipse>("KbDotNorth").Visibility=kbUnread[1]?Visibility.Visible:Visibility.Collapsed;
            Get<System.Windows.Shapes.Ellipse>("KbDotWest").Visibility=kbUnread[2]?Visibility.Visible:Visibility.Collapsed;
        }
        internal void Add(Battle battle)
        {
            CaptureCovertKill(battle);
            if(!seen.Add(battle.Id))return;
            if(InKbTab(battle))incomingKills.Add(battle.Id);
            if(battle.ShipId!=60244 && battle.ShipId!=92183 && (!battle.Npc || Get<CheckBox>("Pvp").IsChecked!=true) &&
                battle.Time>=DateTime.UtcNow.AddMinutes(-KillDotMinutes) && OnCurrentMap(battle))Chart.PulseArrival(battle.SystemId,true);
            RememberBucketKill(battle);
            battle.Ship=battle.ShipId==60244?"统合部流氓分析信标":battle.ShipId==92183?"统合部旗舰流氓分析信标":Ships.Name(battle.ShipId)??Ships.Translate(battle.Ship);
            battles.Insert(0,battle);
            board.MatchPendingKills(battle);
            if(battles.Count>1200){journalKills.Remove(battles[battles.Count-1].Id);battles.RemoveAt(battles.Count-1);}
            if(seen.Count>18000){seen.Clear();foreach(var k in battles)seen.Add(k.Id);}
            int grp=KbGroupOf(battle);
            var now=DateTime.UtcNow;
            CheckBattleReport(battle,now);
            if(battle.SystemId==ChannelIntel.HorkkisenId && !battle.Npc && battle.Time>=now.AddMinutes(-5)){
                NoteAreaWarning(Map.Stars[battle.SystemId],now);
                string hKey="kb/"+battle.Id;
                journalKills.Add(battle.Id);
                string hTitle="霍尔吉森 zKB 战报活动";
                string hDetail="霍尔吉森出现击毁 "+battle.Ship+" ("+battle.Attackers+" 攻击者 "+DisplayTime.Clock(battle.Time)+")";
                if(dismissedHorkKey!=hKey){
                    var banner=Get<Border>("HorkBanner");
                    banner.Tag=hKey;
                    Get<TextBlock>("HorkText").Text=hDetail;
                    banner.Visibility=Visibility.Visible;
                }
                if(announcedHork.Add(hKey))board.NotifyHorkkisen(hTitle,hDetail,source:"zKB",primary:battle.Link);
            }else if(grp>=0 || OnCurrentMap(battle))RecordVisibleBattle(battle,now);
            if(grp>0){
                if(!IsFastKbGroup(grp)){
                    if(now>=kbNextSlowSync[grp]){
                        kbUnread[grp]=true;kbPendingUnread[grp]=false;
                        kbNextSlowSync[grp]=now.AddSeconds(OuterRefreshSeconds);
                        UpdateKbTabs();
                    }else kbPendingUnread[grp]=true;
                }
                // Outer region groups: silent unless a burst of PvP KMs arrives within 2 minutes.
                if(!battle.Npc && battle.ShipId!=60244 && battle.ShipId!=92183 && battle.Time>=now.AddMinutes(-2)){
                    var burst=battles.Where(b=>KbGroupOf(b)==grp && !b.Npc && b.ShipId!=60244 && b.ShipId!=92183 && b.Time>=now.AddMinutes(-2) && b.Time<=now.AddMinutes(1)).ToArray();
                    if(burst.Length>=OuterBurstThreshold && (now-kbBurstAt[grp]).TotalSeconds>=60){
                        kbBurstAt[grp]=now;
                        if(!IsFastKbGroup(grp)){kbUnread[grp]=true;kbPendingUnread[grp]=false;UpdateKbTabs();}
                        foreach(int id in burst.Select(b=>b.SystemId).Distinct())if(Map.Stars.ContainsKey(id))NoteAreaWarning(Map.Stars[id],now);
                        var breakdown=String.Join("、",burst.GroupBy(b=>b.SystemId).OrderByDescending(g=>g.Count())
                            .Select(g=>Map.Stars[g.Key].Name+" × "+g.Count()));
                        board.NotifyKillBurst(KbGroupTitles[grp],burst.Length,breakdown:breakdown);
                    }
                }
            }
            if(config.BigLossAlerts && BigLossFilter.Eligible(battle,now))NotifyLoss(battle);
            if(IsFastKbGroup(grp) || InRegion(battle))dirty=true;
        }
        async void NotifyLoss(Battle battle)
        {
            // Structures and newly introduced types may not be in the bundled ship table.
            if(String.IsNullOrWhiteSpace(battle.Ship) && battle.ShipId>0 && feed!=null){
                string name;
                if(!ships.TryGetValue(battle.ShipId,out name)){
                    using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token)){
                        timeout.CancelAfter(3500);
                        try{
                            var result=await Feed.ShipNames(new[]{battle.ShipId},timeout.Token);
                            if(result.TryGetValue(battle.ShipId,out name))ships[battle.ShipId]=name=Ships.Translate(name);
                        }catch(Exception){ /* Still show the KM if the public name service is offline. */ }
                    }
                }
                if(closed || feed==null)return;
                if(!String.IsNullOrEmpty(name))battle.Ship=name;
            }
            if(Map.Stars.ContainsKey(battle.SystemId))NoteAreaWarning(Map.Stars[battle.SystemId],DateTime.UtcNow);
            board.NotifyLoss(battle,DateTime.UtcNow);
        }
        internal string ToggleFavorite(string name,string id="")
        {
            name=Settings.FavoriteName(name);
            if(name=="")return "角色名无效，未修改特别关注";
            bool removed=config.Favorites.Remove(name);
            if(!removed)config.Favorites[name]=Settings.FavoriteId(id);
            RefreshFavorites();board.Save();
            return (removed?"已取消特别关注：":"已特别关注：")+name;
        }
        void RefreshFavorites()
        {
            Get<Button>("EditFavorites").Content="★ 特别关注 ("+config.Favorites.Count+")";
            board.RefreshLookupFavorites();
            Chart.InvalidateVisual();
        }
        void SetStatus(string message)
        {
            state=message;
            Write("LinkState",state);Get<TextBlock>("LinkState").ToolTip=state;
            Get<System.Windows.Shapes.Ellipse>("Led").Fill=UI.Ink(message=="已连接" || message.StartsWith("等待新")?"#5EE5BE":"#FFBE76");
        }
        async void StartFeed()
        {
            if(feed!=null || closed)return;
            var session=feed=new CancellationTokenSource();
            Get<Button>("Pause").Content="暂停";SetStatus("正在连接…");
            try{
                await Task.Run(()=>Feed.Run(hit=>Window.Dispatcher.BeginInvoke(new Action(()=>{if(!closed && !session.IsCancellationRequested)Add(hit);})),
                    msg=>Window.Dispatcher.BeginInvoke(new Action(()=>{if(!closed)SetStatus(msg);})),session.Token));
                SetStatus("已暂停");
            }
            catch(OperationCanceledException){SetStatus("已暂停");}
            catch(IOException){SetStatus("序列文件不可用，检查其他实例");}
            catch(Exception){SetStatus("连接失败，请重试");}
            finally{feed=null;session.Dispose();Get<Button>("Pause").IsEnabled=true;Get<Button>("Pause").Content="连接";}
        }
        async void ResolveShips()
        {
            var now=DateTime.UtcNow;
            if(resolving || feed==null || now<nextResolve)return;
            // Selected tab and Vale core (tab 0) resolve fast (6s); unselected outer tabs resolve slowly (30s).
            var fastIds=battles.Where(b=>IsFastKbGroup(KbGroupOf(b))).SelectMany(b=>new[]{String.IsNullOrEmpty(b.Ship)?b.ShipId:0,b.AllianceId}).Where(id=>id>0 && !ships.ContainsKey(id)).Distinct().Take(80).ToArray();
            long[] ids=fastIds;
            bool slowBatch=false;
            if(ids.Length==0 && now>=nextOuterResolve){
                ids=battles.Where(b=>{int g=KbGroupOf(b);return g>0 && !IsFastKbGroup(g);}).SelectMany(b=>new[]{String.IsNullOrEmpty(b.Ship)?b.ShipId:0,b.AllianceId}).Where(id=>id>0 && !ships.ContainsKey(id)).Distinct().Take(40).ToArray();
                slowBatch=ids.Length>0;
            }
            if(ids.Length==0)return;
            resolving=true;nextResolve=now.AddSeconds(6);
            if(slowBatch)nextOuterResolve=now.AddSeconds(OuterRefreshSeconds);
            try{
                var result=await Feed.ShipNames(ids,lifetime.Token);
                if(result.Count==0){nextResolve=DateTime.UtcNow.AddMinutes(1);return;}
                foreach(long id in ids)ships[id]=result.ContainsKey(id)?Ships.Translate(result[id]):"Type "+id;
                dirty=true;
            }catch{nextResolve=DateTime.UtcNow.AddMinutes(1);}
            finally{resolving=false;}
        }
        bool InKbTab(Battle b){return KbGroupOf(b)==kbTab;}
        bool InRegion(Battle b)
        {
            Star system;
            return region!=null && Map.Stars.TryGetValue(b.SystemId,out system) && system.Region==region;
        }
        bool OnCurrentMap(Battle b)
        {
            Star system;
            if(!Map.Stars.TryGetValue(b.SystemId,out system))return false;
            if(Chart.Projecting)return Chart.InProjection(system);
            return InKbTab(b) || (region!=null && system.Region==region);
        }
        int renderedTab=-1,renderedSeconds;
        bool renderedLocal,renderedPvp;
        static bool SameRows(List<KillRow> old,List<KillRow> next)
        {
            if(old==null || old.Count!=next.Count)return false;
            for(int i=0;i<old.Count;i++){
                var a=old[i];var b=next[i];
                if(a.Kill!=b.Kill || a.Type!=b.Type || a.Alliance!=b.Alliance || a.Details!=b.Details ||
                    a.RegionTag!=b.RegionTag || a.RegionTint!=b.RegionTint || a.Place!=b.Place)return false;
            }
            return true;
        }
        static bool SameLosses(List<Signal> old,List<Signal> next)
        {
            if(old.Count!=next.Count)return false;
            for(int i=0;i<old.Count;i++){
                var a=old[i];var b=next[i];
                if(a.At!=b.At || a.KillKey!=b.KillKey || a.Time!=b.Time || a.Jumps!=b.Jumps || a.ShowOutbound!=b.ShowOutbound || a.Outbound!=b.Outbound || a.Hull!=b.Hull || a.Summary!=b.Summary)return false;
            }
            return true;
        }
        internal void PaintFeed(bool force=false)
        {
            var now=DateTime.UtcNow;
            bool onlyPvp=Get<CheckBox>("Pvp").IsChecked==true;
            // #7: Map kill red dots retained for 2 minutes (shortened from 30 minutes).
            var mapKills=battles.Where(OnCurrentMap).Where(b=>!onlyPvp || !b.Npc)
                .Where(b=>b.ShipId!=60244 && b.ShipId!=92183).ToList();
            var hits=mapKills.Where(b=>b.Time>=now.AddMinutes(-KillDotMinutes) && b.Time<=now.AddMinutes(1))
              .GroupBy(b=>b.SystemId).ToDictionary(g=>g.Key,g=>g.Count());
            var newest=mapKills.Where(b=>hits.ContainsKey(b.SystemId) && b.Time>=now.AddMinutes(-KillDotMinutes)).Take(3).Select(b=>b.SystemId).ToArray();
            var losses=new List<Signal>();
            var lossSystems=new HashSet<int>();
            foreach(var k in mapKills){
                if(k.Time>now || k.Time<=now.AddSeconds(-config.BubbleSeconds) || !lossSystems.Add(k.SystemId))continue;
                Star s;if(!Map.Stars.TryGetValue(k.SystemId,out s))continue;
                string type,alliance;
                if(!ships.TryGetValue(k.ShipId,out type))type=Ships.Translate(k.Ship??"Type "+k.ShipId);
                if(!ships.TryGetValue(k.AllianceId,out alliance))alliance=k.Alliance??(k.AllianceId>0?"…":"—");
                var sig=new Signal{At=s,Time=k.Time,KillKey="kb/"+k.Id,Kind="击毁",Hull=type,Summary=type+" "+alliance,Text=type};
                StampJump(sig);
                losses.Add(sig);
            }
            // The stream may deliver out-of-order kills. Compare in the chart's stable display order.
            if(losses.Count>1)losses=losses.OrderByDescending(b=>b.Time).ToList();
            dirty=false;
            var filtered=battles.Where(InKbTab).Where(b=>!onlyPvp || !b.Npc);
            var list=new List<KillRow>();
            foreach(var k in filtered){
                Star s;if(!Map.Stars.TryGetValue(k.SystemId,out s))continue;
                int dist;if(!jumps.TryGetValue(k.SystemId,out dist))dist=-1;
                string type,alliance;
                if(!ships.TryGetValue(k.ShipId,out type))type=Ships.Translate(k.Ship??"Type "+k.ShipId);
                if(!ships.TryGetValue(k.AllianceId,out alliance))alliance=k.Alliance??(k.AllianceId>0?"…":"—");
                list.Add(new KillRow{Kill=k,RegionTag=ShortRegionTag(s.Region),RegionTint=RegionBadgeTint(s.Region),Place=s.DisplayName,Type=type,Alliance=alliance,
                    Details=s.DualName+" ("+s.Region+") "+alliance+" "+type+"   "+Ships.Description(k.ShipId)+"\n"+DisplayTime.Both(k.Time)+" "+k.Amount+" ISK "+k.Attackers+" 攻击者"+(" "+AlertDistance(s.Name,dist))+(k.Npc?" NPC":"")});
                if(list.Count>=200)break;
            }
            var box=Get<ListBox>("Battles");
            // The user can reveal previously hidden NPC kills or change regions.
            foreach(var hit in list.Select(r=>r.Kill).Concat(mapKills).Where(k=>!journalKills.Contains(k.Id)).Distinct().OrderBy(k=>k.Time))
                RecordVisibleBattle(hit,now);
            bool mapChanged=force || renderedSeconds!=config.BubbleSeconds || hits.Count!=Chart.Hits.Count ||
                hits.Any(p=>!Chart.Hits.ContainsKey(p.Key) || Chart.Hits[p.Key]!=p.Value) || !newest.SequenceEqual(Chart.Newest) || !SameLosses(Chart.Losses,losses);
            bool rowsChanged=force || renderedTab!=kbTab || renderedLocal!=DisplayTime.Local || renderedPvp!=onlyPvp || !SameRows(box.ItemsSource as List<KillRow>,list);
            if(!rowsChanged)incomingKills.Clear();
            if(!mapChanged && !rowsChanged)return;
            if(mapChanged){
                Chart.Hits=hits;Chart.Newest=newest;renderedSeconds=config.BubbleSeconds;
                Chart.SetKills(losses,config.BubbleSeconds);
            }
            ShowRoute(pointer);
            if(!rowsChanged)return;
            if(force || !box.IsMouseOver || list.Count==0){
                box.SelectedIndex=-1;box.ItemsSource=list;
                if(renderedTab==kbTab && renderedPvp==onlyPvp && incomingKills.Count!=0)
                    AnimateRows(box,list.Where(r=>incomingKills.Contains(r.Kill.Id)),true);
                incomingKills.Clear();
                renderedTab=kbTab;renderedLocal=DisplayTime.Local;renderedPvp=onlyPvp;
            }
            Write("Count",list.Count+" 条");
            Write("FeedRegion",KbGroupTitles[kbTab]+(kbTab==0?" 实时":" 实时（另页慢刷）"));
            var empty=Get<TextBlock>("NoKills");
            empty.Visibility=list.Count==0?Visibility.Visible:Visibility.Collapsed;
            empty.Text=KbGroupTitles[kbTab]+" 暂无战报";
        }
    }
}
