using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Linq;

namespace LocalWatch
{
    partial class StarChart
    {
        const int CellSize=5;
        readonly Dictionary<long,List<Star>> cells=new Dictionary<long,List<Star>>();
        readonly Dictionary<string,FormattedText> textCache=new Dictionary<string,FormattedText>();
        readonly List<Tuple<Star,Star>> worldGates=new List<Tuple<Star,Star>>();
        readonly HashSet<int> worldPorts=new HashSet<int>();
        static readonly string[] worldDark={"#91EBDA","#FFBC77","#BAA4FF"},worldLight={"#007560","#B34A00","#6445AE"};
        readonly System.Diagnostics.Stopwatch clock=new System.Diagnostics.Stopwatch();
        double targetZoom;
        Point anchor;
        Star hovered;
        static long Key(int i,int j){return ((long)i<<32)+(uint)j;}
        static int Cell(double value){return (int)Math.Floor(value/CellSize);}
        void PrepareWorld()
        {
            foreach(var a in nodes){
                var key=Key(Cell(a.X),Cell(a.Y));
                List<Star> group;
                if(!cells.TryGetValue(key,out group))cells.Add(key,group=new List<Star>());
                group.Add(a);
                foreach(int id in a.Gates){
                    Star b;if(id<=a.Id||!map.Stars.TryGetValue(id,out b)||!b.Plotted)continue;
                    if(a.Region!=b.Region){worldPorts.Add(a.Id);worldPorts.Add(id);}
                    worldGates.Add(Tuple.Create(a,b));
                }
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
        Rect worldBounds=Rect.Empty;
        void CacheOverview()
        {
            if(!worldBounds.IsEmpty)return;
            foreach(var a in nodes)worldBounds.Union(new Point(a.X,a.Y));
            worldBounds.Inflate(worldBounds.Width*.035,worldBounds.Height*.035);
        }
        Point RawWorldPoint(Star a){return new Point((a.X-x)*zoom+ActualWidth/2,(a.Y-y)*zoom+ActualHeight/2);}
        readonly Dictionary<int,Rect> worldCards=new Dictionary<int,Rect>();
        readonly HashSet<int> worldNames=new HashSet<int>();
        readonly List<Star> worldDetails=new List<Star>();
        readonly StreamGeometry[] worldLayers=new StreamGeometry[5]; // gates, borders, three security bands
        HashSet<int> worldEvents=new HashSet<int>();
        double worldX,worldY,worldW,worldH,worldZoom,worldDpi;
        Star worldHome,worldSelected;
        Typeface worldFont;
        internal Rect WorldCard(Star a)
        {
            Rect box;return worldCards.TryGetValue(a.Id,out box)?box:Rect.Empty;
        }
        Point WorldPoint(Star a)
        {
            if(worldX!=x || worldY!=y || worldZoom!=zoom || worldW!=ActualWidth || worldH!=ActualHeight)return RawWorldPoint(a);
            Rect box=WorldCard(a);
            return box.IsEmpty?RawWorldPoint(a):AtlasCenter(box);
        }
        Star WorldCardAt(Point at)
        {
            Star result=null;double best=16;
            foreach(var pair in worldCards){
                if(pair.Value.Contains(at))return map.Stars[pair.Key];
                double distance=(AtlasCenter(pair.Value)-at).LengthSquared;
                if(distance<best){best=distance;result=map.Stars[pair.Key];}
            }
            return result;
        }
        // Occupancy is measured in micro-card slots. A name consumes a contiguous
        // block of the same slots; it never has a second symbol underneath it.
        sealed class WorldGrid
        {
            readonly int cols,rows;
            readonly double dx,dy;
            readonly bool[] used;
            int spare;
            internal WorldGrid(double width,double height,double step,int count)
            {
                dx=step;dy=step*.6;
                cols=(int)(width/dx);rows=(int)(height/dy);used=new bool[cols*rows];
                spare=used.Length-count;
            }
            internal Rect Place(Point p,double w,double h,double top,int limit=-1)
            {
                if(limit<0)limit=Math.Max(cols,rows);
                int nx=(int)Math.Ceiling(w/dx),ny=(int)Math.Ceiling((h+top)/dy);
                // Always keep a slot for every other visible star, even during an alert burst.
                if(nx>cols || ny>rows || nx*ny-1>spare)return Rect.Empty;
                int ox=Math.Max(0,Math.Min(cols-nx,(int)Math.Round(p.X/dx-nx*.5)));
                int oy=Math.Max(0,Math.Min(rows-ny,(int)Math.Round((p.Y-top*.5)/dy-ny*.5)));
                for(int r=0;r<=limit;r++){
                    for(int j=Math.Max(0,oy-r);j<=Math.Min(rows-ny,oy+r);j++){
                        int stride=Math.Abs(j-oy)==r?1:2*r;
                        for(int i=ox-r;i<=ox+r;i+=stride){
                            if(i<0 || i+nx>cols || used[j*cols+i])continue;
                            bool free=true;
                            for(int v=j;free && v<j+ny;v++)for(int u=i;u<i+nx;u++)if(used[v*cols+u]){free=false;break;}
                            if(!free)continue;
                            for(int v=j;v<j+ny;v++)for(int u=i;u<i+nx;u++)used[v*cols+u]=true;
                            spare-=nx*ny-1;
                            return new Rect((i+nx*.5)*dx-w/2,(j+ny*.5)*dy+(top-h)/2,w,h);
                        }
                    }
                }
                return Rect.Empty;
            }
        }
        static int WorldBand(Star a){return a.Security>=.45?0:a.Security>0?1:2;}
        void ArrangeWorld()
        {
            var visible=InBox(x,y,ActualWidth/(2*zoom),ActualHeight/(2*zoom)).ToList();
            var events=new HashSet<int>(visible.Where(HasAtlasEvent).Select(a=>a.Id));
            if(worldX==x && worldY==y && worldZoom==zoom && worldW==ActualWidth && worldH==ActualHeight &&
               worldFont==font && worldDpi==renderDpi && worldHome==Home && worldSelected==Selected && worldEvents.SetEquals(events))return;
            worldX=x;worldY=y;worldZoom=zoom;worldW=ActualWidth;worldH=ActualHeight;
            worldFont=font;worldDpi=renderDpi;worldHome=Home;worldSelected=Selected;worldEvents=events;
            worldCards.Clear();worldNames.Clear();worldDetails.Clear();
            double step=Math.Min(zoom<=12?5:8,Math.Max(2,zoom*1.05));
            while(Math.Floor(ActualWidth/step)*Math.Floor(ActualHeight/(step*.6))<visible.Count)step*=.8;
            var grid=new WorldGrid(ActualWidth,ActualHeight,step,visible.Count);
            var mini=new List<Star>();
            var neighbors=Selected==null?new HashSet<int>():new HashSet<int>(Selected.Gates);
            var priority=visible.Where(a=>a==Selected || a==Home || events.Contains(a.Id)).OrderByDescending(a=>a==Selected?2:a==Home?1:0);
            var rest=visible.Where(a=>a!=Selected && a!=Home && !events.Contains(a.Id));
            if(zoom>12)rest=rest.OrderByDescending(a=>neighbors.Contains(a.Id)).ThenByDescending(a=>a.Gates.Length);
            foreach(var a in priority.Concat(rest)){
                bool alert=events.Contains(a.Id),focus=a==Home || a==Selected;
                var p=RawWorldPoint(a);Rect box=Rect.Empty;
                if(zoom>12 && (focus || alert || worldNames.Count<160)){
                    var title=ChartText(a.DisplayName,NameSize(14,zoom/60),"#F3F9FF");
                    box=grid.Place(p,Math.Max(62,title.Width+16+(alert?26:0))+8,title.Height+16,alert?10:0,focus?16:alert?8:neighbors.Contains(a.Id)?5:2);
                    if(!box.IsEmpty){box.Inflate(-4,-4);worldNames.Add(a.Id);}
                }
                if(box.IsEmpty && (alert || focus)){
                    box=grid.Place(p,alert?58:22,20,alert?10:0,24);
                    if(!box.IsEmpty)box.Inflate(-4,-4);
                }
                if(box.IsEmpty){mini.Add(a);continue;}
                worldCards.Add(a.Id,box);worldDetails.Add(a);
            }
            for(int i=0;i<worldLayers.Length;i++)worldLayers[i]=new StreamGeometry();
            using(var high=worldLayers[2].Open())using(var low=worldLayers[3].Open())using(var nul=worldLayers[4].Open()){
                var bands=new[]{high,low,nul};
                foreach(var a in mini){
                    var box=grid.Place(RawWorldPoint(a),step*.8,step*.4,0);
                    worldCards.Add(a.Id,box);
                    var layer=bands[WorldBand(a)];
                    layer.BeginFigure(box.TopLeft,true,true);layer.LineTo(box.TopRight,true,false);
                    layer.LineTo(box.BottomRight,true,false);layer.LineTo(box.BottomLeft,true,false);
                }
            }
            using(var gates=worldLayers[0].Open())using(var borders=worldLayers[1].Open()){
                foreach(var pair in worldGates){
                    Star a=pair.Item1,b=pair.Item2;
                    Point p=WorldPoint(a),q=WorldPoint(b);
                    if(Math.Max(p.X,q.X)<0 || Math.Max(p.Y,q.Y)<0 || Math.Min(p.X,q.X)>ActualWidth || Math.Min(p.Y,q.Y)>ActualHeight)continue;
                    var path=a.Region==b.Region?gates:borders;
                    path.BeginFigure(p,false,false);path.LineTo(q,true,false);
                }
            }
            foreach(var layer in worldLayers)layer.Freeze();
        }
        void DrawWorld(DrawingContext d)
        {
            ArrangeWorld();
            bool light=Themes.Current.Light;
            var colors=light?worldLight:worldDark;
            d.DrawGeometry(null,PenOf(zoom<=12?"#8046627F":"#497DA1",zoom<=12?.5:1.15),worldLayers[0]);
            d.DrawGeometry(null,PenOf(light?"#223954":zoom<=12?"#8798AD":"#DAE8F6",zoom<=12?.78:1.55),worldLayers[1]);
            var focus=hovered??Selected;
            if(nearby && zoom>12 && focus!=null && focus.ConstellationId!=0){
                var link=PenOf(light?"#990284C7":"#996EE7FF",2);
                foreach(var id in worldCards.Keys){
                    var a=map.Stars[id];if(a.ConstellationId!=focus.ConstellationId)continue;
                    foreach(int gate in a.Gates){
                        Star b;if(gate>id && map.Stars.TryGetValue(gate,out b) && b.Plotted && b.ConstellationId==a.ConstellationId)
                            d.DrawLine(link,WorldPoint(a),WorldPoint(b));
                    }
                }
            }
            foreach(var a in new[]{Home,Selected}.Distinct()){
                if(a==null||!a.Plotted)continue;
                foreach(var id in a.Gates){Star b;if(map.Stars.TryGetValue(id,out b)&&b.Plotted)d.DrawLine(a==Selected?PenOf("#FFDE69",1.5):near,WorldPoint(a),WorldPoint(b));}
            }
            DrawNavigation(d);
            for(int i=0;i<3;i++)d.DrawGeometry(Ink(colors[i]),null,worldLayers[i+2]);
            foreach(var a in worldDetails)DrawWorldCard(d,a,worldCards[a.Id],worldNames.Contains(a.Id),colors[WorldBand(a)],zoom>12 && worldPorts.Contains(a.Id));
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
        internal Point Project(Star s){return cluster==null?RawWorldPoint(s):P(s);}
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
