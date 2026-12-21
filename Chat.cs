using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ReportKey=System.Tuple<string,System.DateTime,string,string>;

namespace LocalWatch
{
    // One session keeps the same short names even when a filter temporarily hides a channel.
    sealed class ChannelBadges
    {
        readonly Dictionary<string,KeyValuePair<string,int>> tags=new Dictionary<string,KeyValuePair<string,int>>(StringComparer.OrdinalIgnoreCase);
        readonly HashSet<string> used=new HashSet<string>(StringComparer.OrdinalIgnoreCase){"本地","频道"};
        static readonly string[] dark={"#67D8FF","#F6B665","#C9A0FF","#61DDB5","#FF90B8","#A6B8FF"};
        static readonly string[] light={"#03628C","#93420B","#6D28D9","#047857","#A31655","#354B99"};
        public static string Tint(int index){return (Themes.Current.Light?light:dark)[index%dark.Length];}
        public void Stamp(Signal row)
        {
            string key=(row.Channel??"").Trim();
            if(row.Local || key.Length==0){row.SourceTag=row.Local?"本地":"频道";row.SourceColor=0;return;}
            KeyValuePair<string,int> badge;
            if(!tags.TryGetValue(key,out badge)){
                string stem=Regex.Replace(key,@"^(?:wc|intel|情报)[ ._-]+","",RegexOptions.IgnoreCase);
                if(stem.Length==0)stem=key;
                if(stem.Equals("Vale+Tr+Ge",StringComparison.OrdinalIgnoreCase))stem="静特对";
                var text=new StringInfo(stem);
                int length=stem.Any(c=>c>127)?3:5;
                string tag=text.SubstringByTextElements(0,Math.Min(length,text.LengthInTextElements)).TrimEnd(' ','.','+','-','_');
                if(tag.Length==0)tag="频道";
                var prefix=new StringInfo(tag);
                for(int n=2;!used.Add(tag);n++){
                    string suffix=n.ToString(CultureInfo.InvariantCulture);
                    tag=prefix.SubstringByTextElements(0,Math.Min(Math.Max(0,length-suffix.Length),prefix.LengthInTextElements))+suffix;
                }
                badge=new KeyValuePair<string,int>(tag,tags.Count+1);
                tags.Add(key,badge);
            }
            row.SourceTag=badge.Key;row.SourceColor=badge.Value;
        }
    }
    class Signal
    {
        public Star At;
        public DateTime Time;
        public string Pilot,Text;
        public string SourceTag {get;internal set;}
        internal int SourceColor;
        public string SourceTint {get{return ChannelBadges.Tint(SourceColor);}}
        public string RegionLabel {get{return At==null?"":At.Region;}}
        public string RegionInk {get{return Tactical.RegionBadgeTint(RegionLabel);}}
        public bool IsExpired {get;internal set;}
        public string RowHint {get{return (IsExpired?"已失效 · ":"")+(Colored?"频道日志 + 彩色增强":Local?"本地日志":"频道日志")+(At==null?"":"  ·  "+RegionLabel)+"\n"+Describe(false);}}
        public string Channel="",Tags="",Summary="",Hull="",Quantity="",WatchReason="";
        static readonly Regex bridgeTerm=new Regex(@"(?<![a-z0-9_])(?:ansi|ansiblex)(?![a-z0-9_])|跳桥",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        static readonly Regex lightTackle=new Regex(@"(?<![a-z0-9_])(?:inter)?dictors?(?![a-z0-9_])|轻拦|轻型拦截舰",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        static readonly Regex deniedTackle=new Regex(@"(?:\b(?:no|not|without|heavy)\s+(?:(?:a|any)\s+)?(?:sabres?|flycatchers?|eris|heretics?|(?:inter)?dictors?)\b|(?:没有|未见|不是|无)\s*(?:轻拦|轻型拦截舰|剑齿虎|飞燕|异端|厄里斯))",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        internal string BridgeHint(HashSet<int> endpoints)
        {
            if(Kind!="危险" || At==null)return "";
            string body=Text??"";
            if(endpoints.Contains(At.Id) && HullMemoryAt==DateTime.MinValue &&
                (Ships.HasInterdictor(Hull) || lightTackle.IsMatch(body)) && !deniedTackle.IsMatch(body))return "跳桥可能被堵";
            return bridgeTerm.IsMatch(body)?"跳桥":"";
        }
        internal HullObservation Observation;
        internal DateTime HullMemoryAt;
        public string[] Targets=new string[0];
        public string[] PlainWords=new string[0];
        // Original, position-based screen evidence. Targets is a display list,
        // not a source of links when a log is reanalysed.
        internal string ColorMask,WhiteMask,AmberMask;
        internal string[] AmberPilots;
        internal string DuPilot;
        internal bool PartialDeparture {get{return DuPilot!=null && Kind=="去向不明";}}
        public bool Local,Inferred,HighValue,Colored,SpecialWatch,EssTheft,Likely;
        // The hull parser sees only known ships. Recheck coverage whenever the
        // visible roster changes. ShuttlePilots is replaced, never mutated.
        internal string[] ShuttlePilots;
        internal bool ShuttleRow(string name){return ShuttlePilots!=null && ShuttlePilots.Contains(name,StringComparer.OrdinalIgnoreCase);}
        bool shuttle;
        public bool IsShuttle {
            get {
                if(!shuttle)return false;
                if(Observation!=null && Observation.Names.Length>Targets.Length && !Observation.Names.All(ShuttleRow))return false;
                int count;
                if(Int32.TryParse(Quantity.Trim('+'),out count) && count>Math.Max(1,Targets.Length) &&
                    (Observation==null || count>Observation.Names.Length))return false;
                return Targets.Length<2 || Targets.All(ShuttleRow);
            }
            set {shuttle=value;}
        }
        public bool Wormhole,KillReport,OwnLoss;
        public bool IsKillMessage {get{return KillReport;}}
        public long ReportKillId;
        public string Victim="";
        internal string ScanId;
        internal DScan Scan;
        public string SpecialTag="",EssBank="";
        public int EssDurationSeconds;
        public DateTime EssEndUtc;
        // The original report is evidence; an inherited Quantity must never renew it.
        internal bool ReportedGroup,EssRaid;
        public string EssTitle {get{return (EssDurationSeconds>0?"ESS 正在被":"ESS 可能将被")+(EssRaid?"抢夺":"窃取");}}
        public int Jumps=-1;
        public DateTime SafeAt;
        internal bool AffectsQuietPeriod {get{return At!=null && (Kind=="危险" || Kind=="安全" || KillReport || Wormhole);}}
        public string KillKey;
        public string BubbleKey {get{return KillKey??String.Join("\u001f",Kind,Channel,Pilot,At==null?"":At.Id.ToString(),Time.Ticks.ToString(),Text);}}
        public bool Crowd {get{int n;return int.TryParse(Quantity.Trim('+'),out n)&&n>=10;}}
        internal string HullFollowupPilot;
        internal int Outbound=-1;
        internal bool ShowOutbound;
        internal static string DistanceLabel(int inbound,int outbound,bool show)
        {
            if(inbound<0 && (!show || outbound<0))return "";
            return "距我"+(inbound<0?"不可达":inbound+"跳")+(show?" / 我到"+(outbound<0?"不可达":outbound+"跳"):"");
        }
        public string JumpBadge {get{return DistanceLabel(Jumps,Outbound,ShowOutbound);}}
        public string Explanation {get{return Describe(true);}}
        string Describe(bool distance){return Channel+"  "+DisplayTime.Both(Time)+(distance?"  "+JumpBadge:"")+"\n"+(Summary==""?Kind:Summary)+(Inferred?"  星系根据上下文推断":"")+"\n"+Detail+
            (HullMemoryAt==DateTime.MinValue?"":"\n舰型记忆 · 同频道原报 "+DisplayTime.Both(HullMemoryAt))+
            (Scan==null?"":"\nDScan  "+Scan.Summary+"\n"+Scan.Detail+"\n扫描艘数不等于敌对人数");}
        public string Brief {get{return (IsExpired?"已失效 · ":"")+(Colored?"[增] ":"")+(Scan==null?"":"DScan "+Scan.Summary+" · ")+(Summary==""?Detail:Summary);}}
        public string Kind {get;set;}
        public bool PendingClear {get{return Kind=="去向不明" || Kind=="离开本地";}}
        public string ShortTime {get{return DisplayTime.Convert(Time).ToString("HH:mm");}}
        public string Clock {get{var t=DisplayTime.Convert(Time);return t.ToString(t.Date==DisplayTime.Convert(DateTime.UtcNow).Date?"HH:mm:ss":"MM/dd HH:mm");}}
        public string Place {get{return At==null?"—":At.DisplayName+(Inferred?"*":"");}}
        public string Detail {get{return Pilot+"  "+Text;}}
        public string Tint {get{
            bool l=Themes.Current.Light;
            if(IsExpired)return l?"#475569":"#94A3B8";
            if(Kind=="战报" && KillReport)return OwnLoss?(l?"#B45309":"#FFB962"):(l?"#1D4ED8":"#8BC7FF");
            if(Kind=="虫洞")return l?"#0E7490":"#57E1D9";
            return EssTheft?(l?"#B45309":"#F59E0B"):SpecialWatch && Kind=="危险"?(l?"#A21CAF":"#FF6BF5"):Kind=="危险" && Crowd?(l?"#9F1239":"#FF697F"):Kind=="危险" && HighValue?(l?"#92400E":"#FFDA67"):WatchReason!="" && Kind=="危险"?(l?"#A21CAF":"#F098E8"):Kind=="危险" && IsShuttle?(l?"#475569":"#94A3B8"):PendingClear?(l?"#A16207":"#EAB308"):Kind=="移动"?(l?"#047857":"#6BE8C5"):Kind=="危险"?(l?"#C2410C":"#FF9178"):Kind=="安全"?(l?"#047857":"#6AE6C5"):(l?"#334155":"#ABBED7");}}
        public Signal Clone()
        {
            var copy=(Signal)MemberwiseClone();
            copy.Targets=(string[])Targets.Clone();
            copy.PlainWords=(string[])PlainWords.Clone();
            if(AmberPilots!=null)copy.AmberPilots=(string[])AmberPilots.Clone();
            return copy;
        }
    }

    // Chat logs contain channel transitions and messages, not a membership roster.
    class LogBook
    {
        internal const int DisplaySeconds=3600;
        const int DisplayLimit=4096;
        static readonly Regex listenerHeader=new Regex(@"^\s*(Listener|收听者|监听者)\s*[:：]\s*(.+)$",RegexOptions.IgnoreCase|RegexOptions.Compiled);
        static readonly Regex filePattern=new Regex(@"^(?<channel>.+)_(?<day>\d{8})_(?<time>\d{6})(?:_(?<id>\d+))?\.txt$",RegexOptions.IgnoreCase|RegexOptions.Compiled);
        static readonly Regex message=new Regex(@"^\s*\[\s*(?<date>\d{4}\.\d\d\.\d\d \d\d:\d\d:\d\d)\s*\]\s*(?<who>[^>]+?)\s*>\s*(?<text>.*)$",RegexOptions.Compiled);
        static readonly Regex moved=new Regex(@"^(?:Channel changed to Local|频道更换为本地|频道已更改为本地|频道更改为本地)\s*[:：]\s*(.+)$",RegexOptions.IgnoreCase|RegexOptions.Compiled);
        string[] keywords=new string[0];
        string cachedWords="",cachedPath,cachedChannels;
        DateTime directoryTime,scanAfter;
        readonly Universe map;
        readonly Dictionary<string,Session> sessions=new Dictionary<string,Session>(StringComparer.OrdinalIgnoreCase);
        public List<Signal> Events=new List<Signal>();
        public List<Signal> Intel=new List<Signal>();
        internal List<Signal> ReportHistory=new List<Signal>();
        internal readonly List<Signal> Retracted=new List<Signal>();
        internal List<Signal> ClearOverflow=new List<Signal>();
        internal List<Signal> ScanRows=new List<Signal>();
        public List<Signal> Positions=new List<Signal>();
        public string Status="";
        internal int MatchedChannels {get;private set;}
        public static string DefaultPath {get{return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"EVE","logs","Chatlogs");}}
        class Session
        {
            public long Offset;
            public string Actor="";
            public Encoding Encoding;
            public Signal Position;
            public List<Signal> Entries=new List<Signal>();
            public List<Signal> RecentHulls=new List<Signal>();
            public List<Signal> RecentIntel=new List<Signal>();
            public List<Signal> Archive=new List<Signal>();
            public void Trim(int count)
            {
                var now=DateTime.UtcNow;
                // Display only: never extend the parser, scan, alert or quiet-period inputs.
                var since=now.AddSeconds(-DisplaySeconds);
                Archive.AddRange(Entries.Take(count).Where(e=>e.Time>since && e.Time<=now));
                if(Archive.Count>DisplayLimit)Archive.RemoveRange(0,Archive.Count-DisplayLimit);
                RecentHulls.AddRange(Entries.Take(count).Where(e=>e.Observation!=null && e.Observation.Hull!="" && HullMemory.Live(e.Time,now)));
                var cutoff=now.AddSeconds(-IntelFrame.ClearHistorySeconds);
                RecentIntel.AddRange(Entries.Take(count).Where(e=>e.AffectsQuietPeriod && e.Time>cutoff));
                Entries.RemoveRange(0,count);
            }
        }
        public LogBook(Universe u){map=u;}
        internal Signal Parse(string line,string actor,Star current,bool local,bool skipTextPilots=false,HashSet<string> knownPilots=null)
        {
            var m=message.Match(line.TrimStart('\uFEFF',' ','\t'));
            DateTime time;
            if(!m.Success || !DateTime.TryParseExact(m.Groups["date"].Value,"yyyy.MM.dd HH:mm:ss",CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out time))return null;
            var who=m.Groups["who"].Value.Trim();
            string body=m.Groups["text"].Value.Trim();
            if(body.Length>700)body=body.Substring(0,700);
            var move=moved.Match(body);
            if(local && move.Success && (who=="EVE System" || who=="EVE系统" || who=="EVE 系统")){
                string place=move.Groups[1].Value.Trim().TrimEnd('*').Trim();
                return new Signal{Kind="移动",Local=true,Time=time,Pilot=actor,At=map.Find(place),Text="进入 "+place};
            }
            if(body.Length==0)return null;
            var entry=new Signal{Time=time,Pilot=who,Text=body,Local=local};
            ChannelIntel.Analyze(map,entry,local,current,keywords,null,null,skipTextPilots,null,knownPilots);
            return entry;
        }
        static Encoding Detect(FileStream stream)
        {
            var head=new byte[8];stream.Read(head,0,head.Length);stream.Position=0;
            if(head[0]==254 && head[1]==255)return Encoding.BigEndianUnicode;
            if((head[0]==255 && head[1]==254) || head[1]==0)return Encoding.Unicode;
            return Encoding.UTF8;
        }
        void Read(FileInfo f,bool local,string channel,HashSet<string> knownPilots)
        {
            Session s;
            using(var stream=new FileStream(f.FullName,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
            {
                if(!sessions.TryGetValue(f.FullName,out s) || stream.Length<s.Offset){
                    if(stream.Length<20)return;
                    s=new Session{Encoding=Detect(stream)};
                    using(var header=new StreamReader(stream,s.Encoding,true,1024,true)){
                        for(int i=0;i<16;i++){
                            string line=header.ReadLine();
                            if(line==null)break;
                            var match=listenerHeader.Match(line);
                            if(match.Success){s.Actor=match.Groups[2].Value.Trim();break;}
                        }
                    }
                    if(s.Actor=="")s.Actor="本地";
                    sessions[f.FullName]=s;
                }
                if(s.Offset==stream.Length)return;
                if(stream.Length-s.Offset>2097152){s.Offset=(stream.Length-2097152)&~1L;}
                stream.Position=s.Offset;
                int size=(int)Math.Min(2097152,stream.Length-s.Offset);
                if(s.Encoding!=Encoding.UTF8)size&=~1;
                byte[] buf=new byte[size];int count=stream.Read(buf,0,size);
                // Keep partial records as bytes until the newline arrives, including split UTF-8.
                int step=s.Encoding==Encoding.UTF8?1:2;
                int complete=count-count%step;
                while(complete>0 && buf[complete-step+(s.Encoding==Encoding.BigEndianUnicode?1:0)]!=10)complete-=step;
                if(complete==0)return;
                s.Offset+=complete;
                foreach(var line in s.Encoding.GetString(buf,0,complete).Split('\n')){
                    var entry=Parse(line,s.Actor,s.Position==null?null:s.Position.At,local,false,knownPilots);
                    if(entry==null)continue;
                    entry.Channel=channel;
                    Evidence saved;
                    if(!local && evidence.TryGetValue(Key(entry),out saved))entry=Reparse(saved.Row,knownPilots);
                    if(!local && ChannelIntel.Accepts(entry,keywords)){
                        ChannelIntel.Context(entry,s.Entries,map);
                        ChannelIntel.ReconcileLocal(entry,s.Entries);
                    }
                    if(knownPilots!=null && entry.Targets.Length>0)foreach(var tgt in entry.Targets)knownPilots.Add(tgt);
                    if(entry.Kind=="移动")s.Position=entry;
                    s.Entries.Add(entry);if(s.Entries.Count>800)s.Trim(400);
                }
                if(s.Entries.Count>400)s.Trim(s.Entries.Count-400);
            }
        }
        static bool SameSize(string path,long offset)
        {
            try{return new FileInfo(path).Length==offset;}catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
        }
        internal Signal[] ScreenMatches=new Signal[0];
        internal int MatchedRows {get{return ScreenMatches.Length;}}
        // A capture is a vote on a log message, never on each client's copy.
        // Store only the raw colour interpretation; context is session-specific.
        sealed class Evidence
        {
            internal Signal Row;
            internal long LastSample,PendingSample;
            internal string[] Pending;
        }
        readonly Dictionary<ReportKey,Evidence> evidence=new Dictionary<ReportKey,Evidence>();
        long newestSample,previousSample;
        static ReportKey Key(Signal e){return Tuple.Create(e.Channel.ToUpperInvariant(),e.Time,e.Pilot,e.Text);}
        static bool TurnedWhite(Signal before,Signal after,string name)
        {
            if(before.ColorMask==null || before.AmberMask==null || after.WhiteMask==null)return false;
            bool found=false;
            for(int i=ChannelIntel.TokenIndex(before.Text,name,0);i>=0;i=ChannelIntel.TokenIndex(before.Text,name,i+name.Length)){
                if(before.ColorMask.Substring(i,name.Length).Trim('|').Length!=0 ||
                    String.CompareOrdinal(before.AmberMask,i,before.Text,i,name.Length)!=0)continue;
                // A different occurrence turning white cannot revoke a still-linked name.
                if(String.CompareOrdinal(after.WhiteMask,i,before.Text,i,name.Length)!=0)return false;
                found=true;
            }
            return found;
        }
        bool Observe(Signal match,ScreenFrame frame)
        {
            long sample=frame.SampleId;
            var key=Key(match);
            Evidence saved;
            if(!evidence.TryGetValue(key,out saved)){
                evidence.Add(key,new Evidence{Row=match,LastSample=sample});return true;
            }
            if(sample<=saved.LastSample)return false;
            saved.LastSample=sample;
            var prior=saved.Row;
            var lost=prior.AmberPilots.Except(match.AmberPilots,StringComparer.OrdinalIgnoreCase).ToArray();
            if(lost.Length>0){
                // A missing classification or a channel link isn't a white vote.
                if(!lost.All(name=>TurnedWhite(prior,match,name))){saved.Pending=null;return false;}
                if(saved.Pending==null || saved.PendingSample!=previousSample || lost.Except(saved.Pending,StringComparer.OrdinalIgnoreCase).Any()){
                    saved.Pending=lost;saved.PendingSample=sample;frame.NeedsReview=true;return false;
                }
            }
            saved.Pending=null;
            if(prior.ColorMask==match.ColorMask && prior.WhiteMask==match.WhiteMask && prior.AmberPilots.SequenceEqual(match.AmberPilots))return false;
            saved.Row=match;return true;
        }
        Signal Reparse(Signal source,HashSet<string> known)
        {
            var next=new Signal{Time=source.Time,Channel=source.Channel,Pilot=source.Pilot,Text=source.Text,
                Colored=source.Colored,ColorMask=source.ColorMask,WhiteMask=source.WhiteMask,AmberMask=source.AmberMask,
                AmberPilots=source.AmberPilots,PlainWords=source.PlainWords};
            ChannelIntel.Analyze(map,next,false,null,keywords,null,null,false,null,known);
            return next;
        }
        void Replay(Session session,HashSet<string> known)
        {
            var history=new List<Signal>(session.Entries.Count);
            foreach(var old in session.Entries){
                Evidence saved;
                var next=Reparse(evidence.TryGetValue(Key(old),out saved)?saved.Row:old,known);
                if(ChannelIntel.Accepts(next,keywords)){
                    ChannelIntel.Context(next,history,map);
                    ChannelIntel.ReconcileLocal(next,history);
                }
                if(next.Observation!=null)known.UnionWith(next.Observation.Names);
                history.Add(next);
            }
            // Reconciliation can also rewrite an earlier row; diff only after the full pass.
            for(int i=0;i<history.Count;i++){
                var old=session.Entries[i];
                var next=history[i];
                var removed=old.Targets.Except(next.Targets,StringComparer.OrdinalIgnoreCase).ToArray();
                // Anonymous danger and inferred clears also have a BubbleKey to withdraw.
                if(removed.Length==0 && !((old.Kind=="危险" || old.Kind=="安全" || old.PartialDeparture) &&
                    (old.Kind!=next.Kind || old.At!=next.At)))continue;
                var copy=old.Clone();copy.Targets=removed;Retracted.Add(copy);
            }
            session.Entries=history;
        }
        ScreenFrame lastFrame;
        bool lastColorMode;
        public void Update(string path,string extra,string words="",ScreenFrame frame=null,string[] marked=null,bool colorMode=false)
        {
            Retracted.Clear();
            bool effectiveColor=colorMode || frame!=null;
            bool changed=lastFrame!=frame || lastColorMode!=effectiveColor;
            // A paused, cleared or toggled enhancement mode must reprocess logs cleanly.
            if(lastColorMode!=effectiveColor || !String.Equals(cachedPath,path,StringComparison.OrdinalIgnoreCase)){
                sessions.Clear();evidence.Clear();newestSample=previousSample=0;
            }
            lastFrame=frame;lastColorMode=effectiveColor;
            if(cachedWords!=words || !String.Equals(cachedPath,path,StringComparison.OrdinalIgnoreCase) || cachedChannels!=extra){
                changed=true;sessions.Clear();keywords=ChannelIntel.Terms(words);cachedWords=words;cachedPath=path;cachedChannels=extra;
            }
            var keys=ChannelIntel.Terms(extra);
            var dir=new DirectoryInfo(path);
            if(!dir.Exists){MatchedChannels=0;scanAfter=DateTime.MinValue;ScreenMatches=new Signal[0];Status="未找到日志目录";Positions=new List<Signal>();Events=new List<Signal>();Intel=new List<Signal>();ReportHistory=new List<Signal>();ClearOverflow=new List<Signal>();ScanRows=new List<Signal>();sessions.Clear();return;}
            // Check byte lengths between directory scans. New channels or a rotated log force rediscovery.
            if(!changed && DateTime.UtcNow<scanAfter && directoryTime==dir.LastWriteTimeUtc &&
                sessions.All(p=>SameSize(p.Key,p.Value.Offset)))return;
            directoryTime=dir.LastWriteTimeUtc;scanAfter=DateTime.UtcNow.AddSeconds(4);
            var files=dir.EnumerateFiles("*.txt").Select(f=>new{File=f,Match=filePattern.Match(f.Name)})
                .Where(x=>x.Match.Success).Select(x=>new{File=x.File,Channel=x.Match.Groups["channel"].Value})
                .Select(x=>new{File=x.File,Channel=x.Channel,Local=x.Channel=="本地" || x.Channel.Equals("Local",StringComparison.OrdinalIgnoreCase)})
                .Where(x=>x.Local || ChannelIntel.MatchAny(x.Channel,keys))
                .GroupBy(x=>x.Channel,StringComparer.OrdinalIgnoreCase)
                .SelectMany(g=>g.OrderByDescending(x=>x.File.LastWriteTimeUtc).Take(14).Select((x,i)=>new{Item=x,Rank=i}))
                .OrderBy(x=>x.Rank).ThenByDescending(x=>x.Item.File.LastWriteTimeUtc).Take(40).Select(x=>x.Item).ToList();
            var knownPilots=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if(marked!=null)foreach(var m in marked)if(!String.IsNullOrWhiteSpace(m))knownPilots.Add(m);
            foreach(var sess in sessions.Values)foreach(var entry in sess.Entries){
                if(!String.IsNullOrWhiteSpace(entry.Pilot))knownPilots.Add(entry.Pilot);
                foreach(var tgt in entry.Targets)if(!String.IsNullOrWhiteSpace(tgt))knownPilots.Add(tgt);
            }
            var current=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int errors=0;
            foreach(var pair in files){
                try{Read(pair.File,pair.Local,pair.Channel,knownPilots);current.Add(pair.File.FullName);}
                catch(IOException){errors++;}catch(UnauthorizedAccessException){errors++;}
            }
            foreach(string key in sessions.Keys.Where(k=>!current.Contains(k)).ToList())sessions.Remove(key);
            ScreenMatches=new Signal[0];
            var now=DateTime.UtcNow;
            foreach(var expired in evidence.Keys.Where(k=>k.Item2<=now.AddSeconds(-IntelFrame.ClearHistorySeconds)).ToList())evidence.Remove(expired);
            if(frame!=null && keys.Length>0 && frame.SampleId>=newestSample){
                if(frame.SampleId>newestSample){previousSample=newestSample;newestSample=frame.SampleId;}
                var recent=sessions.Values.SelectMany(s=>s.Entries).Where(e=>!e.Local && e.Time>=frame.At.AddSeconds(-150) &&
                    e.Time<=frame.At.AddSeconds(5) && ChannelIntel.MatchAny(e.Channel,keys)).GroupBy(Key).Select(g=>g.First()).OrderByDescending(e=>e.Time).Take(120).ToArray();
                var replacements=frame.Match(map,recent,keywords,knownPilots.ToArray());
                // The preview describes this capture, including white rows filtered out of Intel.
                ScreenMatches=replacements.Values.OrderByDescending(m=>m.Time).ToArray();
                var updates=new HashSet<ReportKey>(ScreenMatches.Where(m=>Observe(m,frame)).Select(Key));
                if(updates.Count>0){
                    // Do not feed the provisional display roster (including names
                    // backfilled by context) back into the text splitter on replay.
                    knownPilots.Clear();
                    if(marked!=null)foreach(var name in marked)if(!String.IsNullOrWhiteSpace(name))knownPilots.Add(name);
                    foreach(var item in sessions.Values.SelectMany(s=>s.Entries)){
                        if(!String.IsNullOrWhiteSpace(item.Pilot))knownPilots.Add(item.Pilot);
                        Evidence saved;
                        if(!item.Local && evidence.TryGetValue(Key(item),out saved))knownPilots.UnionWith(saved.Row.Targets);
                        else if(item.Observation!=null)knownPilots.UnionWith(item.Observation.Names);
                    }
                    foreach(var session in sessions.Values){
                        if(session.Entries.Any(e=>!e.Local && updates.Contains(Key(e))))Replay(session,knownPilots);
                        // A duplicate can already be beyond another client's 400-row boundary.
                        session.RecentHulls.RemoveAll(e=>!e.Local && updates.Contains(Key(e)));
                        session.RecentIntel.RemoveAll(e=>!e.Local && updates.Contains(Key(e)));
                        session.Archive.RemoveAll(e=>!e.Local && updates.Contains(Key(e)));
                    }
                    var unique=Retracted.GroupBy(r=>new{Message=Key(r),r.At,r.Kind}).Select(g=>{
                        var copy=g.First();copy.Targets=g.SelectMany(r=>r.Targets).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();return copy;
                    }).ToArray();
                    Retracted.Clear();Retracted.AddRange(unique);
                }
            }
            Positions=sessions.Values.Where(s=>s.Position!=null).Select(s=>s.Position).OrderByDescending(e=>e.Time)
                .GroupBy(e=>e.Pilot).Select(g=>g.First()).Take(12).ToList();
            foreach(var session in sessions.Values)session.RecentHulls.RemoveAll(e=>!HullMemory.Live(e.Time,now));
            var events=sessions.Values.SelectMany(s=>s.Entries).OrderByDescending(e=>e.Time)
                .GroupBy(e=>e.Channel+"|"+e.Time.Ticks+"|"+e.Pilot+"|"+e.Text+"|"+e.Place).Select(g=>g.FirstOrDefault(e=>e.Colored)??g.First()).ToList();
            var memory=new HullMemory(now);
            using(var older=sessions.Values.SelectMany(s=>s.RecentHulls).OrderBy(e=>e.Time).GetEnumerator()){
                bool more=older.MoveNext();
                for(int i=events.Count-1;i>=0;i--){
                    var e=events[i];
                    while(more && older.Current.Time<=e.Time){memory.Remember(older.Current);more=older.MoveNext();}
                    memory.Remember(e);
                    events[i]=memory.Fill(e,true);
                }
            }
            ScanRows=events.Where(e=>!e.Local && (e.Kind=="危险" || e.Kind=="安全" || e.ScanId!=null) && ChannelIntel.MatchAny(e.Channel,keys)).Take(800).ToList();
            Func<Signal,bool> isReport=e=>(keys.Length==0?e.Local:ChannelIntel.MatchAny(e.Channel,keys)) &&
                (e.Kind=="危险"||e.Kind=="安全"||e.PartialDeparture||e.KillReport||e.Wormhole);
            var matching=events.Where(isReport).ToList();
            Intel=matching.Take(400).ToList();
            var since=now.AddSeconds(-DisplaySeconds);
            foreach(var session in sessions.Values)session.Archive.RemoveAll(e=>e.Time<=since);
            // Prefer the current, corrected row over an archived copy from another client.
            var display=events.Concat(sessions.Values.SelectMany(s=>s.Archive)).GroupBy(e=>new{Identity=Key(e),e.At})
                .Select(g=>g.First()).OrderByDescending(e=>e.Time).ToList();
            Events=display.Take(DisplayLimit).ToList();
            ReportHistory=display.Where(isReport).Take(DisplayLimit).ToList();
            // Avoid losing evidence at either 400-row cap without changing visible reports.
            var cutoff=now.AddSeconds(-IntelFrame.ClearHistorySeconds);
            foreach(var session in sessions.Values)session.RecentIntel.RemoveAll(e=>e.Time<=cutoff);
            ClearOverflow=sessions.Values.SelectMany(s=>s.RecentIntel).Where(e=>keys.Length==0?e.Local:ChannelIntel.MatchAny(e.Channel,keys))
                .Concat(matching.Skip(400).Where(e=>e.AffectsQuietPeriod && e.Time>cutoff))
                .GroupBy(e=>new{e.Time,e.Kind,e.At.Id}).Select(g=>g.First()).ToList();
            int matched=files.Where(f=>ChannelIntel.MatchAny(f.Channel,keys)).Select(f=>f.Channel).Distinct(StringComparer.OrdinalIgnoreCase).Count();
            MatchedChannels=keys.Length==0?0:matched;
            Status=keys.Length>0?(matched==0?"未匹配情报频道":matched+" 个频道 "+Intel.Count+" 条报告"):sessions.Count==0?"等待本地频道日志":Positions.Count+" 个角色 本地频道";
            if(errors>0)Status+=" "+errors+" 份读取失败";
        }
    }
}
