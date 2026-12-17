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
        static readonly Geometry atlasDiamond=Geometry.Parse("M0,-1 L1,0 0,1 -1,0 Z").GetAsFrozen() as Geometry;
        static readonly string[] noAtlasEvents=new string[0];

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
        bool HasAtlasEvent(Star a)
        {
            int id=a.Id;
            // Watches, crowds, ESS and active reports are also members of Risk.
            if(Risk.Contains(id) || Hits.ContainsKey(id) || Local.ContainsKey(id) || Intel.Missing.Contains(id) || Intel.SafeConfirmed.ContainsKey(id))return true;
            foreach(var loss in Losses)if(loss.At==a)return true;
            return false;
        }
        internal string[] AtlasEvents(Star a,bool light)
        {
            if(!HasAtlasEvent(a))return noAtlasEvents;
            int id=a.Id;
            var colors=new List<string>();
            if(Intel.EssAlerts.ContainsKey(id))colors.Add(light?"#B45309":"#FF9B33");
            if(Intel.Watches.Any(w=>w.Latest.At==a))colors.Add(light?"#A21CAF":"#F58BFA");
            if(Intel.Crowds.Contains(id))colors.Add(light?"#BE123C":"#FF4874");
            if(Intel.Valuable.Contains(id))colors.Add(light?"#967100":"#FFE255");
            Signal report;
            if(Intel.ActiveReports.TryGetValue(id,out report)){
                if(report.SpecialWatch)colors.Add(light?"#6D28D9":"#BBA0FF");
                if(report.Scan!=null)colors.Add(light?"#0369A1":"#69CBFF");
                if(report.Wormhole)colors.Add(light?"#0F766E":"#5DE9D6");
                if(report.KillReport)colors.Add(light?"#1D4ED8":"#88A7FF");
            }
            if(Risk.Contains(id) && (report!=null || colors.Count==0))colors.Add(Intel.LowPriority.Contains(id)?
                light?"#475569":"#B7C6D8":light?"#C2410C":"#FF895F");
            if(Hits.ContainsKey(id))colors.Add(Newest.Contains(id)?light?"#DC0000":"#FF4646":light?"#991B1B":"#EB6363");
            if(Losses.Any(e=>e.At==a))colors.Add(light?"#9D174D":"#FF94B5");
            if(Intel.Missing.Contains(id))colors.Add(light?"#854D0E":"#E8BD72");
            if(Intel.SafeConfirmed.ContainsKey(id))colors.Add(light?"#15803D":"#74ED91");
            if(Local.ContainsKey(id))colors.Add(light?"#075985":"#55E5FF");
            return colors.ToArray();
        }
        // Keep the rail within the plate's horizontal footprint. At tight CCP
        // coordinates use the available gap first, then reserve the rest inside.
        double AtlasRailTop(Rect box)
        {
            double top=Math.Max(0,box.Top-10);
            foreach(var r in atlasCards.Values)
                if(r.Bottom<=box.Top && r.Bottom>top && r.Right>=box.Left && r.Left<=box.Right)top=r.Bottom+1;
            if(Projecting)foreach(var r in mapCaptions)
                if(r.Bottom<=box.Top && r.Bottom>top && r.Right>=box.Left && r.Left<=box.Right)top=r.Bottom+1;
            return Math.Min(box.Top,top);
        }
        void DrawAtlasEvents(DrawingContext d,Star a,Rect box,string[] colors,bool light)
        {
            if(colors.Length==0)return;
            int n;
            if(Local.TryGetValue(a.Id,out n)){
                var count=ChartText(n.ToString(),10,"#FFFFFF");
                double width=Math.Min(box.Width*.43,count.Width+5);
                d.DrawRoundedRectangle(Ink(n>=10?"#890D27":"#A12245"),null,new Rect(box.Left,box.Top,width,box.Height),2,2);
                AtlasText(d,count,new Rect(box.Left,box.Top,width,box.Height));
                box.X+=width;box.Width-=width;
            }
            double step=Math.Min(Math.Min(10,box.Height),box.Width/colors.Length);
            if(step<=0)return;
            double size=step*.46;
            var outline=Ink(light?"#FFFFFF":"#08111F");
            for(int i=0;i<colors.Length;i++){
                d.PushTransform(new MatrixTransform(size,0,0,size,box.Right-step*(i+.5),box.Bottom-step/2));
                d.DrawGeometry(outline,null,atlasDiamond);
                d.PushTransform(new ScaleTransform(.78,.78));
                d.DrawGeometry(Ink(colors[i]),null,atlasDiamond);d.Pop();d.Pop();
            }
        }
        static void AtlasText(DrawingContext d,FormattedText title,Rect box)
        {
            if(box.Width<=1 || box.Height<=1 || title.Width<=0)return;
            var center=AtlasCenter(box);
            double sx=Math.Min(1,(box.Width-1)/title.Width);
            double sy=Math.Min(Math.Min(1,sx*1.32),(box.Height-1)/title.Height);
            sx=Math.Min(sx,sy);
            d.PushTransform(new MatrixTransform(sx,0,0,sy,center.X-title.Width*sx/2,center.Y-title.Height*sy/2));
            d.DrawText(title,new Point());d.Pop();
        }
        void DrawWorldCard(DrawingContext d,Star a,Rect box,bool named,string tint,bool port)
        {
            bool light=Themes.Current.Light;
            DrawAtlasPlate(d,a,box,light,tint,port,false,false,a==Selected || a==hovered,named,true);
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
                DrawAtlasPlate(d,a,box,light,AtlasInk(a,light),atlasPorts.Contains(a.Id),AtlasHub(a),
                    Projecting && RegionCluster==0 && a.IsLowSec,marked.Contains(a.Id),true,false);
            }
            if(!Projecting && atlasExits.Count>0)DrawAtlasExits(d,light);
        }
        void DrawAtlasPlate(DrawingContext d,Star a,Rect box,bool light,string accent,bool port,bool hub,bool low,bool highlight,bool named,bool world)
        {
            bool selected=a==Selected || a==hovered,home=a==Home;
            bool solid=hub || home || (port && !world);
            string color=solid?(hub || home || !light?"#030B16":"#FFFFFF"):light?"#050E1C":"#FFFFFF";
            double radius=Math.Min(5,box.Height*.2);
            if(hub || port || low){
                string edge=hub?light?"#926000":"#FFDE69":low?light?"#C2410C":"#FFBC77":light?"#334155":"#E5F0FF";
                d.DrawRoundedRectangle(null,PenOf(edge,low?1.5:1),AtlasRim(box,2),radius+1,radius+1);
                if(hub)d.DrawRoundedRectangle(null,PenOf(edge,1),AtlasRim(box,4),radius+2,radius+2);
            }
            if(home || highlight || selected || FocusLabels && Local.ContainsKey(a.Id)){
                string edge=selected?light?"#0369A1":"#FFFFFF":light?"#047857":"#6EE7B7";
                d.DrawRoundedRectangle(null,PenOf(edge,selected?2:1.5),AtlasRim(box,hub?6:port || low?4:2),radius+2,radius+2);
            }
            string fill=home && !hub?"#6EE7B7":accent;
            if(!solid){
                d.DrawRoundedRectangle(Ink(light?"#FFFFFF":"#050C18"),null,box,radius,radius);
                fill=(light?"#10":"#20")+accent.Substring(1);
            }
            d.DrawRoundedRectangle(Ink(fill),PenOf(accent,1),box,radius,radius);
            var textBox=box;
            var colors=AtlasEvents(a,light);
            if(colors.Length>0){
                double top=world?box.Top-10:AtlasRailTop(box);
                double inset=Math.Min(box.Height*.32,Math.Max(0,top+8-box.Top));
                DrawAtlasEvents(d,a,new Rect(box.Left,top,box.Width,box.Top-top+inset),colors,light);
                textBox.Y+=inset;textBox.Height-=inset;
            }
            if((named || world && colors.Length>0) && box.Width>5 && box.Height>3){
                double offset=a.IsTriglavian?Math.Min(12,box.Width*.17):0;
                if(offset>0){
                    double k=Math.Min(offset*.44,textBox.Height*.26);
                    d.PushTransform(new MatrixTransform(k,0,0,k,box.Left+offset/2+1,AtlasCenter(textBox).Y));
                    d.DrawGeometry(Ink(light && port && !world && !home && !hub?"#FFFFFF":light || solid?"#9F1239":"#FF7087"),null,atlasTriangle);d.Pop();
                }
                double size=world && named?NameSize(14,zoom/60):Math.Max(7,Math.Min(16,Math.Round(box.Height*.78)));
                textBox.X+=offset+1;textBox.Width-=offset+2;
                int kills;
                string label=world && named && Hits.TryGetValue(a.Id,out kills) && kills>0?a.DisplayName+" ×"+kills:a.DisplayName;
                AtlasText(d,ChartText(label,size,color),textBox);
                if(NameDrawn!=null)NameDrawn(a,box);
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
            foreach(var a in cluster){
                var card=AtlasCard(a);
                if(!card.IsEmpty && HasAtlasEvent(a))taken.Add(new Rect(card.Left,card.Top-10,card.Width,10));
            }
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
