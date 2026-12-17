using System;
using System.Linq;
using System.Collections.Generic;

namespace LocalWatch
{
    enum Cue { Initial, Details, Suspected, Confirmed, Clear, KillBurst, MassEntry, Horkkisen, Local, BigLoss }

    // One observation per system, even if several screens or channels see it.
    sealed class SoundSite
    {
        public readonly string Place;
        public int Hops,Count,LocalCount;
        public Signal Report;
        public readonly List<string> Evidence=new List<string>();
        public bool LowPriority;
        public bool Local {get{return LocalCount>0;}}
        public readonly HashSet<string> Facts=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> Suspects=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> Confirmed=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public SoundSite(string place,int hops){Place=place;Hops=hops;}
        public void AddLocal(int n)
        {
            Hops=0;LocalCount=Math.Max(LocalCount,n);Count=Math.Max(Count,n);LowPriority=false;
        }
        public void AddReport(Signal e)
        {
            if(Report==null || e.Time>Report.Time)Report=e;
            int n;Int32.TryParse(e.Quantity.Trim('+'),out n);
            Count=Math.Max(Count,Math.Max(1,Math.Max(n,e.Targets.Length)));
            foreach(string name in e.Targets)Facts.Add("pilot/"+name);
            foreach(string ship in e.Hull.Split(new[]{" / "},StringSplitOptions.RemoveEmptyEntries))Facts.Add("ship/"+ship);
            foreach(string tag in e.Tags.Split(new[]{' ','·'},StringSplitOptions.RemoveEmptyEntries))
                if(tag!="nv")Facts.Add("tag/"+tag);
        }
        public void AddWatch(PilotWatch w)
        {
            AddReport(w.Latest);
            LowPriority=false;
            Suspects.Add(w.Name);
            if(w.HasCovertHistory && Confirmed.Add(w.Name))Evidence.Add(w.Tags.Label+" · "+w.Name);
        }
    }
    sealed class Notice
    {
        public SoundSite Site;
        public int Tone,Priority;
        public Cue Cue;
        public string Cause;
    }
    sealed class SoundPolicy
    {
        // #13: All sound types share a 5-second per-type repeat playback cooldown.
        public const long RepeatThresholdMs=5000;
        sealed class State
        {
            public readonly Queue<long> Played=new Queue<long>();
            public readonly HashSet<string> Facts=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public readonly HashSet<string> Suspects=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public readonly HashSet<string> Confirmed=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public long Last,Seen;
            // Rolling quota and continuous episode are independent. Time alone
            // cannot re-arm the same live report.
            public int Peak,Level,Plays,LocalCount;
            public bool Active;
        }
        readonly Dictionary<string,State> states=new Dictionary<string,State>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<Cue,long> lastCue=new Dictionary<Cue,long>();
        long available;
        public bool CanPlayCue(Cue cue,long now)
        {
            if(now<available)return false;
            long prev;
            return !lastCue.TryGetValue(cue,out prev) || now-prev>=RepeatThresholdMs;
        }
        public void RecordCue(Cue cue,int tone,long now)
        {
            lastCue[cue]=now;
            // A risk alert may interrupt an entertainment chime, never the reverse.
            if(cue!=Cue.BigLoss)available=now+Chime.Duration(tone,cue)+80;
        }
        public Notice Next(Settings settings,IEnumerable<SoundSite> input,long now)
        {
            if(now<available)return null;
            var sites=input.Where(p=>settings.RangeTone(p.Hops)>0).OrderBy(p=>p.Hops).ThenBy(p=>p.Place).ToList();
            var active=new HashSet<string>(sites.Select(p=>p.Place),StringComparer.OrdinalIgnoreCase);
            foreach(var key in states.Keys.ToArray()){
                if(active.Contains(key))continue;
                states[key].Active=false;states[key].LocalCount=0;
                if(now-states[key].Seen>=60000)states.Remove(key);
            }
            Notice best=null;
            foreach(var site in sites){
                State state;
                if(!states.TryGetValue(site.Place,out state))states[site.Place]=state=new State();
                while(state.Played.Count!=0 && now-state.Played.Peek()>=60000)state.Played.Dequeue();
                int tone=settings.RangeTone(site.Hops);
                bool first=state.Level==0;
                if(!state.Active && now-state.Seen>=5000)state.Plays=0;
                bool confirmed=!site.Confirmed.IsSubsetOf(state.Confirmed);
                bool suspected=!site.Suspects.IsSubsetOf(state.Suspects);
                bool more=!first && site.Count>state.Peak;
                bool arrival=site.LocalCount>state.LocalCount;
                if(!site.Local)state.LocalCount=0;
                bool detail=!first && !site.Facts.IsSubsetOf(state.Facts);
                bool due=site==sites[0] && settings.Repeat>0 && now-state.Last>=settings.Repeat*1000L;
                bool entered=!state.Active;
                state.Seen=now;
                if(!confirmed&&!suspected&&!more&&!detail&&!arrival){
                    if(state.Plays>=2 || state.Played.Count>=2 || !(first||entered||tone!=state.Level||due))continue;
                }
                var cue=confirmed?Cue.Confirmed:suspected?Cue.Suspected:arrival?Cue.Local:more||detail?Cue.Details:site.Local?Cue.Local:Cue.Initial;
                if(!CanPlayCue(cue,now))continue;
                int priority=(due&&!first&&!entered&&!arrival&&tone==state.Level&&(cue==Cue.Initial||cue==Cue.Local)?0:100)+
                    (site.Local?45:0)+(site.LowPriority?-30:0)+tone*10+(confirmed?35:suspected?30:more?10:detail?5:0);
                if(best==null||priority>best.Priority)best=new Notice{Site=site,Tone=tone,Cue=cue,Priority=priority,
                    Cause=confirmed?"确认隐投":suspected?"疑似隐投":arrival?"本地进人":more?"人数增加":detail?"补充详情":
                        first?"首次":entered?"再现":tone!=state.Level?"换档":"重复"};
            }
            return best;
        }
        public void Played(Notice notice,long now)
        {
            var site=notice.Site;var state=states[site.Place];
            state.Active=true;state.Last=now;state.Level=notice.Tone;
            state.LocalCount=Math.Max(state.LocalCount,site.LocalCount);
            state.Peak=Math.Max(state.Peak,site.Count);
            state.Facts.UnionWith(site.Facts);state.Suspects.UnionWith(site.Suspects);state.Confirmed.UnionWith(site.Confirmed);
            state.Plays++;state.Played.Enqueue(now);
            while(state.Played.Count>2)state.Played.Dequeue();
            RecordCue(notice.Cue,notice.Tone,now);
        }
    }

