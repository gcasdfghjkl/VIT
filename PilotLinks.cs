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
            public int Count;
            public string Status;
            public DateTime Until;
        }
        readonly Dictionary<string,CheckResult> checks=new Dictionary<string,CheckResult>(StringComparer.OrdinalIgnoreCase);
        bool verifyWatches,checking,openingPilot;
        bool NeedsCheck(string name)
        {
            CheckResult r;
            return name!="" && (!checks.TryGetValue(name,out r)||r.Until<=DateTime.UtcNow);
        }
        void ApplyChecks(List<PilotWatch> watches)
        {
            foreach(var w in watches){
                CheckResult r;
                if(checks.TryGetValue(w.Name,out r) && r.Until>DateTime.UtcNow){
                    w.Blops=r.Count;w.Verification=r.Status;
                }
            }
        }
        async void VerifyNext()
        {
            checking=true;
            try{
                while(!closed){
                    var entry=Chart.Intel.Watches.FirstOrDefault(w=>NeedsCheck(w.Name));
                    if(entry==null)return;
                    var name=entry.Name;
                    var result=new CheckResult{Until=DateTime.UtcNow.AddMinutes(2),Status="未能核验"};
                    try{
                        var p=(await Lookup.Resolve(Lookup.Names(name))).Single();
                        if(closed)return;
                        if(p.Found && Chart.Intel.Watches.Any(w=>w.Name==name)){
                            result.Count=await Threat.CheckBlops(p,lifetime.Token);
                            result.Status=result.Count>0?"zKB BLOPS ×"+result.Count:"无 BLOPS 标签";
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
                Write("Hover","zKillboard · "+pilot.Name+" · "+pilot.Number);
                Open(pilot.Link());
            }catch(Exception){if(!closed)Write("Hover","角色查询失败，请稍后重试");}
            finally{openingPilot=false;}
        }
    }

    partial class StarChart
    {
        internal Action<string> PilotChosen,ToggleDropper;
        internal HashSet<string> Marked=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        internal readonly List<Tuple<Rect,string>> MarkButtons=new List<Tuple<Rect,string>>();
        internal string MarkAt(Point at)
        {
            foreach(var link in MarkButtons)if(link.Item1.Contains(at))return link.Item2;
            return null;
        }
        string pressMark;
        internal readonly List<Tuple<Rect,string>> PilotLinks=new List<Tuple<Rect,string>>();
        string pressPilot,overPilot;
        internal string PilotAt(Point at)
        {
            foreach(var link in PilotLinks)if(link.Item1.Contains(at))return link.Item2;
            return null;
        }
        void DrawPilot(DrawingContext d,string name,Point at,double width)
        {
            var button=new Rect(at.X+width-65,at.Y-1,65,18);
            bool marked=Marked.Contains(name);
            d.DrawRoundedRectangle(Ink(marked?"#863969":"#553E57"),null,button,3,3);
            d.DrawText(Note(marked?"取消标记":"+ 投子号",marked?"#FFE1F4":"#FFC6EA",11.5,60),new Point(button.X+9,button.Y+1));
            MarkButtons.Add(Tuple.Create(button,name));
            width-=72;
            var text=Note(name,"#93DBFF",13,width);
            var hit=new Rect(at.X,at.Y,Math.Min(width,text.Width),18);
            d.DrawText(text,at);
            d.DrawLine(new Pen(Ink("#7893DBFF"),1),hit.BottomLeft,hit.BottomRight);
            PilotLinks.Add(Tuple.Create(hit,name));
        }
    }
}
