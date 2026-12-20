using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;

namespace LocalWatch
{
    static partial class Threat
    {
        // zKillboard/cron/9.ranks.php: activityTags.blops counts attacking group 898
        // appearances in ninetyDays. recentShips is sliced, so its losses are a floor.
        static readonly HashSet<long> scoutHulls=new HashSet<long>{11172,11182,11188,11192,33397,42246,44993,48636,85062,33697};
        static void ReadRecentShips(Dictionary<string,object> data,ref ActivityTags tags)
        {
            object raw;
            if(!data.TryGetValue("recentShips",out raw) || !(raw is object[]))return;
            var seen=new HashSet<long>();
            foreach(var row in ((object[])raw).OfType<Dictionary<string,object>>()){
                try{
                    long ship=Number(row,"shipTypeID",int.MaxValue);
                    if(!scoutHulls.Contains(ship))continue;
                    long losses=Number(row,"losses",int.MaxValue);
                    if(!seen.Add(ship))continue;
                    tags.LossesKnown=true;
                    tags.Losses=(int)Math.Min(int.MaxValue,tags.Losses+losses);
                }catch(FormatException){} // malformed optional ship does not invalidate the other counters
            }
        }
        internal static ActivityTags Classify(ActivityTags t)
        {
            long c=(long)t.White+t.Black;
            bool zero=t.BlopsKnown && t.Blops==0;
            t.Known=t.Known || t.WhiteKnown || t.BlackKnown || t.BlopsKnown || t.LossesKnown || t.RecentCovert || c>0 || t.Blops>0 || t.Losses>0;
            if(t.Black>=6 || (t.Losses>=4 && t.Black>=1) || (zero && c>=8))t.Rank=3;
            else if(t.Losses>=4 || (zero && c>=5) || (t.Blops>=3 && c>=3) || (t.Blops>=1 && c>=5) || t.RecentCovert)t.Rank=2;
            else t.Rank=t.Blops>=5?1:0;
            return t;
        }

