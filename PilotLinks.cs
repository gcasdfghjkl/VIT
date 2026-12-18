using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;

namespace LocalWatch
{
    partial class Tactical
    {
        sealed class CheckResult
        {
            public Threat.ActivityTags Tags;
            public string Status;
            public DateTime Until;
        }
        readonly Dictionary<string,CheckResult> checks=new Dictionary<string,CheckResult>(StringComparer.OrdinalIgnoreCase);
        bool verifyWatches,checking,openingPilot;
        bool NeedsCheck(string name)
        {
            CheckResult r;
            return !String.IsNullOrWhiteSpace(name) && (!checks.TryGetValue(name,out r)||r.Until<=DateTime.UtcNow);
        }
        static IEnumerable<Signal> NamedReports(IntelFrame frame)
        {
            return frame.ActiveReports.Values.Where(e=>e.Targets.Length==1 && !e.Crowd &&
                (e.Quantity=="" || e.Quantity=="1" || e.Quantity=="+1") && !e.SpecialWatch && !e.KillReport && !e.Wormhole &&
                (e.Observation==null || e.Observation.Names.Contains(e.Targets[0],StringComparer.OrdinalIgnoreCase)));
        }
        IEnumerable<string> Candidates()
        {
            var frame=Chart.Intel;
            return frame.Watches.Select(w=>w.Name).Concat(NamedReports(frame).OrderByDescending(e=>e.Time).Select(e=>e.Targets[0])).Where(n=>!OrdinaryPilot(n));
        }
        void ApplyChecks(IntelFrame frame)
        {
            var now=DateTime.UtcNow;
            foreach(var e in NamedReports(frame).OrderByDescending(e=>e.Time)){
                string name=e.Targets[0];CheckResult r;
                if(!checks.TryGetValue(name,out r) || r.Until<=now || (r.Tags.Blops==0 && r.Tags.Cyno==0) ||
                    frame.Watches.Any(w=>String.Equals(w.Name,name,StringComparison.OrdinalIgnoreCase)))continue;
                frame.Watches.Add(new PilotWatch{Name=name,Evidence=e,Latest=e,Until=e.Time.AddSeconds(config.RiskSeconds)});
                frame.LowPriority.Remove(e.At.Id);
            }
            foreach(var w in frame.Watches){
                CheckResult r;
                if(!String.IsNullOrWhiteSpace(w.Name) && checks.TryGetValue(w.Name,out r) && r.Until>DateTime.UtcNow){
                    w.Tags=r.Tags;w.Verification=r.Status;
                }
            }
        }
        async void VerifyNext()
        {
            checking=true;
            try{
                while(!closed){
                    var name=Candidates().FirstOrDefault(NeedsCheck);
                    if(name==null)return;
                    var result=new CheckResult{Until=DateTime.UtcNow.AddMinutes(2),Status="未能核验"};
                    try{
                        var p=(await Lookup.Resolve(Lookup.Names(name))).Single();
                        if(closed)return;
                        if(!Candidates().Contains(name,StringComparer.OrdinalIgnoreCase))continue;
                        if(p.Found && String.Equals(p.Name,name,StringComparison.OrdinalIgnoreCase)){
                            result.Tags=await Threat.CheckCovertHistory(p,lifetime.Token);
                            result.Status=result.Tags.Status;
                            result.Until=DateTime.UtcNow.AddMinutes(10);
                        }else if(!p.Found)result.Status="ESI 未匹配";
                    }catch(Exception){if(closed)return;}
                    if(closed)return;
                    checks[name]=result;
                    foreach(var key in checks.Where(k=>k.Value.Until<DateTime.UtcNow).Select(k=>k.Key).ToList())checks.Remove(key);
                    UpdateOverlay();
                    await Task.Delay(1250,lifetime.Token);
                }
            }catch(OperationCanceledException){}finally{checking=false;}
        }
        async void OpenPilot(string name)
        {
            if(openingPilot || closed)return;
            openingPilot=true;
            try{
                Write("Hover","正在查询 "+name);
                var pilot=(await Lookup.Resolve(Lookup.Names(name))).Single();
                if(closed)return;
                if(!pilot.Found){Write("Hover","ESI 未匹配 "+name);return;}
                Write("Hover","zKillboard "+pilot.Name+" "+pilot.Number);
                Open(pilot.Link());
            }catch(Exception){if(!closed)Write("Hover","角色查询失败，请稍后重试");}
            finally{openingPilot=false;}
        }
    }

    partial class StarChart
    {
        internal Action<string> PilotChosen,ToggleDropper;
        internal Action<string,PilotTag> SetPilotTag;
        internal HashSet<string> Marked=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        internal Dictionary<string,PilotTag> PilotTags=new Dictionary<string,PilotTag>(StringComparer.OrdinalIgnoreCase);
        internal readonly List<Tuple<Rect,string>> MarkButtons=new List<Tuple<Rect,string>>();
        internal readonly List<Tuple<Rect,string,PilotTag>> TagButtons=new List<Tuple<Rect,string,PilotTag>>();
        internal static string TagName(PilotTag tag)
        {
            switch(tag){
                case PilotTag.Dropper:return "投子";
                case PilotTag.Solo:return "单浪";
                case PilotTag.Gang:return "小队";
                case PilotTag.Harmless:return "无威胁";
                default:return "";
            }
        }
        internal PilotTag GetTag(string name)
        {
            PilotTag tag;
            if(!String.IsNullOrEmpty(name) && PilotTags.TryGetValue(name,out tag))return tag;
            if(!String.IsNullOrEmpty(name) && Marked.Contains(name))return PilotTag.Dropper;
            return PilotTag.None;
        }
        internal string MarkAt(Point at)
        {
            foreach(var link in MarkButtons)if(link.Item1.Contains(at))return link.Item2;
            return null;
        }
        internal Tuple<string,PilotTag> TagAt(Point at)
        {
            foreach(var link in TagButtons)if(link.Item1.Contains(at))return Tuple.Create(link.Item2,link.Item3);
            return null;
        }
        Tuple<string,PilotTag> pressTag;
        internal readonly List<Tuple<Rect,string>> PilotLinks=new List<Tuple<Rect,string>>();
        string pressPilot,overPilot;
        internal string PilotAt(Point at)
        {
            foreach(var link in PilotLinks)if(link.Item1.Contains(at))return link.Item2;
            return null;
        }
        static readonly PilotTag[] AllTags={PilotTag.Dropper,PilotTag.Solo,PilotTag.Gang,PilotTag.Harmless};
        static readonly string[] TagLabels={"投子","单浪","小队","无威胁"};
        static readonly double[] TagWidths={34,34,34,44};
        static readonly string[] TagBg={"#863969","#854D0E","#991B1B","#065F46"};
        static readonly string[] TagFg={"#FFE1F4","#FEF08A","#FECACA","#A7F3D0"};
        void DrawPilot(DrawingContext d,string name,Point at,double width)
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
            var text=Note(name,"#93DBFF",13,Math.Max(20,width));
            var hit=new Rect(at.X,at.Y,Math.Min(Math.Max(20,width),text.Width),18);
            d.DrawText(text,at);
            d.DrawLine(PenOf("#7893DBFF",1),hit.BottomLeft,hit.BottomRight);
            PilotLinks.Add(Tuple.Create(hit,name));
        }
    }
}
