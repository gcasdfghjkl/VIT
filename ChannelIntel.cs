using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace LocalWatch
{
    // Keep the sender, the reported pilot and the local client separate.
    static class ChannelIntel
    {
        static readonly Regex hedgeTerms=new Regex(@"(?:^|\s+)(?:likely|probably|prob|maybe|possibly|possible|presumably|suspected)(?=\s+|$)",Flags);
        static readonly Regex pilotWord=new Regex(@"^[A-Za-z][A-Za-z0-9'._-]*$",RegexOptions.Compiled);
        static readonly Regex routeCue=new Regex(@"\b(to|from|via|towards?)\b|→|->",Flags);
        static readonly Regex linkedWord=new Regex(@"(?<![a-z0-9'._-])([a-z0-9'-]+)\*",Flags);
        static readonly Regex reserveBank=new Regex(@"储备|reserve|резерв",Flags);
        static readonly Regex spaces=new Regex(@"\s+",RegexOptions.Compiled);
        static readonly Regex millionUnit=new Regex(@"миллион(?:а|ов)?|млн|million|百万",Flags);
        static readonly Regex billionUnit=new Regex(@"млрд|billion|十亿",Flags);
        static readonly Regex thousandUnit=new Regex(@"тыс",Flags);
        static readonly Regex iskUnit=new Regex(@"星币",Flags);
        static readonly Regex unitSpace=new Regex(@"\s*([MBK])\b",Flags);
        static readonly Regex campTag=new Regex(@"\b(?:gatecamp|camp(?:ed)?)\b|堵门",Flags);
        const string interdiction=@"(?<![a-z0-9])(?:inter)?dictors?(?![a-z0-9])|轻拦";
        static readonly Regex bubbleTag=new Regex(@"\bbubble\b|泡泡|拦截|"+interdiction,Flags);
        static readonly Regex tacticalCue=new Regex(@"(?<![a-z0-9'._-])ansi(?:blex)?(?![a-z0-9'._-])|跳桥|"+interdiction,Flags);
        static readonly Regex cynoTag=new Regex(@"\b(?:cyno|hotdrop)\b|诱导",Flags);
        static readonly Regex cloakTag=new Regex(@"\bcloak(?:ed|y)?\b|隐身",Flags);
        const string bucketTerm=@"(?<![a-z0-9'._-])(?:mtus?|mobile\s+tractor\s+units?)(?![a-z0-9'_-]|\.[a-z0-9])|垃圾桶|踢桶(?:人)?|移[动動]式?[牵牽]引[装裝]置";
        static readonly Regex bucketWord=new Regex(@"^(?:"+bucketTerm+@")$",Flags);
        static readonly Regex bucketCue=new Regex(@"(?:(?:正在|在)?(?:踢|打|拆|偷|炸|攻击|摧毁)(?:了|掉)?\s*(?:我的|他的|我们的)?\s*|正在|在|(?<![a-z0-9'._-])(?:shooting|killing|hunting|attacking|bashing)\s+(?:(?:my|our|the|an?)\s+)?)?(?:"+bucketTerm+@")(?:\s+(?:hunter|killer|basher)s?\b)?",Flags);
        static readonly Regex bucketQuestion=new Regex(@"[?？吗嗎么麼]|有没有|有无|谁在|谁的|哪里|在哪|怎么|\b(?:who|where|what|any|anyone|does|did|can)\b",Flags);
        static readonly Regex bucketDenied=new Regex(@"没有|不是|并非|未见|没在|不踢|没踢|无人在|\b(?:no|not|without)\b",Flags);
        static readonly Regex nvWord=new Regex(@"(?<![a-z0-9])nv(?![a-z0-9])",Flags);
        static readonly Regex unknownHull=new Regex(@"(?:舰型|船型)?不明",Flags);
        const string departure=@"(?<![a-z0-9])(?:clr|clear(?:ed)?|left\s+local|local\s+empty)(?![a-z0-9])|已清|清空|已走|离开本地|离开了本地";
        static readonly Regex clearReply=new Regex(@"^\s*(?:"+departure+@"|safe|安全)\s*[!！.。]*$",Flags);
        static readonly Regex systemWords=new Regex(@"(?<![a-z0-9'._-])(?:ess|link(?:ed|ing)?|left|remaining|countdown|timer|system|channel|motd|isk|https?|www|url|showinfo|dscan|zkillboard|\d+(?:min(?:s|utes?)?|m|s|sec(?:s|onds?)?))(?![a-z0-9'_-]|\.[a-z0-9])|\d+\s*[:：]\s*\d+",Flags);
        internal static readonly Regex Address=new Regex(@"(?<![a-z0-9._-])(?:[a-z]+://|www\.|(?:[a-z0-9-]+\.)+(?:com|net|org|info|io|gg|cn|ru|xyz|app|tools)\b)[^\s|<>]*",Flags);
        internal static bool IsReportCue(string word){return systemWords.IsMatch(word) || Address.IsMatch(word) || IsHedgeWord(word) || IsWormholeText(word) || clearReply.IsMatch(word) || nvWord.IsMatch(word) || inquiry.IsMatch(word) || tacticalCue.IsMatch(word) || bucketWord.IsMatch(word) || word.Equals("K162",StringComparison.OrdinalIgnoreCase);}
        static readonly Regex localClear=new Regex(departure,Flags);
        static readonly Regex duReply=new Regex(@"^\s*(?<name>[a-z0-9_][a-z0-9'._ -]*?)(?:\s*\*\s*[+＋]?\s*|\s*[+＋]\s*|\s+)du\s*[!.！。]*$",Flags);
        public static string ClearState(Signal e){return e.DuPilot==null && localClear.IsMatch(e.Text??"")?"离开本地":"去向不明";}
        static readonly Regex hullRemainder=new Regex(@"^[|\s*，,。!！]*$",RegexOptions.Compiled);
        static readonly Regex casualText=new Regex(@"^[a-z0-9!！.。,，\s]+$",Flags);
        // WH-JCA, WH-2EZ and NPL-WH are real systems. A lone 洞 needs a word boundary or a tactical context.
        static readonly Regex wormhole=new Regex(@"(?<![a-z0-9_-])(?:wh|worm\s*holes?)(?![a-z0-9_-])|[虫蟲]洞|(?:(?<![\u4e00-\u9fff])|(?<=[有个個进進出过過走封堵塌关關开開新扫掃]))洞(?!察|悉|穴|庭|窟|天|房|口县)(?=[^\u4e00-\u9fff]|$|口|里|内|外|中|连|通|开|塌|关|有|在|了|吗|进|出|附近|对面)",Flags);
        internal static bool IsWormholeText(string text){return wormhole.IsMatch(text);}
        // Exit is also the name of a system; require the explicit star link in WH descriptions.
        static readonly Regex holeDescription=new Regex(@"(?<![a-z0-9_-])(?:exit|entrance|static|k162|c[1-6]|eol)(?![a-z0-9_*-])|出口(?!\*)",Flags);
        const string killLabel=@"(?:击杀|击毁|损失|擊殺|擊毀|損失|(?<![a-z0-9_])(?:kill|loss))\s*[:：]";
        static readonly Regex kill=new Regex(killLabel,Flags);
        static readonly Regex killEnvelope=new Regex(killLabel+@"\s*(?<victim>[^()（）|:：<>]{1,80})[（(](?<ship>[^()（）|]+)[)）]\*?",Flags);
        internal static string VictimHull(Signal e)
        {
            var text=linkMarkup.Replace(e.Text??"","");
            var hits=killEnvelope.Matches(text);
            if(hits.Count!=1 || kill.Matches(text).Count!=1 || String.IsNullOrWhiteSpace(e.Victim))return null;
            var hull=hits[0].Groups["ship"].Value.Trim().Trim('*').Trim();
            return Ships.IsHull(hull)?Ships.Translate(hull):null;
        }
        static readonly Regex killUrl=new Regex(@"(?<![a-z0-9._/@-])(?:https?://)?(?:www\.)?zkillboard\.com/kill/(?<id>[1-9][0-9]{0,18})(?![a-z0-9_-])/?(?:[?#][^\s<>""']*)?",Flags);
        static readonly Regex linkMarkup=new Regex(@"</?(?:url|a|color|font|b|u)(?:[ =][^>]*)?>",Flags);
        static readonly Regex statusQuestion=new Regex(@"是否|情况如何|安全[吗么]|求问|有情报[吗么]|谁有情报|求情报|求位置|求状态|现在什么情况",Flags);
        static readonly Regex inquiry=new Regex(@"(?<![a-z0-9'_-])(?:loc(?:ation)?|status|stat|intel|(?:any|request(?:ing)?|need)\s+(?:intel|update|eyes)|(?:local|system)\s+check|where\s+(?:is|are))(?![a-z0-9'_-])",Flags);
        static readonly Regex requestOnly=new Regex(@"^[\s|*.,:!，。！：/]*(?:(?:pls|plz|please|any|on|for|in|of|at|local|intel|update|check|eyes|report|now|thx|thanks|anyone|have|can|give|me|current|request|need|what|is|the|whats|how|about)\b[\s|*.,:!，。！：/]*)*$",Flags);
        // Keep the same syntax for identifying a report, extracting its count and removing it from pilot names.
        const string countDigits=@"[1-9][0-9]{0,3}";
        const string countUnit=@"\s*(?:人|名|个|艘)";
        const string countValue=@"(?<number>"+countDigits+")";
        const string prefixCount=@"(?:(?<pre>\+)|[x×])\s*"+countValue;
        const string suffixCount=countValue+@"(?:(?<post>\+{1,3})|[x×])";
        const string markedCount="(?:(?:"+prefixCount+"|"+suffixCount+")(?:"+countUnit+")?|"+countValue+countUnit+")";
        // An old copied report may still have a bare number. Use it only as a delimiter.
        const string reportNumber=@"(?:"+markedCount+@"|"+countDigits+@")";
        static readonly Regex countedReport=new Regex(@"^(.+?)\*?\s+("+reportNumber+@"\s+[a-z0-9'._ -]+?\s+nv)\s*$",Flags);
        static readonly Regex routeWord=new Regex(@"\b(to|via|from|towards)\b",Flags);
        static readonly Regex residualWord=new Regex(@"[a-zA-Z0-9\u4e00-\u9fff]{2,}",RegexOptions.Compiled);
        static readonly Regex segmentBreak=new Regex(@"[\s]*[|*,，;；、:：\[\]()（）/!！?？<>。]+[\s]*|\s{2,}",RegexOptions.Compiled);
        static readonly Regex latinLetter=new Regex(@"[a-z]",Flags);
        static readonly Regex distancePrefix=new Regex(@"^\d+\s|^\d+(?:km|au)$",Flags);
        static readonly Regex longPilot=new Regex(@"^[a-z0-9_][a-z0-9'._ -]{2,75}$",Flags);
        const RegexOptions Flags=RegexOptions.IgnoreCase|RegexOptions.CultureInvariant|RegexOptions.Compiled;
        static readonly Regex risk=new Regex(@"(?<![a-z0-9])(?:nv|neut(?:ral)?s?|reds?|hostiles?|camp(?:ed)?|spike|tackle|cyno|bubble|sabres?|fleet|kos|gatecamp|gang|hotdrop|combat probes)(?![a-z0-9])|敌对|中立|堵门|泡泡|诱导|拦截|红名|白名|抓人|战斗探针|隐身|"+interdiction,Flags);
        static readonly Regex safe=new Regex(departure+@"|(?<![a-z0-9])(?:safe|no (?:neuts?|hostiles?|reds?))(?![a-z0-9])|安全|无敌对",Flags);
        static readonly Regex unsafeText=new Regex(@"\b(?:not\s+(?:safe|clear|clr)|unsafe)\b|不安全|未清|没清|还有敌对",Flags);
        static readonly Regex topic=new Regex(@"^(?:channel motd|motd|频道置顶|频道公告|频道主题)",Flags);
        static readonly Regex skip=new Regex(@"https?://|zkillboard\.com",Flags);
        static readonly Regex bankPhrase=new Regex(@"(?:主赏金池|储备赏金池|main\s*bank|reserve\s*bank|главный\s*банк|резервный\s*банк)\s*[:：]?\s*(?<amt>[0-9][0-9.,\s]*(?:百万|千万|亿|万|m|b|k|million|billion|миллион(?:а|ов)?|млн|млрд|тыс)?\s*(?:星币|isk)?)",Flags);
        static readonly Regex essCue=new Regex(@"(?<![a-z0-9])ess(?![a-z0-9])|遭遇战监控系统|赏金池被偷|偷赏金|偷\s*ess",Flags);
        static readonly Regex essTimerColon=new Regex(@"(?<![0-9:])(?<min>[0-4]?\d)\s*[:：]\s*(?<sec>[0-5]\d)(?![0-9:])",RegexOptions.Compiled);
        static readonly Regex essTimerWords=new Regex(@"(?<![0-9.,])(?<min>[0-4]?\d)\s*(?:m(?:in(?:s|utes?)?)?(?![a-z]|\s*(?:isk|星币))|分(?:钟)?)\s*(?:(?<sec>[0-5]?\d)(?!\d|\s*(?:人|名|个|艘|[+×x]|isk|星币))\s*(?:s(?:ec(?:s|onds?)?)?|秒)?)?",Flags);
        static readonly Regex jumpPrefix=new Regex(@"(?<![a-z0-9])(?:jump(?:ed|ing)?|into|headed|heading|moving|going|to|跳[了入向去]?|过门[到去]?)\s+(?<sys>[a-z0-9]{1,3}-[a-z0-9]{1,4})(?![a-z0-9-])",Flags);
        // A direction is not a sighting at the destination. Consume the entire
        // phrase before either system or pilot extraction, even for a short prefix.
        static readonly Regex wentTo=new Regex(@"(?<![a-z0-9'._-])went\s+(?:to\s+)?(?<sys>[a-z0-9]{1,3}-[a-z0-9]{0,4})(?![a-z0-9_-])\*?",Flags);
        static void SetDirection(Universe map,Signal message,Match direction,Star anchor)
        {
            string prefix=direction.Groups["sys"].Value;
            var destination=ResolvePrefix(map,prefix,anchor);
            message.SpecialTag="前往 "+(destination==null?prefix.ToUpperInvariant():destination.Name);
        }
        static readonly Regex headcount=new Regex(
            @"(?<![a-z0-9._'+×−－第-])(?<!\d[:：,，])"+markedCount+
            @"(?![a-z0-9+×-]|民币|[.,，]\d|\s*(?:人民币|[:：]\s*\d|条|架|船|秒|分|小时|时|跳|万|亿|米|公里|星币|元|(?:ships?|km|au|isk|ms|s|secs?|mins?|m|b|k|million|billion)\b))",Flags);
        static readonly Regex numbers=new Regex(@"(?<![a-z0-9._'-])[−－-]?"+reportNumber+@"(?![a-z0-9.-])",Flags);
        static readonly Regex likelyCue=new Regex(@"(?<![a-z0-9'._-])(?:likely|probably|prob|maybe|possibly|possible|presumably|looks\s+like|might\s+be|suspected)(?![a-z0-9'._-])",Flags);
        static readonly Regex hardDelimWords=new Regex(@"(?<![a-z0-9'._-])(?:alt|nv|neut(?:ral)?s?|hostiles?|gatecamp|camp(?:ed|ing)?|spike|spiking|tackle|cyno|bubble|dictor|fleet|gang|kos|hotdrop|dropper|blops|cloaked|cloaky|afk|dscan|docked|undocked|warping|jumping|jumped|moving|heading|headed|inbound|outbound|local|gate|gates|station|probes|combat|clr|clear(?:ed)?|safe|status|tidi|gf|o7|o/|t[123]|hs|wh|likely|probably|prob|maybe|possibly|possible|presumably|suspected)(?![a-z0-9'._-])|敌对|中立|堵门|泡泡|诱导|拦截|红名|白名|抓人|战斗探针|作战探针|隐身|过门|跳走|本地|星系|空间站|星门|出发|起飞|出动|离港|加人|集结|集合|增援|安全|已清|清空|无敌对|已走|还有|人数|左右|附近|方向",Flags);
        public static bool IsHedgeWord(string word){return !String.IsNullOrWhiteSpace(word) && likelyCue.IsMatch(word.Trim());}
        static string CleanLinkedPilot(string p){return hedgeTerms.Replace(p??""," ").Trim();}
        static readonly Regex multiWordNoise=new Regex(@"(?<![a-z0-9])(?:on\s+gate|at\s+gate|in\s+local|at\s+station|warp(?:ing)?\s+to|head(?:ed|ing)\s+to|moving\s+to|going\s+to|gate\s+camp|jump\s+bridge|no\s+(?:neuts?|reds?|hostiles?)|not\s+(?:safe|clear|clr)|d[\s-]?scan|combat\s+probes?)(?![a-z0-9])",Flags);
        static readonly HashSet<string> softWords=new HashSet<string>(new[]{
            "on","at","in","to","from","by","of","with","and","or","the","a","an","is","are","was",
            "here","there","out","up","down","now","still","just","seen","last","left","right","again",
            "all","only","near","fast","slow","small","large","many","lots","one","two","new","blue","blues",
            "red","reds","north","south","east","west","plus","some","more","maybe","please","pls","any",
            "can","anyone","help","unknown","possible","likely","system","kill","dead","warp","jump","going",
            "towards","toward","scout","check","report","into","onto","over","under","just","very"
        },StringComparer.OrdinalIgnoreCase);
        static readonly Regex person=new Regex(@"^[A-Za-z0-9_][A-Za-z0-9'._-]*(?: [A-Za-z0-9_][A-Za-z0-9'._-]*){0,3}$",Flags);
        static readonly Regex token=new Regex(@"[a-zA-Z0-9'._-]+|[\u4e00-\u9fff]+",RegexOptions.Compiled);
        public const int HorkkisenId=30002741;
        static readonly Regex horkName=new Regex(@"(?<![a-z0-9])hork(?:kisen)?(?![a-z0-9])|霍尔吉森|霍尔|霍基森",Flags);
        static readonly Regex horkDepart=new Regex(@"(?<![a-z0-9])(?:depart(?:ed|ing)?|leaving|left|moving|moved|undock(?:ed|ing)?|jump(?:ed|ing)?|bridg(?:e|ed|ing)|cyno|hotdrop|drop(?:ping|ped)?|en\s*route|inbound|outbound|headed|heading|warp(?:ed|ing)?|gone|took\s+(?:bridge|gate)|out\s+of\s+hork)(?![a-z0-9])|出发|起飞|出动|离港|出站|跳走|桥接|诱导|投送|开投|已跳|过门|动身|开拔",Flags);
        static readonly Regex horkAdd=new Regex(@"(?<![a-z0-9])(?:add(?:ed|ing)?|more|spike|spiking|spiked|form(?:ing|ed)?|mass|fleet|blops|black\s*ops|redeemer|sin|panther|widow|marshal|log(?:ged|ging)\s*in|login|plus)(?![a-z0-9])|加人|增援|增多|暴增|集结|集合|上人|上线|黑隐|隐投|大队伍|人数增长|加了",Flags);
        public static bool IsHorkkisenText(string text){return !String.IsNullOrEmpty(text) && horkName.IsMatch(text);}
        public static bool IsHorkkisen(Signal e){return e!=null && (e.SpecialWatch || (e.At!=null && e.At.Id==HorkkisenId) || (!e.KillReport && IsHorkkisenText(e.Text)));}
        static bool AsciiAlphaNumeric(char c)
        {
            return (c>='A' && c<='Z') || (c>='a' && c<='z') || (c>='0' && c<='9');
        }
        internal static bool ContainsAsciiToken(string text,string term)
        {
            return TokenIndex(text,term,0)>=0;
        }
        internal static int TokenIndex(string text,string term,int start)
        {
            if(String.IsNullOrEmpty(text) || String.IsNullOrEmpty(term))return -1;
            while(start<=text.Length-term.Length){
                int i=text.IndexOf(term,start,StringComparison.OrdinalIgnoreCase);
                if(i<0)return -1;
                int end=i+term.Length;
                if((i==0 || !AsciiAlphaNumeric(text[i-1])) && (end==text.Length || !AsciiAlphaNumeric(text[end])))return i;
                start=i+1;
            }
            return -1;
        }
        static int ParseCount(string q)
        {
            if(String.IsNullOrWhiteSpace(q))return 0;
            int n;return Int32.TryParse(q.Trim('+','-',' '),out n)?n:0;
        }
        static bool IsExcludedWhiteId(string candidate,HashSet<string> excluded)
        {
            if(excluded==null || excluded.Count==0 || String.IsNullOrWhiteSpace(candidate))return false;
            if(excluded.Contains(candidate))return true;
            var parts=candidate.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
            return parts.Length>0 && parts.All(w=>w.Length<2 || excluded.Contains(w));
        }
        public static string[] Terms(string value)
        {
            return (value??"").Split(new[]{',','，',';','；','\n','\r','、'},StringSplitOptions.RemoveEmptyEntries)
                .Select(s=>s.Trim()).Where(s=>s.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }
        public static bool MatchAny(string text,string[] keys)
        {
            return keys.Any(k=>text.IndexOf(k,StringComparison.OrdinalIgnoreCase)>=0);
        }
        internal static bool Accepts(Signal e,string[] keys)
        {
            return keys.Length==0 || e.Kind=="安全" || e.DuPilot!=null || e.SpecialWatch || e.EssTheft || e.Wormhole || e.KillReport || MatchAny(e.Text,keys);
        }
        internal static bool BucketReport(Signal e)
        {
            if(e==null || e.Kind!="危险" || e.Local || e.KillReport || e.DuPilot!=null || e.Targets.Length==0)return false;
            string body=e.ColorMask??e.Text??"";
            if(!bucketCue.IsMatch(body) || bucketQuestion.IsMatch(body) || statusQuestion.IsMatch(body) || inquiry.IsMatch(body) ||
                bucketDenied.IsMatch(body) || safe.IsMatch(unsafeText.Replace(body,"|")))return false;
            // Context and reconciliation can add names to the display. Never persist a borrowed ID.
            foreach(string name in e.Targets){
                if(bucketWord.IsMatch(name) || !ContainsAsciiToken(e.Text,name))return false;
                if(e.Colored && (e.AmberPilots==null || !e.AmberPilots.Contains(name,StringComparer.OrdinalIgnoreCase)))return false;
            }
            return bucketCue.Matches(body).Cast<Match>().Any(m=>!InsideKnownPilot(body,m.Index,m.Length,e.Targets));
        }
        public static int SplitKnown(string name,HashSet<string> known,List<string> pilots)
        {
            if(known==null || known.Count==0 || String.IsNullOrWhiteSpace(name))return 0;
            var parts=name.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
            if(parts.Length==0 || parts.Length>12)return 0;
            int n=parts.Length;var ways=new int[n+1];var next=new int[n];ways[n]=1;
            for(int i=n-1;i>=0;i--){
                for(int j=i+1;j<=Math.Min(n,i+4);j++){
                    if(ways[j]==0 || !known.Contains(String.Join(" ",parts,i,j-i)))continue;
                    ways[i]=Math.Min(2,ways[i]+ways[j]);next[i]=j;
                }
            }
            if(ways[0]==1 && pilots!=null)for(int i=0;i<n;i=next[i])pilots.Add(String.Join(" ",parts,i,next[i]-i));
            return ways[0];
        }
        internal static bool InsideKnownPilot(string body,int start,int len,ICollection<string> knownPilots)
        {
            if(knownPilots==null || knownPilots.Count==0)return false;
            foreach(string pilot in knownPilots){
                if(!pilot.Contains(" "))continue;
                int idx=body.IndexOf(pilot,StringComparison.OrdinalIgnoreCase);
                while(idx>=0){
                    if(start>=idx && start+len<=idx+pilot.Length)return true;
                    idx=body.IndexOf(pilot,idx+1,StringComparison.OrdinalIgnoreCase);
                }
            }
            return false;
        }
        static readonly HashSet<string> majorHubs=new HashSet<string>(new[]{
            "Jita","Amarr","Dodixie","Rens","Hek","Tama","Perimeter","Uedama","Sivala","Ahbazon","Horkkisen","Zarzakh","Thera","Turnur"
        },StringComparer.OrdinalIgnoreCase);
        static bool PrecededBySingleSpaceWord(string body,int start)
        {
            if(start<2 || body[start-1]!=' ')return false;
            int prevEnd=start-1;
            if(prevEnd>0 && body[prevEnd-1]==' ')return false; // double-space is a hard delimiter
            int p=prevEnd-1;
            while(p>=0 && (Char.IsLetterOrDigit(body[p]) || body[p]=='\'' || body[p]=='.' || body[p]=='-' || body[p]=='_'))p--;
            string prevWord=body.Substring(p+1,prevEnd-p-1);
            if(prevWord.Length<2 || !pilotWord.IsMatch(prevWord))return false;
            if(prevWord.Contains("-"))return false; // previous token is likely a nullsec system code
            if(hardDelimWords.IsMatch(prevWord) || softWords.Contains(prevWord) || Ships.IsHull(prevWord))return false;
            return true;
        }
        static List<Star> Extract(Universe map,ref string body,HashSet<string> knownPilots=null)
        {
            bool hasRouteCue=routeCue.IsMatch(body);
            // Stage 1A: Explicit EVE star links (e.g. L-VXTK*, T-ZWA1*) disambiguate pilot surnames such as Vale / Cat.
            var linked=linkedWord.Matches(body).Cast<Match>()
                .Where(m=>map.Find(m.Groups[1].Value)!=null).ToArray();
            if(linked.Length==1 && !hasRouteCue){
                var link=linked[0];var at=map.Find(link.Groups[1].Value);
                var rest=body.Remove(link.Index,link.Length).Insert(link.Index,"|");
                if(!token.Matches(rest).Cast<Match>().Any(m=>m.Value.Contains("-") && map.Find(m.Value)!=null)){
                    body=rest;return new List<Star>{at};
                }
            }
            var matches=token.Matches(body).Cast<Match>().Take(60).ToArray();
            var places=new List<Star>();var chars=body.ToCharArray();
            // Stage 1B: Detect whether any explicit dashed nullsec/lowsec system (e.g. L-VXTK, 4-HWWF) is present.
            bool hasDashedSystem=matches.Any(m=>m.Value.Contains("-") && map.Find(m.Value)!=null);
            for(int i=0;i<matches.Length;i++){
                int start=matches[i].Index;
                for(int k=Math.Min(3,matches.Length-i);k>0;k--){
                    var end=matches[i+k-1];
                    int len=end.Index+end.Length-start;
                    if(len<2)continue;
                    string candidate=body.Substring(start,len);
                    var place=map.Find(candidate);
                    if(place==null)continue;
                    bool hasStarSuffix=start+len<body.Length && body[start+len]=='*';
                    if(place.Name=="Naga" && places.Count>0 && !hasStarSuffix)continue;
                    // Never let an unlinked single-word English system (like "Cat", "Vale", "Pain", "Odin", "Exit")
                    // steal a word/surname out of a spaced pilot name (e.g. "Black Meow Cat Manticore", "Kira Vale").
                    bool singleEnglishWord=k==1 && !candidate.Contains("-") && candidate[0]<128;
                    if(singleEnglishWord && !hasStarSuffix){
                        if(InsideKnownPilot(body,start,len,knownPilots))continue;
                        if(hasDashedSystem && !hasRouteCue && places.Count>0)continue;
                        if(!hasRouteCue && !majorHubs.Contains(place.Name) && candidate.Length<=5 && PrecededBySingleSpaceWord(body,start))continue;
                    }
                    if(!places.Contains(place))places.Add(place);
                    int clearEnd=hasStarSuffix?start+len+1:start+len;
                    for(int j=start;j<clearEnd;j++)chars[j]=' ';
                    chars[start]='|';i+=k-1;break;
                }
            }
            body=new string(chars);return places;
        }
        static bool IsLowerSoft(string word)
        {
            if(!softWords.Contains(word))return false;
            return word==word.ToLowerInvariant();
        }
        static string TrimSegmentSoftEdges(string segment,HashSet<string> knownPilots)
        {
            if(String.IsNullOrWhiteSpace(segment))return "";
            if(knownPilots!=null && knownPilots.Contains(segment))return segment;
            var words=segment.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries).ToList();
            // Trim trailing lowercase soft words (e.g. "Vex Marlow going north", "Vex Marlow out", "Vex Marlow still here").
            while(words.Count>0 && IsLowerSoft(words[words.Count-1])){
                if(words.Count>1 && knownPilots!=null && knownPilots.Contains(String.Join(" ",words)))break;
                words.RemoveAt(words.Count-1);
            }
            // Trim leading lowercase soft words (e.g. "still here Vex Marlow", "plus Vex Marlow").
            while(words.Count>0 && IsLowerSoft(words[0])){
                if(words.Count>1 && knownPilots!=null && knownPilots.Contains(String.Join(" ",words)))break;
                words.RemoveAt(0);
            }
            if(words.Count==0)return "";
            // Reject single-word soft words of any case (e.g. "Red", "Scout", "System", "North") and pure soft-word phrases (e.g. "Blue Scout").
            if(words.All(w=>softWords.Contains(w)) && (knownPilots==null || !knownPilots.Contains(String.Join(" ",words))))return "";
            return String.Join(" ",words);
        }
        static readonly string[] CoreRegions={"静寂谷","特布特","对舞之域"};
        public static Star ResolvePrefix(Universe map,string prefix,Star anchor=null)
        {
            if(map==null || String.IsNullOrWhiteSpace(prefix) || prefix.Length<2)return null;
            var exact=map.Find(prefix);
            if(exact!=null)return exact;
            if(anchor!=null){
                var neighbor=anchor.Gates.Where(id=>map.Stars.ContainsKey(id)).Select(id=>map.Stars[id])
                    .Where(s=>s.Name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)).ToArray();
                if(neighbor.Length==1)return neighbor[0];
                var sameReg=map.Stars.Values.Where(s=>s.Region==anchor.Region && s.Name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)).ToArray();
                if(sameReg.Length==1)return sameReg[0];
            }
            var inCore=map.Stars.Values.Where(s=>CoreRegions.Contains(s.Region) && s.Name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)).ToArray();
            if(inCore.Length==1)return inCore[0];
            var all=map.Stars.Values.Where(s=>s.Name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)).Take(2).ToArray();
            return all.Length==1?all[0]:null;
        }
        static int ParseEssSeconds(string text,out string stripped)
        {
            stripped=text;
            // Follow-ups can reach this method before bank fields have been stripped.
            text=bankPhrase.Replace(text,"|");
            var m=essTimerColon.Match(text);
            if(m.Success){
                int min=Int32.Parse(m.Groups["min"].Value),sec=Int32.Parse(m.Groups["sec"].Value);
                int total=min*60+sec;
                if(total>0 && total<=2700){
                    stripped=text.Remove(m.Index,m.Length).Insert(m.Index,"|");
                    return total;
                }
            }
            var w=essTimerWords.Match(text);
            if(w.Success){
                int min=Int32.Parse(w.Groups["min"].Value);
                int sec=w.Groups["sec"].Success?Int32.Parse(w.Groups["sec"].Value):0;
                int total=min*60+sec;
                if(total>0 && total<=2700){
                    stripped=text.Remove(w.Index,w.Length).Insert(w.Index,"|");
                    return total;
                }
            }
            return 0;
        }
        public static string FormatCountdown(int seconds)
        {
            if(seconds<=0)return "00:00";
            int m=seconds/60,s=seconds%60;
            return m.ToString("00")+":"+s.ToString("00");
        }
        static string FormatBankText(Match m)
        {
            string raw=m.Value.Trim();
            string label=reserveBank.IsMatch(raw)?"储备赏金池":"主赏金池";
            string amt=spaces.Replace(m.Groups["amt"].Value.Trim()," ");
            amt=millionUnit.Replace(amt,"M");
            amt=billionUnit.Replace(amt,"B");
            amt=thousandUnit.Replace(amt,"K");
            amt=iskUnit.Replace(amt,"ISK");
            amt=unitSpace.Replace(amt,"$1");
            return amt==""?label:label+" "+amt;
        }
        static string Tags(string text)
        {
            var labels=new List<string>();
            if(campTag.IsMatch(text))labels.Add("堵门");
            if(bubbleTag.IsMatch(text))labels.Add("拦截");
            if(cynoTag.IsMatch(text))labels.Add("诱导");
            if(cloakTag.IsMatch(text))labels.Add("隐身");
            return String.Join(" ",labels);
        }
        static bool IsPartialOf(string shortName,string fullSpaced)
        {
            if(String.IsNullOrEmpty(shortName)||String.IsNullOrEmpty(fullSpaced))return false;
            if(!fullSpaced.Contains(" ") || String.Equals(shortName,fullSpaced,StringComparison.OrdinalIgnoreCase))return false;
            if(fullSpaced.StartsWith(shortName+" ",StringComparison.OrdinalIgnoreCase) || fullSpaced.EndsWith(" "+shortName,StringComparison.OrdinalIgnoreCase))return true;
            var words=fullSpaced.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries);
            if(words.Any(w=>String.Equals(w,shortName,StringComparison.OrdinalIgnoreCase)))return true;
            if(!shortName.Contains(" ") && shortName.Length>=3 && fullSpaced.StartsWith(shortName,StringComparison.OrdinalIgnoreCase))return true;
            return false;
        }
        // Re-evaluate live displays against the actual configured risk lifetime. Do not
        // mutate cached log entries: a later clear or an expired count changes the view.
        internal static HashSet<int> ActiveEssCounts(IEnumerable<Signal> reports,DateTime now,int riskSeconds)
        {
            var groups=new HashSet<int>();
            var since=now.AddSeconds(-riskSeconds);
            foreach(var report in reports.Where(r=>r.At!=null && r.Time>since && r.Time<=now &&
                (r.Kind=="安全" || (r.Kind=="危险" && r.ReportedGroup))).OrderBy(r=>r.Time)){
                if(report.Kind=="安全")groups.Remove(report.At.Id);
                else groups.Add(report.At.Id);
            }
            return groups;
        }
        internal static Signal EssView(Signal report,HashSet<int> groups)
        {
            if(!report.EssTheft || report.Kind!="危险" || report.At==null)return report;
            bool raid=groups.Contains(report.At.Id);
            if(raid==report.EssRaid)return report;
            var copy=report.Clone();
            copy.EssRaid=raid;
            RefreshSummary(copy);
            return copy;
        }
        static void ResolveEssGroup(Signal report,List<Signal> earlier)
        {
            if(!report.EssTheft || report.At==null || report.Kind!="危险")return;
            bool raid=report.ReportedGroup;
            for(int i=earlier.Count-1;!raid && i>=0;i--){
                var other=earlier[i];
                if(other.At!=report.At || other.Time>report.Time)continue;
                if(other.Kind=="安全" || (report.Time-other.Time).TotalSeconds>=150)break;
                raid=other.Kind=="危险" && other.ReportedGroup;
            }
            if(report.EssRaid==raid)return;
            report.EssRaid=raid;
            RefreshSummary(report);
        }
        static string FormatEssPart(Signal e)
        {
            if(!e.EssTheft)return "";
            string label=e.EssTitle+(e.EssDurationSeconds>0?" "+FormatCountdown(e.EssDurationSeconds):"");
            return e.EssBank!=""?label+" "+e.EssBank:label;
        }
        static readonly HashSet<string> casualChatWords=new HashSet<string>(new[]{
            "ty","thx","thanks","thank","ok","okay","kk","lol","lmao","gg","gf","o7","np","yes","no","yep","nope",
            "mb","sry","sorry","hi","hey","hello","bye","good","nice","cool","sure","copy","roger","ack","nvm",
            "nevermind","ignore","oops","wait","coming","omw","brb","afk","ping","test","welcome","cheers","pls","please"
        },StringComparer.OrdinalIgnoreCase);
        static string MergeHulls(string prevHull,string nextHull)
        {
            if(String.IsNullOrEmpty(prevHull))return nextHull??"";
            if(String.IsNullOrEmpty(nextHull))return prevHull;
            var all=prevHull.Split(new[]{" / "},StringSplitOptions.RemoveEmptyEntries)
                .Concat(nextHull.Split(new[]{" / "},StringSplitOptions.RemoveEmptyEntries))
                .Distinct(StringComparer.OrdinalIgnoreCase).Take(3).ToArray();
            return String.Join(" / ",all);
        }
        static string BuildSummary(Signal e,string fallback,bool includePilots=true)
        {
            string known=includePilots?String.Join("/",e.Targets.Take(2)):"";
            string essPart=FormatEssPart(e);
            string hullPart=e.Hull!=""?(e.Likely?"疑似"+e.Hull:e.Hull)+(e.HullMemoryAt!=DateTime.MinValue?"（记忆）":""):(!e.EssTheft && nvWord.IsMatch(e.Text??"")?"船型不明":(e.Likely?"疑似":""));
            var parts=new[]{e.SpecialTag,essPart,e.Quantity==""?"":e.Quantity+"人",known,hullPart,e.WatchReason==""?e.Tags:"疑隐投 "+e.WatchReason};
            string summary=String.Join(" ",parts.Where(p=>!String.IsNullOrEmpty(p)));
            return summary!=""?summary:fallback;
        }
        internal static string PilotRow(Signal e){return BuildSummary(e,"",false);}
        internal static void RefreshSummary(Signal e){e.Summary=BuildSummary(e,e.Text);}
        // Short-range continuity is distinct from long-range ID memory. In
        // particular an unrelated pilot or a subset of a fleet cannot inherit
        // the previous aggregate, even from the same reporter in the same system.
        static bool CanCarry(Signal prev,Signal next)
        {
            if(prev.KillReport || prev.Wormhole || prev.ScanId!=null || prev.Scan!=null || prev.HullMemoryAt!=DateTime.MinValue ||
                next.KillReport || next.Wormhole || next.ScanId!=null || next.Scan!=null)return false;
            if(prev.Observation==null || prev.Observation.Hull=="" || prev.Observation.Hull!=prev.Hull)return false;
            if(next.Observation==null || next.Observation.Names.Length==0)return next.Targets.Length==0 || next.Inferred;
            if(prev.Observation.Names.Length==0 || prev.Inferred || prev.Likely)return false;
            return prev.Observation.Names.Length==next.Observation.Names.Length &&
                prev.Observation.Names.All(p=>next.Observation.Names.Contains(p,StringComparer.OrdinalIgnoreCase));
        }
        static void CarryHull(Signal previous,Signal message)
        {
            message.Hull=previous.Hull;
            message.HighValue=message.HighValue || previous.HighValue;
            message.ShuttlePilots=previous.ShuttlePilots;
            message.IsShuttle=previous.IsShuttle && message.WatchReason=="" && !message.HighValue;
            message.HullMemoryAt=previous.Time;
        }
        static void MergeShuttleRows(Signal previous,Signal message)
        {
            var raw=message.Observation;
            if(previous.ShuttlePilots==null || message.Targets.Length<2 || raw==null || raw.Names.Length==0)return;
            // Replace a named pilot's old evidence, retaining only other exact IDs.
            message.ShuttlePilots=message.Targets.Where(name=>message.ShuttleRow(name) ||
                (previous.ShuttleRow(name) && !raw.Names.Contains(name,StringComparer.OrdinalIgnoreCase))).ToArray();
        }
        static bool AdditionalPilot(Signal previous,Signal message)
        {
            return !message.Colored && previous.Hull!="" && previous.HullMemoryAt==DateTime.MinValue && !previous.KillReport && !previous.Wormhole && previous.ScanId==null &&
                previous.Targets.Length>0 && message.Observation!=null && message.Observation.Names.Length>0 &&
                message.Observation.Names.All(n=>message.Targets.Contains(n,StringComparer.OrdinalIgnoreCase)) &&
                !previous.Targets.Intersect(message.Observation.Names,StringComparer.OrdinalIgnoreCase).Any();
        }
        static void ResolveDu(Signal message,List<Signal> earlier)
        {
            // Never fall back to the sender, partial-name matching or an older
            // location after the latest sighting was already cleared.
            var names=StringComparer.OrdinalIgnoreCase;
            string fullName=spaces.Replace(message.Text.Trim()," ");
            Signal sighting=null;
            for(int i=earlier.Count-1;i>=0;i--){
                var e=earlier[i];
                if(e.Channel!=message.Channel || e.Local || e.Time>message.Time || (message.Time-e.Time).TotalSeconds>120)continue;
                if(!message.Colored && e.Targets.Contains(fullName,names))return;
                if(e.PartialDeparture && names.Equals(e.DuPilot,message.DuPilot))return;
                if(e.Kind!="危险" || e.At==null || e.KillReport || e.Wormhole || !e.Targets.Contains(message.DuPilot,names))continue;
                sighting=e;break;
            }
            if(sighting==null)return;
            var others=new HashSet<string>(names);
            var departed=new HashSet<string>(names);
            bool group=false;
            for(int i=earlier.Count-1;i>=0;i--){
                var e=earlier[i];
                if(e.At!=sighting.At || e.Time>message.Time || (message.Time-e.Time).TotalSeconds>150)continue;
                if(e.Kind=="安全"){
                    if(e.Time>=sighting.Time && i>earlier.LastIndexOf(sighting))return;
                    break;
                }
                if(e.PartialDeparture){departed.Add(e.DuPilot);continue;}
                if(e.Kind!="危险")continue;
                others.UnionWith(e.Targets.Where(t=>!departed.Contains(t)));
                if(e.Targets.Length==0 || ParseCount(e.Quantity)>e.Targets.Length || e.EssTheft || e.ReportedGroup)group=true;
            }
            string pilot=sighting.Targets.First(t=>names.Equals(t,message.DuPilot));
            others.Remove(pilot);
            message.At=sighting.At;message.Inferred=true;message.DuPilot=pilot;
            message.Targets=new[]{pilot};
            message.Kind=group || others.Count>0?"去向不明":"安全";
            message.Summary=pilot+" 离开本地 · 去向不明";
        }
        public static void Context(Signal message,List<Signal> earlier,Universe map=null)
        {
            if(message.Local || message.KillReport || message.Wormhole || (message.Kind!="发言" && message.Kind!="安全" && message.Kind!="危险"))return;
            if(message.DuPilot!=null){ResolveDu(message,earlier);return;}
            if(message.SpecialWatch)return; // A destination is not the source of this Horkkisen report.
            bool clear=clearReply.IsMatch(message.Text);
            // Jump prefix follow-up (e.g. "jump h-5" after an active report or pilot+hull line) resolves target system and carries forward pilot/ship.
            var direction=message.SpecialTag.StartsWith("前往 ",StringComparison.Ordinal)?wentTo.Match(message.Text):Match.Empty;
            // In "went to FH-TTC", 'to' belongs to the direction, not a jump confirmation.
            var jumpMatch=map==null || direction.Success?Match.Empty:jumpPrefix.Match(message.Text);
            if(!clear && jumpMatch.Success){
                var prevJump=earlier.LastOrDefault(e=>e.Channel==message.Channel &&
                    (e.Kind=="安全" || e.PartialDeparture || (e.At!=null && e.Kind=="危险") || (e.Pilot==message.Pilot && (e.Targets.Length>0 || e.Hull!=""))) &&
                    message.Time>=e.Time && (message.Time-e.Time).TotalSeconds<=120);
                if(prevJump!=null && (prevJump.Kind=="安全" || prevJump.PartialDeparture))prevJump=null;
                var anchor=prevJump==null?null:prevJump.At;
                var dest=ResolvePrefix(map,jumpMatch.Groups["sys"].Value,anchor)??message.At;
                if(dest!=null){
                    message.At=dest;message.Kind="危险";
                    if(prevJump!=null){
                        if(!message.Colored && message.Targets.Length==0 && prevJump.Targets.Length>0){message.Targets=(string[])prevJump.Targets.Clone();message.Inferred=true;}
                        if(CanCarry(prevJump,message)){
                            if(message.Hull=="" && prevJump.Hull!=""){CarryHull(prevJump,message);message.Inferred=true;}
                            if(message.WatchReason=="" && prevJump.WatchReason!="")message.WatchReason=prevJump.WatchReason;
                        }
                    }
                    message.Tags=String.Join(" ",new[]{"跳入",message.Tags}.Where(x=>!String.IsNullOrEmpty(x)).Distinct());
                    message.Summary=BuildSummary(message,"跳入 "+dest.Name);
                    return;
                }
            }
            if(message.At!=null){ResolveEssGroup(message,earlier);return;}
            bool hasShipOrWatch=message.Hull!="" || message.WatchReason!="" || message.EssTheft;
            bool pureHull=hasShipOrWatch && hullRemainder.IsMatch(Ships.Read(message.Text,new Signal()));
            bool pilotPlusHull=hasShipOrWatch && (message.Targets.Length>0 || !pureHull);
            // Check whether the same sender has an active recent danger report to consolidate consecutive messages into the same system.
            Signal sameSender=earlier.LastOrDefault(e=>e.Pilot==message.Pilot && e.Channel==message.Channel && e.Kind!="战报" && e.Kind!="虫洞" && e.Kind!="扫描");
            bool senderActive=sameSender!=null && sameSender.At!=null && (sameSender.Kind=="危险" || (direction.Success && sameSender.Kind=="提及")) && message.Time>=sameSender.Time &&
                (message.Time-sameSender.Time).TotalSeconds<=60 &&
                !earlier.Skip(earlier.LastIndexOf(sameSender)+1).Any(e=>e.At==sameSender.At && e.Kind=="安全");
            string msgTags=String.IsNullOrEmpty(message.Tags)?Tags(message.Text??""):message.Tags;
            string dummyStripped;
            int followEssSec=senderActive && (sameSender.EssTheft || message.EssTheft)?ParseEssSeconds(message.Text??"",out dummyStripped):0;
            bool casualOnly=casualText.IsMatch((message.Text??"").Trim()) &&
                (message.Text??"").Trim().Split(new[]{' ','!','！','.','。',',','，'},StringSplitOptions.RemoveEmptyEntries).All(w=>casualChatWords.Contains(w));
            bool senderFollowIntel=senderActive && !casualOnly && (hasShipOrWatch || message.EssBank!="" || followEssSec>0 ||
                message.Quantity!="" || msgTags!="" || message.Likely || risk.IsMatch(message.Text??"") ||
                (message.Targets.Length>0 && !message.Targets.All(t=>casualChatWords.Contains(t))));
            if(!clear && !pureHull && !pilotPlusHull && !senderFollowIntel)return;
            Signal previous=null;
            bool fromSameSender=false;
            if(clear){
                previous=sameSender;
                if(previous==null || previous.At==null || previous.Kind!="危险" || message.Time<previous.Time ||
                    (message.Time-previous.Time).TotalSeconds>90)return;
                if(earlier.Skip(earlier.LastIndexOf(previous)+1).Any(e=>e.At==previous.At && (e.Kind=="安全" || e.Kind=="危险")))return;
                message.At=previous.At;message.Inferred=true;
                message.Kind="安全";message.Summary=(localClear.IsMatch(message.Text)?"离开本地":"已报安全")+" 承接上文";return;
            }
            if(message.Targets.Length>0){
                // Match any active danger report in the same channel targeting the same pilot (even from a different reporter).
                for(int i=earlier.Count-1;i>=0;i--){
                    var cand=earlier[i];
                    if(cand.Channel!=message.Channel || cand.At==null || cand.Kind!="危险")continue;
                    if(message.Time<cand.Time || (message.Time-cand.Time).TotalSeconds>120)continue;
                    if(earlier.Skip(i+1).Any(e=>e.At==cand.At && e.Kind=="安全"))continue;
                    if(cand.Targets.Any(t=>message.Targets.Contains(t,StringComparer.OrdinalIgnoreCase) || (!message.Colored && message.Targets.Any(mt=>IsPartialOf(mt,t) || IsPartialOf(t,mt))))){
                        previous=cand;fromSameSender=cand==sameSender;break;
                    }
                }
            }
            if(previous==null && !message.Colored && pilotPlusHull && !pureHull){
                // Only unverified log text can supply a name outside Targets.
                for(int i=earlier.Count-1;i>=0;i--){
                    var cand=earlier[i];
                    if(cand.Channel!=message.Channel || cand.At==null || cand.Kind!="危险" || cand.Targets.Length==0)continue;
                    if(message.Time<cand.Time || (message.Time-cand.Time).TotalSeconds>120)continue;
                    if(earlier.Skip(i+1).Any(e=>e.At==cand.At && e.Kind=="安全"))continue;
                    if(cand.Targets.Any(t=>ContainsAsciiToken(message.Text,t))){
                        previous=cand;fromSameSender=cand==sameSender;break;
                    }
                }
            }
            if(previous==null && senderFollowIntel){
                previous=sameSender;fromSameSender=true;
            }
            if(previous==null)return;
            if(pureHull && fromSameSender && senderActive && !message.Colored && message.Targets.Length==0 &&
                !String.IsNullOrWhiteSpace(message.Pilot) && !previous.Inferred && !previous.ReportedGroup &&
                previous.Targets.Length==1 && previous.Observation!=null && previous.Observation.Names.Length==1 &&
                previous.Observation.Matches(previous) && ParseCount(previous.Quantity)<=1 &&
                !earlier.Skip(earlier.LastIndexOf(previous)+1).Any(e=>e.At==previous.At && e.Kind=="危险"))
                message.HullFollowupPilot=previous.Targets[0];
            message.At=previous.At;message.Inferred=true;
            if(direction.Success && map!=null)SetDirection(map,message,direction,message.At);
            message.Kind="危险";
            // A named departure borrows the location, not the preceding fleet's roster or size.
            if(direction.Success && message.Targets.Length>0 && message.Hull!=""){
                RefreshSummary(message);return;
            }
            message.Likely=message.Likely || previous.Likely;
            // Consolidate targets while protecting already-identified spaced IDs (#11).
            if(!message.Colored && message.Targets.Length==0)message.Targets=(string[])previous.Targets.Clone();
            else if(!message.Colored){
                var prevSpaced=previous.Targets.Where(t=>t.Contains(" ")).ToArray();
                var normalized=message.Targets.Select(t=>prevSpaced.FirstOrDefault(p=>IsPartialOf(t,p))??t);
                message.Targets=(fromSameSender?previous.Targets.Concat(normalized):normalized)
                    .Distinct(StringComparer.OrdinalIgnoreCase).Take(4).ToArray();
            }
            if(fromSameSender)MergeShuttleRows(previous,message);
            bool carry=CanCarry(previous,message);
            if(message.WatchReason=="" && (carry || fromSameSender))message.WatchReason=previous.WatchReason;
            if(message.Hull==""){
                if(carry)CarryHull(previous,message);
            }else{
                if(fromSameSender && AdditionalPilot(previous,message)){
                    message.Hull=MergeHulls(previous.Hull,message.Hull);
                    message.HighValue=message.HighValue||previous.HighValue;
                }
                // New explicit hull decides shuttle status (#14): non-shuttle returns to normal priority.
                message.IsShuttle=message.IsShuttle && message.WatchReason=="" && !message.HighValue;
            }
            if(message.Quantity=="")message.Quantity=previous.Quantity;
            if(!String.IsNullOrEmpty(msgTags) || !String.IsNullOrEmpty(previous.Tags)){
                message.Tags=String.Join(" ",(previous.Tags+" "+msgTags).Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries).Distinct());
            }
            // A countdown confirms the theft without changing the group threshold.
            if(previous.EssTheft || message.EssTheft){
                message.EssTheft=true;
                if(message.EssDurationSeconds==0 && followEssSec>0){
                    message.EssDurationSeconds=followEssSec;
                    message.EssEndUtc=message.Time.AddSeconds(followEssSec);
                }else if(message.EssDurationSeconds==0 && previous.EssDurationSeconds>0 && previous.EssEndUtc>message.Time){
                    message.EssDurationSeconds=previous.EssDurationSeconds;
                    message.EssEndUtc=previous.EssEndUtc;
                }
            }
            if(message.EssBank=="" && previous.EssBank!="")message.EssBank=previous.EssBank;
            ResolveEssGroup(message,earlier);
            message.Summary=BuildSummary(message,message.Text);
        }
        public static void ReconcileWithHistory(Signal entry,List<Signal> earlier)
        {
            ReconcileLocal(entry,earlier);
            if(entry==null || earlier==null || entry.Kind!="危险")return;
            var memory=new HullMemory(entry.Time);
            foreach(var e in earlier)memory.Remember(e);
            memory.Fill(entry,false);
        }
        internal static void ReconcileLocal(Signal entry,List<Signal> earlier)
        {
            if(entry==null || entry.At==null || entry.Kind!="危险" || earlier==null || earlier.Count==0)return;
            if(entry.SpecialTag.StartsWith("前往 ",StringComparison.Ordinal) && entry.Targets.Length>0 && entry.Hull!="")return;
            ResolveEssGroup(entry,earlier);
            // Special Horkkisen headcount delta tracking across up to 15 minutes.
            if(entry.SpecialWatch && entry.At.Id==HorkkisenId){
                int currCount=ParseCount(entry.Quantity);
                if(currCount>0 && !entry.Quantity.StartsWith("+")){
                    for(int i=earlier.Count-1;i>=0;i--){
                        var cand=earlier[i];
                        if(!cand.SpecialWatch || cand.At==null || cand.At.Id!=HorkkisenId || cand.Kind!="危险")continue;
                        if(entry.Time<cand.Time || (entry.Time-cand.Time).TotalSeconds>900)break;
                        int prevCount=ParseCount(cand.Quantity);
                        if(prevCount>0 && !cand.Quantity.StartsWith("+")){
                            if(currCount>prevCount){
                                int delta=currCount-prevCount;
                                bool depart=horkDepart.IsMatch(entry.Text);
                                entry.SpecialTag=(depart?"霍尔吉森 隐投队伍出发 加人":"霍尔吉森 隐投队伍加人")+" (+"+delta+" → "+currCount+" 人)";
                                entry.Summary=BuildSummary(entry,entry.Summary);
                            }
                            break;
                        }
                    }
                }
            }
            // Carry forward unlocated suspected-dropper clues (e.g. "00:54 PilotX Manticore" followed by "00:55 L-VXTK PilotX nv").
            if(entry.Targets.Length==1 && (entry.Hull=="" || entry.WatchReason=="")){
                string targetName=entry.Targets[0];
                for(int i=earlier.Count-1;i>=0;i--){
                    var cand=earlier[i];
                    if(cand.At==entry.At && (cand.Kind=="安全" || cand.PartialDeparture))break;
                    if(cand.Channel!=entry.Channel || cand.At!=null || cand.Kind!="危险")continue;
                    if(entry.Time<cand.Time || (entry.Time-cand.Time).TotalSeconds>180)break;
                    if(cand.Targets.Length==1 && String.Equals(cand.Targets[0],targetName,StringComparison.OrdinalIgnoreCase)){
                        if(entry.Hull=="" && cand.Hull!="" && CanCarry(cand,entry))CarryHull(cand,entry);
                        if(entry.WatchReason=="" && cand.WatchReason!="")entry.WatchReason=cand.WatchReason;
                        if(entry.WatchReason!="" || entry.HighValue)entry.IsShuttle=false;
                        entry.Summary=BuildSummary(entry,entry.Summary);
                        break;
                    }
                }
            }
            // Keep exact-name clues above, but never borrow another staging roster.
            if(entry.SpecialWatch && entry.At.Id==HorkkisenId)return;
            Signal prev=null;
            for(int i=earlier.Count-1;i>=0;i--){
                var cand=earlier[i];
                if(cand.At!=entry.At)continue;
                if(cand.Kind=="安全" || cand.PartialDeparture)return;
                if(cand.Channel!=entry.Channel)continue;
                if(cand.Kind=="危险" && entry.Time>=cand.Time && (entry.Time-cand.Time).TotalSeconds<=150){prev=cand;break;}
            }
            if(prev==null)return;
            // Rule 1 (#11): If previous already identified a spaced ID, never overwrite or re-correct it on subsequent reports.
            var prevSpaced=prev.Targets.Where(t=>t.Contains(" ")).ToArray();
            if(!entry.Colored && prevSpaced.Length>0){
                if(entry.Targets.Length==0){
                    if(prevSpaced.Any(p=>entry.Text.IndexOf(p,StringComparison.OrdinalIgnoreCase)>=0 ||
                        p.Split(' ').Any(w=>w.Length>=3 && ContainsAsciiToken(entry.Text,w))))
                        entry.Targets=(string[])prev.Targets.Clone();
                }else{
                    var protectedNames=entry.Targets.Select(t=>prevSpaced.FirstOrDefault(p=>IsPartialOf(t,p) || IsPartialOf(p,t))??t)
                        .Distinct(StringComparer.OrdinalIgnoreCase).Take(4).ToArray();
                    entry.Targets=protectedNames;
                }
            }
            // Rule 2 (#11): If new entry has accurate IDs and previous had empty or partial (non-spaced) IDs, supplement/replace old inaccurate info.
            if(!prev.Colored && entry.Targets.Length>0 && prevSpaced.Length==0){
                bool prevMissing=prev.Targets.Length==0;
                bool prevHasPartial=prev.Targets.Any(old=>entry.Targets.Any(neu=>IsPartialOf(old,neu)));
                if(prevMissing || prevHasPartial){
                    if(prevMissing)prev.Targets=(string[])entry.Targets.Clone();
                    else prev.Targets=prev.Targets.Select(old=>entry.Targets.FirstOrDefault(neu=>IsPartialOf(old,neu))??old)
                        .Distinct(StringComparer.OrdinalIgnoreCase).Take(4).ToArray();
                    prev.Summary=BuildSummary(prev,prev.Summary);
                }
            }
            // Carry forward missing hull / watch clues, while letting a new non-shuttle hull reset shuttle low-priority (#14).
            bool sameSenderExplicit=String.Equals(entry.Pilot,prev.Pilot,StringComparison.OrdinalIgnoreCase) && (entry.Time-prev.Time).TotalSeconds<=60;
            bool sameContext=sameSenderExplicit || entry.Targets.Length==0 || prev.Targets.Length==0 ||
                entry.Targets.Any(t=>prev.Targets.Contains(t,StringComparer.OrdinalIgnoreCase));
            if(sameContext){
                if(!entry.Colored && sameSenderExplicit && prev.Targets.Length>0){
                    entry.Targets=prev.Targets.Concat(entry.Targets).Distinct(StringComparer.OrdinalIgnoreCase).Take(4).ToArray();
                    MergeShuttleRows(prev,entry);
                }
                if(entry.Hull=="" && prev.Hull!="" && CanCarry(prev,entry)){
                    CarryHull(prev,entry);
                }else if(sameSenderExplicit && entry.Hull!="" && entry.HullMemoryAt==DateTime.MinValue && AdditionalPilot(prev,entry)){
                    entry.Hull=MergeHulls(prev.Hull,entry.Hull);
                    entry.HighValue=entry.HighValue||prev.HighValue;
                }
                if(entry.WatchReason=="" && prev.WatchReason!="" && (entry.Hull=="" || entry.Targets.Length!=0 || prev.Targets.Length==0))entry.WatchReason=prev.WatchReason;
                if(entry.Quantity=="" && prev.Quantity!="")entry.Quantity=prev.Quantity;
                if(entry.WatchReason!="" || entry.HighValue)entry.IsShuttle=false;
                if(prev.EssTheft || entry.EssTheft){
                    if(!entry.EssTheft){entry.EssTheft=true;ResolveEssGroup(entry,earlier);}
                    string tmp;
                    int sec=entry.EssDurationSeconds==0?ParseEssSeconds(entry.Text??"",out tmp):0;
                    if(sec>0){entry.EssDurationSeconds=sec;entry.EssEndUtc=entry.Time.AddSeconds(sec);}
                    else if(entry.EssDurationSeconds==0 && prev.EssDurationSeconds>0 && prev.EssEndUtc>entry.Time){
                        entry.EssDurationSeconds=prev.EssDurationSeconds;entry.EssEndUtc=prev.EssEndUtc;
                    }
                }
                if(entry.EssBank=="" && prev.EssBank!="")entry.EssBank=prev.EssBank;
                entry.Summary=BuildSummary(entry,entry.Summary);
            }
        }
        // History is chronological. Reconciliation consults at most three relevant predecessors:
        // the last local report (including a clear), a pilot clue, and the last absolute Horkkisen count.
        internal static void ReconcileFrame(List<Signal> history,DateTime? now=null)
        {
            var danger=new Dictionary<Tuple<Star,string>,int>();
            var latest=new Dictionary<Tuple<Star,string>,int>();
            var ended=new Dictionary<int,int>();
            var clues=new Dictionary<string,Dictionary<string,Signal>>(StringComparer.OrdinalIgnoreCase);
            int absolute=-1;
            var earlier=new List<Signal>(3);
            for(int i=0;i<history.Count;i++){
                var item=history[i];
                Dictionary<string,Signal> channels;
                if(item.At==null){
                    if(item.Kind=="危险" && item.Targets.Length==1){
                        string name=item.Targets[0];
                        if(!clues.TryGetValue(name,out channels))clues[name]=channels=new Dictionary<string,Signal>();
                        channels[item.Channel??""]=item;
                    }
                    continue;
                }
                var key=Tuple.Create(item.At,item.Channel);
                int prev,boundary;
                if(item.Kind=="安全" || item.PartialDeparture)ended[item.At.Id]=i;
                if(item.Kind=="危险"){
                    if(danger.TryGetValue(key,out prev) && (item.Time-history[prev].Time).TotalSeconds<=150){
                        history[i]=item=item.Clone();
                        history[prev]=history[prev].Clone();
                        int local=latest[key];
                        if(ended.TryGetValue(item.At.Id,out boundary) && boundary>local)local=boundary;
                        earlier.Clear();
                        if(absolute>=0 && absolute<local)earlier.Add(history[absolute]);
                        earlier.Add(history[local]);
                        if(absolute>local)earlier.Add(history[absolute]);
                        Signal clue;
                        if(item.Targets.Length==1 && clues.TryGetValue(item.Targets[0],out channels) &&
                            channels.TryGetValue(item.Channel??"",out clue) && (!ended.TryGetValue(item.At.Id,out boundary) || clue.Time>history[boundary].Time))earlier.Add(clue);
                        ReconcileLocal(item,earlier);
                    }
                    danger[key]=i;
                    if(item.SpecialWatch && item.At.Id==HorkkisenId && ParseCount(item.Quantity)>0 && !item.Quantity.StartsWith("+"))absolute=i;
                }
                latest[key]=i;
            }
            if(history.Count>0)HullMemory.Apply(history,now??history[history.Count-1].Time);
        }
        static string MaskMatches(Regex pattern,string body,ref string masked)
        {
            if(masked!=null){
                var chars=masked.ToCharArray();
                foreach(Match m in pattern.Matches(body))for(int i=m.Index;i<m.Index+m.Length;i++)chars[i]='|';
                masked=new string(chars);
            }
            return pattern.Replace(body,m=>new string('|',m.Length));
        }
        static void RecordVictim(Signal e,string name)
        {
            name=spaces.Replace(name.Trim().Trim('*').Trim()," ");
            if(name=="" || e.OwnLoss)return;
            e.KillReport=true;
            e.OwnLoss=String.Equals(name,spaces.Replace((e.Pilot??"").Trim()," "),StringComparison.OrdinalIgnoreCase);
            if(e.Victim=="" || e.OwnLoss)e.Victim=name;
        }
        // Keep the original log for display. Remove historical names, ships and URLs before
        // system lookup, ESS timers, pilot extraction or threat detection (also in color mode).
        static string StripReport(Signal e,ref string masked)
        {
            string body=e.Text;
            var url=killUrl.Match(body);
            if(url.Success && long.TryParse(url.Groups["id"].Value,out e.ReportKillId))e.KillReport=true;
            if(!e.KillReport && !kill.IsMatch(body))return body;
            if(body.Contains("<")){
                body=linkMarkup.Replace(body,"");
                masked=null; // stripped markup changes offsets; never reuse the old color runs
            }
            if(e.KillReport)body=MaskMatches(killUrl,body,ref masked);
            var envelopes=killEnvelope.Matches(body);
            if(envelopes.Count>0){
                foreach(Match envelope in envelopes)RecordVictim(e,envelope.Groups["victim"].Value);
                body=MaskMatches(killEnvelope,body,ref masked);
            }
            // A plain label without parentheses has no reliable end delimiter.
            var label=kill.Match(body);
            if(label.Success){
                RecordVictim(e,body.Substring(label.Index+label.Length).Trim(' ','|'));
                body=body.Substring(0,label.Index);
                if(masked!=null)masked=masked.Substring(0,label.Index);
            }
            return body;
        }
        public static void Analyze(Universe map,Signal e,bool local,Star current,string[] keywords,string masked=null,string[] linkedPilots=null,bool skipTextPilots=false,HashSet<string> excludedIdWords=null,HashSet<string> knownPilots=null)
        {
            if(e.Colored){
                if(e.AmberPilots==null){
                    e.AmberPilots=linkedPilots==null?new string[0]:(string[])linkedPilots.Clone();
                    e.ColorMask=masked;
                }
                e.AmberPilots=e.AmberPilots.Where(p=>!String.IsNullOrWhiteSpace(p) && !systemWords.IsMatch(p) && !Address.IsMatch(p)).ToArray();
                masked=e.ColorMask;linkedPilots=e.AmberPilots;skipTextPilots=true;
                // Names are already masked. A known name in the remaining white
                // text must not hide a hull or a system from the tactical parser.
                knownPilots=null;e.Targets=new string[0];e.Observation=null;
            }
            e.Kind="发言";e.Quantity="";e.ReportedGroup=e.EssRaid=false;e.DuPilot=null;e.HullFollowupPilot=null;e.ShuttlePilots=null;
            if(topic.IsMatch(e.Text))return;
            string body=StripReport(e,ref masked);
            if(!local && !e.KillReport){
                string normalized=spaces.Replace(body.Replace('’','\'').Trim()," ");
                if(normalized.Equals("du",StringComparison.OrdinalIgnoreCase))return;
                var du=duReply.Match(normalized);
                if(du.Success && (knownPilots==null || !knownPilots.Contains(normalized))){
                    string name=du.Groups["name"].Value.Trim();
                    if(String.Equals(name,"alt",StringComparison.OrdinalIgnoreCase) || systemWords.IsMatch(name) || Address.IsMatch(name))return;
                    // The marker must be outside the amber link; never promote
                    // a white name (or the prefix of a longer linked name).
                    bool linked=linkedPilots!=null && linkedPilots.Length==1 && String.Equals(linkedPilots[0],name,StringComparison.OrdinalIgnoreCase);
                    if(name.Length>=3 && person.IsMatch(name) && ((!skipTextPilots && (linkedPilots==null || linkedPilots.Length==0)) || linked)){
                        e.DuPilot=name;return;
                    }
                    if(skipTextPilots && (linkedPilots==null || linkedPilots.Length==0))return;
                }
            }
            if(!local && !e.KillReport && body.IndexOf("dscan.",StringComparison.OrdinalIgnoreCase)>=0){
                int index,length;
                e.ScanId=DScan.IdFrom(body,out index,out length);
                if(e.ScanId!=null){
                    body=body.Remove(index,length).Insert(index,"|");
                    if(masked!=null)masked=masked.Length>=index+length?masked.Remove(index,length).Insert(index,"|"):null;
                    if(skip.IsMatch(body)){e.ScanId=null;return;}
                    if(Regex.IsMatch(body,@"^[\s|<>()\[\]【】（）。，.!:：,;！]*(?:(?:d-?scan|扫描|舰队扫描)[\s|<>()\[\]【】（）。，.!:：,;！]*)?$",Flags)){e.Kind="扫描";return;}
                }
            }
            if(skip.IsMatch(body) && !e.KillReport)return;
            string original=masked??body;
            if(e.KillReport)linkedPilots=null;
            e.Wormhole=IsWormholeText(original);
            bool essDetected=essCue.IsMatch(body);
            if(e.KillReport && !essDetected && !risk.IsMatch(body) && !safe.IsMatch(body) && !unsafeText.IsMatch(body)){
                e.Kind="战报";
                var locations=Extract(map,ref original,knownPilots);
                if(locations.Count==1)e.At=locations[0];
                e.Summary=(e.OwnLoss?"队友自损 ":"击毁消息 ")+e.Text;return;
            }
            e.Likely=likelyCue.IsMatch(body);
            if(e.Wormhole)original=holeDescription.Replace(wormhole.Replace(original,"|"),"|");
            var bankMatch=bankPhrase.Match(original);
            if(bankMatch.Success){
                e.EssBank=FormatBankText(bankMatch);
                string withoutBank=bankPhrase.Replace(original,"|").Trim(' ','|','*');
                // Standalone bounty bank paste (Russian "Главный банк: 103 миллион ISK", Chinese "主赏金池：...", English "Main Bank: ...") is ignored unless accompanied by ESS theft/combat intel.
                if(!essDetected && !risk.IsMatch(withoutBank) && !safe.IsMatch(withoutBank)){
                    e.Kind="发言";e.At=null;return;
                }
                original=bankPhrase.Replace(original,"|");
            }
            string t=original.Replace('＋','+').Replace('’','\'').Replace('\u00a0',' ').Replace('\t',' ');
            bool jumpedIn=false;
            if(essDetected){
                e.EssTheft=true;
                string stripped;
                int essSec=ParseEssSeconds(t,out stripped);
                if(essSec>0){
                    e.EssDurationSeconds=essSec;
                    e.EssEndUtc=e.Time.AddSeconds(essSec);
                    t=stripped;
                }
                t=essCue.Replace(t,"|");
            }
            bool query=t.Contains("?")||t.Contains("？")||statusQuestion.IsMatch(t);
            bool bucket=false;
            if(!local && !e.KillReport && bucketCue.IsMatch(t)){
                string source=t;
                t=bucketCue.Replace(source,m=>{
                    if(InsideKnownPilot(source,m.Index,m.Length,knownPilots) && !(bucketWord.IsMatch(m.Value) && m.Value.Contains(" ")))return m.Value;
                    bucket=true;return "|";
                });
                if(bucket){
                    query=query || bucketQuestion.IsMatch(t) || inquiry.IsMatch(t);
                    bucket=!bucketDenied.IsMatch(source);
                }
            }
            var direction=wentTo.Match(t);
            if(direction.Success)t=wentTo.Replace(t,"|");
            // A pilot surname can itself be a system (e.g. Vale). Respect the
            // app's explicit "system count names nv" format before free-text matching.
            var counted=countedReport.Match(t);
            Star leading=counted.Success?map.Find(counted.Groups[1].Value):null;
            List<Star> places;
            if(leading!=null && !routeWord.IsMatch(counted.Groups[2].Value)){
                places=new List<Star>{leading};t=counted.Groups[2].Value;
            }else places=Extract(map,ref t,knownPilots);
            // Resolve "jump h-5" / "跳 h-5" short system prefix when no full system name was found.
            if(places.Count==0){
                var jm=jumpPrefix.Match(t);
                if(jm.Success){
                    var targetStar=ResolvePrefix(map,jm.Groups["sys"].Value,current);
                    if(targetStar!=null){
                        places.Add(targetStar);jumpedIn=true;
                        t=t.Remove(jm.Index,jm.Length).Insert(jm.Index,"|");
                    }
                }
            }
            bool hork=places.Any(p=>p.Id==HorkkisenId) || IsHorkkisenText(body);
            if(hork){
                var horkStar=places.FirstOrDefault(p=>p.Id==HorkkisenId)??map.Find("Horkkisen");
                if(horkStar!=null){e.At=horkStar;e.SpecialWatch=true;}
            }else{
                e.At=places.Count==1?places[0]:places.Count==0&&local&&!e.Wormhole&&!e.KillReport?current:null;
            }
            if(!query && !essDetected && inquiry.IsMatch(t) && (linkedPilots==null || linkedPilots.Length==0)){
                string rest=inquiry.Replace(t," ");
                query=requestOnly.IsMatch(rest);
                if(!query && (risk.IsMatch(rest) || safe.IsMatch(rest) || headcount.IsMatch(rest)))t=inquiry.Replace(t,"|");
            }
            if(query || (!hork && places.Count>1)){e.Kind=query?"询问":"多星系";return;}
            bool negative=unsafeText.IsMatch(t);
            string text=Ships.Read(t,e,knownPilots);
            if(!negative && safe.IsMatch(t) && !risk.IsMatch(safe.Replace(text,"")) && e.WatchReason==""){
                e.Kind="安全";e.Summary=(hork?"霍尔吉森 ":"")+(localClear.IsMatch(t)?"离开本地":"已报安全");return;
            }
            bool risky=negative || risk.IsMatch(text) || e.EssTheft || jumpedIn || bucket,custom=keywords.Length!=0 && MatchAny(body,keywords);
            if(!Accepts(e,keywords))return;
            risky=risky || e.WatchReason!="" || hork;
            var n=headcount.Match(text);
            if(n.Success)e.Quantity=n.Groups["pre"].Value+n.Groups["number"].Value+(n.Groups["post"].Success?"+":"");
            // Count explicit people, not hull multipliers such as “5x Sabre” or “5艘”.
            for(var count=n;count.Success;count=count.NextMatch()){
                if(ParseCount(count.Groups["number"].Value)<5 || count.Value.EndsWith("艘"))continue;
                if(e.Hull!="" && count.Value.IndexOfAny(new[]{'x','X','×','个'})>=0)continue;
                e.ReportedGroup=e.EssRaid=true;break;
            }
            if(e.Wormhole && !risky && e.Quantity=="" && e.Hull=="" && (linkedPilots==null || linkedPilots.Length==0)){
                e.Kind="虫洞";e.Summary=e.Text;return;
            }
            if(hork){
                bool depart=horkDepart.IsMatch(body);
                bool addCue=horkAdd.IsMatch(body) || e.Quantity.StartsWith("+");
                if(depart && addCue)e.SpecialTag="霍尔吉森 隐投出发/加人";
                else if(depart)e.SpecialTag="霍尔吉森 隐投出发";
                else if(addCue)e.SpecialTag=e.Quantity.StartsWith("+")?"霍尔吉森 隐投加人("+e.Quantity+")":"霍尔吉森 隐投加人";
                else e.SpecialTag="霍尔吉森活动报告";
            }
            if(direction.Success && !hork)SetDirection(map,e,direction,e.At??current);
            // Strip only hard tactical delimiters & counts (never chop middle of spaced pilot names like "Black Out" or "The Reaper").
            if(hork)text=horkName.Replace(horkDepart.Replace(horkAdd.Replace(text,"|"),"|"),"|");
            string cleaned=hardDelimWords.Replace(multiWordNoise.Replace(numbers.Replace(unsafeText.Replace(text,"|"),"|"),"|"),"|");
            cleaned=tacticalCue.Replace(cleaned,"|");
            cleaned=systemWords.Replace(Address.Replace(cleaned,"|"),"|");
            if(cleaned.Contains("不明"))cleaned=unknownHull.Replace(cleaned,"|");
            if(excludedIdWords==null && e.PlainWords!=null && e.PlainWords.Length>0)
                excludedIdWords=new HashSet<string>(e.PlainWords,StringComparer.OrdinalIgnoreCase);
            if(linkedPilots!=null)linkedPilots=linkedPilots.Where(p=>!bucketWord.IsMatch(CleanLinkedPilot(p))).ToArray();
            string[] candidates=new string[0];
            string rawAmbiguous="";
            string[] roster=null;
            bool hasUnparsedText=false;
            if(skipTextPilots){
                // Color-verified line: ONLY amber entity links become pilot IDs; white words are strictly excluded.
                if(linkedPilots!=null && linkedPilots.Length>0){
                    // A repeated white spelling does not invalidate a separate amber span.
                    roster=linkedPilots.Select(CleanLinkedPilot).Where(p=>p.Length>=3 && !String.Equals(p,"alt",StringComparison.OrdinalIgnoreCase) && (e.Colored || !IsExcludedWhiteId(p,excludedIdWords))).Distinct(StringComparer.OrdinalIgnoreCase).Take(hork?Int32.MaxValue:17).ToArray();
                    e.Targets=roster.Take(4).ToArray();
                    candidates=e.Targets;
                }else{
                    e.Targets=new string[0];
                    // A verified white remainder is prose, not an anonymous sighting.
                    // Keep the legacy fallback only for text with no screen evidence.
                    hasUnparsedText=!e.Colored && residualWord.IsMatch(cleaned);
                }
            }else{
                var foundPilots=new List<string>();
                int qtyVal=ParseCount(e.Quantity);
                bool multiQty=qtyVal>=2;
                var segments=segmentBreak.Split(cleaned);
                foreach(string rawSeg in segments){
                    string seg=spaces.Replace(rawSeg.Trim().Trim('+','-','^','*').Trim()," ");
                    seg=TrimSegmentSoftEdges(seg,knownPilots);
                    if(hork && casualChatWords.Contains(seg))continue;
                    if(seg.Length<3 || !latinLetter.IsMatch(seg) || distancePrefix.IsMatch(seg))continue;
                    if(keywords.Contains(seg,StringComparer.OrdinalIgnoreCase) || IsExcludedWhiteId(seg,excludedIdWords))continue;
                    int wordCount=seg.Split(' ').Length;
                    // Check known-pilot DP split first for multi-word glued segments (e.g. "Vex Marlow Kira Vale").
                    if(wordCount>=2 && knownPilots!=null && !knownPilots.Contains(seg)){
                        var splitOut=new List<string>();
                        if(SplitKnown(seg,knownPilots,splitOut)==1 && splitOut.Count>0){
                            foreach(var p in splitOut)if(!IsExcludedWhiteId(p,excludedIdWords))foundPilots.Add(p);
                            continue;
                        }
                    }
                    if(wordCount<=4 && seg.Length<=37 && person.IsMatch(seg)){
                        if(wordCount==4 && (multiQty || (leading!=null && e.Quantity=="")) && (knownPilots==null || !knownPilots.Contains(seg))){
                            if(rawAmbiguous=="")rawAmbiguous=seg;
                        }else{
                            foundPilots.Add(seg);
                        }
                    }else if(longPilot.IsMatch(seg) && wordCount>=4){
                        if(rawAmbiguous=="")rawAmbiguous=seg;
                    }
                }
                roster=foundPilots.Distinct(StringComparer.OrdinalIgnoreCase).Take(hork?Int32.MaxValue:17).ToArray();
                candidates=roster.Length<=4?roster:roster.Take(4).ToArray();
                // Multi-pilot count (e.g. "2 Alpha Bravo") with a single unseparated spaced candidate is ambiguous
                // unless that exact spaced name is already known.
                bool ambiguous=multiQty && candidates.Length==1 && candidates[0].Contains(" ") &&
                    (knownPilots==null || !knownPilots.Contains(candidates[0]));
                if(ambiguous){
                    if(rawAmbiguous=="")rawAmbiguous=candidates[0];
                    e.Targets=new string[0];
                }else{
                    e.Targets=candidates;
                }
                if(linkedPilots!=null && linkedPilots.Length>0){
                    roster=linkedPilots.Select(CleanLinkedPilot).Where(p=>p.Length>=3 && !IsExcludedWhiteId(p,excludedIdWords)).Concat(ambiguous?e.Targets:roster).Distinct(StringComparer.OrdinalIgnoreCase).Take(hork?Int32.MaxValue:17).ToArray();
                    e.Targets=roster.Take(4).ToArray();
                    candidates=e.Targets;
                }
            }
            bool removedReporter=false;
            if(hork && e.Targets.Length>0){
                e.Targets=roster.Where(p=>!String.Equals(p,e.Pilot,StringComparison.OrdinalIgnoreCase)).ToArray();
                removedReporter=e.Targets.Length!=roster.Length;
                roster=e.Targets;
            }
            if(!local && (e.Targets.Length>0 || e.Hull!="" || e.At!=null)){
                // Keep an empty original roster too: reconciliation can later
                // populate Targets on an anonymous count, not a new sighting.
                e.Observation=new HullObservation(e,t,roster??e.Targets,removedReporter || rawAmbiguous!="");
                if(e.Hull!="" && rawAmbiguous=="")e.ShuttlePilots=HullObservation.ShuttleRows(e,t,roster??e.Targets);
            }
            string known=String.Join("/",e.Targets.Take(2));
            if(known=="" && !skipTextPilots && rawAmbiguous!="")known=rawAmbiguous;
            bool report=risky || custom || (!local && places.Count==1 && (known!=""||e.Quantity!=""||e.Hull!=""||hasUnparsedText));
            if(!report){e.Kind=places.Count>0?"提及":"发言";return;}
            e.Kind="危险";
            e.Tags=Tags(original);
            if(bucket)e.Tags=(e.Tags+" 踢桶").Trim();
            if(jumpedIn)e.Tags=String.Join(" ",new[]{"跳入",e.Tags}.Where(x=>!String.IsNullOrEmpty(x)).Distinct());
            string essPart=FormatEssPart(e);
            string hullPart=e.Hull!=""?(e.Likely?"疑似"+e.Hull:e.Hull):(!e.EssTheft && nvWord.IsMatch(e.Text??"")?"船型不明":(e.Likely?"疑似":""));
            var parts=new[]{e.SpecialTag,essPart,e.Quantity==""?"":e.Quantity+"人",known,hullPart,e.WatchReason==""?e.Tags:"疑隐投 "+e.WatchReason};
            e.Summary=String.Join(" ",parts.Where(p=>!String.IsNullOrEmpty(p)));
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
        public Threat.ActivityTags Tags;
        public bool HasCovertHistory {get{return Tags.Blops>0 || Tags.Cyno>0;}}
        public Signal Interdictor;
        public DateTime PairTime;
        public int Rank;
        public bool Whaler,Firepower,IsTackle;
        public string PartnerName="",GroupKey="";
        public string[] Partners=new string[0];
        public bool Confirmed {get{return Rank>=3;}}
        public string Basis {get{return (HasCovertHistory?Tags.Label:"")+(Interdictor==null?"":(HasCovertHistory?" + ":"")+"轻拦联判 · "+String.Join("、",Partners)+" · "+Interdictor.Place);}}
        public bool Manual;
        public string Verification="等待核验";
        internal const string HistoryLabel="有隐投记录";
        // https://github.com/zkillboard/zkillboard/blob/master/information/faq.md#character-labels
        internal const string HistoryHelp="zKillboard · BLOPS 角色标签\n过去 90 天内，该角色曾驾驶黑隐特勤战列舰（Black Ops），\n作为攻击方出现在击杀报告中。\n这只反映历史战报，不代表当前正在隐投。\n仅命中 CYNO 或轻拦联判，不等于命中 BLOPS。";
        public string Help {get{return "本次依据："+Basis+"\n\n"+HistoryHelp;}}
        public string Level {get{return Rank==5?"确认投子小组":Rank==4?"掘金者确认":Rank==3?"概率隐投":Rank==2?"疑似隐投":Rank==1?"可能隐投":HasCovertHistory?HistoryLabel:"疑似隐投";}}
        public string Label {get{return Name==""?"星系线索":Name;}}
        public string Detail {get{return Level+" "+Label+" "+Latest.Place+" "+(Manual?"投子清单":Evidence.WatchReason)+" "+Latest.Clock+" "+DisplayTime.Zone+(Name==""?"":" "+Verification)+(Interdictor==null?"":" · 轻拦 "+Interdictor.Place+" "+Interdictor.Clock);}}
    }
    class IntelFrame
    {
        public const int ClearDelaySeconds=120,QuietSeconds=180;
        internal const int ClearHistorySeconds=3600;
        public readonly Dictionary<int,Signal> ActiveReports=new Dictionary<int,Signal>();
        public readonly Dictionary<int,Signal> EssAlerts=new Dictionary<int,Signal>();
        public readonly Dictionary<int,Signal> MissingReports=new Dictionary<int,Signal>();
        public readonly Dictionary<int,Signal> SafeConfirmed=new Dictionary<int,Signal>();
        public HashSet<int> Risk=new HashSet<int>();
        public HashSet<int> Missing=new HashSet<int>();
        public HashSet<int> Shuttles=new HashSet<int>();
        public HashSet<int> LowPriority=new HashSet<int>();
        public List<Signal> Bubbles=new List<Signal>();
        public List<Trace> Tracks=new List<Trace>();
        public HashSet<int> Crowds=new HashSet<int>(),Valuable=new HashSet<int>();
        public Dictionary<int,double> Strength=new Dictionary<int,double>();
        public List<PilotWatch> Watches=new List<PilotWatch>();
        public IDictionary<string,CovertRecord> Records=new Dictionary<string,CovertRecord>(StringComparer.OrdinalIgnoreCase);
        public readonly HashSet<string> StandDown=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        internal readonly HashSet<string> SquadRows=new HashSet<string>();
        // Use the raw, chronological reports, not the risk markers: movements, a later
        // clr and short display timers must not erase evidence of nearby activity.
        void ResolveClears(IEnumerable<Signal> history,DateTime now,int seconds)
        {
            var latest=new Dictionary<int,Signal>();
            var threats=new List<Signal>();
            foreach(var e in history){
                if(e.At==null || e.PartialDeparture)continue;
                if(e.Kind=="安全")latest[e.At.Id]=e;
                else if(e.Kind=="危险")latest.Remove(e.At.Id);
                // Other alerts defer confirmation without inventing a hostile sighting.
                if(e.Kind!="安全" || e.KillReport || e.Wormhole)threats.Add(e);
            }
            if(latest.Count==0)return;
            var latestViews=new List<Signal>();
            var affected=new Dictionary<int,List<Signal>>();
            foreach(var raw in latest.Values){
                var clear=raw.Clone();
                clear.SafeAt=raw.Time.AddSeconds(ChannelIntel.ClearState(raw)=="离开本地"?ClearDelaySeconds:QuietSeconds);
                foreach(int id in raw.At.QuietArea()){
                    List<Signal> group;
                    if(!affected.TryGetValue(id,out group))affected[id]=group=new List<Signal>();
                    group.Add(clear);
                }
                latestViews.Add(clear);
            }
            foreach(var e in threats){
                List<Signal> group;
                if(!affected.TryGetValue(e.At.Id,out group))continue;
                var until=e.Time.AddSeconds(QuietSeconds);
                foreach(var clear in group){
                    // A report after confirmation ends the green flash, but cannot
                    // resurrect an already completed departure and ring it again.
                    if(e.Time>clear.SafeAt)clear.SafeAt=DateTime.MinValue;
                    else if(until>clear.SafeAt)clear.SafeAt=until;
                }
            }
            foreach(var clear in latestViews){
                if(now<clear.SafeAt){
                    clear.Kind=ChannelIntel.ClearState(clear);
                    if(clear.DuPilot==null)clear.Summary=clear.Kind;
                    Missing.Add(clear.At.Id);MissingReports[clear.At.Id]=clear;
                }else if((now-clear.SafeAt).TotalSeconds<Math.Min(12,seconds)){
                    clear.Summary="星系安全";SafeConfirmed[clear.At.Id]=clear;
                }else continue;
                Bubbles.Add(clear);
            }
        }
        // Filter the frame only, never the source observations. A DU is not a
        // new sighting and must not renew risk or assign a fleet hull to a solo.
        static void ApplyDepartures(List<Signal> history)
        {
            var gone=new Dictionary<int,HashSet<string>>();
            for(int i=history.Count-1;i>=0;i--){
                var e=history[i];
                if(e.At==null)continue;
                int id=e.At.Id;
                HashSet<string> pilots;
                if(e.PartialDeparture){
                    if(!gone.TryGetValue(id,out pilots))gone[id]=pilots=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    pilots.Add(e.DuPilot);history.RemoveAt(i);continue;
                }
                if(e.Kind=="安全"){gone.Remove(id);continue;}
                if(!gone.TryGetValue(id,out pilots) || !e.Targets.Any(pilots.Contains))continue;
                var remaining=e.Targets.Where(n=>!pilots.Contains(n)).ToArray();
                int count;
                Int32.TryParse(e.Quantity.Trim('+'),out count);
                count=Math.Max(count,e.Targets.Length)-(e.Targets.Length-remaining.Length);
                if(count==0 && !e.EssTheft && !e.ReportedGroup){history.RemoveAt(i);continue;}
                var view=e.Clone();view.Targets=remaining;
                view.Quantity=count>0?count.ToString():"";
                view.Hull=view.WatchReason="";view.HighValue=view.IsShuttle=false;view.ShuttlePilots=null;
                ChannelIntel.RefreshSummary(view);history[i]=view;
            }
        }
        public static IntelFrame Build(IEnumerable<Signal> source,DateTime now,int seconds,bool motion,int riskSeconds=Settings.DefaultRiskSeconds,int watchSeconds=600,HashSet<string> marked=null,Dictionary<string,PilotTag> pilotTags=null,IEnumerable<Signal> extraHistory=null,IDictionary<string,CovertRecord> records=null)
        {
            var droppers=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if(marked!=null)droppers.UnionWith(marked);
            if(pilotTags!=null)foreach(var kv in pilotTags)if((kv.Value&PilotTag.Dropper)!=0)droppers.Add(kv.Key);
            var frame=new IntelFrame();
            if(records!=null)frame.Records=records;
            int lookback=Math.Max(Math.Max(riskSeconds,watchSeconds),2700);
            var cutoff=now.AddSeconds(-Math.Max(lookback,ClearHistorySeconds));
            var history=source.Where(e=>(e.Kind=="危险" || e.Kind=="安全" || e.PartialDeparture || e.KillReport || e.Wormhole) &&
                e.Time<=now && e.Time>cutoff).OrderBy(e=>e.Time).ToList();
            // A single-channel departure must not erase another channel's unrelated contacts.
            for(int i=0;i<history.Count;i++){
                var du=history[i];if(du.DuPilot==null || du.Kind!="安全" || du.At==null)continue;
                for(int j=i-1;j>=0;j--){
                    var other=history[j];if((du.Time-other.Time).TotalSeconds>=riskSeconds)break;
                    if(other.At!=du.At)continue;
                    if(other.Kind=="安全")break;
                    if(other.Channel==du.Channel || other.Kind!="危险")continue;
                    if(other.Targets.Length==1 && String.Equals(other.Targets[0],du.DuPilot,StringComparison.OrdinalIgnoreCase) && !other.ReportedGroup)continue;
                    var partial=du.Clone();partial.Kind="去向不明";history[i]=partial;break;
                }
            }
            if(history.Any(e=>e.Kind=="安全") || (extraHistory!=null && extraHistory.Any(e=>e.Kind=="安全")))
                frame.ResolveClears(extraHistory==null?history.AsEnumerable():extraHistory.Where(e=>e.Time<=now && e.Time>cutoff)
                    .Concat(history).OrderBy(e=>e.Time),now,seconds);
            var riskCutoff=now.AddSeconds(-lookback);
            history.RemoveAll(e=>e.Time<=riskCutoff || (e.Kind!="危险" && e.Kind!="安全" && !e.PartialDeparture));
            // Reconcile older inaccurate IDs and protect already-identified spaced IDs (#11) without breaking untouched object identity.
            ChannelIntel.ReconcileFrame(history,now);
            foreach(var row in SquadRules.Detect(history,now,riskSeconds))frame.SquadRows.Add(row.BubbleKey);
            if(history.Any(e=>e.PartialDeparture))ApplyDepartures(history);
            var essCounts=ChannelIntel.ActiveEssCounts(history,now,riskSeconds);
            for(int i=0;i<history.Count;i++)history[i]=ChannelIntel.EssView(history[i],essCounts);
            CovertRules.Apply(frame,history,now,riskSeconds,droppers);
            var current=new Dictionary<int,Signal>();
            var essCurrent=new Dictionary<int,Signal>();
            var tracks=new Dictionary<string,Trace>(StringComparer.OrdinalIgnoreCase);
            var cleared=new Dictionary<int,DateTime>();
            foreach(var report in history){
                var e=report;
                if(e.At==null)continue;
                if(e.Kind=="安全"){
                    current[e.At.Id]=e;
                    cleared[e.At.Id]=e.Time;
                    essCurrent.Remove(e.At.Id);
                    continue;
                }
                if(e.WatchReason!="" && !e.SpecialWatch && !frame.Watches.Any(w=>w.Latest==e)){
                    e=e.Clone();e.WatchReason="";ChannelIntel.RefreshSummary(e);
                }
                current[e.At.Id]=e;
                if(e.EssTheft)essCurrent[e.At.Id]=e;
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
                        else if(e.Time<=prev.Time || (e.Time-prev.Time).TotalSeconds>180 || !prev.At.Gates.Contains(e.At.Id) ||
                            (cleared.ContainsKey(prev.At.Id) && cleared[prev.At.Id]>=prev.Time))stops.Clear();
                        else if(current.ContainsKey(prev.At.Id) && current[prev.At.Id]==prev && prev.Targets.Length==1 && (prev.Quantity==""||prev.Quantity=="1"||prev.Quantity=="+1"))current.Remove(prev.At.Id);
                    }
                    if(stops.Count>0)track.LastMove=e.Time;
                    stops.Add(e);
                    if(stops.Count>4)stops.RemoveAt(0);
                }
            }
            foreach(var w in frame.Watches)frame.Risk.Add(w.Latest.At.Id);
            foreach(var kv in essCurrent){
                var es=kv.Value;
                bool alive=es.EssDurationSeconds>0?(es.EssEndUtc>now):((now-es.Time).TotalSeconds<Math.Max(riskSeconds,360));
                if(alive){
                    frame.EssAlerts[kv.Key]=es;
                    frame.Risk.Add(kv.Key);
                }
            }
            foreach(var e in current.Values){
                double age=(now-e.Time).TotalSeconds;
                if(e.Kind=="安全")continue;
                if(age>=riskSeconds)continue;
                frame.ActiveReports[e.At.Id]=e;
                frame.Risk.Add(e.At.Id);
                if(e.Crowd)frame.Crowds.Add(e.At.Id);
                if(e.HighValue)frame.Valuable.Add(e.At.Id);
                bool watched=frame.Watches.Any(w=>w.Latest.At==e.At);
                bool harmless=e.Targets.Length>0,threat=false;
                foreach(var name in e.Targets){
                    var tags=PilotTag.None;
                    if(pilotTags!=null)pilotTags.TryGetValue(name,out tags);
                    if(tags!=PilotTag.Harmless)harmless=false;
                    if((tags&~PilotTag.Harmless)!=0 || droppers.Contains(name))threat=true;
                }
                if(!e.Crowd && !e.HighValue && !watched && !threat){
                    if(e.IsShuttle)frame.Shuttles.Add(e.At.Id);
                    if(e.IsShuttle || harmless)frame.LowPriority.Add(e.At.Id);
                }
                frame.Strength[e.At.Id]=1-age/riskSeconds;
                if(age<seconds)frame.Bubbles.Add(e);
            }
            frame.Bubbles=frame.Bubbles.OrderByDescending(e=>e.Time).ToList();
            if(motion)frame.Tracks=tracks.Values.Where(t=>t.Stops.Count>1 && frame.Risk.Contains(t.Stops.Last().At.Id)
                && (!cleared.ContainsKey(t.Stops.Last().At.Id) || cleared[t.Stops.Last().At.Id]<t.Stops.Last().Time)
                && (now-t.LastMove).TotalSeconds<seconds).OrderByDescending(t=>t.Stops.Last().Time).Take(12).ToList();
            return frame;
        }
    }
}
