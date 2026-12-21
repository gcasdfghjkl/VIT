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
        readonly Dictionary<string,StreamGeometry> dots=new Dictionary<string,StreamGeometry>();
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
                        roads.BeginFigure(p,false,false);roads.LineTo(new Point(b.X,b.Y),true,false);
                    }
                }
            }
            network.Freeze();
            foreach(var batch in System.Linq.Enumerable.GroupBy(nodes,s=>s.Tint)){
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
        ThemePalette overviewTheme;
        Rect worldBounds;
        void CacheOverview()
        {
            if(overviewImage!=null && overviewTheme==Themes.Current)return;
            // The interface and changing overlays stay vector-based. Cache the static overview once.
            Rect bounds=Rect.Empty;
            foreach(var s in nodes)bounds.Union(new Point(s.X,s.Y));
            bounds.Inflate(1,1);
            double scale=Math.Min(14,2048/Math.Max(bounds.Width,bounds.Height));
            int width=(int)Math.Ceiling(bounds.Width*scale),height=(int)Math.Ceiling(bounds.Height*scale);
            var drawing=new DrawingVisual();
            using(var dc=drawing.RenderOpen()){
                dc.PushTransform(new MatrixTransform(scale,0,0,scale,-bounds.Left*scale,-bounds.Top*scale));
                DrawGraph(dc,5.25);
                dc.Pop();
            }
            var image=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            image.Render(drawing);image.Freeze();
            worldBounds=new Rect(bounds.Left,bounds.Top,width/scale,height/scale);
            overviewImage=image;
            overviewTheme=Themes.Current;
        }
        void DrawGraph(DrawingContext d,double zoom)
        {
            d.DrawGeometry(null,PenOf(zoom<12?dim.Brush:line.Brush,(zoom<12?.6:.9)/zoom),network);
            foreach(var batch in dots){
                // Star.Tint encodes the faction/region classification from map data.
                // Retain those identity colors in both the cached and vector world map.
                var pen=PenOf(batch.Key,(zoom<6?2.25:zoom<16?3.6:6)/zoom,null,true);
                d.DrawGeometry(null,pen,batch.Value);
            }
        }
        void DrawWorld(DrawingContext d)
        {
            // ApplyTheme invalidates the bitmap. Recreate it while already in world view.
            if(zoom<9)CacheOverview();
            d.PushTransform(new MatrixTransform(zoom,0,0,zoom,ActualWidth/2-x*zoom,ActualHeight/2-y*zoom));
            if(overviewImage!=null && zoom<9)d.DrawImage(overviewImage,worldBounds);
            else DrawGraph(d,zoom);
            d.Pop();
            foreach(var a in new[]{Home,Selected}){
                if(a==null||!a.Plotted)continue;
                foreach(var id in a.Gates){Star b;if(map.Stars.TryGetValue(id,out b)&&b.Plotted)d.DrawLine(near,P(a),P(b));}
            }
        }
        void DrawConstellation(DrawingContext d,IEnumerable<Star> visible)
        {
            var focus=hovered??Selected;
            if(focus==null || focus.ConstellationId==0)return;
            bool lit=hovered!=null;
            var glow=Ink(WithAlpha(Themes.Current.Focus,0x26));
            var outline=PenOf(WithAlpha(Themes.Current.Focus,0x99),lit?1.6:1);
            var link=PenOf(WithAlpha(Themes.Current.Focus,0x70),lit?2:1.25);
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
