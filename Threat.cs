using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;

namespace LocalWatch
{
    static partial class Threat
    {
        static readonly Regex keyShape=new Regex(@"\A[A-Za-z0-9_-]{4,96}\z",RegexOptions.Compiled);
        const string Reports="https://api.localthreat.xyz/v1/reports";
        static Threat(){NetConfig.Init();}
        static readonly HttpClient client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,AutomaticDecompression=NetConfig.Compression}){
            Timeout=TimeSpan.FromSeconds(12),MaxResponseContentBufferSize=1024*1024
        };
        static Dictionary<string,object> Read(string json)
        {
            var data=new JavaScriptSerializer{RecursionLimit=30}.DeserializeObject(json) as Dictionary<string,object>;
            if(data==null||data.ContainsKey("error"))throw new FormatException("服务未返回有效数据");
            return data;
        }
        internal static string Verify(string json,string[] expected,string id=null)
        {
            var data=Read(json);
            object raw;string key=data.TryGetValue("id",out raw)?raw as string:null;
            object[] members=data.TryGetValue("content",out raw)?raw as object[]:null;
            if(key==null||!keyShape.IsMatch(key)||(id!=null && id!=key)||
                expected.Length==0 || members==null||members.Length!=expected.Length||
                members.Any(x=>!(x is string))||
                !new HashSet<string>(expected,StringComparer.OrdinalIgnoreCase).SetEquals(members.Cast<string>()))
                throw new FormatException("报告编号或角色名单不一致");
            return key;
        }
        static long Number(Dictionary<string,object> data,string field,long max)
        {
            object raw;
            if(!data.TryGetValue(field,out raw)||(!(raw is int)&&!(raw is long)))throw new FormatException();
            long n=Convert.ToInt64(raw);
            if(n<0||n>max)throw new FormatException();
            return n;
        }
        static string Metric(Dictionary<string,object> data,string key,bool ratio=false)
        {
            if(!data.ContainsKey(key)||data[key]==null)return "—";
            return Number(data,key,ratio?100:int.MaxValue)+(ratio?"%":"");
        }
        internal static string Stats(string json,long id)
        {
            var data=Read(json);
            if(id<=0||Number(data,"id",long.MaxValue)!=id||!data.ContainsKey("type")||data["type"] as string!="characterID")
                throw new FormatException();
            var kills=Metric(data,"shipsDestroyed");
            var losses=Metric(data,"shipsLost");
            if(kills=="—" && losses=="—")throw new FormatException();
            return "击杀 "+kills+"    损失 "+losses+"    危险 "+Metric(data,"dangerRatio",true)+"    团队 "+Metric(data,"gangRatio",true);
        }
        static async Task<string> Request(string url,string body,CancellationToken token,HttpClient transport=null)
        {
            using(var req=new HttpRequestMessage(body==null?HttpMethod.Get:HttpMethod.Post,url)){
                req.Headers.TryAddWithoutValidation("User-Agent",Brand.Agent);
                if(body!=null)req.Content=new StringContent(body,Encoding.UTF8,"text/plain");
                using(var response=await (transport??client).SendAsync(req,token).ConfigureAwait(false)){
                    if(transport!=null && ((int)response.StatusCode==429 || (int)response.StatusCode==403)){
                        var retry=response.Headers.RetryAfter;
                        var now=DateTimeOffset.UtcNow;
                        blockedUntil=retry==null?now.AddMinutes(5):retry.Date??now.Add(retry.Delta??TimeSpan.FromMinutes(5));
                        if(blockedUntil<now.AddMinutes(2))blockedUntil=now.AddMinutes(2);
                    }
                    response.EnsureSuccessStatusCode();
                    var type=response.Content.Headers.ContentType;
                    if(type==null||type.MediaType!="application/json")throw new FormatException("返回格式异常");
                    return await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                }
            }
        }
        public static async Task<string> Submit(string[] names,CancellationToken token)
        {
            var id=Verify(await Request(Reports,String.Join("\n",names),token).ConfigureAwait(false),names);
            return Verify(await Request(Reports+"/"+id,null,token).ConfigureAwait(false),names,id);
        }
        internal struct ActivityTags
        {
            public int Blops,Cyno,White,Black,Rank,Losses;
            public bool Known,RecentCovert,WhiteKnown,BlackKnown,BlopsKnown,LossesKnown;
            internal bool StatsOk,PageOk,Throttled;
            internal DateTime RecheckAt;
            internal string Verification {get{
                if(Throttled)return StatsOk || PageOk?"部分核验 · zKB 限流":"zKB 限流";
                if(!StatsOk && !PageOk)return "zKB 核验失败";
                if(!StatsOk)return "部分核验 · 统计失败";
                if(!PageOk)return "部分核验 · 损失页失败";
                return WhiteKnown && BlackKnown?"已核验":"已核验 · 诱导字段不全";
            }}
            public string RecordText {get{
                if(!WhiteKnown && !BlackKnown && White<=0 && Black<=0)return "";
                return "诱导记录：白："+(WhiteKnown||White>0?White.ToString():"—")+" 黑："+(BlackKnown||Black>0?Black.ToString():"—");
            }}
            public string Label {get{return Blops>0?(Cyno>0?"BLOPS+CYNO":"BLOPS"):Cyno>0?"CYNO":"";}}
            public string Status {get{
                var parts=new List<string>();
                if(RecordText!="")parts.Add(RecordText);
                if(BlopsKnown || Blops>0)parts.Add("BLOPS ×"+Blops);
                if(Losses>0)parts.Add("近90天相关舰损 ≥"+Losses);
                if(RecentCovert)parts.Add("近90天隐秘诱导装配损失");
                return parts.Count==0?(Known?"暂无可用标签":"未能核验"):"zKB "+String.Join("  ",parts);
            }}
        }
        static int? TagCount(Dictionary<string,object> tags,string key)
        {
            string found=null;
            foreach(string field in tags.Keys){
                if(!String.Equals(field,key,StringComparison.OrdinalIgnoreCase))continue;
                if(found!=null)throw new FormatException("zKB 标签重复");
                found=field;
            }
            return found==null || tags[found]==null?(int?)null:(int)Number(tags,found,int.MaxValue);
        }
        internal static ActivityTags ParseTags(string json,long id,string name)
        {
            var data=Read(json);
            if(id<=0 || String.IsNullOrWhiteSpace(name) || Number(data,"id",long.MaxValue)!=id || !data.ContainsKey("type") || data["type"] as string!="characterID")
                throw new FormatException("zKB 角色 ID 不匹配");
            object value;
            if(data.TryGetValue("info",out value)){
                var info=value as Dictionary<string,object>;
                if(info==null || (info.ContainsKey("id") && Number(info,"id",long.MaxValue)!=id) ||
                    (info.ContainsKey("name") && !String.Equals(info["name"] as string,name,StringComparison.OrdinalIgnoreCase)))
                    throw new FormatException("zKB 角色名不匹配");
            }
            var result=new ActivityTags();
            if(data.TryGetValue("activityTags",out value) && value!=null){
                var tags=value as Dictionary<string,object>;
                if(tags==null)throw new FormatException();
                var b=TagCount(tags,"blops");
                result.BlopsKnown=b.HasValue;
                result.Blops=b.GetValueOrDefault();
                result.Cyno=TagCount(tags,"cyno").GetValueOrDefault(); // legacy label only, never evidence
            }
            // Never infer a missing component from count (includes industrial).
            if(data.TryGetValue("cyno",out value) && value!=null){
                var cyno=value as Dictionary<string,object>;
                if(cyno==null)throw new FormatException();
                var w=TagCount(cyno,"standard");var k=TagCount(cyno,"covert");
                result.WhiteKnown=w.HasValue;result.BlackKnown=k.HasValue;
                result.White=w.GetValueOrDefault();result.Black=k.GetValueOrDefault();
                result.Cyno=(int)Math.Min(int.MaxValue,(long)result.White+result.Black);
            }
            ReadRecentShips(data,ref result);
            return Classify(result);
        }
        internal static async Task<ActivityTags> CheckCovertHistory(Pilot p,CancellationToken token)
        {
            return await History(p.Id,p.Name,token).ConfigureAwait(false);
        }
        public static async Task<string> Load(long id,CancellationToken token)
        {
            return Stats(await ZkbGet("https://zkillboard.com/api/stats/characterID/"+id+"/kills/",token).ConfigureAwait(false),id);
        }
    }

    partial class Dashboard
    {
        string reportURL;
        CancellationTokenSource query;
        async void AnalyzeNames()
        {
            if(busy)return;
            var source=query=new CancellationTokenSource();
            try{
                var names=Lookup.Names(input.Text);
                if(names.Length>50)throw new ArgumentException("每次分析最多 50 人，请分批查询");
                Busy(true);reportURL=null;Main.Get<Button>("Local").Content="复制并打开网页 ↗";
                results.ItemsSource=null;Main.Get<Button>("CopyAll").IsEnabled=false;
                Status("正在逐名核对 ESI 角色 ID…",false);
                var list=await Lookup.Resolve(names);
                source.Token.ThrowIfCancellationRequested();
                var matched=list.Where(p=>p.Found).Select(p=>new Pilot{Name=p.Name,Id=p.Id,Summary="等待战绩"}).ToList();
                var rows=matched.Concat(list.Where(p=>!p.Found)).ToList();
                ShowLookupResults(rows);
                Main.Get<Button>("CopyAll").IsEnabled=matched.Count>0;
                if(matched.Count==0){Status("没有可验证的角色，未创建报告",true);return;}
                Status("正在创建并回读 LocalThreat 报告…",false);
                try{
                    var id=await Threat.Submit(matched.Select(p=>p.Name).ToArray(),source.Token);
                    reportURL="https://localthreat.xyz/"+id;
                    Main.Get<Button>("Local").Content="打开已核对报告 ↗";
                }catch(Exception){source.Token.ThrowIfCancellationRequested();}
                int valid=0,partial=0;
                string prefix=reportURL==null?"报告未核验":"报告已核验";
                for(int i=0;i<matched.Count;i++){
                    source.Token.ThrowIfCancellationRequested();
                    Status(prefix+"  获取 zKB "+(i+1)+" / "+matched.Count,false);
                    if(i!=0)await Task.Delay(1050,source.Token);
                    var p=matched[i];
                    try{p.Summary=await Threat.Load(p.Id,source.Token);valid++;if(p.Summary.Contains("—"))partial++;}
                    catch(Exception){source.Token.ThrowIfCancellationRequested();p.Summary="战绩暂缺或响应无效";}
                    results.Items.Refresh();
                }
                Status(prefix+" "+matched.Count+"/"+names.Length+"  zKB "+valid+"/"+matched.Count+(partial>0?"（"+partial+" 人缺字段）":""),
                    reportURL==null||valid!=names.Length||partial>0);
            }catch(OperationCanceledException){Status(source.IsCancellationRequested?"已停止分析":"查询超时，请稍后再试",true);}
            catch(Exception ex){Status("查询未完成 "+ex.Message,true);}
            finally{
                foreach(var row in results.Items.OfType<Pilot>())if(row.Summary=="等待战绩")row.Summary="未查询";
                results.Items.Refresh();query=null;source.Dispose();Busy(false);
            }
        }
    }
}
