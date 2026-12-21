using System;
using System.Globalization;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace LocalWatch
{
    partial class StarChart:FrameworkElement
    {
        readonly Universe map;
        double x=-3,y=3,zoom=3.2;
        Point? down;
        double sx,sy;
        bool moved;
        public Star Home,Selected;
        public int[] Newest=new int[0];
        public Dictionary<int,int> Hits=new Dictionary<int,int>();
        public HashSet<int> Risk=new HashSet<int>();
        internal Dictionary<int,int> Local=new Dictionary<int,int>();
        internal void SetLocal(Dictionary<int,int> counts)
        {
            if(counts.Count==Local.Count && counts.All(p=>Local.ContainsKey(p.Key)&&Local[p.Key]==p.Value))return;
            Local=counts;InvalidateVisual();
        }
        Rect LocalBadge(Point p,double textWidth)
        {
            double width=Math.Max(20,textWidth+10);
            return new Rect(p.X+12+width>ActualWidth?p.X-width-11:p.X+11,p.Y<23?p.Y:p.Y-22,width,19);
        }
        void LocalCount(DrawingContext d,Star star,Point p)
        {
            int n;if(!Local.TryGetValue(star.Id,out n))return;
            var t=ChartText(n.ToString(),12,"#FFFAFA");
            var box=LocalBadge(p,t.Width);
            d.DrawRoundedRectangle(Ink(n>=10?"#890D27":"#B53D5A"),PenOf(n>=10?"#FF556D":"#FF97A7",n>=10?2:1),box,5,5);
            d.DrawText(t,new Point(box.X+(box.Width-t.Width)/2,box.Y+(19-t.Height)/2-1));
        }
        public Action<Star> Chosen;
        public Action<string> Hover;
        internal Action<string> ReviewRequested;
        Typeface font=Themes.ActiveMapTypeface;
        double renderDpi=1;
        Pen line=PenOf(Themes.Current.GateLine,0.85),dim=PenOf(Themes.Current.StarDim,0.55),near=PenOf(Themes.Current.MapRing,1.35);
        static DashStyle Dashes(double on,double off)
        {
            var dash=new DashStyle(new[]{on,off},0);dash.Freeze();return dash;
        }
        static readonly DashStyle islandDash=Dashes(2.5,3),trigDash=Dashes(3.5,2.5),axisDash=Dashes(4,5),
            edgeDash=Dashes(2,5),essDash=Dashes(3,2);
        struct Stroke : IEquatable<Stroke>
        {
            public Brush Color;
            public double Width;
            public DashStyle Dash;
            public bool Round;
            public bool Equals(Stroke other){return Color==other.Color && Width==other.Width && Dash==other.Dash && Round==other.Round;}
            public override bool Equals(object other){return other is Stroke && Equals((Stroke)other);}
            public override int GetHashCode(){return Color.GetHashCode()^Width.GetHashCode()^(Dash==null?0:Dash.GetHashCode())^(Round?1:0);}
        }
        [ThreadStatic] static Dictionary<Stroke,Pen> strokes;
        internal static Pen PenOf(string hex,double width,DashStyle dash=null,bool round=false)
        {
            return PenOf(UI.Ink(hex),width,dash,round);
        }
        static Pen PenOf(Brush brush,double width,DashStyle dash=null,bool round=false)
        {
            if(strokes==null)strokes=new Dictionary<Stroke,Pen>();
            var key=new Stroke{Color=brush,Width=width,Dash=dash,Round=round};
            Pen pen;
            if(strokes.TryGetValue(key,out pen))return pen;
            pen=new Pen(brush,width);
            if(dash!=null)pen.DashStyle=dash;
            if(round)pen.StartLineCap=pen.EndLineCap=PenLineCap.Round;
            pen.Freeze();
            if(strokes.Count>=1024)strokes.Clear(); // Zoom and fading warnings vary continuously.
            strokes.Add(key,pen);return pen;
        }
        readonly Star[] nodes;
        DrawingGroup sky=new DrawingGroup();
        static string PointSky(ThemePalette p){return p.ChartSky;}
        internal void ApplyTheme(ThemePalette p)
        {
            p=p??Themes.Find(Themes.DefaultId);
            // Pens and glows capture frozen brushes, so rebuild them with the live palette.
            if(strokes!=null)strokes.Clear();
            line=PenOf(p.GateLine,0.85);dim=PenOf(p.StarDim,0.55);near=PenOf(p.MapRing,1.35);
            flare=Glow(WithAlpha(p.Danger,0xA8));beacon=Glow(WithAlpha(p.Success,0x8E));
            overviewImage=null;
            font=Themes.ActiveMapTypeface;
            uiFont=Themes.ActiveUiTypeface;
            textCache.Clear();noteCache.Clear();
            var next=new DrawingGroup();
            using(var d=next.Open()){
                d.DrawRectangle(Ink(PointSky(p)),null,new Rect(0,0,1100,650));
                var rng=new Random(14);
                for(int i=0;i<380;i++){
                    double r=rng.NextDouble()*0.72;
                    d.DrawEllipse(Ink(i%3==0?p.StarDust:p.StarDim),null,new Point(rng.Next(1100),rng.Next(650)),r,r);
                }
            }
            next.Freeze();
            sky=next;
            InvalidateVisual();
        }
        static Brush Glow(string hex)
        {
            var color=(Color)ColorConverter.ConvertFromString(hex);
            var brush=new RadialGradientBrush(color,Color.FromArgb(0,color.R,color.G,color.B));brush.Freeze();return brush;
        }
        Brush flare=Glow(WithAlpha(Themes.Current.Danger,0xA8)),beacon=Glow(WithAlpha(Themes.Current.Success,0x8E));
        static string WithAlpha(string hex,int alpha)
        {
            if(String.IsNullOrEmpty(hex))return "#FF7DD3FC";
            string value=hex.TrimStart('#');
            if(value.Length==8)value=value.Substring(2);
            if(value.Length!=6)return "#FF7DD3FC";
            return "#"+((byte)alpha).ToString("X2",CultureInfo.InvariantCulture)+value;
        }
        static Brush Ink(string hex){return UI.Ink(hex);}
        internal bool IsUnclickable(Star s){return s!=null && Projecting && RegionCluster==0 && s.IsTriglavian;}
        static readonly Geometry trigMark=MakeTrigMark();
        static Geometry MakeTrigMark()
        {
            var mark=Geometry.Parse("M0,-7 L4,-.2 1,-1.9 0,-3.6 -2.1,0 -4.2,0 Z M6.1,3.5 L-1.8,3.5 .9,1.8 3,1.8 1,-1.7 2,-3.5 Z M-6.1,3.5 L-2.2,-3.3 -2.2,0 -3,1.8 1,1.8 -1.9,3.5 Z M0,-1.6 L1.3,.8 -1.3,.8 Z");
            mark.Freeze();return mark;
        }
        void DrawTriglavian(DrawingContext d,Point p,double size,bool isHovered,bool light)
        {
            d.DrawEllipse(Ink(isHovered?"#88E11D48":"#44EF233C"),null,p,size*1.43,size*1.43);
            d.PushTransform(new MatrixTransform(size/5,0,0,size/5,p.X,p.Y+size*.17));
            d.DrawGeometry(Ink(light?"#AE1037":isHovered?"#FFBAC5":"#FF516F"),null,trigMark);
            d.Pop();
        }
        readonly System.Windows.Controls.ToolTip historyTip=new System.Windows.Controls.ToolTip{
            Placement=System.Windows.Controls.Primitives.PlacementMode.Mouse,IsHitTestVisible=false};
        readonly System.Windows.Controls.TextBlock historyText=new System.Windows.Controls.TextBlock{MaxWidth=420,TextWrapping=TextWrapping.Wrap};
        void ShowHistoryTip(string text)
        {
            historyText.Text=text;historyTip.Content=historyText;historyTip.PlacementTarget=this;historyTip.IsOpen=true;
        }
        void ShowPilotTip(Point point,string name,string action)
        {
            ClearHover();Cursor=Cursors.Hand;overPilot=name;
            if(Hover!=null)Hover(name+"  ·  "+action);
            ShowHistoryTip(PilotDetailAt(point,name)+"\n"+action);
        }
        string HelpAt(Point at){return ReviewAt(at)??HistoryAt(at);}
        void HideHistoryTip(){if(historyTip.IsOpen){historyTip.IsOpen=false;Cursor=Cursors.Hand;}}
        public StarChart(Universe u)
        {
            map=u;nodes=u.Stars.Values.Where(a=>a.Plotted).ToArray();ClipToBounds=true;Cursor=Cursors.Hand;
            RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
            PrepareWorld();
            MouseWheel+=(s,e)=>{Manual();Scale(Math.Pow(1.22,e.Delta/120.0),e.GetPosition(this));e.Handled=true;};
            MouseLeave+=delegate{ClearHover();if(overPilot!=null){overPilot=null;RefreshHover();}};
            MouseLeave+=delegate{HideHistoryTip();};
            Unloaded+=delegate{HideHistoryTip();StopZoom();};
            MouseRightButtonUp+=(s,e)=>{
                var at=e.GetPosition(this);
                if(TagMenuAt(at)!=null){e.Handled=true;return;}
                var pilot=PilotAt(at);
                if(pilot!=null && ToggleFavorite!=null && !down.HasValue && HelpAt(at)==null){ToggleFavorite(pilot);e.Handled=true;}
                else if(CancelAt(at))e.Handled=true;
            };
            MouseLeftButtonDown+=(s,e)=>{
                HideHistoryTip();StopZoom();down=e.GetPosition(this);pressedClose=CloseAt(down.Value);pressPilot=PilotAt(down.Value);
                pressTag=TagAt(down.Value);pressTagMenu=TagMenuAt(down.Value);
                if(pressTagMenu!=null)e.Handled=true;
                sx=x;sy=y;moved=false;CaptureMouse();
            };
            MouseMove+=(s,e)=>{
                var point=e.GetPosition(this);
                var help=HelpAt(point);
                if(!down.HasValue && help!=null){
                    ClearHover();Cursor=ReviewRequestAt(point)!=null?Cursors.Hand:Cursors.Help;
                    ShowHistoryTip(help);return;
                }
                if(down.HasValue){
                    Vector delta=point-down.Value;
                    if(pressTagMenu!=null){if(delta.Length>3)moved=true;return;}
                    if(!moved && delta.Length>3){moved=true;Manual();ClearHover();}
                    if(moved){x=sx-delta.X/zoom;y=sy-delta.Y/zoom;InvalidateVisual();}
                }else{
                    if(CloseAt(point)!=null){HideHistoryTip();ClearHover();overPilot="";Hover("关闭这条气泡，保留地图标记和声音预警");return;}
                    var menuPilot=TagMenuAt(point);
                    if(menuPilot!=null){
                        ShowPilotTip(point,menuPilot,"更多身份（可多选）："+String.Join("、",MenuTags.Select(TagName)));
                        return;
                    }
                    var tag=TagAt(point);
                    if(tag!=null){
                        bool same=(GetTag(tag.Item1)&tag.Item2)!=0;
                        bool auto=tag.Item2==PilotTag.Dropper && AutoDropper(tag.Item1);
                        ShowPilotTip(point,tag.Item1,auto?"金色角标 · 单击撤销自动投子标记":(same?"移除":"添加")+"「"+TagName(tag.Item2)+"」  ·  身份可多选");return;
                    }
                    string link=PilotAt(point);
                    if(link!=null){ShowPilotTip(point,link,"左键打开 zKillboard  ·  右键"+(IsFavorite(link)?"取消":"添加")+"特别关注");return;}
                    HideHistoryTip();
                    if(overPilot!=null){overPilot=null;RefreshHover();}
                    var found=Closest(point);
                    Cursor=IsUnclickable(found)?Cursors.No:Cursors.Hand;
                    if(found==hovered)return;
                    hovered=found;Pointed(found);InvalidateVisual();
                    RefreshHover();
                }
            };
            MouseLeftButtonUp+=(s,e)=>{
                var pressedMenu=pressTagMenu;
                var start=down;
                bool click=down.HasValue && !moved;down=null;ReleaseMouseCapture();
                var menuPilot=TagMenuAt(e.GetPosition(this));
                if(pressedMenu!=null || menuPilot!=null){
                    e.Handled=true;
                    if(click && menuPilot!=null && menuPilot==pressedMenu)CreatePilotTagMenu(menuPilot).IsOpen=true;
                    return;
                }
                if(click){
                    var at=e.GetPosition(this);var link=PilotAt(at);
                    string reviewStart=start.HasValue?ReviewRequestAt(start.Value):null;
                    string reviewEnd=ReviewRequestAt(at);
                    if(reviewStart!=null && reviewEnd!=null && String.Equals(reviewStart,reviewEnd,StringComparison.OrdinalIgnoreCase) && ReviewRequested!=null){
                        ReviewRequested(reviewEnd);e.Handled=true;return;
                    }
                    if(start.HasValue && HelpAt(start.Value)!=null || HelpAt(at)!=null)return;
                    var close=CloseAt(at);
                    if(pressedClose!=null||close!=null){if(close!=null&&close==pressedClose)DismissBubble(close);return;}
                    var tag=TagAt(at);
                    if(pressTag!=null || tag!=null){
                        if(tag!=null && pressTag!=null && tag.Item1==pressTag.Item1 && tag.Item2==pressTag.Item2){
                            if(SetPilotTag!=null)SetPilotTag(tag.Item1,tag.Item2);
                            else if(tag.Item2==PilotTag.Dropper && ToggleDropper!=null)ToggleDropper(tag.Item1);
                        }
                        return;
                    }
                    if(pressPilot!=null || link!=null){if(link!=null && link==pressPilot)PilotChosen(link);return;}
                    var found=Closest(at);if(found!=null && !IsUnclickable(found))Chosen(found);
                }
            };
            LostMouseCapture+=delegate{down=null;pressTagMenu=null;};
            ApplyTheme(Themes.Current);
        }
        internal bool CancelAt(Point at)
        {
            if(Selected==null || down.HasValue || HelpAt(at)!=null || CloseAt(at)!=null || PilotAt(at)!=null || TagAt(at)!=null || TagMenuAt(at)!=null || Closest(at)==null)return false;
            ClearHover();Chosen(null);return true;
        }
        void RefreshHover()
        {
            if(Hover==null)return;
            var found=hovered;
            if(IsUnclickable(found)){
                string dist=Rally!=null?"  "+Rally.LightYears(found).ToString("0.00")+" ly":"";
                Hover(found.DualName+" / 波赫文 三神裔星系（不可诱导跳入，无法点击） / "+found.Sec+dist);
                return;
            }
            string summary=found==null?"":HoverIntel(found);
            string text=summary!=""?summary:found==null?"滚轮缩放    拖动平移    点击星系查看":found.DualName+" / "+(found.FactionId==0?found.Region+" 00":found.Faction)+" / "+found.Sec;
            Hover(nearby && cluster==null && found!=null?text+" / 星座 "+found.Constellation:text);
        }
        Star[] cluster;
        readonly Dictionary<int,Point> layout=new Dictionary<int,Point>();
        double lastWidth,lastHeight;
        public void FitRegion(Star s)
        {
            StopZoom();ClearHover();Projecting=false;RegionCluster=0;
            cluster=nodes.Where(n=>n.Region==s.Region).ToArray();
            if(cluster.Length==0){All();return;}
            if(Topology && cluster.Any(a=>!a.HasTopology))Topology=false;
            x=y=0;zoom=1;lastWidth=-1;InvalidateVisual();
        }
        void ArrangeRegion()
        {
            if(ActualWidth==lastWidth && ActualHeight==lastHeight)return;
            lastWidth=ActualWidth;lastHeight=ActualHeight;
            if(Projecting){
                bends.Clear();layout.Clear();
                foreach(var entry in ActiveSlots)
                    layout[entry.Key]=new Point(entry.Value.X*HalfW,entry.Value.Y*HalfH-5);
                return;
            }
            double w=Math.Max(1,ActualWidth-108),h=Math.Max(1,ActualHeight-89);
            if(Topology){
                layout.Clear();
                foreach(var a in cluster)layout[a.Id]=new Point(a.TopologyX*w/2,a.TopologyY*h/2-5);
                return;
            }
            layout.Clear();
            PlaceOfficial(cluster,new Rect(-w/2,-h/2-5,w,h),layout);
        }
        // A single affine transform per panel: move labels, never the CCP points.
        static void PlaceOfficial(Star[] stars,Rect box,Dictionary<int,Point> target)
        {
            if(stars.Length==0)return;
            double left=stars.Min(s=>s.X),top=stars.Min(s=>s.Y);
            double dx=stars.Max(s=>s.X)-left,dy=stars.Max(s=>s.Y)-top;
            foreach(var s in stars)target.Add(s.Id,new Point(
                box.Left+box.Width*(dx==0?.5:(s.X-left)/dx),
                box.Top+box.Height*(dy==0?.5:(s.Y-top)/dy)));
        }
        Point P(Star s){
            Point pos;
            if(cluster!=null && layout.TryGetValue(s.Id,out pos))
                return new Point((pos.X-x)*zoom+ActualWidth/2,(pos.Y-y)*zoom+ActualHeight/2);
            return new Point((s.X-x)*zoom+ActualWidth/2,(s.Y-y)*zoom+ActualHeight/2);}
        internal Star Closest(Point at)
        {
            if(InClusterView)return AtlasCardAt(at);
            Star result=null;double best=13*13;
            foreach(var n in cluster??InBox(x+(at.X-ActualWidth/2)/zoom,y+(at.Y-ActualHeight/2)/zoom,13/zoom,13/zoom)){double d=(P(n)-at).LengthSquared;if(d<best){result=n;best=d;}}
            return result;
        }
        bool nearby;
        public void All()
        {
            nearby=false;CacheOverview();StopZoom();ClearHover();Projecting=false;RegionCluster=0;cluster=null;
            x=worldBounds.Left+worldBounds.Width/2;y=worldBounds.Top+worldBounds.Height/2;
            zoom=Math.Max(2,Math.Min(ActualWidth/worldBounds.Width,ActualHeight/worldBounds.Height));
            InvalidateVisual();
        }
        public void FocusStar(Star s)
        {
            StopZoom();ClearHover();Selected=s;
            if(s!=null && s.Plotted){
                Projecting=false;RegionCluster=0;cluster=null;x=s.X;y=s.Y;
                var spans=s.Gates.Where(id=>map.Stars.ContainsKey(id) && map.Stars[id].Plotted)
                  .Select(id=>Math.Max(Math.Abs(map.Stars[id].X-x)*.68,Math.Abs(map.Stars[id].Y-y))).OrderBy(v=>v).ToList();
                nearby=true;
                zoom=.87*(spans.Count==0?56:Math.Max(22,Math.Min(260,152/Math.Max(0.25,spans[spans.Count/2]))));
            }
            InvalidateVisual();
        }
        bool Inside(Point p,double padding=0){return p.X>=-padding && p.X<ActualWidth+padding && p.Y>=-padding && p.Y<ActualHeight+padding;}
        void Label(DrawingContext d,string str,Point p,string color,List<Rect> taken,double size)
        {
            var t=ChartText(str,size,color);
            var box=new Rect(p.X+10,p.Y-11,t.Width+10,21);
            if(!Inside(box.TopLeft)||!Inside(box.BottomRight))box.X=p.X-box.Width-10;
            if(!Inside(box.TopLeft)||!Inside(box.BottomRight)||taken.Any(q=>q.IntersectsWith(box)))return;
            taken.Add(box);
            d.DrawRoundedRectangle(Ink("#DA0A1523"),null,box,4,4);d.DrawText(t,new Point(box.Left+5,box.Top+1.5));
        }
        void DrawRegion(DrawingContext d)
        {
            ArrangeRegion();
            if(Projecting)DrawBands(d);
            DrawHorkBackdrop(d);
            bool light=Themes.Current.Light;
            var path=PenOf(Themes.Current.GateLine,1.1);
            var adjacent=PenOf(Themes.Current.AccentSoft,1.85);
            var rim=PenOf(Themes.Current.Line,1.1);
            if(Projecting)ProjectionGates(d);
            else foreach(var a in cluster)foreach(int id in a.Gates){
                if(a.Id>=id || !layout.ContainsKey(id))continue;
                var b=map.Stars[id];
                d.DrawLine(a==Selected||b==Selected||a==hovered||b==hovered?adjacent:path,P(a),P(b));
            }
            DrawNavigation(d);
            if(InClusterView){PrepareAtlasCards();DrawAtlasCards(d,light);return;}
            foreach(var a in cluster){
                var p=P(a);
                if(!Inside(p,32))continue;
                int count;Hits.TryGetValue(a.Id,out count);
                bool home=a==Home,active=a==Selected,danger=Risk.Contains(a.Id),hot=count>0,recent=hot&&Newest.Contains(a.Id);
                if(hot || home)d.DrawEllipse(home?beacon:flare,null,p,recent?32:24,recent?32:24);
                if(hot)d.DrawEllipse(null,PenOf(Themes.Current.Danger,recent?2.6:1.65),p,11,11);
                if(!danger && Intel.Missing.Contains(a.Id))DrawMissing(d,p);
                if(danger && (home || hot))Warning(d,a,p);
                if(home||active)d.DrawEllipse(null,PenOf(home?Themes.Current.Success:Themes.Current.Focus,2.2),p,home?12:14,home?12:14);
                bool within=Reach.Contains(a.Id),origin=a==Rally,ringMode=Projecting && RegionCluster==0;
                if(a.IsTriglavian && (Projecting || !home)){
                    DrawTriglavian(d,p,hovered==a?7.2:ringMode?5.8:5.0,hovered==a,light);
                }else if(ringMode && a.IsHighSec && !home && !hot && !origin){
                    d.DrawEllipse(Ink(Themes.Current.ChartSky),PenOf(Themes.Current.StarDim,1.3),p,3.5,3.5);
                }else if(ringMode && a.IsLowSec && !home && !hot && !origin){
                    string shade=within?ReachColor(a):Themes.Current.MapNode;
                    d.DrawEllipse(Ink(PointSky(Themes.Current)),PenOf(shade,1.35),p,5,5);
                    d.DrawEllipse(Ink(shade),null,p,2.6,2.6);
                }else{
                string node=ringMode?(origin?Themes.Current.Text:within?ReachColor(a):Themes.Current.MapNode):
                    (a==Home?Themes.Current.Success:a==Rally?Themes.Current.Gold:a.Tint);
                    double dotSize=home?6.4:ringMode&&!origin&&!hot?(within?4.6:3.5):4.6;
                    if(Projecting&&!home&&!danger&&!hot)d.DrawEllipse(Ink(Themes.Current.ChartSky),null,p,dotSize+1.45,dotSize+1.45);
                    d.DrawEllipse(Ink(home?Themes.Current.Success:recent?Themes.Current.Danger:hot?Themes.Current.OverlayDanger:node),
                        home||recent||Projecting?null:rim,p,dotSize,dotSize);
                }
                if(danger && !home && !hot)Warning(d,a,p);
            }
            if(Projecting)DrawProjectionNames(d);else DrawRegionalNames(d,light);
            foreach(var a in cluster)if(Local.ContainsKey(a.Id))LocalCount(d,a,P(a));
        }
        int RegionalPriority(Star a)
        {
            if(a==hovered)return 4;
            if(a==Selected || a==Home)return 3;
            int count;
            if(Risk.Contains(a.Id) || (Hits.TryGetValue(a.Id,out count) && count>0))return 2;
            return a==Rally || Local.ContainsKey(a.Id)?1:0;
        }
        List<Rect> NameObstacles()
        {
            var taken=new List<Rect>(cluster.Length*2);
            foreach(var a in cluster){
                var p=P(a);int local;
                if(!Inside(p,32))continue;
                double r=a==Selected || a==Home || a==Rally?14:Risk.Contains(a.Id)||Hits.ContainsKey(a.Id)?11:6;
                taken.Add(new Rect(p.X-r,p.Y-r,r*2,r*2));
                if(Local.TryGetValue(a.Id,out local))taken.Add(LocalBadge(p,ChartText(local.ToString(),12,"#FFFAFA").Width));
            }
            return taken;
        }
        internal static double NameSize(double basis,double scale)
        {
            return Math.Min(16,basis+Math.Min(3,Math.Floor(Math.Max(0,scale-1)*3)/2));
        }
        bool PlaceName(DrawingContext d,Point p,FormattedText title,double gap,List<Rect> taken,out Rect box)
        {
            double w=title.Width+6,h=title.Height;
            // Try the four anchors first, then slide along each edge of the node.
            int limit=ActualWidth<900 && gap<10?64:224;
            for(int attempt=0;attempt<limit;attempt++){
                int i=attempt%32;
                double distance=gap+attempt/32*10;
                int side=i%4;
                double left=side<2?p.X-w/2:side==2?p.X+distance:p.X-w-distance;
                double top=side==0?p.Y+distance:side==1?p.Y-h-distance:p.Y-h/2;
                double offset=i<4?0:(i%8<4?-1:1)*(i<12?.25:.5);
                if(side<2)left+=offset*w;else top+=offset*h;
                if(i>=20){
                    double dx=distance*(i<24?.707:i<28?.38:.924);
                    double dy=distance*(i<24?.707:i<28?.924:.38);
                    left=side<2?p.X+dx:p.X-w-dx;
                    top=side%2==0?p.Y+dy:p.Y-h-dy;
                }
                box=new Rect(left,top,w,h);
                if(!Inside(box.TopLeft) || !Inside(box.BottomRight))continue;
                bool blocked=false;
                foreach(var other in taken)if(box.IntersectsWith(other)){blocked=true;break;}
                if(blocked)continue;
                if(attempt>=20){
                    var end=new Point(Math.Max(box.Left,Math.Min(box.Right,p.X)),Math.Max(box.Top,Math.Min(box.Bottom,p.Y)));
                    var delta=end-p;
                    d.DrawLine(PenOf(Themes.Current.Light?"#475569":"#ACBED5",1),p+delta*(gap/delta.Length),end);
                }
                taken.Add(box);
                return true;
            }
            box=Rect.Empty;return false;
        }
        void DrawRegionalNames(DrawingContext d,bool light)
        {
            var taken=NameObstacles();
            foreach(var a in cluster.OrderByDescending(RegionalPriority)){
                var p=P(a);
                if(!Inside(p) || (zoom<.74 && RegionalPriority(a)==0))continue;
                int count;Hits.TryGetValue(a.Id,out count);
                bool home=a==Home,active=a==Selected,danger=Risk.Contains(a.Id),hot=count>0,origin=a==Rally,within=Reach.Contains(a.Id);
                string label=a.IsTriglavian?Themes.Current.Danger:hot?Themes.Current.Danger:danger?Themes.Current.Warning:
                    home?Themes.Current.Success:active||origin?Themes.Current.Text:within?RangeColor:Themes.Current.Text;
                double fontSize=home||active?14:ActualWidth<850?11.5:12.5;
                var title=ChartText(a.DisplayName,NameSize(fontSize,zoom),label);
                double gap=active||home||origin?16:hot||danger?13:within?9:7;
                Rect box;
                if(!PlaceName(d,p,title,gap,taken,out box))continue;
                string labelFill=WithAlpha(origin?Themes.Current.Gold:within?Themes.Current.Info:Themes.Current.ChartSky,origin?0x55:within?0x38:0x36);
                d.DrawRoundedRectangle(Ink(labelFill),null,box,2,2);
                d.DrawText(title,new Point(box.X+3,box.Y));
                if(NameDrawn!=null)NameDrawn(a,box);
            }
        }
        protected override void OnRender(DrawingContext d)
        {
            renderDpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
            PilotLinks.Clear();MarkButtons.Clear();TagButtons.Clear();TagMenuButtons.Clear();CloseButtons.Clear();HistoryMarks.Clear();ReviewMarks.Clear();pilotDetails.Clear();
            d.PushTransform(new ScaleTransform(ActualWidth/1100,ActualHeight/650));
            if(!InClusterView)d.DrawDrawing(sky);
            else d.DrawRectangle(Ink(Themes.Current.ChartSky),null,new Rect(0,0,1100,650));
            d.Pop();
            if(ActualWidth<=0||ActualHeight<=0)return;
            if(cluster!=null){DrawRegion(d);DrawHorkFlash(d);DrawArrivalPulses(d);RenderIntel(d);return;}
            var labels=new List<Rect>();
            var visible=InBox(x,y,(ActualWidth/2+15)/zoom,(ActualHeight/2+15)/zoom);
            DrawWorld(d);
            if(nearby && zoom>12)DrawConstellation(d,visible);
            DrawNavigation(d);
            var ordered=(zoom<=12?Overview():visible).Where(a=>a==Home || a==Selected || Risk.Contains(a.Id) || Hits.ContainsKey(a.Id) ||
                Local.ContainsKey(a.Id) || (zoom<=12?a.Gates.Length>=7:Inside(P(a),6))).OrderByDescending(a=>a==Home?6:a==Selected?5:
                Risk.Contains(a.Id)?4:Hits.ContainsKey(a.Id)?3:(Selected!=null && Selected.Gates.Contains(a.Id))?2:1).ThenByDescending(a=>a.Gates.Length).ToArray();
            foreach(var a in ordered)
            {
                var p=P(a);int count;Hits.TryGetValue(a.Id,out count);bool intel=Risk.Contains(a.Id);
                if(count>0){
                    double r=Math.Min(12,4+Math.Log(count+1)*2.5)*(zoom<8?0.62:1);
                    d.DrawEllipse(flare,null,p,r*3.3,r*3.3);
                    d.DrawEllipse(Ink(Themes.Current.Danger),PenOf(Themes.Current.Warning,1),p,r*.65,r*.65);
                }
                if(count>0 && Newest.Contains(a.Id))d.DrawEllipse(null,PenOf(Themes.Current.Danger,1.5),p,9,9);
                if(!intel && Intel.Missing.Contains(a.Id))DrawMissing(d,p);
                if(intel)Warning(d,a,p);
            }
            foreach(var a in ordered)
            {
                var p=P(a);int count;Hits.TryGetValue(a.Id,out count);bool intel=Risk.Contains(a.Id);
                if(a==Home){
                    d.DrawEllipse(beacon,null,p,32,32);
                    d.DrawEllipse(null,PenOf(Themes.Current.Success,2.5),p,10,10);
                    if(count==0)d.DrawEllipse(Ink(Themes.Current.Success),null,p,4.5,4.5);
                }
                if(a==Selected)d.DrawEllipse(null,PenOf(Themes.Current.Focus,1.2),p,15,15);
                bool priority=a==Home||a==Selected||count>0||intel||Local.ContainsKey(a.Id);
                if((priority && labels.Count<80) || (zoom>12 && labels.Count<42) || (zoom<=12 && a.Gates.Length>=7 && labels.Count<14))
                    Label(d,a.DisplayName+(count>0?"  ×"+count:""),new Point(p.X+(priority?7:0),p.Y),
                        a==Home?Themes.Current.Success:count>0?Themes.Current.Danger:intel?Themes.Current.Warning:a==Selected?Themes.Current.Text:Themes.Current.Dim,labels,NameSize(priority?14:12,zoom/60));
            }
            foreach(var id in Local.Keys){Star a;if(map.Stars.TryGetValue(id,out a)&&OnMap(a))LocalCount(d,a,P(a));}
            DrawArrivalPulses(d);
            RenderIntel(d);
        }
        void RenderIntel(DrawingContext d)
        {
            DrawIntel(d);
            if(historyTip.IsOpen && !Equals(HelpAt(Mouse.GetPosition(this)),historyTip.Content))HideHistoryTip();
        }
    }
}
