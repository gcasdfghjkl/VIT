using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace LocalWatch
{
    // A snapshot of the parsed line, taken BEFORE Context or ID reconciliation can
    // add another pilot, a hull, or a system. Never learn from the display string.
    sealed class HullObservation
    {
        internal readonly string[] Names;
        internal readonly string Hull;
        internal readonly string[] Pairs;
        static readonly Regex separator=new Regex(@"[,，;；、/|\r\n]+",RegexOptions.Compiled);
        static readonly Regex uncertain=new Regex(@"疑似|可能|大概|好像|也许|似乎|不确定|估计|(?:不是|没有|并非|未见)|\b(?:no|not|without|unknown|unsure|perhaps|d[ -]?scan)\b|扫描",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.Compiled);

        // Only the four visible IDs can subsequently be corrected by reconciliation.
        internal bool Matches(Signal e){return Names.Take(4).All(n=>e.Targets.Contains(n,StringComparer.OrdinalIgnoreCase));}
        internal HullObservation(Signal e,string text,string[] roster,bool incomplete)
        {
            Names=roster; // 17th name is a sentinel: never cache a truncated team
            Hull=e.Hull;
            int n;
            if(incomplete || Names.Length==0 || Names.Length>16 || e.Likely || e.Inferred || e.KillReport || e.Wormhole || e.ScanId!=null ||
                (e.Quantity!="" && (!Int32.TryParse(e.Quantity.Trim('+'),out n) || n!=Names.Length)) ||
                (Hull!="" && (uncertain.IsMatch(e.Text) || (Names.Length==1 && Hull.Contains(" / "))))){
                Names=new string[0];return;
            }
            if(Names.Length<2 || Hull=="")return;
            // Only individually delimited pilot + hull clauses establish a pairing.
            // An unpartitioned roster followed by a list of ships is a team fact.
            var parts=separator.Split(text).Where(p=>!String.IsNullOrWhiteSpace(p)).ToArray();
            if(parts.Length!=Names.Length)return;
            var paired=new string[Names.Length];
            foreach(string part in parts){
                var ship=new Signal();
                string rest=Ships.Read(part,ship);
                if(ship.Hull=="" || ship.Hull.Contains(" / "))return;
                int index=-1;
                for(int i=0;i<Names.Length;i++)if(ChannelIntel.ContainsAsciiToken(rest,Names[i])){
                    if(index>=0)return;
                    index=i;
                }
                if(index<0 || paired[index]!=null)return;
                paired[index]=ship.Hull;
            }
            Pairs=paired;
        }
    }

    // One chronological pass per published list. Only observations in the active
    // half-hour enter this temporary index; no global cache or cross-channel state.
    sealed class HullMemory
    {
        sealed class Fact
        {
            internal DateTime Time;
            internal string Hull;
        }
        readonly Dictionary<string,Fact> facts=new Dictionary<string,Fact>(StringComparer.OrdinalIgnoreCase);
        readonly DateTime now;
        internal HullMemory(DateTime nowUtc){now=nowUtc;}
        internal static bool Live(DateTime stamp,DateTime at){return stamp!=DateTime.MinValue && at>=stamp && (at-stamp).TotalMinutes<30;}
        static string Key(string prefix,string[] names){return prefix+(names.Length==1?names[0]:String.Join("\u001f",names.OrderBy(x=>x,StringComparer.OrdinalIgnoreCase)));}
        bool Eligible(Signal e)
        {
            var raw=e.Observation;
            return raw!=null && raw.Names.Length>0 && !e.Local && !e.KillReport && !e.Wormhole && e.ScanId==null && e.Scan==null &&
                !e.Likely && !e.Inferred && e.Kind=="危险" && Live(e.Time,now) && raw.Matches(e);
        }
        internal void Remember(Signal e)
        {
            var raw=e.Observation;
            if(raw==null || raw.Hull=="" || !Eligible(e))return;
            string prefix=e.Channel+"\u001e";
            if(raw.Pairs!=null){
                for(int i=0;i<raw.Names.Length;i++)facts[prefix+raw.Names[i]]=new Fact{Time=e.Time,Hull=raw.Pairs[i]};
            }else facts[Key(prefix,raw.Names)]=new Fact{Time=e.Time,Hull=raw.Hull};
        }
        Fact Lookup(Signal e)
        {
            string prefix=e.Channel+"\u001e";
            string[] names=e.Observation.Names;
            Fact team;
            facts.TryGetValue(Key(prefix,names),out team);
            if(names.Length==1)return team;
            var hits=new List<Fact>();
            foreach(string name in names){
                Fact hit;
                if(facts.TryGetValue(prefix+name,out hit))hits.Add(hit);
            }
            if(team!=null && hits.All(x=>x.Time<=team.Time))return team;
            if(hits.Count==0)return null;
            return new Fact{Time=hits.Min(x=>x.Time),Hull=String.Join(" / ",hits.Select(x=>x.Hull).Distinct(StringComparer.OrdinalIgnoreCase))};
        }
        internal Signal Fill(Signal e,bool clone)
        {
            if((e.Observation==null && e.HullMemoryAt==DateTime.MinValue) || (e.Observation!=null && e.Observation.Hull!="") || e.At==null || e.Kind!="危险")return e;
            Fact hit=facts.Count!=0 && Eligible(e)?Lookup(e):null;
            if(hit==null && e.HullMemoryAt==DateTime.MinValue)return e;
            // A frame may only contain the newest 400 reports. Keep a valid
            // published annotation even when its original line was trimmed.
            if(hit==null && Live(e.HullMemoryAt,now) && Live(e.HullMemoryAt,e.Time) &&
                (e.Observation==null || e.Observation.Matches(e)))return e;
            if(hit!=null && hit.Time==e.HullMemoryAt && hit.Hull==e.Hull)return e;
            if(clone)e=e.Clone();
            if(e.HullMemoryAt!=DateTime.MinValue){e.HighValue=false;e.IsShuttle=false;}
            e.Hull=hit==null?"":hit.Hull;
            e.HullMemoryAt=hit==null?DateTime.MinValue:hit.Time;
            ChannelIntel.RefreshSummary(e);
            return e;
        }
        internal static void Apply(List<Signal> chronological,DateTime now)
        {
            var memory=new HullMemory(now);
            for(int i=0;i<chronological.Count;i++){
                Signal e=chronological[i];
                memory.Remember(e);
                chronological[i]=memory.Fill(e,true);
            }
        }
    }
}
