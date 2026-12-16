// Offline layout pass. Build with the same source set as Tests, with this entry point.
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Collections.Generic;
using System.Globalization;
namespace LocalWatch {
partial class StarChart {
    public Star[] PlanningNodes {get{return cluster;}}
    public Point PlanningSlot(Star a){return atlasSlots[a.Id];}
}
class PlanProjection {
    struct Edge {public int a,b;}
    static Edge[] edges;
    static int[] slot;
    static double[] x,y;
    static double[,] costs;
    static List<int>[] incident;
    static int[] mark;
    static int step;
    static bool Cross(Edge p,Edge q){
        int a=slot[p.a],b=slot[p.b],c=slot[q.a],d=slot[q.b];
        if(a==c||a==d||b==c||b==d)return false;
        double u=(x[b]-x[a])*(y[c]-y[a])-(y[b]-y[a])*(x[c]-x[a]);
        double v=(x[b]-x[a])*(y[d]-y[a])-(y[b]-y[a])*(x[d]-x[a]);
        if(u*v>=-1e-8)return false;
        double w=(x[d]-x[c])*(y[a]-y[c])-(y[d]-y[c])*(x[a]-x[c]);
        double z=(x[d]-x[c])*(y[b]-y[c])-(y[d]-y[c])*(x[b]-x[c]);
        return w*z< -1e-8;
    }
    static int Crossings(){
        int total=0;
        for(int i=0;i<edges.Length;i++)for(int j=0;j<i;j++)if(Cross(edges[i],edges[j]))total++;
        return total;
    }
    static double Score(int a,int b,double weight){
        step++;
        double value=0;
        for(int k=0;k<2;k++)foreach(int i in incident[k==0?a:b]){
            if(mark[i]==step)continue;
            mark[i]=step;
            var e=edges[i];
            value+=costs[slot[e.a],slot[e.b]];
            for(int j=0;j<edges.Length;j++)if(mark[j]!=step&&Cross(e,edges[j]))value+=weight;
        }
        return value;
    }
    static void Swap(int a,int b){int t=slot[a];slot[a]=slot[b];slot[b]=t;}
    [STAThread] public static void Main(){
        var m=new Universe();var chart=new StarChart(m);
        chart.Pointed=s=>{};chart.FitProjection(m.Find("4-HWWF"),false);
        var nodes=chart.PlanningNodes;int n=nodes.Length;
        var pts=nodes.Select(chart.PlanningSlot).ToList();
        for(int r=-7;r<=7;r++)for(int c=-9-(Math.Abs(r)%2);c<=9;c++){
            var p=new Point((c+(Math.Abs(r)%2)*.5)/9.55,r/7.5);
            if(p.X*p.X+p.Y*p.Y<=1.02*1.02&&!pts.Contains(p))pts.Add(p);
        }
        int count=pts.Count;
        x=pts.Select(p=>p.X*9.55).ToArray();y=pts.Select(p=>p.Y*5.1).ToArray();
        var bands=pts.Select(p=>Math.Sqrt(p.X*p.X+p.Y*p.Y)).Select(r=>r==0?-1:r<=.68?0:r<=.9?1:2).ToArray();
        slot=Enumerable.Range(0,count).ToArray();
        incident=slot.Select(i=>new List<int>()).ToArray();
        var links=new List<Edge>();
        for(int i=0;i<n;i++)for(int j=0;j<i;j++)if(nodes[i].Gates.Contains(nodes[j].Id)){
            incident[i].Add(links.Count);incident[j].Add(links.Count);links.Add(new Edge{a=i,b=j});
        }
        edges=links.ToArray();mark=new int[edges.Length];costs=new double[count,count];
        for(int i=0;i<count;i++)for(int j=0;j<i;j++){
            double dx=x[j]-x[i],dy=y[j]-y[i],len=Math.Sqrt(dx*dx+dy*dy);
            double cost=len*1.35+len*len*.21;
            for(int k=0;k<count;k++)if(k!=i&&k!=j){
                double px=x[k]-x[i],py=y[k]-y[i],proj=(px*dx+py*dy)/len;
                if(proj<0||proj>len)continue;
                double off=Math.Abs(dx*py-dy*px)/len;
                if(off<.26)cost+=15*(1-off/.26);
                else if(off<.38)cost+=.6;
            }
            costs[i,j]=costs[j,i]=cost;
        }
        Console.WriteLine("before "+Crossings()+" edges "+edges.Length);
        var rand=new Random(427);
        var candidates=slot.Select(i=>slot.Where(j=>i!=j&&bands[i]==bands[j]).ToArray()).ToArray();
        for(int phase=0;phase<3;phase++){
            for(int iter=0;iter<120000;iter++){
                double f=iter/120000.0;
                int a=rand.Next(n);
                if(bands[a]<0)continue;
                int b=candidates[a][rand.Next(candidates[a].Length)];
                if(Math.Abs(x[slot[a]]-x[slot[b]])>3 && rand.NextDouble()<.8)continue;
                double weight=phase==0?3+f*5:9;
                double old=Score(a,b,weight);Swap(a,b);
                double delta=Score(a,b,weight)-old;
                if(delta>0&&rand.NextDouble()>=Math.Exp(-delta/((phase==0?10:3)*Math.Pow(.002,f))))Swap(a,b);
            }
            Console.WriteLine("crossings "+Crossings());
        }
        File.WriteAllLines("Projection.tsv",Enumerable.Range(0,n).Select(i=>nodes[i].Id+"\t"+pts[slot[i]].X.ToString("R",CultureInfo.InvariantCulture)+"\t"+pts[slot[i]].Y.ToString("R",CultureInfo.InvariantCulture)));
    }
}
}
