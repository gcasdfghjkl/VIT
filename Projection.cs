using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace LocalWatch
{
    partial class StarChart
    {
        const double InnerRadius=.68,OuterRadius=.90;
        const string InnerColor="#57D7FF",OuterColor="#C09AFF";
        readonly Dictionary<int,Point> atlasSlots=new Dictionary<int,Point>();
        readonly Dictionary<int,Point> islandSlots=new Dictionary<int,Point>();
        readonly Dictionary<int,Point> northSlots=new Dictionary<int,Point>();
        readonly Dictionary<int,Point> westSlots=new Dictionary<int,Point>();
        readonly HashSet<int> inner=new HashSet<int>();
        internal bool FocusLabels,ShowBubbles=true;
        internal int RegionCluster;
        readonly HashSet<int> emphasized=new HashSet<int>();
        internal bool Projecting {get;private set;}
        internal bool InClusterView {get{return Projecting && RegionCluster>0;}}
        internal int InnerCount {get{return Projecting && RegionCluster==0?inner.Count:0;}}
        internal int TriglavianCount {get{return Projecting && RegionCluster==0 && cluster!=null?cluster.Count(s=>s.IsTriglavian):0;}}
        internal int EdgeCount {get{return Projecting && RegionCluster==0 && cluster!=null?cluster.Count(s=>s!=Rally && !Reach.Contains(s.Id) && !s.IsTriglavian):0;}}
        internal string RangeColor {get;private set;}
        internal Dictionary<int,Point> ActiveSlots {get{return RegionCluster==1?northSlots:RegionCluster==2?westSlots:(RegionCluster==3?islandSlots:atlasSlots);}}
        internal bool InProjection(Star s){return Projecting && ActiveSlots.ContainsKey(s.Id);}

        static readonly Rect NorthBranch=new Rect(-1,-.97,.73,1.97);
        static readonly Rect NorthTenal=new Rect(-.24,-.97,1.24,.82);
        static readonly Rect NorthVenal=new Rect(-.24,-.11,1.24,1.11);
        static readonly Rect WestFade=new Rect(-1,-.97,.35,1.97);
        static readonly Rect WestDeklein=new Rect(-.62,-.97,1.62,.88);
        static readonly Rect WestPureBlind=new Rect(-.62,-.05,1.62,1.05);

        // West A is one shared grid, not three independently fitted CCP maps.
        // Crop just the drawing area of the reference (33,127)..(2407,1501).
        bool WestTopology {get{return Projecting && RegionCluster==2 && Topology;}}
        bool GridTopology {get{return InClusterView && (RegionCluster==3 || Topology);}}
        double GridStepX {get{return WestTopology?105.15*HalfW*zoom/1187:128*HalfW*zoom/1688;}}
        double GridStepY {get{return WestTopology?89.68*HalfH*zoom/687:104*HalfH*zoom/960;}}
        // Vale B and North C share the crop (40,152)..(3416,2072).
        static Point GridSlot(double col,double row)
        {
            return new Point((128+col*128-1728)/1688,(224+row*104-1112)/960);
        }
        static Point WestSlot(double col,double row)
        {
            return new Point((116+col*105.15-1220)/1187,(193+row*89.68-814)/687);
        }
        Point GridPoint(double col,double row)
        {
            var p=WestTopology?WestSlot(col,row):GridSlot(col,row);
            return new Point((p.X*HalfW-x)*zoom+ActualWidth/2,(p.Y*HalfH-5-y)*zoom+ActualHeight/2);
        }
        static readonly Lazy<Dictionary<int,Point>> westGrid=new Lazy<Dictionary<int,Point>>(ReadWestGrid);
        readonly HashSet<Point> gridSeats=new HashSet<Point>();
        static Dictionary<int,Point> ReadWestGrid()
        {
            var grid=new Dictionary<int,Point>();
            using(var input=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("WestA.tsv"))
            using(var reader=new System.IO.StreamReader(input)){
                string line;
                while((line=reader.ReadLine())!=null){
                    var f=line.Split('\t');
                    grid.Add(int.Parse(f[0]),WestSlot(int.Parse(f[1]),int.Parse(f[2])));
                }
            }
            return grid;
        }

        internal void SetReach(Star center,int radius)
        {
            Rally=center;
            RangeColor=radius==8?OuterColor:InnerColor;
            Reach.Clear();inner.Clear();
            if(center==null)return;
            foreach(var a in nodes){
                if(a==center || a.IsTriglavian)continue;
                double range=center.LightYears(a);
                if(range<=radius)Reach.Add(a.Id);
                if(range<=6)inner.Add(a.Id);
            }
        }

        internal void FitProjection(Star center)
        {
            Projecting=true;RegionCluster=0;
            if(center!=Rally){atlasSlots.Clear();islandSlots.Clear();}
            SetReach(center,8);
            var ids=new HashSet<int>(Reach){center.Id};
            // Keep Pochven/Triglavian stars within 8 ly in the ring projection so they render with Triglavian markers (hoverable, non-clickable, unjumpable).
            foreach(var a in nodes)if(a.IsTriglavian && center.LightYears(a)<=8)ids.Add(a.Id);
            var adjacent=ids.SelectMany(id=>map.Stars[id].Gates).Distinct().ToArray();
            ids.UnionWith(adjacent);
            // Requested bridge endpoint outside the eight-ly ring.
            if(center.Id==30000240)ids.Add(30000860); // AW1-2I, MSHD-4 bridge.
            var fullCluster=nodes.Where(s=>ids.Contains(s.Id)).ToArray();
            cluster=fullCluster;
            if(atlasSlots.Count==0 && !LoadGatesLayout()){
                atlasSlots[center.Id]=new Point();
                PlaceBand(fullCluster.Where(s=>inner.Contains(s.Id) || (s.IsTriglavian && center.LightYears(s)<=6)),0,InnerRadius);
                PlaceBand(fullCluster.Where(s=>(Reach.Contains(s.Id)&&!inner.Contains(s.Id)) || (s.IsTriglavian && center.LightYears(s)>6 && center.LightYears(s)<=8)),InnerRadius,OuterRadius);
                PlaceBand(fullCluster.Where(s=>s!=center&&!Reach.Contains(s.Id)&&!(s.IsTriglavian && center.LightYears(s)<=8)),OuterRadius,1.02);
            }
            ResetProjection();
        }

        internal void FitCluster(int clusterIndex)
        {
            Projecting=true;RegionCluster=clusterIndex;
            Rally=clusterIndex==1?map.Find("G06-8Y"):clusterIndex==2?map.Find("X47L-Q"):map.Find("4-HWWF");
            Reach.Clear();inner.Clear();
            string[] names=clusterIndex==1?new[]{"血脉","特纳","维纳尔"}:clusterIndex==2?new[]{"斐德","德克廉","黑渊"}:new[]{"静寂谷","特布特","对舞之域"};
            var members=clusterIndex==3?CorePanelIds().Select(id=>map.Stars[id]).ToArray():nodes.Where(s=>names.Contains(s.Region)).ToArray();
            var target=ActiveSlots;
            target.Clear();
            gridSeats.Clear();
            if(GridTopology){
                if(WestTopology){
                    foreach(var star in members)target.Add(star.Id,westGrid.Value[star.Id]);
                }else foreach(var name in names)foreach(var pair in panels.Value[name])
                    target.Add(pair.Key,GridSlot(pair.Value.X,pair.Value.Y));
                gridSeats.UnionWith(target.Values);
            }else if(clusterIndex==1){
                PlaceIsland(members,"血脉",NorthBranch,target);
                PlaceIsland(members,"特纳",NorthTenal,target);
                PlaceIsland(members,"维纳尔",NorthVenal,target);
            }else{
                PlaceIsland(members,"德克廉",WestDeklein,target);
                PlaceIsland(members,"斐德",WestFade,target);
                PlaceIsland(members,"黑渊",WestPureBlind,target);
            }
            cluster=members.Where(s=>target.ContainsKey(s.Id)).ToArray();
            ResetProjection();
        }

        // Shared grid cells for Vale/North; local coordinates for ring and western 2D.
        // Produced offline by PackLayouts.py. A system
        // may have different neighbours and seats in multiple diagrams.
        static readonly Lazy<Dictionary<string,Dictionary<int,Point>>> panels=
            new Lazy<Dictionary<string,Dictionary<int,Point>>>(ReadPanels);
        internal static IEnumerable<int> CorePanelIds(bool includeRing=false)
        {
            var core=new[]{"静寂谷","特布特","对舞之域"}.SelectMany(key=>panels.Value[key].Keys);
            return includeRing?core.Union(panels.Value["ring"].Keys):core;
        }
        static Dictionary<string,Dictionary<int,Point>> ReadPanels()
        {
            var result=new Dictionary<string,Dictionary<int,Point>>();
            using(var input=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("TacticalMaps.tsv"))
            using(var reader=new System.IO.StreamReader(input)){
                string line;
                while((line=reader.ReadLine())!=null){
                    var f=line.Split('\t');
                    Dictionary<int,Point> points;
                    if(!result.TryGetValue(f[0],out points))result[f[0]]=points=new Dictionary<int,Point>();
                    points.Add(int.Parse(f[1]),new Point(double.Parse(f[2],CultureInfo.InvariantCulture),
                        double.Parse(f[3],CultureInfo.InvariantCulture)));
                }
            }
            return result;
        }

        void PlaceIsland(IEnumerable<Star> members,string key,Rect box,Dictionary<int,Point> target)
        {
            double horizontal=Math.Min(.065,box.Width*.18),header=.135,footer=.09;
            members=members.Where(s=>s.Region==key);
            if(key!="斐德"){
                PlaceOfficial(members.ToArray(),new Rect(box.Left+horizontal,box.Top+header,
                    box.Width-2*horizontal,box.Height-header-footer),target);
                return;
            }
            var points=panels.Value[key];
            foreach(var star in members){
                var p=points[star.Id];
                target.Add(star.Id,new Point(box.Left+horizontal+(1+p.X)*.5*(box.Width-2*horizontal),
                    box.Top+header+(1+p.Y)*.5*(box.Height-header-footer)));
            }
        }

        // Reject out-of-date ring membership rather than misrepresent jump range.
        bool LoadGatesLayout()
        {
            var points=panels.Value["ring"];
            if(points.Count!=cluster.Length)return false;
            foreach(var star in cluster){
                Point p;
                if(!points.TryGetValue(star.Id,out p))return false;
                double r=Math.Sqrt(p.X*p.X+p.Y*p.Y);
                double ly=Rally.LightYears(star);
                if(star==Rally?r!=0:((r<=InnerRadius)!=(ly<=6)||(r<=OuterRadius)!=(ly<=8)))return false;
            }
            foreach(var entry in points)atlasSlots.Add(entry.Key,entry.Value);
            return true;
        }

        internal void ResetProjection()
        {
            StopZoom();ClearHover();
            x=y=0;zoom=1;lastWidth=-1;
            ArrangeRegion();InvalidateVisual();
        }

        // Band membership is always based on 3-D distance. Only label placement
        // uses the projected bearing and an evenly spaced, staggered grid.
        void PlaceBand(IEnumerable<Star> group,double lo,double hi)
        {
            var stars=group.OrderBy(s=>s.Id).ToArray();
            if(stars.Length==0)return;
            var cells=new List<Point>();
            for(int size=0;cells.Count<stars.Length;size++){
                cells.Clear();
                int cols=9+size,rows=7+size;
                for(int row=-rows;row<=rows;row++)
                    for(int col=-cols-(Math.Abs(row)%2);col<=cols;col++){
                        var point=new Point((col+(Math.Abs(row)%2)*.5)/(cols+.55),row/(rows+.5));
                        double r2=point.X*point.X+point.Y*point.Y;
                        if(r2>lo*lo && r2<=hi*hi)cells.Add(point);
                    }
            }
            var desired=new Point[stars.Length];
            for(int i=0;i<stars.Length;i++){
                var s=stars[i];
                var v=new Vector(s.SpaceX-Rally.SpaceX,Rally.SpaceZ-s.SpaceZ);
                if(v.Length==0)v=new Vector(1,0);
                v.Normalize();
                double ly=Rally.LightYears(s);
                double f=lo==0?ly/6:lo==InnerRadius?(ly-6)/2:.57;
                double radius=lo+(hi-lo)*f;
                desired[i]=new Point(v.X*radius,v.Y*radius);
            }
            // Pairwise swaps minimize displacement without moving systems across bands.
            var slots=cells.ToArray();
            for(int pass=0;pass<18;pass++){
                bool changed=false;
                for(int i=0;i<stars.Length;i++)for(int j=i+1;j<slots.Length;j++){
                    double improvement=(desired[i]-slots[i]).LengthSquared-(desired[i]-slots[j]).LengthSquared;
                    if(j<stars.Length)improvement+=(desired[j]-slots[j]).LengthSquared-(desired[j]-slots[i]).LengthSquared;
                    if(improvement<=1e-7)continue;
                    var tmp=slots[i];slots[i]=slots[j];slots[j]=tmp;changed=true;
                }
                if(!changed)break;
            }
            for(int i=0;i<stars.Length;i++)atlasSlots[stars[i].Id]=slots[i];
        }

        // Avoid flattening the northern regions on ultrawide windows.
        double HalfW {get{return Math.Max(1,Math.Min(ActualWidth/2-(GridTopology?12:39),RegionCluster==1 && !GridTopology?HalfH*1.7:double.MaxValue));}}
        double HalfH {get{return Math.Max(1,ActualHeight/2-(GridTopology?10:31));}}

        int LabelRank(Star a)
        {
            return a==hovered?100:hovered!=null&&hovered.Gates.Contains(a.Id)?95:a==Rally?90:a==Home?80:a==Selected?70:Risk.Contains(a.Id)?60:
                   Local.ContainsKey(a.Id)?55:emphasized.Contains(a.Id)?50:Hits.ContainsKey(a.Id)?40:
                   a.IsTriglavian?34:(a.IsLowSec && Reach.Contains(a.Id))?30:a.Gates.Length;
        }

        readonly HashSet<int> routeIds=new HashSet<int>();
        internal Action<Star,Rect> NameDrawn {get;set;}
        void DrawProjectionNames(DrawingContext d)
        {
            emphasized.Clear();
            routeIds.Clear();
            foreach(var stop in Route){emphasized.Add(stop.Id);routeIds.Add(stop.Id);}
            var focus=hovered??Selected;
            if(focus!=null){
                emphasized.UnionWith(focus.Gates);
                foreach(var pair in Links){
                    if(pair.Item1==focus)emphasized.Add(pair.Item2.Id);
                    if(pair.Item2==focus)emphasized.Add(pair.Item1.Id);
                }
            }
            bool islandMode=RegionCluster>0;
            var occupied=NameObstacles();
            occupied.AddRange(mapCaptions);
            foreach(var entry in cluster.Select(s=>new KeyValuePair<Star,int>(s,LabelRank(s))).OrderByDescending(e=>e.Value)){
                var a=entry.Key;
                var p=P(a);
                if(!Inside(p,8))continue;
                int rank=entry.Value;
                if(rank<40 && (zoom<.74 || (!islandMode && HalfH*zoom<228 && rank<4)))continue;
                bool hot=Hits.ContainsKey(a.Id),danger=Risk.Contains(a.Id),trig=a.IsTriglavian;
                bool light=Themes.Current.Light;
                var color=trig?(light?"#9F1239":(a==hovered?"#FF8FA3":"#FF5C77")):
                    hovered!=null&&hovered.Gates.Contains(a.Id)?(light?"#0F766E":"#65F6CE"):a==Home?(light?"#047857":"#68F8CF"):a==Rally||a==hovered?(light?"#0F172A":"#FFFFFF"):hot?(light?"#B91C1C":"#FF9E91"):danger?(light?"#B45309":"#FFD572"):
                    a==Selected?(light?"#0F172A":"#FFFFFF"):routeIds.Contains(a.Id)?(light?"#B45309":"#FFD78A"):
                    (!islandMode && a.IsHighSec)?(light?"#64748B":"#7C9694"):
                    inner.Contains(a.Id)?(light?"#0369A1":"#A1DCFB"):Reach.Contains(a.Id)?(light?"#6D28D9":"#D0B9F9"):light?"#334155":RegionCluster>0?"#C8D8EC":"#91A4BC";
                var title=ChartText(a.DisplayName,NameSize(a==Rally?14:RegionCluster==3 && a.Region=="对舞之域"?11:ActualWidth>=1420?12.5:rank>=40?12:11,zoom),color);
                double gap=a==Rally || a==Selected || a==Home?16:danger||hot||trig?12:7;
                Rect box;
                if(!PlaceName(d,p,title,gap,occupied,out box)){
                    if(!islandMode || zoom>1.2 || ActualWidth<900)continue;
                    title=ChartText(a.DisplayName,10.5,color);
                    if(!PlaceName(d,p,title,gap,occupied,out box))continue;
                }
                if(hovered!=null&&rank<40)d.PushOpacity(.53);
                string back=trig?(light?"#EEFFE4E6":"#EB240811"):
                    light?(a==Rally?"#E8BAE6FD":a==Home?"#E8A7F3D0":hot?"#E8FECACA":inner.Contains(a.Id)?"#E0E0F2FE":Reach.Contains(a.Id)?"#E0EDE9FE":"#D9FFFFFF"):
                    (a==Rally?"#FF29597D":a==Home?"#F0164C48":hot?"#F02B202A":inner.Contains(a.Id)?"#DF0E2235":Reach.Contains(a.Id)?"#DF1B1E38":"#CC0C1420");
                Pen plateBorder=trig?PenOf(light?"#BE123C":"#AAEF233C",a==hovered?1.4:.9):
                    FocusLabels && rank>=40?PenOf(light?"#0369A1":"#7DD3FC",1.2):null;
                d.DrawRoundedRectangle(Ink(back),plateBorder,box,2.5,2.5);
                d.DrawText(title,new Point(box.X+3,box.Y-1));
                if(NameDrawn!=null)NameDrawn(a,box);
                if(hovered!=null&&rank<40)d.Pop();
            }
        }

        // Cache offsets in unzoomed coordinates. A reversed route uses the same arc.
        readonly Dictionary<long,Vector> bends=new Dictionary<long,Vector>();
        Vector BridgeBend(int a,int b)
        {
            long key=((long)Math.Min(a,b)<<32)+Math.Max(a,b);
            Vector best;
            if(bends.TryGetValue(key,out best))return best;
            Point p=layout[Math.Min(a,b)],q=layout[Math.Max(a,b)];
            Vector axis=q-p;
            double len=axis.Length;
            if(len<1)return new Vector();
            axis/=len;
            Vector normal=new Vector(-axis.Y,axis.X);
            double min=Double.PositiveInfinity;
            // Sample quadratic curves, penalizing passes through other systems and labels.
            int steps=(int)Math.Min(9,Math.Ceiling(len/36));
            for(int i=-steps;i<=steps;i++){
                double h=i*8;
                double score=Math.Abs(h)*.08;
                var mid=p+(q-p)*.5+normal*h;
                if(Math.Abs(mid.X)>HalfW+20 || Math.Abs(mid.Y)>HalfH+10)continue;
                foreach(var pair in layout){
                    if(pair.Key==a||pair.Key==b)continue;
                    Vector v=pair.Value-p;
                    double t=(v*axis)/len;
                    if(t<=0||t>=1)continue;
                    double offset=v*normal-4*h*t*(1-t);
                    double dist=Math.Abs(offset)/Math.Sqrt(1+Math.Pow(4*h*(1-2*t)/len,2));
                    if(dist<15)score+=(15-dist)*(15-dist);
                    if(Math.Abs(offset+15*normal.Y)<8+13*Math.Abs(normal.X))score+=4;
                    if(score>=min)break;
                }
                if(score<min){best=normal*(2*h);min=score;}
            }
            return bends[key]=best;
        }

        void DrawBridge(DrawingContext d,Star a,Star b,Pen pen,Pen outline)
        {
            var p=P(a);var q=P(b);
            if(!Projecting){d.DrawLine(pen,p,q);return;}
            var path=new StreamGeometry();
            using(var g=path.Open()){
                g.BeginFigure(p,false,false);
                g.QuadraticBezierTo(p+(q-p)*.5+BridgeBend(a.Id,b.Id)*zoom,q,true,false);
            }
            path.Freeze();
            d.DrawGeometry(null,outline,path);
            d.DrawGeometry(null,pen,path);
        }

        internal int DrawnGateCount {get;private set;}
        // Share the detour around F-NMX6 with route overlays in either direction.
        void DrawGateLine(DrawingContext d,Pen pen,Star a,Star b)
        {
            if(WestTopology && Math.Min(a.Id,b.Id)==30001978 && Math.Max(a.Id,b.Id)==30001989){
                var bend=GridPoint(10.99,10.5);
                d.DrawLine(pen,P(a),bend);d.DrawLine(pen,bend,P(b));
            }else d.DrawLine(pen,P(a),P(b));
        }
        string PanelRegion(Star a)
        {
            if(!Projecting || RegionCluster!=3 || !a.IsLowSec)return a.Region;
            return panels.Value["静寂谷"].ContainsKey(a.Id)?"静寂谷":panels.Value["特布特"].ContainsKey(a.Id)?"特布特":"对舞之域";
        }
        static string PanelInk(string region)
        {
            bool light=Themes.Current.Light;
            if(region=="德克廉" || region=="静寂谷" || region=="血脉")return light?"#0369A1":"#63CBFF";
            if(region=="斐德" || region=="特布特" || region=="特纳")return light?"#92400E":"#FFBC77";
            return light?"#6D28D9":"#BAA4FF";
        }
        void GridGates(DrawingContext d)
        {
            var focus=hovered??Selected;
            var light=Themes.Current.Light;
            var outline=PenOf(light?Themes.Current.ChartSky:"#0A1220",4.5);
            var border=PenOf(light?"#1E293B":"#F6FAFF",2.2);
            var next=PenOf(light?"#047857":"#65F6CE",2.5);
            // Draw inter-region links above local gates, then the focused fan.
            for(int pass=0;pass<3;pass++){
                if(hovered!=null && pass<2)d.PushOpacity(.4);
                foreach(var a in cluster)foreach(var id in a.Gates){
                    if(a.Id>=id || !layout.ContainsKey(id))continue;
                    var b=map.Stars[id];
                    int layer=a==focus||b==focus?2:PanelRegion(a)!=PanelRegion(b)?1:0;
                    if(layer!=pass)continue;
                    DrawGateLine(d,outline,a,b);
                    if(pass==0)d.PushOpacity(.71);
                    DrawGateLine(d,pass==2?next:pass==1?border:PenOf(PanelInk(PanelRegion(a)),1.35),a,b);
                    if(pass==0)d.Pop();
                    DrawnGateCount++;
                }
                if(hovered!=null && pass<2)d.Pop();
            }
        }
        void ProjectionGates(DrawingContext d)
        {
            DrawnGateCount=0;
            if(GridTopology){GridGates(d);return;}
            bool light=Themes.Current.Light,ringMode=RegionCluster==0;
            var focus=hovered??Selected;
            var background=PenOf(light?Themes.Current.ChartSky:"#08121F",ringMode?3.0:4.0);
            var standard=PenOf(light?(hovered==null?"#94A3B8":"#CBD5E1"):(hovered==null?("#5F809E"):"#293C52"),1.35);
            var crossIsland=PenOf(light?(hovered==null?"#94A3B8":"#CBD5E1"):(hovered==null?"#49657F":"#2A3D52"),1.05,islandDash);
            var trigGate=PenOf(light?(hovered==null?"#CCBE123C":"#44BE123C"):(hovered==null?"#AAEF233C":"#44EF233C"),1.2,trigDash);
            var next=PenOf(focus!=null && focus.IsTriglavian?(light?"#BE123C":"#FF4D6D"):(light?"#0284C7":"#65F6CE"),2.4);
            for(int pass=0;pass<2;pass++)
            foreach(var a in cluster)foreach(var id in a.Gates){
                if(a.Id>=id||!layout.ContainsKey(id))continue;
                var b=map.Stars[id];bool connected=a==focus||b==focus;
                if(connected!=(pass==1))continue;
                bool trig=a.IsTriglavian && b.IsTriglavian;
                bool cross=RegionCluster>0?a.Region!=b.Region:(ringMode && (a.IsHighSec!=b.IsHighSec || a.Region!=b.Region));
                if(!cross && !trig)DrawGateLine(d,background,a,b);
                DrawnGateCount++;
                DrawGateLine(d,connected?next:(trig?trigGate:(cross?crossIsland:standard)),a,b);
            }
        }

        Rect MapIslandBox(Rect norm)
        {
            double x1=((norm.Left*HalfW)-x)*zoom+ActualWidth/2;
            double y1=((norm.Top*HalfH-5)-y)*zoom+ActualHeight/2;
            double x2=((norm.Right*HalfW)-x)*zoom+ActualWidth/2;
            double y2=((norm.Bottom*HalfH-5)-y)*zoom+ActualHeight/2;
            return new Rect(new Point(x1,y1),new Point(x2,y2));
        }

        readonly List<Rect> mapCaptions=new List<Rect>(4);
        internal Rect ValeCaption {get;private set;}
        void DrawIslandCard(DrawingContext d,Rect norm,string title,string badgeColor)
        {
            var r=MapIslandBox(norm);
            // Off-screen captions still reserve their space in the joint map layout.
            var th=Themes.Current;
            d.DrawRoundedRectangle(Ink(th.Card),PenOf(th.SubtleLine,1),r,8,8);
            if(title!=null && r.Width>95 && r.Height>40){
                d.DrawRoundedRectangle(Ink(badgeColor),null,new Rect(r.Left+11,r.Top+10,7,7),1.8,1.8);
                var label=ChartText(title,12,th.Light?th.Text:"#D4D4D8");
                if(label.Width>r.Width-28)label=ChartText(title.Split(' ')[0],12,th.Light?th.Text:"#D4D4D8");
                mapCaptions.Add(new Rect(r.Left+9,r.Top+4,label.Width+16,label.Height+2));
                d.DrawText(label,new Point(r.Left+23,r.Top+5));
            }
        }

        void GridPanel(DrawingContext d,string region,string caption,int left,int top,int right,int bottom,double col,int row)
        {
            var a=GridPoint(left,top);var b=GridPoint(right,bottom);
            bool west=WestTopology;
            double sx=GridStepX/(west?105.15:128),sy=GridStepY/(west?89.68:104);
            var box=west?new Rect(new Point(a.X-(left==0?83:46)*sx,a.Y-(top==0?66:39)*sy),
                new Point(b.X+(right==21?82.85:46)*sx,b.Y+(bottom==14?52.48:39)*sy)):
                new Rect(new Point(a.X-(left==0?88:59)*sx,a.Y-(top==0?72:46)*sy),
                new Point(b.X+(right==25?88:59)*sx,b.Y+(bottom==17?80:46)*sy));
            if(!box.IntersectsWith(new Rect(RenderSize)))return;
            var color=PanelInk(region);
            var tint=color.Substring(1);
            d.DrawRoundedRectangle(Ink("#11"+tint),PenOf("#52"+tint,1),box,10,10);
            double scale=Math.Min(1,Math.Min(sx,sy));
            var dot=Ink("#38"+tint);
            for(int i=left;i<=right;i++)for(int j=top;j<=bottom;j++){
                if(!gridSeats.Contains(west?WestSlot(i,j):GridSlot(i,j)))
                    d.DrawEllipse(dot,null,GridPoint(i,j),1.8*scale,1.8*scale);
            }
            // These gaps in the mesh fit both lines without covering a gate.
            var p=GridPoint(col,row);
            var title=ChartText(region,(west?30:34)*scale,color);
            var detail=ChartText(caption,(west?15:16)*scale,color);
            var t=new Point(p.X-title.Width/2,p.Y-(west?12:15)*scale-title.Height/2);
            var c=new Point(p.X-detail.Width/2,p.Y+(west?20:24)*scale-detail.Height/2);
            var bounds=Rect.Union(new Rect(t,new Size(title.Width,title.Height)),new Rect(c,new Size(detail.Width,detail.Height)));
            if(region=="静寂谷")ValeCaption=bounds;
            mapCaptions.Add(bounds);
            d.DrawText(title,t);d.DrawText(detail,c);
        }

        internal Rect InnerMarker {get;private set;}
        internal Rect OuterMarker {get;private set;}
        Rect DrawRangeRing(DrawingContext d,Point center,double rx,double ry,Brush fill,Pen line,string label,string color)
        {
            var text=ChartText(label,12,color);
            var at=new Point(center.X-rx,center.Y);
            var gap=new Rect(at.X-text.Width/2-4,at.Y-text.Height/2-3,text.Width+8,text.Height+6);
            if(!new Rect(RenderSize).Contains(gap) || ry<gap.Height || mapCaptions.Any(r=>r.IntersectsWith(gap))){
                d.DrawEllipse(fill,line,center,rx,ry);
                return Rect.Empty;
            }
            // Leave the fill intact. End the stroke above/below the label, even
            // on a very wide ellipse, without cutting through a route or gate.
            d.DrawEllipse(fill,null,center,rx,ry);
            double half=gap.Height/2;
            double left=center.X-rx*Math.Sqrt(1-half*half/(ry*ry));
            var arc=new StreamGeometry();
            using(var path=arc.Open()){
                path.BeginFigure(new Point(left,at.Y-half),false,false);
                path.ArcTo(new Point(left,at.Y+half),new Size(rx,ry),0,true,SweepDirection.Clockwise,true,false);
            }
            arc.Freeze();d.DrawGeometry(null,line,arc);
            mapCaptions.Add(gap);
            d.DrawText(text,new Point(at.X-text.Width/2,at.Y-text.Height/2));
            return gap;
        }

        void DrawBands(DrawingContext d)
        {
            mapCaptions.Clear();
            InnerMarker=OuterMarker=Rect.Empty;
            ValeCaption=Rect.Empty;
            if(RegionCluster==3){
                GridPanel(d,"静寂谷","VALE OF THE SILENT   /   121",6,0,16,17,15.5,17);
                GridPanel(d,"特布特","TRIBUTE   /   56",0,0,5,17,3.5,0);
                GridPanel(d,"对舞之域","GEMINATE   /   90",17,0,25,17,24.5,17);
                return;
            }
            if(RegionCluster==1 && Topology){
                GridPanel(d,"血脉","BRANCH   /   94",0,5,12,17,11.5,17);
                GridPanel(d,"特纳","TENAL   /   68",0,0,25,4,24.5,3);
                GridPanel(d,"维纳尔","VENAL   /   95",13,5,25,17,24.5,5);
                return;
            }
            if(WestTopology){
                GridPanel(d,"德克廉","DEKLEIN   /   68",0,0,21,5,16.5,5);
                GridPanel(d,"斐德","FADE   /   27",0,6,6,14,4.5,14);
                GridPanel(d,"黑渊","PURE BLIND   /   85",7,6,21,14,20.5,7);
                return;
            }
            if(RegionCluster==1){
                DrawIslandCard(d,NorthBranch,"血脉 Branch","#38BDF8");
                DrawIslandCard(d,NorthTenal,"特纳 Tenal","#F59E0B");
                DrawIslandCard(d,NorthVenal,"维纳尔 Venal","#C09AFF");
                return;
            }
            if(RegionCluster==2){
                DrawIslandCard(d,WestDeklein,"德克廉 Deklein","#38BDF8");
                DrawIslandCard(d,WestFade,"斐德 Fade","#F59E0B");
                DrawIslandCard(d,WestPureBlind,"黑渊 Pure Blind","#C09AFF");
                return;
            }
            if(Rally==null)return;
            var center=P(Rally);
            bool light=Themes.Current.Light;
            double rxOuter=HalfW*OuterRadius*zoom,ryOuter=HalfH*OuterRadius*zoom;
            double rxInner=HalfW*InnerRadius*zoom,ryInner=HalfH*InnerRadius*zoom;
            double rxEdge=HalfW*1.015*zoom,ryEdge=HalfH*1.015*zoom;
            // Subtle tactical radar crosshair axes centered on 4-HWWF
            var axisPen=PenOf(light?"#220284C7":"#1857D7FF",1.0,axisDash);
            d.DrawLine(axisPen,new Point(center.X-rxEdge,center.Y),new Point(center.X+rxEdge,center.Y));
            d.DrawLine(axisPen,new Point(center.X,center.Y-ryEdge),new Point(center.X,center.Y+ryEdge));
            // Outer fringe boundary, 6-8 ly Blops ring and 6 ly Capital/Titan ring.
            d.DrawEllipse(null,PenOf(light?"#3664748B":"#2A647892",1.0,edgeDash),center,rxEdge,ryEdge);
            OuterMarker=DrawRangeRing(d,center,rxOuter,ryOuter,Ink(light?"#147C3AED":"#1E9064EF"),
                PenOf(light?"#997C3AED":"#B0AA88EF",1.5,DashStyles.Dash),"8 光年",light?"#6D28D9":"#D8B4FE");
            InnerMarker=DrawRangeRing(d,center,rxInner,ryInner,Ink(light?"#160284C7":"#DF0B141E"),
                PenOf(light?"#B80284C7":"#C054CDFE",1.6),"6 光年",light?"#0369A1":"#7DD3FC");
            // Compact bottom-right mini-legend inside the ring chart
            if(ActualWidth>460 && ActualHeight>240){
                var items=new[]{
                    Tuple.Create("● 00 伞内",light?"#0369A1":"#7DD3FC"),
                    Tuple.Create("◎ 低安随圈色",light?"#0369A1":"#C4B5FD"),
                    Tuple.Create("○ 高安",light?"#475569":"#7C9694"),
                    Tuple.Create("▲ 三神裔(不可跳入)",light?"#BE123C":"#FF5C77")
                };
                var texts=items.Select(it=>ChartText(it.Item1,11,it.Item2)).ToArray();
                double totalW=texts.Sum(t=>t.Width)+12*(texts.Length-1)+18;
                double lh=texts[0].Height+8;
                var pill=new Rect(ActualWidth-totalW-12,ActualHeight-lh-10,totalW,lh);
                mapCaptions.Add(pill);
                d.DrawRoundedRectangle(Ink(light?"#E8FFFFFF":"#DC0D1420"),PenOf(Themes.Current.SubtleLine,1),pill,6,6);
                double cx=pill.X+9;
                for(int i=0;i<texts.Length;i++){
                    d.DrawText(texts[i],new Point(cx,pill.Y+3.5));
                    cx+=texts[i].Width+12;
                }
            }
        }

        string ReachColor(Star s)
        {
            return Projecting && inner.Contains(s.Id)?InnerColor:RangeColor;
        }

        void DrawReach(DrawingContext d)
        {
            bool far=cluster==null && zoom<12;
            double radius=far?2.6:9;
            var blue=PenOf(InnerColor,far?1:2.2);
            var purple=PenOf(OuterColor,blue.Thickness);
            if(!Projecting)foreach(var id in Reach){
                var star=map.Stars[id];
                if(!OnMap(star))continue;
                var point=P(star);
                bool cyan=ReachColor(star)==InnerColor;
                if(!far)d.DrawEllipse(Ink(cyan?"#3657D7FF":"#3CC09AFF"),null,point,13,13);
                d.DrawEllipse(Ink(cyan?"#852186B4":"#85583C9C"),cyan?blue:purple,point,radius,radius);
            }
            if(!OnMap(Rally))return;
            var p=P(Rally);
            d.DrawEllipse(Ink("#544ADAEF"),null,p,17,17);
            var bracket=PenOf("#E8FAFF",2.4);
            for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2){
                var corner=new Point(p.X+i*13,p.Y+j*13);
                d.DrawLine(bracket,corner,new Point(corner.X-i*7,corner.Y));
                d.DrawLine(bracket,corner,new Point(corner.X,corner.Y-j*7));
            }
        }
    }
}
