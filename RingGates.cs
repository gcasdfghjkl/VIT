using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace LocalWatch
{
    partial class StarChart
    {
        // Routes are undirected. Store only offsets from the lower-id endpoint so
        // panning, hover highlights and the second ink pass reuse the same bends.
        readonly Dictionary<long,Vector[]> ringRoutes=new Dictionary<long,Vector[]>();
        static readonly Vector[] ringDirect=new Vector[0];
        Star[] ringMembers;
        Rect[] ringCards;
        double ringWidth,ringHeight,ringZoom;
        internal int StraightRingGateCount {get;private set;}
        internal int RoutedRingGateCount {get{return ringRoutes.Count;}}

        void DrawRingGate(DrawingContext d,Pen pen,Star a,Star b)
        {
            if(a.Id>b.Id){var swap=a;a=b;b=swap;}
            if(ringMembers!=cluster || ringWidth!=ActualWidth || ringHeight!=ActualHeight || ringZoom!=zoom){
                ringMembers=cluster;ringWidth=ActualWidth;ringHeight=ActualHeight;ringZoom=zoom;
                ringRoutes.Clear();StraightRingGateCount=0;
                ringCards=new Rect[cluster.Length];
                for(int i=0;i<cluster.Length;i++){
                    var box=AtlasCard(cluster[i]);
                    // Work in scaled layout space, excluding the viewport translation.
                    var center=layout[cluster[i].Id];
                    ringCards[i]=new Rect(center.X*zoom-box.Width/2,center.Y*zoom-box.Height/2,box.Width,box.Height);
                }
            }
            long key=((long)a.Id<<32)+b.Id;
            Vector[] offsets;
            if(!ringRoutes.TryGetValue(key,out offsets)){
                Point start=(Point)((Vector)layout[a.Id]*zoom),end=(Point)((Vector)layout[b.Id]*zoom);
                offsets=RingOffsets(a,b,start,end);
                ringRoutes.Add(key,offsets);
                if(offsets.Length==0)StraightRingGateCount++;
            }
            var origin=P(a);var previous=origin;
            foreach(var offset in offsets){
                var corner=origin+offset;
                d.DrawLine(pen,previous,corner);previous=corner;
            }
            d.DrawLine(pen,previous,P(b));
        }

        // Separating axes of a rectangle and a finite segment: x, y and the
        // segment normal. No sampling, so even short corner cuts are detected.
        static bool RingHits(Point p,Point q,Rect r)
        {
            if(Math.Max(p.X,q.X)<r.Left || Math.Min(p.X,q.X)>r.Right ||
               Math.Max(p.Y,q.Y)<r.Top || Math.Min(p.Y,q.Y)>r.Bottom)return false;
            double dx=q.X-p.X,dy=q.Y-p.Y;
            return Math.Abs((2*p.X-r.Left-r.Right)*dy-(2*p.Y-r.Top-r.Bottom)*dx)
                   <=r.Width*Math.Abs(dy)+r.Height*Math.Abs(dx);
        }

        Vector[] RingOffsets(Star a,Star b,Point start,Point end)
        {
            var offsets=ringDirect;
            List<Rect> blockers=null;
            // Solve only for cards actually hit. If a detour encounters another
            // card, add that constraint and solve again instead of routing the
            // entire atlas through an all-pairs visibility graph.
            while(true){
                int known=blockers==null?0:blockers.Count;
                for(int i=0;i<ringCards.Length;i++){
                    if(cluster[i]==a || cluster[i]==b)continue;
                    var box=ringCards[i];
                    var p=start;
                    for(int j=0;j<=offsets.Length;j++){
                        var q=j==offsets.Length?end:start+offsets[j];
                        if(RingHits(p,q,box)){
                            if(blockers==null)blockers=new List<Rect>();
                            if(!blockers.Contains(box))blockers.Add(box);
                            break;
                        }
                        p=q;
                    }
                }
                if(blockers==null || blockers.Count==known)return offsets;
                offsets=RingDetour(start,end,blockers);
            }
        }

        // Shortest visible polyline through slightly outset card corners.
        static Vector[] RingDetour(Point start,Point end,List<Rect> blockers)
        {
            var points=new List<Point>{start,end};
            foreach(var box in blockers){
                var r=box;
                double pad=Math.Min(2,Math.Min(r.Height,r.Width)*.1);
                r.Inflate(pad,pad);
                points.Add(r.TopLeft);points.Add(r.TopRight);points.Add(r.BottomLeft);points.Add(r.BottomRight);
            }
            int n=points.Count;
            var done=new bool[n];var previous=new int[n];var cost=new double[n];
            for(int i=1;i<n;i++)cost[i]=double.PositiveInfinity;
            while(true){
                int u=-1;
                for(int i=0;i<n;i++)if(!done[i] && (u<0 || cost[i]<cost[u]))u=i;
                if(u<0 || double.IsInfinity(cost[u]))return ringDirect; // Overlapping cards in a degenerate layout.
                if(u==1)break;
                done[u]=true;
                for(int v=1;v<n;v++){
                    if(done[v])continue;
                    double next=cost[u]+(points[v]-points[u]).Length;
                    if(next>=cost[v])continue;
                    bool clear=true;
                    foreach(var box in blockers)if(RingHits(points[u],points[v],box)){clear=false;break;}
                    if(clear){cost[v]=next;previous[v]=u;}
                }
            }
            var result=new List<Vector>();
            for(int i=previous[1];i!=0;i=previous[i])result.Add(points[i]-start);
            result.Reverse();return result.ToArray();
        }
    }
}
