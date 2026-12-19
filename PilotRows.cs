using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace LocalWatch
{
    partial class StarChart
    {
        internal Func<string,bool> IsFavorite=name=>false;
        internal Action<string> ToggleFavorite;
        static readonly PilotTag[] AllTags={PilotTag.Dropper,PilotTag.Solo,PilotTag.Gang,PilotTag.Harmless};
        static readonly string[] TagLabels={"投子","单浪","小队","无威胁"};
        static readonly double[] TagWidths={34,34,34,44};
        static readonly string[] TagBg={"#863969","#854D0E","#991B1B","#065F46"};
        static readonly string[] TagFg={"#FFE1F4","#FEF08A","#FECACA","#A7F3D0"};
        // Match the report and the entire pilot ID, not the first watch for this system.
        internal PilotWatch RowHistory(Signal report,string name)
        {
            if(report.Targets.Length<2 || String.IsNullOrWhiteSpace(name))return null;
            return Intel.Watches.FirstOrDefault(w=>w.Latest==report && w.HasCovertHistory &&
                String.Equals(w.Name,name,StringComparison.OrdinalIgnoreCase));
        }
        void DrawHistoryMark(DrawingContext d,Point center,string color,string help)
        {
            d.DrawEllipse(null,PenOf(color,1),center,7,7);
            var question=Note("?",color,11,14);
            d.DrawText(question,new Point(center.X-question.Width/2,center.Y-question.Height/2));
            HistoryMarks.Add(Tuple.Create(new Rect(center.X-10,center.Y-9,20,18),help));
        }
        void DrawPilot(DrawingContext d,Signal report,string name,Point at,double width)
        {
            double barWidth=146;
            double barX=at.X+width-barWidth;
            var bar=new Rect(barX,at.Y-1,barWidth,18);
            d.DrawRoundedRectangle(Ink("#18181C"),PenOf("#3F3F46",0.8),bar,3,3);
            var activeTag=GetTag(name);
            double x=barX;
            var divider=PenOf("#2E2E36",0.8);
            for(int i=0;i<AllTags.Length;i++){
                double w=TagWidths[i];
                var seg=new Rect(x,bar.Y,w,bar.Height);
                bool active=activeTag==AllTags[i];
                if(active)d.DrawRoundedRectangle(Ink(TagBg[i]),null,new Rect(seg.X+0.5,seg.Y+0.5,seg.Width-1,seg.Height-1),2.5,2.5);
                if(i>0)d.DrawLine(divider,new Point(x,bar.Y+2),new Point(x,bar.Bottom-2));
                var lbl=Note(TagLabels[i],active?TagFg[i]:"#A1A1AA",11,w-2);
                d.DrawText(lbl,new Point(x+Math.Max(1,(w-lbl.Width)/2),bar.Y+1.5));
                TagButtons.Add(Tuple.Create(seg,name,AllTags[i]));
                if(AllTags[i]==PilotTag.Dropper)MarkButtons.Add(Tuple.Create(seg,name));
                x+=w;
            }
            width-=barWidth+7;
            var history=RowHistory(report,name);
            if(history!=null){
                d.DrawRoundedRectangle(Ink("#65316F"),null,new Rect(at.X-3,at.Y-1,width+6,18),4,4);
                DrawHistoryMark(d,new Point(at.X+width-8,at.Y+8),"#FFE1FA",name+" · "+history.Level+"\n"+history.Help);
                width-=21;
            }else if(report.Targets.Length>1 && report.ShuttleRow(name)){
                d.DrawRoundedRectangle(Ink("#45454F"),null,new Rect(at.X-3,at.Y-1,width+6,18),4,4);
            }
            bool favorite=IsFavorite(name);
            var text=Note(favorite?"★ "+name:name,favorite?"#FFE081":history==null?"#93DBFF":"#FFF4FF",13,Math.Max(20,width));
            var hit=new Rect(at.X,at.Y,Math.Min(Math.Max(20,width),text.Width),18);
            d.DrawText(text,at);
            d.DrawLine(PenOf("#7893DBFF",1),hit.BottomLeft,hit.BottomRight);
            PilotLinks.Add(Tuple.Create(hit,name));
        }
    }
}
