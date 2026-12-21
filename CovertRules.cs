using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace LocalWatch
{
    static class CovertRules
    {
        static readonly StringComparer Names=StringComparer.OrdinalIgnoreCase;
        static readonly HashSet<string> protectedHulls=new HashSet<string>(new long[]{33468,33470,33553,34590,77114,89607,32790}
            .Select(Ships.Name).Concat(new[]{"重型拦截舰","截击舰"}),Names);
        static readonly Regex uncertain=new Regex(@"\b(?:no|not|without|none|unsure|perhaps|maybe|possibly|suspected|unknown|possible|probably|likely|d[ -]?scan|heavy\s+(?:inter)?dictors?)\b|不是|没有|未见|并非|不带|无|非|疑似|可能|大概|好像|不确定|也许|似乎|估计|扫描|未知|不明|[?？]",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        static bool Sighting(Signal e)
        {
            return e!=null && e.Kind=="危险" && !e.Local && !e.KillReport && !e.Wormhole && e.ScanId==null && e.Scan==null;
        }
        static bool Explicit(Signal e)
        {
            return Sighting(e) && !e.Likely && e.HullMemoryAt==DateTime.MinValue && !uncertain.IsMatch(e.Text??"");
        }
        // Only trust the original name/ship pairs. Reconciliation can append other
        // pilots and inherited hulls, or remove an individual after a DU or loss.
        internal static string PilotHull(Signal e,string name)
        {
            if(!Explicit(e) || String.IsNullOrWhiteSpace(name) || !e.Targets.Contains(name,Names))return "";
            var raw=e.Observation;
            string hull;
            if(raw!=null){
                int i=Array.FindIndex(raw.Names,n=>Names.Equals(n,name));
                if(i>=0 && raw.Pairs!=null)hull=raw.Pairs[i];
                else if(i==0 && raw.Names.Length==1)hull=raw.Hull;
                else if(e.Inferred && e.Targets.Length==1 && Names.Equals(e.HullFollowupPilot,name))hull=raw.Hull;
                else return "";
            }else{
                if(e.Inferred || e.ReportedGroup || e.Targets.Length!=1 || (e.Quantity!="" && e.Quantity!="1" && e.Quantity!="+1"))return "";
                hull=e.Hull;
            }
            return Canonical(hull);
        }
        static string Canonical(string hull)
        {
            if(String.IsNullOrWhiteSpace(hull) || hull.Contains("/"))return "";
            hull=Ships.Translate(hull.Trim());
            return Ships.IsHull(hull) || Ships.Group(hull)!="" || protectedHulls.Contains(hull)?hull:"";
        }
        static int Alert(string hull)
        {
            if(hull==Ships.Name(33697))return 4;
            string group=Ships.Group(hull);
            return hull==Ships.Name(32880) || hull==Ships.Name(89648) || group=="Covert Ops" || group=="Force Recon Ship" || group=="Blockade Runner"?1:0;
        }
        static int Evidence(string hull)
        {
            if(hull=="")return 0;
            if(Alert(hull)>0 || protectedHulls.Contains(hull))return -1;
            switch(Ships.Group(hull)){
                case "Stealth Bomber":case "Strategic Cruiser":case "Black Ops":case "Combat Recon Ship":
                case "Interdictor":case "Heavy Interdiction Cruiser":case "Interceptor":return -1;
                default:return 1;
            }
        }
        internal static bool HasDirectClue(Signal e){return Explicit(e) && Evidence(Canonical(e.Observation==null?e.Hull:e.Observation.Hull))<0;}
        internal static bool ReviewHull(string hull){return Evidence(Canonical(hull))<0;}
        internal static bool StrongReviewHull(string hull){string value=Canonical(hull);return value!="" && Alert(value)>0;}
        internal static int HullEvidence(Signal e,out string pilot,bool current=false)
        {
            pilot="";
            if(!Sighting(e) || (!current && e.Inferred))return 0;
            string name=e.Observation!=null && e.Observation.Names.Length==1?e.Observation.Names[0]:e.Targets.Length==1?e.Targets[0]:"";
            int kind=Evidence(PilotHull(e,name));
            if(kind>0 && (e.Inferred || e.Colored))return 0;
            if(kind!=0)pilot=name;
            return kind;
        }

        sealed class Contact
        {
            internal PilotWatch Watch;
            internal int Ordinary;
            internal bool Prospect,HadAlert;
            internal DateTime LastEvidence,Until;
            internal readonly List<Contact> Links=new List<Contact>();
        }
        static bool Near(Star a,Star b)
        {
            return a.Id==b.Id || (a.Gates!=null && (a.Gates.Contains(b.Id) || (b.Gates!=null && a.Gates.Any(id=>b.Gates.Contains(id)))));
        }
        // Replay raw sightings, never a previous frame. Group expiry does not write
        // back to individual clocks; new positions replace previous endpoints.
        internal static void Apply(IntelFrame frame,List<Signal> history,DateTime now,int riskSeconds,HashSet<string> marked)
        {
            var contacts=new Dictionary<string,Contact>(Names);
            foreach(var e in history){
                if(e.At==null)continue;
                if(e.Kind=="安全"){
                    foreach(string key in contacts.Where(p=>p.Value.Watch.Latest.At==e.At).Select(p=>p.Key).ToArray())contacts.Remove(key);
                    continue;
                }
                if(!Sighting(e))continue;
                var raw=e.Observation;
                if(e.Targets.Length==0){
                    if(!Explicit(e) || e.Inferred || (raw!=null && raw.Names.Length>0))continue;
                    int level=Alert(Canonical(raw==null?e.Hull:raw.Hull));
                    if(level==0)continue;
                    var area=new PilotWatch{Name="",Evidence=e,Latest=e,Rank=level,Until=e.Time.AddSeconds(level==4?300:180)};
                    contacts["#"+e.At.Id]=new Contact{Watch=area,Until=area.Until};continue;
                }
                foreach(var name in e.Targets){
                    if(String.IsNullOrWhiteSpace(name) || (raw!=null && raw.Names.Length>0 && !raw.Names.Contains(name,Names)))continue;
                    if(e.Inferred && (raw==null || raw.Names.Length==0) && !Names.Equals(name,e.HullFollowupPilot))continue;
                    string hull=PilotHull(e,name);
                    bool tackle=Ships.Group(hull)=="Interdictor" && !e.Inferred;
                    CovertRecord record;frame.Records.TryGetValue(name,out record);
                    bool manual=marked.Contains(name);
                    int identity=Math.Max(manual?2:0,record==null?0:!record.Manual && e.Time.Ticks<=record.PairSeenTicks?record.BeforePair:record.Rank);
                    Contact item;
                    if(!contacts.TryGetValue(name,out item) || e.Time>=item.Until)item=contacts[name]=new Contact();
                    var prior=item.Watch;
                    int kind=Evidence(hull),level=Alert(hull);
                    if(level==4)item.Prospect=true;
                    if(item.Prospect)identity=3;
                    if(level>0 || identity>=2)item.HadAlert=true;
                    // Same-second copies from different clients are one observation.
                    // A screen enhancement cannot independently corroborate a log.
                    if(kind<0){item.Ordinary=0;item.LastEvidence=e.Time;}
                    else if(kind>0 && !e.Colored && !e.Inferred && item.LastEvidence<e.Time){item.Ordinary++;item.LastEvidence=e.Time;}
                    else if(kind>0)kind=0;
                    int rank=Math.Max(level,identity>=2?identity:0);
                    Signal evidence=e;
                    if(kind==0 && prior!=null && !prior.IsTackle && prior.Rank>=rank){rank=prior.Rank;evidence=prior.Evidence;}
                    if(item.Ordinary>=(identity>=3?2:1))rank=0;
                    bool firepower=record!=null && (record.Firepower || record.Rank==1);
                    item.Until=e.Time.AddSeconds(tackle?riskSeconds:rank>=3 || identity>=3?300:rank>0?180:riskSeconds);
                    item.Watch=new PilotWatch{Name=name,Rank=rank,Manual=manual,Latest=e,Evidence=evidence,Until=item.Until,
                        Firepower=firepower,Whaler=Ships.Group(hull)=="Force Recon Ship" && (identity>=2 || firepower),IsTackle=tackle};
                    if(record!=null){
                        item.Watch.Tags=record.Tags;
                        item.Watch.Verification=record.ReviewStatus;
                    }else item.Watch.Verification="无核验记录";
                }
            }
            var recent=contacts.Values.Where(c=>c.Until>now.AddSeconds(-300)).ToList();
            var scouts=recent.Where(c=>!c.Watch.IsTackle && c.Watch.Rank>0 && c.Watch.Name!="").ToList();
            foreach(var tackle in recent.Where(c=>c.Watch.IsTackle))foreach(var scout in scouts){
                var a=tackle.Watch.Latest;var b=scout.Watch.Latest;
                DateTime start=a.Time>b.Time?a.Time:b.Time;
                if(start>=tackle.Until || start>=scout.Until || start.AddSeconds(300)<=now || !Near(a.At,b.At))continue;
                tackle.Links.Add(scout);scout.Links.Add(tackle);
            }
            foreach(var item in contacts.Values){
                var w=item.Watch;
                if(item.HadAlert && w.Rank==0 && item.Ordinary>0 && item.Until>now)frame.StandDown.Add(w.Name);
                if(item.Links.Count>0){
                    var partners=item.Links.Select(c=>c.Watch).OrderByDescending(p=>p.Latest.Time).ThenBy(p=>p.Name,Names).ToArray();
                    w.Partners=partners.Select(p=>p.Name).ToArray();w.PartnerName=w.Partners[0];
                    w.Interdictor=w.IsTackle?w.Latest:partners[0].Latest;
                    w.PairTime=w.Latest.Time>partners[0].Latest.Time?w.Latest.Time:partners[0].Latest.Time;
                    w.Rank=5;w.Until=w.PairTime.AddSeconds(300);
                    if(!w.IsTackle && Ships.Group(PilotHull(w.Latest,w.Name))=="Force Recon Ship")w.Whaler=true;
                    if(w.GroupKey==""){
                        var group=new HashSet<Contact>{item};var queue=new Queue<Contact>();queue.Enqueue(item);
                        while(queue.Count!=0)foreach(var next in queue.Dequeue().Links)if(group.Add(next))queue.Enqueue(next);
                        string key=String.Join("|",group.Select(c=>c.Watch.Name).OrderBy(n=>n,Names));
                        foreach(var member in group)member.Watch.GroupKey=key;
                    }
                }
                if(w.Rank>0 && w.Until>now)frame.Watches.Add(w);
            }
            frame.Watches=frame.Watches.OrderByDescending(w=>w.Rank).ThenByDescending(w=>w.Latest.Time).ToList();
        }
    }
}
