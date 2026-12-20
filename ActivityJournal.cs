using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;

namespace LocalWatch
{
    partial class Dashboard
    {
        // Activity identity survives a log rescan, a change of home, and clearing
        // the visible list. Playback/edge cooldowns have separate lifetimes.
        readonly Dictionary<string,DateTime> journalSeen=new Dictionary<string,DateTime>();

        static string ActivityKey(Signal e)
        {
            return e.KillReport || e.Wormhole ? ChannelEventKey(e) : e.BubbleKey;
        }

        List<SoundSite> JournalSites(List<SoundSite> sites)
        {
            if(!running || !config.ExcludedMuteAll)return sites;
            // Never add muted observations to the caller's playback/edge list.
            var mutedSites=new Dictionary<string,SoundSite>(StringComparer.OrdinalIgnoreCase);
            foreach(var area in Areas.Where(a=>a.Zone.Enabled && a.Delay.Audible>0)){
                string key=GroupKey(area);
                if(!IsExcludedSystem(key))continue;
                var star=Tactical.Map.Find(key);
                if(star!=null)key=star.Name;
                SoundSite site;
                if(!mutedSites.TryGetValue(key,out site))mutedSites[key]=site=new SoundSite(key,0);
                site.AddLocal(area.Delay.Audible);
            }
            return mutedSites.Count==0?sites:sites.Concat(mutedSites.Values).ToList();
        }

        bool ShouldRecordSite(Signal report,int change)
        {
            // The raw observation already owns the initial snapshot. A later
            // verification or stand-down is a separate change, not a rescan.
            var key=ActivityKey(report);
            if(!journalSeen.ContainsKey(key))return true;
            if(change==0 || journalSeen.ContainsKey(key+"/rank/"+change))return false;
            journalSeen[key+"/rank/"+change]=journalSeen[key];
            return true;
        }

        internal void RecordActivities(IEnumerable<Signal> reports,IntelFrame frame,DateTime now)
        {
            foreach(var key in journalSeen.Where(p=>p.Value<now).Select(p=>p.Key).ToArray())journalSeen.Remove(key);
            // Keep the individual messages even when a later message in the
            // same batch superseded an earlier risk, ESS alert or departure.
            var cutoff=now.AddSeconds(-config.RiskSeconds);
            var horkCutoff=now.AddMinutes(-10);var essCutoff=now.AddMinutes(-6);
            var active=frame.Watches.Select(w=>w.Latest).Concat(frame.EssAlerts.Values).Concat(frame.Bubbles.OfType<BucketBubble>());
            var recent=reports.Where(e=>e.Time<=now && (e.Time>cutoff ||
                (e.SpecialWatch && e.Time>=horkCutoff) ||
                (e.Kind=="安全" && e.At!=null && frame.MissingReports.ContainsKey(e.At.Id) && frame.MissingReports[e.At.Id].Time==e.Time) ||
                (e.EssTheft && (e.EssEndUtc>now || e.Time>essCutoff))));
            foreach(var e in recent.Concat(active).OrderBy(e=>e.Time))RecordChannelActivity(e,frame,now);
        }

        void RecordChannelActivity(Signal e,IntelFrame frame,DateTime now)
        {
            var bucket=e as BucketBubble;
            bool special=e.SpecialWatch && e.Kind=="危险";
            bool discrete=e.KillReport || e.Wormhole;
            if(!discrete && bucket==null && e.Kind!="危险" && e.Kind!="安全" && !e.PartialDeparture)return;
            string key=ActivityKey(e);
            bool update=journalSeen.ContainsKey(key);
            if(update && (e.Scan==null || journalSeen.ContainsKey(key+"/scan/"+e.Scan.Summary)))return;
            var expiry=now.AddSeconds(IntelFrame.ClearHistorySeconds);
            journalSeen[key]=expiry;
            if(e.Scan!=null)journalSeen[key+"/scan/"+e.Scan.Summary]=expiry;
            Tactical.StampJump(e);
            var site=new SoundSite(e.At==null?e.Channel:e.At.Name,e.Jumps);
            site.AddReport(e);
            string cause;
            int tone=config.RangeTone(e.Jumps);
            string note=null,source=e.Local?"本地":"频道";
            if(special){
                cause=String.IsNullOrEmpty(e.SpecialTag)?"霍尔吉森活动报告":e.SpecialTag;
                note="霍尔吉森活动报告 "+cause+" "+e.ShortTime+" "+e.Text;
                tone=3;
            }else if(discrete){
                cause=e.OwnLoss?"队友自损":e.Wormhole?"虫洞活动":"击毁消息";
                note=e.Channel+"  ·  "+e.Detail;tone=e.OwnLoss?2:1;
            }else if(bucket!=null){
                cause=bucket.Kind;note=bucket.Summary+"  ·  "+DisplayTime.Both(bucket.Time);
                source="MTU";
            }else if(e.Kind=="安全" || e.PartialDeparture){
                cause=e.PartialDeparture?"去向不明":"安全报告";tone=1;
            }else{
                cause=update?"补充详情":e.EssTheft?"ESS 预警":LocalWatch.Tactical.BucketLossReport(e)?"MTU 损失":"危险情报";
                if(frame!=null){
                    foreach(var watch in frame.Watches.Where(w=>w.Latest.BubbleKey==e.BubbleKey))site.AddWatch(watch);
                    site.AddRecords(frame.Records,frame.StandDown);
                    if(site.Ranks.Count>0){
                        int rank=site.Ranks.Values.Max();
                        journalSeen[key+"/rank/"+rank]=expiry;
                        if(!update)cause=site.Reason(rank);
                    }
                }
            }
            RecordSound(tone,e.Jumps,false,cause,site,note,source,e.At!=null,
                e.ReportKillId>0?new Battle{Id=e.ReportKillId}.Link:null);
        }
    }

    partial class Tactical
    {
        // Feed.Add receives the entire universe. Only journal our three feeds
        // and live map hits, once per KM even when the tab or filter changes.
        readonly HashSet<long> journalKills=new HashSet<long>();
        void RecordVisibleBattle(Battle hit,DateTime now)
        {
            if(hit.Id<=0 || journalKills.Contains(hit.Id) || (hit.Npc && Get<CheckBox>("Pvp").IsChecked==true))return;
            if(KbGroupOf(hit)<0 && (!OnCurrentMap(hit) || hit.ShipId==60244 || hit.ShipId==92183 ||
                hit.Time<now.AddSeconds(-Math.Max(KillDotMinutes*60,config.BubbleSeconds)) || hit.Time>now.AddMinutes(1)))return;
            Star star;
            if(!Map.Stars.TryGetValue(hit.SystemId,out star))return;
            journalKills.Add(hit.Id);
            int hops;if(!jumps.TryGetValue(star.Id,out hops))hops=-1;
            string hull=String.IsNullOrWhiteSpace(hit.Ship)?"Type "+hit.ShipId:hit.Ship;
            string note=star.DualName+"  ·  "+DisplayTime.Both(hit.Time)+"\n"+hull+"  "+hit.Alliance+
                "  ·  "+hit.Amount+" ISK  ·  "+hit.Attackers+" 攻击者"+(hit.Npc?"  NPC":"");
            board.RecordSound(1,hops,false,"zKB 战报",new SoundSite(star.Name,hops),note,"zKB",primary:hit.Link);
        }
    }
}
