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
        internal readonly List<Tuple<Rect,string,string>> ReviewMarks=new List<Tuple<Rect,string,string>>();
        // A pilot can be visible in both a live report and an event replay.
        // Associate details with the rendered row, not just the pilot's name.
        readonly List<Tuple<Rect,string,string>> pilotDetails=new List<Tuple<Rect,string,string>>();
        internal string PilotDetailAt(Point point,string name)
        {
            foreach(var row in pilotDetails)if(row.Item1.Contains(point) && row.Item2==name)return row.Item3;
            return null;
        }
        internal string ReviewRequestAt(Point point)
        {
            foreach(var mark in ReviewMarks)if(mark.Item1.Contains(point))return mark.Item3;
            return null;
        }
        internal string ReviewAt(Point point)
        {
            foreach(var mark in ReviewMarks)if(mark.Item1.Contains(point))return mark.Item2;
            return null;
        }
        internal bool AutoReviewEnabled;
        internal string VisibleReview(CovertRecord record)
        {
            string status=record==null?"":record.ReviewStatus;
            return status!=""?status:AutoReviewEnabled?"未触发":"未启动";
        }
        static string ReviewText(CovertRecord record,string status)
        {
            if(status=="未启动")return "未启动 · 单击「未启动」打开「隐投预警」面板。";
            if(status=="未触发")return status+(record==null || String.IsNullOrEmpty(record.ReviewReason)?"":" · "+record.ReviewReason)+
                "\n单击「未触发」手动核验此角色（ESI／zKillboard）。";
            return record==null?status:record.ReviewHelp(status);
        }
        static readonly PilotTag[] AllTags={PilotTag.Dropper,PilotTag.Gang,PilotTag.Harmless};
        static readonly double[] TagWidths={30,30,42};
        static readonly double TagBarWidth=TagWidths.Sum()+20;
        static string TagInk(int index)
        {
            return index==0?Themes.Current.Covert:index==1?Themes.Current.Danger:Themes.Current.Success;
        }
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
        CovertRecord ReviewRecord(string name)
        {
            var ledger=RowRecord(name);
            CovertRecord pending;
            return !String.IsNullOrWhiteSpace(name) && ReviewOnly.TryGetValue(name,out pending) && pending.ActiveAt(DateTime.UtcNow) &&
                (ledger==null || (!ledger.ActiveAt(DateTime.UtcNow) && ledger.ReviewStatus==""))?pending:ledger;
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
        // Only the ledger owns automatic identities. A watch rank also covers
        // temporary hull and tackle alerts, and is not a persisted pilot tag.
        internal bool AutoDropper(string name)
        {
            var record=RowRecord(name);
            return record!=null && record.Rank==3 && !record.Manual && (GetTag(name)&PilotTag.Dropper)==0;
        }
        static string Identity(CovertRecord record,PilotWatch watch)
        {
            if(record!=null && record.Rank>=2)return record.Rank==3?"确认投子":"疑似投子";
            if((record!=null && (record.Rank==1 || record.Firepower)) || (watch!=null && watch.Firepower))return "隐投火力";
            return "";
        }
        // Explain a single observation, never a synthetic combination of old
        // counters with a later partial response. Mirrors Threat.Classify.
        static string EvidenceText(Threat.ActivityTags tags)
        {
            long total=(long)tags.White+tags.Black;
            bool zero=tags.BlopsKnown && tags.Blops==0;
            if(tags.Black>=6)return "黑灯 "+tags.Black+" ≥ 6";
            if(tags.Losses>=4 && tags.Black>=1)return "相关舰损 ≥ "+tags.Losses+"（门槛 4）且黑灯 "+tags.Black+" ≥ 1";
            if(zero && total>=5)return "BLOPS 为 0 且诱导合计 "+total+" ≥ "+(total>=8?8:5);
            if(tags.Losses>=4)return "相关舰损 ≥ "+tags.Losses+"（门槛 4）";
            if(tags.Blops>=3 && total>=3)return "BLOPS "+tags.Blops+" ≥ 3 且诱导合计 "+total+" ≥ 3";
            if(tags.Blops>=1 && total>=5)return "BLOPS "+tags.Blops+" ≥ 1 且诱导合计 "+total+" ≥ 5";
            if(tags.RecentCovert)return "近 90 天有隐秘诱导装配损失";
            return tags.Blops>=5?"BLOPS "+tags.Blops+" ≥ 5（火力）":"";
        }
        internal string PilotHover(string name,PilotWatch watch=null)
        {
            if(watch!=null && !String.Equals(watch.Name,name,StringComparison.OrdinalIgnoreCase))watch=null;
            var record=RowRecord(name);var review=ReviewRecord(name);
            var parts=new List<string>{name};
            var tags=GetTag(name);
            string identity=Identity(record,watch);
            if(identity!=""){
                bool manual=record!=null && record.Manual || (tags&PilotTag.Dropper)!=0;
                var source=record==null?"":record.Source;
                parts.Add("身份："+identity+" · "+(manual?"手动":"自动")+" · 本机历史身份"+(String.IsNullOrEmpty(source)?"":" · "+source));
            }
            if(tags!=PilotTag.None)parts.Add("已有标记："+TagName(tags));
            if(watch!=null && watch.Rank>0){
                string hull=CovertRules.PilotHull(watch.Evidence,name);
                parts.Add("现场："+WatchLevel(watch)+(hull==""?"":" · "+hull)+(watch.Partners.Length==0?"":" · 搭档 "+String.Join("、",watch.Partners)));
            }
            string status=VisibleReview(review);
            parts.Add("核验："+ReviewText(review,status));
            if(ShortReview(status,watch,review)=="低嫌疑" && identity=="")parts.Add("低嫌疑仅表示本次未命中隐投规则，不代表安全。");
            if(review!=null && review!=record && review.Tags.Known){
                string basis=EvidenceText(review.Tags);
                parts.Add("本次核验（临时）："+review.Tags.Status+(basis==""?"":" · "+basis));
            }
            var activity=record!=null?record.Tags:watch!=null?watch.Tags:default(Threat.ActivityTags);
            string evidence=EvidenceText(activity);
            if(evidence=="" && record!=null && record.Black>=6)evidence="上次黑灯 "+record.Black+" ≥ 6";
            if(evidence!="")parts.Add("历史依据："+evidence);
            string counters=record==null?activity.RecordText:record.Counters;
            if(counters!="")parts.Add(counters);
            if(activity.BlopsKnown || activity.Blops>0)parts.Add("BLOPS ×"+activity.Blops);
            else if(record!=null && record.Blops.HasValue)parts.Add("上次 BLOPS ×"+record.Blops);
            if(activity.Losses>0)parts.Add("近 90 天相关舰损 ≥ "+activity.Losses);
            if(record!=null && record.SeenTicks>0 && record.SeenTicks<=DateTime.MaxValue.Ticks){
                Star star;
                string location=map.Stars.TryGetValue(record.SystemId,out star)?star.DisplayName+" · ":"";
                string hull=String.IsNullOrEmpty(record.Hull)?"":" · "+record.Hull+(record.HullTicks==record.SeenTicks?"":"（记忆）");
                parts.Add("最后目击："+location+DisplayTime.Convert(new DateTime(record.SeenTicks,DateTimeKind.Utc)).ToString("yyyy-MM-dd HH:mm:ss")+" "+DisplayTime.Zone+hull);
            }
            if(watch!=null && watch.HasCovertHistory)parts.Add(watch.Tags.Label+" · "+PilotWatch.HistoryHelp);
            return String.Join("\n",parts);
        }
        static string WatchLevel(PilotWatch watch)
        {
            return watch.IsTackle?"轻拦联判":watch.Rank==3?"确认投子":watch.Rank==2?"疑似投子":watch.Level;
        }
        string RowMeta(PilotWatch watch,CovertRecord record)
        {
            var parts=new List<string>();
            if(watch!=null && watch.Rank>0 && (record==null || record.Rank<2 || watch.IsTackle || watch.Rank>3))parts.Add(WatchLevel(watch));
            bool fire=watch!=null && watch.Firepower || record!=null && record.Firepower;
            if(fire && record!=null && record.Rank>=2)parts.Add("活跃隐投火力");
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
            internal bool History,Whaler;
            internal FormattedText Review,Enhanced,Identity;
            internal double Reserve,PreferredWidth,Height;
        }
        PilotLayout MeasurePilot(Signal report,string name)
        {
            var watch=RowWatch(report,name);var record=RowRecord(name);
            var p=new PilotLayout{Name=name,Watch=watch,Meta=RowMeta(watch,record),Whaler=watch!=null && watch.Whaler};
            p.Height=p.Whaler || p.Meta!=""?34:20;
            p.History=HasHistory(watch,record) && !(report.Targets.Length==1 && watch!=null && watch.Confirmed);
            var review=ReviewRecord(name);
            p.Status=VisibleReview(review);
            string label=ShortReview(p.Status,watch,review);
            string identity=Identity(record,watch);
            if(label=="低嫌疑" && identity!="")label="已核验";
            p.Review=Note(label,ReviewColor(label),11,64);
            if(identity!="")p.Identity=Note(identity,ReviewColor(identity),11,64);
            if(report.Colored)p.Enhanced=Note("[增]",Themes.Current.Info,11,26);
            bool favorite=IsFavorite(name);
            p.Caption=favorite?"★ "+name:name;
            p.Color=favorite?Themes.Current.Gold:p.History?Themes.Current.Text:Themes.Current.Info;
            p.Reserve=TagGap+(p.Identity!=null?p.Identity.Width+6:p.History?21:0)+p.Review.Width+6+(p.Enhanced==null?0:p.Enhanced.Width+6);
            p.PreferredWidth=Math.Max(TagBarWidth+p.Reserve+Math.Max(20,NaturalWidth(p.Caption,13)),
                (p.Whaler?85:0)+NaturalWidth(p.Meta,10.5));
            return p;
        }
        internal static string ReviewColor(string label)
        {
            var theme=Themes.Current;
            return label=="确认投子"?theme.Covert:label=="疑似投子"?theme.Danger:label=="隐投火力"?theme.Warning:
                label=="低嫌疑"?theme.Sub:label=="已核验"?theme.Text:
                label=="未启动" || label=="未触发"?theme.Dim:label=="待核验" || label=="核验中"?theme.Sub:theme.Warning;
        }
        internal static string ShortReview(string status,PilotWatch watch=null,CovertRecord record=null)
        {
            if(status=="未启动" || status=="未触发")return status;
            if(status=="排队核验" || status=="等待核验")return "待核验";
            if(status.Contains("核验中"))return "核验中";
            // Verification describes source coverage; use the existing evidence ranks for risk.
            if(status=="已核验"){
                if(record==null || record.ReviewStatus!=status || record.Tags.Verification!=status)return "待复核";
                return Identity(record,watch)=="" && record.Tags.Rank==0 && (watch==null || watch.Rank==0)?"低嫌疑":"已核验";
            }
            if(status.Contains("限流"))return "限流中";
            if(status.Contains("字段不全"))return "待复核";
            if(status.Contains("部分核验"))return "待复核";
            if(status.Contains("未匹配"))return "未匹配";
            if(status.Contains("不符"))return "不匹配";
            if(status.Contains("超时"))return "已超时";
            return "未查成";
        }
        // Font line boxes include different amounts of leading for Latin and CJK.
        // Align the visible ink of each single-line run to the same button centre.
        static void DrawRowText(DrawingContext d,FormattedText text,double left,double center)
        {
            double mid=text.Extent>0?text.Height+text.OverhangAfter-text.Extent/2:text.Height/2;
            d.DrawText(text,new Point(left,center-mid));
        }
        double DrawTagBar(DrawingContext d,string name,Rect row,double reserve)
        {
            // Only compress the bar when the name and its badges need the space.
            double scale=Math.Min(1,(row.Width-Math.Max(68,reserve))/TagBarWidth);
            double barWidth=TagBarWidth*scale;
            var bar=new Rect(row.Right-barWidth,row.Top,barWidth,row.Height);
            double cy=bar.Top+bar.Height/2;
            var theme=Themes.Current;
            d.DrawRoundedRectangle(Ink(theme.Raised),PenOf(theme.Line,0.8),bar,3,3);
            var activeTags=GetTag(name);
            bool automatic=AutoDropper(name);
            double x=bar.Left;
            var divider=PenOf(theme.Divider,0.8);
            for(int i=0;i<AllTags.Length;i++){
                double w=TagWidths[i]*scale;
                var seg=new Rect(x,bar.Y,w,bar.Height);
                bool corner=automatic && AllTags[i]==PilotTag.Dropper;
                bool active=corner || (activeTags&AllTags[i])!=0;
                if(active)d.DrawRoundedRectangle(Ink(WithAlpha(TagInk(i),0x28)),null,new Rect(x+0.5,seg.Y+0.5,w-1,seg.Height-1),2.5,2.5);
                if(corner)d.DrawEllipse(Ink(theme.Gold),null,new Point(seg.Right-2.7*scale,seg.Top+2.7),2*scale,2*scale);
                if(i>0)d.DrawLine(divider,new Point(x,bar.Y+2),new Point(x,bar.Bottom-2));
                var label=Note(TagName(AllTags[i]),active?TagInk(i):theme.Dim,11*scale,w-2);
                DrawRowText(d,label,x+Math.Max(1,(w-label.Width)/2),cy);
                // Leave the divider itself outside the adjacent hit rectangles.
                var hit=new Rect(x+0.5,seg.Y,w-1,seg.Height);
                TagButtons.Add(Tuple.Create(hit,name,AllTags[i]));
                if(AllTags[i]==PilotTag.Dropper)MarkButtons.Add(Tuple.Create(hit,name));
                x+=w;
            }
            var menu=new Rect(x+0.5,bar.Y,20*scale-1,bar.Height);
            bool selected=MenuTags.Any(tag=>(activeTags&tag)!=0);
            if(selected)d.DrawRoundedRectangle(Ink(theme.Active),null,menu,2,2);
            d.DrawLine(divider,new Point(x,bar.Y+2),new Point(x,bar.Bottom-2));
            double cx=x+10*scale;
            var pen=PenOf(selected?theme.Focus:theme.Sub,1.5);
            d.DrawLine(pen,new Point(cx-4*scale,cy-2),new Point(cx,cy+2));
            d.DrawLine(pen,new Point(cx,cy+2),new Point(cx+4*scale,cy-2));
            TagMenuButtons.Add(Tuple.Create(menu,name));
            return barWidth;
        }
        void DrawHistoryMark(DrawingContext d,Point center,string color,string help)
        {
            d.DrawEllipse(null,PenOf(color,1),center,7,7);
            var question=Note("?",color,11,14);
            DrawRowText(d,question,center.X-question.Width/2,center.Y);
            HistoryMarks.Add(Tuple.Create(new Rect(center.X-10,center.Y-9,20,18),help));
        }
        double DrawPilot(DrawingContext d,Signal report,PilotLayout pilot,Point at,double width)
        {
            var watch=pilot.Watch;
            string name=pilot.Name,meta=pilot.Meta;
            bool whaler=pilot.Whaler,hasHistory=pilot.History;
            double height=pilot.Height;
            double fullWidth=width;
            var review=pilot.Review;var enhanced=pilot.Enhanced;
            // Snap the shared centre once rather than rounding each label independently.
            var row=new Rect(at.X,Math.Round((at.Y+8)*renderDpi)/renderDpi-9,width,18);
            double center=row.Top+row.Height/2;
            string help=PilotHover(name,watch);
            pilotDetails.Add(Tuple.Create(row,name,help));
            width-=DrawTagBar(d,name,row,20+pilot.Reserve)+TagGap;
            var theme=Themes.Current;
            string fill=watch==null || watch.Rank==0?hasHistory?theme.Covert:"":watch.Rank==5?theme.Warning:watch.Rank>=4?theme.Danger:watch.Rank==3?theme.Covert:watch.Rank==2?theme.Danger:theme.Warning;
            var background=new Rect(row.Left-3,row.Top,width+6,row.Height);
            if(fill!="")d.DrawRoundedRectangle(Ink(WithAlpha(fill,0x28)),null,background,4,4);
            if(!hasHistory && report.Targets.Length>1 && report.ShuttleRow(name)){
                d.DrawRoundedRectangle(Ink(theme.Raised),null,background,4,4);
            }
            // The identity itself replaces the '?' hit when present. Keep the
            // independent review action even when a historical identity exists.
            if(pilot.Identity!=null){
                double left=at.X+width-pilot.Identity.Width;
                DrawRowText(d,pilot.Identity,left,center);
                HistoryMarks.Add(Tuple.Create(new Rect(left-2,row.Top,pilot.Identity.Width+4,row.Height),help));
                width-=pilot.Identity.Width+6;
            }else if(hasHistory){
                DrawHistoryMark(d,new Point(at.X+width-8,center),watch!=null && watch.Rank>=4?theme.Gold:theme.Covert,help);
                width-=21;
            }
            if(review!=null){
                double left=at.X+width-review.Width;
                DrawRowText(d,review,left,center);
                ReviewMarks.Add(Tuple.Create(new Rect(left-2,row.Top,review.Width+4,row.Height),help,
                    pilot.Status=="未触发" || pilot.Status=="未启动"?name:null));
                width-=review.Width+6;
            }
            if(enhanced!=null)width-=enhanced.Width+6;
            var text=Note(pilot.Caption,pilot.Color,13,Math.Max(20,width));
            var hit=new Rect(row.Left,row.Top,Math.Min(Math.Max(20,width),text.Width),row.Height);
            DrawRowText(d,text,hit.Left,center);
            if(enhanced!=null)DrawRowText(d,enhanced,hit.Right+3,center);
            d.DrawLine(PenOf(WithAlpha(theme.Info,0x78),1),hit.BottomLeft,hit.BottomRight);
            PilotLinks.Add(Tuple.Create(hit,name));
            if(height>20){
                double labelX=at.X;
                if(whaler){
                    var badge=new Rect(labelX,at.Y+18,80,14);
                    d.DrawRoundedRectangle(Ink(theme.OverlayDanger),PenOf(theme.Warning,0.8),badge,3,3);
                    var label=Note("自动捕鲸提示",theme.Gold,10.5,74);
                    d.DrawText(label,new Point(labelX+5,at.Y+17));labelX+=85;
                }
                if(meta!="")d.DrawText(Note(meta,theme.Warning,10.5,Math.Max(20,at.X+fullWidth-labelX)),new Point(labelX,at.Y+18));
            }
            return height;
        }
    }
}