    partial class Tactical
    {
        internal IEnumerable<SoundSite> ChannelSites()
        {
            var frame=Chart.Intel;
            foreach(int id in frame.Risk){
                int hops;
                if(!jumps.TryGetValue(id,out hops)||config.RangeTone(hops)==0)continue;
                var site=new SoundSite(Map.Stars[id].Name,hops){LowPriority=frame.LowPriority.Contains(id)};
                Signal e;
                if(frame.ActiveReports.TryGetValue(id,out e))site.AddReport(e);
                foreach(var w in frame.Watches.Where(w=>w.Latest.At.Id==id))site.AddWatch(w);
                yield return site;
            }
        }
    }
    partial class Dashboard
    {
        readonly SoundPolicy soundPolicy=new SoundPolicy();
        internal int ClearCuesPlayed,BurstCuesPlayed,SpikeCuesPlayed,HorkCuesPlayed;
        internal bool NotifyHorkkisen(string title,string detail,long? nowMs=null)
        {
            long now=nowMs??watch.ElapsedMilliseconds;
            ShowEdge(Cue.Horkkisen,3,title,detail,"h/"+detail);
            if(!soundPolicy.CanPlayCue(Cue.Horkkisen,now))return false;
            if(!muted && interactive && !exiting && !editing){
                if(!Play(3,Cue.Horkkisen))return false;
            }else if(muted)return false;
            soundPolicy.RecordCue(Cue.Horkkisen,3,now);
            HorkCuesPlayed++;
            var site=new SoundSite("Horkkisen",-1);
            RecordSound(3,-1,false,title,site);
            if(History.Count>0)History[0].Note="霍尔吉森特别报告 "+detail;
            Feedback("霍尔吉森 "+title);
            Log("[霍尔吉森特别报告] "+detail,true);
            return true;
        }
        internal bool IsExcludedSystem(string systemName)
        {
            if(String.IsNullOrWhiteSpace(systemName) || config.ExcludedSystems==null || config.ExcludedSystems.Count==0)return false;
            var star=Tactical==null?null:Tactical.Map.Find(systemName);
            string canonical=star==null?systemName.Trim():star.Name;
            foreach(string entry in config.ExcludedSystems){
                if(String.Equals(entry,canonical,StringComparison.OrdinalIgnoreCase))return true;
                var ex=Tactical==null?null:Tactical.Map.Find(entry);
                if(ex!=null && star!=null && ex.Id==star.Id)return true;
            }
            return false;
        }
        internal bool NotifyMassEntry(string systemName,int delta,int totalPop,bool excludedSystem=false,long? nowMs=null)
        {
            long now=nowMs??watch.ElapsedMilliseconds;
            ShowEdge(Cue.MassEntry,3,systemName+"   +"+delta,"短时间大量进人  ·  当前 "+totalPop+" 人");
            if(!soundPolicy.CanPlayCue(Cue.MassEntry,now))return false;
            if(!muted && interactive && !exiting && !editing){
                if(!Play(3,Cue.MassEntry))return false;
            }else if(muted)return false;
            soundPolicy.RecordCue(Cue.MassEntry,3,now);
            SpikeCuesPlayed++;
            string notice="人数大量增长，请注意观察。";
            var site=new SoundSite(systemName,0){LocalCount=totalPop,Count=totalPop};
            RecordSound(3,0,true,excludedSystem?"人数大量增长":"大量进人 +"+delta,site);
            if(History.Count>0)History[0].Note=systemName+" "+notice+"（短时 +"+delta+" 人，当前 "+totalPop+" 人）";
            Feedback(notice+" "+systemName+" (+"+delta+")");
            Log((excludedSystem?"[不预警星系] ":"")+systemName+" "+notice+"（短时 +"+delta+" 人，当前 "+totalPop+" 人）",true);
            return true;
        }
        internal bool NotifyAllClear(string systemName,int hops,long? nowMs=null)
        {
            long now=nowMs??watch.ElapsedMilliseconds;
            ShowEdge(Cue.Clear,1,systemName+"   /   "+hops+" 跳","星系安全  ·  已连续 3 分钟无新威胁","c/"+systemName);
            if(!config.ChannelSound)return true;
            if(!soundPolicy.CanPlayCue(Cue.Clear,now))return false;
            if(!muted && interactive && !exiting && !editing){
                if(!Play(1,Cue.Clear))return false;
            }else if(muted)return false;
            soundPolicy.RecordCue(Cue.Clear,1,now);
            ClearCuesPlayed++;
            var site=new SoundSite(systemName,hops);
            RecordSound(1,hops,false,"解除警报",site);
            return true;
        }
        internal bool NotifyKillBurst(string groupTitle,int count,long? nowMs=null)
        {
            long now=nowMs??watch.ElapsedMilliseconds;
            ShowEdge(Cue.KillBurst,2,groupTitle,"2 分钟内出现 "+count+" 条战报");
            if(!soundPolicy.CanPlayCue(Cue.KillBurst,now))return false;
            if(!muted && interactive && !exiting && !editing){
                if(!Play(2,Cue.KillBurst))return false;
            }else if(muted)return false;
            soundPolicy.RecordCue(Cue.KillBurst,2,now);
            BurstCuesPlayed++;
            var site=new SoundSite(groupTitle,-1);
            RecordSound(2,-1,false,"战报激增 "+count+" 条",site);
            Log("zKB 外围战报激增 "+groupTitle+"（2 分钟内 "+count+" 条）",true);
            return true;
        }
        internal List<SoundSite> ActiveSounds(bool includeSilent=false)
        {
            var sites=new Dictionary<string,SoundSite>(StringComparer.OrdinalIgnoreCase);
            if(config.ChannelSound || includeSilent)foreach(var site in Tactical.ChannelSites()){
                if(config.ExcludedMuteAll && IsExcludedSystem(site.Place))continue;
                sites[site.Place]=site;
            }
            if(running)foreach(var area in Areas.Where(a=>a.Zone.Enabled&&a.Delay.Audible>0)){
                string key=GroupKey(area);
                var star=Tactical.Map.Find(key);
                if(star!=null)key=star.Name;
                if(config.ExcludedMuteAll && IsExcludedSystem(key))continue;
                SoundSite site;
                if(!sites.TryGetValue(key,out site))sites[key]=site=new SoundSite(key,0);
                site.AddLocal(area.Delay.Audible);
            }
            return sites.Values.ToList();
        }
    }
}
