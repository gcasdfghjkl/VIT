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
        internal int RingGateBendCount {get;private set;}
        internal int MaxRingGateBends {get;private set;}
        internal double MaxRingGateTurnDegrees {get;private set;}

        void DrawRingGate(DrawingContext d,Pen pen,Star a,Star b)
        {
            if(a.Id>b.Id){var swap=a;a=b;b=swap;}
            if(ringMembers!=cluster || ringWidth!=ActualWidth || ringHeight!=ActualHeight || ringZoom!=zoom){
                ringMembers=cluster;ringWidth=ActualWidth;ringHeight=ActualHeight;ringZoom=zoom;
                ringRoutes.Clear();StraightRingGateCount=0;
                RingGateBendCount=MaxRingGateBends=0;MaxRingGateTurnDegrees=0;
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
                else{
                    RingGateBendCount+=offsets.Length;
                    MaxRingGateBends=Math.Max(MaxRingGateBends,offsets.Length);
                    MaxRingGateTurnDegrees=Math.Max(MaxRingGateTurnDegrees,
                        Math.Abs(Vector.AngleBetween(offsets[0],end-start-offsets[0])));
                }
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
            Vector axis=end-start;
            bool ambiguous=false;
            for(int i=0;i<ringCards.Length;i++){
                var other=cluster[i];
                if(other==a || other==b)continue;
                var box=ringCards[i];
                if(!RingHits(start,end,box))continue;
                // A long straight run remains traceable under the edge of an
                // opaque plate. Don't let it appear to join a real neighbour
                // or pass through the centre as if it were two separate gates.
                if(axis.Length>=3*box.Width && !RingHits(start,end,RingCore(a,b,other,box)))continue;
                ambiguous=true;break;
            }
            if(!ambiguous)return ringDirect;

            // Search both sides for a single shallow turn. Never chain bends
            // along card corners: if the corridor is too tight, go underneath.
            Vector normal=new Vector(-axis.Y,axis.X),best=new Vector();
            double limit=45;
            for(int step=1;step<=16;step++){
                double height=step/80.0;
                // The midpoint has the smallest turn at this lateral distance.
                if(2*Math.Atan(2*height)*180/Math.PI>=limit)break;
                for(int quarter=1;quarter<=3;quarter++)for(int side=-1;side<=1;side+=2){
                    Vector bend=axis*(quarter*.25)+normal*(height*side);
                    double turn=Math.Abs(Vector.AngleBetween(bend,axis-bend));
                    if(turn>=limit)continue;
                    Point corner=start+bend;
                    bool clear=true;
                    for(int i=0;i<ringCards.Length;i++){
                        if(cluster[i]==a || cluster[i]==b)continue;
                        var box=ringCards[i];
                        // Keep the turn visible. The straight legs may still skim
                        // unrelated plates in a tight cluster, just like a direct gate.
                        double pad=Math.Min(1.5,box.Height*.1);
                        box.Inflate(pad,pad);
                        if(!RingHits(start,corner,box) && !RingHits(corner,end,box))continue;
                        if(box.Contains(corner)){clear=false;break;}
                        box=RingCore(a,b,cluster[i],ringCards[i]);
                        box.Inflate(pad,pad);
                        if(RingHits(start,corner,box) || RingHits(corner,end,box)){clear=false;break;}
                    }
                    if(clear){best=bend;limit=turn;}
                }
            }
            return limit<45?new[]{best}:ringDirect;
        }

        static Rect RingCore(Star a,Star b,Star other,Rect box)
        {
            if(Array.IndexOf(a.Gates,other.Id)<0 && Array.IndexOf(b.Gates,other.Id)<0)
                box.Inflate(-box.Width*.3,-box.Height*.3);
            return box;
        }
    }
}
