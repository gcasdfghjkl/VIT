using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LocalWatch
{
    partial class StarChart
    {
        const int CellSize=5;
        readonly Dictionary<long,List<Star>> cells=new Dictionary<long,List<Star>>();
        readonly Dictionary<string,FormattedText> textCache=new Dictionary<string,FormattedText>();
        readonly StreamGeometry network=new StreamGeometry();
        readonly StreamGeometry crossRegion=new StreamGeometry();
        readonly HashSet<int> worldPorts=new HashSet<int>();
        static readonly string[] worldDarkDots={"#91EBDA","#FFBC77","#BAA4FF"},worldLightDots={"#007560","#B34A00","#6445AE"};
        readonly Dictionary<int,StreamGeometry> dots=new Dictionary<int,StreamGeometry>();
        readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();
        double targetZoom;
        Point anchor;
        Star hovered;
        static long Key(int i,int j){return ((long)i<<32)+(uint)j;}
        static int Cell(double value){return (int)Math.Floor(value/CellSize);}
        readonly List<Star> hubs=new List<Star>();
        IEnumerable<Star> Overview()
        {
            foreach(var a in hubs)if(Inside(P(a),10))yield return a;
            foreach(var id in Special()){
                Star a;if(map.Stars.TryGetValue(id,out a)&&a.Gates.Length<7&&OnMap(a))yield return a;
            }
        }
        HashSet<int> Special()
        {
            var ids=new HashSet<int>(Risk);ids.UnionWith(Hits.Keys);ids.UnionWith(Local.Keys);
            if(Home!=null)ids.Add(Home.Id);if(Selected!=null)ids.Add(Selected.Id);
            return ids;
        }
        void PrepareWorld()
        {
            using(var roads=network.Open())
            using(var crossings=crossRegion.Open())
            {
                foreach(var a in nodes){
                    if(a.Gates.Length>=7)hubs.Add(a);
                    var key=Key(Cell(a.X),Cell(a.Y));
                    List<Star> group;
                    if(!cells.TryGetValue(key,out group))cells.Add(key,group=new List<Star>());
                    group.Add(a);
                    var p=new Point(a.X,a.Y);
                    foreach(int id in a.Gates){
                        Star b;if(id<=a.Id||!map.Stars.TryGetValue(id,out b)||!b.Plotted)continue;
                        var path=roads;
                        if(a.Region!=b.Region){path=crossings;worldPorts.Add(a.Id);worldPorts.Add(id);}
                        path.BeginFigure(p,false,false);path.LineTo(new Point(b.X,b.Y),true,false);
                    }
                }
            }
            network.Freeze();crossRegion.Freeze();
            // World security colours are independent of faction and regional map palettes.
            foreach(var batch in System.Linq.Enumerable.GroupBy(nodes,s=>s.Security>=.45?0:s.Security>0?1:2)){
                var geometry=new StreamGeometry();
                using(var layer=geometry.Open())foreach(var a in batch){
                    layer.BeginFigure(new Point(a.X,a.Y),false,false);
                    layer.LineTo(new Point(a.X+.0001,a.Y),true,false);
                }
                geometry.Freeze();dots.Add(batch.Key,geometry);
            }
        }
        IEnumerable<Star> InBox(double cx,double cy,double rx,double ry)
        {
            int minX=Cell(cx-rx),maxX=Cell(cx+rx),minY=Cell(cy-ry),maxY=Cell(cy+ry);
            if((maxX-minX+1.0)*(maxY-minY+1)>cells.Count*2){
                foreach(var a in nodes)if(Math.Abs(a.X-cx)<=rx && Math.Abs(a.Y-cy)<=ry)yield return a;
                yield break;
            }
            for(int i=minX;i<=maxX;i++)for(int j=minY;j<=maxY;j++){
                List<Star> group;if(!cells.TryGetValue(Key(i,j),out group))continue;
                foreach(var a in group)if(Math.Abs(a.X-cx)<=rx&&Math.Abs(a.Y-cy)<=ry)yield return a;
            }
        }
        BitmapSource overviewImage;
        bool overviewLight;
        Rect worldBounds;
        void CacheOverview()
        {
            if(overviewImage!=null&&overviewLight==Themes.Current.Light)return;
            // The interface and changing overlays stay vector-based. Cache the static overview once.
            Rect bounds=Rect.Empty;
            foreach(var s in nodes)bounds.Union(new Point(s.X,s.Y));
            bounds.Inflate(bounds.Width*.035,bounds.Height*.035);
            double scale=Math.Min(14,2048/Math.Max(bounds.Width,bounds.Height));
            int width=(int)Math.Ceiling(bounds.Width*scale),height=(int)Math.Ceiling(bounds.Height*scale);
            var drawing=new DrawingVisual();
            using(var dc=drawing.RenderOpen()){
                dc.PushTransform(new MatrixTransform(scale,0,0,scale,-bounds.Left*scale,-bounds.Top*scale));
                DrawGraph(dc,4.8);
                dc.Pop();
            }
            var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            image.Render(drawing);image.Freeze();
            worldBounds=new Rect(bounds.Left,bounds.Top,width/scale,height/scale);
            overviewImage=image;overviewLight=Themes.Current.Light;
        }
        void DrawGraph(DrawingContext d,double zoom)
        {
            d.DrawGeometry(null,PenOf(zoom<=12?"#46627F":"#497DA1",(zoom<=12?.5:1.15)/zoom),network);
            bool light=Themes.Current.Light;
            d.DrawGeometry(null,PenOf(light?"#223954":zoom<=12?"#8798AD":"#DAE8F6",(zoom<=12?.78:1.55)/zoom),crossRegion);
            foreach(var batch in dots){
                string color=(light?worldLightDots:worldDarkDots)[batch.Key];
                var pen=PenOf(color,(zoom<6?2.1:zoom<=12?3.6:6)/zoom,null,true);
                d.DrawGeometry(null,pen,batch.Value);
            }
        }
        void DrawWorld(DrawingContext d)
        {
            worldCards.Clear();
            if(zoom<9)CacheOverview();
            d.PushTransform(new MatrixTransform(zoom,0,0,zoom,ActualWidth/2-x*zoom,ActualHeight/2-y*zoom));
            if(overviewImage!=null && zoom<9)d.DrawImage(overviewImage,worldBounds);
            else DrawGraph(d,zoom);
            d.Pop();
            foreach(var a in new[]{Home,Selected}){
                if(a==null||!a.Plotted)continue;
                foreach(var id in a.Gates){Star b;if(map.Stars.TryGetValue(id,out b)&&b.Plotted)d.DrawLine(a==Selected?PenOf("#FFDE69",1.5):near,P(a),P(b));}
            }
        }
        readonly List<KeyValuePair<Rect,Star>> worldCards=new List<KeyValuePair<Rect,Star>>();
        Star WorldCardAt(Point at)
        {
            foreach(var card in worldCards)if(card.Key.Contains(at))return card.Value;
            return null;
        }
        // 'taken' is also the label budget. Query real positions separately, including
        // unlabelled systems and local-count badges drawn after the name pass.
        bool WorldCardFits(Rect box,List<Rect> taken,Star covered)
        {
            if(!Inside(box.TopLeft)||!Inside(box.BottomRight))return false;
            foreach(var other in taken)if(box.IntersectsWith(other))return false;
            double cx=x+(box.Left+box.Width/2-ActualWidth/2)/zoom;
            double cy=y+(box.Top+box.Height/2-ActualHeight/2)/zoom;
            foreach(var s in InBox(cx,cy,(box.Width/2+22)/zoom,(box.Height/2+22)/zoom)){
                if(s==covered)continue;
                var p=P(s);
                double r=Risk.Contains(s.Id)?21:s==Selected||s==Home?17:Hits.ContainsKey(s.Id)||Intel.Missing.Contains(s.Id)?12:zoom<=12?2:4;
                if(box.IntersectsWith(new Rect(p.X-r,p.Y-r,2*r,2*r)))return false;
            }
            foreach(var entry in Local){
                Star s;if(!map.Stars.TryGetValue(entry.Key,out s)||!OnMap(s))continue;
                if(box.IntersectsWith(LocalBadge(P(s),ChartText(entry.Value.ToString(),12,"#FFFAFA").Width)))return false;
            }
            return true;
        }
        bool DrawWorldCard(DrawingContext d,Star a,Point p,List<Rect> taken)
        {
            int count;Hits.TryGetValue(a.Id,out count);
            bool alert=Risk.Contains(a.Id)||Intel.Missing.Contains(a.Id);
            bool marked=a==Home||a==Selected||alert||count>0||Local.ContainsKey(a.Id);
            bool port=zoom>12&&worldPorts.Contains(a.Id);
            bool solid=port||a==Selected||a==Home;
            string tint=a==Selected?"#FFDE69":a==Home?"#91EBDA":count>0||a.IsLowSec?"#FF8E99":alert?"#FFBC77":
                a.Region=="静寂谷"?"#63CBFF":a.Region=="特布特"?"#FFBC77":a.Region=="伏尔戈"?"#BAA4FF":a.Region=="长征"?"#91EBDA":a.Tint;
            var title=ChartText(a.DisplayName+(count>0?"  ×"+count:""),NameSize(marked?14:12,zoom/60),solid?"#081524":"#F3F9FF");
            double w=Math.Max(zoom>12?62:0,title.Width+14),h=Math.Max(23,title.Height+6);
            double pad=a==Selected?8:solid?5:2;
            // Place ordinary cards on the gate junction. Never cover a locator or
            // warning: attach its card with a short leader, leaving the marker live.
            int limit=zoom<=12 && a==Selected?240:marked?64:zoom>12?8:16;
            for(int i=zoom>12&&!marked?-1:0;i<limit;i++){
                double dx=0,dy=0;
                if(i>=0){
                    double gap=pad+(marked?23:6)+i/8*9;
                    int side=i%8;
                    dx=side==2||side==3?0:(side==0||side==4||side==6?1:-1)*(w/2+gap);
                    dy=side<2?0:(side==2||side==4||side==5?1:-1)*(h/2+gap);
                }
                var box=new Rect(p.X+dx-w/2,p.Y+dy-h/2,w,h);
                var bounds=Rect.Inflate(box,pad,pad);
                if(!WorldCardFits(bounds,taken,i<0?a:null))continue;
                if(i>=0){
                    var end=new Point(Math.Max(box.Left,Math.Min(box.Right,p.X)),Math.Max(box.Top,Math.Min(box.Bottom,p.Y)));
                    var delta=end-p;
                    d.DrawLine(PenOf(tint,1),p+delta*((marked?18:3)/delta.Length),end);
                }
                if(a==Selected)d.DrawRoundedRectangle(null,PenOf(tint,1),Rect.Inflate(box,6,6),8,8);
                if(solid)d.DrawRoundedRectangle(null,PenOf(a==Selected?tint:"#F3F9FF",1),Rect.Inflate(box,3,3),6,6);
                if(!solid)d.DrawRoundedRectangle(Ink("#081524"),null,box,5,5);
                d.DrawRoundedRectangle(Ink(solid?tint:"#30"+tint.Substring(1)),PenOf(tint,1),box,5,5);
                d.DrawText(title,new Point(box.X+(w-title.Width)/2,box.Y+(h-title.Height)/2-.5));
                taken.Add(bounds);worldCards.Add(new KeyValuePair<Rect,Star>(box,a));
                return true;
            }
            return false;
        }
        void DrawConstellation(DrawingContext d,IEnumerable<Star> visible)
        {
            var focus=hovered??Selected;
            if(focus==null || focus.ConstellationId==0)return;
            bool lit=hovered!=null;
            var glow=Ink(Themes.Current.Light?"#240284C7":"#265ADFFF");
            var outline=PenOf(Themes.Current.Light?"#990284C7":"#996EE7FF",lit?1.6:1);
            var link=PenOf(Themes.Current.Light?"#660284C7":"#706EE7FF",lit?2:1.25);
            foreach(var a in visible){
                if(a.ConstellationId!=focus.ConstellationId)continue;
                var p=P(a);
                foreach(int id in a.Gates){
                    Star b;
                    if(id>a.Id && map.Stars.TryGetValue(id,out b) && b.Plotted && b.ConstellationId==a.ConstellationId)
                        d.DrawLine(link,p,P(b));
                }
                if(lit){d.DrawEllipse(glow,null,p,14,14);d.DrawEllipse(glow,null,p,10,10);}
                d.DrawEllipse(null,outline,p,6,6);
            }
        }
        internal FormattedText ChartText(string value,double size,string color)
        {
            double dpi=renderDpi;
            string key=color+"|"+size+"|"+dpi+"|"+value;
            FormattedText text;
            if(!textCache.TryGetValue(key,out text)){
                if(textCache.Count>2200)textCache.Clear();
                text=new FormattedText(value,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,font,size,Ink(color),dpi);
                textCache.Add(key,text);
            }
            return text;
        }
        void ClearHover()
        {
            Cursor=System.Windows.Input.Cursors.Hand;
            if(hovered==null)return;
            hovered=null;InvalidateVisual();Pointed(null);Hover("滚轮缩放    拖动平移    点击星系查看");
        }
        void StopZoom()
        {
            if(!clock.IsRunning)return;
            CompositionTarget.Rendering-=ZoomFrame;clock.Stop();
        }
        internal double Zoom {get{return zoom;}}
        internal Point Project(Star s){return P(s);}
        public void Scale(double factor,Point? where=null)
        {
            ClearHover();anchor=where??new Point(ActualWidth/2,ActualHeight/2);
            double next=(clock.IsRunning?targetZoom:zoom)*factor;
            targetZoom=cluster==null?Math.Max(2,Math.Min(1250,next)):Math.Max(.35,Math.Min(12,next));
            if(!IsLoaded || !SystemParameters.ClientAreaAnimation){ApplyScale(targetZoom);return;}
            if(!clock.IsRunning){clock.Restart();CompositionTarget.Rendering+=ZoomFrame;}
        }
        void ZoomFrame(object sender,EventArgs e)
        {
            double dt=clock.Elapsed.TotalSeconds;clock.Restart();
            double ratio=Math.Log(targetZoom/zoom)*Math.Exp(-26*dt);
            if(Math.Abs(ratio)<.0015){StopZoom();ApplyScale(targetZoom);}
            else ApplyScale(targetZoom*Math.Exp(-ratio));
        }
        void ApplyScale(double value)
        {
            var delta=anchor-new Point(ActualWidth/2,ActualHeight/2);
            x+=delta.X*(1/zoom-1/value);y+=delta.Y*(1/zoom-1/value);
            zoom=value;InvalidateVisual();
        }
    }
}
