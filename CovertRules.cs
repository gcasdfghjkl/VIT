using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace LocalWatch
{
    static class CovertRules
    {
        // Match the parser's canonical names, not WatchReason (which can be inherited,
        // or triggered by a probe or a description rather than an actual hull).
        static readonly HashSet<string> covert=new HashSet<string>(new long[]{
            33697, // Prospect
            11172,11182,11188,11192,11377,12032,12034,12038,33397,42246,44993,45530,48636,85062, // Covert Ops / bombers
            22428,22430,22436,22440,44996,85236, // Black Ops
            11957,11963,11965,11969,33395,33675,44995,45531,48635,85229 // Force Recon
        }.Select(Ships.Name).Concat(new[]{"隐形特勤舰","隐轰"}),StringComparer.OrdinalIgnoreCase);
        // Additional hulls that prevent a stand-down, not covert pairing candidates.
        static readonly HashSet<string> reconOrTackle=new HashSet<string>(new long[]{
            11959,11961,11971,20125,97904, // Combat Recon Ship
            22452,22456,22460,22464, // Interdictor
            11995,12013,12017,12021,35781,60764, // Heavy Interdiction Cruiser
            11176,11178,11184,11186,11196,11198,11200,11202,33673,35779 // Interceptor
        }.Select(Ships.Name).Concat(new[]{"拦截舰","重型拦截舰","截击舰"}),StringComparer.OrdinalIgnoreCase);
        const RegexOptions Flags=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
        static readonly Regex light=new Regex(@"(?<![a-z0-9'._-])(?:inter)?dictors?(?![a-z0-9'._-])|轻拦|轻型拦截舰",Flags);
        static readonly Regex uncertain=new Regex(@"\b(?:no|not|without|none|unsure|perhaps|maybe|possibly|suspected)\b|不是|没有|未见|并非|不带|无|非|疑似|可能|大概|好像|不确定|[?？]",Flags);
        static readonly Regex heavy=new Regex(@"\bheavy\s+(?:inter)?dictors?\b",Flags);
        static readonly Regex ambiguous=new Regex(@"也许|似乎|估计|扫描|未知|不明|\b(?:unknown|possible|probably|likely|d[ -]?scan)\b",Flags);
        // WatchReason can be inherited even when this line has an explicit new hull.
        static readonly Regex otherClue=new Regex(@"隐投|投子|隐诱|隐秘诱导|侦察舰|拦截舰|轻拦|重拦|截击|(?:战斗|作战)探针|\b(?:hot[ -]?drop(?:pers?|ping)?|droppers?|blops?|black\s*ops|cov(?:ert)?\s*cyno|combat\s*probes?|recons?|(?:inter|h)?dictors?|(?:inter)?ceptors?)\b",Flags);

        static string Solo(Signal report)
        {
            if(report.Quantity!="" && report.Quantity!="1" && report.Quantity!="+1")return "";
            var original=report.Observation;
            if(original!=null)return original.Names.Length==1 && original.Matches(report)?original.Names[0]:"";
            return report.Targets.Length==1?report.Targets[0]:"";
        }

        internal static int HullEvidence(Signal e,out string pilot)
        {
            pilot="";
            if(e==null || e.Kind!="危险" || e.Local || e.Inferred || e.Likely || e.KillReport || e.Wormhole ||
                e.ScanId!=null || e.Scan!=null || e.ReportedGroup || e.HullMemoryAt!=DateTime.MinValue ||
                e.Targets.Length!=1 || String.IsNullOrWhiteSpace(e.Hull) || e.Hull.Contains("/") ||
                (e.Observation!=null && e.Observation.Hull!=e.Hull))return 0;
            string name=Solo(e), body=e.Text??"";
            if(String.IsNullOrWhiteSpace(name) || uncertain.IsMatch(body) || ambiguous.IsMatch(body))return 0;
            string hull=Ships.Translate(e.Hull.Trim());
            bool special=covert.Contains(hull) || reconOrTackle.Contains(hull);
            if(!special && (!Ships.IsHull(hull) || otherClue.IsMatch(body)))return 0;
            pilot=name;
            return special?-1:1;
        }

        // IntelFrame supplies chronological history. Walk backwards so even a new
        // danger after a clr cannot bring back either side of a previous pairing.
        internal static void Apply(IntelFrame frame,List<Signal> history,DateTime now,int riskSeconds)
        {
            var cleared=new HashSet<int>();
            var tackle=new Dictionary<int,Signal>();
            var scouts=new List<Signal>();
            for(int i=history.Count-1;i>=0;i--){
                var e=history[i];
                if((now-e.Time).TotalSeconds>=riskSeconds)break;
                if(e.Time>now || e.At==null || cleared.Contains(e.At.Id))continue;
                if(e.Kind=="安全"){cleared.Add(e.At.Id);continue;}
                if(e.Kind!="危险" || e.Inferred || e.Likely || e.KillReport || e.Wormhole || e.ScanId!=null || e.Scan!=null ||
                    e.HullMemoryAt!=DateTime.MinValue)continue;
                string body=e.Text??"";
                if(uncertain.IsMatch(body))continue;
                string hull=e.Observation==null?e.Hull:e.Observation.Hull;
                bool dictor=Ships.HasInterdictor(hull) || (!heavy.IsMatch(body) && (hull=="拦截舰" || light.IsMatch(body)));
                if(dictor && !tackle.ContainsKey(e.At.Id))tackle.Add(e.At.Id,e);
                if(!String.IsNullOrEmpty(hull) && hull.Split('/').Any(h=>covert.Contains(h.Trim())))scouts.Add(e);
            }
            if(tackle.Count==0)return;
            foreach(var scout in scouts){
                Signal partner=null;
                foreach(int id in scout.At.CovertArea()){
                    Signal candidate;
                    if(tackle.TryGetValue(id,out candidate) && (partner==null || candidate.Time>partner.Time))partner=candidate;
                }
                if(partner==null)continue;
                // A mixed report proves co-presence, never which pilot flew which ship.
                string hull=scout.Observation==null?scout.Hull:scout.Observation.Hull;
                string name=covert.Contains(hull) && !light.IsMatch(scout.Text??"")?Solo(scout):"";
                var tackleNames=partner.Observation==null?partner.Targets:partner.Observation.Names;
                if(name!="" && tackleNames.Contains(name,StringComparer.OrdinalIgnoreCase))name="";
                var watch=frame.Watches.FirstOrDefault(w=>String.Equals(w.Name,name,StringComparison.OrdinalIgnoreCase) &&
                    (name!="" || w.Latest.At.Id==scout.At.Id));
                if(watch==null){
                    watch=new PilotWatch{Name=name};
                    frame.Watches.Add(watch);
                }
                if(watch.Interdictor!=null)continue;
                if(watch.Latest==null || (name=="" && watch.Evidence!=scout)){
                    watch.Evidence=watch.Latest=scout;
                    watch.Until=(partner.Time<scout.Time?partner.Time:scout.Time).AddSeconds(riskSeconds);
                }
                watch.Interdictor=partner;
                watch.PairTime=scout.Time>partner.Time?scout.Time:partner.Time;
            }
        }
    }
}
