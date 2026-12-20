using System;

namespace LocalWatch
{
    partial class Tests
    {
        static void StatsChecks()
        {
            Func<string,Threat.ActivityTags> parse=fields=>Threat.ParseTags("{\"type\":\"characterID\",\"id\":2123256965,"+fields+"}",2123256965,"People Love Ass");
            var sample=parse(@"""cyno"":{""count"":20,""standard"":0,""covert"":20,""industrial"":0},""recentShips"":[{""shipTypeID"":33697,""losses"":11}]");
            Check(sample.Rank==3 && sample.Black==20 && sample.Losses==11 && !sample.RecentCovert && !sample.BlopsKnown,"real zKB structure; yearly covert is not recent fitting");
            var counts=parse(@"""cyno"":{""count"":24,""standard"":3,""covert"":12,""industrial"":9}");
            Check(counts.Cyno==15 && counts.RecordText=="诱导记录：白：3 黑：12","separate industrial-free counters");
            var industrial=parse(@"""cyno"":{""count"":9,""industrial"":9},""activityTags"":{""blops"":0}");
            Check(industrial.Known && industrial.Cyno==0 && industrial.RecordText=="" && industrial.Rank==0,"industrial-only totals cannot imply cyno");
            var partial=parse(@"""cyno"":{""standard"":8}");
            Check(partial.RecordText=="诱导记录：白：8 黑：—" && partial.Rank==0,"missing BLOPS does not prove zero");
            Check(parse(@"""cyno"":{""standard"":null,""covert"":6},""activityTags"":null").Rank==3,"null fields cannot erase independent evidence");
            Check(parse(@"""cyno"":{""standard"":8},""activityTags"":{""blops"":0}").Rank==3,"explicit zero qualifies for A3");
            Check(!parse(@"""shipsLost"":0").Known && parse(@"""cyno"":{""standard"":0,""covert"":0}").RecordText=="诱导记录：白：0 黑：0","missing versus explicit zeros");
            Func<int,int,int,int,int> rank=(w,k,b,l)=>Threat.Classify(new Threat.ActivityTags{White=w,Black=k,Blops=b,BlopsKnown=true,Losses=l}).Rank;
            Check(rank(0,6,1,0)==3 && rank(0,5,1,0)==2 && rank(0,1,0,4)==3 && rank(0,0,0,4)==2,"A1 A2 B1 limits");
            Check(rank(5,0,0,0)==2 && rank(7,0,0,0)==2 && rank(4,0,0,0)==0 && rank(8,0,0,0)==3,"A3 precedence over B2");
            Check(rank(3,0,3,0)==2 && rank(3,0,2,0)==0 && rank(5,0,1,0)==2 && rank(4,0,1,0)==0,"B3 B4 thresholds");
            Check(rank(0,0,5,0)==1 && rank(0,0,4,0)==0 && rank(3,0,5,0)==2 && rank(0,6,5,0)==3,"firepower only or coexisting");
            var now=new DateTime(2026,12,19,0,0,0,DateTimeKind.Utc);
            var full=Threat.CheckedSources(sample,true,true,now,DateTime.MinValue);
            Check(full.Verification=="已核验" && full.RecheckAt==now.AddMinutes(10),"two successful sources cache ten minutes");
            var incomplete=Threat.CheckedSources(partial,true,true,now,DateTime.MinValue);
            Check(incomplete.Verification.Contains("字段不全") && !incomplete.BlackKnown,"missing field reported rather than inferred");
            var failed=Threat.CheckedSources(new Threat.ActivityTags(),false,true,now,DateTime.MinValue);
            Check(!failed.Known && failed.Verification.Contains("统计失败") && failed.RecheckAt==now.AddMinutes(2),"empty loss page cannot conceal failed stats");
            Check(Threat.CheckedSources(sample,true,false,now,DateTime.MinValue).Verification.Contains("损失页失败"),"missing loss source is visible");
            var blocked=Threat.CheckedSources(new Threat.ActivityTags(),false,false,now,now.AddMinutes(5));
            Check(blocked.Verification.Contains("限流") && blocked.RecheckAt==now.AddMinutes(5),"server retry deadline respected");
            string detail=Threat.ReviewDetail(incomplete);
            Check(detail.Contains("cyno.standard）：8") && detail.Contains("cyno.covert）：未返回") && detail.Contains("activityTags.blops）：未返回") && detail.Contains("未知不等于 0"),"review names missing fields rather than assigning zero");
            Check(Threat.ReviewDetail(full).Contains("cyno.standard）：0") && Threat.ReviewDetail(full).Contains("cyno.covert）：20"),"returned zero and nonzero stay distinct");
            Check(Threat.ReviewDetail(Threat.CheckedSources(new Threat.ActivityTags(),true,true,now,DateTime.MinValue)).Contains("无数据") &&
                Threat.ReviewDetail(blocked).Contains("统计：限流") && Threat.ReviewDetail(failed).Contains("统计：查询失败"),"no data, throttle and failure are distinct");
            var missingPage=Threat.CheckedSources(partial,true,false,now,DateTime.MinValue);
            Check(Threat.ReviewDetail(missingPage).Contains("损失首页：查询失败") && Threat.ReviewDetail(missingPage).Contains("cyno.covert）：未返回"),"partial review explains independent missing fields and loss page failure");
            var record=new CovertRecord{Verification=failed.Verification,VerificationDetail=Threat.ReviewDetail(failed,"请求超时。","本页无数据。")};
            Check(record.ReviewHelp(failed.Verification).Contains("请求超时") && !record.ReviewHelp("排队核验").Contains("请求超时"),"queued review cannot inherit prior source errors");
            record.ResetReview();Check(record.VerificationDetail=="" && record.ReviewHelp("ESI 未匹配").Contains("未查询 zKB"),"reset drops old details and ESI mismatch skips zKB");
            const long pilot=2147483557;
            Check(!Threat.ReadLossPage("[]",pilot,now),"empty loss page is a successful response without rows");
            const string km=@"{""killmail_id"":123,""killmail_time"":""2026-12-18T22:00:00Z"",""victim"":{""character_id"":2147483557,""ship_type_id"":33697,""items"":[{""item_type_id"":28646,""flag"":5}]}}";
            var page="["+String.Join(",",km,km,km.Replace("123","124").Replace("2147483557","321"),km.Replace("123","125").Replace("2026-12","2026-05"),km.Replace("123","126").Replace("33697","12032"),km.Replace("123","127").Replace("2026-12","2027-01"))+"]";
            Threat.ReadLossPage(page,pilot,now);
            var observed=Threat.WithLosses(new Threat.ActivityTags(),pilot,now);
            Check(observed.Losses==1 && !observed.RecentCovert && observed.Rank==0,"exclude cargo, wrong victim, duplicate, bomber, old and future");
            Threat.ReadLossPage("["+km.Replace(":5}",":34}")+"]",pilot,now);
            observed=Threat.WithLosses(new Threat.ActivityTags{Losses=2},pilot,now);
            Check(observed.Losses==2 && observed.RecentCovert && observed.Rank==2,"high slot confirms B5; aggregate not added twice");
            Check(Threat.WithLosses(new Threat.ActivityTags(),pilot,now.AddDays(91)).Rank==0,"KM evidence expires");
            var feed=Feed.Json(km.Replace(":5}",":27}").Replace("2147483557","2147483556"));
            var at=DateTime.UtcNow.AddMinutes(-1);
            Threat.ObserveLoss(128,at,(System.Collections.Generic.Dictionary<string,object>)feed["victim"]);
            Check(Threat.WithLosses(new Threat.ActivityTags(),pilot-1,DateTime.UtcNow).RecentCovert,"feed ArrayList high-slot fitting");
            reject(()=>Threat.ReadLossPage("["+km.Replace("2147483557","321")+"]",pilot,now));
        }
    }
}
