using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace LocalWatch
{
    partial class StarChart
    {
        internal Func<string,bool> IsFavorite=name=>false;
        internal Action<string> ToggleFavorite;
        static readonly PilotTag[] AllTags={PilotTag.Dropper,PilotTag.Solo,PilotTag.Gang,PilotTag.Harmless,PilotTag.Bucket};
        static readonly double[] TagWidths={28,28,28,40,40};
        static readonly double TagBarWidth=TagWidths.Sum();
        static readonly string[] TagBg={"#863969","#854D0E","#991B1B","#065F46","#155E75"};
        static readonly string[] TagFg={"#FFE1F4","#FEF08A","#FECACA","#A7F3D0","#CFFAFE"};
        // Match the report and the entire pilot ID, not the first watch for this system.
        internal PilotWatch RowHistory(Signal report,string name)
        {
            if(report.Targets.Length<2 || String.IsNullOrWhiteSpace(name))return null;
            return Intel.Watches.FirstOrDefault(w=>w.Latest==report && w.HasCovertHistory &&
                String.Equals(w.Name,name,StringComparison.OrdinalIgnoreCase));
        }
        internal PilotWatch RowWatch(Signal report,string name)
        {
            if(String.IsNullOrWhiteSpace(name))return null;
            return Intel.Watches.FirstOrDefault(w=>w.Latest==report &&
                String.Equals(w.Name,name,StringComparison.OrdinalIgnoreCase));
        }
        CovertRecord RowRecord(string name)
        {
            CovertRecord record;
            return Intel.Records!=null && !String.IsNullOrWhiteSpace(name) && Intel.Records.TryGetValue(name,out record)?record:null;
        }
        bool HasHistory(PilotWatch watch,CovertRecord record)
        {
            return watch!=null && watch.HasCovertHistory || record!=null && record.Rank>=2;
        }
        string HistoryHelp(string name,PilotWatch watch,CovertRecord record)
        {
            var parts=new List<string>{name};
            if(record!=null && record.Rank>=2)parts.Add(record.Rank>=3?"确认投子 · 本机历史身份":"疑似投子 · 本机历史身份");
            if(watch!=null && watch.HasCovertHistory)parts.Add(watch.Tags.Label+" · "+PilotWatch.HistoryHelp);
            string records=watch!=null && watch.Tags.RecordText!=""?watch.Tags.RecordText:record==null?"":record.Tags.RecordText;
            if(records!="")parts.Add(records);
            return String.Join("\n",parts);
        }
        string RowMeta(PilotWatch watch,CovertRecord record)
        {
            var parts=new List<string>();
            if(watch!=null && watch.Rank>0)parts.Add(watch.IsTackle?"轻拦联判":watch.Level);
            bool fire=watch!=null && watch.Firepower || record!=null && record.Firepower;
            if(fire)parts.Add("活跃隐投火力");
            string records=watch!=null && watch.Tags.RecordText!=""?watch.Tags.RecordText:record==null?"":record.Tags.RecordText;
            if(records!="")parts.Add(records);
            if(watch!=null && watch.Rank==5 && watch.Partners.Length>0)parts.Add("搭档 "+String.Join("、",watch.Partners));
            return String.Join(" · ",parts.Distinct());
        }
        double PilotRowHeight(Signal report,string name)
        {
            var watch=RowWatch(report,name);var record=RowRecord(name);
            return watch!=null && watch.Whaler || RowMeta(watch,record)!=""?34:20;
        }
        void DrawHistoryMark(DrawingContext d,Point center,string color,string help)
        {
            d.DrawEllipse(null,PenOf(color,1),center,7,7);
            var question=Note("?",color,11,14);
            d.DrawText(question,new Point(center.X-question.Width/2,center.Y-question.Height/2));
            HistoryMarks.Add(Tuple.Create(new Rect(center.X-10,center.Y-9,20,18),help));
        }
        double DrawPilot(DrawingContext d,Signal report,string name,Point at,double width)
        {
            var watch=RowWatch(report,name);var record=RowRecord(name);
            string meta=RowMeta(watch,record);
            bool whaler=watch!=null && watch.Whaler;
            double height=whaler || meta!=""?34:20;
            double barWidth=TagBarWidth;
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
                var lbl=Note(TagName(AllTags[i]),active?TagFg[i]:"#A1A1AA",11,w-2);
                d.DrawText(lbl,new Point(x+Math.Max(1,(w-lbl.Width)/2),bar.Y+1.5));
                TagButtons.Add(Tuple.Create(seg,name,AllTags[i]));
                if(AllTags[i]==PilotTag.Dropper)MarkButtons.Add(Tuple.Create(seg,name));
                x+=w;
            }
            double fullWidth=width;
            width-=barWidth+7;
            bool hasHistory=HasHistory(watch,record) && !(report.Targets.Length==1 && watch!=null && watch.Confirmed);
            string fill=watch==null || watch.Rank==0?hasHistory?"#65316F":"":watch.Rank==5?"#71351F":watch.Rank>=4?"#7F1D2D":watch.Rank==3?"#64233D":watch.Rank==2?"#4C285F":"#493720";
            if(fill!="")d.DrawRoundedRectangle(Ink(fill),null,new Rect(at.X-3,at.Y-1,width+6,height-2),4,4);
            if(hasHistory){
                DrawHistoryMark(d,new Point(at.X+width-8,at.Y+8),watch!=null && watch.Rank>=4?"#FFD36A":"#FFE1FA",HistoryHelp(name,watch,record));
                width-=21;
            }else if(report.Targets.Length>1 && report.ShuttleRow(name)){
                d.DrawRoundedRectangle(Ink("#45454F"),null,new Rect(at.X-3,at.Y-1,width+6,18),4,4);
            }
            bool favorite=IsFavorite(name);
            var text=Note(favorite?"★ "+name:name,favorite?"#FFE081":hasHistory?"#FFF4FF":"#93DBFF",13,Math.Max(20,width));
            var hit=new Rect(at.X,at.Y,Math.Min(Math.Max(20,width),text.Width),18);
            d.DrawText(text,at);
            d.DrawLine(PenOf("#7893DBFF",1),hit.BottomLeft,hit.BottomRight);
            PilotLinks.Add(Tuple.Create(hit,name));
            if(height>20){
                double labelX=at.X;
                if(whaler){
                    var badge=new Rect(labelX,at.Y+18,49,14);
                    d.DrawRoundedRectangle(Ink("#8F291D"),PenOf("#E7A43B",0.8),badge,3,3);
                    var label=Note("捕鲸者","#FFD36A",10.5,45);
                    d.DrawText(label,new Point(labelX+4,at.Y+17));labelX+=54;
                }
                if(meta!="")d.DrawText(Note(meta,"#F5C67A",10.5,Math.Max(20,at.X+fullWidth-labelX)),new Point(labelX,at.Y+18));
            }
            return height;
        }
    }
}
