using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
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
    static class Lookup
    {
        static readonly Regex nameShape=new Regex(@"^[\p{L}\p{M}\p{Nd} ._'\-]{1,37}$",RegexOptions.Compiled);
        static Lookup() {NetConfig.Init();}
        static readonly HttpClient client=new HttpClient(new HttpClientHandler{AutomaticDecompression=NetConfig.Compression}){
            Timeout=TimeSpan.FromSeconds(14),MaxResponseContentBufferSize=2*1024*1024};
        static readonly ConcurrentDictionary<string,Pilot> cache=new ConcurrentDictionary<string,Pilot>(StringComparer.OrdinalIgnoreCase);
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
        public static async Task<List<Pilot>> Resolve(string[] names)
        {
            var pending=names.Where(n=>!cache.ContainsKey(n)).ToArray();
            for(int i=0;i<pending.Length;i+=500)
            {
                var batch=pending.Skip(i).Take(500).ToArray();
                var requested=new HashSet<string>(batch,StringComparer.OrdinalIgnoreCase);
                string body=new JavaScriptSerializer().Serialize(batch);
                using(var request=new HttpRequestMessage(HttpMethod.Post,"https://esi.evetech.net/universe/ids"))
                {
                    request.Headers.Add("User-Agent",Brand.Agent);
                    request.Headers.Add("X-Compatibility-Date","2025-09-30");
                    request.Content=new StringContent(body,Encoding.UTF8,"application/json");
                    using(var response=await client.SendAsync(request))
                    {
                        if(!response.IsSuccessStatusCode) throw new InvalidOperationException("ESI 返回 "+(int)response.StatusCode+"，请检查名单或稍后重试");
                        foreach(var pilot in Parse(await response.Content.ReadAsStringAsync()))
                            if(pilot.Found && !String.IsNullOrWhiteSpace(pilot.Name) &&
                               requested.Contains(pilot.Name)) cache[pilot.Name]=pilot;
                    }
                }
            }
            return names.Select(n=>{Pilot pilot;return cache.TryGetValue(n,out pilot)?pilot:new Pilot{Name=n};}).ToList();
        }
    }
}
