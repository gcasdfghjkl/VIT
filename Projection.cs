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
        internal bool FocusLabels,ShowBubbles=true,UmbrellaIslands;
        internal int RegionCluster;
        readonly HashSet<int> emphasized=new HashSet<int>();
        internal bool Projecting {get;private set;}
        internal bool InClusterView {get{return Projecting && RegionCluster>0;}}
        internal int InnerCount {get{return Projecting && RegionCluster==0?inner.Count:0;}}
        internal int EdgeCount {get{return Projecting && RegionCluster==0?cluster.Length-1-Reach.Count:0;}}
        internal string RangeColor {get;private set;}
        internal Dictionary<int,Point> ActiveSlots {get{return RegionCluster==1?northSlots:RegionCluster==2?westSlots:(UmbrellaIslands?islandSlots:atlasSlots);}}
        internal bool InProjection(Star s){return Projecting && ActiveSlots.ContainsKey(s.Id);}

        static readonly Rect IslandTribute=new Rect(-.985,-.91,.485,1.14);
        static readonly Rect IslandLowSec=new Rect(-.985,.31,.485,.65);
        static readonly Rect IslandVale=new Rect(-.46,-.91,1.07,1.87);
        static readonly Rect IslandGeminate=new Rect(.65,-.91,.335,1.87);

        static readonly Rect NorthBranch=new Rect(-.985,-.91,.69,1.87);
        static readonly Rect NorthTenal=new Rect(-.265,-.91,.53,1.87);
        static readonly Rect NorthVenal=new Rect(.295,-.91,.69,1.87);

        static readonly Rect WestDeklein=new Rect(-.985,-.91,.68,1.24);
        static readonly Rect WestFade=new Rect(-.985,.36,.68,.60);
        static readonly Rect WestPureBlind=new Rect(-.275,-.91,1.26,1.87);

        static int IslandGroup(Star s)
        {
            if(s.Region=="静寂谷" || s.Region=="Vale of the Silent")return 0;
            if(s.Region=="特布特" || s.Region=="Tribute" || s.Region=="维纳尔" || s.Region=="Venal")return 1;
            if(s.Region=="对舞之域" || s.Region=="Geminate")return 2;
            return 3;
        }

        static bool IsUmbrellaTactical(Star s,Star center)
        {
            if(s==center)return true;
            if(s.Region=="波赫文" || s.Region=="Pochven" || s.Region=="J7HZ-F")return false;
            return s.Security<0.45;
        }

        internal void SetReach(Star center,int radius)
        {
            Rally=center;
            RangeColor=radius==8?OuterColor:InnerColor;
            Reach.Clear();inner.Clear();
            if(center==null)return;
            foreach(var a in nodes){
                if(a==center)continue;
                double range=center.LightYears(a);
                if(range<=radius)Reach.Add(a.Id);
                if(range<=6)inner.Add(a.Id);
            }
        }

        internal void FitProjection(Star center,bool useSaved=true)
        {
            Projecting=true;RegionCluster=0;Dotlan=false;
            SetReach(center,8);
            var ids=new HashSet<int>(Reach){center.Id};
            var adjacent=ids.SelectMany(id=>map.Stars[id].Gates).Distinct().ToArray();
            ids.UnionWith(adjacent);
            var fullCluster=nodes.Where(s=>ids.Contains(s.Id)).ToArray();
            cluster=fullCluster;
            if(atlasSlots.Count==0 && (!useSaved || !LoadGatesLayout())){
                atlasSlots[center.Id]=new Point();
                PlaceBand(fullCluster.Where(s=>inner.Contains(s.Id)),0,InnerRadius);
                PlaceBand(fullCluster.Where(s=>Reach.Contains(s.Id)&&!inner.Contains(s.Id)),InnerRadius,OuterRadius);
                PlaceBand(fullCluster.Where(s=>s!=center&&!Reach.Contains(s.Id)),OuterRadius,1.02);
            }
            if(islandSlots.Count==0)BuildIslandSlots(center,fullCluster);
            if(UmbrellaIslands){
                cluster=fullCluster.Where(s=>islandSlots.ContainsKey(s.Id)).ToArray();
                Reach.Clear();inner.Clear();
                foreach(var a in cluster){
                    if(a==center)continue;
                    double range=center.LightYears(a);
                    if(range<=8)Reach.Add(a.Id);
                    if(range<=6)inner.Add(a.Id);
                }
            }
            ResetProjection();
        }

        internal void FitCluster(int clusterIndex)
        {
            Projecting=true;RegionCluster=clusterIndex;Dotlan=false;
            Rally=null;Reach.Clear();inner.Clear();
            string[] names=clusterIndex==1?new[]{"血脉","特纳","维纳尔"}:new[]{"斐德","德克廉","黑渊"};
            var members=nodes.Where(s=>names.Contains(s.Region)).ToArray();
            var target=clusterIndex==1?northSlots:westSlots;
            if(target.Count==0){
                if(clusterIndex==1){
                    PlaceIsland(members.Where(s=>s.Region=="血脉"),NorthBranch,true,target,.070,.064);
                    PlaceIsland(members.Where(s=>s.Region=="特纳"),NorthTenal,true,target,.070,.064);
                    PlaceIsland(members.Where(s=>s.Region=="维纳尔"),NorthVenal,true,target,.070,.064);
                }else{
                    PlaceIsland(members.Where(s=>s.Region=="德克廉"),WestDeklein,true,target,.074,.068);
                    PlaceIsland(members.Where(s=>s.Region=="斐德"),WestFade,true,target,.074,.068);
                    PlaceIsland(members.Where(s=>s.Region=="黑渊"),WestPureBlind,true,target,.078,.072);
                }
            }
            cluster=members.Where(s=>target.ContainsKey(s.Id)).ToArray();
            ResetProjection();
        }

        void BuildIslandSlots(Star center,Star[] fullCluster)
        {
            islandSlots.Clear();
            var tactical=fullCluster.Where(s=>IsUmbrellaTactical(s,center)).ToArray();
            PlaceIsland(tactical.Where(s=>IslandGroup(s)==0),IslandVale,true);
            PlaceIsland(tactical.Where(s=>IslandGroup(s)==1),IslandTribute,true);
            PlaceIsland(tactical.Where(s=>IslandGroup(s)==2),IslandGeminate,true);
            PlaceIsland(tactical.Where(s=>IslandGroup(s)==3),IslandLowSec,false);
        }

        void PlaceIsland(IEnumerable<Star> source,Rect box,bool useDotlan,Dictionary<int,Point> target=null,double dxMin=.092,double dyMin=.082)
        {
            if(target==null)target=islandSlots;
            var group=source.OrderBy(s=>s.Id).ToArray();
            if(group.Length==0)return;
            var pts=new Point[group.Length];
            for(int i=0;i<group.Length;i++){
                var n=group[i];
                double rx=useDotlan && n.HasDot?n.DotX:n.X;
                double ry=useDotlan && n.HasDot?n.DotY:n.Y;
                pts[i]=new Point(rx,ry);
            }
            double minX=pts.Min(p=>p.X),maxX=pts.Max(p=>p.X);
            double minY=pts.Min(p=>p.Y),maxY=pts.Max(p=>p.Y);
            double spanX=Math.Max(1e-4,maxX-minX),spanY=Math.Max(1e-4,maxY-minY);
            double padX=Math.Min(.055,box.Width*.12),padTop=Math.Max(.11,.085),padBottom=.06;
            if(box.Height<.85)padTop=Math.Max(padTop,.135);
            double w=Math.Max(.05,box.Width-padX*2),h=Math.Max(.05,box.Height-padTop-padBottom);
            for(int i=0;i<group.Length;i++){
                pts[i]=new Point(box.Left+padX+(pts[i].X-minX)/spanX*w,box.Top+padTop+(pts[i].Y-minY)/spanY*h);
            }
            for(int pass=0;pass<90;pass++){
                bool movedAny=false;
                for(int i=0;i<pts.Length;i++){
                    for(int j=0;j<i;j++){
                        double vx=pts[i].X-pts[j].X,vy=pts[i].Y-pts[j].Y;
                        double ax=Math.Abs(vx)/dxMin,ay=Math.Abs(vy)/dyMin;
                        if(ax>=1 || ay>=1)continue;
                        if(ax>ay){
                            double push=(vx<0?-1:1)*(1-ax)*dxMin*.5;
                            pts[i].X+=push;pts[j].X-=push;
                        }else{
                            double push=(vy<0?-1:1)*(1-ay)*dyMin*.5;
                            pts[i].Y+=push;pts[j].Y-=push;
                        }
                        movedAny=true;
                    }
                }
                // A later pair can move either point. Clamp after all pair updates.
                for(int i=0;i<pts.Length;i++){
                    pts[i].X=Math.Max(box.Left+padX*.75,Math.Min(box.Right-padX*.75,pts[i].X));
                    pts[i].Y=Math.Max(box.Top+padTop*.88,Math.Min(box.Bottom-padBottom*.75,pts[i].Y));
                }
                if(!movedAny)break;
            }
            for(int i=0;i<group.Length;i++)target[group[i].Id]=pts[i];
        }

        // Precomputed by check/PlanProjection.cs. Reject stale coordinates after SDE changes.
        bool LoadGatesLayout()
        {
            var points=new Dictionary<int,Point>();
            using(var input=System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("Projection.tsv")){
                if(input==null)return false;
                using(var reader=new System.IO.StreamReader(input)){
                    string line;
                    while((line=reader.ReadLine())!=null){
                        var f=line.Split('\t');
                        points[int.Parse(f[0])]=new Point(double.Parse(f[1],CultureInfo.InvariantCulture),
                            double.Parse(f[2],CultureInfo.InvariantCulture));
                    }
                }
            }
            if(points.Count!=cluster.Length)return false;
            foreach(var star in cluster){
                Point p;
                if(!points.TryGetValue(star.Id,out p))return false;
                double r=Math.Sqrt(p.X*p.X+p.Y*p.Y);
                if(star==Rally?r!=0:(r<=InnerRadius)!=inner.Contains(star.Id)||(r<=OuterRadius)!=Reach.Contains(star.Id))return false;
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

        double HalfW {get{return Math.Max(1,ActualWidth/2-39);}}
        double HalfH {get{return Math.Max(1,ActualHeight/2-31);}}

        int LabelRank(Star a)
        {
            return a==hovered?100:hovered!=null&&hovered.Gates.Contains(a.Id)?95:a==Rally?90:a==Home?80:a==Selected?70:Risk.Contains(a.Id)?60:
                   Local.ContainsKey(a.Id)?55:emphasized.Contains(a.Id)?50:Hits.ContainsKey(a.Id)?40:a.Gates.Length;
        }

        void DrawProjectionNames(DrawingContext d)
        {
            emphasized.Clear();
            foreach(var stop in Route)emphasized.Add(stop.Id);
            var focus=hovered??Selected;
            if(focus!=null){
                emphasized.UnionWith(focus.Gates);
                foreach(var pair in Links){
                    if(pair.Item1==focus)emphasized.Add(pair.Item2.Id);
                    if(pair.Item2==focus)emphasized.Add(pair.Item1.Id);
                }
            }
            bool islandMode=RegionCluster>0 || UmbrellaIslands;
            var occupied=new List<Rect>();
            foreach(var a in cluster.OrderByDescending(LabelRank)){
                var p=P(a);
                if(!Inside(p,8))continue;
                int rank=LabelRank(a);
                if(rank<40 && (zoom<.74 || (FocusLabels&&zoom<1.45) || (!islandMode && HalfH*zoom<228 && rank<4)))continue;
                bool hot=Hits.ContainsKey(a.Id),danger=Risk.Contains(a.Id);
                bool light=Themes.Current.Light;
                var color=hovered!=null&&hovered.Gates.Contains(a.Id)?(light?"#0F766E":"#65F6CE"):a==Home?(light?"#047857":"#68F8CF"):a==Rally||a==hovered?(light?"#0F172A":"#FFFFFF"):hot?(light?"#B91C1C":"#FF9E91"):danger?(light?"#B45309":"#FFD572"):
                    a==Selected?(light?"#0F172A":"#FFFFFF"):Route.Contains(a)?(light?"#B45309":"#FFD78A"):inner.Contains(a.Id)?(light?"#0369A1":"#A1DCFB"):Reach.Contains(a.Id)?(light?"#6D28D9":"#D0B9F9"):light?"#334155":RegionCluster>0?"#C8D8EC":"#91A4BC";
                var title=ChartText(a.Name,a==Rally?14:ActualWidth*zoom>=1420?12.5:rank>=40?12:11,color);
                double left=Math.Max(1,Math.Min(ActualWidth-title.Width-7,p.X-title.Width/2-3));
                var box=new Rect(left,p.Y+(rank>=55||hot?12:7),title.Width+6,title.Height);
                if(box.Bottom>ActualHeight)box.Y=p.Y-12-title.Height;
                if(occupied.Any(q=>q.IntersectsWith(box))){
                    if(rank<40 && !islandMode)continue;
                    box.Y=p.Y-13-title.Height;
                    if(box.Y<0 || occupied.Any(q=>q.IntersectsWith(box)))continue;
                }
                occupied.Add(box);
                if(hovered!=null&&rank<40)d.PushOpacity(.53);
                string back=light?(a==Rally?"#E8BAE6FD":a==Home?"#E8A7F3D0":hot?"#E8FECACA":inner.Contains(a.Id)?"#E0E0F2FE":Reach.Contains(a.Id)?"#E0EDE9FE":"#D9FFFFFF"):
                    (a==Rally?"#FF29597D":a==Home?"#F0164C48":hot?"#F02B202A":inner.Contains(a.Id)?"#DF0E2235":Reach.Contains(a.Id)?"#DF1B1E38":"#CC0C1420");
                d.DrawRoundedRectangle(Ink(back),null,box,2.5,2.5);
                d.DrawText(title,new Point(box.X+3,box.Y-1));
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

        void ProjectionGates(DrawingContext d)
        {
            var focus=hovered??Selected;
            bool light=Themes.Current.Light;
            var background=new Pen(Ink(light?Themes.Current.ChartSky:"#08121F"),4.0);
            var standard=new Pen(Ink(light?(hovered==null?"#64748B":"#CBD5E1"):(hovered==null?"#5F809E":"#334960")),1.35);
            var crossIsland=new Pen(Ink(light?(hovered==null?"#94A3B8":"#CBD5E1"):(hovered==null?"#49657F":"#2A3D52")),1.1){DashStyle=new DashStyle(new double[]{2.5,3},0)};
            var next=new Pen(Ink(light?"#0284C7":"#65F6CE"),2.5);
            for(int pass=0;pass<2;pass++)
            foreach(var a in cluster)foreach(var id in a.Gates){
                if(a.Id>=id||!layout.ContainsKey(id))continue;
                var b=map.Stars[id];bool connected=a==focus||b==focus;
                if(connected!=(pass==1))continue;
                var p=P(a);var q=P(b);
                bool cross=RegionCluster>0?a.Region!=b.Region:(UmbrellaIslands && IslandGroup(a)!=IslandGroup(b));
                if(!cross)d.DrawLine(background,p,q);
                d.DrawLine(connected?next:(cross?crossIsland:standard),p,q);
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

        void DrawIslandCard(DrawingContext d,Rect norm,string title,string badgeColor)
        {
            var r=MapIslandBox(norm);
            if(r.Right<0 || r.Left>ActualWidth || r.Bottom<0 || r.Top>ActualHeight)return;
            var th=Themes.Current;
            d.DrawRoundedRectangle(Ink(th.Card),new Pen(Ink(th.SubtleLine),1),r,8,8);
            if(r.Width>95 && r.Height>40){
                d.DrawRoundedRectangle(Ink(badgeColor),null,new Rect(r.Left+11,r.Top+10,7,7),1.8,1.8);
                var label=ChartText(title,12,th.Light?th.Text:"#D4D4D8");
                if(label.Width>r.Width-28)label=ChartText(title.Split(' ')[0],12,th.Light?th.Text:"#D4D4D8");
                d.DrawText(label,new Point(r.Left+23,r.Top+5));
            }
        }

        void DrawBands(DrawingContext d)
        {
            if(RegionCluster==1){
                DrawIslandCard(d,NorthBranch,"血脉 Branch","#38BDF8");
                DrawIslandCard(d,NorthTenal,"特纳 Tenal","#C09AFF");
                DrawIslandCard(d,NorthVenal,"维纳尔 Venal","#F59E0B");
                return;
            }
            if(RegionCluster==2){
                DrawIslandCard(d,WestDeklein,"德克廉 Deklein","#38BDF8");
                DrawIslandCard(d,WestFade,"斐德 Fade","#F59E0B");
                DrawIslandCard(d,WestPureBlind,"黑渊 Pure Blind","#C09AFF");
                return;
            }
            if(UmbrellaIslands){
                DrawIslandCard(d,IslandTribute,"特布特 DOTLAN","#38BDF8");
                DrawIslandCard(d,IslandLowSec,"低安跳板 周边星系","#F59E0B");
                DrawIslandCard(d,IslandVale,"静寂谷 核心伞区","#7DD3FC");
                DrawIslandCard(d,IslandGeminate,"对舞之域 DOTLAN","#C09AFF");
                return;
            }
            if(Rally==null)return;
            var center=P(Rally);
            bool light=Themes.Current.Light;
            d.DrawEllipse(Ink(light?"#187C3AED":"#229064EF"),new Pen(Ink(light?"#997C3AED":"#ABAA88EF"),1.4){DashStyle=DashStyles.Dash},center,HalfW*OuterRadius*zoom,HalfH*OuterRadius*zoom);
            d.DrawEllipse(Ink(light?"#1A0284C7":"#F211191F"),new Pen(Ink(light?"#B00284C7":"#AD54CDFE"),1.35),center,HalfW*InnerRadius*zoom,HalfH*InnerRadius*zoom);
        }

        string ReachColor(Star s)
        {
            return Projecting && inner.Contains(s.Id)?InnerColor:RangeColor;
        }

        void DrawReach(DrawingContext d)
        {
            bool far=cluster==null && zoom<12;
            double radius=far?2.6:9;
            var blue=new Pen(Ink(InnerColor),far?1:2.2);
            var purple=new Pen(Ink(OuterColor),blue.Thickness);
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
            var bracket=new Pen(Ink("#E8FAFF"),2.4);
            for(int i=-1;i<=1;i+=2)for(int j=-1;j<=1;j+=2){
                var corner=new Point(p.X+i*13,p.Y+j*13);
                d.DrawLine(bracket,corner,new Point(corner.X-i*7,corner.Y));
                d.DrawLine(bracket,corner,new Point(corner.X,corner.Y-j*7));
            }
        }
    }
}
