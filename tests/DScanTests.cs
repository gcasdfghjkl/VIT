using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Image=System.Windows.Controls.Image;
using Rectangle=System.Drawing.Rectangle;

namespace LocalWatch
{
    partial class Tests
    {
        static void VerifyScans(Universe atlas)
        {
            const string id="a0a012345678",url="https://dscan.info/v/"+id;
            const string shortId="ZLCRJNG3I2",icu="https://dscan.icu/v/"+shortId;
            const string json="{\"code\":200,\"data\":{\"short_id\":\"ZLCRJNG3I2\",\"processed_data\":{\"stats\":{\"ship_count\":3},\"ship_types\":{\"Black Ops\":[{\"name\":\"Widow\",\"count\":3}]},\"capital_types\":{\"duplicate\":[{\"name\":\"Widow\",\"count\":3}]}}}}";
            var fleet=DScan.ParseIcu(json,shortId);
            Check(fleet!=null && fleet.Total==3 && fleet.Summary.Contains("寡妇级×3"),"ICU counts ships once");
            foreach(var invalid in new[]{json.Replace(shortId,"0000000000"),json.Replace(":3}",":0}"),json.Replace("count\":3}]","count\":1}]"),json.Replace(":200",":400"),"{"})
                Check(DScan.ParseIcu(invalid,shortId)==null,"reject unrelated or malformed scan");
            foreach(var invalid in new[]{icu+"x",icu+"?url=test",icu+"#fragment",icu.ToLowerInvariant(),icu.Replace("icu/","icu.example/"),"https://example.org/"+icu})
                Check(DScan.IdFrom(invalid)==null,"ICU link allowlist: "+invalid);
            var remembered=new Signal{Targets=new[]{"Hekke1664"},Hull="赫卡特级",Colored=true,HullMemoryAt=DateTime.UtcNow};
            ChannelIntel.RefreshSummary(remembered);
            Check(ChannelIntel.PilotRow(remembered)=="赫卡特级（记忆）","enhancement badge stays on the ID row, not the remembered hull");
            remembered.Hull="赫卡特级 / 寡妇级";remembered.HullMemoryAt=DateTime.MinValue;
            Check(ChannelIntel.PilotRow(remembered)=="赫卡特级 / 寡妇级","multi-hull row does not repeat components");
            Check(ChannelIntel.PilotRow(new Signal{Colored=true,Targets=new[]{"Valkiriiaa"}})=="","no extra line just for the enhancement badge");
            Check(DScan.IdFrom("扫描："+url)==id && DScan.IdFrom("("+url+")")==id,"scan links in chat");
            foreach(string bad in new[]{id,url+"/",url+"?x=1",url+"f",url.Replace("https:","http:"),url.Replace("info/","info.example/"),"https://example.com/"+url,"x"+url,url+"@example.com"})
                Check(DScan.IdFrom(bad)==null,"do not open other destinations: "+bad);
            Func<int,string,string> li=(n,ship)=>"<li data-sclid='963'><span class='badge'>"+n+"</span> <b>"+ship+"</b></li>";
            string html="<ul class='list-group' id='ships'>"+li(1,"Loki")+li(4,"Gnosis")+li(2,"Loki")+li(1,"Legion")+li(1,"Thorax")+li(7,"not a hull")+"</ul>";
            var data=DScan.Parse(html+"<ul id='shipclasses'>"+li(33,"Thorax")+"</ul>");
            Check(data!=null && data.Total==9 && data.Summary.StartsWith("9 艘 · "+Ships.Translate("Gnosis")+"×4") && data.Summary.Contains("洛基级×3") && !data.Summary.Contains(Ships.Translate("Thorax")) && data.Detail.Contains("Thorax×1"),"scan ranks merged hulls, excludes class totals and unknown rows");
            foreach(var bad in new[]{html+html,"<!--"+html+"-->","<script>"+html+"</script>",html.Replace("ships","shipclasses"),html.Replace("</ul>",""),html.Replace(">4<",">0<"),new string(' ',524289)})
                Check(DScan.Parse(bad)==null,"reject malformed or oversized ship tables");
            var book=new LogBook(atlas);var now=DateTime.UtcNow;
            string header="[ "+now.AddSeconds(-2).ToString("yyyy.MM.dd HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture)+" ] Vex Marlow > ";
            Func<string,Signal> parse=text=>{var s=book.Parse(header+text,"Observer",null,false);s.Channel="Fleet";return s;};
            var danger=parse("4-HWWF* +12 nv");var link=parse(url);
            Func<Signal[],int> matches=rows=>ScanBinding.Match(rows,now,150).Count;
            Check(parse(icu).ScanId=="icu:"+shortId && matches(new[]{danger,parse(icu)})==1 && matches(new[]{parse("4-HWWF* +8 nv "+icu)})==1,"ICU inline and follow-up binding");
            Check(link.Kind=="扫描" && link.ScanId==id && link.Targets.Length==0 && matches(new[]{link})==0 && matches(new[]{link,danger})==0,"no scan-only threat or retroactive binding");
            Check(matches(new[]{danger,link})==1 && matches(new[]{parse("4-HWWF* +8 nv "+url)})==1 && matches(new[]{parse("4-HWWF nv"),parse("DScan: "+url)})==1,"same-second, inline and unknown-size eligible");
            foreach(var n in new[]{"+1","+7","7人","7","x6"})Check(matches(new[]{parse("4-HWWF* "+n+" nv"),link})==0,"small report skipped: "+n);
            var stranger=link.Clone();stranger.Pilot="Other";var other=link.Clone();other.Channel="Elsewhere";var local=link.Clone();local.Local=true;
            var old=danger.Clone();old.Time=link.Time.AddSeconds(-121);
            Check(matches(new[]{danger,stranger,other,local})==0 && matches(new[]{old,link})==0,"match only same reporter, channel and 120s");
            var clr=parse("4-HWWF* clr");clr.Pilot="Other";
            Check(matches(new[]{danger,clr,link})==0 && matches(new[]{danger,link,clr})==0 && matches(new[]{danger,parse("Tama* +2 nv"),link})==0,"clear or newer small report blocks stale link");
            var path=Directory.CreateDirectory("check/scan-bindings").FullName;
            File.WriteAllLines(Path.Combine(path,"Fleet_20261217_000000.txt"),new[]{header+danger.Text,header+url,header+url});
            File.WriteAllLines(Path.Combine(path,"Local_20261217_000000.txt"),new[]{header+danger.Text,header+url});
            book.Update(path,"Fleet","nv");
            Check(book.Intel.Count==1 && book.ScanRows.Count==2 && book.ScanRows.All(s=>s.Channel=="Fleet"),"only chosen channel, deduplicated links despite keyword filter");
            var settings=new Settings();var board=new Dashboard(settings,false,atlas);var ui=board.Tactical;
            int requests=0;
            Func<string,System.Threading.CancellationToken,System.Threading.Tasks.Task<DScan>> fetch=(key,token)=>{requests++;Check(key==id,"only validated ID to fetcher");return System.Threading.Tasks.Task.FromResult(data);};
            ui.SetScanSource(book);ui.DisplayReports();ui.ReadScanAsync(fetch,now).GetAwaiter().GetResult();
            Check(requests==0,"no network by default");
            settings.DScanEnabled=true;ui.SetScanSource(book);ui.DisplayReports();
            ui.ReadScanAsync(fetch,now).GetAwaiter().GetResult();ui.SetScanSource(book);ui.DisplayReports();ui.ReadScanAsync(fetch,now.AddSeconds(5)).GetAwaiter().GetResult();
            var result=ui.Chart.Intel.ActiveReports[danger.At.Id];
            Check(requests==1 && result.Scan==data && result.Time==danger.Time && result.Quantity=="+12" && result.Crowd && book.Intel[0].Scan==null,"cached enrichment preserves time, count and source");
            Check(((Signal)board.Main.Get<ListBox>("ChannelLog").Items[0]).Explanation.Contains("Thorax×1") && result.Brief.Contains(data.Summary),"details in log and edge");
            var policy=new SoundPolicy();var before=new SoundSite("4-HWWF",1);before.AddReport(danger);policy.Played(policy.Next(settings,new[]{before},0),0);
            var after=new SoundSite("4-HWWF",1);after.AddReport(result);var note=policy.Next(settings,new[]{after},6000);
            Check(note!=null && note.Cue==Cue.Details && after.Count==12,"scan is new detail, not a second arrival");
            policy.Played(note,6000);Check(policy.Next(settings,new[]{after},12000)==null,"no repeated detail cue");
            ui.ResetScans();ui.SetScanSource(book);ui.DisplayReports();
            ui.ReadScanAsync((key,token)=>{settings.DScanEnabled=false;ui.ResetScans();Check(token.IsCancellationRequested,"disabling cancels pending scan");return System.Threading.Tasks.Task.FromResult(data);},now.AddSeconds(10)).GetAwaiter().GetResult();
            Check(ui.Chart.Intel.ActiveReports[danger.At.Id].Scan==null,"cancelled scan discarded");
            settings.DScanEnabled=true;ui.SetScanSource(book);ui.DisplayReports();
            ui.ReadScanAsync((key,token)=>{requests++;return System.Threading.Tasks.Task.FromResult<DScan>(null);},now.AddSeconds(15)).GetAwaiter().GetResult();
            ui.ReadScanAsync(fetch,now.AddSeconds(20)).GetAwaiter().GetResult();
            Check(requests==2 && ui.Chart.Intel.ActiveReports[danger.At.Id].Scan==null,"failed scan is not polled repeatedly");
            ui.ResetScans();ui.SetScanSource(book);ui.DisplayReports();
            ui.ReadScanAsync((key,token)=>{clr.Time=now;book.ScanRows.Insert(0,clr);book.Intel.Insert(0,clr);ui.SetScanSource(book);ui.DisplayReports();return System.Threading.Tasks.Task.FromResult(data);},now.AddSeconds(25)).GetAwaiter().GetResult();
            Check(!ui.Chart.Intel.ActiveReports.ContainsKey(danger.At.Id),"late scan cannot revive a cleared contact");board.Main.Close();
        }
    }
}
