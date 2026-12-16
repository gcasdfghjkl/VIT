using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace LocalWatch
{
    // Keep the sender, the reported pilot and the local client separate.
    static class ChannelIntel
    {
        const RegexOptions Flags=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant;
        static readonly Regex risk=new Regex(@"(?<![a-z0-9])(?:nv|neut(?:ral)?s?|reds?|hostiles?|camp(?:ed)?|spike|tackle|cyno|bubble|sabres?|dictor|fleet|kos|gatecamp|gang|hotdrop|combat probes)(?![a-z0-9])|敌对|中立|堵门|泡泡|诱导|拦截|红名|白名|抓人|战斗探针|隐身",Flags);
        static readonly Regex safe=new Regex(@"(?<![a-z0-9])(?:clear(?:ed)?|clr|safe|no (?:neuts?|hostiles?|reds?))(?![a-z0-9])|安全|已清|清空|无敌对|已走",Flags);
        static readonly Regex unsafeText=new Regex(@"\b(?:not\s+(?:safe|clear|clr)|unsafe)\b|不安全|未清|没清|还有敌对",Flags);
        static readonly Regex skip=new Regex(@"^(?:channel motd|motd|频道置顶|频道公告|频道主题)|主赏金池|main bank|https?://|zkillboard\.com",Flags);
        static readonly Regex kill=new Regex(@"(?:击杀|损失|kill|loss)\s*[:：]",Flags);
        static readonly Regex numbers=new Regex(@"(?<![\p{L}0-9.'-])(?<pre>\+|x\s*)?(?<number>[1-9]\d{0,3})(?<post>\+{1,3})?(?:人|个|艘|名)?(?![a-z0-9.-]|\s*(?:km|au|isk|秒|分|跳|万|米))",Flags);
        static readonly Regex noise=new Regex(@"\b(?:on|gate|gates|jump|jumped|jumping|docked|local|at|out|here|in|to|from|heading|towards?|going|cloaked|cloaky|afk|still|new|now|blue|blues|plus|is|there|one|two|lots|many|seen|last|just|a|the|with|and|status|check|report|please|any|can|anyone|help|unknown|left|again|system|dscan|warp|warping|combat|probes|combat probes|fast|moving|south|north|east|west|all|only|small|large|near|gf|o7|o/|km|au|station|kill|dead|outbound|inbound|possible|likely|blue|scout|t[123]|hs|wh|tidi|docked)\b",Flags);
        static readonly Regex person=new Regex(@"^[A-Za-z0-9][a-z0-9'.-]*(?: [a-z0-9][a-z0-9'.-]*){0,2}$",Flags);
        static readonly Regex token=new Regex(@"[a-zA-Z0-9'-]+|[\u4e00-\u9fff]+");
        public static string[] Terms(string value)
        {
            return (value??"").Split(new[]{',','，',';','；','\n','\r','、'},StringSplitOptions.RemoveEmptyEntries)
                .Select(s=>s.Trim()).Where(s=>s.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }
        public static bool MatchAny(string text,string[] keys)
        {
            return keys.Any(k=>text.IndexOf(k,StringComparison.OrdinalIgnoreCase)>=0);
        }
        static List<Star> Extract(Universe map,ref string body)
        {
            // A single linked system disambiguates pilot surnames such as Vale.
            var linked=Regex.Matches(body,@"(?<![a-z0-9'-])([a-z0-9'-]+)\*",Flags).Cast<Match>()
                .Where(m=>map.Find(m.Groups[1].Value)!=null).ToArray();
            if(linked.Length==1 && !Regex.IsMatch(body,@"\b(to|from|via|towards?)\b|→|->",Flags)){
                var link=linked[0];var at=map.Find(link.Groups[1].Value);
                var rest=body.Remove(link.Index,link.Length).Insert(link.Index,"|");
                if(!token.Matches(rest).Cast<Match>().Any(m=>m.Value.Contains("-") && map.Find(m.Value)!=null)){
                    body=rest;return new List<Star>{at};
                }
            }
            var matches=token.Matches(body).Cast<Match>().Take(60).ToArray();
            var places=new List<Star>();var chars=body.ToCharArray();
            for(int i=0;i<matches.Length;i++){
                int start=matches[i].Index;
                for(int k=Math.Min(3,matches.Length-i);k>0;k--){
                    var end=matches[i+k-1];
                    int len=end.Index+end.Length-start;
                    if(len<2)continue;
                    var place=map.Find(body.Substring(start,len));
                    if(place==null || (place.Name=="Naga" && places.Count>0 && !body.Substring(start+len).StartsWith("*")))continue;
                    if(!places.Contains(place))places.Add(place);
                    for(int j=start;j<start+len;j++)chars[j]=' ';
                    chars[start]='|';i+=k-1;break;
                }
            }
            body=new string(chars);return places;
        }
        static string Tags(string text)
        {
            var labels=new List<string>();
            if(Regex.IsMatch(text,@"\b(?:gatecamp|camp(?:ed)?)\b|堵门",Flags))labels.Add("堵门");
            if(Regex.IsMatch(text,@"\b(?:bubble|dictor)\b|泡泡|拦截",Flags))labels.Add("拦截");
            if(Regex.IsMatch(text,@"\b(?:cyno|hotdrop)\b|诱导",Flags))labels.Add("诱导");
            if(Regex.IsMatch(text,@"\b(?:fleet|gang|spike)\b|舰队|暴增",Flags))labels.Add("集结");
            if(Regex.IsMatch(text,@"\bcloak(?:ed|y)?\b|隐身",Flags))labels.Add("隐身");
            if(Regex.IsMatch(text,@"\bnv\b",Flags))labels.Add("nv");
            return String.Join(" · ",labels);
        }
        public static void Context(Signal message,List<Signal> earlier)
        {
            if(message.At!=null || message.Local || (message.Kind!="发言" && message.Kind!="安全" && message.Kind!="危险"))return;
            bool clear=Regex.IsMatch(message.Text,@"^\s*(clr|clear|safe|已清|安全)\s*[!！.。]*$",Flags);
            bool hull=(message.Hull!="" || message.WatchReason!="") && Regex.IsMatch(Ships.Read(message.Text,new Signal()),@"^[|\s*，,。!！]*$");
            if(!clear && !hull)return;
            var previous=earlier.LastOrDefault(e=>e.Pilot==message.Pilot && e.Channel==message.Channel);
            if(previous==null || previous.At==null || previous.Kind!="危险" || message.Time<previous.Time ||
                (message.Time-previous.Time).TotalSeconds>(clear?90:35))return;
            if(earlier.Skip(earlier.LastIndexOf(previous)+1).Any(e=>e.At==previous.At && (e.Kind=="安全" || e.Kind=="危险")))return;
            message.At=previous.At;message.Inferred=true;
            if(clear){message.Kind="安全";message.Summary="已报安全 · 承接上文";return;}
            message.Kind="危险";message.Targets=previous.Targets;
            if(message.WatchReason=="")message.WatchReason=previous.WatchReason;
            if(message.Hull==""){message.Hull=previous.Hull;message.HighValue=previous.HighValue;}
            message.Quantity=previous.Quantity;
            string prefix=previous.Summary.Replace(" · nv","").Trim();
            message.Summary=String.Join(" · ",new[]{prefix,message.Hull,message.WatchReason}.Where(s=>s!=""));
        }
        public static void Analyze(Universe map,Signal e,bool local,Star current,string[] keywords)
        {
            string original=e.Text;
            e.Kind="发言";
            if(skip.IsMatch(original))return;
            string t=original.Replace('＋','+').Replace('’','\'').Replace('\u00a0',' ').Replace('\t',' ');
            bool query=t.Contains("?")||t.Contains("？")||Regex.IsMatch(t,@"是否|情况如何|安全[吗么]|求问|\bstatus\b",Flags);
            // A pilot surname can itself be a system (e.g. Vale). Respect the
            // app's explicit "system count names nv" format before free-text matching.
            var counted=Regex.Match(t,@"^(.+?)\*?\s+([1-9]\d{0,3}\+?\s+[a-z0-9'. -]+?\s+nv)\s*$",Flags);
            Star leading=counted.Success?map.Find(counted.Groups[1].Value):null;
            List<Star> places;
            if(leading!=null && !Regex.IsMatch(counted.Groups[2].Value,@"\b(to|via|from|towards)\b",Flags)){
                places=new List<Star>{leading};t=counted.Groups[2].Value;
            }else places=Extract(map,ref t);
            e.At=places.Count==1?places[0]:places.Count==0&&local?current:null;
            if(query || places.Count>1){e.Kind=query?"询问":"多星系";return;}
            bool negative=unsafeText.IsMatch(t);
            string text=Ships.Read(t,e);
            if(!negative && safe.IsMatch(t) && (kill.IsMatch(t) || (!risk.IsMatch(safe.Replace(text,"")) && e.WatchReason==""))){
                e.Kind="安全";e.Summary="已报安全";return;
            }
            if(kill.IsMatch(t)){e.Kind="战报";return;}
            bool risky=negative || risk.IsMatch(text),custom=keywords.Length!=0 && MatchAny(original,keywords);
            if(keywords.Length>0 && !custom)return;
            risky=risky || e.WatchReason!="";
            var n=numbers.Match(text);
            if(n.Success){
                string num=n.Groups["number"].Value;
                e.Quantity=n.Groups["pre"].Value=="+"?"+"+num:num+(n.Groups["post"].Success?"+":"");
            }
            text=noise.Replace(risk.Replace(numbers.Replace(unsafeText.Replace(text,"|"),"|"),"|"),"|");
            string[] candidates=Regex.Split(text,@"[\s]*[|*,，;；、:：\[\]()（）/!<>。]+[\s]*|\s{2,}")
                .Select(x=>x.Trim().Trim('+','-','^').Trim()).Where(x=>x.Length>=3 && x.Length<=37 && person.IsMatch(x)
                 && Regex.IsMatch(x,@"[a-z]",Flags) && !Regex.IsMatch(x,@"^\d+\s|^\d+(km|au)$",Flags)
                 && !keywords.Contains(x,StringComparer.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).Take(4).ToArray();
            // An unseparated list of names cannot establish individual identities.
            bool ambiguous=e.Quantity!="" && e.Quantity!="1" && candidates.Length==1 && candidates[0].Contains(" ");
            e.Targets=ambiguous?new string[0]:candidates;
            string known=String.Join(" / ",candidates.Take(2));
            if(known=="" && e.Quantity!=""){
                var rawNames=Regex.Split(text,@"[|*,，;；、:：/!<>。]+").Select(x=>x.Trim())
                    .FirstOrDefault(x=>Regex.IsMatch(x,@"^[a-z0-9][a-z0-9'. -]{2,75}$",Flags) && x.Split(' ').Length>=4);
                if(rawNames!=null)known=rawNames;
            }
            bool report=risky || custom || (!local && places.Count==1 && (known!=""||e.Quantity!=""||e.Hull!=""));
            if(!report){e.Kind=places.Count>0?"提及":"发言";return;}
            e.Kind="危险";
            e.Tags=Tags(original);
            var parts=new[]{e.Quantity==""?"":e.Quantity+" 人",known,e.Hull,e.WatchReason==""?e.Tags:"疑似隐投 · "+e.WatchReason};
            e.Summary=String.Join(" · ",parts.Where(p=>p!=""));
            if(e.Summary=="")e.Summary=negative?"尚未安全":original;
        }
    }

    class Trace
    {
        public string Target;
        public DateTime LastMove;
        public List<Signal> Stops=new List<Signal>();
    }
    class PilotWatch
    {
        public string Name;
        public Signal Evidence,Latest;
        public DateTime Until;
        public int Blops;
        public bool Manual;
        public string Verification="等待核验";
        public string Level {get{return Blops>0?"确认隐投":Manual?"手标投子":"疑似隐投";}}
        public string Label {get{return Name==""?"星系线索":Name;}}
        public string Detail {get{return Level+" · "+Label+" · "+Latest.Place+" · "+(Manual?"手动标记":Evidence.WatchReason)+" · "+Latest.Clock+" "+DisplayTime.Zone+(Name==""?"":" · "+Verification);}}
    }
    class IntelFrame
    {
        public readonly Dictionary<int,Signal> ActiveReports=new Dictionary<int,Signal>();
        public HashSet<int> Risk=new HashSet<int>();
        public List<Signal> Bubbles=new List<Signal>();
        public List<Trace> Tracks=new List<Trace>();
        public HashSet<int> Crowds=new HashSet<int>(),Valuable=new HashSet<int>();
        public Dictionary<int,double> Strength=new Dictionary<int,double>();
        public List<PilotWatch> Watches=new List<PilotWatch>();
        public static IntelFrame Build(IEnumerable<Signal> source,DateTime now,int seconds,bool motion,int riskSeconds=150,int watchSeconds=600,HashSet<string> marked=null)
        {
            var frame=new IntelFrame();
            var history=source.Where(e=>(e.Kind=="危险" || e.Kind=="安全") &&
                e.Time<=now && e.Time>now.AddSeconds(-Math.Max(Math.Max(riskSeconds,watchSeconds),180))).OrderBy(e=>e.Time).ToList();
            var pending=new Dictionary<string,Signal>(StringComparer.OrdinalIgnoreCase);
            var watches=new Dictionary<string,PilotWatch>(StringComparer.OrdinalIgnoreCase);
            var current=new Dictionary<int,Signal>();
            var tracks=new Dictionary<string,Trace>(StringComparer.OrdinalIgnoreCase);
            var cleared=new Dictionary<int,DateTime>();
            foreach(var e in history){
                bool identified=e.Targets.Length==1 && (e.Quantity==""||e.Quantity=="1");
                if(e.At==null){
                    if(identified && e.Kind=="危险" && e.WatchReason!="")pending[e.Targets[0]]=e;
                    continue;
                }
                current[e.At.Id]=e;
                if(e.Kind=="安全"){
                    cleared[e.At.Id]=e.Time;
                    foreach(var key in watches.Where(w=>w.Value.Latest.At==e.At).Select(w=>w.Key).ToArray())watches.Remove(key);
                    continue;
                }
                // Never attribute a probe sighting or a fleet report to its author or to every name.
                Signal evidence=e;
                if(identified){
                    Signal candidate;
                    if(e.WatchReason=="" && pending.TryGetValue(e.Targets[0],out candidate) && (e.Time-candidate.Time).TotalSeconds<watchSeconds)evidence=candidate;
                    pending.Remove(e.Targets[0]);
                }
                bool hasMarked=marked!=null && e.Targets.Any(marked.Contains);
                if(hasMarked){
                    foreach(string name in e.Targets.Where(marked.Contains))
                        watches[name]=new PilotWatch{Name=name,Manual=true,Evidence=e,Latest=e,Until=e.Time.AddSeconds(watchSeconds)};
                }
                if(!hasMarked && evidence.WatchReason!=""){
                    string name=identified?e.Targets[0]:"";
                    string key=identified?name:"#"+e.At.Id;
                    watches[key]=new PilotWatch{Name=name,Evidence=evidence,Latest=e,
                        Until=evidence.Time.AddSeconds(identified?watchSeconds:Math.Min(riskSeconds,watchSeconds))};
                }else if(identified && !hasMarked){
                    PilotWatch known;
                    if(watches.TryGetValue(e.Targets[0],out known) && e.Time<known.Until)known.Latest=e;
                }
                foreach(string name in e.Targets){
                    Trace track;
                    if(!tracks.TryGetValue(name,out track))tracks[name]=track=new Trace{Target=name};
                    var stops=track.Stops;
                    if(stops.Count>0){
                        var prev=stops.Last();
                        if(prev.At==e.At){
                            if((e.Time-prev.Time).TotalSeconds>180 || (cleared.ContainsKey(e.At.Id) && cleared[e.At.Id]>=prev.Time))stops.Clear();
                            else{stops[stops.Count-1]=e;continue;}
                        }
                        else if(e.Time<=prev.Time || (e.Time-prev.Time).TotalSeconds>180 || !prev.At.Gates.Contains(e.At.Id))stops.Clear();
                        else if(current.ContainsKey(prev.At.Id) && current[prev.At.Id]==prev && prev.Targets.Length==1 && (prev.Quantity==""||prev.Quantity=="1"))current.Remove(prev.At.Id);
                    }
                    if(stops.Count>0)track.LastMove=e.Time;
                    stops.Add(e);
                    if(stops.Count>4)stops.RemoveAt(0);
                }
            }
            frame.Watches=watches.Values.Where(w=>w.Until>now).OrderByDescending(w=>w.Latest.Time).ToList();
            foreach(var w in frame.Watches)frame.Risk.Add(w.Latest.At.Id);
            foreach(var e in current.Values.OrderByDescending(x=>x.Time)){
                if((now-e.Time).TotalSeconds>=riskSeconds)continue;
                if(e.Kind=="危险"){
                    frame.ActiveReports[e.At.Id]=e;
                    frame.Risk.Add(e.At.Id);
                    if(e.Crowd)frame.Crowds.Add(e.At.Id);
                    if(e.HighValue)frame.Valuable.Add(e.At.Id);
                    frame.Strength[e.At.Id]=1-(now-e.Time).TotalSeconds/riskSeconds;
                }
                if((now-e.Time).TotalSeconds<(e.Kind=="安全"?Math.Min(12,seconds):seconds))frame.Bubbles.Add(e);
            }
            if(motion)frame.Tracks=tracks.Values.Where(t=>t.Stops.Count>1 && frame.Risk.Contains(t.Stops.Last().At.Id)
                && (!cleared.ContainsKey(t.Stops.Last().At.Id) || cleared[t.Stops.Last().At.Id]<t.Stops.Last().Time)
                && (now-t.LastMove).TotalSeconds<seconds).OrderByDescending(t=>t.Stops.Last().Time).Take(12).ToList();
            return frame;
        }
    }
}
