using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace LocalWatch
{
    partial class StarChart
    {
        // Cache the actual screen rectangles. Geometry is independent of the hover,
        // alarm and route layers so a stationary pointer cannot chase a moving label.
        readonly Dictionary<int,Rect> atlasCards=new Dictionary<int,Rect>();
        readonly Dictionary<int,int> atlasColors=new Dictionary<int,int>();
        readonly HashSet<int> atlasPorts=new HashSet<int>();
        readonly List<Tuple<Star,Star>> atlasExits=new List<Tuple<Star,Star>>();
        Star[] atlasMembers;
        double atlasX,atlasY,atlasZoom,atlasW,atlasH;
        bool atlasTopology;
        static readonly string[] atlasBright={"#63CBFF","#FFBC77","#BAA4FF","#91EBDA","#FFA7C4","#C0E38A"};
        static readonly string[] atlasDeep={"#0369A1","#B45309","#6D28D9","#047857","#BE185D","#4D7C0F"};
        static readonly Geometry atlasTriangle=Geometry.Parse("M0,-1 L1,1 -1,1 Z").GetAsFrozen() as Geometry;

        Rect AtlasCard(Star a)
        {
            Rect r;return atlasCards.TryGetValue(a.Id,out r)?r:Rect.Empty;
        }
        Star AtlasCardAt(Point at)
        {
            Star result=null;double best=49;
            foreach(var a in cluster){
                if(AtlasCard(a).Contains(at))return a;
                double dist=(P(a)-at).LengthSquared;
                if(dist<best){result=a;best=dist;}
            }
            return result;
        }
        string AtlasConstellationInk(Star a)
        {
            int index;atlasColors.TryGetValue(a.ConstellationId,out index);
            return (Themes.Current.Light?atlasDeep:atlasBright)[index];
        }
        void AtlasMembership()
        {
            atlasMembers=cluster;atlasPorts.Clear();atlasColors.Clear();atlasExits.Clear();
            var neighbors=new Dictionary<int,HashSet<int>>();
            foreach(var a in cluster){
                HashSet<int> adjacent;
                if(!neighbors.TryGetValue(a.ConstellationId,out adjacent))neighbors.Add(a.ConstellationId,adjacent=new HashSet<int>());
                foreach(int id in a.Gates){
                    Star b;if(!map.Stars.TryGetValue(id,out b))continue;
                    if(Projecting){
                        if(layout.ContainsKey(id) && (RegionCluster==3?PanelRegion(a)!=PanelRegion(b):a.Region!=b.Region))atlasPorts.Add(a.Id);
                    }else if(a.Region!=b.Region){
                        atlasPorts.Add(a.Id);atlasExits.Add(Tuple.Create(a,b));
                    }else if(a.ConstellationId!=b.ConstellationId)adjacent.Add(b.ConstellationId);
                }
            }
            if(Projecting)return;
            // Prefer the three reference hues, introducing another only when a
            // constellation touches neighbors already using all three.
            foreach(var entry in neighbors.OrderByDescending(e=>e.Value.Count).ThenBy(e=>e.Key)){
                var used=new int[atlasBright.Length];
                foreach(int id in entry.Value){int k;if(atlasColors.TryGetValue(id,out k))used[k]++;}
                atlasColors[entry.Key]=Array.IndexOf(used,used.Min());
            }
        }
        void PrepareAtlasCards()
        {
            if(atlasMembers!=cluster)AtlasMembership();
            else if(atlasW==ActualWidth && atlasH==ActualHeight && atlasZoom==zoom && atlasX==x && atlasY==y && atlasTopology==Topology)return;
            atlasW=ActualWidth;atlasH=ActualHeight;atlasZoom=zoom;atlasX=x;atlasY=y;atlasTopology=Topology;
            atlasCards.Clear();
            bool ring=Projecting && RegionCluster==0;
            bool grid=Projecting && !ring && (Topology || RegionCluster==3);
            double w=ring?HalfW*zoom*.060:grid?GridStepX*(RegionCluster==2?.73:.75):
                Projecting?HalfW*zoom*.059:Math.Max(1,ActualWidth-108)*zoom*.033;
            double h=ring?HalfH*zoom*.043:grid?GridStepY*(RegionCluster==2?.35:.365):
                Projecting?HalfH*zoom*.043:Math.Max(1,ActualHeight-89)*zoom*.024;
            w=Math.Min(100,w);h=Math.Min(40,h);
            var occupied=new List<Rect>();
            if(Projecting)occupied.AddRange(mapCaptions);
            int pointIndex=occupied.Count;
            if(!grid && !ring)foreach(var a in cluster){
                var p=P(a);occupied.Add(new Rect(p.X-3,p.Y-3,6,6));
            }
            var moved=new List<Star>();
            foreach(var a in cluster){
                var p=P(a);var box=new Rect(p.X-w/2,p.Y-h/2,w,h);
                if(!grid && !ring){
                    int own=pointIndex++;
                    if(!Inside(p,Math.Max(w,h)))continue;
                    if(!AtlasFree(box,occupied,own)){moved.Add(a);continue;}
                    occupied.Add(box);
                }
                atlasCards.Add(a.Id,box);
            }
            // CCP coordinates and gate endpoints never move. Search nearby rows
            // for a free plate; reserve the displaced point for its leader line.
            foreach(var a in moved){
                var p=P(a);
                for(int radius=1;radius<=16 && !atlasCards.ContainsKey(a.Id);radius++){
                    for(int i=0;i<8*radius;i++){
                        int side=i%4,t=i/4,slide=t%2==0?t/2:-1-t/2;
                        double dx=side<2?slide:side==2?radius:-radius;
                        double dy=side>=2?slide:side==0?radius:-radius;
                        var r=new Rect(p.X-w/2+dx*(w+6)/2,p.Y-h/2+dy*(h+6),w,h);
                        if(!AtlasFree(r,occupied))continue;
                        occupied.Add(r);atlasCards.Add(a.Id,r);break;
                    }
                }
            }
        }
        bool AtlasFree(Rect box,List<Rect> occupied,int skip=-1)
        {
            box.Inflate(2,2);
            if(!Inside(box.TopLeft)||!Inside(box.BottomRight))return false;
            for(int i=0;i<occupied.Count;i++)if(i!=skip && occupied[i].IntersectsWith(box))return false;
            return true;
        }
        static Point AtlasCenter(Rect r){return new Point(r.Left+r.Width/2,r.Top+r.Height/2);}
        static Rect AtlasRim(Rect r,double gap){r.Inflate(gap,gap);return r;}
        bool AtlasHub(Star a)
        {
            return a==Rally || (!Projecting && (Rally==null || Rally.Region!=a.Region) &&
                (a.Name=="4-HWWF" || a.Name=="G06-8Y" || a.Name=="X47L-Q"));
        }
        string AtlasInk(Star a,bool light)
        {
            if(AtlasHub(a))return "#FFDE69";
            if(!Projecting)return AtlasConstellationInk(a);
            if(a.IsTriglavian || RegionCluster==3 && a.IsLowSec)return light?"#BE123C":"#FF8E99";
            if(RegionCluster!=0)return PanelInk(PanelRegion(a));
            if(!Reach.Contains(a.Id))return light?"#475569":"#A2B5D0";
            return (light?atlasDeep:atlasBright)[inner.Contains(a.Id)?0:2];
        }
        void DrawAtlasCards(DrawingContext d,bool light)
        {
            var focus=hovered??Selected;
            var marked=new HashSet<int>(Route.Select(s=>s.Id));
            if(focus!=null){
                marked.UnionWith(focus.Gates);marked.Add(focus.Id);
                foreach(var pair in Links){
                    if(pair.Item1==focus)marked.Add(pair.Item2.Id);
                    if(pair.Item2==focus)marked.Add(pair.Item1.Id);
                }
            }
            foreach(var a in cluster){
                var r=AtlasCard(a);var p=P(a);
                if(!r.IsEmpty && r.Contains(p))continue;
                if(!Inside(p,60))continue;
                var color=AtlasInk(a,light);
                if(!r.IsEmpty)d.DrawLine(PenOf(color,1,DashStyles.Dot),p,AtlasCenter(r));
                d.DrawEllipse(Ink(color),PenOf(Themes.Current.ChartSky,1),p,3,3);
            }
            var view=new Rect(RenderSize);
            foreach(var a in cluster){
                Rect box=AtlasCard(a);if(box.IsEmpty || !view.IntersectsWith(box))continue;
                var p=AtlasCenter(box);bool hub=AtlasHub(a),port=atlasPorts.Contains(a.Id),home=a==Home;
                bool danger=Risk.Contains(a.Id),hot=Hits.ContainsKey(a.Id),missing=Intel.Missing.Contains(a.Id);
                bool selected=a==Selected || a==hovered,highlight=marked.Contains(a.Id) || selected;
                bool low=Projecting && RegionCluster==0 && a.IsLowSec;
                bool solid=hub || port || home;
                string accent=AtlasInk(a,light),fill=home && !hub?"#6EE7B7":accent;
                string color=solid?(hub || home || !light?"#081524":"#FFFFFF"):light?"#0F172A":"#F3F9FF";
                double radius=Math.Min(6,box.Height*.21);
                if(danger || hot || home)d.DrawEllipse(home?beacon:flare,null,p,box.Width*.88,box.Height*1.4);
                if(danger)Warning(d,a,p);
                if(hub || port || low){
                    string edge=hub?"#FFDE69":low?light?"#C2410C":"#FFBC77":light?"#334155":"#F3F9FF";
                    d.DrawRoundedRectangle(null,PenOf(edge,low?1.6:1.15),AtlasRim(box,2),radius+1,radius+1);
                    if(hub)d.DrawRoundedRectangle(null,PenOf(edge,1.25),AtlasRim(box,4.5),radius+2,radius+2);
                }
                if(danger || hot || home || highlight || missing || FocusLabels && Local.ContainsKey(a.Id)){
                    string edge=danger?"#FF935E":hot?"#FF554C":home?light?"#047857":"#6EE7B7":missing?"#CA8A04":
                        selected?light?"#0369A1":"#FFFFFF":light?"#0F766E":"#65F6CE";
                    d.DrawRoundedRectangle(null,PenOf(edge,FocusLabels || selected || danger?2:1.4,missing && !danger?DashStyles.Dash:null),
                        AtlasRim(box,hub?6.5:port || low?4:2),radius+2,radius+2);
                }
                if(!solid){
                    d.DrawRoundedRectangle(Ink(light?"#FFFFFF":"#080F1D"),null,box,radius,radius);
                    fill=(light?"#16":"#2E")+accent.Substring(1);
                }
                d.DrawRoundedRectangle(Ink(fill),PenOf(accent,1),box,radius,radius);
                if(box.Width>5 && box.Height>3){
                    double offset=a.IsTriglavian?box.Width*.096:0;
                    if(offset>0){
                        double k=Math.Min(offset*.85,box.Height*.26);
                        d.PushTransform(new MatrixTransform(k,0,0,k,box.Left+offset+1,p.Y));
                        d.DrawGeometry(Ink(light || solid?"#B91C1C":"#FF526E"),null,atlasTriangle);d.Pop();
                    }
                    var title=ChartText(a.DisplayName,Math.Max(6,Math.Min(20,Math.Round(box.Width*.26))),color);
                    double scale=Math.Min(1,Math.Min((box.Width-4-2*offset)/title.Width,(box.Height-1)/title.Height));
                    d.PushTransform(new MatrixTransform(scale,0,0,scale,p.X+offset-title.Width*scale/2,p.Y-title.Height*scale/2));
                    d.DrawText(title,new Point());d.Pop();
                    if(NameDrawn!=null)NameDrawn(a,box);
                }
            }
            if(!Projecting && atlasExits.Count>0)DrawAtlasExits(d,light);
            foreach(var a in cluster){
                Rect box=AtlasCard(a);if(box.IsEmpty || !view.IntersectsWith(box))continue;
                if(Hits.ContainsKey(a.Id))d.DrawEllipse(Ink(Newest.Contains(a.Id)?"#FF554C":"#E86570"),PenOf("#271A1A",1),box.TopRight,4,4);
                if(Local.ContainsKey(a.Id))LocalCount(d,a,new Point(AtlasCenter(box).X,box.Top));
            }
        }
        // Separating-axis test for a gate segment against a caption rectangle.
        static bool AtlasCuts(Point a,Point b,Rect r)
        {
            if(Math.Max(a.X,b.X)<r.Left || Math.Min(a.X,b.X)>r.Right || Math.Max(a.Y,b.Y)<r.Top || Math.Min(a.Y,b.Y)>r.Bottom)return false;
            Vector v=b-a,u=AtlasCenter(r)-a;
            return 2*Math.Abs(u.X*v.Y-u.Y*v.X)<=r.Width*Math.Abs(v.Y)+r.Height*Math.Abs(v.X);
        }
        void DrawAtlasExits(DrawingContext d,bool light)
        {
            var taken=atlasCards.Values.Select(r=>AtlasRim(r,3)).ToList();
            var gates=new List<Tuple<Point,Point>>();
            foreach(var a in cluster)foreach(int id in a.Gates)
                if(a.Id<id && layout.ContainsKey(id))gates.Add(Tuple.Create(P(a),P(map.Stars[id])));
            foreach(var exit in atlasExits){
                var box=AtlasCard(exit.Item1);if(box.IsEmpty || !Inside(AtlasCenter(box)))continue;
                var b=exit.Item2;
                var title=ChartText("→ "+b.DisplayName+" · "+b.Region,Math.Min(14,Math.Max(8,Math.Round(box.Width*.21))),
                    b.IsLowSec?light?"#BE123C":"#FF8E99":light?"#334155":"#D5E4F5");
                var p=AtlasCenter(box);
                for(int i=0;i<64;i++){
                    int col=(i%32)/2;
                    double dx=((col+1)/2)*(col%2==0?1:-1)*box.Width*.19;
                    double dy=(box.Height/2+title.Height/2+7+i/32*(title.Height+3))*(i%2==0?1:-1);
                    var r=new Rect(p.X+dx-title.Width/2,p.Y+dy-title.Height/2,title.Width,title.Height);
                    if(!AtlasFree(r,taken) || gates.Any(g=>AtlasCuts(g.Item1,g.Item2,r)))continue;
                    d.DrawText(title,r.TopLeft);taken.Add(r);break;
                }
            }
        }
    }
}
