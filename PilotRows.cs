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
        // Same order and length as PilotTagSet.Items, so the six identity buttons stay in step with the enum.
        static readonly PilotTag[] AllTags=PilotTagSet.Items;
        static readonly string[] TagBg={"#863969","#854D0E","#991B1B","#065F46","#155E75","#7C2D12"};
        static readonly string[] TagFg={"#FFE1F4","#FEF08A","#FECACA","#A7F3D0","#CFFAFE","#FED7AA"};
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
            if(record!=null && record.ReviewStatus!="")parts.Add(record.ReviewStatus);
            string records=record!=null?record.Counters:watch==null?"":watch.Tags.RecordText;
            if(records!="")parts.Add(records);
            return String.Join("\n",parts);
        }
        string RowMeta(PilotWatch watch,CovertRecord record)
        {
            var parts=new List<string>();
            if(watch!=null && watch.Rank>0)parts.Add(watch.IsTackle?"轻拦联判":watch.Level);
            bool fire=watch!=null && watch.Firepower || record!=null && record.Firepower;
            if(fire)parts.Add("活跃隐投火力");
            string records=record!=null?record.Counters:watch==null?"":watch.Tags.RecordText;
            if(records!="")parts.Add(records);
            if(watch!=null && watch.Rank==5 && watch.Partners.Length>0)parts.Add("搭档 "+String.Join("、",watch.Partners));
            return String.Join(" · ",parts.Distinct());
        }
        double PilotRowHeight(Signal report,string name)
        {
            var watch=RowWatch(report,name);var record=RowRecord(name);
            return watch!=null && watch.Whaler || RowMeta(watch,record)!=""?54:38;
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
            double height=whaler || meta!=""?54:38;
            double fullWidth=width;
            bool hasHistory=HasHistory(watch,record) && !(report.Targets.Length==1 && watch!=null && watch.Confirmed);
            string fill=watch==null || watch.Rank==0?hasHistory?"#65316F":"":watch.Rank==5?"#71351F":watch.Rank>=4?"#7F1D2D":watch.Rank==3?"#64233D":watch.Rank==2?"#4C285F":"#493720";
            // Row background first so the identity buttons below stay readable on top of it.
            if(fill!="")d.DrawRoundedRectangle(Ink(fill),null,new Rect(at.X-3,at.Y-1,fullWidth+6,height-2),4,4);
            if(hasHistory){
                DrawHistoryMark(d,new Point(at.X+width-8,at.Y+8),watch!=null && watch.Rank>=4?"#FFD36A":"#FFE1FA",HistoryHelp(name,watch,record));
                width-=21;
            }else if(report.Targets.Length>1 && report.ShuttleRow(name)){
                d.DrawRoundedRectangle(Ink("#45454F"),null,new Rect(at.X-3,at.Y-1,width+6,18),4,4);
            }
            // A single focused contact already has a status footer.
            if(record!=null && (watch==null || report.Targets.Length>1 || watch.Interdictor!=null) && width>145){
                string status=record.ReviewStatus;
                if(status!=""){
                    var review=Note(status,status=="已核验"?"#B7CDDE":"#F4CF92",10.5,Math.Min(width*0.5,145));
                    d.DrawText(review,new Point(at.X+width-review.Width,at.Y+2));
                    width-=review.Width+6;
                }
            }
            bool favorite=IsFavorite(name);
            var text=Note(favorite?"★ "+name:name,favorite?"#FFE081":hasHistory?"#FFF4FF":"#93DBFF",13,Math.Max(20,width));
            var hit=new Rect(at.X,at.Y,Math.Min(Math.Max(20,width),text.Width),18);
            d.DrawText(text,at);
            d.DrawLine(PenOf("#7893DBFF",1),hit.BottomLeft,hit.BottomRight);
            PilotLinks.Add(Tuple.Create(hit,name));
            // Six independent identity buttons on their own line: no overlap with the name or each other.
            var activeTags=GetTag(name);
            const double gap=2;
            double buttonWidth=(fullWidth-gap*(AllTags.Length-1))/AllTags.Length;
            double x=at.X;
            for(int i=0;i<AllTags.Length;i++){
                double w=i==AllTags.Length-1?at.X+fullWidth-x:buttonWidth;
                var seg=new Rect(x,at.Y+19,w,16);
                bool active=(activeTags&AllTags[i])!=0;
                d.DrawRoundedRectangle(Ink(active?TagBg[i]:"#18181C"),PenOf(active?TagFg[i]:"#3F3F46",0.8),seg,3,3);
                var lbl=Note(TagName(AllTags[i]),active?TagFg[i]:"#A1A1AA",10,w-4);
                d.DrawText(lbl,new Point(x+Math.Max(2,(w-lbl.Width)/2),seg.Y+1));
                TagButtons.Add(Tuple.Create(seg,name,AllTags[i]));
                if(AllTags[i]==PilotTag.Dropper)MarkButtons.Add(Tuple.Create(seg,name));
                x+=w+gap;
            }
            if(height>38){
                double labelX=at.X;
                if(whaler){
                    var badge=new Rect(labelX,at.Y+38,80,14);
                    d.DrawRoundedRectangle(Ink("#8F291D"),PenOf("#E7A43B",0.8),badge,3,3);
                    var label=Note("自动捕鲸提示","#FFD36A",10.5,74);
                    d.DrawText(label,new Point(labelX+5,at.Y+37));labelX+=85;
                }
                if(meta!="")d.DrawText(Note(meta,"#F5C67A",10.5,Math.Max(20,at.X+fullWidth-labelX)),new Point(labelX,at.Y+38));
            }
            return height;
        }
    }
}
