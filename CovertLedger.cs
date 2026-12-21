using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Controls;

namespace LocalWatch
{
    // No raw signals or chat bodies are serialized. A kill has its own clock and location.
    public sealed class CovertRecord
    {
        public long PilotId,SeenTicks,DeathTicks,KillId,UntilTicks,DismissedTicks,BucketDismissedTicks,HullTicks,PairSeenTicks;
        internal long RetainTicks {get{return Math.Max(SeenTicks,Math.Max(DismissedTicks,BucketDismissedTicks));}}
        public int BeforePair;
        public int Rank,SystemId,DeathSystem;
        public bool Firepower,Manual;
        public string State="暂无记录",Hull="",Source="";
        public List<int> Trail=new List<int>();
        public int? White,Black,Blops;
        internal bool Priority,ManualReview,AutoReviewEligible;
        internal string ReviewReason="";
        internal bool DirectReviewHull;
        // Transient, value-only evidence so a correction restores the exact streak.
        internal long HorkSeen,HorkUntil;
        internal bool HorkReviewAt(DateTime now){return HorkUntil>now.Ticks && HorkSeen>Math.Max(DeathTicks,DismissedTicks);}
        long latestBare,secondBare,thirdBare,fourthBare,fifthBare;
        internal int BareCount {get{
            long cutoff=Math.Max(DeathTicks,DismissedTicks);
            return fifthBare>cutoff?5:fourthBare>cutoff?4:thirdBare>cutoff?3:secondBare>cutoff?2:latestBare>cutoff?1:0;
        }}
        internal void ClearBare(){latestBare=secondBare=thirdBare=fourthBare=fifthBare=0;}
        internal void ObserveReview(Signal e,bool hork,bool enabled)
        {
            bool bare=enabled && !hork && !e.Inferred && String.IsNullOrEmpty(e.Observation==null?e.Hull:e.Observation.Hull);
            if(!bare || !ActiveAt(e.Time))ClearBare();
            if(!bare)return;
            fifthBare=fourthBare;fourthBare=thirdBare;thirdBare=secondBare;
            secondBare=latestBare;latestBare=e.Time.Ticks;
        }
        internal Threat.ActivityTags Tags;
        // Keep transient verification state on the exact record, not on a name
        // that may have been cleared or retracted while the request was running.
        internal DateTime CheckUntil;
        internal string Verification="",VerificationDetail="";
        internal bool Reviewing {get{return Verification.EndsWith("核验中",StringComparison.Ordinal);}}
        internal string RetryHint {get{
            if(CheckUntil<=DateTime.UtcNow || !(Verification.Contains("限流") || Verification.Contains("失败") || Verification.Contains("超时")))return "";
            return CheckUntil.ToLocalTime().ToString("HH:mm:ss")+" 后可重试";
        }}
        internal bool ActiveAt(DateTime now){return UntilTicks>now.Ticks && SeenTicks>Math.Max(DeathTicks,DismissedTicks);}
        internal string ReviewStatus {get{
            if(SeenTicks<=DeathTicks || SeenTicks<=DismissedTicks)return "";
            if(Verification!="" && (CheckUntil==default(DateTime) || CheckUntil>DateTime.UtcNow))return Verification;
            return (ManualReview || AutoReviewEligible) && UntilTicks>DateTime.UtcNow.Ticks?"排队核验":"";
        }}
        internal string Counters {get{
            var text=Tags.RecordText;
            if(text!="")return Tags.StatsOk && Tags.RecheckAt>DateTime.UtcNow?text:"上次"+text;
            if(!White.HasValue && !Black.HasValue)return "";
            return "上次诱导记录：白："+(White.HasValue?White.ToString():"—")+" 黑："+(Black.HasValue?Black.ToString():"—");
        }}
        internal string ReviewHelp(string status)
        {
            string detail;
            switch(status){
                case "排队核验":case "等待核验":detail="等待查询角色 ID 和 zKB 历史，本次尚无核验结果。";break;
                case "ESI 核验中":detail="正在用角色名核对 ESI 角色 ID。";break;
                case "ESI 未匹配":detail="ESI 未返回匹配的角色 ID，未查询 zKB。";break;
                case "ESI 身份不符":detail="角色名或 ID 与本机记录不一致，未采用该身份。";break;
                case "ESI 查询失败":detail="未能取得有效的角色 ID，本次未查询 zKB。";break;
                case "ESI 限流":detail="ESI 返回 429，暂缓核验角色 ID。";break;
                case "ESI 查询超时":detail="角色 ID 查询超时，本次未查询 zKB。";break;
                case "zKB 核验中":detail="角色 ID 已匹配，正在查询 zKB 统计和损失首页。";break;
                default:
                    if(status!=Verification)return status;
                    detail=VerificationDetail!=""?VerificationDetail:status==Tags.Verification?Threat.ReviewDetail(Tags):"";
                    break;
            }
            return String.Join("\n",new[]{status,ReviewReason,detail,status==Verification?RetryHint:""}.Where(x=>!String.IsNullOrEmpty(x)));
        }
        internal void ResetReview(){ManualReview=false;CheckUntil=default(DateTime);Verification="";VerificationDetail="";ReviewReason="";}
        internal CovertRecord Snapshot()
        {
            var copy=(CovertRecord)MemberwiseClone();
            copy.Trail=new List<int>(Trail);
            return copy;
        }
        internal void Merge(Threat.ActivityTags t)
        {
            Tags=t;
            if(t.WhiteKnown)White=t.White;
            if(t.BlackKnown)Black=t.Black;
            if(t.BlopsKnown){Blops=t.Blops;Firepower=t.Blops>=5;}
            if(!Manual && SeenTicks>DismissedTicks && (t.Rank>Rank || (Rank==1 && t.BlopsKnown))){
                Rank=t.Rank;Source=Rank==0?"":"zKillboard 历史核验";
            }
        }
        internal static void Normalize(Settings s,DateTime now)
        {
            var records=new Dictionary<string,CovertRecord>(StringComparer.OrdinalIgnoreCase);
            if(s.Covert!=null)foreach(var p in s.Covert){
                var r=p.Value;
                if(r==null || String.IsNullOrWhiteSpace(p.Key) || p.Key.Length>37 || r.Rank<0 || r.Rank>3 || r.SeenTicks<0 || r.SeenTicks>now.Ticks || r.DeathTicks<0 || r.DeathTicks>now.Ticks)continue;
                if(r.Rank<2 && r.RetainTicks<now.AddDays(-1).Ticks)continue;
                r.Trail=(r.Trail??new List<int>()).Take(5).ToList();
                r.Tags=new Threat.ActivityTags{White=r.White??0,Black=r.Black??0,WhiteKnown=r.White.HasValue,BlackKnown=r.Black.HasValue,Blops=r.Blops??0,BlopsKnown=r.Blops.HasValue,Cyno=(int)Math.Min(int.MaxValue,(long)(r.White??0)+(r.Black??0))};
                if(r.UntilTicks<=now.Ticks && (r.State=="预警中" || r.State=="移动中"))r.State="已失联";
                records[p.Key]=r;
            }
            foreach(var p in s.PilotTags)if((PilotTagSet.Parse(p.Value)&PilotTag.Dropper)!=0 && !records.ContainsKey(p.Key))records[p.Key]=new CovertRecord{Rank=2,Manual=true,Source="旧版标记"};
            s.Covert=records;
        }
    }

