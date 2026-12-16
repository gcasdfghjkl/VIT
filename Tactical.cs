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
using System.IO;

namespace LocalWatch
{
    class KillRow
    {
        public Battle Kill;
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
        readonly DispatcherTimer timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
        readonly DispatcherTimer logTimer=new DispatcherTimer();
        readonly CancellationTokenSource lifetime=new CancellationTokenSource();
        CancellationTokenSource feed;
        Dictionary<int,int> jumps=new Dictionary<int,int>();
        List<Signal> reports=new List<Signal>(),messages=new List<Signal>();
        string logStatus="";
        bool filter=true,reading,resolving,closed,dirty=true,follow=true;
        int tick;
        string region;
        List<Tuple<string,Star,string>> sources=new List<Tuple<string,Star,string>>();
        string origin="",state="正在连接…",homeLabel="",folder;
        DateTime nextResolve;
        T Get<T>(string name) where T:FrameworkElement{return Window.Get<T>(name);}
        void Write(string name,string text){Get<TextBlock>(name).Text=text;}
        static void Open(string url)
        {
            try{Process.Start(new ProcessStartInfo(url){UseShellExecute=true});}
            catch{MessageBox.Show("无法打开浏览器。");}
        }
        public Tactical(Dashboard parent,Settings options,bool interactive,Universe atlas=null)
        {
            board=parent;config=options;Window=parent.Main;Map=atlas??new Universe();
            Chart=new StarChart(Map);Get<Border>("Plot").Child=Chart;
            Chart.Chosen=s=>Select(s,false);
            Chart.PilotChosen=OpenPilot;
            Chart.Marked.UnionWith(config.MarkedDroppers);
            Chart.ToggleDropper=ToggleDropper;
            verifyWatches=interactive;
            if(interactive)LoadPersonal(PersonalPath);
            SetupNavigation();
            Chart.Hover=t=>Write("Hover",t);
            log=new LogBook(Map);
            folder=String.IsNullOrEmpty(config.LogPath)?LogBook.DefaultPath:config.LogPath;
            Get<Button>("Plus").Click+=delegate{follow=false;Chart.Scale(1.25);};
            Get<Button>("Minus").Click+=delegate{follow=false;Chart.Scale(1/1.25);};
            Get<Button>("All").Click+=delegate{follow=false;Chart.All();MapMode("All");};
            Get<Button>("Locate").Click+=delegate{
                if(Chart.Home!=null){Select(Chart.Home,true,true);}
                else Write("Hover","暂无位置，请设置日志目录或开启星系监控");
            };
            Get<Button>("Nearby").Click+=delegate{if(Chart.Selected!=null){follow=false;Chart.FocusStar(Chart.Selected);MapMode("Nearby");}};
            Get<Button>("Find").Click+=delegate{Search();};
            Get<TextBox>("SystemSearch").KeyDown+=(s,e)=>{if(e.Key==Key.Enter)Search();};
            Get<Button>("Origin").Click+=delegate{
                var anchor=Get<Button>("Origin");
                var menu=new ContextMenu{PlacementTarget=anchor,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,
                    Background=UI.Ink("#14243A"),BorderBrush=UI.Ink("#354D65"),Foreground=UI.Ink("#DDE8F5")};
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
            Get<Button>("Fit").Click+=delegate{RegionMode(false);};
            Get<Button>("Dotlan").Click+=delegate{RegionMode(true);};
            Get<Button>("Region").Click+=delegate{
                var menu=new ContextMenu{PlacementTarget=Get<Button>("Region"),Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,
                    Background=UI.Ink("#14243A"),BorderBrush=UI.Ink("#354D65"),Foreground=UI.Ink("#DDE8F5"),MaxHeight=575};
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
                    Get<Button>(key).Background=UI.Ink(active?"#1B393A":"#101C2B");
                    Get<Button>(key).Foreground=UI.Ink(active?"#6BE8C5":"#95AAC4");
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
                if(row!=null && Map.Stars.TryGetValue(row.Kill.SystemId,out s) && s.Region==region)Select(s,false);
            };
            kb.AddHandler(Button.ClickEvent,new RoutedEventHandler((s,e)=>{
                var button=e.OriginalSource as Button;
                var row=button==null?null:button.DataContext as KillRow;
                if(row!=null && InRegion(row.Kill))Open(row.Kill.Link);
            }));
            Get<ListBox>("ChannelLog").SelectionChanged+=delegate{
                var entry=Get<ListBox>("ChannelLog").SelectedItem as Signal;
                if(entry!=null && entry.At!=null)Select(entry.At,true);
            };
            Get<Button>("Watchlist").Click+=delegate{OpenWatches();};
            Window.Closed+=delegate{closed=true;timer.Stop();logTimer.Stop();lifetime.Cancel();if(feed!=null)feed.Cancel();};
            ChooseHome(new List<Signal>(),false);
            OpenUmbrella();
            ShowLog(new List<Signal>(),"读取中…");PaintFeed();
            UpdateClock();
            if(!interactive)return;
            logTimer.Interval=TimeSpan.FromMilliseconds(config.PollMs);
            logTimer.Tick+=delegate{Reload();};
            timer.Tick+=delegate{
                UpdateClock();
                tick++;if(tick%300==0)SyncBridges();
                if(tick%15==0 && !reading)ChooseHome(log.Positions,false);
                if(reports.Count!=0){UpdateOverlay();if(filter)RefreshMessages();}
                board.CheckChannelAudio();
                Chart.ExpireKills(DateTime.UtcNow);
                if(dirty || tick%12==0)PaintFeed();
                ResolveShips();
            };
            Window.ContentRendered+=OnReady;
        }
        void OnReady(object sender,EventArgs args)
        {
            // A hide/show during screen selection must not restart a paused feed.
            Window.ContentRendered-=OnReady;
            if(Chart.Selected==null)Chart.All();
            timer.Start();logTimer.Start();Reload();StartFeed();SyncBridges();
        }
        void ChooseChannel()
        {
            var prompt=new Window{Title="频道预警规则",Width=560,Height=550,Owner=Window,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                ResizeMode=ResizeMode.NoResize,Resources=Window.Resources,Background=UI.Ink("#101C2B"),Foreground=UI.Ink("#E1EAF8"),FontFamily=Window.FontFamily};
            var panel=new StackPanel{Margin=new Thickness(22,16,22,12)};
            Func<string,string,string,TextBox> field=(caption,value,hint)=>{
                panel.Children.Add(new TextBlock{Text=caption,FontSize=15,FontWeight=FontWeights.SemiBold});
                var input=new TextBox{Text=value,Padding=new Thickness(8,6,8,6),Margin=new Thickness(0,6,0,5),
                    Background=UI.Ink("#081525"),Foreground=UI.Ink("#F1F8FF"),CaretBrush=UI.Ink("#80E5CD"),BorderBrush=UI.Ink("#36546B"),MaxLength=280};
                panel.Children.Add(input);
                panel.Children.Add(new TextBlock{Text=hint,Foreground=UI.Ink("#9BB5CD"),FontSize=12,Margin=new Thickness(0,0,0,15)});
                return input;
            };
            var channels=field("频道名包含",config.EffectiveChannels(),"例如 wc.Vale，Intel，预警。匹配任一片段，留空仅分析本地频道。");
            var words=field("正文关键词（可选）",config.IntelWords??"","逗号分隔，留空自动识别报点。明确的安全报告始终可解除警报。");
            panel.Children.Add(new TextBlock{Text="刷新与过期",FontSize=15,FontWeight=FontWeights.SemiBold});
            var timings=new System.Windows.Controls.Primitives.UniformGrid{Columns=4,Margin=new Thickness(0,9,0,8)};
            panel.Children.Add(timings);
            Func<string,int,TextBox> timing=(title,value)=>{
                var col=new StackPanel{Margin=new Thickness(0,0,8,0)};
                col.Children.Add(new TextBlock{Text=title,FontSize=12});
                var box=new TextBox{Text=value.ToString(),MaxLength=4,Foreground=UI.Ink("#F1F8FF"),Background=UI.Ink("#070F1B"),
                    BorderBrush=UI.Ink("#36546B"),CaretBrush=Brushes.White,Padding=new Thickness(7,6,7,6),Margin=new Thickness(0,5,0,0)};
                col.Children.Add(box);timings.Children.Add(col);return box;
            };
            var poll=timing("日志检查 · 毫秒",config.PollMs);
            var seconds=timing("气泡 · 秒",config.BubbleSeconds);
            var riskTime=timing("普通警报 · 秒",config.RiskSeconds);
            var watchTime=timing("隐投关注 · 秒",config.WatchSeconds);
            panel.Children.Add(new TextBlock{Text="日志 250–3000 毫秒    气泡 10–600 秒    警报 15–900 秒    关注 30–3600 秒",
                FontSize=12,Foreground=UI.Ink("#A1B6C6")});
            panel.Children.Add(new TextBlock{Text="按报点时间过期，clr 立即解除。单独的探针线索仅标记星系。",
                FontSize=12,Margin=new Thickness(0,5,0,15),Foreground=UI.Ink("#F6C980")});
            var motion=new CheckBox{Content="同名角色在相邻星系连续被报告时显示移动轨迹",IsChecked=config.TrackReports};
            panel.Children.Add(motion);
            var row=new DockPanel{Margin=new Thickness(0,20,0,0)};
            var save=new Button{Content="保存并应用",IsDefault=true,Background=UI.Ink("#236553"),Padding=new Thickness(14,0,14,0)};
            DockPanel.SetDock(save,Dock.Right);row.Children.Add(save);
            var cancel=new Button{Content="取消",IsCancel=true,Margin=new Thickness(0,0,10,0)};
            DockPanel.SetDock(cancel,Dock.Right);row.Children.Add(cancel);
            var warning=new TextBlock{Foreground=UI.Ink("#FF9D79")};row.Children.Add(warning);
            panel.Children.Add(row);prompt.Content=panel;
            save.Click+=delegate{
                int length,period,hold,watch;
                if(!int.TryParse(poll.Text,out period)||period<250||period>3000||
                    !int.TryParse(seconds.Text,out length)||length<10||length>600||
                    !int.TryParse(riskTime.Text,out hold)||hold<15||hold>900||
                    !int.TryParse(watchTime.Text,out watch)||watch<30||watch>3600){
                    warning.Text="请检查时间范围";return;
                }
                config.PollMs=period;config.RiskSeconds=hold;config.WatchSeconds=watch;
                logTimer.Interval=TimeSpan.FromMilliseconds(period);
                config.ChannelKeys=channels.Text.Trim();config.IntelWords=words.Text.Trim();
                config.BubbleSeconds=length;config.TrackReports=motion.IsChecked==true;prompt.DialogResult=true;
            };
            if(prompt.ShowDialog()==true){board.Save();filter=true;ResetReports();}
        }
        int settingsRevision;
        void ResetReports()
        {
            settingsRevision++;
            ShowLog(new List<Signal>(),"重新匹配中…");
            Reload();
        }
        async void Reload()
        {
            if(reading || closed)return;
            reading=true;
            int version=settingsRevision;
            var path=folder;var channel=config.EffectiveChannels();var words=config.IntelWords;
            try{
                await Task.Run(()=>log.Update(path,channel,words));
                if(closed || version!=settingsRevision)return;
                if(!Object.ReferenceEquals(reports,log.Intel) || logStatus!=log.Status){
                    ChooseHome(log.Positions,false);ShowLog(log.Events,log.Status,log.Intel);
                }
            }
            catch(Exception e){Write("Logs","日志读取失败");Get<TextBlock>("Logs").ToolTip=e.Message;}
            finally{reading=false;if(version!=settingsRevision && !closed)Reload();}
        }
        internal void ShowLog(List<Signal> entries,string status,List<Signal> alerts=null)
        {
            messages=entries;logStatus=status;
            reports=alerts??entries.Where(e=>e.Kind=="危险" || e.Kind=="安全").ToList();
            UpdateOverlay();RefreshMessages();
        }
        void RefreshMessages()
        {
            Write("Logs",logStatus);
            string channels=config.EffectiveChannels();
            Get<TextBlock>("Logs").ToolTip=logStatus+"\n"+folder+"\n频道  "+(channels==""?"本地":channels);
            Get<Button>("Extra").ToolTip="频道关键词  "+(channels==""?"本地":channels)+"\n气泡停留 "+config.BubbleSeconds+" 秒";
            Get<Button>("Filter").Content=filter?"全部发言":"只看情报";
            var now=DateTime.UtcNow;
            var cleared=reports.Where(c=>c.At!=null && c.Kind=="安全" && c.Time<=now)
                .GroupBy(c=>c.At).ToDictionary(g=>g.Key,g=>g.Max(c=>c.Time));
            var rows=(filter?reports.Where(e=>e.Time<=now && (now-e.Time).TotalSeconds<
                (e.Kind=="安全"?Math.Min(12,config.BubbleSeconds):config.RiskSeconds) &&
                (e.Kind=="安全" || e.At==null || !cleared.ContainsKey(e.At) || cleared[e.At]<=e.Time))
                :messages).Take(150).ToArray();
            if(filter && logStatus.Contains("条报告"))Write("Logs","近期报告  "+rows.Length+" 条");
            var list=Get<ListBox>("ChannelLog");
            if(!list.Items.Cast<Signal>().SequenceEqual(rows))list.ItemsSource=rows;
            var empty=Get<TextBlock>("NoLog");
            empty.Visibility=rows.Length==0?Visibility.Visible:Visibility.Collapsed;
            empty.Text=filter?"等待预警 · 点击「预警规则」选择频道":"等待频道日志 · 请选择 Chatlogs 文件夹";
        }
        void ToggleDropper(string name)
        {
            if(String.IsNullOrWhiteSpace(name))return;
            bool added=Chart.Marked.Add(name);
            if(!added)Chart.Marked.Remove(name);
            config.MarkedDroppers=Chart.Marked.OrderBy(n=>n,StringComparer.OrdinalIgnoreCase).ToList();
            board.Save();UpdateOverlay();Chart.InvalidateVisual();
            Write("Hover",(added?"已标记为投子号 · ":"已取消手动标记 · ")+name);
        }
        void OpenWatches()
        {
            var menu=new ContextMenu{PlacementTarget=Get<Button>("Watchlist"),Background=UI.Ink("#14243A"),Foreground=UI.Ink("#F1D4ED")};
            foreach(var w in Chart.Intel.Watches){
                var item=new MenuItem{Header=w.Detail+"    剩余 "+Math.Max(0,(int)(w.Until-DateTime.UtcNow).TotalSeconds)+" 秒",
                    ToolTip=w.Evidence.Explanation,Padding=new Thickness(8,5,8,5)};
                item.Click+=delegate{Select(w.Latest.At,true);};menu.Items.Add(item);
            }
            if(Chart.Marked.Count>0){
                if(menu.Items.Count>0)menu.Items.Add(new Separator());
                var list=new MenuItem{Header="管理手标投子号 · "+Chart.Marked.Count};
                foreach(string name in config.MarkedDroppers){
                    var remove=new MenuItem{Header="取消标记    "+name};
                    remove.Click+=delegate{if(Chart.Marked.Contains(name))ToggleDropper(name);};
                    list.Items.Add(remove);
                }
                menu.Items.Add(list);
            }
            if(menu.Items.Count>0)menu.IsOpen=true;
        }
        void UpdateOverlay()
        {
            var previous=Chart.Risk;
            Chart.SetIntel(IntelFrame.Build(reports,DateTime.UtcNow,config.BubbleSeconds,config.TrackReports,config.RiskSeconds,config.WatchSeconds,Chart.Marked),config.BubbleSeconds);
            var tracked=Chart.Intel.Watches;
            ApplyChecks(tracked);
            var b=Get<Button>("Watchlist");b.Visibility=tracked.Count==0&&Chart.Marked.Count==0?Visibility.Collapsed:Visibility.Visible;
            b.Content="隐投关注 "+tracked.Count+" · 确认 "+tracked.Count(w=>w.Blops>0)+(Chart.Marked.Count>0?" · 手标 "+Chart.Marked.Count:"")+"  ▴";
            b.ToolTip=String.Join("\n",tracked.Take(8).Select(w=>w.Detail));
            if(verifyWatches && !checking && tracked.Any(w=>NeedsCheck(w.Name)))VerifyNext();
            if(!previous.SetEquals(Chart.Risk)){UpdateNearest();ShowRoute(pointer);}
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
                    (source=="手填"?manual:options).Add(Tuple.Create(area.Label,star,source+" · "+area.Label));
                }
            }
            foreach(var entry in positions.Where(e=>e.At!=null && e.Time<=DateTime.UtcNow.AddMinutes(5)))
            {
                var age=DateTime.UtcNow-entry.Time;
                options.Add(Tuple.Create("log:"+entry.Pilot,entry.At,
                    "上次进入 · "+entry.Pilot+" · "+(age.TotalDays>=1?(int)age.TotalDays+" 天前":Math.Max(0,(int)age.TotalMinutes)+" 分前")));
            }
            options.AddRange(manual);
            int index=options.FindIndex(p=>p.Item1==origin);
            if(index<0)index=0;
            sources=options;
            var opt=options.ElementAtOrDefault(index);
            origin=opt==null?"":opt.Item1;
            var focus=opt==null?null:opt.Item2;
            homeLabel=opt==null?"等待 ESI、读屏或本地日志":opt.Item3;
            Write("MyStar",focus==null?"位置未知":focus.Name+"   ·   "+focus.Sec+"   /   "+focus.Region);
            Write("Source",homeLabel);Get<TextBlock>("Source").ToolTip=homeLabel;
            Get<Button>("Origin").IsEnabled=options.Count>1;
            Get<Button>("Origin").ToolTip=String.Join("\n",options.Select(o=>o.Item3+"   "+o.Item2.Name));
            if(Chart.Home!=focus || cycle){
                Chart.Home=focus;RebuildRoutes();
                if(follow && focus!=null)Select(focus,true,true);
                dirty=true;Chart.InvalidateVisual();
            }
            if(Chart.Selected==null)Write("Selected","新伊甸   /   星门网络");else Describe(Chart.Selected);
        }
        internal void Track(RegionView area)
        {
            if(Map.Find(area.Locator.Value(area.Zone.Location))==null)return;
            origin=area.Label;follow=true;ChooseHome(log.Positions,true);
        }
        void Search()
        {
            string name=Get<TextBox>("SystemSearch").Text.Trim();if(name=="")return;
            Star found=Map.Find(name)??Map.Stars.Values.FirstOrDefault(s=>s.Name.StartsWith(name,StringComparison.OrdinalIgnoreCase));
            if(found!=null)Select(found,true);else Write("Hover","没有匹配的星系");
        }
        void Describe(Star s)
        {
            string jump=Chart.Home==null?"未定位":jumps.ContainsKey(s.Id)?jumps[s.Id]+" 跳":"无已知路线";
            Write("Selected",s.Name+"  "+s.Sec+"  ·  "+(s==Chart.Home?"当前位置":jump));
        }
        internal void Select(Star s,bool focus,bool auto=false,bool forceRegion=false)
        {
            follow=auto;Chart.Selected=s;
            bool changed=region!=s.Region;
            region=s.Region;
            Get<Button>("Region").Content=region+"     ▾";
            bool stays=!auto && !forceRegion && Chart.InProjection(s);
            if(stays && focus)Chart.ResetProjection();
            if(!stays && (focus || (changed && Chart.Regional) || Chart.Projecting))FitMap(s);
            Write("SystemCount",Chart.Projecting?"跨星域 · "+(1+Chart.Reach.Count+Chart.EdgeCount)+" 星系":Map.Stars.Values.Count(n=>n.Region==region && n.Plotted)+" 个星系");
            ShowRoute(null);
            Describe(s);
            if(!s.Plotted)Write("Hover","此星系没有公开二维坐标");
            else Write("Hover",Chart.Projecting?"以 4-HWWF 为中心分层 · 悬停查看三维距离":config.Dotlan && Chart.Regional && !Chart.Dotlan?"此星域缺少 DOTLAN 数据，已使用 2D":"滚轮缩放    拖动平移    点击星系查看");
            Chart.InvalidateVisual();if(changed)PaintFeed(true);
        }
        internal void Add(Battle battle)
        {
            if(!seen.Add(battle.Id))return;
            battle.Ship=battle.ShipId==60244?"CONCORD Rogue Analysis Beacon":battle.ShipId==92183?"CONCORD-Carrier Rogue Analysis Beacon":Ships.Name(battle.ShipId)??battle.Ship;
            battles.Insert(0,battle);
            if(battles.Count>1200)battles.RemoveAt(battles.Count-1);
            if(seen.Count>18000){seen.Clear();foreach(var k in battles)seen.Add(k.Id);}
            dirty=true;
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
                await Task.Run(()=>Feed.Run(hit=>Window.Dispatcher.BeginInvoke(new Action(()=>{if(!closed)Add(hit);})),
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
            if(resolving || feed==null || DateTime.UtcNow<nextResolve)return;
            var ids=battles.Where(InRegion).SelectMany(b=>new[]{String.IsNullOrEmpty(b.Ship)?b.ShipId:0,b.AllianceId}).Where(id=>id>0 && !ships.ContainsKey(id)).Distinct().Take(80).ToArray();
            if(ids.Length==0)return;
            resolving=true;nextResolve=DateTime.UtcNow.AddSeconds(6);
            try{
                var result=await Feed.ShipNames(ids,lifetime.Token);
                if(result.Count==0){nextResolve=DateTime.UtcNow.AddMinutes(1);return;}
                foreach(long id in ids)ships[id]=result.ContainsKey(id)?result[id]:"Type "+id;
                dirty=true;
            }catch{nextResolve=DateTime.UtcNow.AddMinutes(1);}
            finally{resolving=false;}
        }
        bool InRegion(Battle b)
        {
            Star system;
            return region!=null && Map.Stars.TryGetValue(b.SystemId,out system) && system.Region==region;
        }
        internal void PaintFeed(bool force=false)
        {
            dirty=false;
            bool onlyPvp=Get<CheckBox>("Pvp").IsChecked==true;
            var filtered=battles.Where(InRegion).Where(b=>!onlyPvp || !b.Npc).ToList();
            var mapped=filtered.Where(b=>b.ShipId!=60244 && b.ShipId!=92183).ToList();
            Chart.Hits=mapped.Where(b=>b.Time>=DateTime.UtcNow.AddMinutes(-30) && b.Time<=DateTime.UtcNow.AddMinutes(1))
              .GroupBy(b=>b.SystemId).ToDictionary(g=>g.Key,g=>g.Count());
            ShowRoute(pointer);
            Chart.Newest=mapped.Where(b=>Chart.Hits.ContainsKey(b.SystemId) && b.Time>=DateTime.UtcNow.AddMinutes(-30)).Take(3).Select(b=>b.SystemId).ToArray();
            var list=new List<KillRow>();
            var losses=new List<Signal>();var now=DateTime.UtcNow;
            foreach(var k in filtered){
                Star s;Map.Stars.TryGetValue(k.SystemId,out s);
                int dist;if(!jumps.TryGetValue(k.SystemId,out dist))dist=-1;
                string type,alliance;
                if(!ships.TryGetValue(k.ShipId,out type))type=k.Ship??"Type "+k.ShipId;
                if(!ships.TryGetValue(k.AllianceId,out alliance))alliance=k.Alliance??(k.AllianceId>0?"…":"—");
                if(k.ShipId!=60244 && k.ShipId!=92183 && k.Time<=now && k.Time>now.AddSeconds(-config.BubbleSeconds) && !losses.Any(x=>x.At==s))
                    losses.Add(new Signal{At=s,Time=k.Time,KillKey="kb/"+k.Id,Kind="击毁",Hull=type,Summary=type+" · "+alliance,Text=type});
                list.Add(new KillRow{Kill=k,Place=s.Name,Type=type,Alliance=alliance,
                    Details=s.Name+" · "+alliance+" · "+type+"   "+Ships.Description(k.ShipId)+"\n"+DisplayTime.Both(k.Time)+" · "+k.Amount+" ISK · "+k.Attackers+" 攻击者"+(dist<0?"":" · "+dist+" 跳")+(k.Npc?" · NPC":"")});
                if(list.Count>=200)break;
            }
            Chart.SetKills(losses,config.BubbleSeconds);
            var box=Get<ListBox>("Battles");
            if(force || !box.IsMouseOver || list.Count==0){box.SelectedIndex=-1;box.ItemsSource=list;}
            Write("Count",list.Count+" 条");
            Write("FeedRegion",region==null?"未选择星域":"仅限  "+region);
            var empty=Get<TextBlock>("NoKills");
            empty.Visibility=list.Count==0?Visibility.Visible:Visibility.Collapsed;
            empty.Text=region==null?"请先选择星域":"此星域暂无战报";
        }
    }
}
