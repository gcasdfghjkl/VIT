using System;
using System.Linq;
using System.Collections.Generic;

namespace LocalWatch
{
    enum Cue { Initial, Details, Suspected, Confirmed, Clear, KillBurst, MassEntry, Horkkisen, Local, BigLoss, Wormhole, KillReport, OwnLoss, BattleReport, NotablePilot, FavoritePilot }

    // One observation per system, even if several screens or channels see it.
    sealed class SoundSite
    {
        public readonly string Place;
        public int Hops,Count,LocalCount;
        public Signal Report,EssAlert;
        public readonly List<string> Evidence=new List<string>();
        public bool LowPriority;
        public bool Local {get{return LocalCount>0;}}
        public readonly HashSet<string> Facts=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> Suspects=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> Confirmed=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly Dictionary<string,int> Ranks=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> Groups=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> Fallbacks=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public readonly List<string> Details=new List<string>();
        readonly Dictionary<int,string> levels=new Dictionary<int,string>();
        public const string FallbackLabel="回退普通预警";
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
            if(e.Scan!=null)Facts.Add("scan/DScan "+e.Scan.Summary);
            foreach(string ship in e.Hull.Split(new[]{" / "},StringSplitOptions.RemoveEmptyEntries))Facts.Add("ship/"+ship);
            foreach(string tag in e.Tags.Split(new[]{' ','·'},StringSplitOptions.RemoveEmptyEntries))
                if(tag!="nv")Facts.Add("tag/"+tag);
        }
        public void AddWatch(PilotWatch w)
        {
            AddReport(w.Latest);
            LowPriority=false;
            Suspects.Add(w.Label);
            Ranks[w.Label]=w.Rank;levels[w.Rank]=w.Level;
            if(w.Rank>=3)Confirmed.Add(w.Label);
            string text=w.Label+" · "+w.Level;
            if(w.Rank==5){
                var partners=w.Partners;
                if(partners==null || partners.Length==0)partners=new[]{w.PartnerName};
                // Every endpoint carries the full connected component. A smaller group
                // after a death only removes members; it must not sound like a new one.
                if(!String.IsNullOrEmpty(w.GroupKey))Groups.UnionWith(w.GroupKey.Split('|'));
                else{Groups.Add(w.Label);Groups.UnionWith(partners.Where(n=>!String.IsNullOrEmpty(n)));}
                text+=" · 轻拦联判："+String.Join("、",partners);
            }
            if(w.Whaler)text+=" · 捕鲸者（可能威胁超旗 / 泰坦）";
            if(w.Firepower)text+=" · 活跃隐投火力";
            Evidence.Add(text);
            if(!String.IsNullOrWhiteSpace(w.Tags.RecordText))Details.Add(w.Label+" · "+w.Tags.RecordText);
        }
        public void AddRecords(IDictionary<string,CovertRecord> records,HashSet<string> standDown=null)
        {
            foreach(string name in Facts.Where(f=>f.StartsWith("pilot/")).Select(f=>f.Substring(6)).Union(Ranks.Keys,StringComparer.OrdinalIgnoreCase)){
                CovertRecord r=null;
                if(records!=null)records.TryGetValue(name,out r);
                if(r!=null){
                    if(!String.IsNullOrWhiteSpace(r.Source))Details.Add(name+" · 标记来源："+r.Source);
                    if(!String.IsNullOrWhiteSpace(r.Tags.RecordText))Details.Add(name+" · "+r.Tags.RecordText);
                    if(!Ranks.ContainsKey(name) && r.Firepower)Details.Add(name+" · 活跃隐投火力");
                }
                if(Ranks.ContainsKey(name) || Report==null || !Report.Targets.Contains(name,StringComparer.OrdinalIgnoreCase))continue;
                if(r!=null && r.DeathTicks>0 && r.DeathTicks>=Report.Time.Ticks)continue;
                bool reverted=standDown!=null && standDown.Contains(name);
                if(!reverted && (r==null || r.State!="已回退" || r.SeenTicks!=Report.Time.Ticks))continue;
                int rank=r==null?0:r.Rank;
                Fallbacks.Add(name);Details.Add(name+" · 本次已回退"+(rank>=3?" · 确认投子":rank==2?" · 疑似投子":""));
            }
        }
        // Compare the actual pilot levels, not just the two shared audio motifs.
        // An association disappearing (including a KM) is not ordinary-hull evidence.
        public int ChangeSince(SoundSite old,HashSet<string> announced)
        {
            if(!Groups.IsSubsetOf(announced))return 5;
            int change=0;
            foreach(var p in Ranks){
                if(p.Value==5 && Groups.Count>0)continue;
                int prior=0;
                if(old!=null)old.Ranks.TryGetValue(p.Key,out prior);
                if(p.Value>prior)change=Math.Max(change,p.Value);
            }
            if(change>0)return change;
            if(old!=null && Fallbacks.Any(n=>old.Ranks.ContainsKey(n)))return -1;
            return 0;
        }
        public string Reason(int change)
        {
            string level;
            return change<0?FallbackLabel:levels.TryGetValue(change,out level)?level:change>=3?PilotWatch.HistoryLabel:"疑似隐投";
        }
        public bool Restored(SoundSite old)
        {
            return old!=null && old.Report!=null && Report!=null && Report.Time<=old.Report.Time &&
                old.Ranks.Any(p=>!Ranks.ContainsKey(p.Key) || Ranks[p.Key]<p.Value);
        }
        public bool GroupEcho(SoundSite old)
        {
            return Groups.Count>0 && Ranks.Values.All(r=>r==5) && (old==null || !Groups.IsSubsetOf(old.Groups)) &&
                (Report==null || Report.Targets.All(Ranks.ContainsKey));
        }
        public static HashSet<string> KnownGroups(IEnumerable<SoundSite> sites)
        {
            return new HashSet<string>(sites.SelectMany(s=>s.Groups),StringComparer.OrdinalIgnoreCase);
        }
    }
    sealed class Notice
    {
        public SoundSite Site;
        public int Tone,Priority;
        public Cue Cue;
        public string Cause;
        public Dictionary<SoundSite,int> Linked;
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
            public SoundSite Previous;
            public void Observe(SoundSite site,int tone)
            {
                Active=true;Previous=site;Level=tone;
                Peak=Math.Max(Peak,site.Count);Facts.UnionWith(site.Facts);
                Suspects.UnionWith(site.Suspects);Confirmed.UnionWith(site.Confirmed);
            }
        }
        readonly Dictionary<string,State> states=new Dictionary<string,State>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<Cue,long> lastCue=new Dictionary<Cue,long>();
        readonly HashSet<string> announced=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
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
        internal void Correct(SoundSite site,HashSet<string> keys)
        {
            State state;
            if(states.TryGetValue(site.Place,out state) && state.Previous!=null && state.Previous.Report!=null &&
                keys.Contains(state.Previous.Report.BubbleKey) && site.Report!=null && keys.Contains(site.Report.BubbleKey)){
                state.Previous=site;state.Facts.UnionWith(site.Facts);
            }
        }
        public Notice Next(Settings settings,IEnumerable<SoundSite> input,long now)
        {
            if(now<available)return null;
            var sites=input.Where(p=>settings.RangeTone(p.Hops)>0).OrderBy(p=>p.Hops).ThenBy(p=>p.Place).ToList();
            announced.IntersectWith(sites.SelectMany(s=>s.Groups));
            var active=new HashSet<string>(sites.Select(p=>p.Place),StringComparer.OrdinalIgnoreCase);
            foreach(var key in states.Keys.ToArray()){
                if(active.Contains(key))continue;
                states[key].Active=false;states[key].LocalCount=0;states[key].Previous=null;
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
                int change=site.ChangeSince(state.Previous,announced);
                bool confirmed=change>=3 || site.Confirmed.Any(n=>!site.Ranks.ContainsKey(n) && !state.Confirmed.Contains(n));
                bool suspected=change>0 || site.Suspects.Any(n=>!site.Ranks.ContainsKey(n) && !state.Suspects.Contains(n));
                bool fallback=change<0;
                bool more=!first && site.Count>state.Peak;
                bool arrival=site.LocalCount>state.LocalCount;
                if(!site.Local)state.LocalCount=0;
                bool detail=!first && !site.Facts.IsSubsetOf(state.Facts);
                bool due=site==sites[0] && settings.Repeat>0 && now-state.Last>=settings.Repeat*1000L;
                bool entered=!state.Active;
                state.Seen=now;
                if(change==0 && !arrival && (site.Restored(state.Previous) || site.GroupEcho(state.Previous))){
                    state.Observe(site,tone);state.Plays=2;continue;
                }
                if(!confirmed&&!suspected&&!fallback&&!more&&!detail&&!arrival){
                    if(site.Groups.Count>0)continue;
                    if(state.Plays>=2 || state.Played.Count>=2 || !(first||entered||tone!=state.Level||due))continue;
                }
                var cue=confirmed?Cue.Confirmed:suspected?Cue.Suspected:fallback?Cue.Initial:arrival?Cue.Local:more||detail?Cue.Details:site.Local?Cue.Local:Cue.Initial;
                if(!CanPlayCue(cue,now))continue;
                int priority=(due&&!first&&!entered&&!arrival&&tone==state.Level&&(cue==Cue.Initial||cue==Cue.Local)?0:100)+
                    (site.Local?45:0)+(site.LowPriority?-30:0)+tone*10+(confirmed?35:suspected?30:more?10:detail?5:0);
                if(best==null||priority>best.Priority)best=new Notice{Site=site,Tone=tone,Cue=cue,Priority=priority,
                    Cause=change!=0?site.Reason(change):confirmed?PilotWatch.HistoryLabel:suspected?"疑似隐投":arrival?"本地进人":more?"人数增加":detail?"补充详情":
                        first?"首次":entered?"再现":tone!=state.Level?"换档":"重复"};
            }
            // Commit the partner snapshot with playback, not on the next tick:
            // a KM can break the association while the audio player is busy.
            if(best!=null && best.Site.Groups.Count!=0)
                best.Linked=sites.Where(s=>s!=best.Site && !s.Local && s.Groups.IsSubsetOf(best.Site.Groups) &&
                    s.GroupEcho(states[s.Place].Previous)).ToDictionary(s=>s,s=>settings.RangeTone(s.Hops));
            return best;
        }
        public void Played(Notice notice,long now)
        {
            var site=notice.Site;var state=states[site.Place];
            state.Observe(site,notice.Tone);state.Last=now;announced.UnionWith(site.Groups);
            if(notice.Linked!=null)foreach(var partner in notice.Linked){
                var linked=states[partner.Key.Place];linked.Observe(partner.Key,partner.Value);linked.Plays=2;
            }
            state.LocalCount=Math.Max(state.LocalCount,site.LocalCount);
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
                // ESS may outlive the ordinary report. Keep it out of audio facts.
                frame.EssAlerts.TryGetValue(id,out site.EssAlert);
                foreach(var w in frame.Watches.Where(w=>w.Latest.At.Id==id))site.AddWatch(w);
                site.AddRecords(frame.Records,frame.StandDown);
                yield return site;
            }
        }
    }
    partial class Dashboard
    {
        readonly SoundPolicy soundPolicy=new SoundPolicy();
        // These are discrete messages, not live hostiles. A log rescan or a later
        // color match must not replay an already presented message.
        readonly Dictionary<string,DateTime> channelSeen=new Dictionary<string,DateTime>();
        readonly Dictionary<Cue,string> channelPending=new Dictionary<Cue,string>();
        static string ChannelEventKey(Signal e)
        {
            return e.ReportKillId>0?"km/"+e.ReportKillId+"/"+e.OwnLoss:String.Join("\u001f",e.Channel,e.Time.Ticks.ToString(),e.Pilot,e.Text);
        }
        internal static string ChannelTitle(Signal e)
        {
            return (e.At==null?"":e.Place+"  /  ")+e.Pilot+(e.KillReport && !String.IsNullOrEmpty(e.Pilot)?"：":"");
        }
        internal void CorrectReports(List<Signal> removed,List<Signal> reports)
        {
            var keys=new HashSet<string>(removed.Select(e=>e.BubbleKey));
            foreach(var row in removed)foreach(var name in row.Targets)keys.Add(row.BubbleKey+"/"+name.ToUpperInvariant());
            if(edge!=null)edge.Retract(keys);
            foreach(var site in Tactical.ChannelSites()){
                soundPolicy.Correct(site,keys);
                SoundSite old;
                if(previousSites.TryGetValue(site.Place,out old) && old.Report!=null && keys.Contains(old.Report.BubbleKey) &&
                    site.Report!=null && keys.Contains(site.Report.BubbleKey))previousSites[site.Place]=site;
            }
            foreach(var name in removed.SelectMany(e=>e.Targets).Distinct(StringComparer.OrdinalIgnoreCase)){
                if(reports.Any(e=>e.Targets.Contains(name,StringComparer.OrdinalIgnoreCase)))continue;
                channelSeen.Remove("favorite/"+name.ToUpperInvariant());channelSeen.Remove("notable/"+name.ToUpperInvariant());
            }
        }
        internal void NotifyChannelReports(IEnumerable<Signal> reports,DateTime now,long? nowMs=null)
        {
            if(exiting || editing || confirmingLocalRisk || (interactive && !startupHandled))return;
            var since=now.AddSeconds(-15);
            foreach(var key in channelSeen.Where(p=>p.Value<now).Select(p=>p.Key).ToArray())channelSeen.Remove(key);
            foreach(var e in reports.Where(r=>r.Kind=="危险" && r.Time>=since && r.Time<=now && r.At!=null && !r.KillReport && !r.Wormhole)){
                if(config.ExcludedMuteAll && IsExcludedSystem(e.At.Name))continue;
                foreach(var name in e.Targets){
                    if(String.IsNullOrWhiteSpace(name))continue;
                    bool favorite=config.Favorites.ContainsKey(name);
                    string note=Notable.Find(name);if(!favorite && note=="")continue;
                    if(favorite)note=e.Channel+" · 频道报敌"+(note==""?"":" · "+note);
                    string key=(favorite?"favorite/":"notable/")+name.ToUpperInvariant();if(channelSeen.ContainsKey(key))continue;
                    channelSeen[key]=now.AddMinutes(3);
                    Tactical.StampJump(e);
                    ShowEdge(favorite?Cue.FavoritePilot:Cue.NotablePilot,1,name+" · "+e.Place,note,distance:e.JumpBadge,reportKey:e.BubbleKey+"/"+name.ToUpperInvariant());
                    RecordSound(1,e.Jumps,false,favorite?"特别关注":"知名角色",new SoundSite(e.Place,e.Jumps){Report=e},name+" · "+note,"频道");
                }
            }
            var recent=reports.Where(e=>(e.KillReport || e.Wormhole) && e.Time>=since && e.Time<=now && !e.SpecialWatch &&
                !(config.ExcludedMuteAll && e.At!=null && IsExcludedSystem(e.At.Name)))
                .OrderBy(e=>e.Time).ToArray();
            foreach(var e in recent){
                Cue cue=e.OwnLoss?Cue.OwnLoss:e.Wormhole?Cue.Wormhole:Cue.KillReport;
                string key=ChannelEventKey(e);
                if(channelSeen.ContainsKey(key))continue;
                channelSeen[key]=now.AddMinutes(3);
                string title=ChannelTitle(e);
                Tactical.StampJump(e);
                ShowEdge(cue,cue==Cue.OwnLoss?2:1,title,e.Text,distance:e.JumpBadge);
                string cause=cue==Cue.Wormhole?"虫洞活动":cue==Cue.OwnLoss?"队友自损":"击毁消息";
                RecordSound(cue==Cue.OwnLoss?2:1,e.Jumps,false,cause,new SoundSite(e.At==null?e.Channel:e.Place,e.Jumps){Report=e},
                    e.Channel+"  ·  "+e.Detail,hasSystem:e.At!=null,primary:e.ReportKillId>0?new Battle{Id=e.ReportKillId}.Link:null);
                if(!muted && config.ChannelSound)channelPending[cue]=key;
            }
            if(muted || !config.ChannelSound){channelPending.Clear();return;}
            if(channelPending.Count==0)return;
            long ms=nowMs??watch.ElapsedMilliseconds;
            foreach(var cue in new[]{Cue.OwnLoss,Cue.Wormhole,Cue.KillReport}){
                string key;
                if(!channelPending.TryGetValue(cue,out key))continue;
                var e=recent.FirstOrDefault(item=>ChannelEventKey(item)==key);
                if(e==null){channelPending.Remove(cue);continue;}
                if(!soundPolicy.CanPlayCue(cue,ms))continue;
                channelPending.Remove(cue);
                int level=cue==Cue.OwnLoss?2:1;
                if(interactive && !Play(level,cue))return;
                soundPolicy.RecordCue(cue,level,ms);
                break;
            }
        }
        internal int ClearCuesPlayed,BurstCuesPlayed,SpikeCuesPlayed,HorkCuesPlayed;
        internal bool NotifyHorkkisen(string title,string detail,long? nowMs=null,bool record=true,string source="本地")
        {
            long now=nowMs??watch.ElapsedMilliseconds;
            ShowEdge(Cue.Horkkisen,3,title,detail,"h/"+detail);
            if(record)RecordSound(3,source=="本地"?0:-1,source=="本地",title,new SoundSite("霍尔吉森",-1),"霍尔吉森特别报告 "+detail,source);
            if(!soundPolicy.CanPlayCue(Cue.Horkkisen,now))return false;
            if(!muted && interactive && !exiting && !editing){
                if(!Play(3,Cue.Horkkisen))return false;
            }else if(muted)return false;
            soundPolicy.RecordCue(Cue.Horkkisen,3,now);
            HorkCuesPlayed++;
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
            string notice="人数大量增长，请注意观察。";
            var site=new SoundSite(systemName,0){LocalCount=totalPop,Count=totalPop};
            RecordSound(3,0,true,excludedSystem?"人数大量增长":"大量进人 +"+delta,site,
                systemName+" "+notice+"（短时 +"+delta+" 人，当前 "+totalPop+" 人）");
            if(!soundPolicy.CanPlayCue(Cue.MassEntry,now))return false;
            if(!muted && interactive && !exiting && !editing){
                if(!Play(3,Cue.MassEntry))return false;
            }else if(muted)return false;
            soundPolicy.RecordCue(Cue.MassEntry,3,now);
            SpikeCuesPlayed++;
            Feedback(notice+" "+systemName+" (+"+delta+")");
            Log((excludedSystem?"[不预警星系] ":"")+systemName+" "+notice+"（短时 +"+delta+" 人，当前 "+totalPop+" 人）",true);
            return true;
        }
        internal bool NotifyAllClear(string systemName,int hops,long? nowMs=null,bool record=true)
        {
            long now=nowMs??watch.ElapsedMilliseconds;
            if(record)ShowEdge(Cue.Clear,1,systemName,"星系安全 · 四跳内及同星座 180 秒无预警","c/"+systemName,distance:Tactical.AlertDistance(systemName,hops));
            if(record)RecordSound(1,hops,false,"解除警报",new SoundSite(systemName,hops));
            if(!config.ChannelSound)return true;
            if(!soundPolicy.CanPlayCue(Cue.Clear,now))return false;
            if(!muted && interactive && !exiting && !editing){
                if(!Play(1,Cue.Clear))return false;
            }else if(muted)return false;
            soundPolicy.RecordCue(Cue.Clear,1,now);
            ClearCuesPlayed++;
            return true;
        }
        internal bool NotifyKillBurst(string groupTitle,int count,long? nowMs=null,string breakdown="")
        {
            long now=nowMs??watch.ElapsedMilliseconds;
            ShowEdge(Cue.KillBurst,2,groupTitle,"2 分钟内出现 "+count+" 条战报");
            RecordSound(2,-1,false,"战报激增 "+count+" 条",new SoundSite(groupTitle,-1),groupTitle+"  ·  2 分钟内出现 "+count+" 条战报"+
                (breakdown==""?"":"\n星系分布　"+breakdown));
            if(!soundPolicy.CanPlayCue(Cue.KillBurst,now))return false;
            if(!muted && interactive && !exiting && !editing){
                if(!Play(2,Cue.KillBurst))return false;
            }else if(muted)return false;
            soundPolicy.RecordCue(Cue.KillBurst,2,now);
            BurstCuesPlayed++;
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
