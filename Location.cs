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
    public class Place
    {
        static readonly Regex spaces=new Regex(@"\s+",RegexOptions.Compiled);
        static readonly Regex placeShape=new Regex(@"^[A-Za-z0-9][A-Za-z0-9' -]{0,39}$",RegexOptions.Compiled);
        public string Manual="";
        public Zone Box;
        public Place Copy(){return (Place)MemberwiseClone();}
        public static string Clean(string text)
        {
            string name=spaces.Replace((text??"").Trim()," ");
            return placeShape.IsMatch(name)?name:"";
        }
    }

    // Public universe-name lookups only. No SSO, credentials or private scopes.
    partial class EsiLocation
    {
        const string Esi="https://esi.evetech.net/";
        static readonly HttpClient http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,AutomaticDecompression=NetConfig.Compression}){Timeout=TimeSpan.FromSeconds(10)};
        static readonly ConcurrentDictionary<long,string> systems=new ConcurrentDictionary<long,string>();
        static EsiLocation(){NetConfig.Init();}
        static async Task<string> Request(string url,HttpContent body=null)
        {
            using(var req=new HttpRequestMessage(body==null?HttpMethod.Get:HttpMethod.Post,url)){
                req.Headers.UserAgent.ParseAdd(Brand.Agent);
                req.Headers.Add("X-Compatibility-Date","2025-09-30");
                req.Content=body;
                using(var response=await http.SendAsync(req)){
                    if(!response.IsSuccessStatusCode)throw new InvalidOperationException("EVE 服务返回 "+(int)response.StatusCode);
                    return await response.Content.ReadAsStringAsync();
                }
            }
        }
        internal static string ParseName(string response,long id)
        {
            var rows=new JavaScriptSerializer().Deserialize<Dictionary<string,object>[]>(response);
            var row=rows.FirstOrDefault(r=>Convert.ToInt64(r["id"])==id && (string)r["category"]=="solar_system");
            string value=row==null?"":Place.Clean((string)row["name"]);
            if(value=="")throw new InvalidOperationException("星系名称解析失败");
            return value;
        }
        internal static async Task<string> SystemName(long id)
        {
            string name;
            if(!systems.TryGetValue(id,out name)){
                var body=new StringContent("["+id+"]",Encoding.UTF8,"application/json");
                name=ParseName(await Request(Esi+"universe/names",body),id);
                systems[id]=name;
            }
            return name;
        }
    }

    class Locator
    {
        public string ScreenName="",ScreenError="";
        Task<string> screen;
        DateTime nextScan;
        public void Reset(){ScreenName="";screen=null;nextScan=DateTime.MinValue;}
        public string Value(Place p)
        {
            if(p==null)return "";
            return p.Box!=null?ScreenName:Place.Clean(p.Manual);
        }
        public string Source(Place p)
        {
            if(p==null)return "待设置";
            return p.Box!=null?"读屏":Value(p)==""?"待设置":"手填";
        }
        public void Tick(Place p,Func<Zone,bool> covered,Action save)
        {
            if(p==null)return;
            if(p.Box==null){ScreenName="";screen=null;return;}
            if(covered(p.Box)){ScreenName="";screen=null;ScreenError="星系名被遮挡";return;}
            if(screen!=null && screen.IsCompleted){
                try{ScreenName=screen.GetAwaiter().GetResult();ScreenError=ScreenName==""?"未读出星系名":"";}
                catch(Exception e){ScreenName="";ScreenError=e.GetBaseException().Message;}
                screen=null;
            }
            if(screen!=null || DateTime.UtcNow<nextScan)return;
            nextScan=DateTime.UtcNow.AddSeconds(2);
            try{
                var bitmap=Reader.Capture(p.Box);
                screen=Task.Run(()=>{using(bitmap)return Place.Clean(NameOcr.Recognize(new[]{bitmap})[0]);});
            }catch(Exception e){ScreenName="";ScreenError=e.Message;}
        }
    }
}
