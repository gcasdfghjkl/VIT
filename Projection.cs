using System;
using System.Collections.Generic;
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
        readonly HashSet<int> inner=new HashSet<int>();
        internal bool FocusLabels,ShowBubbles=true;
        readonly HashSet<int> emphasized=new HashSet<int>();
        internal bool Projecting {get;private set;}
        internal int InnerCount {get{return inner.Count;}}
        internal int EdgeCount {get{return Projecting?cluster.Length-1-Reach.Count:0;}}
        internal string RangeColor {get;private set;}
        internal bool InProjection(Star s){return Projecting && atlasSlots.ContainsKey(s.Id);}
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
            Projecting=true;Dotlan=false;
            SetReach(center,8);
            var ids=new HashSet<int>(Reach){center.Id};
            var adjacent=ids.SelectMany(id=>map.Stars[id].Gates).Distinct().ToArray();
            ids.UnionWith(adjacent);
            cluster=nodes.Where(s=>ids.Contains(s.Id)).ToArray();
            if(atlasSlots.Count==0 && (!useSaved || !LoadGatesLayout())){
                atlasSlots[center.Id]=new Point();
                PlaceBand(cluster.Where(s=>inner.Contains(s.Id)),0,InnerRadius);
                PlaceBand(cluster.Where(s=>Reach.Contains(s.Id)&&!inner.Contains(s.Id)),InnerRadius,OuterRadius);
                PlaceBand(cluster.Where(s=>s!=center&&!Reach.Contains(s.Id)),OuterRadius,1.02);
            }
            ResetProjection();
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
                        points[int.Parse(f[0])]=new Point(double.Parse(f[1],System.Globalization.CultureInfo.InvariantCulture),
                            double.Parse(f[2],System.Globalization.CultureInfo.InvariantCulture));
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
            var occupied=new List<Rect>();
            foreach(var a in cluster.OrderByDescending(LabelRank)){
                var p=P(a);
                if(!Inside(p,8))continue;
                int rank=LabelRank(a);
                if(rank<40 && (zoom<.74 || (FocusLabels&&zoom<1.45) || (HalfH*zoom<228 && rank<4)))continue;
                bool hot=Hits.ContainsKey(a.Id),danger=Risk.Contains(a.Id);
                var color=hovered!=null&&hovered.Gates.Contains(a.Id)?"#65F6CE":a==Home?"#68F8CF":a==Rally||a==hovered?"#FFFFFF":hot?"#FF9E91":danger?"#FFD572":
                    a==Selected?"#FFFFFF":Route.Contains(a)?"#FFD78A":inner.Contains(a.Id)?"#A1DCFB":Reach.Contains(a.Id)?"#D0B9F9":"#91A4BC";
                var title=ChartText(a.Name,a==Rally?14:ActualWidth*zoom>=1420?13:rank>=40?12:11.5,color);
                double left=Math.Max(1,Math.Min(ActualWidth-title.Width-7,p.X-title.Width/2-3));
                var box=new Rect(left,p.Y+(rank>=55||hot?13:8),title.Width+6,title.Height);
                if(box.Bottom>ActualHeight)box.Y=p.Y-13-title.Height;
                if(occupied.Any(q=>q.IntersectsWith(box))){
                    if(rank<40)continue;
                    box.Y=p.Y-14-title.Height;
                    if(box.Y<0 || occupied.Any(q=>q.IntersectsWith(box)))continue;
                }
                occupied.Add(box);
                if(hovered!=null&&rank<40)d.PushOpacity(.53);
                string back=a==Rally?"#FF29597D":a==Home?"#F0164C48":hot?"#F02B202A":
                    inner.Contains(a.Id)?"#D6102436":Reach.Contains(a.Id)?"#D61C203A":"#C70C1522";
                d.DrawRoundedRectangle(Ink(back),null,box,2,2);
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
            var background=new Pen(Ink("#091523"),4.2);
            var standard=new Pen(Ink(hovered==null?"#7293AE":"#364D66"),1.4);
            var next=new Pen(Ink("#65F6CE"),2.5);
            for(int pass=0;pass<2;pass++)
            foreach(var a in cluster)foreach(var id in a.Gates){
                if(a.Id>=id||!layout.ContainsKey(id))continue;
                var b=map.Stars[id];bool connected=a==focus||b==focus;
                if(connected!=(pass==1))continue;
                var p=P(a);var q=P(b);
                d.DrawLine(background,p,q);
                d.DrawLine(connected?next:standard,p,q);
            }
        }
        void DrawBands(DrawingContext d)
        {
            var center=P(Rally);
            d.DrawEllipse(Ink("#229064EF"),new Pen(Ink("#ABAA88EF"),1.4){DashStyle=DashStyles.Dash},center,HalfW*OuterRadius*zoom,HalfH*OuterRadius*zoom);
            d.DrawEllipse(Ink("#F210263C"),new Pen(Ink("#AD54CDFE"),1.35),center,HalfW*InnerRadius*zoom,HalfH*InnerRadius*zoom);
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
