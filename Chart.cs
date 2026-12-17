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

        public Action<Star> Chosen;
        public Action<string> Hover;
        Typeface font=Themes.ActiveMapTypeface;
        double renderDpi=1;
        readonly Pen near=PenOf("#638DB9",1.35);
        static DashStyle Dashes(double on,double off)
        {
            var dash=new DashStyle(new[]{on,off},0);dash.Freeze();return dash;
        }
        static readonly DashStyle islandDash=Dashes(2.5,3),trigDash=Dashes(3.5,2.5),axisDash=Dashes(4,5),
            edgeDash=Dashes(2,5);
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
        internal void ApplyTheme(ThemePalette p)
        {
            font=Themes.ActiveMapTypeface;
            uiFont=Themes.ActiveUiTypeface;
            textCache.Clear();noteCache.Clear();
            var next=new DrawingGroup();
            using(var d=next.Open()){
                d.DrawRectangle(Ink(p.ChartSky),null,new Rect(0,0,1100,650));

            }
            next.Freeze();
            sky=next;
            InvalidateVisual();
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
        public StarChart(Universe u)
        {
            map=u;nodes=u.Stars.Values.Where(a=>a.Plotted).ToArray();ClipToBounds=true;Cursor=Cursors.Hand;
            RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
            PrepareWorld();
            MouseWheel+=(s,e)=>{Manual();Scale(Math.Pow(1.22,e.Delta/120.0),e.GetPosition(this));e.Handled=true;};
            MouseLeave+=delegate{ClearHover();if(overPilot!=null){overPilot=null;RefreshHover();}};
            Unloaded+=delegate{StopZoom();};
            MouseLeftButtonDown+=(s,e)=>{StopZoom();down=e.GetPosition(this);pressedClose=CloseAt(down.Value);pressPilot=PilotAt(down.Value);pressTag=TagAt(down.Value);sx=x;sy=y;moved=false;CaptureMouse();};
            MouseMove+=(s,e)=>{
                var point=e.GetPosition(this);
                if(down.HasValue){
                    Vector delta=point-down.Value;
                    if(!moved && delta.Length>3){moved=true;Manual();ClearHover();}
                    if(moved){x=sx-delta.X/zoom;y=sy-delta.Y/zoom;InvalidateVisual();}
                }else{
                    if(CloseAt(point)!=null){ClearHover();overPilot="";Hover("关闭这条气泡，保留地图标记和声音预警");return;}
                    var tag=TagAt(point);
                    if(tag!=null){
                        ClearHover();overPilot=tag.Item1;
                        bool same=GetTag(tag.Item1)==tag.Item2;
                        Hover((same?"取消 "+TagName(tag.Item2)+" 标记 ":"标记为 "+TagName(tag.Item2)+" ")+tag.Item1);return;
                    }
                    string link=PilotAt(point);
                    if(link!=null){ClearHover();overPilot=link;Hover("打开 zKillboard  ↗  "+link);return;}
                    if(overPilot!=null){overPilot=null;RefreshHover();}
                    var found=Closest(point);
                    Cursor=IsUnclickable(found)?Cursors.No:Cursors.Hand;
                    if(found==hovered)return;
                    hovered=found;Pointed(found);InvalidateVisual();
                    RefreshHover();
                }
            };
            MouseLeftButtonUp+=(s,e)=>{
                bool click=down.HasValue && !moved;down=null;ReleaseMouseCapture();
                if(click){
                    var at=e.GetPosition(this);var link=PilotAt(at);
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
            LostMouseCapture+=delegate{down=null;};
            ApplyTheme(Themes.Current);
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
            if(cluster==null)return WorldPoint(s);
            Point pos;
            if(cluster!=null && layout.TryGetValue(s.Id,out pos))
                return new Point((pos.X-x)*zoom+ActualWidth/2,(pos.Y-y)*zoom+ActualHeight/2);
            return new Point((s.X-x)*zoom+ActualWidth/2,(s.Y-y)*zoom+ActualHeight/2);}
        internal Star Closest(Point at)
        {
            if(cluster!=null)return AtlasCardAt(at);
            return WorldCardAt(at);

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
        void DrawRegion(DrawingContext d)
        {
            ArrangeRegion();
            if(Projecting)DrawBands(d);
            PrepareAtlasCards();
            bool light=Themes.Current.Light;
            var adjacent=PenOf(light?"#0284C7":"#61D6C3",1.85);
            var border=PenOf(light?"#475569":"#F3F9FF",1.65);
            if(Projecting)ProjectionGates(d);
            else foreach(var a in cluster)foreach(int id in a.Gates){
                if(a.Id>=id || !layout.ContainsKey(id))continue;
                var b=map.Stars[id];
                var path=a.ConstellationId!=b.ConstellationId?border:PenOf(AtlasConstellationInk(a),1.1);
                d.DrawLine(a==Selected||b==Selected||a==hovered||b==hovered?adjacent:path,P(a),P(b));
            }
            DrawNavigation(d);
            DrawAtlasCards(d,light);
        }
        int RegionalPriority(Star a)
        {
            if(a==hovered)return 4;
            if(a==Selected || a==Home)return 3;
            int count;
            if(Risk.Contains(a.Id) || (Hits.TryGetValue(a.Id,out count) && count>0))return 2;
            return a==Rally || Local.ContainsKey(a.Id)?1:0;
        }
        internal static double NameSize(double basis,double scale)
        {
            return Math.Min(16,basis+Math.Min(3,Math.Floor(Math.Max(0,scale-1)*3)/2));
        }
        protected override void OnRender(DrawingContext d)
        {
            renderDpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
            PilotLinks.Clear();MarkButtons.Clear();TagButtons.Clear();CloseButtons.Clear();
            d.PushTransform(new ScaleTransform(ActualWidth/1100,ActualHeight/650));
            d.DrawDrawing(sky);d.Pop();
            if(ActualWidth<=0||ActualHeight<=0)return;
            if(cluster!=null){DrawRegion(d);DrawIntel(d);return;}
            DrawWorld(d);

            DrawIntel(d);
        }
    }
}
