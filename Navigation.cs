using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace LocalWatch
{
    sealed class Routes
    {
        static readonly Regex linkSeparator=new Regex(@"\s*(?:<=>|<->|->|»|↔|→|,|，|;|\||\t|\s+-\s+)\s*",RegexOptions.Compiled);
        static readonly Regex spaces=new Regex(@"\s+",RegexOptions.Compiled);
        readonly Universe map;
        public readonly Dictionary<int,int> Distance=new Dictionary<int,int>();
        readonly Dictionary<int,int> parent=new Dictionary<int,int>();
        public readonly Dictionary<int,List<int>> Bridges=new Dictionary<int,List<int>>();
        public static List<Tuple<Star,Star>> Parse(Universe map,string input)
        {
            var result=new List<Tuple<Star,Star>>();
            var seen=new HashSet<long>();
            int line=0;
            foreach(var raw in (input??"").Split('\n')){
                line++;
                var value=raw.Split('#')[0].Trim();
                if(value.Length==0)continue;
                var parts=linkSeparator.Split(value);
                if(parts.Length==1)parts=spaces.Split(value);
                var a=map.Find(parts[0]);var b=parts.Length==2?map.Find(parts[1]):null;
                if(a==null||b==null||a==b||!a.Plotted||!b.Plotted)
                    throw new FormatException("第 "+line+" 行需要两个不同的已知星系");
                if(seen.Add(((long)Math.Min(a.Id,b.Id)<<32)+Math.Max(a.Id,b.Id)))result.Add(Tuple.Create(a,b));
            }
            return result;
        }
        public Routes(Universe u,Star start,List<Tuple<Star,Star>> edges)
        {
            map=u;
            foreach(var pair in edges){
                Link(pair.Item1.Id,pair.Item2.Id);Link(pair.Item2.Id,pair.Item1.Id);
            }
            if(start==null)return;
            var q=new Queue<int>();q.Enqueue(start.Id);Distance[start.Id]=0;
            while(q.Count!=0){
                int id=q.Dequeue();List<int> links;
                foreach(int next in map.Stars[id].Gates)Visit(id,next,q);
                if(Bridges.TryGetValue(id,out links))foreach(int next in links)Visit(id,next,q);
            }
        }
        void Link(int a,int b)
        {
            if(!Bridges.ContainsKey(a))Bridges[a]=new List<int>();
            Bridges[a].Add(b);
        }
        void Visit(int a,int b,Queue<int> q)
        {
            if(Distance.ContainsKey(b)||!map.Stars.ContainsKey(b))return;
            Distance[b]=Distance[a]+1;parent[b]=a;q.Enqueue(b);
        }
        public List<Star> PathTo(Star target)
        {
            var path=new List<Star>();
            if(target==null||!Distance.ContainsKey(target.Id))return path;
            int id=target.Id;
            for(;;){path.Add(map.Stars[id]);if(!parent.TryGetValue(id,out id))break;}
            path.Reverse();return path;
        }
    }

    partial class Tactical
    {
        internal Routes Network;
        Star pointer;
        void SetupNavigation()
        {
            Chart.Pointed=star=>{pointer=star;ShowRoute(star);};
            Chart.Manual=()=>follow=false;
            Chart.UmbrellaIslands=config.UmbrellaIslands;
            Get<Button>("UmbrellaIslands").Click+=delegate{ToggleUmbrellaIslands();};
            Get<CheckBox>("UseBridges").IsChecked=config.UseBridges;
            Get<CheckBox>("UseBridges").Click+=delegate{
                config.UseBridges=Get<CheckBox>("UseBridges").IsChecked==true;
                RebuildRoutes();board.Save();
                if(config.UseBridges && Chart.Links.Count==0)EditBridges();
            };
            Get<Button>("Bridges").Click+=delegate{EditBridges();};
            Get<Button>("TitanRange").Click+=delegate{PickReach(6);};
            Get<Button>("BlopsRange").Click+=delegate{PickReach(8);};
            Get<Button>("CenterUmbrella").Click+=delegate{Chart.ResetProjection();};
            Get<CheckBox>("FocusLabels").Click+=delegate{
                Chart.FocusLabels=Get<CheckBox>("FocusLabels").IsChecked==true;Chart.InvalidateVisual();
            };
            Get<CheckBox>("ShowBubbles").Click+=delegate{
                Chart.ShowBubbles=Get<CheckBox>("ShowBubbles").IsChecked==true;Chart.InvalidateVisual();
            };
            Get<Button>("Projection").Click+=delegate{
                if(Chart.Projecting && Chart.RegionCluster==0){RegionMode(config.Dotlan);return;}
                OpenUmbrella();
            };
            Get<Button>("MapNorth").Click+=delegate{
                if(Chart.Projecting && Chart.RegionCluster==1){RegionMode(config.Dotlan);return;}
                OpenCluster(1);
            };
            Get<Button>("MapWest").Click+=delegate{
                if(Chart.Projecting && Chart.RegionCluster==2){RegionMode(config.Dotlan);return;}
                OpenCluster(2);
            };
            Get<Button>("SetRally").Click+=delegate{
                var s=Chart.Selected??Chart.Home;
                if(s==null||!s.Plotted){Write("Hover","请先在星图选中集结星系");return;}
                config.Rally=s.Name;SetRange(true);
            };
            Get<CheckBox>("Range").Click+=delegate{
                if(Map.Find(config.Rally)==null)config.Rally=(Chart.Selected??Chart.Home??new Star()).Name;
                SetRange(Get<CheckBox>("Range").IsChecked==true);
            };
            Get<Button>("Nearest").Click+=delegate{
                var near=ClosestReport();
                if(near!=null)Select(near,true);
            };
            Get<Button>("CopyRoute").Click+=delegate{
                try{Clipboard.SetText(Get<TextBlock>("RouteLine").Text);Write("Hover","已复制选中星系的路线");}
                catch{Write("Hover","剪贴板不可用");}
            };
            RebuildRoutes();SetRange(config.RangeEnabled,false);MapMode("All");
        }
        void OpenUmbrella()
        {
            var center=Map.Find("4-HWWF");
            if(center==null||!center.Plotted)return;
            Chart.UmbrellaIslands=config.UmbrellaIslands;
            Chart.Topology=config.Dotlan;
            Chart.FitProjection(center);
            MapMode("Projection");Select(center,false);SelectKbTab(0);
        }
        internal void OpenCluster(int clusterIndex)
        {
            Chart.Topology=config.Dotlan;
            Chart.FitCluster(clusterIndex);
            string mode=clusterIndex==1?"MapNorth":"MapWest";
            MapMode(mode);
            SelectKbTab(clusterIndex);
            var target=Chart.Selected!=null && Chart.InProjection(Chart.Selected)?Chart.Selected:
                Map.Stars.Values.FirstOrDefault(Chart.InProjection);
            if(target!=null)Select(target,false);
            Write("Hover",clusterIndex==1?"血脉 特纳 维纳尔联合星图（星门分岛）":"斐德 德克廉 黑渊联合星图（星门分岛）");
        }
        void ToggleUmbrellaIslands()
        {
            config.UmbrellaIslands=Chart.UmbrellaIslands=!Chart.UmbrellaIslands;
            var center=Map.Find("4-HWWF");
            if(Chart.Projecting && Chart.RegionCluster==0 && center!=null){
                Chart.FitProjection(center);
                var target=Chart.Selected!=null && Chart.InProjection(Chart.Selected)?Chart.Selected:center;
                MapMode("Projection");
                Select(target,false);
                Write("Hover",Chart.UmbrellaIslands?"分区图 已排除高安与波赫文星系":"以 4-HWWF 为中心距离分层 悬停查看三维距离");
            }else UpdateUmbrellaButton();
            board.Save();
        }
        void UpdateUmbrellaButton()
        {
            var btn=Get<Button>("UmbrellaIslands");
            bool on=Chart.UmbrellaIslands;
            Get<TextBlock>("UmbrellaLabel").Text=on?"环形分层":Chart.Topology?"星门分岛":"官方 2D";
            btn.Background=UI.Ink(on?Themes.Current.Active:Themes.Current.Raised);
            btn.BorderBrush=UI.Ink(on?Themes.Current.Accent:Themes.Current.Line);
            btn.Foreground=UI.Ink(on?Themes.Current.AccentSoft:Themes.Current.Text);
        }
        void ToggleLayout()
        {
            if(!Chart.Projecting){RegionMode(!Chart.Topology);return;}
            if(!Chart.InClusterView && !Chart.UmbrellaIslands)return;
            config.Dotlan=Chart.Topology=!Chart.Topology;
            if(Chart.InClusterView)Chart.FitCluster(Chart.RegionCluster);
            else Chart.FitProjection(Chart.Rally);
            MapMode(currentMode);board.Save();
        }
        void UpdateTopologyButton()
        {
            var btn=Get<Button>("Dotlan");
            bool available=Chart.Projecting?(Chart.InClusterView || Chart.UmbrellaIslands):Chart.Regional;
            bool on=Chart.Topology;
            btn.Visibility=available?Visibility.Visible:Visibility.Collapsed;
            bool umbrella=Chart.Projecting && !Chart.InClusterView;
            Get<TextBlock>("DotlanLabel").Text=umbrella?(on?"官方 2D":"星门分岛"):on?"2D 布局":"星门拓扑";
            btn.Background=UI.Ink(on?Themes.Current.Active:Themes.Current.Raised);
            btn.BorderBrush=UI.Ink(on?Themes.Current.Accent:Themes.Current.Line);
            btn.Foreground=UI.Ink(on?Themes.Current.AccentSoft:Themes.Current.Text);
            btn.ToolTip=umbrella?"切换星门分岛与官方 2D":on?"当前为规整星门拓扑，点击切换官方 2D":"当前为官方 2D，按区域宽高铺开。点击切换星门拓扑";
        }
        void PickReach(int radius)
        {
            config.RangeLy=radius;
            if(Map.Find(config.Rally)==null)config.Rally=(Chart.Selected??Chart.Home??new Star()).Name;
            SetRange(true);
        }
        void SetRange(bool on,bool persist=true)
        {
            var star=Map.Find(config.Rally);
            config.RangeEnabled=on && star!=null && star.Plotted;
            Chart.SetReach(config.RangeEnabled?star:null,config.RangeLy);
            var check=Get<CheckBox>("Range");check.IsChecked=config.RangeEnabled;
            check.Content=star==null?"显示范围":star.DisplayName+(config.RangeEnabled?" "+Chart.Reach.Count:"");
            string rangeInk=Themes.Current.Light?(config.RangeLy==6?"#0369A1":"#6D28D9"):Chart.RangeColor;
            check.Foreground=UI.Ink(rangeInk);
            check.ToolTip=(star==null?"选中星系后设为集结点":star.DualName+" 周围 "+config.RangeLy+" 光年内共 "+Chart.Reach.Count+" 个可投送星系（已排除三神裔星域）")+"。仅计算三维直线距离，未核验安等与诱导条件。";
            var legend=Get<TextBlock>("RangeLegend");
            legend.Text="◎ "+config.RangeLy+" ly";legend.Foreground=check.Foreground;legend.ToolTip=check.ToolTip;
            foreach(string name in new[]{"TitanRange","BlopsRange"}){
                bool active=(name=="TitanRange"?6:8)==config.RangeLy;
                var button=Get<Button>(name);
                button.Background=UI.Ink(active?rangeInk:Themes.Current.Raised);
                button.Foreground=UI.Ink(active?(Themes.Current.Light?"#FFFFFF":"#09090B"):Themes.Current.Sub);
            }
            if(on && !config.RangeEnabled)Write("Hover","请先选择集结星系");
            ShowRoute(pointer);Chart.InvalidateVisual();if(persist)board.Save();
        }
        void RegionMode(bool topology)
        {
            if(Chart.Selected==null){Write("Hover","请先选择星域");return;}
            follow=false;
            config.Dotlan=topology;board.Save();FitMap(Chart.Selected);
        }
        void FitMap(Star s)
        {
            Chart.Topology=config.Dotlan;
            Chart.FitRegion(s);MapMode(!Chart.Regional?"All":"Fit");
        }
        void MapMode(string key)
        {
            bool umbrella=key=="Projection";
            bool clusterView=key=="MapNorth" || key=="MapWest";
            bool special=umbrella || clusterView;
            var tools=Get<StackPanel>("ProjectionTools");
            bool leaving=!special && tools.Visibility==Visibility.Visible;
            tools.Visibility=special?Visibility.Visible:Visibility.Collapsed;
            Get<StackPanel>("RangeTools").Visibility=special?Visibility.Collapsed:Visibility.Visible;
            if(special){
                Write("ProjectionBadge",umbrella?"4-HWWF":key=="MapNorth"?"血脉 特纳 维纳尔":"斐德 德克廉 黑渊");
                var umbVis=umbrella?Visibility.Visible:Visibility.Collapsed;
                Get<TextBlock>("InnerCount").Visibility=umbVis;
                Get<TextBlock>("OuterCount").Visibility=umbVis;
                Get<TextBlock>("EdgeCount").Visibility=umbVis;
                Get<Button>("UmbrellaIslands").Visibility=umbVis;
                if(umbrella){
                    Write("InnerCount","●  ≤ 6 ly   "+Chart.InnerCount);
                    Write("OuterCount","●  6–8 ly   "+(Chart.Reach.Count-Chart.InnerCount));
                    Write("EdgeCount","外围一跳   "+Chart.EdgeCount+(Chart.TriglavianCount>0?"   ▲ 三神裔 "+Chart.TriglavianCount:""));
                    UpdateUmbrellaButton();
                }
                var legend=Get<TextBlock>("RangeLegend");
                legend.Text=clusterView || Chart.UmbrellaIslands?(Chart.Topology?(umbrella?"星门分岛":"星门拓扑"):"官方 2D"):"分层示意";
                legend.Foreground=UI.Ink(Themes.Current.Sub);legend.ToolTip=tools.ToolTip;
            }
            UpdateTopologyButton();
            if(leaving){
                SetRange(config.RangeEnabled,false);
                Write("SystemCount",Map.Stars.Values.Count(n=>n.Region==region && n.Plotted)+" 个星系");
            }
            string activeKey=key;
            currentMode=activeKey;
            foreach(var k in new[]{"All","Nearby","Fit","Projection","MapNorth","MapWest"}){
                var b=Get<Button>(k);
                b.Background=UI.Ink(k==activeKey?Themes.Current.Active:"Transparent");
                b.Foreground=UI.Ink(k==activeKey?Themes.Current.Text:Themes.Current.Dim);
            }
            if(Chart!=null){pointer=null;ShowRoute(null);}
        }
        string currentMode="All";
        internal void RefreshTheme()
        {
            UpdateKbTabs();
            UpdateUmbrellaButton();
            UpdateTopologyButton();
            foreach(var k in new[]{"All","Nearby","Fit","Projection","MapNorth","MapWest"}){
                var b=Get<Button>(k);
                b.Background=UI.Ink(k==currentMode?Themes.Current.Active:"Transparent");
                b.Foreground=UI.Ink(k==currentMode?Themes.Current.Text:Themes.Current.Dim);
            }
            bool hist=Get<ScrollViewer>("History").Visibility==Visibility.Visible;
            foreach(string key in new[]{"Intelligence","Records"}){
                bool active=hist==(key=="Records");
                Get<Button>(key).Background=UI.Ink(active?Themes.Current.Active:"Transparent");
                Get<Button>(key).Foreground=UI.Ink(active?Themes.Current.Text:Themes.Current.Dim);
            }
            if(!Chart.Projecting)SetRange(config.RangeEnabled,false);
            else Get<TextBlock>("RangeLegend").Foreground=UI.Ink(Themes.Current.Sub);
            Get<ListBox>("ChannelLog").Items.Refresh();
            ShowRoute(pointer);
            PaintFeed(true);
        }
        internal void RebuildRoutes()
        {
            List<Tuple<Star,Star>> links;
            try{links=Routes.Parse(Map,BridgeList());}
            catch(FormatException ex){links=new List<Tuple<Star,Star>>();Write("Hover",ex.Message);}
            Get<Button>("Bridges").ToolTip="跳桥数据源 "+links.Count+" 条";
            Chart.Links=config.UseBridges?links:new List<Tuple<Star,Star>>();
            Network=new Routes(Map,Chart.Home,Chart.Links);jumps=Network.Distance;
            dirty=true;if(Chart.Selected!=null)Describe(Chart.Selected);
            RefreshJumpDisplay();
            ShowRoute(pointer);UpdateNearest();Chart.InvalidateVisual();
        }
        Star ClosestReport()
        {
            return Chart.Risk.Where(jumps.ContainsKey).OrderBy(i=>jumps[i]).ThenBy(i=>i).Select(i=>Map.Stars[i]).FirstOrDefault();
        }
        internal int NearestJumps=-1;
        internal Star NearestStar;
        void UpdateNearest()
        {
            var b=Get<Button>("Nearest");var n=ClosestReport();
            NearestStar=n;
            NearestJumps=n==null?-1:jumps[n.Id];
            b.IsEnabled=n!=null;
            b.Content=n==null?"无可达警报":"警报 "+n.DisplayName+" "+jumps[n.Id]+"跳";
        }
        void ShowRoute(Star hover)
        {
            var target=hover??Chart.Selected;
            if(hover!=null && Chart.IsUnclickable(hover)){
                Chart.Route=new List<Star>();
                var trigText=hover.DualName+"  |  波赫文 三神裔星系（不可诱导跳入 无法点击）"+
                    (Chart.Rally!=null?"  "+Chart.Rally.LightYears(hover).ToString("0.00")+" ly":"");
                var trigLine=Get<TextBlock>("RouteLine");
                trigLine.Text=trigText;trigLine.ToolTip=trigText;
                trigLine.Foreground=UI.Ink(Themes.Current.Light?"#BE123C":"#FF6B81");
                Get<Button>("CopyRoute").IsEnabled=false;
                Chart.InvalidateVisual();
                return;
            }
            var path=Network.PathTo(target);
            Chart.Route=path;
            var parts=new List<string>();
            int alerts=0;
            for(int i=0;i<path.Count;i++){
                var s=path[i];
                if(i!=0)parts.Add(path[i-1].Gates.Contains(s.Id)?" → ":" ⇢跳桥⇢ ");
                bool risk=Chart.Risk.Contains(s.Id);
                if(risk)alerts++;
                parts.Add(s.DisplayName+(risk?" !":"")+(Chart.Hits.ContainsKey(s.Id)?" ×"+Chart.Hits[s.Id]:""));
            }
            string text=target==null?"悬停星系预览最短路线，单击固定":Chart.Home==null?target.DisplayName+"  尚未定位，无法计算路线":path.Count==0?target.DisplayName+"  无已知路线":
                (path.Count-1)+" 跳"+(alerts>0?"  "+alerts+" 处警报":"")+"    "+String.Concat(parts);
            if(target!=null&&Chart.Rally!=null&&target.Plotted)
                text=(target==Chart.Rally?Chart.Rally.DisplayName+" 集结点":
                    Chart.Rally.DisplayName+" → "+target.DisplayName+" "+Chart.Rally.LightYears(target).ToString("0.00")+" ly "+
                    (target.IsTriglavian?"三神裔不可跳入":Chart.Reach.Contains(target.Id)?"范围内":"范围外"))+"  |  "+text;
            var line=Get<TextBlock>("RouteLine");
            line.Text=text;line.ToolTip=text;line.Foreground=UI.Ink(alerts>0?(Themes.Current.Light?"#B45309":"#FFC479"):Themes.Current.Text);
            Get<Button>("CopyRoute").IsEnabled=path.Count>0;
            Chart.InvalidateVisual();
        }
    }

    partial class StarChart
    {
        public bool Topology;
        public bool Regional {get{return cluster!=null;}}
        public Star Rally;
        public HashSet<int> Reach=new HashSet<int>();
        public List<Tuple<Star,Star>> Links=new List<Tuple<Star,Star>>();
        public List<Star> Route=new List<Star>();
        public Action<Star> Pointed;
        public Action Manual;
        void DrawNavigation(DrawingContext d)
        {
            var bridge=PenOf(Projecting?"#DDABFF":"#AD97FD",Projecting?2.2:1.65,DashStyles.Dash);
            var faded=PenOf("#876C9F",1.45,DashStyles.Dash);
            var gate=PenOf("#F6C667",2.7);
            var jump=PenOf(Projecting?"#FFD989":"#D3A6FF",3.4,DashStyles.Dash);
            Func<Star,bool> here=s=>s.Plotted && (cluster==null||layout.ContainsKey(s.Id));
            if(Rally!=null)DrawReach(d);
            var outline=PenOf("#0B1321",5);
            var jumpOutline=Projecting?PenOf("#705193",5.4):outline;
            foreach(var pair in Links)
                if(here(pair.Item1)&&here(pair.Item2)){
                    bool dim=Projecting&&hovered!=null&&pair.Item1!=hovered&&pair.Item2!=hovered;
                    DrawBridge(d,pair.Item1,pair.Item2,dim?faded:bridge,outline);
                }
            for(int i=1;i<Route.Count;i++){
                Star a=Route[i-1],b=Route[i];if(!here(a)||!here(b))continue;
                if(!a.Gates.Contains(b.Id)){DrawBridge(d,a,b,jump,jumpOutline);continue;}
                if(Projecting)d.DrawLine(outline,P(a),P(b));
                d.DrawLine(gate,P(a),P(b));
            }
        }
    }
}
