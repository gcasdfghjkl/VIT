using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace LocalWatch
{
    internal static class SquadRules
    {
        static readonly Regex uncertain=new Regex(@"[?？]|疑似|可能|大概|好像|也许|似乎|不确定|估计|不是|没有|并非|未见|\b(?:no|not|without|unsure|perhaps|maybe|possibly|suspected)\b",
            RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);

        static IEnumerable<string> ExplicitNames(Signal e)
        {
            // Reconciliation may copy an entire roster onto a count-only line.
            // An empty original roster is authoritative, not a reason to fall back.
            if(e.Observation!=null)return e.Observation.Names;
            return e.Targets.Where(n=>String.IsNullOrEmpty(e.Text) || ChannelIntel.ContainsAsciiToken(e.Text,n));
        }

        internal static HashSet<Signal> Detect(IEnumerable<Signal> source,DateTime now,int riskSeconds)
        {
            var result=new HashSet<Signal>();
            if(source==null || riskSeconds<=0)return result;
            var active=source.Where(e=>e!=null && !e.Local && e.At!=null && !String.IsNullOrWhiteSpace(e.At.Region) &&
                e.Time<=now && (now-e.Time).TotalSeconds<riskSeconds && (e.Kind=="危险" || e.Kind=="安全" || e.PartialDeparture));
            foreach(var region in active.GroupBy(e=>e.At.Region,StringComparer.OrdinalIgnoreCase)){
                var cleared=new HashSet<int>();
                var departed=new Dictionary<int,HashSet<string>>();
                var reports=new Dictionary<string,List<Signal>>(StringComparer.OrdinalIgnoreCase);
                // Reverse stable chronological order so same-second clears respect log order.
                foreach(var e in region.OrderBy(r=>r.Time).Reverse()){
                    int id=e.At.Id;
                    if(cleared.Contains(id))continue;
                    if(e.Kind=="安全"){cleared.Add(id);continue;}
                    HashSet<string> gone;
                    departed.TryGetValue(id,out gone);
                    if(e.PartialDeparture){
                        if(gone==null)departed[id]=gone=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        gone.Add(e.DuPilot);continue;
                    }
                    if(e.Inferred || e.Likely || e.KillReport || e.Wormhole || e.ScanId!=null || e.Scan!=null || uncertain.IsMatch(e.Text??""))continue;
                    foreach(string name in ExplicitNames(e)){
                        if(String.IsNullOrWhiteSpace(name) || (gone!=null && gone.Contains(name)) || String.Equals(name,e.Pilot,StringComparison.OrdinalIgnoreCase))continue;
                        List<Signal> rows;
                        if(!reports.TryGetValue(name.Trim(),out rows))reports[name.Trim()]=rows=new List<Signal>();
                        rows.Add(e);
                    }
                }
                var members=reports.Values.Where(Repeated).ToList();
                if(members.Count>=3)foreach(var rows in members)result.UnionWith(rows);
            }
            return result;
        }

        // One chat line can appear in several client logs or expand to multiple systems.
        // Neither the file/channel nor the parsed destination establishes a second sighting.
        static bool Repeated(List<Signal> rows)
        {
            var first=rows[0];
            return rows.Any(e=>e.Time!=first.Time ||
                !String.Equals(e.Pilot??"",first.Pilot??"",StringComparison.OrdinalIgnoreCase) ||
                !String.Equals((e.Text??"").Trim(),(first.Text??"").Trim(),StringComparison.OrdinalIgnoreCase));
        }
    }
}
