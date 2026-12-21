using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Image=System.Windows.Controls.Image;
using Rectangle=System.Drawing.Rectangle;

namespace LocalWatch
{
    partial class Tests
    {
        // Export previews from a clean, disconnected chart, never from a user's dashboard.
        static void DiagramChecks(Universe atlas)
        {
            var chart=new StarChart(atlas);
            var hub=atlas.Find("4-HWWF");
            var size=new System.Windows.Size(1440,870);
            var names=new System.Collections.Generic.Dictionary<Star,Rect>();
            chart.NameDrawn=(star,box)=>names[star]=box;
            Check(StarChart.NameSize(12,2)>12 && StarChart.NameSize(14,20)==16,"bounded name zoom");
            Action<string> snapshot=name=>{
                names.Clear();
                chart.Measure(size);chart.Arrange(new Rect(size));chart.UpdateLayout();
                var bitmap=new RenderTargetBitmap((int)size.Width,(int)size.Height,96,96,System.Windows.Media.PixelFormats.Pbgra32);
                bitmap.Render(chart);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
                using(var output=File.Create("check/map-"+name+".png"))png.Save(output);
                if(!chart.Projecting && !chart.Regional)return;
                var visible=atlas.Stars.Values.Where(s=>chart.Projecting?chart.InProjection(s):s.Plotted && s.Region==hub.Region);
                var pts=visible.Select(chart.Project).ToArray();
                if(chart.Projecting){
                    if(chart.RegionCluster==2){
                        var fade=names.Keys.Where(a=>a.Region=="斐德").Select(chart.Project).ToArray();
                        Check(fade.Length==27 && fade.All(a=>fade.All(b=>a==b || (a-b).Length>55)),"Fade spread in both layouts: "+name);
                    }
                    Console.WriteLine(name+" names: "+names.Count+"/"+pts.Length+" gates: "+chart.DrawnGateCount+" missing: "+string.Join(",",visible.Except(names.Keys).Select(a=>a.Region+a.Name)));
                }
                Check((!chart.Projecting?names.Count>0:names.Count==pts.Length) && names.Values.All(r=>new Rect(size).Contains(r)) && !names.Values.Where((r,i)=>names.Values.Skip(i+1).Any(q=>q.IntersectsWith(r))).Any(),"in-bounds separate labels: "+name);
                if(!chart.InClusterView)
                    Check(names.All(k=>!k.Value.Contains(chart.Project(k.Key))) && visible.All(s=>chart.Closest(chart.Project(s))==s),"separate labels and point hit targets: "+name);
                else Check(names.All(k=>chart.Closest(new System.Windows.Point(k.Value.Left+2,k.Value.Top+k.Value.Height/2))==k.Key),"card hit targets: "+name);
                Check(pts.Length>0 && pts.All(p=>new Rect(size).Contains(p)) && pts.Distinct().Count()==pts.Length,"distinct in-bounds points: "+name);
                if(chart.Topology)Check(
                    pts.SelectMany((p,i)=>pts.Skip(i+1).Select(q=>(q-p).Length)).Min()>24,"diagram node clearance: "+name);
            };
            chart.Topology=true;chart.FitRegion(hub);snapshot("vale");
            chart.FitProjection(hub);snapshot("ring");
            var ringStars=atlas.Stars.Values.Where(chart.InProjection).ToArray();
            var aw=atlas.Find("AW1-2I");
            Check(ringStars.Length==200 && chart.DrawnGateCount==238 && chart.InProjection(aw) && !chart.Reach.Contains(aw.Id),"4-H projection includes external AW1-2I endpoint and its F-RT6Q gate");
            chart.Links=Routes.Parse(atlas,"MSHD-4 AW1-2I");
            chart.InvalidateVisual();
            snapshot("ring-bridge");
            Check(chart.Links.Count==1 && chart.Links.All(p=>chart.InProjection(p.Item1) && chart.InProjection(p.Item2)),"both AW1-2I bridge endpoints visible");
            chart.Links.Clear();
            var south=ringStars.Where(s=>s.IsHighSec || s.IsLowSec || s.IsTriglavian).ToArray();
            Check(south.Length==58 && south.All(s=>chart.ActiveSlots[s.Id].Y>0),"empire and Triglavian systems south of 4-H");
            Action rangeMarkers=()=>{
                var c=chart.Project(hub);
                var gaps=new[]{chart.InnerMarker,chart.OuterMarker};
                Check(!gaps[0].IntersectsWith(gaps[1]) && gaps.Select((r,i)=>!r.IsEmpty &&
                    Math.Abs(r.Top+r.Height/2-c.Y)<.01 && Math.Abs(r.Left+r.Width/2-c.X+(size.Width/2-39)*(i==0?.68:.90))<.01 &&
                    !names.Values.Any(b=>r.IntersectsWith(b)) && !ringStars.Any(s=>r.Contains(chart.Project(s)))).All(ok=>ok),"left range gaps stay clear: "+size);
            };
            rangeMarkers();
            size=new System.Windows.Size(886,870);snapshot("ring-round");rangeMarkers();
            size=new System.Windows.Size(1440,870);snapshot("ring");
            Check(chart.DrawnGateCount>4 && chart.DrawnGateCount==ringStars.Sum(a=>a.Gates.Count(id=>id>a.Id && chart.ActiveSlots.ContainsKey(id))),"ring draws every internal gate without hover");
            Check(hub.Gates.Length==4 && hub.Gates.All(id=>(chart.Project(atlas.Stars[id])-chart.Project(hub)).Length>110),"four 4-H gates have room around the hub");
            Check(chart.ActiveSlots[hub.Id]==new System.Windows.Point() && chart.ActiveSlots.All(entry=>{
                var ly=hub.LightYears(atlas.Stars[entry.Key]);
                var radius=((System.Windows.Vector)entry.Value).Length;
                return (ly<=6)==(radius<=.68) && (ly<=8)==(radius<=.90);
            }),"all ring positions agree with CCP distance, including Triglavian systems");
            chart.FitCluster(3);snapshot("islands");var islandLayout=chart.ActiveSlots.ToArray();
            Check(!chart.ValeCaption.IsEmpty && chart.ValeCaption.Left>size.Width/2 && chart.ValeCaption.Top>size.Height*.85 && names.Values.All(r=>!r.IntersectsWith(chart.ValeCaption)),"Vale B title clear of cards");
            var lows=names.Keys.Where(a=>a.IsLowSec).ToArray();
            Check(lows.Length==11 && lows.All(a=>a.Gates.Any(id=>chart.ActiveSlots.ContainsKey(id) && (chart.Project(a)-chart.Project(atlas.Stars[id])).Length<190)),"lowsec near its own gate");
            Check(names.Count==267,"full core and low-sec labels");
            chart.FitCluster(1);snapshot("north");
            Check(chart.DrawnGateCount==317 && names.Where(k=>k.Key.Region=="特纳").Max(k=>k.Value.Bottom)<names.Where(k=>k.Key.Region!="特纳").Min(k=>k.Value.Top) &&
                names.Where(k=>k.Key.Region=="血脉").Max(k=>k.Value.Right)<names.Where(k=>k.Key.Region=="维纳尔").Min(k=>k.Value.Left),"north C wings");
            Check(names.Count==257 && chart.Zoom==1 && chart.Rally==atlas.Find("G06-8Y"),"entire north with its regional rally");
            chart.FitCluster(2);snapshot("west");
            Check(names.Count==180 && chart.DrawnGateCount==233 && chart.Rally==atlas.Find("X47L-Q"),"western topology and rally");
            Check(names.Where(k=>k.Key.Region=="德克廉").Max(k=>k.Value.Bottom)<names.Where(k=>k.Key.Region!="德克廉").Min(k=>k.Value.Top) &&
                names.Where(k=>k.Key.Region=="斐德").Max(k=>k.Value.Right)<names.Where(k=>k.Key.Region=="黑渊").Min(k=>k.Value.Left),"west A: Deklein across north, Fade to left of Pure Blind");
            chart.FocusLabels=true;chart.InvalidateVisual();snapshot("west-focus");
            Check(names.Count==180,"highlight preserves all western names");chart.FocusLabels=false;
            chart.Topology=false;chart.FitRegion(hub);snapshot("vale-2d");
            var vale=atlas.Stars.Values.Where(s=>s.Plotted && s.Region==hub.Region).ToArray();
            double x0=vale.Min(s=>s.X),y0=vale.Min(s=>s.Y),dx=vale.Max(s=>s.X)-x0,dy=vale.Max(s=>s.Y)-y0;
            Check(vale.All(s=>Math.Abs(chart.Project(s).X-54-(s.X-x0)/dx*(size.Width-108))<.001 &&
                Math.Abs(chart.Project(s).Y-39.5-(s.Y-y0)/dy*(size.Height-89))<.001),"regional CCP points use independent axis scales without relaxation");
            chart.FitCluster(3);Check(islandLayout.All(pair=>chart.ActiveSlots[pair.Key]==pair.Value),"core ignores regional layout preference");
            var group2d=atlas.Stars.Values.Where(chart.InProjection).ToArray();
            Func<string,double[]> axis=r=>group2d.Where(a=>a.Region==r).Select(a=>chart.ActiveSlots[a.Id].X).ToArray();
            Check(axis("特布特").Max()<axis("静寂谷").Min() && axis("静寂谷").Max()<axis("对舞之域").Min(),"Vale B columns");
            chart.FitCluster(1);snapshot("north-2d");
            chart.FitCluster(2);snapshot("west-2d");
            Check(names.Count==180,"all western 2D names including Fade");
            foreach(int mode in new[]{1,2,3}){
                var previous=new System.Collections.Generic.Dictionary<Star,System.Windows.Vector>();
                foreach(var anchor in new[]{new System.Windows.Point(460,370),new System.Windows.Point(600,470)}){
                    chart.FitCluster(mode);chart.Scale(1.85,anchor);names.Clear();chart.UpdateLayout();
                    new RenderTargetBitmap(1440,870,96,96,System.Windows.Media.PixelFormats.Pbgra32).Render(chart);
                    int shared=0,clipped=0;
                    foreach(var pair in names){
                        var offset=pair.Value.TopLeft-chart.Project(pair.Key);
                        if(previous.ContainsKey(pair.Key)){
                            shared++;Check((offset-previous[pair.Key]).Length<.01,"card clamped to viewport: "+pair.Key.Name);
                        }
                        previous[pair.Key]=offset;
                        var cut=Rect.Intersect(pair.Value,new Rect(size));
                        if(cut.Width>2 && cut.Height>2 && cut!=pair.Value){
                            clipped++;Check(chart.Closest(new System.Windows.Point(cut.Left+cut.Width/2,cut.Top+cut.Height/2))==pair.Key,"partial card clickable");
                        }
                    }
                    Check(names.Count>10 && clipped>0 && (anchor.X==460 || shared>10),"joint map zoom and crop "+mode);
                }
            }
            Check(atlas.Stars.Values.All(a=>a.ConstellationId>0 && !String.IsNullOrWhiteSpace(a.Constellation)),"SDE constellation coverage");
            chart.FocusStar(hub);Check(chart.Zoom<=226.21 && chart.Zoom>12,"nearby zoom reduced");
            snapshot("nearby");Check(chart.Closest(chart.Project(hub))==hub,"nearby selection uses real star position");
            chart.All();snapshot("world");
            Check(chart.Closest(chart.Project(hub))==hub && chart.Closest(chart.Project(atlas.Find("Jita")))==atlas.Find("Jita"),"world overview hits stars at projected positions");
            chart.Risk.Add(hub.Id);chart.Intel.Crowds.Add(hub.Id);chart.Intel.Valuable.Add(hub.Id);chart.Hits[hub.Id]=1;
            var eventColors=chart.AtlasEvents(hub,false).Distinct().ToArray();
            Check(eventColors.Length==2 && eventColors.Contains(Themes.Current.Danger) && eventColors.Contains(Themes.Current.Gold),
                "simultaneous crowd, valuable and hit events retain distinct semantic colors");
            chart.InvalidateVisual();snapshot("world-events");
            Check(!chart.Projecting && !chart.Regional && chart.Selected==hub,"world overview retains selection");
        }
    }
}