        const int MaxBody=8388608;
        static readonly HttpClient zkbClient=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,AutomaticDecompression=NetConfig.Compression}){
            Timeout=TimeSpan.FromSeconds(12),MaxResponseContentBufferSize=MaxBody
        };
        static readonly SemaphoreSlim requests=new SemaphoreSlim(1,1);
        static DateTimeOffset blockedUntil,nextRequest;
        internal static async Task<string> ZkbGet(string url,CancellationToken token)
        {
            await requests.WaitAsync(token).ConfigureAwait(false);
            try{
                if(blockedUntil>DateTimeOffset.UtcNow)throw new HttpRequestException("zKB 限流，稍后重试");
                var delay=nextRequest-DateTimeOffset.UtcNow;
                if(delay>TimeSpan.Zero)await Task.Delay(delay,token).ConfigureAwait(false);
                nextRequest=DateTimeOffset.UtcNow.AddMilliseconds(1100);
                return await Request(url,null,token,zkbClient).ConfigureAwait(false);
            }finally{requests.Release();}
        }

        sealed class Loss
        {
            internal DateTime Time;
            internal bool Scout,Covert;
        }
        sealed class CachedHistory
        {
            internal string Name;
            internal DateTime Until;
            internal HistoryReview Review;
        }
        internal struct HistoryReview
        {
            internal ActivityTags Tags;
            internal string Detail,Status;
            internal HistoryReview WithEvidence(long id,DateTime now)
            {
                var check=this;
                check.Tags=WithLosses(Tags,id,now);
                return check;
            }
        }
        static readonly Dictionary<long,Dictionary<long,Loss>> evidence=new Dictionary<long,Dictionary<long,Loss>>();
        static readonly Dictionary<long,CachedHistory> history=new Dictionary<long,CachedHistory>();
        static bool Fitted(Dictionary<string,object> victim)
        {
            object items;
            // Feed.Json creates ArrayList, DeserializeObject on the loss page creates object[].
            if(!victim.TryGetValue("items",out items) || !(items is System.Collections.IList))return false;
            foreach(var item in ((System.Collections.IList)items).OfType<Dictionary<string,object>>()){
                try{
                    if(Number(item,"item_type_id",int.MaxValue)!=28646)continue;
                    var flag=Number(item,"flag",int.MaxValue);
                    if(flag>=27 && flag<=34)return true;
                }catch(FormatException){}
            }
            return false;
        }
        internal static void ObserveLoss(long id,DateTime time,Dictionary<string,object> victim)
        {
            ObserveLoss(id,time,victim,0,DateTime.UtcNow);
        }
        static void ObserveLoss(long id,DateTime time,Dictionary<string,object> victim,long expected,DateTime now)
        {
            if(id<=0 || victim==null || time>now || time<now.AddDays(-90) || !victim.ContainsKey("character_id"))return;
            long pilot,ship;
            try{pilot=Number(victim,"character_id",long.MaxValue);ship=Number(victim,"ship_type_id",int.MaxValue);}
            catch(FormatException){return;}
            if(pilot<=0 || ship<=0 || (expected!=0 && pilot!=expected))return;
            bool scout=scoutHulls.Contains(ship),covert=Fitted(victim);
            if(!scout && !covert)return;
            lock(evidence){
                Dictionary<long,Loss> rows;
                if(!evidence.TryGetValue(pilot,out rows)){
                    if(evidence.Count>=2048)evidence.Remove(evidence.First().Key);
                    evidence[pilot]=rows=new Dictionary<long,Loss>();
                }
                Loss prior;
                if(rows.TryGetValue(id,out prior)){prior.Covert|=covert;return;}
                if(rows.Count>=128){
                    var oldest=rows.OrderBy(x=>x.Value.Time).First();
                    if(oldest.Value.Time>=time)return;
                    rows.Remove(oldest.Key);
                }
                rows[id]=new Loss{Time=time,Scout=scout,Covert=covert};
            }
        }
        internal static bool ReadLossPage(string json,long pilot,DateTime now)
        {
            var rows=new JavaScriptSerializer{RecursionLimit=30,MaxJsonLength=MaxBody}.DeserializeObject(json) as object[];
            if(rows==null || pilot<=0)throw new FormatException("zKB 损失格式异常");
            bool valid=rows.Length==0;
            foreach(var row in rows.OfType<Dictionary<string,object>>().Take(200)){
                object victim,time;DateTime at;
                if(!row.TryGetValue("victim",out victim) || !row.TryGetValue("killmail_time",out time) ||
                    !DateTime.TryParseExact(time as string,"yyyy-MM-dd'T'HH:mm:ss.FFFFFFF'Z'",CultureInfo.InvariantCulture,
                        DateTimeStyles.AssumeUniversal|DateTimeStyles.AdjustToUniversal,out at))continue;
                var v=victim as Dictionary<string,object>;
                try{
                    long id=Number(row,"killmail_id",long.MaxValue);
                    if(id<=0 || v==null || Number(v,"character_id",long.MaxValue)!=pilot || at>now || Number(v,"ship_type_id",int.MaxValue)==0)continue;
                    valid=true;ObserveLoss(id,at,v,pilot,now);
                }catch(FormatException){}
            }
            if(!valid)throw new FormatException("zKB 损失无法核实");
            return rows.Length!=0;
        }
        internal static ActivityTags WithLosses(ActivityTags tags,long pilot,DateTime now)
        {
            lock(evidence){
                Dictionary<long,Loss> rows;
                if(evidence.TryGetValue(pilot,out rows)){
                    int count=0;
                    foreach(var loss in rows.Values){
                        if(loss.Time<now.AddDays(-90) || loss.Time>now)continue;
                        if(loss.Scout)count++;
                        tags.RecentCovert|=loss.Covert;
                    }
                    // Aggregates have no KM identifiers and may already include the Feed.
                    tags.Losses=Math.Max(tags.Losses,count);
                    tags.LossesKnown|=count>0;
                }
            }
            return Classify(tags);
        }
        internal static ActivityTags CheckedSources(ActivityTags tags,bool stats,bool page,DateTime now,DateTime retryAfter)
        {
            tags.StatsOk=stats;tags.PageOk=page;
            tags.Throttled=(!stats || !page) && retryAfter>now;
            tags.RecheckAt=now.AddMinutes(stats && page?10:2);
            if(tags.Throttled && retryAfter>tags.RecheckAt)tags.RecheckAt=retryAfter;
            return tags;
        }
        // Explanations travel with the same check/cache entry as the counts. Never
        // infer an API result from historical counters or display raw server text.
        internal static string ReviewDetail(ActivityTags tags,string statsIssue="",string lossIssue="")
        {
            var lines=new List<string>();
            if(tags.StatsOk){
                if(!tags.WhiteKnown && !tags.BlackKnown && !tags.BlopsKnown)lines.Add("zKB 统计：诱导和 BLOPS 均无数据。");
                lines.Add("白诱导（cyno.standard）："+(tags.WhiteKnown?tags.White.ToString():"未返回或为空"));
                lines.Add("黑诱导（cyno.covert）："+(tags.BlackKnown?tags.Black.ToString():"未返回或为空"));
                lines.Add("黑隐火力（activityTags.blops）："+(tags.BlopsKnown?tags.Blops.ToString():"未返回或为空"));
            }else{
                lines.Add("zKB 统计："+(statsIssue!=""?statsIssue:tags.Throttled?"限流，暂不可用":"查询失败"));
                lines.Add("本次未知：白诱导、黑诱导、BLOPS 次数。");
            }
            lines.Add("zKB 损失首页："+(lossIssue!=""?lossIssue:tags.PageOk?"已读取，仅供核对舰损和隐秘诱导装配。":tags.Throttled?"限流，暂不可用":"查询失败"));
            if(!tags.WhiteKnown || !tags.BlackKnown || !tags.BlopsKnown || !tags.StatsOk)
                lines.Add("未知不等于 0；只有明确返回 0 才记为零。");
            return String.Join("\n",lines);
        }
        static string ReviewFailure(Exception error)
        {
            if(blockedUntil>DateTimeOffset.UtcNow)return "zKB 限流或拒绝访问，等待重试。";
            if(error is OperationCanceledException)return "请求超时。";
            if(error is HttpRequestException)return "请求失败，未取得有效响应。";
            if(error is FormatException && (error.Message=="zKB 角色 ID 不匹配" || error.Message=="zKB 角色名不匹配" || error.Message=="zKB 标签重复"))return error.Message;
            if(error is FormatException || error is ArgumentException || error is InvalidOperationException)
                return "响应格式或角色信息校验失败。";
            return "查询失败，原因未知。";
        }
        static async Task<ActivityTags> History(long id,string name,CancellationToken token)
        {
            return (await ReviewHistory(id,name,token).ConfigureAwait(false)).Tags;
        }
        internal static async Task<HistoryReview> ReviewHistory(long id,string name,CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if(id<=0 || String.IsNullOrWhiteSpace(name))throw new ArgumentException("角色未核实");
            CachedHistory cached;
            lock(history)history.TryGetValue(id,out cached);
            if(cached!=null && cached.Until>DateTime.UtcNow && String.Equals(name,cached.Name,StringComparison.OrdinalIgnoreCase))
                return cached.Review.WithEvidence(id,DateTime.UtcNow);
            var tags=new ActivityTags();bool statsOk=false,pageOk=false,statsEmpty=false;
            string statsIssue="",lossIssue="";
            try{
                string json=await ZkbGet("https://zkillboard.com/api/stats/characterID/"+id+"/kills/",token).ConfigureAwait(false);
                string body=json.Trim();
                if(body=="[]" || body=="{}" || body=="null"){statsEmpty=true;statsIssue="无数据，未返回角色统计。";}
                else{tags=ParseTags(json,id,name);statsOk=true;}
            }catch(Exception ex){token.ThrowIfCancellationRequested();statsIssue=ReviewFailure(ex);}
            // One full loss page only. A short/partial page is never proof of safety.
            try{
                var page=await ZkbGet("https://zkillboard.com/api/losses/characterID/"+id+"/page/1/",token).ConfigureAwait(false);
                if(!ReadLossPage(page,id,DateTime.UtcNow))lossIssue="本页无数据，不代表没有损失。";
                pageOk=true;
            }catch(Exception ex){token.ThrowIfCancellationRequested();lossIssue=ReviewFailure(ex);}
            token.ThrowIfCancellationRequested();
            var now=DateTime.UtcNow;
            tags=CheckedSources(tags,statsOk,pageOk,now,blockedUntil.UtcDateTime);
            var result=new HistoryReview{Tags=tags,Detail=ReviewDetail(tags,statsIssue,lossIssue),
                Status=statsEmpty && pageOk?"部分核验 · 统计无数据":tags.Verification};
            if(statsOk || pageOk)lock(history){
                if(history.Count>=512)history.Remove(history.OrderBy(p=>p.Value.Until).First().Key);
                history[id]=new CachedHistory{Name=name,Until=tags.RecheckAt,Review=result};
            }
            return result.WithEvidence(id,now);
        }
    }
}
