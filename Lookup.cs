using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace LocalWatch
{
    public class Pilot : System.ComponentModel.INotifyPropertyChanged
    {
        public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
        bool favorite;
        public bool Favorite {
            get{return favorite;}
            internal set{
                if(favorite==value)return;
                favorite=value;
                if(PropertyChanged!=null)PropertyChanged(this,new System.ComponentModel.PropertyChangedEventArgs("Favorite"));
            }
        }
        public string Name {get;set;}
        public long Id {get;set;}
        public string Summary {get;set;}
        public string Number {get {return Id>0?Id.ToString():"未匹配";}}
        public bool Found {get {return Id>0;}}
        public string Link() {return "https://zkillboard.com/character/"+Number+"/";}
    }
    public class EsiReply {public Pilot[] characters {get;set;}}
    public sealed class VerifiedPilot
    {
        public string Name;
        public long Id,VerifiedTicks;
    }
    static class Lookup
    {
        static readonly Regex nameShape=new Regex(@"^[\p{L}\p{M}\p{Nd} ._'\-]{1,37}$",RegexOptions.Compiled);
        static Lookup() {NetConfig.Init();}
        static readonly HttpClient client=new HttpClient(new HttpClientHandler{AutomaticDecompression=NetConfig.Compression}){
            Timeout=TimeSpan.FromSeconds(14),MaxResponseContentBufferSize=2*1024*1024};
        const long Lifetime=3*TimeSpan.TicksPerDay;
        static volatile Memory memory=new Memory(new Settings(),null,()=>DateTime.UtcNow);
        internal static void ConfigureMemory(Settings settings,Action save)
        {
            memory=new Memory(settings,save,()=>DateTime.UtcNow);
        }
        internal static long KnownId(string name){return memory.KnownId(name);}
        static bool Fresh(VerifiedPilot p,long now)
        {
            return p.VerifiedTicks>0 && p.VerifiedTicks<=now && now-p.VerifiedTicks<Lifetime;
        }
        static bool ValidName(string name)
        {
            return !String.IsNullOrEmpty(name) && name==name.Trim() && nameShape.IsMatch(name) && name.Any(Char.IsLetterOrDigit);
        }
        internal static VerifiedPilot[] Normalize(VerifiedPilot[] rows,DateTime utc)
        {
            return (rows??new VerifiedPilot[0]).Where(p=>p!=null && p.Id>0 && Fresh(p,utc.Ticks) && ValidName(p.Name))
                .GroupBy(p=>p.Name,StringComparer.OrdinalIgnoreCase).Where(g=>g.All(p=>p.Id==g.First().Id))
                .Select(g=>g.OrderByDescending(p=>p.VerifiedTicks).First()).OrderByDescending(p=>p.VerifiedTicks).Take(5000).ToArray();
        }
        internal sealed class Memory
        {
            readonly Settings settings;
            readonly Action save;
            readonly Func<DateTime> clock;
            readonly Dictionary<string,VerifiedPilot> cache;
            internal Memory(Settings settings,Action save,Func<DateTime> clock)
            {
                this.settings=settings;this.save=save;this.clock=clock;
                settings.VerifiedPilots=Normalize(settings.VerifiedPilots,clock());
                cache=settings.VerifiedPilots.ToDictionary(p=>p.Name,StringComparer.OrdinalIgnoreCase);
            }
            internal long KnownId(string name)
            {
                VerifiedPilot hit;
                lock(cache)return cache.TryGetValue(name,out hit) && Fresh(hit,clock().Ticks)?hit.Id:0;
            }
            internal async Task<List<Pilot>> Resolve(string[] names,Func<string[],Task<Pilot[]>> fetch,Func<bool> allowed=null)
            {
                var found=new Dictionary<string,VerifiedPilot>(StringComparer.OrdinalIgnoreCase);
                lock(cache){
                    long now=clock().Ticks;
                    foreach(string name in names){
                        VerifiedPilot hit;
                        if(cache.TryGetValue(name,out hit) && Fresh(hit,now))found[name]=hit;
                    }
                }
                var pending=names.Where(n=>!found.ContainsKey(n)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                bool changed=false;
                try{
                    for(int i=0;i<pending.Length;i+=500){
                        var batch=pending.Skip(i).Take(500).ToArray();
                        var requested=new HashSet<string>(batch,StringComparer.OrdinalIgnoreCase);
                        var reply=await fetch(batch);
                        // On the caller's context, before publishing an automatic ID to the shared cache.
                        if(allowed!=null && !allowed())return new List<Pilot>();
                        long verified=clock().Ticks;
                        var accepted=(reply??new Pilot[0]).Where(p=>p!=null && p.Found && requested.Contains(p.Name) && ValidName(p.Name))
                            .GroupBy(p=>p.Name,StringComparer.OrdinalIgnoreCase).Where(g=>g.All(p=>p.Id==g.First().Id)).Select(g=>g.First());
                        lock(cache){
                            foreach(var pilot in accepted){
                                var entry=new VerifiedPilot{Name=pilot.Name,Id=pilot.Id,VerifiedTicks=verified};
                                found[entry.Name]=entry;
                                VerifiedPilot prior;
                                if(cache.TryGetValue(entry.Name,out prior) && Fresh(prior,verified))continue;
                                cache[entry.Name]=entry;changed=true;
                            }
                            if(cache.Count>5000)Trim(verified);
                        }
                    }
                }finally{
                    if(changed){
                        // Publish a new snapshot; Settings.Save may still be serializing the previous array.
                        lock(cache){Trim(clock().Ticks);settings.VerifiedPilots=cache.Values.ToArray();}
                        if(save!=null)save();
                    }
                }
                return names.Select(n=>{VerifiedPilot p;return found.TryGetValue(n,out p)?new Pilot{Name=p.Name,Id=p.Id}:new Pilot{Name=n};}).ToList();
            }
            void Trim(long now)
            {
                foreach(var p in cache.Values.Where(p=>!Fresh(p,now)).ToArray())cache.Remove(p.Name);
                if(cache.Count>5000)foreach(var p in cache.Values.OrderBy(p=>p.VerifiedTicks).Take(cache.Count-5000).ToArray())cache.Remove(p.Name);
            }
        }
        public static string[] Names(string raw)
        {
            if (raw==null || raw.Length>200000) throw new ArgumentException("请粘贴有效的 EVE 成员名单");
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var list=new List<string>();
            foreach(string s in raw.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries))
            {
                string name=s.Trim().Trim('\uFEFF','\u200B').Trim();
                if(name.Length==0) continue;
                if(!nameShape.IsMatch(name))
                    throw new ArgumentException("第 "+(list.Count+1)+" 行格式异常，请只保留角色名，每行一人");
                if(seen.Add(name)) list.Add(name);
            }
            if(list.Count==0) throw new ArgumentException("请先在本地成员列表按 Ctrl+A、Ctrl+C");
            if(list.Count>5000) throw new ArgumentException("单次最多查询 5000 人，请分批粘贴");
            return list.ToArray();
        }
        public static Pilot[] Parse(string json)
        {
            var payload=new JavaScriptSerializer().Deserialize<EsiReply>(json);
            return payload.characters??new Pilot[0];
        }
        public static Task<List<Pilot>> Resolve(string[] names)
        {
            return memory.Resolve(names,Fetch);
        }
        internal static Task<List<Pilot>> Resolve(string[] names,Func<bool> allowed)
        {
            return memory.Resolve(names,Fetch,allowed);
        }
        static async Task<Pilot[]> Fetch(string[] batch)
        {
            string body=new JavaScriptSerializer().Serialize(batch);
            using(var request=new HttpRequestMessage(HttpMethod.Post,"https://esi.evetech.net/universe/ids"))
            {
                request.Headers.Add("User-Agent",Brand.Agent);
                request.Headers.Add("X-Compatibility-Date","2025-09-30");
                request.Content=new StringContent(body,Encoding.UTF8,"application/json");
                using(var response=await client.SendAsync(request))
                {
                    if(!response.IsSuccessStatusCode) throw new InvalidOperationException("ESI 返回 "+(int)response.StatusCode+"，请检查名单或稍后重试");
                    return Parse(await response.Content.ReadAsStringAsync());
                }
            }
        }
    }
}
