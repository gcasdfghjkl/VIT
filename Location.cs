using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web;
using System.Web.Script.Serialization;

namespace LocalWatch
{
    public class Place
    {
        static readonly Regex spaces=new Regex(@"\s+",RegexOptions.Compiled);
        static readonly Regex placeShape=new Regex(@"^[A-Za-z0-9][A-Za-z0-9' -]{0,39}$",RegexOptions.Compiled);
        public string Manual="",Pilot="",Client="",ProtectedRefresh="";
        public long Character;
        public Zone Box;
        public bool HasEsi() {return Character>0 && !String.IsNullOrEmpty(ProtectedRefresh);}
        public Place Copy(){return (Place)MemberwiseClone();}
        public void Forget(){Character=0;Pilot=Client=ProtectedRefresh="";}
        public static string Clean(string text)
        {
            string name=spaces.Replace((text??"").Trim()," ");
            return placeShape.IsMatch(name)?name:"";
        }
        public void Protect(string refresh)
        {
            ProtectedRefresh=Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(refresh),null,DataProtectionScope.CurrentUser));
        }
        public string Unprotect()
        {
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(ProtectedRefresh),null,DataProtectionScope.CurrentUser));
        }
    }

    // Native application OAuth with S256 PKCE. The client secret is never needed.
    partial class EsiLocation
    {
        static readonly Regex clientShape=new Regex(@"^[a-zA-Z0-9_-]{10,96}$",RegexOptions.Compiled);
        static readonly Regex subjectShape=new Regex(@"^CHARACTER:EVE:[1-9][0-9]*$",RegexOptions.Compiled);
        public static bool EsiTrackingDisabled=true;
        public const string Callback="http://127.0.0.1:47829/callback/";
        const string Login="https://login.eveonline.com/v2/oauth/";
        const string Esi="https://esi.evetech.net/";
        const string Scope="esi-location.read_location.v1";
        static readonly HttpClient http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,AutomaticDecompression=NetConfig.Compression}){Timeout=TimeSpan.FromSeconds(10)};
        static readonly ConcurrentDictionary<long,string> systems=new ConcurrentDictionary<long,string>();
        string access;
        DateTime expires;
        public DateTime Next;
        public string Name="",Error="";
        public bool Busy;
        static EsiLocation(){NetConfig.Init();}
        static string Url64(byte[] data){return Convert.ToBase64String(data).TrimEnd('=').Replace('+','-').Replace('/','_');}
        static string RandomText()
        {
            byte[] data=new byte[32];
            using(var rng=RandomNumberGenerator.Create())rng.GetBytes(data);
            return Url64(data);
        }
        static async Task<string> Request(string url,HttpContent body=null,string token=null)
        {
            using(var req=new HttpRequestMessage(body==null?HttpMethod.Get:HttpMethod.Post,url))
            {
                req.Headers.UserAgent.ParseAdd(Brand.Agent);
                if(url.StartsWith(Esi,StringComparison.Ordinal))req.Headers.Add("X-Compatibility-Date","2025-09-30");
                if(token!=null)req.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);
                req.Content=body;
                using(var response=await http.SendAsync(req))
                {
                    if(!response.IsSuccessStatusCode)throw new InvalidOperationException("EVE 服务返回 "+(int)response.StatusCode);
                    return await response.Content.ReadAsStringAsync();
                }
            }
        }
        internal static string Code(string line,string state)
        {
            var parts=(line??"").Split(' ');
            if(parts.Length!=3 || parts[0]!="GET" || !parts[1].StartsWith("/callback/?",StringComparison.Ordinal))return null;
            var args=HttpUtility.ParseQueryString(parts[1].Substring("/callback/?".Length));
            return args["state"]==state?args["code"]:null;
        }
        static async Task<string> Authorize(string client,string verifier,CancellationToken cancel,string scopes=Scope)
        {
            if(!clientShape.IsMatch(client))throw new ArgumentException("请填写开发者应用的 Client ID");
            string state=RandomText(),challenge;
            using(var sha=SHA256.Create())challenge=Url64(sha.ComputeHash(Encoding.ASCII.GetBytes(verifier)));
            string url=Login+"authorize?response_type=code&client_id="+client+"&scope="+Uri.EscapeDataString(scopes)+
                "&redirect_uri="+Uri.EscapeDataString(Callback)+"&state="+state+"&code_challenge_method=S256&code_challenge="+challenge;
            var listener=new TcpListener(IPAddress.Loopback,47829);
            listener.ExclusiveAddressUse=true;
            listener.Start(2);
            try
            {
                Process.Start(new ProcessStartInfo(url){UseShellExecute=true});
                using(cancel.Register(()=>listener.Stop()))
                using(var connection=await listener.AcceptTcpClientAsync())
                using(cancel.Register(()=>connection.Close()))
                using(var stream=connection.GetStream())
                {
                    var bytes=new byte[8192];int count=0;
                    while(count<bytes.Length)
                    {
                        int got=await stream.ReadAsync(bytes,count,bytes.Length-count,cancel);
                        if(got==0)break;
                        count+=got;
                        if(Encoding.ASCII.GetString(bytes,0,count).Contains("\r\n\r\n"))break;
                    }
                    var code=Code(Encoding.ASCII.GetString(bytes,0,count).Split('\r')[0],state);
                    string reply=String.IsNullOrEmpty(code)?"Authorization cancelled.":"Return to Vale Intel Tool to finish setup.";
                    var response=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: text/plain\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n"+reply);
                    await stream.WriteAsync(response,0,response.Length,cancel);
                    if(String.IsNullOrEmpty(code))throw new InvalidOperationException("授权取消或回调校验失败");
                    return code;
                }
            }
            finally{listener.Stop();}
        }
        static Dictionary<string,object> Data(string json){return new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(json);}
        static byte[] DecodeUrl(string value)
        {
            string raw=value.Replace('-','+').Replace('_','/');
            return Convert.FromBase64String(raw.PadRight((raw.Length+3)/4*4,'='));
        }
        static IEnumerable<string> Values(object value)
        {
            return value is string?new[]{(string)value}:((System.Collections.IEnumerable)value).Cast<string>();
        }
        // Only accept CCP signing keys fetched from the fixed SSO origin, never a URL from the token.
        internal static Dictionary<string,object> VerifyIdentity(string jwt,string keys,string client,string scopes)
        {
            var parts=jwt.Split('.');
            if(parts.Length!=3)throw new FormatException("EVE 登录凭据格式无效");
            var header=Data(Encoding.UTF8.GetString(DecodeUrl(parts[0])));
            if((string)header["alg"]!="RS256")throw new FormatException("EVE 签名算法不支持");
            var key=((System.Collections.IEnumerable)Data(keys)["keys"]).Cast<Dictionary<string,object>>()
                .SingleOrDefault(k=>(string)k["kid"]==(string)header["kid"]&&(string)k["kty"]=="RSA"&&
                    (string)k["alg"]=="RS256"&&(!k.ContainsKey("use")||(string)k["use"]=="sig"));
            if(key==null)throw new FormatException("EVE 签名密钥不匹配");
            using(var rsa=new RSACryptoServiceProvider(new CspParameters(24))){
                rsa.PersistKeyInCsp=false;
                rsa.ImportParameters(new RSAParameters{Modulus=DecodeUrl((string)key["n"]),Exponent=DecodeUrl((string)key["e"])});
                if(!rsa.VerifyData(Encoding.ASCII.GetBytes(parts[0]+"."+parts[1]),"SHA256",DecodeUrl(parts[2])))
                    throw new FormatException("EVE 签名验证失败");
            }
            var claims=Data(Encoding.UTF8.GetString(DecodeUrl(parts[1])));
            var audience=Values(claims["aud"]);
            long now=DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            if(((string)claims["iss"]!="https://login.eveonline.com"&&(string)claims["iss"]!="login.eveonline.com")||
                !audience.Contains("EVE Online")||!audience.Contains(client)||
                (claims.ContainsKey("azp")&&(string)claims["azp"]!=client)||
                Convert.ToInt64(claims["exp"])<=now||(claims.ContainsKey("nbf")&&Convert.ToInt64(claims["nbf"])>now)||
                !subjectShape.IsMatch((string)claims["sub"])||
                !scopes.Split(' ').All(Values(claims["scp"]).Contains))
                throw new FormatException("角色、时间或 ESI 权限校验失败");
            return claims;
        }
        string signingKeys;
        DateTime keysUntil;
        async Task Token(Place p,string client,string code,string verifier,string scopes=Scope)
        {
            var fields=new Dictionary<string,string>{{"client_id",client}};
            if(code!=null)
            {
                fields["grant_type"]="authorization_code";fields["code"]=code;
                fields["code_verifier"]=verifier;fields["redirect_uri"]=Callback;
            }
            else
            {
                fields["grant_type"]="refresh_token";fields["refresh_token"]=p.Unprotect();
            }
            var token=Data(await Request(Login+"token",new FormUrlEncodedContent(fields)));
            string bearer=(string)token["access_token"];
            if(signingKeys==null||DateTime.UtcNow>=keysUntil){
                signingKeys=await Request("https://login.eveonline.com/oauth/jwks");
                keysUntil=DateTime.UtcNow.AddHours(1);
            }
            Dictionary<string,object> claims;
            try{claims=VerifyIdentity(bearer,signingKeys,client,scopes);}
            catch{signingKeys=null;throw;}
            long id=Int64.Parse(((string)claims["sub"]).Split(':')[2]);
            if(code==null && p.Character!=id)throw new InvalidOperationException("授权角色已变化");
            if(token.ContainsKey("refresh_token"))p.Protect((string)token["refresh_token"]);
            else if(code!=null)throw new InvalidOperationException("授权未返回刷新令牌");
            p.Pilot=(string)claims["name"];p.Character=id;p.Client=client;
            access=bearer;expires=DateTime.UtcNow.AddSeconds(Convert.ToInt32(token["expires_in"])-90);
        }
        public async Task Connect(Place p,string client,CancellationToken cancel)
        {
            string verifier=RandomText();
            string code=await Authorize(client,verifier,cancel);
            cancel.ThrowIfCancellationRequested();
            await Token(p,client,code,verifier);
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
            if(!systems.TryGetValue(id,out name))
            {
                var body=new StringContent("["+id+"]",Encoding.UTF8,"application/json");
                name=ParseName(await Request(Esi+"universe/names",body),id);
                systems[id]=name;
            }
            return name;
        }
        public async Task Refresh(Place p,Action save)
        {
            Busy=true;
            try
            {
                if(access==null || DateTime.UtcNow>=expires)
                {
                    await Token(p,p.Client,null,null);save();
                }
                var location=Data(await Request(Esi+"characters/"+p.Character+"/location",null,access));
                Name=await SystemName(Convert.ToInt64(location["solar_system_id"]));
                Error="";Next=DateTime.UtcNow.AddSeconds(6);
            }
            catch(Exception ex)
            {
                Name="";Error=ex.Message;Next=DateTime.UtcNow.AddSeconds(30);
            }
            finally{Busy=false;}
        }
    }

    class Locator
    {
        public EsiLocation Esi=new EsiLocation();
        public string ScreenName="",ScreenError="";
        Task<string> screen;
        DateTime nextScan;
        public void Reset()
        {
            ScreenName="";screen=null;nextScan=DateTime.MinValue;
            Esi.Name="";Esi.Next=DateTime.MinValue;
        }
        public string Value(Place p)
        {
            if(p==null)return "";
            if(p.HasEsi() && Esi.Name!="")return Esi.Name;
            if(p.Box!=null)return ScreenName;
            return p.HasEsi()?"":Place.Clean(p.Manual);
        }
        public string Source(Place p)
        {
            if(p==null)return "待设置";
            if(p.HasEsi() && Esi.Name!="")return "ESI";
            if(p.Box!=null)return !EsiLocation.EsiTrackingDisabled && p.HasEsi()?"备选读屏":"读屏";
            if(!EsiLocation.EsiTrackingDisabled && p.HasEsi())return Esi.Error==""?"ESI 定位中":"ESI 失败";
            return Value(p)==""?"待设置":"手填";
        }
        public void Tick(Place p,Func<Zone,bool> covered,Action save)
        {
            if(p==null)return;
            if(!EsiLocation.EsiTrackingDisabled && p.HasEsi() && !Esi.Busy && DateTime.UtcNow>=Esi.Next)StartRefresh(p,save);
            if(p.Box==null || (!EsiLocation.EsiTrackingDisabled && p.HasEsi() && Esi.Name!="")) {ScreenName="";screen=null;return;}
            if(covered(p.Box)){ScreenName="";screen=null;ScreenError="星系名被遮挡";return;}
            if(screen!=null && screen.IsCompleted)
            {
                try { ScreenName=screen.GetAwaiter().GetResult();ScreenError=ScreenName==""?"未读出星系名":""; }
                catch(Exception e) {ScreenName="";ScreenError=e.GetBaseException().Message;}
                screen=null;
            }
            if(screen!=null || DateTime.UtcNow<nextScan)return;
            nextScan=DateTime.UtcNow.AddSeconds(2);
            try
            {
                var bitmap=Reader.Capture(p.Box);
                screen=Task.Run(()=>{using(bitmap)return Place.Clean(NameOcr.Recognize(new[]{bitmap})[0]);});
            }
            catch(Exception e){ScreenName="";ScreenError=e.Message;}
        }
        async void StartRefresh(Place p,Action save){await Esi.Refresh(p,save);}
    }
}
