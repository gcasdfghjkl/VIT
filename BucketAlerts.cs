using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace LocalWatch
{
    // Display only: the historical name must never enter Targets, risk, tracks or the ledger.
    sealed class BucketBubble : Signal
    {
        internal const int Seconds=300;
        internal string PreviousPilot;
        internal Signal Evidence;
    }

    partial class Tactical
    {
        // EVE group 1250: standard, Packrat, Magpie, Mobile Sanguine Harvester, Consortium.
        static readonly HashSet<long> bucketTypes=new HashSet<long>{33475,33700,33702,56701,81951};
        readonly Dictionary<long,Battle> bucketKills=new Dictionary<long,Battle>();
        readonly Dictionary<int,BucketBubble> bucketBubbles=new Dictionary<int,BucketBubble>();
        void RememberBucketKill(Battle battle)
        {
            if(battle.Id>0 && bucketTypes.Contains(battle.ShipId))bucketKills[battle.Id]=battle;
        }

        const string tractor=@"(?<![a-z0-9'._-])(?:mtus?|mobile\s+tractor\s+units?|mobile\s+sanguine\s+harvester)(?![a-z0-9'_-])|移[动動]式?[牵牽]引[装裝]置|垃圾桶";
        const string destroyed=@"[损損]失|[击擊][毁毀]|[摧炸打][毁毀]|被爆|被[踢打炸]掉|爆了|没了|\b(?:loss|lost|destroyed|killed|died|dead|popped)\b";
        const RegexOptions bucketFlags=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
        static readonly Regex bucketLoss=new Regex(@"(?:"+tractor+@")\s*(?:(?:又|已|被|刚|刚刚|再次|已经|was|is|has been)\s*){0,3}(?:"+destroyed+@")|(?:"+destroyed+@")[了掉\s:：]*(?:我的|一[个個]|an?|my|our|the)?\s*(?:"+tractor+@")",bucketFlags);
        static readonly Regex bucketMail=new Regex(@"[（(][^()（）]{0,45}(?:"+tractor+@")\s*[)）]|(?:击毁|击杀|損失|损失|kill|loss)\s*[:：]\s*(?:"+tractor+@")(?!\s+[a-z])",bucketFlags);
        static readonly Regex bucketEnvelope=new Regex(@"(?:击毁|击杀|損失|损失|kill|loss)\s*[:：]\s*[^()（）]{1,80}[（(]",bucketFlags);
        static readonly Regex bucketDoubt=new Regex(@"[?？吗嗎]|没有|没被|并非|不是|未被|未曾|未损|无损|疑似|可能|\b(?:no|not|never|maybe|if|without)\b",bucketFlags);
        internal static bool BucketLossReport(Signal e)
        {
            string text=e.Text??"";
            if(e.Local || e.At==null || e.Inferred || e.Kind=="安全" || bucketDoubt.IsMatch(text))return false;
            if(e.KillReport || e.Kind=="战报"){
                if(bucketMail.IsMatch(text))return true;
                if(bucketEnvelope.IsMatch(text))return false; // e.g. Loss: MTU Jones (Vexor)
            }
            return bucketLoss.IsMatch(text);
        }
        internal void RetractBucketPilots(IEnumerable<Signal> removed)
        {
            foreach(var e in removed){
                BucketBubble old;
                if(e.At!=null && bucketBubbles.TryGetValue(e.At.Id,out old) && old.Evidence!=null &&
                    old.Evidence.BubbleKey==e.BubbleKey && e.Targets.Contains(old.PreviousPilot,StringComparer.OrdinalIgnoreCase))old.Evidence=null;
            }
        }
        string PreviousBucketPilot(IEnumerable<Signal> history,int system,DateTime earliest,DateTime latest,out Signal evidence)
        {
            evidence=null;
            foreach(var e in history.Where(s=>s.At.Id==system && s.Time<latest && s.Time>=earliest &&
                s.Kind=="危险" && !s.KillReport && !s.Inferred && !s.Local && !BucketLossReport(s)).OrderByDescending(s=>s.Time)){
                foreach(var name in e.Targets){
                    if((Chart.GetTag(name)&PilotTag.Bucket)==0)continue;
                    if(e.Colored && (e.AmberPilots==null || !e.AmberPilots.Contains(name,StringComparer.OrdinalIgnoreCase)))continue;
                    bool direct=e.Observation!=null?e.Observation.Names.Contains(name,StringComparer.OrdinalIgnoreCase):ChannelIntel.ContainsAsciiToken(e.Text,name);
                    if(!direct)continue;
                    evidence=e;
                    return name;
                }
            }
            return null;
        }
        internal void AddBucketAlerts(IntelFrame frame,DateTime now)
        {
            // Two complete windows retain a qualifying pair until five minutes after its last loss.
            var cutoff=now.AddSeconds(-2*BucketBubble.Seconds);
            foreach(var id in bucketKills.Where(p=>p.Value.Time<=cutoff || p.Value.Time>now.AddMinutes(5)).Select(p=>p.Key).ToArray())bucketKills.Remove(id);
            var history=reports.Concat(clearOverflow).Where(e=>e.At!=null && e.Time>cutoff.AddSeconds(-BucketBubble.Seconds) && e.Time<=now).ToList();
            var losses=new Dictionary<string,Signal>();
            foreach(var hit in bucketKills.Values){
                Star star;
                if(hit.Time<=now && Map.Stars.TryGetValue(hit.SystemId,out star))losses["km/"+hit.Id]=new Signal{At=star,Time=hit.Time};
            }
            foreach(var e in history.Where(e=>e.Time>cutoff && BucketLossReport(e))){
                string key=e.ReportKillId>0?"km/"+e.ReportKillId:"chat/"+e.At.Id+"/"+e.Time.Ticks+"/"+e.Text;
                // A linked report and the feed describe one event; prefer the victim type and time from ESI.
                if(e.ReportKillId>0 && (bucketKills.ContainsKey(e.ReportKillId) || battles.Any(b=>b.Id==e.ReportKillId)))continue;
                Signal previous;
                if(!losses.TryGetValue(key,out previous) || previous.Time>e.Time)losses[key]=e;
            }
            var live=new HashSet<int>();
            foreach(var group in losses.GroupBy(p=>p.Value.At.Id)){
                var chain=group.OrderByDescending(p=>p.Value.Time).ToArray();
                var last=chain[0].Value;
                if(chain.Length<2 || (now-last.Time).TotalSeconds>=BucketBubble.Seconds)continue;
                int start=0;
                while(start+1<chain.Length && (chain[start].Value.Time-chain[start+1].Value.Time).TotalSeconds<=BucketBubble.Seconds)start++;
                if(start==0)continue;
                string key="mtu/"+group.Key+"/"+String.Join("|",group.Where(p=>p.Value.Time==last.Time).Select(p=>p.Key).OrderBy(k=>k,StringComparer.Ordinal));
                BucketBubble bubble;
                bucketBubbles.TryGetValue(group.Key,out bubble);
                Signal evidence;
                var earliest=chain[start].Value.Time.AddSeconds(-BucketBubble.Seconds);
                bool continuing=bubble!=null && bubble.Evidence!=null && bubble.Time<=last.Time &&
                    (chain[start].Value.Time-bubble.Time).TotalSeconds<=BucketBubble.Seconds;
                if(continuing && bubble.Evidence.Time<earliest)earliest=bubble.Evidence.Time;
                string pilot=PreviousBucketPilot(history,group.Key,earliest,last.Time,out evidence);
                // Keep a verified clue across successive windows, never across a break or correction.
                if(continuing &&
                    (evidence==null || evidence.Time<bubble.Evidence.Time) && (Chart.GetTag(bubble.PreviousPilot)&PilotTag.Bucket)!=0 &&
                    !history.Any(e=>e.BubbleKey==bubble.Evidence.BubbleKey)){
                    pilot=bubble.PreviousPilot;evidence=bubble.Evidence;
                }
                if(bubble==null || bubble.BubbleKey!=key || bubble.Time!=last.Time || bubble.PreviousPilot!=pilot){
                    bucketBubbles[group.Key]=new BucketBubble{At=last.At,Time=last.Time,Kind="MTU 连续损失",KillKey=key,PreviousPilot=pilot,
                        Summary=pilot==null?"5 分钟内多次损失 MTU":"此前预警的踢桶人："+pilot+" · 非击毁归因"};
                }
                bucketBubbles[group.Key].Evidence=evidence;
                live.Add(group.Key);
            }
            foreach(int id in bucketBubbles.Keys.Except(live).ToArray())bucketBubbles.Remove(id);
            frame.Bubbles.InsertRange(0,bucketBubbles.Values.OrderByDescending(b=>b.Time));
        }
    }
}
