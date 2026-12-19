using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace LocalWatch
{
    // All mutation is on the dispatcher. Keep the evidence independent of the map's
    // current region, PvP switch, unread state and the 1200-row display cache.
    internal static class CovertKills
    {
        static readonly Regex links=new Regex(@"(?<![a-z0-9._/@-])(?:(?:https?://)?(?:www\.)?zkillboard\.com/kill/|killReport:)(?<id>[1-9][0-9]{0,18})(?![a-z0-9_-])(?::(?<hash>[a-f0-9]{40})(?![a-z0-9]))?",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        internal static IEnumerable<KeyValuePair<long,string>> Links(Signal e)
        {
            if(!e.KillReport || e.Local)yield break;
            bool included=false;
            foreach(Match match in links.Matches(e.Text??"")){
                long id;
                if(!long.TryParse(match.Groups["id"].Value,out id))continue;
                included|=id==e.ReportKillId;
                yield return new KeyValuePair<long,string>(id,match.Groups["hash"].Value);
            }
            if(!included && e.ReportKillId>0)yield return new KeyValuePair<long,string>(e.ReportKillId,"");
        }

        internal static bool Valid(Battle hit,DateTime now)
        {
            return hit!=null && hit.Id>0 && hit.VictimId>0 && hit.SystemId>0 && hit.Time.Kind==DateTimeKind.Utc &&
                hit.Time!=DateTime.MinValue && hit.Time<=now;
        }

        internal static bool Apply(CovertRecord record,Battle hit,DateTime now,long latest,SortedDictionary<long,long> previous=null)
        {
            if(!Valid(hit,now) || record.PilotId!=hit.VictimId || record.KillId==hit.Id || record.SeenTicks<=0 ||
                hit.Time.Ticks<=record.DeathTicks)return false;
            bool historic=hit.Time.Ticks<Math.Max(record.SeenTicks,latest);
            if(historic){
                // Do not infer an earlier event by subtracting a fixed TTL from a new
                // report. Only a previously observed interval can validate a late KM.
                if(previous==null || previous.LastOrDefault(p=>p.Key<=hit.Time.Ticks).Value<=hit.Time.Ticks)return false;
            }else if(hit.Time.Ticks>=record.UntilTicks)return false;
            record.DeathTicks=hit.Time.Ticks;record.KillId=hit.Id;record.DeathSystem=hit.SystemId;
            if(!historic){record.State="已击毁";record.UntilTicks=0;}
            return true;
        }

        internal static List<Signal> Filter(List<Signal> source,IDictionary<string,CovertRecord> records,DateTime now)
        {
            var result=new List<Signal>(source.Count);
            foreach(var e in source){
                if(e.Kind!="危险" || e.Local || e.Targets.Length==0){result.Add(e);continue;}
                List<string> lost=null;
                foreach(string name in e.Targets){
                    CovertRecord record;
                    if(!records.TryGetValue(name,out record) || record.KillId<=0 || record.DeathTicks<e.Time.Ticks || record.DeathTicks>now.Ticks)continue;
                    if(lost==null)lost=new List<string>();
                    lost.Add(name);
                }
                if(lost==null){result.Add(e);continue;}
                int count;
                int.TryParse(e.Quantity.Trim('+'),out count);
                count=Math.Max(count,e.Targets.Length)-lost.Count;
                if(count==0 && !e.EssTheft && !e.KillReport && !e.Wormhole && !e.SpecialWatch && e.Scan==null && e.ScanId==null)continue;
                var view=e.Clone();
                view.Targets=e.Targets.Except(lost,StringComparer.OrdinalIgnoreCase).ToArray();
                view.Quantity=count>0?count.ToString():"";
                // Keep Observation intact: a remaining pilot can only inherit their own
                // explicitly paired ship. Never turn an unassigned team hull into a solo.
                view.Hull=String.Join(" / ",view.Targets.Select(n=>CovertRules.PilotHull(e,n)).Where(h=>h!="").Distinct());
                view.WatchReason="";view.HighValue=false;
                view.IsShuttle=view.Targets.Length>0 && view.Targets.All(view.ShuttleRow);
                ChannelIntel.RefreshSummary(view);result.Add(view);
            }
            return result;
        }
    }

    partial class Tactical
    {
        readonly Dictionary<long,Battle> lossEvidence=new Dictionary<long,Battle>();
        readonly Queue<long> lossOrder=new Queue<long>();
        readonly Dictionary<long,DateTime> requestedKills=new Dictionary<long,DateTime>();
        readonly Dictionary<long,SortedDictionary<long,long>> observedWindows=new Dictionary<long,SortedDictionary<long,long>>();
        readonly HashSet<long> channelKills=new HashSet<long>();
        bool readingKill,refreshKill;

        void CaptureCovertKill(Battle hit,bool channel=false)
        {
            var now=DateTime.UtcNow;
            if(!CovertKills.Valid(hit,now) || lossEvidence.ContainsKey(hit.Id))return;
            lossEvidence.Add(hit.Id,hit);lossOrder.Enqueue(hit.Id);
            if(channel)channelKills.Add(hit.Id);
            if(lossOrder.Count>4096){long old=lossOrder.Dequeue();lossEvidence.Remove(old);channelKills.Remove(old);}
            if(refreshKill || closed || !config.Covert.Values.Any(r=>r.PilotId==hit.VictimId && r.UntilTicks>hit.Time.Ticks))return;
            refreshKill=true;
            Window.Dispatcher.BeginInvoke(new Action(()=>{refreshKill=false;if(!closed)UpdateOverlay();}));
        }

        async void ReadChannelKill(long id,string hash)
        {
            readingKill=true;
            try{
                var hit=await Feed.Killmail(id,hash,lifetime.Token);
                if(!closed)CaptureCovertKill(hit,true);
            }catch(Exception){ /* Unavailable or incomplete reports never clear a warning. */ }
            finally{readingKill=false;}
        }

        List<Signal> FilterCovertKills(IEnumerable<Signal> source,DateTime now)
        {
            var rows=source.ToList();
            var records=config.Covert;
            if(records.Count==0)return rows;
            var pending=records.Where(p=>p.Value.SeenTicks>0 && p.Value.UntilTicks>p.Value.SeenTicks && p.Value.UntilTicks>=now.AddMinutes(-30).Ticks).ToArray();
            foreach(var p in pending){
                var r=p.Value;
                if(r.PilotId<=0)continue;
                SortedDictionary<long,long> periods;
                if(!observedWindows.TryGetValue(r.PilotId,out periods)){
                    if(observedWindows.Count>=1024)observedWindows.Remove(observedWindows.Keys.First());
                    observedWindows[r.PilotId]=periods=new SortedDictionary<long,long>();
                }
                periods[r.SeenTicks]=r.UntilTicks;
                if(periods.Count>64)periods.Remove(periods.Keys.First());
            }
            if(verifyWatches && !readingKill && !closed && pending.Any(p=>p.Value.UntilTicks>now.Ticks)){
                long first=pending.Where(p=>p.Value.UntilTicks>now.Ticks).Min(p=>p.Value.SeenTicks);
                foreach(long id in requestedKills.Where(p=>p.Value<=now).Select(p=>p.Key).ToArray())requestedKills.Remove(id);
                var link=rows.Where(e=>e.KillReport && e.Time<=now && e.Time.Ticks>=first && (now-e.Time).TotalMinutes<=30)
                    .SelectMany(CovertKills.Links).FirstOrDefault(p=>!requestedKills.ContainsKey(p.Key) && !lossEvidence.ContainsKey(p.Key));
                if(link.Key!=0 && requestedKills.Count<128){
                    requestedKills[link.Key]=now.AddMinutes(2);
                    ReadChannelKill(link.Key,link.Value);
                }
            }
            bool changed=false;
            if(pending.Length>0 && lossEvidence.Count>0){
                var targets=pending.Where(p=>p.Value.PilotId>0).ToLookup(p=>p.Value.PilotId);
                foreach(var hit in lossEvidence.Values.Where(b=>targets.Contains(b.VictimId)).OrderBy(b=>b.Time)){
                    foreach(var target in targets[hit.VictimId]){
                        long latest=rows.Where(e=>e.Time<=now && e.At!=null && e.Kind=="危险" && !e.Local && !e.KillReport && !e.Wormhole &&
                            e.Scan==null && e.ScanId==null && e.Targets.Contains(target.Key,StringComparer.OrdinalIgnoreCase))
                            .Select(e=>e.Time.Ticks).DefaultIfEmpty().Max();
                        SortedDictionary<long,long> previous;
                        observedWindows.TryGetValue(hit.VictimId,out previous);
                        if(!CovertKills.Apply(target.Value,hit,now,latest,previous))continue;
                        changed=true;
                        Star star;
                        string place=Map.Stars.TryGetValue(hit.SystemId,out star)?star.Name:"星系 "+hit.SystemId;
                        string cause=hit.Time.Ticks<Math.Max(target.Value.SeenTicks,latest)?"补录击毁":"已击毁";
                        if(FirstNotice("covert-km/"+hit.Id,now.AddHours(1)))board.RecordSound(1,-1,false,cause,new SoundSite(place,-1),
                            target.Key+" · "+place+" · "+DisplayTime.Clock(hit.Time)+"\n"+hit.Link,channelKills.Contains(hit.Id)?"频道":"zKB",primary:hit.Link);
                    }
                }
            }
            if(changed)board.Save();
            return CovertKills.Filter(rows,records,now);
        }
    }
}
