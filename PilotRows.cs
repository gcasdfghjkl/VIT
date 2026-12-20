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
        internal readonly List<Tuple<Rect,string>> ReviewMarks=new List<Tuple<Rect,string>>();
        internal string ReviewAt(Point point)
        {
            foreach(var mark in ReviewMarks)if(mark.Item1.Contains(point))return mark.Item2;
            return null;
        }
        void DrawReviewHit(string name,string status,string label,Point at,double size,double width)
        {
            if(String.IsNullOrEmpty(status))return;
            var text=Note(label,ReviewColor(label),size,width);
            AddReviewHit(name,status,new Rect(at.X,at.Y,text.Width,text.Height));
        }
        void AddReviewHit(string name,string status,Rect hit)
        {
            var record=RowRecord(name);
            string help=record==null?status:record.ReviewHelp(status);
            ReviewMarks.Add(Tuple.Create(hit,name+"\n"+help));
        }
        static readonly PilotTag[] AllTags={PilotTag.Dropper,PilotTag.Gang,PilotTag.Harmless};
        static readonly double[] TagWidths={30,30,42};
        static readonly double TagBarWidth=TagWidths.Sum()+20;
        static readonly string[] TagBg={"#863969","#991B1B","#065F46"};
        static readonly string[] TagFg={"#FFE1F4","#FECACA","#A7F3D0"};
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
        const double TagGap=7;
        sealed class PilotLayout
        {
            internal string Name,Caption,Status,Meta,Color;
            internal PilotWatch Watch;
            internal CovertRecord Record;
            internal bool History,Whaler;
            internal FormattedText Review,Enhanced;
            internal double Reserve,PreferredWidth,Height;
        }
        PilotLayout MeasurePilot(Signal report,string name)
        {
            var watch=RowWatch(report,name);var record=RowRecord(name);
            var p=new PilotLayout{Name=name,Watch=watch,Record=record,Meta=RowMeta(watch,record),Whaler=watch!=null && watch.Whaler};
            p.Height=p.Whaler || p.Meta!=""?34:20;
            p.History=HasHistory(watch,record) && !(report.Targets.Length==1 && watch!=null && watch.Confirmed);
            // A single focused contact already has a status footer.
            p.Status=record!=null && (watch==null || report.Targets.Length>1 || watch.Interdictor!=null)?record.ReviewStatus:"";
            if(p.Status!=""){
                string label=ShortReview(p.Status,watch,record);
                p.Review=Note(label,ReviewColor(label),11,36);
            }
            if(report.Colored)p.Enhanced=Note("[增]","#67E8F9",11,26);
            bool favorite=IsFavorite(name);
            p.Caption=favorite?"★ "+name:name;
            p.Color=favorite?"#FFE081":p.History?"#FFF4FF":"#93DBFF";
            p.Reserve=TagGap+(p.History?21:0)+(p.Review==null?0:p.Review.Width+6)+(p.Enhanced==null?0:p.Enhanced.Width+6);
            p.PreferredWidth=TagBarWidth+p.Reserve+Math.Max(20,Note(p.Caption,p.Color,13,344).Width);
            return p;
        }
        internal string PilotHover(string name)
        {
            var record=RowRecord(name);
            string status=record==null?"":record.ReviewStatus;
            return name+(status==""?"":"  ·  "+status)+"  ·  左键打开 zKillboard  ·  右键"+(IsFavorite(name)?"取消":"添加")+"特别关注";
        }
        internal static string ReviewColor(string label)
        {
            return label=="疑隐投"?"#FF967A":label=="低嫌疑"?"#76E8C4":
                label=="待核验" || label=="核验中"?"#D1D5DB":"#FFD479";
        }
        internal static string ShortReview(string status,PilotWatch watch=null,CovertRecord record=null)
        {
            // Verification describes source coverage; use the existing evidence ranks for risk.
            if((watch!=null && watch.Rank>0 && !watch.IsTackle) || (record!=null && record.Rank>=2))return "疑隐投";
            if(status=="已核验")return record!=null && record.ReviewStatus==status && record.Tags.Verification==status && record.Tags.Rank<2?"低嫌疑":"待复核";
            if(status=="排队核验" || status=="等待核验")return "待核验";
            if(status.Contains("限流"))return "限流中";
            if(status.Contains("字段不全"))return "待复核";
            if(status.Contains("部分核验"))return "待复核";
            if(status.Contains("核验中"))return "核验中";
            if(status.Contains("未匹配"))return "未匹配";
            if(status.Contains("不符"))return "不匹配";
            if(status.Contains("超时"))return "已超时";
            return "未查成";
        }
        double DrawTagBar(DrawingContext d,string name,Point at,double width,double reserve)
        {
            // Only compress the bar when the name and its badges need the space.
            double scale=Math.Min(1,(width-Math.Max(68,reserve))/TagBarWidth);
            double barWidth=TagBarWidth*scale;
            var bar=new Rect(at.X+width-barWidth,at.Y-1,barWidth,18);
            d.DrawRoundedRectangle(Ink("#18181C"),PenOf("#3F3F46",0.8),bar,3,3);
            var activeTags=GetTag(name);
            double x=bar.Left;
            var divider=PenOf("#2E2E36",0.8);
            for(int i=0;i<AllTags.Length;i++){
                double w=TagWidths[i]*scale;
                var seg=new Rect(x,bar.Y,w,bar.Height);
                bool active=(activeTags&AllTags[i])!=0;
                if(active)d.DrawRoundedRectangle(Ink(TagBg[i]),null,new Rect(x+0.5,seg.Y+0.5,w-1,seg.Height-1),2.5,2.5);
                if(i>0)d.DrawLine(divider,new Point(x,bar.Y+2),new Point(x,bar.Bottom-2));
                var label=Note(TagName(AllTags[i]),active?TagFg[i]:"#A1A1AA",11*scale,w-2);
                d.DrawText(label,new Point(x+Math.Max(1,(w-label.Width)/2),bar.Y+(bar.Height-label.Height)/2));
                // Leave the divider itself outside the adjacent hit rectangles.
                var hit=new Rect(x+0.5,seg.Y,w-1,seg.Height);
                TagButtons.Add(Tuple.Create(hit,name,AllTags[i]));
                if(AllTags[i]==PilotTag.Dropper)MarkButtons.Add(Tuple.Create(hit,name));
                x+=w;
            }
            var menu=new Rect(x+0.5,bar.Y,20*scale-1,bar.Height);
            bool selected=MenuTags.Any(tag=>(activeTags&tag)!=0);
            if(selected)d.DrawRoundedRectangle(Ink("#155E75"),null,menu,2,2);
            d.DrawLine(divider,new Point(x,bar.Y+2),new Point(x,bar.Bottom-2));
            double cx=x+10*scale,cy=bar.Y+9;
            var pen=PenOf(selected?"#CFFAFE":"#D4D4D8",1.5);
            d.DrawLine(pen,new Point(cx-4*scale,cy-2),new Point(cx,cy+2));
            d.DrawLine(pen,new Point(cx,cy+2),new Point(cx+4*scale,cy-2));
            TagMenuButtons.Add(Tuple.Create(menu,name));
            return barWidth;
        }
        void DrawHistoryMark(DrawingContext d,Point center,string color,string help)
        {
            d.DrawEllipse(null,PenOf(color,1),center,7,7);
            var question=Note("?",color,11,14);
            d.DrawText(question,new Point(center.X-question.Width/2,center.Y-question.Height/2));
            HistoryMarks.Add(Tuple.Create(new Rect(center.X-10,center.Y-9,20,18),help));
        }
        double DrawPilot(DrawingContext d,Signal report,PilotLayout pilot,Point at,double width)
        {
            var watch=pilot.Watch;var record=pilot.Record;
            string name=pilot.Name,meta=pilot.Meta;
            bool whaler=pilot.Whaler,hasHistory=pilot.History;
            double height=pilot.Height;
            double fullWidth=width;
            var review=pilot.Review;var enhanced=pilot.Enhanced;
            width-=DrawTagBar(d,name,at,width,20+pilot.Reserve)+TagGap;
            string fill=watch==null || watch.Rank==0?hasHistory?"#65316F":"":watch.Rank==5?"#71351F":watch.Rank>=4?"#7F1D2D":watch.Rank==3?"#64233D":watch.Rank==2?"#4C285F":"#493720";
            if(fill!="")d.DrawRoundedRectangle(Ink(fill),null,new Rect(at.X-3,at.Y-1,width+6,18),4,4);
            if(hasHistory){
                DrawHistoryMark(d,new Point(at.X+width-8,at.Y+8),watch!=null && watch.Rank>=4?"#FFD36A":"#FFE1FA",HistoryHelp(name,watch,record));
                width-=21;
            }else if(report.Targets.Length>1 && report.ShuttleRow(name)){
                d.DrawRoundedRectangle(Ink("#45454F"),null,new Rect(at.X-3,at.Y-1,width+6,18),4,4);
            }
            if(review!=null){
                double left=at.X+width-review.Width;
                d.DrawText(review,new Point(left,at.Y+2));
                AddReviewHit(name,pilot.Status,new Rect(left-2,at.Y-1,review.Width+4,18));
                width-=review.Width+6;
            }
            if(enhanced!=null)width-=enhanced.Width+6;
            var text=Note(pilot.Caption,pilot.Color,13,Math.Max(20,width));
            var hit=new Rect(at.X,at.Y,Math.Min(Math.Max(20,width),text.Width),18);
            d.DrawText(text,at);
            if(enhanced!=null)d.DrawText(enhanced,new Point(hit.Right+3,at.Y+1));
            d.DrawLine(PenOf("#7893DBFF",1),hit.BottomLeft,hit.BottomRight);
            PilotLinks.Add(Tuple.Create(hit,name));
            if(height>20){
                double labelX=at.X;
                if(whaler){
                    var badge=new Rect(labelX,at.Y+18,80,14);
                    d.DrawRoundedRectangle(Ink("#8F291D"),PenOf("#E7A43B",0.8),badge,3,3);
                    var label=Note("自动捕鲸提示","#FFD36A",10.5,74);
                    d.DrawText(label,new Point(labelX+5,at.Y+17));labelX+=85;
                }
                if(meta!="")d.DrawText(Note(meta,"#F5C67A",10.5,Math.Max(20,at.X+fullWidth-labelX)),new Point(labelX,at.Y+18));
            }
            return height;
        }
    }
}
