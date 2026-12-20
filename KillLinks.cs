using System;
using System.Collections.Generic;
using System.Linq;

namespace LocalWatch
{
    // A KM can arrive long after the chat line. Compare combat time (not feed
    // arrival time), victim ID and exact hull. Never use an attacker's identity.
    sealed class KillMatch
    {
        internal readonly string Victim,Hull;
        internal readonly DateTime Posted;
        internal readonly Star SystemHint;
        internal long VictimId;
        internal int Tries;
        internal DateTime Retry;
        internal Battle Match;
        internal bool Ambiguous;
        internal string Link {get{return Match==null?null:Match.Link;}}
        internal string Status {get{
            if(Ambiguous)return "有多份可能的战报，无法唯一确认。";
            if(Match!=null)return "已按受害者、舰型和时间匹配 KM #"+Match.Id;
            if(Victim==null)return "缺少可核对的角色或舰型，未关联战报。";
            if(Expired)return "未收到可唯一匹配的战报。";
            if(VictimId==0 && Tries>=3)return "未能核对受害者身份。";
            return "等待核对 · 战报可能延迟或未公开，收到匹配数据后自动补链。";
        }}
        internal bool Expired {get{return DateTime.UtcNow-Posted>TimeSpan.FromMinutes(30);}}
        internal static string ExplicitLink(Signal signal)
        {
            var ids=CovertKills.Links(signal).Select(p=>p.Key).Distinct().Take(2).ToArray();
            return ids.Length==1?new Battle{Id=ids[0]}.Link:null;
        }
        internal KillMatch(Signal signal)
        {
            Posted=signal.Time;SystemHint=signal.At;
            if(CovertKills.Links(signal).Any()){Ambiguous=true;return;}
            Hull=ChannelIntel.VictimHull(signal);
            if(Hull==null || signal.Local || signal.Time==DateTime.MinValue)return;
            try{
                var names=Lookup.Names(signal.Victim);
                if(names.Length==1 && names[0]==signal.Victim)Victim=names[0];
            }catch(ArgumentException){ /* A structure or malformed name is not a pilot. */ }
        }
        internal bool Observe(Battle hit)
        {
            if(Ambiguous || VictimId<=0 || Hull==null || hit.VictimId!=VictimId || hit.Id<=0 || hit.SystemId<=0 ||
                (Match!=null && hit.Id==Match.Id) || (SystemHint!=null && SystemHint.Id!=hit.SystemId) ||
                hit.Time.Kind!=DateTimeKind.Utc || (Posted-hit.Time).TotalSeconds< -5 || (Posted-hit.Time).TotalMinutes>5 ||
                Ships.Name(hit.ShipId)!=Hull)return false;
            Ambiguous=Match!=null;Match=Ambiguous?null:hit;return true;
        }
    }

    partial class Tactical
    {
        internal IEnumerable<Battle> RecentKills {get{return battles;}}
    }

    partial class Dashboard
    {
        bool lookingUpVictims;
        DateTime nextVictimLookup;
        internal async void ResolveKillVictims()
        {
            var now=DateTime.UtcNow;
            if(!interactive || !startupHandled || exiting || lookingUpVictims || now<nextVictimLookup)return;
            var pending=History.Where(e=>e.Kill!=null && e.Kill.Victim!=null && e.Kill.VictimId==0 &&
                e.Kill.Tries<3 && !e.Kill.Expired && e.Kill.Retry<=now).Take(32).ToArray();
            if(pending.Length==0)return;
            lookingUpVictims=true;nextVictimLookup=now.AddSeconds(6);
            foreach(var entry in pending){entry.Kill.Tries++;entry.Kill.Retry=now.AddMinutes(entry.Kill.Tries);}
            try{
                var victims=await Lookup.Resolve(pending.Select(e=>e.Kill.Victim).Distinct(StringComparer.OrdinalIgnoreCase).ToArray());
                if(exiting)return;
                foreach(var entry in pending){
                    if(!History.Contains(entry))continue;
                    var pilot=victims.FirstOrDefault(p=>p.Found && String.Equals(p.Name,entry.Kill.Victim,StringComparison.OrdinalIgnoreCase));
                    if(pilot==null)continue;
                    entry.Kill.VictimId=pilot.Id;
                    foreach(var hit in Tactical.RecentKills)entry.Kill.Observe(hit);
                    UpdateKillPlace(entry);
                }
            }catch(Exception){nextVictimLookup=DateTime.UtcNow.AddMinutes(1);}
            finally{lookingUpVictims=false;if(!exiting && pending.Contains(historyDetail))RefreshHistoryDetail();}
        }
        internal void MatchPendingKills(Battle battle)
        {
            if(battle.VictimId<=0)return;
            foreach(var entry in History){
                if(entry.Kill==null || entry.Kill.Expired || !entry.Kill.Observe(battle))continue;
                UpdateKillPlace(entry);
                if(entry==historyDetail)RefreshHistoryDetail();
            }
        }
        void UpdateKillPlace(SoundEntry entry)
        {
            var match=entry.Kill;
            if(match.SystemHint!=null || (match.Match==null && !match.Ambiguous))return;
            Star star;
            if(match.Match!=null && Tactical.Map.Stars.TryGetValue(match.Match.SystemId,out star) && star.Plotted){
                entry.Place=star.Name;entry.HasSystem=true;
            }else if(match.Ambiguous){entry.Place=entry.OriginalPlace;entry.HasSystem=false;}
            if(historyWindow!=null)historyWindow.Get<System.Windows.Controls.ListBox>("HistoryRows").Items.Refresh();
        }
        internal void OpenChannelKill(Signal report)
        {
            var key=ChannelEventKey(report);
            var entry=History.FirstOrDefault(e=>e.MessageKey==key);
            string link=KillMatch.ExplicitLink(report)??(entry==null?null:entry.Primary);
            if(link!=null){OpenLink(link);return;}
            if(entry==null){Feedback("未找到可核对的击毁记录");return;}
            if(historyWindow==null || !historyWindow.IsVisible)SetHistory(true);
            ShowHistoryDetail(entry);
        }
    }
}