    partial class Tactical
    {
        void SetIdentity(string name,int rank)
        {
            CovertRecord r;
            if(!config.Covert.TryGetValue(name,out r))r=config.Covert[name]=new CovertRecord();
            r.Rank=rank;r.Manual=rank>0;r.Source=rank==3?"手动确认":rank==2?"手动疑似":"";
            r.DismissedTicks=rank==0?DateTime.UtcNow.Ticks:0;
            if(rank==0)r.ResetReview();
        }
        // Before-images live only in RAM, long enough for delayed screen evidence.
        readonly Dictionary<string,SortedDictionary<long,CovertRecord>> beforeSightings=
            new Dictionary<string,SortedDictionary<long,CovertRecord>>(StringComparer.OrdinalIgnoreCase);
        internal bool RetractPilots(IEnumerable<Signal> removed)
        {
            RetractBucketPilots(removed);
            bool changed=false;
            foreach(var e in removed.OrderBy(x=>x.Time))foreach(var name in e.Targets){
                long stamp;
                if(config.AutoBuckets.TryGetValue(name,out stamp) && stamp==e.Time.Ticks){RemoveAutoBucket(name);changed=true;}
                SortedDictionary<long,CovertRecord> history;CovertRecord prior,current;
                if(!beforeSightings.TryGetValue(name,out history) || !history.TryGetValue(e.Time.Ticks,out prior) ||
                    !config.Covert.TryGetValue(name,out current) || current.DeathTicks>=e.Time.Ticks)continue;
                // Roll back from the earliest affected observation. ObservePilots
                // then reapplies surviving reports, including same-second sightings.
                foreach(long time in history.Keys.Where(k=>k>=e.Time.Ticks).ToArray())history.Remove(time);
                if(prior!=null)prior.ResetReview();
                changed=true;
                if(current.Manual || current.DismissedTicks>=e.Time.Ticks){
                    if(prior==null)prior=new CovertRecord();
                    prior.Manual=current.Manual;prior.Rank=current.Rank;prior.Source=current.Source;
                    prior.DismissedTicks=current.DismissedTicks;
                }
                if(current.BucketDismissedTicks>=e.Time.Ticks){
                    if(prior==null)prior=new CovertRecord();
                    prior.BucketDismissedTicks=current.BucketDismissedTicks;
                }
                if(prior==null)config.Covert.Remove(name);else config.Covert[name]=prior;
            }
            return changed;
        }
        bool EndSighting(string name,Signal departure)
        {
            CovertRecord r;
            if(!config.Covert.TryGetValue(name,out r) || r.SystemId!=departure.At.Id || r.SeenTicks>departure.Time.Ticks ||
                r.SeenTicks<=r.DeathTicks || r.State=="已离开" || r.UntilTicks<departure.Time.Ticks)return false;
            // Keep historical sightings, KM and counters, but detach the live identity.
            // Replacing the object also invalidates in-flight checks for this visit.
            r=config.Covert[name]=r.Snapshot();
            r.State="已离开";r.UntilTicks=Math.Min(r.UntilTicks,departure.Time.Ticks);r.PilotId=0;
            r.ResetReview();r.Priority=r.AutoReviewEligible=r.Firepower=false;
            r.HorkSeen=r.HorkUntil=0;r.ClearBare();r.DirectReviewHull=false;
            r.BeforePair=0;r.PairSeenTicks=0;
            if(!r.Manual){r.Rank=0;r.Source="";}
            long stamp;
            if(config.AutoBuckets.TryGetValue(name,out stamp) && stamp<=departure.Time.Ticks)RemoveAutoBucket(name);
            r.BucketDismissedTicks=Math.Max(r.BucketDismissedTicks,departure.Time.Ticks);
            beforeSightings.Remove(name);
            return true;
        }
        internal bool ObservePilots(IEnumerable<Signal> rows,DateTime now)
        {
            bool dirty=false;
            long cutoff=now.AddSeconds(-Math.Max(600,config.RiskSeconds)).Ticks;
            foreach(var pair in beforeSightings.ToArray()){
                while(pair.Value.Count>0 && pair.Value.First().Key<cutoff)pair.Value.Remove(pair.Value.First().Key);
                if(pair.Value.Count==0)beforeSightings.Remove(pair.Key);
            }
            foreach(var key in config.Covert.Where(p=>p.Value.Rank<2 && p.Value.RetainTicks<now.AddDays(-1).Ticks).Select(p=>p.Key).ToArray()){
                config.Covert.Remove(key);dirty=true;
            }
            var events=rows.Where(e=>e.At!=null && !e.Local && e.Time<=now && e.Time.Ticks>config.AutoMarksSince &&
                (e.Kind=="安全" || e.PartialDeparture || (e.Kind=="危险" && (!e.SpecialWatch || e.At.Id==ChannelIntel.HorkkisenId) && !e.KillReport && !e.Wormhole && e.ScanId==null && e.Scan==null && e.Time.Ticks>cutoff))).OrderBy(e=>e.Time).ToList();
            var systems=new Dictionary<int,HashSet<string>>();
            foreach(var e in events)if(e.Kind=="安全" && e.DuPilot==null && !systems.ContainsKey(e.At.Id))systems[e.At.Id]=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> present;
            if(systems.Count>0)foreach(var p in config.Covert)if(systems.TryGetValue(p.Value.SystemId,out present))present.Add(p.Key);
            foreach(var e in events){
                if(e.DuPilot!=null){dirty|=EndSighting(e.DuPilot,e);continue;}
                if(e.Kind=="安全"){
                    foreach(var pilot in systems[e.At.Id])dirty|=EndSighting(pilot,e);
                    continue;
                }
                bool hork=e.At.Id==ChannelIntel.HorkkisenId;
                if(hork && e.Inferred)continue;
                bool bucket=!hork && !e.Inferred && !BucketLossReport(e) && ChannelIntel.BucketReport(e);
                foreach(var name in e.Targets){
                    if(String.IsNullOrWhiteSpace(name) || name.Length>37 || String.Equals(name,e.Pilot,StringComparison.OrdinalIgnoreCase))continue;
                    // Horkkisen rosters are not reconciled; a partial headcount or
                    // >16 pilots invalidates hull pairing, not the explicit names.
                    if(!hork && e.Observation!=null && !e.Observation.Names.Contains(name,StringComparer.OrdinalIgnoreCase) && !String.Equals(name,e.HullFollowupPilot,StringComparison.OrdinalIgnoreCase))continue;
                    if(e.Inferred && CovertRules.PilotHull(e,name)=="")continue;
                    CovertRecord r;
                    bool existed=config.Covert.TryGetValue(name,out r);
                    if(!existed)r=config.Covert[name]=new CovertRecord();
                    if(bucket && e.Time.Ticks>r.BucketDismissedTicks && RememberBucket(name,e.Time.Ticks))dirty=true;
                    // A same-second copy or move must not cancel an outstanding staging check.
                    if(hork && e.Time.Ticks==r.SeenTicks && r.ActiveAt(now)){
                        r.HorkSeen=r.SeenTicks;r.HorkUntil=r.UntilTicks;
                    }
                    if(e.Time.Ticks<=Math.Max(r.SeenTicks,r.DeathTicks))continue;
                    if(systems.TryGetValue(e.At.Id,out present))present.Add(name);
                    SortedDictionary<long,CovertRecord> history;
                    if(!beforeSightings.TryGetValue(name,out history))beforeSightings[name]=history=new SortedDictionary<long,CovertRecord>();
                    history[e.Time.Ticks]=existed?r.Snapshot():null;
                    dirty=true;
                    bool moving=r.SystemId!=0 && r.SystemId!=e.At.Id && r.UntilTicks>e.Time.Ticks;
                    r.ObserveReview(e,hork,config.AutoCovertReview && config.ReviewBare);
                    if(r.SystemId!=e.At.Id){r.Trail.Insert(0,e.At.Id);if(r.Trail.Count>5)r.Trail.RemoveAt(5);}
                    r.SystemId=e.At.Id;r.SeenTicks=e.Time.Ticks;
                    r.State=moving?"移动中":"预警中";
                    string hull=CovertRules.PilotHull(e,name);
                    r.DirectReviewHull=!e.Inferred && hull!="";
                    if(hull!=""){r.Hull=hull;r.HullTicks=r.SeenTicks;}
                    if(hull==Ships.Name(33697) && !r.Manual && r.SeenTicks>r.DismissedTicks){r.Rank=3;r.Source="现场掘金者";}
                    r.Priority=r.Rank>=2 || CovertRules.HasDirectClue(e);
                    r.UntilTicks=e.Time.AddSeconds(r.Rank>=3?300:r.Priority?180:config.RiskSeconds).Ticks;
                    if(hork){r.HorkSeen=r.SeenTicks;r.HorkUntil=r.UntilTicks;}
                }
            }
            RefreshReviewPermissions(now);
            return dirty;
        }
        internal bool UpdateLedger(IntelFrame frame,List<Signal> rows,DateTime now)
        {
            bool dirty=false;
            var watches=frame.Watches.Where(w=>!String.IsNullOrEmpty(w.Name)).ToLookup(w=>w.Name,StringComparer.OrdinalIgnoreCase);
            foreach(var pair in config.Covert){
                var r=pair.Value;
                if(r.SeenTicks<=r.DeathTicks || r.State=="已离开")continue;
                var w=watches[pair.Key].FirstOrDefault();
                long until=r.UntilTicks;string state=r.State;
                if(w!=null && w.Latest.Time.Ticks==r.SeenTicks){
                    until=w.Until.Ticks;r.Priority=true;
                    if(state!="移动中")state="预警中";
                    if(w.Rank==5 && !w.IsTackle && !r.Manual && r.Rank<3 && r.SeenTicks>r.DismissedTicks){r.BeforePair=r.Rank;r.PairSeenTicks=r.SeenTicks;r.Rank=3;r.Source="轻拦联判";dirty=true;}
                }else if(frame.StandDown.Contains(pair.Key)){state="已回退";until=r.SeenTicks+TimeSpan.FromSeconds(config.RiskSeconds).Ticks;}
                else{
                    until=Math.Min(until,r.SeenTicks+TimeSpan.FromSeconds(config.RiskSeconds).Ticks);
                    if(until<=now.Ticks)state="已失联";
                }
                if(state!=r.State || until!=r.UntilTicks){r.State=state;r.UntilTicks=until;dirty=true;}
            }
            return dirty;
        }
        void AddLedgerMenus(ContextMenu menu)
        {
            var now=DateTime.UtcNow;
            var sorted=config.Covert.OrderByDescending(p=>p.Value.UntilTicks>now.Ticks).ThenByDescending(p=>Math.Max(p.Value.DeathTicks,p.Value.SeenTicks)).ToArray();
            Action<string,Func<CovertRecord,bool>> group=(title,match)=>{
                var list=new MenuItem{Header=title};
                foreach(var p in sorted.Where(x=>match(x.Value))){
                    var name=p.Key;var r=p.Value;Star star;
                    string loc=Map.Stars.TryGetValue(r.SystemId,out star)?star.Region+" / "+star.DisplayName:"";
                    string seen=r.SeenTicks==0?"":new DateTime(r.SeenTicks,DateTimeKind.Utc).ToLocalTime().ToString("MM-dd HH:mm:ss");
                    string hull=r.Hull+(r.HullTicks>0 && r.HullTicks<r.SeenTicks?"（记忆）":"");
                    string status=Chart.VisibleReview(r);
                    var item=new MenuItem{Header=name+(r.Rank>0?(r.Manual?" [手动]":" [自动]"):"")+"   "+r.State+"   "+loc+"   "+seen+"   "+hull+"   "+status,
                        ToolTip=String.Join("\n",new[]{status,r.Counters,r.Tags.Known?r.Tags.Status:""}.Where(x=>x!="").Distinct())};
                    if(star!=null){var go=new MenuItem{Header="定位最后目击 · "+loc};go.Click+=delegate{Select(star,true);};item.Items.Add(go);}
                    var review=new MenuItem{Header="手动核验",IsEnabled=r.ActiveAt(now) && !r.ManualReview && !r.Verification.EndsWith("核验中",StringComparison.Ordinal)};
                    review.Click+=delegate{if(RequestReview(name,r))UpdateOverlay();};item.Items.Add(review);
                    if(r.KillId>0){Star death;var km=new MenuItem{Header="击毁 · "+(Map.Stars.TryGetValue(r.DeathSystem,out death)?death.DisplayName:"")+"  "+DisplayTime.Clock(new DateTime(r.DeathTicks,DateTimeKind.Utc))+" ↗"};km.Click+=delegate{Open(new Battle{Id=r.KillId}.Link);};item.Items.Add(km);}
                    foreach(int rank in new[]{3,2,0}){
                        var mark=new MenuItem{Header=rank==3?"手动确认":rank==2?"手动疑似":"取消标记",IsChecked=rank!=0 && r.Rank==rank};
                        mark.Click+=delegate{
                            ApplyPilotTag(name,PilotTag.Dropper,rank>0,rank);
                        };item.Items.Add(mark);
                    }
                    list.Items.Add(item);
                }
                list.Header=title+" ("+list.Items.Count+")";list.IsEnabled=list.Items.Count>0;menu.Items.Add(list);
            };
            group("预警中",r=>r.UntilTicks>now.Ticks && (r.State=="预警中" || r.State=="移动中"));
            group("确认投子",r=>r.Rank==3);group("疑似投子",r=>r.Rank==2);group("近期目击",r=>r.SeenTicks>=now.AddDays(-1).Ticks);
        }
    }
}
