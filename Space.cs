using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace LocalWatch
{
    static class NetConfig
    {
        internal const DecompressionMethods Compression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
        static NetConfig()
        {
            try{ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12|(SecurityProtocolType)12288;}
            catch(NotSupportedException){ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;}
        }
        internal static void Init(){} // The CLR runs the type initializer exactly once.
    }
    class Star
    {
        public int Id;
        public string Name,Zh,Region,Faction,Tint;
        public int FactionId,ConstellationId;
        public string Constellation;
        public double X,Y,Security;
        public double SpaceX,SpaceY,SpaceZ;
        public double TopologyX,TopologyY;
        public bool HasTopology;
        public bool IsTriglavian {get{return FactionId==500026 || Region=="波赫文" || Region=="Pochven";}}
        public bool IsHighSec {get{return Security>=0.45 && !IsTriglavian;}}
        public bool IsLowSec {get{return Security>0.0 && Security<0.45 && !IsTriglavian;}}
        public string DisplayName {get{return ((Security>0 || IsTriglavian) && !String.IsNullOrEmpty(Zh))?Zh:Name;}}
        public string DualName {get{return DisplayName==Name?Name:DisplayName+" ("+Name+")";}}
        public double LightYears(Star other)
        {
            double dx=SpaceX-other.SpaceX,dy=SpaceY-other.SpaceY,dz=SpaceZ-other.SpaceZ;
            return Math.Sqrt(dx*dx+dy*dy+dz*dz)/946073047258.08d;
        }
        public bool Plotted;
        public int[] Gates;
        internal Universe Universe;
        int[] quietArea,covertArea;
        internal int[] ConstellationMembers;
        // Gate topology is fixed for the lifetime of this universe. Never use bridge routes here.
        internal int[] QuietArea()
        {
            return quietArea??(quietArea=GateArea(4).Concat(ConstellationMembers??new int[0]).Distinct().ToArray());
        }
        internal int[] CovertArea(){return covertArea??(covertArea=GateArea(3));}
        int[] GateArea(int radius)
        {
            var ids=new HashSet<int>{Id};
            var queue=new Queue<Star>();queue.Enqueue(this);
            for(int depth=0;depth<radius;depth++){
                for(int remaining=queue.Count;remaining>0;remaining--){
                    var star=queue.Dequeue();
                    if(star.Gates==null)continue;
                    foreach(int id in star.Gates){
                        Star next;
                        if(ids.Add(id) && depth+1<radius && Universe!=null && Universe.Stars.TryGetValue(id,out next))queue.Enqueue(next);
                    }
                }
            }
            return ids.ToArray();
        }
        public string Sec {get{return (Security>0 && Security<0.05?0.1:Security).ToString("0.0",CultureInfo.InvariantCulture);}}
    }
    class Universe
    {
        public readonly Dictionary<int,Star> Stars=new Dictionary<int,Star>(9000);
        public readonly Dictionary<string,Star> Index=new Dictionary<string,Star>(18000,StringComparer.OrdinalIgnoreCase);
        public Universe()
        {
            using(var f=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Universe.tsv")))
            {
                string line;
                while((line=f.ReadLine())!=null)
                {
                    string[] p=line.Split('\t');
                    var star=new Star{Universe=this,Id=int.Parse(p[0]),Name=p[1],Zh=p[2],Region=p[3],Plotted=p[4]!="" && p[5]!="",
                        Security=int.Parse(p[6])/1000.0,Gates=p[7].Split(new[]{','},StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray()};
                    if(star.Plotted){star.X=int.Parse(p[4])/10000.0;star.Y=-int.Parse(p[5])/10000.0;}
                    star.SpaceX=long.Parse(p[8]);star.SpaceY=long.Parse(p[9]);star.SpaceZ=long.Parse(p[10]);
                    star.FactionId=int.Parse(p[11]);star.Faction=p[12];
                    star.ConstellationId=int.Parse(p[13]);star.Constellation=p[14];
                    Stars[star.Id]=star;
                    if(p[2]!="")Index[p[2]]=star;
                    Index[star.Name]=star;
                }
            }
            foreach(var group in Stars.Values.Where(s=>s.ConstellationId>0).GroupBy(s=>s.ConstellationId)){
                var members=group.Select(s=>s.Id).ToArray();
                foreach(var star in group)star.ConstellationMembers=members;
            }
            ColorSystems();
            using(var f=new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Regions.tsv"))){
                string line;
                while((line=f.ReadLine())!=null){
                    var p=line.Split('\t');Star s;
                    if(!Stars.TryGetValue(int.Parse(p[0],CultureInfo.InvariantCulture),out s) || !s.Plotted || s.HasTopology)
                        throw new InvalidDataException("Invalid or duplicate system in Regions.tsv: "+p[0]);
                    s.TopologyX=double.Parse(p[1],CultureInfo.InvariantCulture);
                    s.TopologyY=double.Parse(p[2],CultureInfo.InvariantCulture);
                    s.HasTopology=Math.Abs(s.TopologyX)<=1 && Math.Abs(s.TopologyY)<=1;
                }
            }
        }
        void ColorSystems()
        {
            var empire=new Dictionary<int,string>{
                {500001,"#65B3FF"},{500002,"#DF886A"},{500003,"#D8B367"},{500004,"#5FD49E"},
                {500005,"#98BCAD"},{500006,"#DDEAF9"},{500007,"#DFAD80"},{500008,"#B29478"},
                {500009,"#8FC8CD"},{500010,"#C7AC82"},{500011,"#D58F68"},{500012,"#EB7485"},
                {500013,"#99D3EB"},{500014,"#D6CB6D"},{500015,"#BB9673"},{500016,"#EBD8DA"},
                {500017,"#9EA1DE"},{500018,"#7DADD6"},{500019,"#88BE80"},{500020,"#8ACBAA"},
                {500026,"#EF233C"},{500027,"#649DEC"},{500029,"#B4A2CD"}};
            // Give neighbouring null-sec regions contrasting hues, independent of map projection.
            string[] colors={"#79B0F2","#A799F6","#66C8C4","#C6AAD6","#A1C982","#67C9EF","#D099B6","#83A3C0","#9FD7AA","#CFAC93","#B3C9ED","#94D5D9"};
            var painted=new Dictionary<string,string>();
            foreach(var region in Stars.Values.Where(s=>s.Plotted && s.FactionId==0).GroupBy(s=>s.Region).OrderBy(g=>g.Key,StringComparer.Ordinal)){
                var adjacent=new HashSet<string>();
                foreach(var n in region)foreach(int id in n.Gates){
                    Star other;string used;
                    if(Stars.TryGetValue(id,out other)&&painted.TryGetValue(other.Region,out used))adjacent.Add(used);
                }
                int offset=painted.Count%colors.Length;
                painted[region.Key]=Enumerable.Range(0,colors.Length).Select(i=>colors[(i+offset)%colors.Length]).FirstOrDefault(c=>!adjacent.Contains(c))??colors[offset];
            }
            foreach(var star in Stars.Values){
                string color;
                if(!empire.TryGetValue(star.FactionId,out color)&&!painted.TryGetValue(star.Region,out color))color="#95AABA";
                star.Tint=color;
            }
        }
        public Star Find(string name)
        {
            if(String.IsNullOrEmpty(name))return null;
            char last=name[name.Length-1];
            if(last=='*' || Char.IsWhiteSpace(last) || Char.IsWhiteSpace(name[0]))name=name.Trim().TrimEnd('*').Trim();
            Star s;Index.TryGetValue(name,out s);return s;
        }
        public Dictionary<int,int> Distances(Star start)
        {
            var dist=new Dictionary<int,int>();
            if(start==null)return dist;
            var q=new Queue<int>();q.Enqueue(start.Id);dist[start.Id]=0;
            while(q.Count>0){
                int id=q.Dequeue();
                foreach(int target in Stars[id].Gates)
                    if(!dist.ContainsKey(target) && Stars.ContainsKey(target)){
                        dist[target]=dist[id]+1;q.Enqueue(target);
                    }
            }
            return dist;
        }
    }

    class Battle
    {
        public long Id,Seq,ShipId,AllianceId,VictimId;
        public string Alliance {get;set;}
        public DateTime Time;
        public int SystemId,Attackers;
        public double Value;
        public bool Npc;
        public string Ship {get;set;}
        public string Link {get{return "https://zkillboard.com/kill/"+Id+"/";}}
        public string Amount {get{
            return Value>=1e9?(Value/1e9).ToString("0.00")+" B":Value>=1e6?(Value/1e6).ToString("0.0")+" M":
                Value>=1000?(Value/1000).ToString("0")+" K":Value.ToString("0");
        }}
        internal static long PositiveId(Dictionary<string,object> data,string key)
        {
            object value;
            if(!data.TryGetValue(key,out value) || !(value is int || value is long))return 0;
            return Math.Max(0L,Convert.ToInt64(value));
        }
        // Only the victim in the ESI payload is evidence. A missing character
        // is normal for a structure and must not discard an otherwise displayable KM.
        internal static Battle FromEsi(Dictionary<string,object> esi,long id)
        {
            DateTime time;
            if(id<=0 || (esi.ContainsKey("killmail_id") && PositiveId(esi,"killmail_id")!=id) ||
                !DateTime.TryParseExact(esi["killmail_time"] as string,new[]{"yyyy-MM-dd'T'HH:mm:ss'Z'","yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'"},
                    CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out time))throw new InvalidDataException();
            var victim=(Dictionary<string,object>)esi["victim"];
            int system=checked((int)PositiveId(esi,"solar_system_id"));
            long ship=PositiveId(victim,"ship_type_id");
            if(system==0 || ship==0)throw new InvalidDataException();
            return new Battle{Id=id,Time=time,SystemId=system,ShipId=ship,VictimId=PositiveId(victim,"character_id"),AllianceId=PositiveId(victim,"alliance_id")};
        }
        internal static Battle Parse(string json)
        {
            var raw=Feed.Json(json);
            var esi=(Dictionary<string,object>)raw["esi"];
            var zkb=(Dictionary<string,object>)raw["zkb"];
            var k=FromEsi(esi,PositiveId(raw,"killmail_id"));
            k.Seq=Convert.ToInt64(raw["sequence_id"]);
            k.Value=zkb.ContainsKey("totalValue")?Convert.ToDouble(zkb["totalValue"]):0;
            k.Attackers=zkb.ContainsKey("attackerCount")?Convert.ToInt32(zkb["attackerCount"]):0;
            k.Npc=zkb.ContainsKey("npc") && Convert.ToBoolean(zkb["npc"]);
            Threat.ObserveLoss(k.Id,k.Time,(Dictionary<string,object>)esi["victim"]);
            return k;
        }
    }

    // Feed arrival, not the selected region or map history, drives this alert.
    internal sealed class BigLossFilter
    {
        const int Capacity=4096;
        readonly HashSet<long> seen=new HashSet<long>();
        readonly Queue<long> order=new Queue<long>();
        internal static bool Eligible(Battle hit,DateTime utcNow)
        {
            if(hit==null || hit.Id<=0 || !(hit.Value>=1e10) || Double.IsInfinity(hit.Value))return false;
            // zKB publication can lag combat by several minutes; exclude stale replays.
            var age=utcNow-hit.Time;
            return age<=TimeSpan.FromMinutes(30) && age>=TimeSpan.FromMinutes(-1);
        }
        public bool Accept(Battle hit,DateTime utcNow)
        {
            if(!Eligible(hit,utcNow) || !seen.Add(hit.Id))return false;
            order.Enqueue(hit.Id);
            if(order.Count>Capacity)seen.Remove(order.Dequeue());
            return true;
        }
    }

    // Single sequential reader per user. Persist the next file, including after a clean stop.
    class Feed
    {
        const string Root="https://r2z2.zkillboard.com/ephemeral/";
        static readonly HttpClient client=new HttpClient(new HttpClientHandler{
            AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate}){Timeout=TimeSpan.FromSeconds(14)};
        static Feed(){NetConfig.Init();client.DefaultRequestHeaders.UserAgent.ParseAdd(Brand.Agent);}
        internal static Dictionary<string,object> Json(string json)
        {
            return new JavaScriptSerializer{MaxJsonLength=16777216}.Deserialize<Dictionary<string,object>>(json);
        }
        internal static async Task<Battle> Killmail(long id,string hash,CancellationToken token)
        {
            if(id<=0)throw new InvalidDataException();
            if(String.IsNullOrEmpty(hash)){
                var json=await Threat.ZkbGet("https://zkillboard.com/api/killID/"+id+"/",token).ConfigureAwait(false);
                var rows=new JavaScriptSerializer{MaxJsonLength=16777216}.Deserialize<Dictionary<string,object>[]>(json);
                if(rows==null || rows.Length!=1 || Battle.PositiveId(rows[0],"killmail_id")!=id)throw new InvalidDataException();
                var row=rows[0];
                if(row.ContainsKey("victim"))return Battle.FromEsi(row,id);
                hash=(string)((Dictionary<string,object>)row["zkb"])["hash"];
            }
            if(hash==null || hash.Length!=40 || !hash.All(Uri.IsHexDigit))throw new InvalidDataException();
            using(var req=new HttpRequestMessage(HttpMethod.Get,"https://esi.evetech.net/killmails/"+id+"/"+hash+"/")){
                req.Headers.Add("X-Compatibility-Date","2025-09-30");
                using(var response=await client.SendAsync(req,token).ConfigureAwait(false)){
                    response.EnsureSuccessStatusCode();
                    var data=Json(await response.Content.ReadAsStringAsync().ConfigureAwait(false));
                    if(!data.ContainsKey("killmail_id"))throw new InvalidDataException();
                    return Battle.FromEsi(data,id);
                }
            }
        }
        public static async Task<Dictionary<long,string>> ShipNames(long[] ids,CancellationToken cancel)
        {
            var result=new Dictionary<long,string>();
            using(var req=new HttpRequestMessage(HttpMethod.Post,"https://esi.evetech.net/universe/names"))
            {
                req.Headers.Add("X-Compatibility-Date","2025-09-30");
                req.Content=new StringContent(new JavaScriptSerializer().Serialize(ids),Encoding.UTF8,"application/json");
                using(var res=await client.SendAsync(req,cancel)){
                    if(!res.IsSuccessStatusCode)return result;
                    var rows=new JavaScriptSerializer().Deserialize<Dictionary<string,object>[]>(await res.Content.ReadAsStringAsync());
                    foreach(var row in rows)result[Convert.ToInt64(row["id"])]=(string)row["name"];
                }
            }
            return result;
        }
        public static int Backoff(int misses){return Math.Min(45,6*(1<<Math.Min(3,Math.Max(0,misses-1))));}
        public static async Task Run(Action<Battle> publish,Action<string> status,CancellationToken cancel,string dir=null)
        {
            if(dir==null)dir=Path.GetDirectoryName(Settings.FilePath());
            Directory.CreateDirectory(dir);
            string file=Path.Combine(dir,"r2z2.position");
            using(var handle=new FileStream(Path.Combine(dir,"r2z2.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None))
            {
                long next=0,last=0,pointer=0,blocked=0;
                if(File.Exists(file)){
                    var parts=File.ReadAllText(file).Split(' ');
                    if(parts.Length==4){long.TryParse(parts[0],out next);long.TryParse(parts[1],out last);long.TryParse(parts[2],out pointer);long.TryParse(parts[3],out blocked);}
                }
                Func<long> now=()=>DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                Action save=()=>File.WriteAllText(file,next+" "+last+" "+pointer+" "+blocked);
                if(now()-last>300 && now()-pointer>=300)next=0;
                int missed=0;
                try{
                    while(!cancel.IsCancellationRequested){
                        try{
                            if(blocked>now()){status("等待重试 "+(blocked-now())+" 秒");await Task.Delay(1000,cancel);continue;}
                            if(next==0){
                                if(now()-pointer<300){blocked=pointer+300;continue;}
                                pointer=now();save();
                            }
                            string key=next==0?"sequence":next.ToString();
                            using(var res=await client.GetAsync(Root+key+".json",cancel)){
                                if((int)res.StatusCode==429 || (int)res.StatusCode==403){
                                    var retry=res.Headers.RetryAfter;
                                    double delay=retry==null?300:retry.Delta.HasValue?retry.Delta.Value.TotalSeconds:
                                        retry.Date.HasValue?(retry.Date.Value-DateTimeOffset.UtcNow).TotalSeconds:300;
                                    blocked=now()+(long)Math.Ceiling(Math.Max(120,delay));save();continue;
                                }
                                if(res.StatusCode==HttpStatusCode.NotFound && next>0){
                                    int wait=Backoff(++missed);status("等待新战报 "+wait+" 秒");
                                    if(now()-last>86400 && now()-pointer>300)next=0;
                                    blocked=now()+wait+1;save();await Task.Delay(wait*1000,cancel);continue;
                                }
                                res.EnsureSuccessStatusCode();
                                string raw=await res.Content.ReadAsStringAsync();
                                if(next==0){
                                    next=Convert.ToInt64(Json(raw)["sequence"]);
                                    if(next<1)throw new InvalidDataException();
                                    last=now();save();
                                }
                                else{
                                    Battle hit;
                                    try{hit=Battle.Parse(raw);}
                                    catch(Exception){
                                        if(!raw.TrimStart().StartsWith("{") || !raw.Contains("killmail_id"))throw;
                                        status("战报字段缺失 已跳过");next++;blocked=now()+1;continue;
                                    }
                                    if(hit.Seq!=next)throw new InvalidDataException();
                                    next++;last=now();missed=0;
                                    publish(hit);if(next%12==0)save();
                                    status("已连接");
                                }
                            }
                            await Task.Delay(130,cancel);
                        }
                        catch(Exception){
                            if(cancel.IsCancellationRequested)break;
                            int seconds=Backoff(++missed);status("连接异常 "+seconds+" 秒后重试");
                            blocked=now()+seconds;
                        }
                    }
                } finally {save();}
            }
        }
    }
}
