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
    class Tests
    {
        static int passed;
        static void Check(bool test,string name)
        {
            if(!test)throw new Exception("Failed: "+name);
            passed++;
        }
        static void CheckAuthorBridges(Universe atlas)
        {
            var seed=AuthorBridges.Embedded(atlas);
            var input=File.ReadAllText("JumpBridges.txt");
            Check(seed.Count>0 && seed.Count==Routes.Parse(atlas,input).Count && AuthorBridges.Hash(input)==seed.Sha256,"author list agrees with distribution");
            Check(AuthorBridges.Hash("\uFEFF"+seed.Text.Replace("\n","\r\n"))==seed.Sha256,"bridge hash normalized across git checkouts");
            Check(seed.Accepts(seed.Stamp-1,"older") && seed.Accepts(seed.Stamp,seed.Sha256) && !seed.Accepts(seed.Stamp+1,"newer") && !seed.Accepts(seed.Stamp,"conflict"),"author update rejects rollback and fork");
            Check(AuthorBridges.Managed(null,"",seed.Sha256) && AuthorBridges.Managed(seed.Sha256,"",seed.Sha256) && AuthorBridges.Managed("prior","prior",seed.Sha256) && !AuthorBridges.Managed("edited","prior",seed.Sha256),"manage only known lists");
            bool rejected=false;
            try{AuthorBridges.Parse(atlas,File.ReadAllText("JumpBridges.json").Replace(seed.Sha256,new string('0',64)));}catch(FormatException){rejected=true;}
            Check(rejected,"reject tampered author payload");
            var file=Path.Combine("check","author-"+Guid.NewGuid().ToString("N")+".txt");
            Check(seed.Install(file,null)==null && AuthorBridges.LocalHash(file)==seed.Sha256,"bootstrap missing list");
            string edited="Tama Jita\n# my edit";File.WriteAllText(file,edited);
            rejected=false;try{seed.Install(file,seed.Sha256);}catch(IOException){rejected=true;}
            Check(rejected && File.ReadAllText(file)==edited,"protect concurrent edits");
            var backup=seed.Install(file,AuthorBridges.Hash(edited));
            Check(File.ReadAllText(Path.Combine("check",backup))==edited && AuthorBridges.LocalHash(file)==seed.Sha256,"keep original on explicit replacement");
        }
        static void CheckHullMemory(Universe atlas)
        {
            var start=DateTime.UtcNow.AddMinutes(-30);
            Func<int,string,Signal> parse=(sec,text)=>{
                var e=new Signal{Channel="Fleet",Time=start.AddSeconds(sec),Text=text,Pilot="Scout"+sec};
                ChannelIntel.Analyze(atlas,e,false,null,new string[0]);return e;
            };
            foreach(string request in new[]{"loc","LOC STATUS", "4-HWWF status", "loc 4-HWWF", "4-HWWF local check", "4-HWWF 求情报"})
                Check(parse(0,request).Kind=="询问","ignore location request: "+request);
            Check(parse(1,"4-HWWF loc 3 reds").Kind=="危险","do not suppress real reports next to loc");
            Check(ChannelIntel.Terms("wc.Vale\r\nFleet\nIntel，fleet").SequenceEqual(new[]{"wc.Vale","Fleet","Intel"}),"multiline channel list");
            var source=parse(0,"T-ZWA1* PilotOne Heron");
            var repeat=parse(1799,"4-HWWF PilotOne");
            ChannelIntel.ReconcileWithHistory(repeat,new[]{source}.ToList());
            Check(source.Hull!="" && repeat.Hull==source.Hull && repeat.Summary.Contains("记忆") && repeat.HullMemoryAt==start,"cross-system solo memory");
            var expiry=parse(1800,"7-K5EL PilotOne");
            ChannelIntel.ReconcileWithHistory(expiry,new[]{source,repeat}.ToList());
            Check(expiry.Hull=="" && expiry.HullMemoryAt==DateTime.MinValue,"inferred facts do not renew the half hour");
            var other=parse(20,"7-K5EL PilotOne");other.Channel="Other";
            ChannelIntel.ReconcileWithHistory(other,new[]{source}.ToList());Check(other.Hull=="","no memory leakage to another channel");
            var changed=parse(80,"7-K5EL PilotOne Sabre");var next=parse(110,"4-HWWF PilotOne");
            ChannelIntel.ReconcileWithHistory(next,new[]{source,changed}.ToList());
            Check(next.Hull==changed.Hull && next.Hull!=source.Hull,"new explicit hull supersedes earlier sighting");
            foreach(var group in new[]{"PilotOne, PilotTwo","PilotOne, PilotTwo, PilotThree","PilotOne, PilotTwo, PilotThree, PilotFour, PilotFive"}){
                var original=parse(0,"T-ZWA1* "+group+" Heron Sabre");
                var together=parse(1600,"4-HWWF "+String.Join(", ",group.Split(',').Reverse()));
                var alone=parse(1700,"7-K5EL PilotTwo");
                ChannelIntel.ReconcileWithHistory(together,new[]{original}.ToList());
                ChannelIntel.ReconcileWithHistory(alone,new[]{original}.ToList());
                Check(together.HullMemoryAt==start && together.Hull==original.Hull && alone.Hull=="","team fact cannot be assigned to one pilot: "+group);
                if(group.Contains("PilotFive")){
                    var replaced=parse(1601,"4-HWWF "+group.Replace("PilotFive","PilotSix"));
                    ChannelIntel.ReconcileWithHistory(replaced,new[]{original}.ToList());
                    Check(replaced.Hull=="","match the full group, not just the four visible IDs");
                }
            }
            var known=parse(0,"T-ZWA1* PilotOne Heron, PilotTwo Sabre");var single=parse(800,"4-HWWF PilotOne");
            ChannelIntel.ReconcileWithHistory(single,new[]{known}.ToList());
            Check(single.Hull==source.Hull && single.HullMemoryAt==start,"explicit pairs remember separately");
            var folder=Directory.CreateDirectory("check/memory-channels").FullName;
            Func<int,string,string> line=(offset,text)=>"[ "+start.AddSeconds(offset).ToString("yyyy.MM.dd HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture)+" ] Lookout > "+text;
            File.WriteAllLines(Path.Combine(folder,"Fleet_20261217_000000.txt"),new[]{line(50,source.Text)}
                .Concat(Enumerable.Range(51,420).Select(i=>line(i,"loc status"))).Concat(new[]{line(1790,repeat.Text)}));
            File.WriteAllLines(Path.Combine(folder,"Scout_20261217_000000.txt"),new[]{line(1791,repeat.Text)});
            var book=new LogBook(atlas);book.Update(folder,"Fleet\r\nScout");
            Check(book.Intel.Count==2 && book.Intel.Single(e=>e.Channel=="Fleet").Hull==source.Hull && book.Intel.Single(e=>e.Channel=="Scout").Hull=="","multiple channel logs retain separate facts past the 400-line display limit");
        }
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
            Check(ChannelIntel.PilotRow(remembered)=="[增] 赫卡特级（记忆）","enhanced tracked pilot shows remembered hull once");
            remembered.Hull="赫卡特级 / 寡妇级";remembered.HullMemoryAt=DateTime.MinValue;
            Check(ChannelIntel.PilotRow(remembered)=="[增] 赫卡特级 / 寡妇级","multi-hull row does not repeat components");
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
        static void VerifyChannelEvents(Universe atlas)
        {
            var book=new LogBook(atlas);
            var now=DateTime.UtcNow;
            string header="[ "+now.ToString("yyyy.MM.dd HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture)+" ] Vex Marlow > ";
            Func<string,Signal> parse=text=>book.Parse(header+text,"Observer",null,false);
            foreach(var word in new[]{"WH","wh","Wormhole","worm hole","虫洞","洞","有洞","4-HWWF WH","4-HWWF 有洞"}){
                var s=parse(word);
                Check(s.Wormhole && s.Kind=="虫洞" && s.Targets.Length==0 && s.Hull=="","wormhole activity without a false contact: "+word+" / "+s.Kind);
            }
            foreach(var word in new[]{"WH-JCA nv","WH-2EZ","NPL-WH","who","white","洞察","漏洞","频道公告 WH","https://example.com/WH"})
                Check(!parse(word).Wormhole,"not a wormhole: "+word);
            var live=parse("4-HWWF WH +2 nv");
            Check(live.Wormhole && live.Kind=="危险" && live.At==atlas.Find("4-HWWF"),"wormhole with explicit live sighting");
            var own=parse("Kill: Vex Marlow (Sabre)*");var other=parse("Loss: Kira Vale (Prospect)");
            Check(own.OwnLoss && own.KillReport && own.Victim=="Vex Marlow" && own.Hull=="" && own.Targets.Length==0,"sender's KM based on victim, not label");
            Check(!other.OwnLoss && other.KillReport && other.Kind=="战报" && other.At==null && other.Tint!=own.Tint,"forwarded loss remains ordinary");
            foreach(var text in new[]{"击毁：Vex Marlow（军刀级）","损失: VEX MARLOW","击杀: Other (Sabre) Loss: Vex Marlow (Raven)","<url=killReport:121:hash>Kill: Vex Marlow (Sabre)</url>"})
                Check(parse(text).OwnLoss,"localized, multiple or marked up kill: "+text);
            var link=parse("https://zkillboard.com/kill/123456/");
            Check(link.ReportKillId==123456 && link.KillReport && !link.OwnLoss && !parse("https://zkillboard.com/character/123456/").KillReport,"bare kill ID is not proof of victim");
            Check(!parse("Kill: WH (Sabre)").Wormhole && !parse("Kill: Horkkisen (Sabre)").SpecialWatch,"victim names cannot trigger special watches");
            string path=Directory.CreateDirectory("check/events").FullName;
            File.WriteAllLines(Path.Combine(path,"Fleet_20261217_000000.txt"),new[]{header+"WH",header+own.Text,header+other.Text,header+own.Text});
            File.WriteAllText(Path.Combine(path,"Elsewhere_20261217_000000.txt"),header+"虫洞\n");
            book.Update(path,"Fleet","unmatched-keyword");
            Check(book.Intel.Count==3 && book.Intel.All(s=>s.Channel=="Fleet"),"channel filter, keyword exceptions and deduplication");
            var settings=new Settings();var board=new Dashboard(settings,false,atlas);
            board.Tactical.ShowLog(book.Events,"test",book.Intel);
            Check(board.Tactical.Chart.Risk.Count==0 && board.History.Count==3 && board.History.Any(e=>e.Cause=="队友自损" && e.Level=="中档"),"all unique events recorded before sound queue drains, without map risk");
            board.NotifyChannelReports(book.Intel.Select(s=>s.Clone()),now.AddSeconds(2),3000);board.Tactical.UpdateOverlay(now.AddSeconds(3),5000);
            Check(board.History.Count==3 && board.History.Any(e=>e.Cause=="频道击毁" && e.Level=="轻提示") && board.History.Any(e=>e.Cause=="虫洞活动"),"queued sounds do not duplicate events");
            board.NotifyChannelReports(book.Intel.Select(s=>s.Clone()),now.AddSeconds(10),12000);
            board.NotifyChannelReports(new[]{link},now.AddMinutes(2),13000);
            Check(board.History.Count==3,"reparse and old reports stay silent");
            settings.ChannelSound=false;board.NotifyChannelReports(new[]{link},now,14000);
            settings.ChannelSound=true;board.NotifyChannelReports(new[]{link},now,15000);
            Check(board.History.Count==4,"channel mute keeps one event without late playback");
            var forwarded=parse("zkillboard.com/kill/123456/");
            board.NotifyChannelReports(new[]{forwarded},now.AddSeconds(1),21000);
            Check(board.History.Count==4,"KM ID deduplicates different link forms");
            settings.ExcludedMuteAll=true;board.NotifyChannelReports(new[]{parse("4-HWWF WH")},now.AddSeconds(1),22000);
            Check(board.History.Count==4,"excluded systems suppress special channel notifications");
            board.Main.Get<Button>("Mute").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            board.NotifyChannelReports(new[]{parse("Wormhole")},now.AddSeconds(2),23000);
            Check(board.History.Count==5 && board.History[0].Cause=="虫洞活动","global mute keeps wormhole events");
            board.Main.Close();
        }
        static void VerifyColor(Universe atlas)
        {
            Check(atlas.Find("Zarzakh").Region=="雅斯纳·扎赫" && atlas.Find("Manifest").Region=="始源星域","CCP 20261211 region names");
            Check(ScreenReader.Ink(0xD98D00)==LinkInk.Entity && ScreenReader.Ink(0x6868E1)==LinkInk.Channel && ScreenReader.Ink(0xBBBBBB)==LinkInk.Plain,"screen ink samples");
            foreach(var file in new[]{"color-sample-fig1-amber.png","color-sample-fig2-indigo.png"}){
                string path=Path.Combine(".agents/collab/research",file);
                if(!File.Exists(path))continue;
                using(var b=new Bitmap(path)){
                    var pixels=Enumerable.Range(0,b.Width*b.Height).Select(i=>b.GetPixel(i%b.Width,i/b.Width).ToArgb()).ToArray();
                    Check(ScreenReader.Vote(pixels,b.Width,0,0,b.Width,b.Height)==(file.Contains("amber")?LinkInk.Entity:LinkInk.Channel),"real chat sample "+file);
                }
            }
            using(var sheet=new Bitmap(430,58,PixelFormat.Format32bppRgb))
            using(var font=new Font("Segoe UI",21,System.Drawing.FontStyle.Regular,GraphicsUnit.Pixel))
            using(var amber=new SolidBrush(Color.FromArgb(217,141,0)))
            using(var blue=new SolidBrush(Color.FromArgb(104,104,225))){
                using(var g=Graphics.FromImage(sheet)){
                    g.Clear(Color.FromArgb(15,16,18));
                    g.DrawString("Fleet",font,blue,8,12);g.DrawString("Jita",font,amber,76,12);
                    g.DrawString("Vexor Navy Issue",font,amber,126,12);g.DrawString("nv",font,Brushes.White,307,12);
                }
                var ocr=new ScreenReader().ReadImage(sheet,null);
                var sample=new Signal{Text="Fleet Jita Vexor Navy Issue nv",Pilot="Scout"};
                Signal parsed;
                Check(ocr.Rows.Any(row=>row.Any(w=>w.Ink==LinkInk.Channel) && row.Any(w=>w.Ink==LinkInk.Entity)),"WinRT returns both link colors in a synthetic chat row");
                Check(ocr.Match(atlas,new[]{sample},new string[0]).TryGetValue(sample,out parsed) && parsed.At==atlas.Find("Jita") && parsed.Hull=="狂怒者级海军型" && !parsed.Tags.Contains("集结"),"WinRT chat image to file-backed intel");
            }
            var frame=new ScreenFrame();
            Func<string,ScreenWord> gold=s=>new ScreenWord(s,LinkInk.Entity);
            var directionLog=new Signal{Text="Bink Wang hound, went FH-",Pilot="D3STINYM",Time=frame.At,Channel="wc.Vale"};
            var wrapped=new ScreenFrame();
            wrapped.Rows.Add(new[]{gold("Bink"),gold("Wang"),new ScreenWord("hound, went",LinkInk.Plain)});
            wrapped.Rows.Add(new[]{new ScreenWord("FH-",LinkInk.Plain)});
            wrapped.Rows.Add(new[]{new ScreenWord(directionLog.Text,LinkInk.Plain)});
            var sourceImage=Environment.GetEnvironmentVariable("VIT_CHAT_FIXTURE");
            if(!String.IsNullOrEmpty(sourceImage))using(var image=new Bitmap(sourceImage)){
                var real=new ScreenReader().ReadImage(image,null);
                foreach(var line in real.Rows)Console.WriteLine(String.Join(" ",line.Select(w=>w.Text+":"+w.Ink)));
                Check(real.Match(atlas,new[]{directionLog},new string[0]).Values.Single().Targets.SequenceEqual(new[]{"Bink Wang"}),"actual wrapped chat screenshot");
            }
            var amberReport=wrapped.Match(atlas,new[]{directionLog},new string[0])[directionLog];
            var mixed=new ScreenFrame();
            var chatter=new Signal{Text="T-ZWA1 Fake Guy +3 Black Meow Cat Sabre",Pilot="Scout",Time=frame.At,Channel="wc.Vale"};
            mixed.Rows.Add(new[]{new ScreenWord("T-ZWA1 Fake Guy +3",LinkInk.Plain),gold("B1ack"),gold("Meow")});
            mixed.Rows.Add(new[]{gold("Cat"),new ScreenWord("Sabre",LinkInk.Plain)});
            var goldOnly=mixed.Match(atlas,new[]{chatter},new[]{"Fake Guy","Fake Guy Sabre"})[chatter];
            Check(goldOnly.Targets.SequenceEqual(new[]{"Black Meow Cat"}) && goldOnly.At==atlas.Find("T-ZWA1") && goldOnly.Quantity=="+3" && Ships.HasInterdictor(goldOnly.Hull),"wrapped amber ID wins over white known pilot while preserving white facts");
            var whitePrior=new Signal{At=goldOnly.At,Kind="危险",Targets=new[]{"Fake Guy"},Pilot="Scout",Time=frame.At.AddSeconds(-1),Channel="wc.Vale",Text="T-ZWA1 Fake Guy nv"};
            ChannelIntel.Context(goldOnly,new[]{whitePrior}.ToList(),atlas);
            ChannelIntel.ReconcileWithHistory(goldOnly,new[]{whitePrior}.ToList());
            Check(goldOnly.Targets.SequenceEqual(new[]{"Black Meow Cat"}),"previous roster cannot contaminate amber report");
            Check(amberReport.Colored && amberReport.Targets.SequenceEqual(new[]{"Bink Wang"}) && amberReport.Hull=="猎犬级" && amberReport.PlainWords.Contains("went"),"only yellow pilot survives wrapped direction and white OCR retry");
            var clipped=new ScreenFrame();
            clipped.Rows.Add(new[]{new ScreenWord("D3STlNYM",LinkInk.Plain),gold("Bink"),gold("Wang"),new ScreenWord("hound, went",LinkInk.Plain)});
            var duplicate=directionLog.Clone();
            Check(clipped.Match(atlas,new[]{directionLog,duplicate},new string[0]).Count==2,"dropped continuation matches same event across clients");
            duplicate.Text="Bink Wang hound, went X-";
            Check(clipped.Match(atlas,new[]{directionLog,duplicate},new string[0]).Count==0,"ambiguous dropped continuation is not guessed");
            var earlierReport=new Signal{Text="H-5GUI* Other Pilot +3 Sabre",Time=frame.At.AddSeconds(-12),Pilot=directionLog.Pilot,Channel=directionLog.Channel};
            ChannelIntel.Analyze(atlas,earlierReport,false,null,new string[0]);
            ChannelIntel.Context(amberReport,new[]{earlierReport}.ToList(),atlas);
            var named=IntelFrame.Build(new[]{earlierReport,amberReport},frame.At,75,true).Watches.Single();
            Check(named.Name=="Bink Wang" && named.Latest.SpecialTag=="前往 FH-TTC" && named.Latest.At==atlas.Find("H-5GUI"),"amber departure does not inherit the previous fleet");
            var data=new Signal{Text="wc.Vale+Tribute T-ZWA1* Vex Marlow Kira Vale Vexor Navy Issue +2 nv",Time=frame.At,Channel="wc.Vale",Pilot="Scout"};
            frame.Rows.Add(new[]{gold("Scout"),new ScreenWord("wc.Vale+Tribute",LinkInk.Channel),gold("T-ZWA1"),gold("Vex"),gold("Marlow"),
                new ScreenWord("Kira",LinkInk.Entity,true),gold("Vale"),gold("Vexor"),gold("Navy"),gold("Issue"),new ScreenWord("+2 nv",LinkInk.Plain)});
            var match=frame.Match(atlas,new[]{data},new string[0])[data];
            Check(match.Colored && match.Brief.StartsWith("[增] ") && !match.Brief.Contains("色标") && match.At==atlas.Find("T-ZWA1") && match.Hull=="狂怒者级海军型" && match.Quantity=="+2" && match.Kind=="危险","color: mixed links, Chinese ship and enhanced label");
            Check(match.Targets.SequenceEqual(new[]{"Vex Marlow","Kira Vale"}) && match.Text==data.Text,"color: pilot spaces, surname and channel masking");
            // #6: When enhanced recognition is enabled, plain log text never extracts pilot IDs.
            var logOnly=new Signal{Text="T-ZWA1* Vex Marlow nv",Time=frame.At,Channel="wc.Vale",Pilot="Scout"};
            ChannelIntel.Analyze(atlas,logOnly,false,null,new string[0],null,null,true);
            Check(logOnly.Kind=="危险" && logOnly.At==atlas.Find("T-ZWA1") && logOnly.Targets.Length==0,"enhanced mode disables plain-log pilot ID extraction");
            // 2.4.3: Explicit white-text exclusion in both mixed and pure-white OCR rows.
            var mixedWhite=new Signal{Text="T-ZWA1* Vex Marlow Fake Guy x3 camping",Time=frame.At,Channel="wc.Vale",Pilot="Scout"};
            var wf=new ScreenFrame();
            wf.Rows.Add(new[]{gold("T-ZWA1*"),gold("Vex"),gold("Marlow"),new ScreenWord("Fake",LinkInk.Plain,true),new ScreenWord("Guy",LinkInk.Plain),new ScreenWord("x3",LinkInk.Plain),new ScreenWord("camping",LinkInk.Plain)});
            var mixedRes=wf.Match(atlas,new[]{mixedWhite},new string[0])[mixedWhite];
            Check(mixedRes.Colored && mixedRes.Targets.SequenceEqual(new[]{"Vex Marlow"}) && mixedRes.PlainWords.Contains("Fake") && mixedRes.PlainWords.Contains("Guy"),"enhanced white words excluded while amber pilot kept");
            Check(mixedRes.Quantity=="3","plain multiplier counts alongside an amber pilot link");
            var pureWhite=new Signal{Text="T-ZWA1 Fake Pilot Sabre",Time=frame.At,Channel="wc.Vale",Pilot="Scout"};
            wf.Rows.Clear();
            wf.Rows.Add(new[]{new ScreenWord("T-ZWA1",LinkInk.Plain),new ScreenWord("Fake",LinkInk.Plain),new ScreenWord("Pilot",LinkInk.Plain),new ScreenWord("Sabre",LinkInk.Plain)});
            var pureRes=wf.Match(atlas,new[]{pureWhite},new string[0])[pureWhite];
            Check(pureRes.Colored && pureRes.At==atlas.Find("T-ZWA1") && pureRes.Hull=="剑齿虎级" && pureRes.Targets.Length==0,"pure white OCR line keeps system and ship but excludes white text as pilot ID");
            // 2.4.3-beta.2: OCR confusable matching (L/1, O/0) + spaced ID preservation + suspected dropper ID display.
            var fuzzySig=new Signal{Text="L-VXTK* Black Meow Cat nv",Time=frame.At,Channel="wc.Vale",Pilot="Scout"};
            wf.Rows.Clear();
            wf.Rows.Add(new[]{gold("1-VXTK*"),gold("Black"),gold("Meow"),gold("Cat"),new ScreenWord("nv",LinkInk.Plain)});
            var fuzzyRes=wf.Match(atlas,new[]{fuzzySig},new string[0])[fuzzySig];
            Check(fuzzyRes.Colored && fuzzyRes.At==atlas.Find("L-VXTK") && fuzzyRes.Targets.SequenceEqual(new[]{"Black Meow Cat"}),"OCR confusable L/1 still matches color row and preserves 3-word spaced ID");
            // Rewritten system/ship/spaced-ID parser checks (noise words inside names, unlinked surname Vale, 4-word names, underscore, suspected dropper ID).
            Func<string,Signal> quickParse=txt=>{var s=new Signal{Text=txt,Time=frame.At,Channel="wc.Vale",Pilot="Scout"};ChannelIntel.Analyze(atlas,s,false,null,new string[0]);return s;};
            var dropOnly=quickParse("Black Meow Cat Manticore");
            Check(dropOnly.Kind=="危险" && dropOnly.Targets.SequenceEqual(new[]{"Black Meow Cat"}) && dropOnly.Hull=="蝎尾怪级" && dropOnly.WatchReason=="隐轰" && dropOnly.Summary.Contains("Black Meow Cat"),"suspected dropper without system still keeps spaced ID in Targets and Summary");
            var locFollow=quickParse("L-VXTK Black Meow Cat nv");locFollow.Time=frame.At.AddSeconds(20);
            ChannelIntel.ReconcileWithHistory(locFollow,new[]{dropOnly}.ToList());
            Check(locFollow.At==atlas.Find("L-VXTK") && locFollow.Targets.SequenceEqual(new[]{"Black Meow Cat"}) && locFollow.Hull=="蝎尾怪级" && locFollow.WatchReason=="隐轰","subsequent system report carries forward earlier unlocated suspected-dropper hull and ID");
            Check(quickParse("L-VXTK Black Out nv").Targets.SequenceEqual(new[]{"Black Out"}),"capitalized noise word Out preserved inside spaced ID");
            var reaper=quickParse("L-VXTK The Reaper Manti");
            Check(reaper.Targets.SequenceEqual(new[]{"The Reaper"}) && reaper.Hull=="蝎尾怪级" && reaper.WatchReason=="隐轰","leading The preserved inside spaced ID and Manti abbreviation recognized");
            Check(quickParse("L-VXTK John In Space going north").Targets.SequenceEqual(new[]{"John In Space"}),"middle In preserved and trailing lowercase prose trimmed");
            var noStarVale=quickParse("L-VXTK Kira Vale Sabre");
            Check(noStarVale.At==atlas.Find("L-VXTK") && noStarVale.Targets.SequenceEqual(new[]{"Kira Vale"}) && noStarVale.Hull=="剑齿虎级","unlinked dashed system L-VXTK does not let surname Vale trigger multi-system drop");
            Check(quickParse("L-VXTK Dark_Knight 蝎尾怪").Targets.SequenceEqual(new[]{"Dark_Knight"}),"underscore ID and stripped-grade Chinese ship name recognized");
            Check(quickParse("L-VXTK Sir John Von Doom nv").Targets.SequenceEqual(new[]{"Sir John Von Doom"}),"4-word spaced pilot ID recognized");
            var knownPair=new Signal{Text="L-VXTK 2 Vex Marlow Kira Vale nv",Time=frame.At,Channel="wc.Vale",Pilot="Scout"};
            ChannelIntel.Analyze(atlas,knownPair,false,null,new string[0],null,null,false,null,new System.Collections.Generic.HashSet<string>(new[]{"Vex Marlow","Kira Vale"},StringComparer.OrdinalIgnoreCase));
            Check(knownPair.Targets.SequenceEqual(new[]{"Vex Marlow","Kira Vale"}),"known spaced pilots split accurately even under multi-count");
            Check(frame.Match(atlas,new[]{data,new Signal{Text=data.Text,Pilot="Other"}},new string[0]).Count==0,"color: ambiguous rows ignored");
            Check(frame.Match(atlas,new[]{data},new[]{"forbidden"}).Count==0,"color: keyword filters respected");
            frame.Rows[0][0]=gold("Other");
            Check(frame.Match(atlas,new[]{data},new string[0]).Count==0,"color: wrong speaker cannot match a suffix");
            frame.Rows[0][0]=gold("Scout");frame.Rows[0][5]=gold("Kira");
            Check(frame.Match(atlas,new[]{data},new string[0])[data].Targets.Length==0,"color: do not guess four unknown words");
            var senders=new[]{data,new Signal{Pilot="Vex Marlow",Text="Hello"}};
            var split=frame.Match(atlas,senders,new string[0],new[]{"Kira Vale"})[data];
            Check(split.Targets.SequenceEqual(new[]{"Vex Marlow","Kira Vale"}),"color: adjacent names from local context only");
            Check(frame.Match(atlas,senders,new string[0],new[]{"Kira Vale","Vex","Marlow"})[data].Targets.Length==0,"color: reject competing name splits");
            frame.Rows.Clear();frame.Rows.Add(new[]{gold("T-ZWA1"),gold("掘金者级")});data.Text="T-ZWA1* 掘金者级";
            Check(frame.Match(atlas,new[]{data},new string[0])[data].Hull=="掘金者级","color: bilingual hull");
            frame.Rows.Clear();frame.Rows.Add(new[]{gold("Kill: Vex Marlow (Sabre)")});data.Text="Kill: Vex Marlow (Sabre)";
            Check(frame.Match(atlas,new[]{data},new string[0])[data].Kind=="战报","color: kill is not an active sighting");
            frame.Rows.Clear();frame.Rows.Add(new[]{gold("T-ZWA1* Kill: Vex Marlow (Sabre)"),new ScreenWord("nv",LinkInk.Plain)});
            data.Text="T-ZWA1* Kill: Vex Marlow (Sabre) nv";var live=frame.Match(atlas,new[]{data},new string[0])[data];
            Check(live.Kind=="危险" && live.At==atlas.Find("T-ZWA1") && live.Targets.Length==0 && live.Hull=="","color: explicit live sighting excludes kill victim and hull");
            frame.Rows.Clear();frame.Rows.Add(new[]{new ScreenWord("wc.Vale+Tribute",LinkInk.Channel)});data.Text="wc.Vale+Tribute";
            Check(frame.Match(atlas,new[]{data},new string[0])[data].At==null,"color: channel link cannot set location");
            var cfg=Settings.Parse("{\"LogZone\":{\"Device\":\"one\",\"Width\":320,\"Height\":180,\"Enabled\":false}}");
            Check(cfg.LogZone!=null && !cfg.LogZone.Enabled && cfg.Zones.Count==0 && Settings.Parse("{}").LogZone==null,"log area independent, opt-in, persisted");
            var dir=Directory.CreateDirectory("check/color-logs").FullName;
            var book=new LogBook(atlas);frame.Rows.Clear();
            string text="T-ZWA1* Vex Marlow Kira Vale Vexor Navy Issue +2 nv";
            foreach(var client in new[]{"111","222"})File.WriteAllText(Path.Combine(dir,"wc.Vale_20261215_010200_"+client+".txt"),
                "[ "+frame.At.ToString("yyyy.MM.dd HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture)+" ] Scout > "+text+"\r\n",System.Text.Encoding.Unicode);
            frame.Rows.Add(new[]{gold("T-ZWA1* Vex Marlow"),new ScreenWord("Kira Vale",LinkInk.Entity,true),gold("Vexor Navy Issue"),new ScreenWord("+2 nv",LinkInk.Plain)});
            book.Update(dir,"wc.Vale");book.Update(dir,"wc.Vale","",frame);
            Check(book.MatchedRows==1 && book.Intel.Single().Colored && book.Intel.Single().Targets.Length==2,"color: late frame reprocesses duplicate client files once");
            // When colorMode is enabled but frame doesn't match a log line (e.g. scrolled/covered), unmatched log line still preserves recognizable pilot IDs.
            File.WriteAllText(Path.Combine(dir,"wc.Vale_20261215_010200_333.txt"),
                "[ "+frame.At.AddSeconds(5).ToString("yyyy.MM.dd HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture)+" ] Scout > Black Meow Cat Manticore\r\n",System.Text.Encoding.Unicode);
            book.Update(dir,"wc.Vale","",null,null,true);
            Check(book.Intel.Any(x=>x.Targets.Contains("Black Meow Cat") && x.Hull=="蝎尾怪级" && x.WatchReason=="隐轰"),"colorMode enabled without OCR match still preserves suspected dropper ID from log");
            File.Delete(Path.Combine(dir,"wc.Vale_20261215_010200_333.txt"));
            book.Update(dir,"wc.Vale");Check(!book.Intel.Single().Colored && book.MatchedRows==0,"color: pause returns to unmodified text analysis");
        }
        static void VerifySso()
        {
            Func<byte[],string> encode=b=>Convert.ToBase64String(b).TrimEnd('=').Replace('+','-').Replace('/','_');
            Func<string,byte[]> bytes=System.Text.Encoding.UTF8.GetBytes;
            using(var rsa=new System.Security.Cryptography.RSACryptoServiceProvider(2048,new System.Security.Cryptography.CspParameters(24))){
                rsa.PersistKeyInCsp=false;
                var pub=rsa.ExportParameters(false);
                string keys="{\"keys\":[{\"kid\":\"test\",\"kty\":\"RSA\",\"alg\":\"RS256\",\"e\":\""+encode(pub.Exponent)+"\",\"n\":\""+encode(pub.Modulus)+"\"}]}";
                string claim="{\"iss\":\"https://login.eveonline.com\",\"aud\":[\"EVE Online\",\"app\"],\"exp\":4102444800,\"name\":\"Sample\",\"sub\":\"CHARACTER:EVE:123\",\"scp\":[\"search\",\"read\"]}";
                Func<string,string> sign=body=>{
                    var data=encode(bytes("{\"kid\":\"test\",\"alg\":\"RS256\"}"))+"."+encode(bytes(body));
                    return data+"."+encode(rsa.SignData(bytes(data),"SHA256"));
                };
                string jwt=sign(claim);
                Check((string)EsiLocation.VerifyIdentity(jwt,keys,"app","read search")["name"]=="Sample","SSO verified JWT and both scopes");
                foreach(var invalid in new[]{sign(claim.Replace("app","other")),sign(claim.Replace("read","location")),sign(claim.Replace("4102444800","1")),jwt.Substring(0,jwt.LastIndexOf('.')+1)+encode(new byte[256])}){
                    try{EsiLocation.VerifyIdentity(invalid,keys,"app","read search");Check(false,"accepted invalid token");}catch(FormatException){passed++;}
                }
            }
        }
        static Bitmap Sample(double scale,Color? background=null)
        {
            string[] pilots={"Azure Pilot","Fleet One","Green Light","No Standing","Neutral Two","War Target","Orange Sky","My Capsule"};
            Color[] tags={Color.FromArgb(29,91,192), Color.FromArgb(156,55,188), Color.FromArgb(38,158,82),
                Color.White,Color.Gray,Color.Red,Color.FromArgb(237,115,14),Color.Empty};
            var bmp=new Bitmap((int)(168*scale),(int)(8*21*scale+6),PixelFormat.Format32bppRgb);
            using(var graphics=Graphics.FromImage(bmp))
            using(var font=new Font("Segoe UI",(float)(13*scale),System.Drawing.FontStyle.Regular,GraphicsUnit.Pixel))
            {
                graphics.Clear(background??Color.FromArgb(19,26,38));
                graphics.TextRenderingHint=System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                for(int i=0;i<pilots.Length;i++){
                    int y=(int)((i*21+2)*scale);
                    if(!tags[i].IsEmpty)using(var b=new SolidBrush(tags[i]))
                    {
                        graphics.FillRectangle(b,2,y+(int)(3*scale),(int)(12*scale),(int)(12*scale));
                        graphics.DrawLine(Pens.White,(int)(4*scale),y+(int)(9*scale),(int)(10*scale),y+(int)(9*scale));
                    }
                    graphics.DrawString(pilots[i],font,Brushes.Gainsboro,(int)(18*scale),y);
                }
            }
            return bmp;
        }
        // Opt-in diagnostics for localized labels; do not report intentionally
        // ellipsized rows, scroll viewports or the mock game roster as errors.
        static readonly System.Collections.Generic.HashSet<string> uiWarnings=new System.Collections.Generic.HashSet<string>();
        static void InspectUi(DependencyObject node,string file)
        {
            var element=node as UIElement;
            if(element!=null && (element.Visibility!=Visibility.Visible || element is StackPanel && ((StackPanel)element).Name=="WithHeader"))return;
            var t=node as TextBlock;
            if(t!=null && t.ActualWidth>0 && t.TextTrimming==TextTrimming.None && t.TextWrapping==TextWrapping.NoWrap && !String.IsNullOrEmpty(t.Text)){
                var clip=System.Windows.Controls.Primitives.LayoutInformation.GetLayoutClip(t);
                if(clip!=null && (clip.Bounds.Width+2<t.ActualWidth || clip.Bounds.Height+2<t.ActualHeight) && uiWarnings.Add(t.Text))
                    Console.WriteLine("UI clip {0} {1:F0}x{2:F0}/{3:F0}x{4:F0}: {5}",file,t.ActualWidth,t.ActualHeight,clip.Bounds.Width,clip.Bounds.Height,t.Text.Substring(0,Math.Min(45,t.Text.Length)));
            }
            var visual=System.Windows.Media.VisualTreeHelper.GetChildrenCount(node);
            for(int i=0;i<visual;i++)InspectUi(System.Windows.Media.VisualTreeHelper.GetChild(node,i),file);
        }
        static void Render(Window w,string file)
        {
            var content=(FrameworkElement)w.Content;
            var size=new System.Windows.Size(w.Width-18,w.Height-40);
            content.Measure(size);content.Arrange(new Rect(size));content.UpdateLayout();
            if(Environment.GetEnvironmentVariable("VIT_UI_AUDIT")=="1")InspectUi(content,file);
            var bitmap=new RenderTargetBitmap((int)size.Width,(int)size.Height,96,96,System.Windows.Media.PixelFormats.Pbgra32);
            bitmap.Render(content);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
            using(var output=File.Create("check/"+file+".png"))png.Save(output);
        }
        // Export previews from a clean, disconnected chart, never from a user's dashboard.
        static void DiagramChecks(Universe atlas)
        {
            var chart=new StarChart(atlas);
            var hub=atlas.Find("4-HWWF");
            var size=new System.Windows.Size(1440,870);
            var names=new System.Collections.Generic.Dictionary<Star,Rect>();
            chart.NameDrawn=(star,box)=>names[star]=box;
            Check(StarChart.NameSize(12,2)>12 && StarChart.NameSize(14,20)==16,"bounded name zoom");
            Action<string> snapshot=name=>{
                names.Clear();
                chart.Measure(size);chart.Arrange(new Rect(size));chart.UpdateLayout();
                var bitmap=new RenderTargetBitmap((int)size.Width,(int)size.Height,96,96,System.Windows.Media.PixelFormats.Pbgra32);
                bitmap.Render(chart);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
                using(var output=File.Create("check/map-"+name+".png"))png.Save(output);
                if(!chart.Projecting && !chart.Regional)return;
                var visible=atlas.Stars.Values.Where(s=>chart.Projecting?chart.InProjection(s):s.Plotted && s.Region==hub.Region);
                var pts=visible.Select(chart.Project).ToArray();
                if(chart.Projecting){
                    if(chart.RegionCluster==2){
                        var fade=names.Keys.Where(a=>a.Region=="斐德").Select(chart.Project).ToArray();
                        Check(fade.Length==27 && fade.All(a=>fade.All(b=>a==b || (a-b).Length>55)),"Fade spread in both layouts: "+name);
                    }
                    Console.WriteLine(name+" names: "+names.Count+"/"+pts.Length+" gates: "+chart.DrawnGateCount+" missing: "+string.Join(",",visible.Except(names.Keys).Select(a=>a.Region+a.Name)));
                }
                Check((!chart.Projecting?names.Count>0:names.Count==pts.Length) && names.Values.All(r=>new Rect(size).Contains(r)) && !names.Values.Where((r,i)=>names.Values.Skip(i+1).Any(q=>q.IntersectsWith(r))).Any(),"in-bounds separate labels: "+name);
                if(!chart.InClusterView)
                    Check(names.All(k=>!k.Value.Contains(chart.Project(k.Key))) && visible.All(s=>chart.Closest(chart.Project(s))==s),"separate labels and point hit targets: "+name);
                else Check(names.All(k=>chart.Closest(new System.Windows.Point(k.Value.Left+2,k.Value.Top+k.Value.Height/2))==k.Key),"card hit targets: "+name);
                Check(pts.Length>0 && pts.All(p=>new Rect(size).Contains(p)) && pts.Distinct().Count()==pts.Length,"distinct in-bounds points: "+name);
                if(chart.Topology)Check(
                    pts.SelectMany((p,i)=>pts.Skip(i+1).Select(q=>(q-p).Length)).Min()>24,"diagram node clearance: "+name);
            };
            chart.Topology=true;chart.FitRegion(hub);snapshot("vale");
            chart.FitProjection(hub);snapshot("ring");
            var ringStars=atlas.Stars.Values.Where(chart.InProjection).ToArray();
            Check(ringStars.Length==199 && chart.DrawnGateCount==237,"classic ring projection and gates");
            Check(chart.DrawnGateCount>4 && chart.DrawnGateCount==ringStars.Sum(a=>a.Gates.Count(id=>id>a.Id && chart.ActiveSlots.ContainsKey(id))),"ring draws every internal gate without hover");
            Check(hub.Gates.Length==4 && hub.Gates.All(id=>(chart.Project(atlas.Stars[id])-chart.Project(hub)).Length>110),"four 4-H gates have room around the hub");
            Check(chart.ActiveSlots[hub.Id]==new System.Windows.Point() && chart.ActiveSlots.All(entry=>{
                var ly=hub.LightYears(atlas.Stars[entry.Key]);
                var radius=((System.Windows.Vector)entry.Value).Length;
                return (ly<=6)==(radius<=.68) && (ly<=8)==(radius<=.90);
            }),"all ring positions agree with CCP distance, including Triglavian systems");
            chart.FitCluster(3);snapshot("islands");var islandLayout=chart.ActiveSlots.ToArray();
            Check(!chart.ValeCaption.IsEmpty && chart.ValeCaption.Left>size.Width/2 && chart.ValeCaption.Top>size.Height*.85 && names.Values.All(r=>!r.IntersectsWith(chart.ValeCaption)),"Vale B title clear of cards");
            var lows=names.Keys.Where(a=>a.IsLowSec).ToArray();
            Check(lows.Length==11 && lows.All(a=>a.Gates.Any(id=>chart.ActiveSlots.ContainsKey(id) && (chart.Project(a)-chart.Project(atlas.Stars[id])).Length<190)),"lowsec near its own gate");
            Check(names.Count==267,"full core and low-sec labels");
            chart.FitCluster(1);snapshot("north");
            Check(chart.DrawnGateCount==317 && names.Where(k=>k.Key.Region=="特纳").Max(k=>k.Value.Bottom)<names.Where(k=>k.Key.Region!="特纳").Min(k=>k.Value.Top) &&
                names.Where(k=>k.Key.Region=="血脉").Max(k=>k.Value.Right)<names.Where(k=>k.Key.Region=="维纳尔").Min(k=>k.Value.Left),"north C wings");
            Check(names.Count==257 && chart.Zoom==1 && chart.Rally==atlas.Find("G06-8Y"),"entire north with its regional rally");
            chart.FitCluster(2);snapshot("west");
            Check(names.Count==180 && chart.DrawnGateCount==233 && chart.Rally==atlas.Find("X47L-Q"),"western topology and rally");
            Check(names.Where(k=>k.Key.Region=="德克廉").Max(k=>k.Value.Bottom)<names.Where(k=>k.Key.Region!="德克廉").Min(k=>k.Value.Top) &&
                names.Where(k=>k.Key.Region=="斐德").Max(k=>k.Value.Right)<names.Where(k=>k.Key.Region=="黑渊").Min(k=>k.Value.Left),"west A: Deklein across north, Fade to left of Pure Blind");
            chart.FocusLabels=true;chart.InvalidateVisual();snapshot("west-focus");
            Check(names.Count==180,"highlight preserves all western names");chart.FocusLabels=false;
            chart.Topology=false;chart.FitRegion(hub);snapshot("vale-2d");
            var vale=atlas.Stars.Values.Where(s=>s.Plotted && s.Region==hub.Region).ToArray();
            double x0=vale.Min(s=>s.X),y0=vale.Min(s=>s.Y),dx=vale.Max(s=>s.X)-x0,dy=vale.Max(s=>s.Y)-y0;
            Check(vale.All(s=>Math.Abs(chart.Project(s).X-54-(s.X-x0)/dx*(size.Width-108))<.001 &&
                Math.Abs(chart.Project(s).Y-39.5-(s.Y-y0)/dy*(size.Height-89))<.001),"regional CCP points use independent axis scales without relaxation");
            chart.FitCluster(3);Check(islandLayout.All(pair=>chart.ActiveSlots[pair.Key]==pair.Value),"core ignores regional layout preference");
            var group2d=atlas.Stars.Values.Where(chart.InProjection).ToArray();
            Func<string,double[]> axis=r=>group2d.Where(a=>a.Region==r).Select(a=>chart.ActiveSlots[a.Id].X).ToArray();
            Check(axis("特布特").Max()<axis("静寂谷").Min() && axis("静寂谷").Max()<axis("对舞之域").Min(),"Vale B columns");
            chart.FitCluster(1);snapshot("north-2d");
            chart.FitCluster(2);snapshot("west-2d");
            Check(names.Count==180,"all western 2D names including Fade");
            foreach(int mode in new[]{1,2,3}){
                var previous=new System.Collections.Generic.Dictionary<Star,System.Windows.Vector>();
                foreach(var anchor in new[]{new System.Windows.Point(460,370),new System.Windows.Point(600,470)}){
                    chart.FitCluster(mode);chart.Scale(1.85,anchor);names.Clear();chart.UpdateLayout();
                    new RenderTargetBitmap(1440,870,96,96,System.Windows.Media.PixelFormats.Pbgra32).Render(chart);
                    int shared=0,clipped=0;
                    foreach(var pair in names){
                        var offset=pair.Value.TopLeft-chart.Project(pair.Key);
                        if(previous.ContainsKey(pair.Key)){
                            shared++;Check((offset-previous[pair.Key]).Length<.01,"card clamped to viewport: "+pair.Key.Name);
                        }
                        previous[pair.Key]=offset;
                        var cut=Rect.Intersect(pair.Value,new Rect(size));
                        if(cut.Width>2 && cut.Height>2 && cut!=pair.Value){
                            clipped++;Check(chart.Closest(new System.Windows.Point(cut.Left+cut.Width/2,cut.Top+cut.Height/2))==pair.Key,"partial card clickable");
                        }
                    }
                    Check(names.Count>10 && clipped>0 && (anchor.X==460 || shared>10),"joint map zoom and crop "+mode);
                }
            }
            Check(atlas.Stars.Values.All(a=>a.ConstellationId>0 && !String.IsNullOrWhiteSpace(a.Constellation)),"SDE constellation coverage");
            chart.FocusStar(hub);Check(chart.Zoom<=226.21 && chart.Zoom>12,"nearby zoom reduced");
            snapshot("nearby");Check(chart.Closest(chart.Project(hub))==hub,"nearby selection uses real star position");
            chart.All();snapshot("world");
            Check(chart.Closest(chart.Project(hub))==hub && chart.Closest(chart.Project(atlas.Find("Jita")))==atlas.Find("Jita"),"world overview hits stars at projected positions");
            chart.Risk.Add(hub.Id);chart.Intel.Crowds.Add(hub.Id);chart.Intel.Valuable.Add(hub.Id);chart.Hits[hub.Id]=1;
            Check(chart.AtlasEvents(hub,false).Distinct().Count()==3 && chart.AtlasEvents(hub,true).Distinct().Count()==3,"simultaneous event diamonds in both themes");
            chart.InvalidateVisual();snapshot("world-events");
            Check(!chart.Projecting && !chart.Regional && chart.Selected==hub,"world overview retains selection");
        }
        static void CollectText(DependencyObject node,System.Text.StringBuilder output)
        {
            var label=node as TextBlock;
            if(label!=null)output.AppendLine(new System.Windows.Documents.TextRange(label.ContentStart,label.ContentEnd).Text);
            int count=System.Windows.Media.VisualTreeHelper.GetChildrenCount(node);
            for(int i=0;i<count;i++)CollectText(System.Windows.Media.VisualTreeHelper.GetChild(node,i),output);
        }
        static void HistoryChecks(Universe map)
        {
            var hork=map.Stars[ChannelIntel.HorkkisenId];
            var now=DateTime.UtcNow;
            var source=new[]{
                new Signal{Kind="危险",At=hork,Channel="a",Time=now.AddSeconds(-200),SpecialWatch=true,Quantity="7",Text="forming"},
                new Signal{Kind="危险",At=hork,Channel="b",Time=now.AddSeconds(-150),Targets=new[]{"Vex Marlow"},Text="Vex Marlow",Hull="Heron"},
                new Signal{Kind="安全",At=hork,Channel="b",Time=now.AddSeconds(-125),Text="clr"},
                new Signal{Kind="危险",Channel="b",Time=now.AddSeconds(-110),Targets=new[]{"Marlow"},Text="Marlow",WatchReason="probe"},
                new Signal{Kind="危险",At=hork,Channel="b",Time=now,Targets=new[]{"MARLOW"},Text="forming",SpecialWatch=true,Quantity="12"}
            };
            var expected=source.Last().Clone();
            ChannelIntel.ReconcileWithHistory(expected,source.Take(4).Select(e=>e.Clone()).ToList());
            var frame=IntelFrame.Build(source,now,180,true);
            var actual=frame.ActiveReports[hork.Id];
            Check(actual.Summary==expected.Summary && actual.SpecialTag==expected.SpecialTag && actual.SpecialTag.Contains("+5") &&
                actual.Targets.SequenceEqual(expected.Targets) && actual.Hull=="" && actual.WatchReason=="probe" && source.Last().WatchReason=="",
                "indexed history matches full scan across channel boundaries, 150s cutoff, clear, pilot clue and Horkkisen delta");
        }
        static void QuietPeriodChecks(Universe map)
        {
            var start=new DateTime(2026,12,18,12,0,0,DateTimeKind.Utc);
            var center=map.Find("4-HWWF");var hops=map.Distances(center);
            Func<int,int,Signal> hostile=(distance,seconds)=>new Signal{
                At=map.Stars[hops.First(x=>x.Value==distance).Key],Kind="危险",Channel="other",Text="+1",Time=start.AddSeconds(seconds)};
            var clear=new Signal{At=center,Kind="安全",Channel="home",Text="4-HWWF clr",Time=start};
            Func<int,Signal[],IntelFrame> at=(seconds,events)=>IntelFrame.Build(events,start.AddSeconds(seconds),10,false,15,30);
            Check(at(119,new[]{clear}).Missing.Contains(center.Id) && at(120,new[]{clear}).SafeConfirmed[center.Id].SafeAt==start.AddSeconds(120),"departure needs exactly 120 seconds without reports");
            var unknown=clear.Clone();unknown.Text="4-HWWF safe";
            Check(at(120,new[]{unknown}).Missing.Contains(center.Id) && at(180,new[]{unknown}).SafeConfirmed.ContainsKey(center.Id),"unknown departure keeps the longer wait");
            for(int d=0;d<=4;d++){
                var reports=new[]{clear,hostile(d,-20)};
                Check(at(159,reports).Missing.Contains(center.Id) && at(160,reports).SafeConfirmed[center.Id].SafeAt==start.AddSeconds(160),"pre-clear threat survives marker expiry at hop "+d);
            }
            var chain=new[]{hostile(3,230),clear,hostile(1,60),hostile(2,30)};
            Check(at(239,chain).Missing.Contains(center.Id) && at(409,chain).Missing.Contains(center.Id) && at(410,chain).SafeConfirmed[center.Id].SafeAt==start.AddSeconds(410),"overlapping warnings across channels extend quiet period from the last report");
            var outside=hostile(5,119);outside.At=map.Stars[hops.First(x=>x.Value==5 && map.Stars[x.Key].ConstellationId!=center.ConstellationId).Key];
            Check(at(120,new[]{clear,outside,hostile(3,121)}).SafeConfirmed.ContainsKey(center.Id),"outside four jumps and constellation does not block");
            var far=map.Stars.Values.First(s=>s.ConstellationMembers.Any(id=>!s.Gates.Contains(id) && !s.CovertArea().Contains(id) && !map.Stars[id].Gates.Any(n=>s.CovertArea().Contains(n))));
            var sibling=map.Stars[far.ConstellationMembers.First(id=>!far.CovertArea().Contains(id) && !map.Stars[id].Gates.Any(n=>far.CovertArea().Contains(n)))];
            var distantClear=clear.Clone();distantClear.At=far;var distantThreat=hostile(1,119);distantThreat.At=sibling;
            Check(at(120,new[]{distantClear,distantThreat}).Missing.Contains(far.Id),"same constellation beyond 4 gates still blocks");
            Check(at(120,new[]{clear,hostile(3,120)}).Missing.Contains(center.Id),"report exactly at release time prevents premature clear");
            Check(!at(320,new[]{clear,hostile(2,140)}).SafeConfirmed.ContainsKey(center.Id),"old departure cannot announce twice");
            var returned=at(230,new[]{clear,hostile(0,50)});
            Check(!returned.Missing.Contains(center.Id) && !returned.SafeConfirmed.ContainsKey(center.Id),"local hostile cancels departure even after marker fades");
            Check(!IntelFrame.Build(new[]{clear},start.AddSeconds(120),75,true,extraHistory:new[]{hostile(2,-10)}).SafeConfirmed.ContainsKey(center.Id),"overflow retains threats for quiet period");
            var wormhole=hostile(3,80);wormhole.Kind="虫洞";wormhole.Wormhole=true;
            var km=hostile(1,90);km.Kind="战报";km.KillReport=true;
            Check(at(120,new[]{clear,wormhole}).MissingReports[center.Id].SafeAt==start.AddSeconds(260),"located wormhole delays all-clear");
            Check(at(120,new[]{clear,km}).MissingReports[center.Id].SafeAt==start.AddSeconds(270),"located kill report delays all-clear");
            var local=hostile(0,100);local.Kind="预警";
            var held=IntelFrame.Build(new[]{clear},start.AddSeconds(120),75,true,extraHistory:new[]{local});
            Check(held.MissingReports[center.Id].SafeAt==start.AddSeconds(280) && held.Risk.Count==0,"local observation extends quiet window without a fake channel report");
            var after=IntelFrame.Build(new[]{clear},start.AddSeconds(280),75,true,extraHistory:new[]{local});
            Check(after.SafeConfirmed.ContainsKey(center.Id),"recovery after full local warning cooldown");
        }
        const string ExpectedSupport="请给游戏ID：Meow Star Technology转账ISK，有任何问题请邮件Meow Star Technology";
        static void WelcomeChecks(Dashboard board,Settings settings)
        {
            Check(!settings.FirstRunSeen && !Settings.Parse("{}").FirstRunSeen,"welcome defaults off for new and upgraded settings");
            var pending=new Settings();
            pending.Zones.Add(new Zone{Device="one",Width=168,Height=174});
            var blocked=new Dashboard(pending,true,board.Tactical.Map);
            int captures=0;
            Func<Zone,Bitmap> capture=z=>{captures++;return Sample(1);};
            blocked.CreateWelcomeDialog().Close();
            blocked.Tactical.StartServices();
            blocked.StartOnce(capture);blocked.Poll(capture);
            Check(!pending.FirstRunSeen && !blocked.Main.IsEnabled && !blocked.Tactical.ServicesRunning && captures==0,"dismissal does not accept or permit background services or capture");
            pending.FirstRunSeen=true;blocked.Poll(capture);
            Check(captures==0 && !pending.LocalRiskAccepted,"welcome is not permission for local monitoring");
            pending.FirstRunSeen=false;
            blocked.Main.Close();
            Check(LocalRiskDialog.Remaining(0)==5 && LocalRiskDialog.Remaining(4999)==1 && LocalRiskDialog.Remaining(5000)==0,"each confirmation requires a full five seconds");
            string asks="";
            Check(!LocalRiskDialog.ConfirmBoth(n=>{asks+=n;return false;}) && asks=="1","cancel first step");
            Check(!LocalRiskDialog.ConfirmBoth(n=>n==1) && LocalRiskDialog.ConfirmBoth(n=>true),"cancel second step or explicitly agree twice");
            foreach(int step in new[]{1,2}){
                var warning=new LocalRiskDialog(board.Main,step){Height=408};
                Render(warning,"local-risk-"+step);
                Check(!warning.Accept.IsEnabled && warning.Accept.Content.ToString().Contains("5 秒") && warning.Title.Contains(step+" / 2"),"warning starts locked: "+step);
                warning.Close();
            }
            var guide=board.CreateWelcomeDialog();
            Check(!guide.Get<Button>("AcceptWelcome").IsEnabled && guide.Get<Button>("AcceptWelcome").Content.ToString().Contains("5 秒"),"single welcome countdown");
            guide.Get<Button>("AcceptWelcome").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(!settings.FirstRunSeen,"welcome cannot be bypassed by early activation");
            var book=new ManualWindow(board.Main);
            Check(board.Main.Get<Button>("OpenManual")!=null && book.Contents.Items.Count>=20,"embedded offline module index");
            book.Search.Text="CYNO";Check(book.Contents.Items.Count>0 && book.Contents.Items.Count<20,"search manual");
            book.Search.Clear();Render(book,"manual");book.Close();
            Check(guide.Get<Image>("WelcomeLogo").Source!=null && guide.Get<TextBlock>("WelcomeVersion").Text=="2.8.0.3" && Updater.CurrentVersion=="2.8.0.3","welcome branding and release version");
            Check(guide.Get<TextBlock>("WelcomeAuthor").Text=="冬玥喵" && guide.Get<TextBlock>("WelcomeGameId").Text=="black meow cat","welcome author and game ID");
            Check(guide.Get<Button>("WelcomeSmtLink")!=null && guide.Get<Button>("WelcomePolicyLink")!=null && guide.Get<Button>("AcceptWelcome")!=null,"welcome links and acceptance");
            Render(guide,"first-run");
            var output=new System.Text.StringBuilder();
            CollectText((DependencyObject)guide.Content,output);
            string text=output.ToString();
            foreach(string phrase in new[]{"账号合规与风险提示","自行评估并承担账号使用风险","本工具选区截图只在内存中处理，不保存或上传。","角色查询和威胁分析仅提交上面列出的名字或角色 ID。",
                "使用 ESI 定位时，角色名与角色 ID、手填星系名、框选坐标和 Client ID 可能写入配置，刷新令牌由当前 Windows 用户的 DPAPI 加密后保存。",
                "LocalThreat","可分享","GitHub","跳桥授权","请不要分享配置文件。","没有游戏内存读取、缓存抓取、自动按键或持续剪贴板监听。","SMT"})
                Check(text.Contains(phrase),"welcome disclosure: "+phrase);
            guide.Get<Button>("AcceptWelcome").IsEnabled=true;
            guide.Get<Button>("AcceptWelcome").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(settings.FirstRunSeen && Settings.Parse(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(settings)).FirstRunSeen,"welcome acceptance persists");
            Check(board.SetLocalPreview(true,n=>true),"test board enables local scans explicitly");
            Check(!settings.NeedsUpdateNotice() && !new Settings().NeedsUpdateNotice(),"fresh installs see only the welcome guide");
            var old=Settings.Parse("{\"FirstRunSeen\":true,\"Sidebar\":372}");
            Check(old.NeedsUpdateNotice() && old.Sidebar==408 && Settings.Parse("{\"Sidebar\":389}").Sidebar==389,"migrate only old sidebar default and show notes to existing users");
            Check(Settings.Parse("{\"LastSeenVersion\":\"2.7.1.3\",\"Sidebar\":372}").Sidebar==372,"manual resize back to 372 survives restart");
            var upgraded=new Dashboard(old,false,board.Tactical.Map);int displayed=0;
            Action<Window> show=win=>{
                displayed++;Render(win,"changes");
                var panel=(DockPanel)((Border)win.Content).Child;
                Check(panel.Children.OfType<ScrollViewer>().Single().ScrollableHeight<1,"all changes, contact and risk fit at default size");
                var body=new System.Text.StringBuilder();CollectText((DependencyObject)win.Content,body);
                Check((string)win.Tag==Updater.CurrentVersion && body.ToString().Contains(Updater.CurrentVersion),"release guide must match this build");
                foreach(string phrase in new[]{ExpectedSupport,"小队","普通预警","事件记录","投子清单","账号风险"})Check(body.ToString().Contains(phrase),"update guide: "+phrase);
                win.Get<Button>("CloseChanges").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            };
            upgraded.ShowChangesOnce(show);upgraded.ShowChangesOnce(show);
            Check(displayed==1 && !Settings.Parse(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(old)).NeedsUpdateNotice(),"update notice persists and never repeats on restart");
            old.LastSeenVersion="2.7.1.1";Check(old.NeedsUpdateNotice(),"new version re-arms notice");
            old.LastSeenVersion="9.0.0";Check(!old.NeedsUpdateNotice(),"no notice on rollback");
            upgraded.Main.Close();
            bool reopened=false;
            var about=Dashboard.CreateAbout(board.Main,null,delegate{reopened=true;});
            about.Get<Button>("OpenWelcome").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(reopened,"About opens guide callback");
            about.Close();
        }
        static void RenderPanel(Window window,string file)
        {
            var panel=window.Get<Border>("IntelPanel");
            ((FrameworkElement)window.Content).UpdateLayout();
            var bitmap=new RenderTargetBitmap((int)panel.ActualWidth,(int)panel.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);
            bitmap.Render(panel);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
            using(var output=File.Create("check/"+file+".png"))png.Save(output);
        }
        static void GuardChecks()
        {
            var zone=new Zone{X=-1520,Y=30,Width=186,Height=445,NameStart=20};
            var a=new IntPtr(21);var b=new IntPtr(29);
            Check(WindowGuard.VisibleRoot(zone,(x,y)=>a,p=>p==a)==a,"unfocused game on a negative-coordinate monitor");
            Check(WindowGuard.VisibleRoot(zone,(x,y)=>b,p=>p==a)==IntPtr.Zero,"another app covers all of roster");
            Check(WindowGuard.VisibleRoot(zone,(x,y)=>x<-1470 && y>128 && y<202?b:a,p=>p==a)==IntPtr.Zero,"partial obstruction");
            var window=new WindowGuard();
            Check(!window.Settling(0,false)&&window.Settling(100,true)&&window.Settling(899,false)&&!window.Settling(900,false),"switch cooldown");
            var delay=new LocalDelay();
            Check(!delay.Tick(1,0)&&!delay.Tick(1,550)&&!delay.Tick(1,1100)&&!delay.Tick(1,1650)&&!delay.Tick(1,2199)&&delay.Audible==0,"transient local silent");
            Check(delay.Tick(1,2200)&&delay.Audible==1,"continuous local confirmed");
            Check(!delay.Tick(5,2750)&&delay.Audible==1&&!delay.Tick(1,3300)&&delay.Audible==1,"ignore transient count spike");
            Check(!delay.Tick(0,3850)&&delay.Audible==0,"disappears before repeat");
            delay.Tick(1,4400);delay.Tick(1,4950);delay.Tick(1,5500);delay.Reset();
            Check(!delay.Tick(1,6600)&&delay.Audible==0,"interruption cancels pending tone");
            Check(!delay.Tick(2,9000)&&delay.Audible==0,"stalled capture never fills delay");
            Check(!delay.Tick(2,9550)&&!delay.Tick(2,10100)&&!delay.Tick(2,10650)&&delay.Tick(2,11200),"resumes after continuous clean reads");
            var guard=new RosterGuard();
            using(var bmp=Sample(1)){
                var scan=Reader.Scan(bmp,zone);
                Check(guard.Inspect(zone,scan)==null,"headerless roster still works");
                scan.Rows.RemoveAt(3);
                Check(guard.Inspect(zone,scan)!=null,"missing row rejects partial in-game obstruction");
                scan=Reader.Scan(bmp,zone);scan.Rows[0].Kind=Relation.Self;
                Check(guard.Inspect(zone,scan)!=null,"covered tag column");
                zone.HasHeader=true;
                Check(guard.Inspect(zone,Reader.Scan(bmp,zone))!=null,"calibrated person icon missing");
            }
        }
        static void DeleteChecks()
        {
            var cfg=new Settings();
            var board=new Dashboard(cfg,false);
            var w=board.Main;
            w.Width=1618;w.Height=960;
            Action<string> click=name=>w.Get<Button>(name).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(!w.Get<Button>("DeleteZones").IsEnabled,"empty delete disabled");
            var columns=w.Get<Grid>("Modules").ColumnDefinitions;
            var testLayout=new Settings{Sidebar=900,LookupWidth=100,FeedShare=80,RosterHeight=480};
            var custom=new Dashboard(testLayout,false);
            Check(testLayout.Sidebar==476 && testLayout.LookupWidth==374 && testLayout.FeedShare==70 && testLayout.RosterHeight==425,"limits protect map and lists");
            custom.Main.Get<Button>("ResetLayout").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(testLayout.Sidebar==408 && testLayout.LookupWidth==400 && testLayout.FeedShare==50 && testLayout.RosterHeight==253,"reset module sizes");
            Check(columns[0].Width.Value==408 && w.Get<Border>("Drawer").Width==400,"workspace defaults");
            var manager=w.Get<StackPanel>("ZoneManager");
            Check(manager.Visibility==Visibility.Visible && w.Get<Border>("Drawer").Visibility==Visibility.Collapsed,"first setup opens only zone management");
            var zones=Enumerable.Range(0,7).Select(i=>board.Commit(null,new Zone{
                X=i==0?-300:i*184,Y=80,Width=168,Height=174,NameStart=18,Device=@"\\.\DISPLAY"+(i==0?2:1),
                Enabled=i!=2,Location=new Place{Manual=i<2?"NFM-0V":"H-5GUI"}})).ToArray();
            cfg.LocalPreview=cfg.PreviewAccepted=cfg.LocalRiskAccepted=true;
            click("Mute");board.StartOnce(z=>Sample(1));
            board.Poll(z=>Sample(1));
            Render(w,"delete-before");
            RenderPanel(w,"delete-entry");
            double mapWidth=board.Tactical.Chart.ActualWidth;
            click("ManageZones");((FrameworkElement)w.Content).UpdateLayout();
            Check(board.Tactical.Chart.ActualWidth==mapWidth,"zone list never occupies map");
            click("LookupTab");
            Check(manager.Visibility==Visibility.Collapsed && w.Get<Border>("Drawer").Visibility==Visibility.Visible,"lookup independent from zone list");
            click("LookupTab");
            click("ManageZones");
            Check(manager.Visibility==Visibility.Visible && w.Get<Border>("Drawer").Visibility==Visibility.Collapsed,"manage without lookup");
            click("DeleteZones");
            var list=w.Get<StackPanel>("ZoneList");
            var marks=zones.Select(z=>z.Card.Get<CheckBox>("MarkDelete")).ToArray();
            Check(list.Children.Count==7 && marks.All(c=>c.Visibility==Visibility.Visible) && !w.Get<Button>("ConfirmDelete").IsEnabled,"delete includes disabled and duplicate systems with no implicit choice");
            marks[1].IsChecked=true;
            marks[2].IsChecked=true;
            RenderPanel(w,"delete-select");
            Check(w.Get<ScrollViewer>("ZoneScroll").ScrollableHeight>0 && w.Get<Button>("ConfirmDelete").IsEnabled,"scrollable selection");
            click("CancelDelete");
            Check(cfg.Zones.Count==7 && board.Areas.Count==7 && list.Children.Count==7 && marks.All(c=>c.Visibility==Visibility.Collapsed && c.IsChecked==false),"cancel keeps all");
            zones[1].Card.Get<Button>("Remove").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(marks.Count(c=>c.IsChecked==true)==1 && marks[1].IsChecked==true,"row preselects exact zone");
            marks[2].IsChecked=true;
            click("ConfirmDelete");
            var restored=Settings.Parse(new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(cfg));
            Check(restored.Zones.Select(z=>z.Id).SequenceEqual(new[]{1,4,5,6,7}) &&
                board.Areas[0]==zones[0] && zones[0].Alarm.Level==3 && w.Get<StackPanel>("ZoneList").Children.Count==5,
                "delete exact enabled and disabled zones, other monitor uninterrupted");
            click("DeleteZones");
            foreach(var a in board.Areas)a.Card.Get<CheckBox>("MarkDelete").IsChecked=true;
            click("ConfirmDelete");
            Check(!w.Get<Button>("DeleteZones").IsEnabled && (string)w.Get<Button>("Toggle").Content=="开始监控" &&
                board.Areas.Count==0 && cfg.Zones.Count==0 && !w.Get<Button>("CopyAlert").IsEnabled,"last deletion stops monitor");
            var pending=new SelectionBatch(new Zone[0]);
            pending.Items.AddRange(zones.Take(3).Select(a=>a.Zone));
            Check(!pending.DeleteAt(new System.Drawing.Point(-280,90)) && pending.DeleteAt(new System.Drawing.Point(-140,88))
                && pending.Items.Count==2 && pending.Items[0]==zones[1].Zone,"delete pending non-last on negative screen");
        }
        static void LaunchChecks()
        {
            var defaults=Settings.Parse("{\"Version\":2}");
            Check(defaults.AutoMonitor && !defaults.LocalAllowed() && Launch.ReadyText(defaults).Contains("关闭"),"old config requires explicit preview enablement");
            defaults.LocalPreview=defaults.PreviewAccepted=defaults.LocalRiskAccepted=true;
            var art=new SplashArt();
            var splash=Launch.Create(art);
            Check(splash.Content==art && splash.WindowStyle==WindowStyle.None && splash.AllowsTransparency,"borderless splash");
            splash.Content=null;
            var box=new System.Windows.Size(SplashArt.W,SplashArt.H);
            byte[] previous=null;
            foreach(double phase in new[]{0.0,.45,.95}){
                art.Frame(phase,Launch.ReadyText(defaults),true);
                art.Measure(box);art.Arrange(new Rect(box));art.UpdateLayout();
                var frame=new RenderTargetBitmap(SplashArt.W,SplashArt.H,96,96,System.Windows.Media.PixelFormats.Pbgra32);
                frame.Render(art);
                var pixels=new byte[SplashArt.W*SplashArt.H*4];
                frame.CopyPixels(pixels,4*SplashArt.W,0);
                Check(pixels.Any(v=>v!=0) && (previous==null || !pixels.SequenceEqual(previous)),"radar motion "+phase);
                previous=pixels;
            }
            var opts=new Settings{FirstRunSeen=true,LocalRiskAccepted=true};
            var automatic=new Dashboard(opts,false);
            Check(!opts.LocalAllowed() && !automatic.Main.Get<CheckBox>("AutoMonitor").IsEnabled,"old acceptance does not opt in");
            Check(Settings.Parse("{\"FirstRunSeen\":true,\"LocalRiskAccepted\":true,\"AutoMonitor\":false}").LocalAllowed(),"upgrade keeps prior consent");
            Check(!Settings.Parse("{\"FirstRunSeen\":true,\"LocalRiskAccepted\":true,\"LocalPreview\":false}").LocalAllowed(),"preserve explicitly disabled preview");
            Check(!automatic.SetLocalPreview(true,n=>n==1) && !opts.LocalAllowed(),"preview cancellation");
            int prompts=0;
            Check(automatic.SetLocalPreview(true,n=>{prompts++;return true;}) && prompts==2 && opts.LocalAllowed(),"two explicit preview steps");
            automatic.Main.Get<Button>("Mute").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            automatic.Commit(null,new Zone{Device="one",Width=168,Height=174,Location=new Place{Manual="Jita"}});
            automatic.Commit(null,new Zone{Device="two",Width=168,Height=174,Location=new Place{Manual="Amarr"}});
            automatic.Commit(null,new Zone{Device="unused",Width=168,Height=174,Enabled=false});
            int calls=0;
            Func<Zone,Bitmap> capture=z=>{calls++;return Sample(1);};
            Check(Launch.ReadyText(opts).Contains("2 个"),"splash counts enabled regions");
            automatic.StartOnce(capture);
            Check(calls==2 && (string)automatic.Main.Get<Button>("Toggle").Content=="停止监控" && automatic.Areas[2].Live==null,"auto start enabled areas only");
            automatic.StartOnce(capture);
            Check(calls==2,"no second start");
            automatic.Poll(capture);
            Check(automatic.Areas[0].Alarm.Level==3 && automatic.Areas[1].Alarm.Level==3,"automatic monitoring runs actual scan");
            automatic.SetLocalPreview(false,n=>false);automatic.Poll(capture);
            Check(!opts.LocalAllowed() && calls==4 && opts.Zones.Count==3 && automatic.Areas.All(a=>a.Live==null),"preview off stops capture but preserves zones");
            Check(automatic.SetLocalPreview(true,n=>false) && opts.LocalAllowed(),"accepted preview can be re-enabled");
            automatic.StartOnce(capture);
            Check(calls==4 && automatic.Areas.All(a=>a.Live==null) && (string)automatic.Main.Get<Button>("Toggle").Content=="开始监控","manual stop survives redisplay");
            var auto=automatic.Main.Get<CheckBox>("AutoMonitor");
            auto.IsChecked=false;auto.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var codec=new System.Web.Script.Serialization.JavaScriptSerializer();
            var off=Settings.Parse(codec.Serialize(opts));
            var disabled=new Dashboard(off,false);
            disabled.StartOnce(capture);
            Check(!off.AutoMonitor && calls==4 && Launch.ReadyText(off).Contains("关闭"),"remember disabled option");
            off.AutoMonitor=true;
            foreach(var z in off.Zones)z.Enabled=false;
            var none=new Dashboard(off,false);
            none.StartOnce(capture);
            Check(calls==4 && none.Main.Get<StackPanel>("ZoneManager").Visibility==Visibility.Visible && none.Main.Get<Border>("Drawer").Visibility==Visibility.Collapsed,"only disabled regions");
            var empty=new Dashboard(defaults,false);
            empty.StartOnce(capture);
            Check(calls==4 && empty.Main.Get<TextBlock>("State").Text=="等待框选","first run guidance");
            var failed=new Dashboard(opts,false);opts.AutoMonitor=true;
            failed.StartOnce(z=>{throw new InvalidOperationException("No screen");});
            Check(failed.Areas[0].Failed && !failed.Main.Get<Button>("CopyAlert").IsEnabled,"unavailable monitor no false report");
            var work=new Rectangle(-1920,0,1920,1080);
            var window=new Rectangle(-1770,60,1618,960);
            var area=new Rectangle(-246,10,206,780);
            var adjusted=Dashboard.PlaceWindow(window,work,1000,640,new[]{area});
            Check(work.Contains(adjusted) && !area.IntersectsWith(adjusted) && adjusted.Size==window.Size,"non-overlap without resize on left monitor");
            var left=new Rectangle(-1920,0,260,618);
            adjusted=Dashboard.PlaceWindow(window,work,1000,640,new[]{area,left});
            Check(adjusted.Width>=1000 && adjusted.Width<1618 && work.Contains(adjusted) && !left.IntersectsWith(adjusted) && !area.IntersectsWith(adjusted),"fit between two zones");
            Check(Dashboard.PlaceWindow(window,work,1000,640,new[]{work})==window,"no room for window");
        }
        static void SoundChecks()
        {
            var policy=new SoundPolicy();
            var config=new Settings();
            var site=new SoundSite("4-HWWF",3);
            site.AddReport(new Signal{Targets=new[]{"One Pilot"}});
            Func<long,Notice> poll=now=>{
                var alert=policy.Next(config,new[]{site},now);
                if(alert!=null)policy.Played(alert,now);
                return alert;
            };
            Check(poll(0).Cue==Cue.Initial&&poll(1000)==null&&poll(15000).Cause=="重复","short initial and first repeat");
            Check(poll(30000)==null&&poll(59999)==null&&poll(60000)==null,"no repeat on quota expiry");
            site.AddReport(new Signal{Targets=new[]{"One Pilot"},Quantity="+3"});
            Check(poll(61000).Cause=="人数增加","more pilots bypass rate limit");
            site.AddReport(new Signal{Hull="剑齿虎级",Tags="堵门"});
            Check(poll(63000)==null,"5-second repeat threshold blocks same-type Details within 5s");
            Check(poll(66000).Cue==Cue.Details,"new ship or tactic rings after 5-second type cooldown");
            site.AddReport(new Signal{Hull="剑齿虎级",Tags="堵门"});
            Check(poll(72000)==null,"duplicate detail suppressed");
            site.Suspects.Add("One Pilot");
            Check(poll(73000).Cue==Cue.Suspected&&poll(74000)==null,"single discovery cue");
            site.Confirmed.Add("One Pilot");
            Check(poll(75000).Cue==Cue.Confirmed&&poll(76500)==null,"single confirmation cue");
            site.Count=1;poll(77000);site.Count=3;
            Check(poll(78000)==null,"count flapping cannot bypass quota");
            // #13: Verify 5-second per-type cooldown across Clear & KillBurst cues.
            var typePolicy=new SoundPolicy();
            typePolicy.RecordCue(Cue.BigLoss,1,0);
            Check(typePolicy.CanPlayCue(Cue.MassEntry,1) && !typePolicy.CanPlayCue(Cue.BigLoss,1),"local can preempt entertainment without spamming losses");
            Check(typePolicy.CanPlayCue(Cue.Clear,0),"clear initially playable");
            typePolicy.RecordCue(Cue.Clear,1,0);
            Check(!typePolicy.CanPlayCue(Cue.Clear,4999) && typePolicy.CanPlayCue(Cue.Clear,5000),"clear 5s repeat threshold");
            Check(typePolicy.CanPlayCue(Cue.KillBurst,1500),"different cue type allowed after audio finishes");
            typePolicy.RecordCue(Cue.KillBurst,2,1500);
            Check(!typePolicy.CanPlayCue(Cue.KillBurst,6499) && typePolicy.CanPlayCue(Cue.KillBurst,6500),"killburst 5s repeat threshold");
            var replay=new SoundPolicy();
            var mc=new SoundSite("MC6O-F",4){Count=1};
            var times=new System.Collections.Generic.List<int>();
            foreach(int sec in new[]{0,16,61,76,121,137,149}){
                var alert=replay.Next(config,new[]{mc},sec*1000L);
                if(alert==null)continue;
                replay.Played(alert,sec*1000L);times.Add(sec);
            }
            Check(times.SequenceEqual(new[]{0,16}),"MC6O-F 02:44:38 to 02:46:55 only two sounds");
            mc.Count=3;var update=replay.Next(config,new[]{mc},150000);
            Check(update.Cue==Cue.Details,"late update remains audible");replay.Played(update,150000);
            Check(replay.Next(config,new[]{mc},220000)==null,"no stale alert after growth");
            replay.Next(config,new SoundSite[0],221000);
            Check(replay.Next(config,new[]{mc},230000)!=null,"new episode re-arms");
            var other=new SoundSite("7-K5EL",2){Count=1};
            Check(policy.Next(config,new[]{site,other},80000).Site==other,"independent sites");
            var nearby=new SoundSite("Test",0);nearby.AddLocal(1);nearby.AddLocal(1);
            Check(nearby.Count==1,"same screen target is not summed");
            var quiet=new SoundPolicy();config.Repeat=0;
            var first=quiet.Next(config,new[]{nearby},0);quiet.Played(first,0);
            Check(quiet.Next(config,new[]{nearby},65000)==null,"repeat off");
            nearby.AddLocal(2);
            Check(first.Cue==Cue.Local && quiet.Next(config,new[]{nearby},66000).Cue==Cue.Local,"local arrivals and increases use the doorbell");
            var far=new SoundSite("Outside",7);far.Suspects.Add("Outside Pilot");
            Check(quiet.Next(config,new[]{far},67500)==null,"covert respects audible range");
        }
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hwnd,int index);
        static void EdgeChecks()
        {
            var queue=new EdgeQueue();
            var local=new EdgeItem(0,Cue.Local,3,"4-HWWF","本地名单  ·  预警目标 2 人");
            queue.Add(local,0);
            for(int i=0;i<12;i++)queue.Add(new EdgeItem(0,Cue.Initial,1,"远距 "+i,"Test"),0);
            Check(queue.Items.Count==5 && queue.Folded==8 && queue.Items[0]==local && queue.Items[1].Title=="远距 8" && queue.Items.Last().Title=="远距 11","edge overflow keeps critical and newest ordinary");
            Check(local.Flash && local.Until==8000 && queue.Items.Last().Until==5000 && !queue.Expire(5199) && queue.Expire(5200) && queue.Items.Single()==local,"slide-out after 5s, longer local");
            Check(queue.Expire(8200) && queue.Folded==0 && queue.Items.Count==0,"idle stack resets");
            var trial=new EdgeItem(500,Cue.BigLoss,1,"test","test");
            Check(new EdgeItem(500,Cue.MassEntry,3,"test","test").Until==8500 && trial.Until==12500 && trial.Link==null,"mass entry and loss preview lifetime");
            var panel=new StackPanel{Background=UI.Ink("#0B1421"),Margin=new Thickness(10)};
            var entries=new[]{new EdgeItem(0,Cue.Initial,1,"7-K5EL   /   6 跳","发现目标  ·  护卫舰 × 1"),
                new EdgeItem(0,Cue.Details,2,"NFM-0V   /   3 跳","补充舰型  ·  巡洋舰 × 2"),
                new EdgeItem(0,Cue.Confirmed,3,"H-5GUI   /   1 跳","CYNO  ·  历史活动标签"),
                new EdgeItem(0,Cue.BigLoss,1,"夜神级  /  13.70 B ISK","吉他  ·  12 名攻击者",123456789),local};
            Check(entries[3].Link=="https://zkillboard.com/kill/123456789/" && entries[3].Until==12000 && local.Link==null && EdgeWindow.Card(local).CornerRadius.TopLeft<=1,"angular loss cards show only numeric kill links for twelve seconds");
            foreach(var item in entries){var card=EdgeWindow.Card(item);card.Margin=new Thickness(0,3,0,3);panel.Children.Add(card);}
            Check(entries.Select(e=>e.Color).Distinct().Count()==5,"edge color differentiation");
            var preview=new Window{Content=panel,Width=330,Height=360};Render(preview,"edge-preview");preview.Close();
            var mirror=new EdgeWindow(true);mirror.Enqueue(Cue.Wormhole,1,"4-HWWF","侦察员 WH");
            var leftCard=((Canvas)mirror.Content).Children.OfType<Border>().Single();
            Check(leftCard.Width==292 && leftCard.Height==54 && leftCard.BorderThickness.Right==4 && ((System.Windows.Media.TranslateTransform)leftCard.RenderTransform).X<0,"compact mirrored card enters from left");mirror.Close();
            var shell=new EdgeWindow();
            Check(shell.Topmost && !shell.ShowActivated && !shell.ShowInTaskbar && !shell.IsHitTestVisible && shell.Owner==null,"independent nonactivating surface");
            var handle=new System.Windows.Interop.WindowInteropHelper(shell).EnsureHandle();
            Check((GetWindowLong(handle,-20)&0x080000A0)==0x080000A0 && !shell.IsVisible,"native click-through, tool window and no activation");
            shell.Enqueue(Cue.Local,3,"4-HWWF","本地");
            for(int i=0;i<8;i++)shell.Enqueue(Cue.Initial,1,"远距 "+i,"预警");
            var host=(Canvas)shell.Content;
            var frame=new DispatcherFrame();
            var tick=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(450)};
            tick.Tick+=delegate{tick.Stop();frame.Continue=false;};tick.Start();Dispatcher.PushFrame(frame);
            var transforms=host.Children.OfType<Border>().Select(card=>(System.Windows.Media.TranslateTransform)card.RenderTransform).ToArray();
            Check(transforms.Length==5 && transforms.All(t=>t.X==0) && transforms.Select(t=>t.Y).SequenceEqual(new double[]{0,60,120,180,240}) && Canvas.GetTop(host.Children.OfType<TextBlock>().Single())==300,"notifications fill downward and fold below");
            Check(host.Children.OfType<TextBlock>().Single().Text.Contains("4  条"),"actual fold label");shell.Close();
            var oldPrefs=Settings.Parse("{}");Check(oldPrefs.EdgeAlerts && !oldPrefs.BigLossAlerts,"legacy preferences edge defaults");
            Check(oldPrefs.EdgeSeconds==5 && oldPrefs.EntrySeconds==8 && oldPrefs.LossSeconds==12,"legacy durations");
            var timing=Settings.Parse("{\"EdgeSeconds\":-1,\"EntrySeconds\":17,\"LossSeconds\":80}");
            Check(new EdgeItem(100,Cue.Details,2,"","",0,timing).Until==1100 && new EdgeItem(100,Cue.BigLoss,1,"","",0,timing).Until==60100 &&
                new[]{Cue.MassEntry,Cue.Local}.All(c=>new EdgeItem(100,c,3,"","",0,timing).Until==17100),"adjustable bounded alert times");
            var work=new Rectangle(-1600,0,1600,900);var toggle=new Rectangle(-1030,825,32,32);
            var noZones=new Rectangle[0];var placed=Dashboard.PlaceHistory(toggle,work,474,308,6,noZones);
            Check(placed.Left==toggle.Right+6 && placed.Bottom==work.Bottom,"event menu follows anchor on left monitor");
            Check(Dashboard.PlaceHistory(toggle,work,474,308,6,new[]{placed}).Right==toggle.Left-6,"event menu avoids OCR");
            Check(Dashboard.PlaceHistory(new Rectangle(-52,100,32,32),work,474,308,6,noZones).Right==-58 && work.Contains(Dashboard.PlaceHistory(Rectangle.Empty,work,474,308,6,noZones)),"right edge and hidden history anchor");
            var prefs=Settings.Parse("{\"EdgeAlerts\":false,\"BigLossAlerts\":true}");
            Check(!prefs.EdgeAlerts && prefs.BigLossAlerts,"independent opt-in settings");
            var filter=new BigLossFilter();var now=DateTime.UtcNow;
            var loss=new Battle{Id=5000,SystemId=31000001,ShipId=585,Value=9999999999d,Npc=true,Time=now.AddMinutes(-15)};
            Check(!filter.Accept(loss,now),"loss below 10B");loss.Value=1e10;
            Check(filter.Accept(loss,now) && !filter.Accept(loss,now),"inclusive 10B and deduplicated in wormhole space");
            loss.Id++;loss.Value=double.PositiveInfinity;Check(!filter.Accept(loss,now),"invalid loss");
            loss.Value=1e11;Check(!filter.Accept(loss,now.AddMinutes(16)) && !filter.Accept(loss,now.AddMinutes(-17)),"stale and future losses");
            var board=new Dashboard(oldPrefs,false);
            var times=board.EdgeTimingDialog();times.Height=395;Render(times,"edge-timing");
            var sliders=((StackPanel)times.Content).Children.OfType<Slider>().ToArray();
            Check(sliders.Select(s=>s.Value).SequenceEqual(new double[]{5,8,12}) && board.Main.Get<Button>("EdgeTiming")!=null,"timing page defaults");
            sliders[1].Value=33;Check(oldPrefs.EntrySeconds==8,"pending settings isolated");
            var buttons=((StackPanel)times.Content).Children.OfType<DockPanel>().Last().Children.OfType<Button>();
            buttons.Single(b=>b.IsDefault).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(oldPrefs.EntrySeconds==33,"timing save");oldPrefs.EntrySeconds=8;
            var leftOption=board.Main.Get<CheckBox>("EdgeLeft");
            var screenOption=board.Main.Get<ComboBox>("EdgeScreen");
            var screen=System.Windows.Forms.Screen.AllScreens.First();
            Check(screenOption.Items.Count>=2 && (string)screenOption.SelectedValue=="" && oldPrefs.AutoAuthorBridges,"screen follows main window by default");
            screenOption.SelectedValue=screen.DeviceName;
            Check(oldPrefs.EdgeScreen==screen.DeviceName && EdgeWindow.Destination(oldPrefs.EdgeScreen,IntPtr.Zero).DeviceName==screen.DeviceName && EdgeWindow.Destination("unplugged",IntPtr.Zero)!=null,"remember display and recover when disconnected");
            Check(!oldPrefs.EdgeLeft && !oldPrefs.LocalRiskAccepted && leftOption.IsChecked==false && board.Main.Get<Button>("TestWormhole")!=null,"right side by default; explicit local opt-in");
            leftOption.IsChecked=true;leftOption.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(oldPrefs.EdgeLeft && Settings.Parse("{\"LocalRiskAccepted\":true,\"EdgeLeft\":true}").LocalRiskAccepted,"side selection and local risk preference");
            Check(board.Main.Get<CheckBox>("EdgeAlerts").IsChecked==true && board.Main.Get<CheckBox>("BigLossAlerts").IsChecked==false && board.Main.Get<Button>("TestLocal")!=null && board.Main.Get<Button>("TestLoss")!=null,"preview controls and defaults");
            board.Main.Get<Button>("SettingsBar").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            board.Main.Width=1618;board.Main.Height=960;Render(board.Main,"edge-settings");
            var bar=board.Main.Get<Grid>("OptionsBar");
            var testLocal=board.Main.Get<Button>("TestLocal");var testSpike=board.Main.Get<Button>("TestSpike");
            Check((string)testLocal.Content=="本地进人" && testLocal.Parent==testSpike.Parent && ((Panel)testLocal.Parent).Children.IndexOf(testLocal)+1==((Panel)testLocal.Parent).Children.IndexOf(testSpike),"local and spike tests adjacent");
            Check(board.Main.Get<CheckBox>("DScanEnabled").IsChecked==false && !oldPrefs.DScanEnabled,"reading third-party scan links requires opt in");
            Check(bar.IsMeasureValid && bar.ActualWidth>0 && board.Main.Get<Button>("TestLoss").ActualWidth>0 && bar.ActualWidth<1500,"new settings row fits the dashboard");
            board.Tactical.Add(loss);Check(board.History.Count==0,"no unsolicited entertainment cue");
            oldPrefs.BigLossAlerts=true;loss.Id++;board.Tactical.Add(loss);board.Tactical.Add(loss);
            Check(board.History.Count==1 && board.History[0].Distance=="全宇宙" && board.History[0].Note.Contains(loss.Link),"out-of-group zKB loss reaches history once");
            board.Main.Close();
        }
        static void AudioPreview()
        {
            using(var stream=new MemoryStream())
            using(var writer=new BinaryWriter(stream))
            {
                for(int level=1;level<=3;level++)
                {
                    byte[] wav=Chime.Wave(level,Settings.DefaultVolume);
                    byte[] previous=Chime.Wave(level,65);
                    double energy=0,oldEnergy=0;
                    for(int j=44;j<wav.Length;j+=2)
                    {
                        energy+=Math.Pow(BitConverter.ToInt16(wav,j),2);
                        oldEnergy+=Math.Pow(BitConverter.ToInt16(previous,j),2);
                    }
                    double change=10*Math.Log10(energy/oldEnergy);
                    Console.WriteLine("Tone "+level+" change "+change.ToString("F2")+" dB");
                    Check(change< -6.6 && change> -6.8,"default volume");
                    if(level==1)writer.Write(wav,0,44);
                    else writer.Write(new byte[33076]);
                    writer.Write(wav,44,wav.Length-44);
                }
                stream.Position=4;writer.Write((int)stream.Length-8);
                stream.Position=40;writer.Write((int)stream.Length-44);
                File.WriteAllBytes("check/white-orange-red.wav",stream.ToArray());
                stream.SetLength(0);stream.Position=0;
                foreach(Cue cue in new[]{Cue.Initial,Cue.Details,Cue.Suspected,Cue.Confirmed,Cue.Horkkisen,Cue.Clear,Cue.Local,Cue.MassEntry,Cue.KillBurst,Cue.Wormhole,Cue.BigLoss}){
                    var clip=Chime.Wave(2,Settings.DefaultVolume,cue);
                    Check(Chime.Duration(2,cue)==(clip.Length-44)*500/22050 && Chime.Duration(2,cue)<1000,"WAV duration agrees with cooldown: "+cue);
                    Check(Chime.Wave(2,0,cue).Skip(44).All(b=>b==0),"silent PCM: "+cue);
                    var full=Chime.Wave(2,100,cue);
                    Check(Enumerable.Range(0,(full.Length-44)/2).Max(i=>Math.Abs((int)BitConverter.ToInt16(full,44+2*i)))<30000,"peak headroom: "+cue);
                    if(stream.Length==0)writer.Write(clip,0,44);else writer.Write(new byte[22050]);
                    writer.Write(clip,44,clip.Length-44);
                }
                stream.Position=4;writer.Write((int)stream.Length-8);
                stream.Position=40;writer.Write((int)stream.Length-44);
                File.WriteAllBytes("check/alert-cues.wav",stream.ToArray());
                Func<Cue,byte[]> pcm=c=>Chime.Wave(2,30,c).Skip(44).ToArray();
                var ordinary=Chime.Wave(1,30,Cue.KillReport).Skip(44).ToArray();
                Check(pcm(Cue.Details).Take(ordinary.Length).SequenceEqual(ordinary) && pcm(Cue.MassEntry).Take(pcm(Cue.Local).Length).SequenceEqual(pcm(Cue.Local)),"two motif families");
                Check(new[]{Cue.Confirmed,Cue.Horkkisen}.All(c=>pcm(c).Take(17640).SequenceEqual(pcm(Cue.Suspected).Take(17640))),"covert shared opening");
                Check(Chime.Duration(1,Cue.KillReport)==220 && Chime.Duration(1,Cue.Initial)==400 && pcm(Cue.OwnLoss).SequenceEqual(pcm(Cue.Initial)),"far sustained note separate from ordinary KM");
                Check(Chime.Duration(1,Cue.Clear)==500 && Chime.Duration(1,Cue.Wormhole)==480,"three clear notes and tighter wormhole sweeps");
                File.WriteAllBytes("check/local-entry.wav",Chime.Wave(3,Settings.DefaultVolume,Cue.Local));
                var near=Chime.Wave(3,30).Skip(44).ToArray();
                Check(near.Take(7056).SequenceEqual(near.Skip(9702)) && pcm(Cue.BigLoss).SequenceEqual(pcm(Cue.BigLoss)) && !pcm(Cue.Wormhole).SequenceEqual(pcm(Cue.Initial)),"repeated near pair and distinct deterministic effects");
            }
        }
        [STAThread] public static int Main(string[] args)
        {
            try{
                Check(Picker.Normalize(new System.Drawing.Point(-100,450),new System.Drawing.Point(-260,-40))==new Rectangle(-260,-40,160,490),"negative coordinates");
                foreach(double scale in new[]{0.85,1,1.25,1.5,2})
                using(var bmp=Sample(scale)){
                    var zone=new Zone{Width=bmp.Width,Height=bmp.Height,NameStart=(int)(18*scale)};
                    var read=Reader.Scan(bmp,zone);
                    Console.WriteLine(scale+"x: "+String.Join(" ",read.Rows.Select(r=>r.Kind.ToString())));
                    Check(read.Rows.Count==8,"row count");
                    Check(read.Count(false)==4 && read.Rows.Last().Kind==Relation.Self && read.Reds==1 && read.Oranges==1 && read.Count(true)==2,"standings");
                    Check(read.Rows[5].Kind==Relation.Red && read.Rows[6].Kind==Relation.Orange && read.Level(false)==3,"red takes priority");
                    zone.SelfHash=read.Rows[4].Signature;
                    Check(Reader.Scan(bmp,zone).Count(false)==3,"self exception");
                }
                foreach(double scale in new[]{.85,1,1.25,1.5,2})using(var lit=Sample(scale,Color.FromArgb(175,175,175))){
                    var area=new Zone{NameStart=(int)(18*scale),NoPopulation=true};
                    var measured=Reader.Scan(lit,area);
                    Check(measured.BrightBackground && measured.BackgroundLight>=170 && measured.Rows.Count==8 && measured.Rows.Last().Kind==Relation.Self && measured.Reds==1 && measured.Oranges==1,"bright roster preserves true warnings "+scale);
                    using(var g=Graphics.FromImage(lit)){
                        g.Clear(Color.FromArgb(170,170,170));
                        using(var brush=new SolidBrush(Color.FromArgb(178,178,178)))for(int x=25;x<110;x+=8)g.FillRectangle(brush,x,12,3,12);
                    }
                    var faint=Reader.Scan(lit,area);Check(faint.BrightBackground && faint.Rows.Count==0,"subtle background pattern is not a pilot");
                }
                using(var blank=new Bitmap(170,200)) Check(Reader.Scan(blank,new Zone()).Rows.Count==0,"blank");
                using(var roster=Sample(1)){
                    var zone=new Zone{NameStart=18};
                    var reading=Reader.Scan(roster,zone);
                    var strips=reading.Rows.Where(r=>r.Threat(false)).Select(r=>NameOcr.Crop(roster,zone,reading,r)).ToArray();
                    var names=System.Threading.Tasks.Task.Run(()=>NameOcr.Recognize(strips)).GetAwaiter().GetResult();
                    Console.WriteLine("OCR: "+String.Join(" / ",names));
                    Check(names.Length==4 && names[2]=="War Target" && names[3]=="Orange Sky","real Windows OCR and row mapping");
                    foreach(var strip in strips)strip.Dispose();
                }
                VerifySso();
                Check(EsiLocation.Code("GET /callback/?code=xyz&state=abc HTTP/1.1","abc")=="xyz","authorization callback");
                Check(EsiLocation.Code("GET /callback/?code=xyz&state=bad HTTP/1.1","abc")==null,"OAuth state mismatch");
                Check(EsiLocation.ParseName("[{\"category\":\"solar_system\",\"id\":30000142,\"name\":\"Jita\"}]",30000142)=="Jita","system name");
                Check(Place.Clean("  1DQ1-A ")=="1DQ1-A" && Place.Clean("Jita 0.9")=="","location validation");
                var report=Report.Merge("Jita",new[]{
                    new Contact{Area=1,Name="Chribba",Kind=Relation.Red},
                    new Contact{Area=1,Name="PilotTwo",Kind=Relation.Orange},
                    new Contact{Area=1,Name="White",Kind=Relation.Unknown},
                    new Contact{Area=1,Name="Yellow",Kind=Relation.Yellow},
                    new Contact{Area=1,Key="missing",Kind=Relation.Unknown},
                    new Contact{Area=2,Name="CHRIBBA",Kind=Relation.Unknown}});
                Check(report.Message=="Jita 5人 Chribba PilotTwo nv" && report.Enemies==2,"exact requested format");
                report.Incomplete=true;Check(report.Message=="","partial data");
                var solo=Report.Merge("Amarr",new[]{new Contact{Area=2,Name="Test Pilot",Kind=Relation.Yellow}});
                Check(solo.Message=="Amarr 1人 Test Pilot nv","only one name");
                solo.SystemName="";Check(solo.Message=="","no location");
                Check(Report.Merge("Jita",new Contact[0]).Message=="","no alert for zero");
                var loc=new Locator();
                var pref=new Place{Character=1,ProtectedRefresh="mock",Box=new Zone(),Manual="Jita"};
                loc.ScreenName="Amarr";loc.Esi.Name="Tama";
                Check(loc.Value(pref)=="Tama","ESI priority");loc.Esi.Name="";
                Check(loc.Value(pref)=="Amarr","OCR fallback");pref.Box=null;
                Check(loc.Value(pref)=="","no stale fallback");pref.Forget();Check(loc.Value(pref)=="Jita","manual location");
                using(var star=new Bitmap(90,26))
                using(var g=Graphics.FromImage(star))
                using(var font=new Font("Segoe UI",17, System.Drawing.FontStyle.Bold, GraphicsUnit.Pixel))
                {
                    g.Clear(Color.FromArgb(17,25,39));
                    g.DrawString("Jita",font,Brushes.White,3,1);g.Flush();
                    string starName=System.Threading.Tasks.Task.Run(()=>NameOcr.Recognize(new[]{star})[0]).GetAwaiter().GetResult();
                    Console.WriteLine("System OCR: "+starName);
                    Check(starName=="Jita","system OCR");
                }
                var alarm=new Alarm();
                Check(!alarm.Tick(2,1,0,15) && alarm.Tick(2,1,550,15),"confirm");
                Check(!alarm.Tick(2,1,14000,15) && alarm.Tick(2,1,15550,15),"repeat");
                Check(!alarm.Tick(2,2,16000,15) && alarm.Tick(2,2,16550,15) && alarm.Level==2,"white to orange");
                Check(!alarm.Tick(2,3,16600,15) && alarm.Tick(2,3,16700,15) && alarm.Level==3,"orange to red");
                Check(!alarm.Tick(0,0,17000,0) && !alarm.Tick(0,0,17550,0) && alarm.Confirmed==0,"clear");
                Check(!alarm.Tick(1,1,18100,0) && alarm.Tick(1,1,18700,0) && !alarm.Tick(1,1,99999,0),"no repeat");
                for(int level=1;level<=3;level++){
                    Check(Chime.Duration(level,Cue.Initial)<Chime.Duration(level,Cue.Details),"long detail cue");
                    Check(Chime.Wave(level,50,Cue.Suspected).Length!=Chime.Wave(level,50,Cue.Confirmed).Length,"different covert motifs");
                }
                Check(Lookup.Names(" Chribba\r\n Test User\nchribba\n").Length==2,"deduplicate");
                try{Lookup.Names("http://test");Check(false,"bad name accepted");}catch(ArgumentException){passed++;}
                var result=Lookup.Parse("{\"characters\":[{\"id\":196379789,\"name\":\"Chribba\"}],\"alliances\":[]}");
                Check(result.Single().Link()=="https://zkillboard.com/character/196379789/","ESI response");
                Check(Lookup.Parse("{}").Length==0,"no matches");
                string ok="{\"id\":\"Test_123\",\"content\":[\"Chribba\"]}";
                string[] expectedRoster={"Chribba"};
                Check(Threat.Verify(ok,expectedRoster,"Test_123")=="Test_123","validate LT roster and report id");
                Action<Action> reject=call=>{
                    try{call();Check(false,"accepted invalid report");}catch(FormatException){passed++;}
                };
                reject(()=>Threat.Verify(ok,expectedRoster,"wrong"));
                reject(()=>Threat.Verify(ok,new[]{"Other"}));
                reject(()=>Threat.Verify(ok.Replace("Test_123","../x"),expectedRoster));
                reject(()=>Threat.Verify(ok.Replace("\"Chribba\"","\"Chribba\",\"X\""),expectedRoster));
                string sampleStats="{\"type\":\"characterID\",\"id\":123,\"shipsDestroyed\":46,\"shipsLost\":75,\"dangerRatio\":17,\"gangRatio\":91}";
                Check(Threat.Stats(sampleStats,123).Contains("危险 17%"),"valid structured stats");
                Check(Threat.Stats("{\"type\":\"characterID\",\"id\":123,\"shipsLost\":11}",123).Contains("击杀 —"),"missing fields not treated as zero");
                reject(()=>Threat.Stats(sampleStats,321));
                reject(()=>Threat.Stats(sampleStats.Replace("91","101"),123));
                reject(()=>Threat.Stats(sampleStats.Replace("46","-1"),123));
                reject(()=>Threat.Stats("{\"error\":\"Invalid type or id\"}",123));
                string tagBody="{\"type\":\"characterID\",\"id\":123,\"activityTags\":{\"blops\":12},\"info\":{\"id\":123,\"name\":\"Pilot One\"}}";
                Check(Threat.ParseTags(tagBody,123,"Pilot One").Blops==12 && Threat.ParseTags(tagBody.Replace("blops","capital"),123,"Pilot One").Label=="","unrelated tags do not confirm");
                var cyno=Threat.ParseTags(tagBody.Replace("blops","CYNO"),123,"Pilot One");
                Check(cyno.Cyno==12 && cyno.Blops==0 && new PilotWatch{Tags=cyno}.Level=="有隐投记录","CYNO alone is sufficient history");
                var dual=Threat.ParseTags(tagBody.Replace(":12}",":12,\"cyno\":3}"),123,"Pilot One");
                Check(dual.Label=="BLOPS+CYNO" && dual.Status.Contains("CYNO ×3") && dual.Status.Contains("BLOPS ×12"),"independent historical counters");
                reject(()=>Threat.ParseTags(tagBody.Replace("blops","cyno").Replace(":12}",":-1}"),123,"Pilot One"));
                reject(()=>Threat.ParseTags(tagBody,124,"Pilot One"));
                reject(()=>Threat.ParseTags(tagBody,123,"Other Name"));
                reject(()=>Threat.ParseTags(tagBody.Replace(":12}",":-1}"),123,"Pilot One"));
                if(File.Exists("check/zk-blops.json"))
                    Check(Threat.ParseTags(File.ReadAllText("check/zk-blops.json"),96829268,"Dankguy").Blops>0,"public positive BLOPS fixture");
                if(args.Length>0){
                    var online=Lookup.Resolve(new[]{"Chribba"}).GetAwaiter().GetResult();
                    Check(EsiLocation.SystemName(30000142).GetAwaiter().GetResult()=="Jita","live ESI system");
                    Check(online.First().Id==196379789,"live ESI lookup");Console.WriteLine("ESI online OK");
                }
                AudioPreview();
                EdgeChecks();
                var app=new Application();
                LaunchChecks();
                DeleteChecks();GuardChecks();
                var codec=new System.Web.Script.Serialization.JavaScriptSerializer();
                var ranges=new Settings();
                Check(Enumerable.Range(0,10).Select(ranges.RangeTone).SequenceEqual(new[]{3,3,3,2,2,1,1,0,0,0})&&ranges.RangeTone(-1)==0,"distance-only default bands");
                var upgrade=Settings.Parse(codec.Serialize(new Settings{Version=2,UrgentJumps=2,MediumJumps=5,SoundJumps=8}));
                Check(upgrade.Version==3 && upgrade.RangeTone(2)==3 && upgrade.RangeTone(4)==2 && upgrade.RangeTone(6)==1 && upgrade.RangeTone(7)==0,"upgrade old alarm bands");
                var customized=Settings.Parse(codec.Serialize(new Settings{Version=2,UrgentJumps=1,MediumJumps=3,SoundJumps=7}));
                Check(customized.RangeTone(2)==2&&customized.SoundJumps==7,"keep custom alarm thresholds");
                SoundChecks();
                var customRanges=Settings.Parse(codec.Serialize(new Settings{UrgentJumps=1,MediumJumps=4,SoundJumps=6,ChannelSound=false,MarkedDroppers=new System.Collections.Generic.List<string>{"Vex Marlow","VEX MARLOW"}}));
                Check(customRanges.RangeTone(2)==2 && customRanges.RangeTone(5)==1&& customRanges.RangeTone(7)==0 && !customRanges.ChannelSound&&customRanges.MarkedDroppers.Count==1,"persist range preferences and normalized manual tags");
                var oldZone=new Zone{X=-1800,Y=-20,Width=128,Height=821,NameStart=21,Device="second",SelfHash="self",Enabled=false};
                var migrated=Settings.Parse(codec.Serialize(new{Zones=new[]{new Zone(),oldZone},Volume=65,RedOnly=true,Repeat=25}));
                Check(migrated.Zones.Count==1 && migrated.Volume==30 && migrated.RedOnly && migrated.Repeat==25,"migrate and skip empty");
                Check(migrated.Zones[0].Bounds()==oldZone.Bounds() && migrated.Zones[0].SelfHash=="self" && !migrated.Zones[0].Enabled,"preserve calibration");
                var pair=Settings.Parse(codec.Serialize(new{Zones=new[]{oldZone,oldZone.Copy()},Volume=40}));
                Check(pair.Zones.Count==2 && pair.Zones[1].Id==2 && pair.Volume==18,"both legacy zones and custom volume");
                pair.Volume=84;
                Check(Settings.Parse(codec.Serialize(pair)).Volume==84,"volume changes only once");
                var settings=new Settings();
                var board=new Dashboard(settings,false);
                Check(UI.Ink("#38BDF8").IsFrozen && Object.ReferenceEquals(UI.Ink("#38BDF8"),UI.Ink("#38bdf8")),"frozen case-insensitive WPF brush cache");
                Check(StarChart.PenOf("#38BDF8",1).IsFrozen && Object.ReferenceEquals(StarChart.PenOf("#38BDF8",1),StarChart.PenOf("#38bdf8",1)),"shared frozen map pens");
                Check(ChannelIntel.ContainsAsciiToken("Vex", "vex") && ChannelIntel.ContainsAsciiToken("aVex Vex9_veX中", "vex") &&
                    ChannelIntel.ContainsAsciiToken("(Vex.Marlow)","vex.marlow"),"ASCII token case, punctuation and later valid occurrence");
                Check(!ChannelIntel.ContainsAsciiToken("9Vex VexA", "vex") && !ChannelIntel.ContainsAsciiToken("vex", "") &&
                    !ChannelIntel.ContainsAsciiToken(null,"vex") && !ChannelIntel.ContainsAsciiToken("VexXMarlow","vex.marlow"),"ASCII token rejects partial, empty and regex wildcard matches");
                Check((System.Net.ServicePointManager.SecurityProtocol & System.Net.SecurityProtocolType.Tls12)==System.Net.SecurityProtocolType.Tls12,"TLS 1.2 remains available");
                Check(board.Areas.Count==0 && board.Main.Get<TextBlock>("VolLabel").Text=="30%","empty UI");
                board.Main.Width=1060;board.Main.Height=760;
                Render(board.Main,"main");
                var tactical=board.Tactical;
                var atlas=tactical.Map;
                Check(atlas.Stars.Count==8490 && atlas.Stars.Values.Count(s=>s.Plotted)==5485,"full SDE");
                HistoryChecks(atlas);
                QuietPeriodChecks(atlas);
                var jita=atlas.Find("Jita");var tama=atlas.Find("Tama");
                Check(atlas.Find("吉他")==jita && jita.Id==30000142 && jita.Gates.Length==7 && jita.Region=="伏尔戈","SDE bilingual names and official Chinese region");
                Check(atlas.Find("4-HWWF").Region=="静寂谷" && atlas.Find("W6VP-Y").Region=="特布特" && atlas.Find("FDZ4-A").Region=="对舞之域" &&
                    atlas.Find("Amarr").Region=="多美" && atlas.Find("Dodixie").Region=="金纳泽" && atlas.Find("Tash-Murkon Prime").Region=="塔什蒙贡","official CCP Chinese region names");
                var distances=atlas.Distances(jita);
                var pairs=Routes.Parse(atlas,"Jita ↔ Tama\nTama -> Jita\n# note");
                var transit=new Routes(atlas,jita,pairs);
                Check(pairs.Count==1 && transit.Distance[tama.Id]==1 && transit.PathTo(tama).SequenceEqual(new[]{jita,tama}),"shortest bridge route");
                Check(new Routes(atlas,tama,pairs).Distance[jita.Id]==1,"bidirectional bridges");
                Check(new Routes(atlas,null,pairs).PathTo(jita).Count==0,"unknown origin");
                Check(new Routes(atlas,jita,Routes.Parse(atlas,"")).Distance[tama.Id]==distances[tama.Id],"disabled bridges");
                reject(()=>Routes.Parse(atlas,"Jita ↔ UnknownStar"));
                reject(()=>Routes.Parse(atlas,"Jita ↔ Jita"));
                var nfm=atlas.Find("NFM-0V");var h5=atlas.Find("H-5GUI");
                Check(nfm.Tint==h5.Tint && nfm.FactionId==0 && atlas.Find("H-PA29").FactionId==500010 && nfm.Tint!=atlas.Find("H-PA29").Tint,"null-sec and NPC palette");
                Check(atlas.Find("Amarr").Tint!=atlas.Find("Dodixie").Tint && atlas.Find("Amarr").FactionId==500003,"empire colors");
                var bridgeData=Feed.Json("{\"type_id\":35841,\"solar_system_id\":30000230,\"name\":\"NFM-0V » H-5GUI - Sample\"}");
                Check(BridgeSource.FromStructure(atlas,bridgeData)=="NFM-0V ↔ H-5GUI","validated ESI Ansiblex endpoints");
                bridgeData["type_id"]=123;
                Check(BridgeSource.FromStructure(atlas,bridgeData)==null,"ignore other structures");
                var onlineRows=BridgeSource.ParseFeed(atlas,"from,to\nNFM-0V,H-5GUI\nH-5GUI,NFM-0V\n# sample");
                Check(onlineRows=="NFM-0V ↔ H-5GUI","CSV subscription normalizes and deduplicates both directions");
                Check(BridgeSource.ParseFeed(atlas,"1020000333444 NFM-0V » H-5GUI - Test")==onlineRows,"game export subscription");
                Check(BridgeSource.ParseFeed(atlas,"{\"bridges\":[{\"from\":30000230,\"to\":\"H-5GUI\"},{\"from\":\"Jita\",\"to\":\"Tama\",\"disabled\":true}]}")==onlineRows,"JSON subscription resolves names and IDs");
                foreach(string rejected in new[]{"","<html>login</html>","NFM-0V,H-5GUI\nFake,Jita","[]","[{\"from\":\"Jita\"}]","Jita,Jita"}){
                    try{BridgeSource.ParseFeed(atlas,rejected);Check(false,"invalid subscription accepted");}catch(FormatException){passed++;}
                }
                foreach(string url in new[]{"http://example.org/list","file:///C:/sample.txt","https://user:pass@example.org","https://localhost/data"}){
                    try{BridgeSource.ValidateUrl(url);Check(false,"unsafe subscription accepted");}catch(FormatException){passed++;}
                }
                Check(Tactical.Fresh(DateTime.UtcNow.AddMinutes(-1).Ticks,30)&&!Tactical.Fresh(DateTime.UtcNow.AddHours(-25).Ticks,1440),"bridge TTL");
                var mapResources=typeof(Universe).Assembly.GetManifestResourceNames();
                Check(mapResources.Contains("Regions.tsv") && mapResources.Contains("TacticalMaps.tsv") && !mapResources.Contains("Dotlan.tsv") && !mapResources.Contains("Projection.tsv"),"only new map resources embedded");
                DiagramChecks(atlas);
                var plottedSystems=atlas.Stars.Values.Where(a=>a.Plotted).ToArray();
                Check(plottedSystems.Length>5000 && plottedSystems.All(a=>a.HasTopology && Math.Abs(a.TopologyX)<=1 && Math.Abs(a.TopologyY)<=1),"every plotted system has normalized topology coordinates");
                foreach(var groupByRegion in plottedSystems.GroupBy(a=>a.Region))
                    Check(groupByRegion.Select(a=>new System.Windows.Point(a.TopologyX,a.TopologyY)).Distinct().Count()==groupByRegion.Count(),"distinct regional positions: "+groupByRegion.Key);
                Check(Math.Abs(nfm.LightYears(h5)-8.61)<.01 && h5.LightYears(nfm)==nfm.LightYears(h5),"SDE 3D light years");
                Check(distances[atlas.Find("Perimeter").Id]==1 && distances[tama.Id]>1 && distances.Count>5000,"gate graph");
                VerifyColor(atlas);
                VerifyChannelEvents(atlas);
                VerifyScans(atlas);
                CheckAuthorBridges(atlas);CheckHullMemory(atlas);
                var logs=new LogBook(atlas);
                var move=logs.Parse("\uFEFF[ 2026.12.15 01:02:17 ] EVE系统 > 频道更换为本地：吉他*","Test",null,true);
                Check(move.At==jita && move.Kind=="移动","Chinese channel");
                var move2=logs.Parse("[ 2026.12.15 01:03:17 ] EVE System > Channel changed to Local : Tama","Test",null,true);
                Check(move2.At==tama,"English channel");
                var alerts=logs.Parse("[ 2026.12.15 01:04:17 ] Scout > Tama 5 Test Pilot nv","Test",jita,false);
                Check(alerts.Kind=="危险" && alerts.At==tama,"intel system parsing");
                var now=DateTime.UtcNow;
                Func<string,int,Signal> parseReport=(text,age)=>{
                    var e=logs.Parse("[ 2026.12.15 01:05:00 ] Echo > "+text,"Client",null,false);
                    e.Time=now.AddSeconds(-age);e.Channel="wc.Vale+Tr+Ge";return e;
                };
                var one=parseReport("Vex Marlow  T-ZWA1*",58);
                Check(Notable.Find("CHRiBBA")!="" && Notable.Find("Chribba II")=="" && Notable.Find("Bjornson Thellere")!="","notable exact character names");
                Check(Dashboard.ChannelTitle(new Signal{Pilot="Echo",KillReport=true})=="Echo：","KM reporter punctuation");
                var burst280=Enumerable.Range(1,5).Select(i=>new Battle{Id=i,SystemId=tama.Id,ShipId=22456,Time=now.AddSeconds(-i),Value=200000000}).ToArray();
                var br280=BattleSummary.Create(tama,burst280,now);
                Check(br280.Title.Contains("5 艘") && br280.Detail.Contains("1.00 B") && br280.Primary.Contains("/related/"+tama.Id+"/") && Uri.UnescapeDataString(br280.Backup).Contains("\"id\":"+tama.Id),"two BR destinations and value");
                Check(BattleSummary.Create(tama,burst280.Take(4).Concat(burst280.Take(1)),now)==null,"duplicate KM cannot create BR");
                foreach(long id in new long[]{670,33328,35832,0,60244}){burst280[0].ShipId=id;Check(BattleSummary.Create(tama,burst280,now)==null,"exclude non-ship "+id);}
                burst280[0].ShipId=22456;burst280[0].Npc=true;Check(BattleSummary.Create(tama,burst280,now)==null,"exclude NPC battle");
                burst280[0].Npc=false;burst280[0].SystemId=jita.Id;Check(BattleSummary.Create(tama,burst280,now)==null,"no cross-system battle");
                burst280[0].SystemId=tama.Id;burst280[0].Time=now.AddSeconds(-121);Check(BattleSummary.Create(tama,burst280,now)==null,"BR time limit");
                var link280=new EdgeItem(0,Cue.BattleReport,1,"","",primary:br280.Primary,backup:br280.Backup);
                Check(link280.Link!=null && link280.BackupLink!=null && new EdgeItem(0,Cue.BattleReport,1,"","",primary:"https://br.evetools.org.example.net").Link==null,"BR trusted hosts only");
                foreach(var suffix in new[]{" + DU"," du","＋DU","+Du"}){
                    var leave=parseReport("Vex Marlow"+suffix,1);
                    ChannelIntel.Context(leave,new[]{one}.ToList(),atlas);
                    Check(leave.At==one.At && leave.Kind=="安全" && ChannelIntel.ClearState(leave)=="去向不明","DU exact pilot "+suffix+" "+leave.Summary);
                    var gone=IntelFrame.Build(new[]{one,leave},now,75,true);
                    Check(gone.Missing.Contains(one.At.Id) && !gone.Risk.Contains(one.At.Id),"DU starts quiet period");
                }
                var stray=parseReport("Vex DU",1);ChannelIntel.Context(stray,new[]{one}.ToList(),atlas);
                var coloredDu=new ScreenFrame();coloredDu.Rows.Add(new[]{new ScreenWord("Vex",LinkInk.Entity),new ScreenWord("Marlow",LinkInk.Entity),new ScreenWord("DU",LinkInk.Plain)});
                var duRaw=parseReport("Vex Marlow DU",1);
                var duView=coloredDu.Match(atlas,new[]{duRaw},new string[0])[duRaw];
                ChannelIntel.Context(duView,new[]{one}.ToList(),atlas);
                Check(duView.At==one.At && duView.Kind=="安全","amber pilot and white DU");
                var otherPilot=parseReport("T-ZWA1 Other Pilot nv",4);otherPilot.Channel="Other";
                var multiDu=IntelFrame.Build(new[]{one,otherPilot,duView},now,75,true);
                Check(multiDu.Risk.Contains(one.At.Id) && !multiDu.Missing.Contains(one.At.Id),"DU preserves unrelated threats across channels");
                Check(stray.At==null && stray.Kind!="安全","partial pilot never clears a system");
                var scout272=parseReport("4-HWWF Vex Marlow Hound",8);
                Check(parseReport("4-HWWF ALT",1).Targets.Length==0 && parseReport("4-HWWF Vex Marlow alt Hound",1).Targets.SequenceEqual(new[]{"Vex Marlow"}),"standalone alt is not a pilot");
                Check(parseReport("4-HWWF BaltickMan Hound",1).Targets.Single()=="BaltickMan","alt substring stays intact");
                Check(parseReport("alt DU",1).DuPilot==null,"alt DU cannot clear a pilot");
                var altRow=new Signal{Text="4-HWWF Vex Marlow alt",Time=now,Colored=true};
                ChannelIntel.Analyze(atlas,altRow,false,null,new string[0],"4-HWWF | alt",new[]{"Vex Marlow","Alt"},true);
                Check(altRow.Targets.SequenceEqual(new[]{"Vex Marlow"}),"alt excluded even if OCR marks it as linked");
                var distances272=atlas.Distances(scout272.At);
                Func<int,int,Signal> tackle272=(d,age)=>parseReport(atlas.Stars[distances272.First(k=>k.Value==d).Key].Name+" Sabre",age);
                Func<Signal[],IntelFrame> joint272=rows=>IntelFrame.Build(rows,now,75,true);
                foreach(int d in new[]{0,1,2,3,4}){
                    var jointFrame=joint272(new[]{scout272,tackle272(d,3)});
                    Check(jointFrame.Watches.Any(w=>w.Confirmed && w.Name=="Vex Marlow")== (d<=3),"covert pair gate distance "+d+" "+String.Join(";",jointFrame.Watches.Select(w=>w.Detail)));
                }
                foreach(var invalid in new[]{tackle272(1,150),tackle272(2,-1),parseReport("4-HWWF no Sabre",1),parseReport("4-HWWF Onyx",2)})
                    Check(!joint272(new[]{scout272,invalid}).Watches.Any(w=>w.Confirmed),"no invalid pair "+invalid.Text);
                var dictor272=tackle272(2,5);
                Check(!joint272(new[]{scout272,dictor272,parseReport(dictor272.At.Name+" clr",1)}).Watches.Any(w=>w.Confirmed),"clr ends pairing");
                var anonymous272=joint272(new[]{parseReport("4-HWWF Hound Sabre",2)}).Watches.Single(w=>w.Confirmed);
                Check(anonymous272.Name=="","mixed anonymous pairing");
                var site272=new SoundSite("4-HWWF",1);site272.AddWatch(anonymous272);
                Check(site272.Confirmed.Count==1 && site272.Evidence.Single().Contains("联判"),"joint evidence in notification");
                var prefs272=new Settings();var panel272=new Dashboard(prefs272,false,atlas).Tactical;
                var joined272=joint272(new[]{scout272,dictor272}).Watches;
                panel272.RememberConfirmed(new[]{anonymous272});Check(prefs272.MarkedDroppers.Count==0,"no guessed pilot");
                panel272.RememberConfirmed(joined272);panel272.RememberConfirmed(joined272);
                Check(Settings.Parse(codec.Serialize(prefs272)).MarkedDroppers.Single()=="Vex Marlow","confirmed pilot saved once");
                panel272.SetPilotTag("Vex Marlow",PilotTag.Dropper);panel272.RememberConfirmed(joined272);
                Check(prefs272.MarkedDroppers.Count==0,"cancelled mark not replayed");
                var prefReview=new Settings();var reviewPanel=new Dashboard(prefReview,false,atlas).Tactical;
                var normalA=parseReport("4-HWWF Vex Marlow Hurricane",4);
                var normalB=parseReport("4-HWWF Vex Marlow Drake",2);
                var reviewBatch=new System.Collections.Generic.List<Signal>{scout272,dictor272,normalA,normalA.Clone()};
                reviewPanel.ShowLog(reviewBatch,"Test");reviewPanel.UpdateOverlay(now);
                Check(prefReview.HullReviews["Vex Marlow"].Ordinary==1 && reviewPanel.Chart.Intel.Watches.Any(w=>w.Confirmed),"one later ordinary hull plus replay stays confirmed");
                reviewBatch.Add(normalB);reviewPanel.ShowLog(reviewBatch,"Test");reviewPanel.UpdateOverlay(now);
                Check(reviewPanel.OrdinaryPilot("vex marlow") && prefReview.MarkedDroppers.Count==0 && reviewPanel.Chart.Intel.Watches.Count==0 && reviewPanel.Chart.Risk.Contains(normalA.At.Id),"two ordinary sightings restore ordinary danger");
                var restoredPanel=new Dashboard(Settings.Parse(codec.Serialize(prefReview)),false,atlas).Tactical;
                restoredPanel.ShowLog(reviewBatch,"Test");Check(restoredPanel.OrdinaryPilot("VEX MARLOW") && !restoredPanel.Chart.Intel.Watches.Any(),"downgrade persists across restart and replay");
                reviewBatch.Add(parseReport("4-HWWF Vex Marlow Hound",1));restoredPanel.ShowLog(reviewBatch,"Test");
                Check(!restoredPanel.OrdinaryPilot("Vex Marlow") && restoredPanel.Chart.Intel.Watches.Any(w=>w.Confirmed),"new covert hull reopens pairing");
                string hullPilot;
                foreach(string type in new[]{"Hound","Sabre","Onyx","Falcon","Rook","Crow"})
                    Check(CovertRules.HullEvidence(parseReport("4-HWWF Vex Marlow "+type,1),out hullPilot)!=1,"protected hull "+type);
                var groupA=new Signal{At=scout272.At,Time=now.AddSeconds(-10),Kind="危险",Targets=new[]{"Vex Marlow","Test Two","Test Three"}};
                var groupB=groupA.Clone();groupB.Time=now.AddSeconds(-2);groupB.At=atlas.Find("YMJG-4");
                Check(joint272(new[]{groupA,groupB}).SquadRows.Count==2,"three repeated pilots within region");
                Check(joint272(new[]{groupA,groupA.Clone()}).SquadRows.Count==0,"duplicate log is not a squad");
                groupB.At=atlas.Find("Jita");Check(joint272(new[]{groupA,groupB}).SquadRows.Count==0,"no cross-region squad");
                var originReport=parseReport("H-5GUI* Bink Wang",18);
                var wentReport=parseReport("Bink Wang hound, went FH-",2);
                ChannelIntel.Context(wentReport,new[]{originReport}.ToList(),atlas);
                Check(wentReport.At==h5 && wentReport.Inferred && wentReport.Summary.Contains("前往 FH-TTC") && wentReport.Hull=="猎犬级" && wentReport.Targets.SequenceEqual(new[]{"Bink Wang"}),"went FH- is a direction, not an arrival or pilot");
                var pilotWatch=IntelFrame.Build(new[]{originReport,wentReport},now,75,true).Watches.Single();
                Check(pilotWatch.Name=="Bink Wang" && pilotWatch.Latest.At==h5,"single named Hound watch reaches verification");
                const string binkStats=@"{""type"":""characterID"",""id"":2114061886,""info"":{""name"":""Bink Wang""},""activityTags"":{""blops"":7},""cyno"":{""count"":2,""standard"":2,""covert"":0,""industrial"":0}}";
                pilotWatch.Tags=Threat.ParseTags(binkStats,2114061886,pilotWatch.Name);
                Check(pilotWatch.HasCovertHistory && pilotWatch.Level=="有隐投记录" && pilotWatch.Help.Contains("BLOPS+CYNO") && pilotWatch.Tags.Blops==7 && pilotWatch.Tags.Cyno==2,"Bink Wang independent zKB counters");
                reject(()=>Threat.ParseTags(binkStats.Replace("count", "missing"),2114061886,"Bink Wang"));
                reject(()=>Threat.ParseTags(binkStats,2114061886,"went FH"));
                var hurricanes=parseReport("3A1P-N BaltickMan +16 hurricanes",1);
                Check(hurricanes.At==atlas.Find("3A1P-N") && hurricanes.Hull=="暴风级" && hurricanes.Targets.SequenceEqual(new[]{"BaltickMan"}) && hurricanes.Quantity=="+16" && hurricanes.Crowd,"plural hurricanes is a hull, not a second hostile pilot");
                foreach(string hullCase in new[]{"HURRICANES=暴风级","Hurricane Fleet Issues=暴风级舰队型","Helios=太阳神级","Proteus=海神级","Deimos=戴默斯级","Helioses=太阳神级","harpies=女妖级","feroxes=猛鲑级","Ospreys=鱼鹰级"}){
                    var parts=hullCase.Split('=');var parsed=parseReport("3A1P-N BaltickMan +16 "+parts[0],1);
                    Check(parsed.Hull==parts[1] && parsed.Targets.SequenceEqual(new[]{"BaltickMan"}),"preserve exact name before plural: "+parts[0]);
                }
                Check(parseReport("3A1P-N HurricanesX +16",1).Hull=="" && parseReport("3A1P-N The Hurricanes +16",1).Hull=="","do not stem inside names");
                Check(parseReport("3A1P-N no hounds no prospects",1).WatchReason=="","negated plural hulls do not trigger scouts");
                Check(parseReport("T-ZWA1* +10 nv",1).Crowd && !parseReport("T-ZWA1* +9 nv",1).Crowd,"deep red threshold");
                foreach(string value in new[]{"10", "2000", "-20", "+500 km", "+12:30", "500 ISK", "-3人", "+20 M ISK", "+3+", "2000人民币", "第20名", "+3.5", "12:30+", "x500 km", "10+ ISK", "AX3", "3x4"}){
                    var ignored=parseReport("T-ZWA1* "+value+" nv",1);
                    Check(ignored.Quantity=="" && !ignored.Crowd,"non-headcount: "+value);
                }
                foreach(string value in new[]{"x3","X3","x 3","×3","3x","3×","3个","3艘"}){
                    var counted=parseReport("T-ZWA1* "+value+" nv",1);
                    Check(counted.Quantity=="3" && !counted.Crowd && counted.Targets.Length==0,"headcount, not pilot: "+value);
                }
                foreach(string value in new[]{"x20","20个","20艘"}){
                    var group=parseReport("T-ZWA1* "+value+" nv",1);
                    Check(group.Quantity=="20" && group.Crowd,"explicit crowd: "+value);
                }
                Check(parseReport("T-ZWA1* +5艘 nv",1).Quantity=="+5","ship unit preserves a signed increase");
                var tenPlus=parseReport("T-ZWA1* 10+ nv",1);
                Check(parseReport("T-ZWA1* 10+",1).Kind=="危险" && parseReport("T-ZWA1* x3",1).Kind=="危险","marked counts suffice without nv");
                var multiplierReport=parseReport("Jita x3 Kira Vale nv",1);
                Check(multiplierReport.At==jita && multiplierReport.Quantity=="3","multiplier before a pilot surname that is also a system");
                Check(tenPlus.Quantity=="10+" && tenPlus.Crowd && parseReport("T-ZWA1* 10＋ nv",1).Quantity=="10+","postfix plus reaches crowd threshold");
                Check(parseReport("T-ZWA1* +3 nv",1).Quantity=="+3" && parseReport("T-ZWA1* 42 x3 nv",1).Quantity=="3","prefix plus and multiplier after incidental number");
                var largeFleet=parseReport("T-ZWA1* 2000人 nv",1);
                Check(largeFleet.Quantity=="2000" && largeFleet.Crowd && largeFleet.Summary.Contains("2000人"),"explicit four-digit headcount");
                var countSite=new SoundSite("T-ZWA1",1);
                countSite.AddReport(parseReport("T-ZWA1* 2000 nv",1));
                Check(countSite.Count==1 && parseReport("T-ZWA1* 2000",1).Kind!="危险","bare numbers cannot inflate an alarm or create a threat alone");
                countSite.AddReport(tenPlus);
                Check(countSite.Count==10,"postfix plus contributes its lower bound to audio headcount");
                countSite.AddReport(parseReport("T-ZWA1* 12名敌对",1));
                Check(countSite.Count==12,"explicit pilot unit contributes to audio headcount");
                Check(parseReport("T-ZWA1* 42 ＋12 nv",1).Quantity=="+12" && parseReport("T-ZWA1* 7 人 nv",1).Quantity=="7","ignore incidental numbers before a real headcount");
                report.Incomplete=false;
                Check(parseReport(report.Message,1).Quantity=="5","copied report round-trips an absolute count");
                Check(parseReport("T-ZWA1*  Vex Marlow  Redeemer",1).HighValue && parseReport("T-ZWA1*  帕拉丁级",1).HighValue &&
                    !parseReport("T-ZWA1*  Vex Marlow Sabre",1).HighValue,"valuable reported hulls only");
                Check(Ships.Name(33697)=="掘金者级" && Ships.Description(33697).Contains("掘金者") && Ships.Name(0)==null,"embedded Chinese ship catalog");
                Check(parseReport("T-ZWA1* Vex Marlow Vexor Navy Issue",0).Hull=="狂怒者级海军型","longest ship first translated to Chinese");
                Check(parseReport("T-ZWA1* Vex Marlow  掘金者级",0).Hull=="掘金者级","SDE Chinese ship name");
                foreach(var keyword in new[]{"dropper","投子","隐投","掘金","prospect","Prospect作战探针","combat scanner probes","战斗探针","blops"}){
                    var suspect=parseReport("T-ZWA1*  Vex Marlow  "+keyword,0);
                    var watched=IntelFrame.Build(new[]{suspect},now,75,true).Watches;
                    Check(suspect.WatchReason!="" && watched.Count==1 && watched[0].Name=="Vex Marlow","watch exact target "+keyword);
                }
                foreach(string keyword in new[]{"秃鹰","秃鹰级","太阳神","太阳神级","咒逐","猎豹","猎犬","纳美西斯","净化","蝎尾怪","安抚者","克雷默斯","凯帝斯","收藏家","九头蛇","侧进蛇","Buzzard","Helios","Anathema","Cheetah","Nemesis","Manticore","Hound","Purifier","Chremoas","Caedes","Pacifier","Virtuoso","Hydra","Sidewinder","隐轰","隐形特勤舰","covert ops","covops","stealth bomber","bombers"}){
                    var intel=parseReport("T-ZWA1*  Vex Marlow  "+keyword,0);
                    Check(intel.Hull!="" && intel.WatchReason!="" && intel.Targets.Single()=="Vex Marlow" && !intel.HighValue,"scout tag "+keyword);
                }
                foreach(string negative in new[]{"不是秃鹰","没有隐轰","not a Helios","no bombers","Heron","Rifter","Houndish"})
                    Check(parseReport("T-ZWA1*  Vex Marlow  "+negative,0).WatchReason=="","avoid scout false alarm "+negative);
                var tagged=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase){"vex marlow"};
                var manual=IntelFrame.Build(new[]{one},now,75,true,150,600,tagged);
                Check(manual.Watches.Single().Manual && !manual.Watches.Single().HasCovertHistory && one.WatchReason=="","manual watch is not historical evidence");
                var fleet=parseReport("T-ZWA1* 2 Alpha, Bravo  Buzzard",1);
                tagged.Add("Bravo");
                Check(IntelFrame.Build(new[]{fleet},now,75,true,150,600,tagged).Watches.Single().Name=="Bravo","manual watch respects a single marked fleet member");
                Check(!IntelFrame.Build(new[]{one,parseReport("T-ZWA1 clr",0)},now,75,true,150,600,tagged).Watches.Any() && tagged.Contains("Vex Marlow"),"clr clears last location not saved tag");
                Check(!IntelFrame.Build(new[]{one},now.AddSeconds(600),75,true,150,600,tagged).Risk.Any(),"expired manual position");
                var linkedName=parseReport("T-ZWA1* Kira Vale dropper",8);
                Check(linkedName.At==one.At && linkedName.Targets.Single()=="Kira Vale","linked system resolves pilot surname");
                var note=parseReport("Vex Marlow dropper",20);
                Check(IntelFrame.Build(new[]{note},now,75,true).Watches.Count==0 &&
                    IntelFrame.Build(new[]{note,parseReport("T-ZWA1* Vex Marlow",0)},now,75,true).Watches.Single().Latest.At==one.At,
                    "unlocated warning waits for a sighting");
                var suspectReport=parseReport("T-ZWA1* Vex Marlow Prospect作战探针",100);
                var again=parseReport("C-FP70* Vex Marlow nv",8);
                var latestWatch=IntelFrame.Build(new[]{suspectReport,again},now,45,true);
                Check(latestWatch.Watches.Single().Latest.At==again.At && latestWatch.Watches[0].Evidence.Hull=="掘金者级" &&
                    !latestWatch.Risk.Contains(suspectReport.At.Id),"watch transfer and evidence");
                Check(IntelFrame.Build(new[]{suspectReport,again},now.AddSeconds(500),45,true).Watches.Count==0,"unconfirmed sightings do not renew suspicion");
                Check(IntelFrame.Build(new[]{suspectReport,again,parseReport("C-FP70 clr",0)},now,45,true).Watches.Count==0,"clr releases watch");
                var probeReport=parseReport("4-HWWF combat probes",0);
                Check(probeReport.Targets.Length==0 && probeReport.Hull=="" && IntelFrame.Build(new[]{probeReport},now,45,true).Watches.Single().Name=="","probe report not a Probe ship or author");
                Check(IntelFrame.Build(new[]{probeReport},now.AddSeconds(150),45,true).Watches.Count==0,"anonymous watch expires as ordinary alert");
                Check(parseReport("4-HWWF Vex Marlow not a dropper",0).WatchReason=="" && parseReport("4-HWWF 不是隐投",0).WatchReason=="","negation");
                Check(IntelFrame.Build(new[]{parseReport("4-HWWF 2 Alpha, Bravo dropper",0)},now,45,true).Watches.Single().Name=="","no blanket attribution");
                Check(IntelFrame.Build(new[]{parseReport("4-HWWF Prospect?",0),parseReport("4-HWWF kill: Prospect",0)},now,45,true).Watches.Count==0,"questions and kill links are not watches");
                var followup=parseReport("投子",40);ChannelIntel.Context(followup,new[]{one}.ToList());
                Check(followup.At==one.At && followup.Targets.SequenceEqual(one.Targets) && followup.Inferred,"related follow-up");
                var oldDanger=parseReport("T-ZWA1* Vex Marlow nv",149);
                Check(IntelFrame.Build(new[]{oldDanger},now,75,true).Strength[one.At.Id]<.01 &&
                    !IntelFrame.Build(new[]{oldDanger},now.AddSeconds(1),75,true).Risk.Any(),"comet fades then expires without clr");
                Check(IntelFrame.Build(new[]{oldDanger,one},now,75,true).Strength[one.At.Id]>.5,"renew by new report");
                var two=parseReport("C-FP70*  Vex Marlow  Sabre",28);
                var three=parseReport("ZA0L-U*  Vex Marlow  Sabre",3);
                Check(one.Targets.Single()=="Vex Marlow" && two.Targets.Single()==one.Targets.Single() && two.Hull=="剑齿虎级","linked names before and after systems with Chinese ship");
                // #8: Follow-up with only "pilot + ship" from another reporter attaches to the active system.
                var pilotShipFollow=parseReport("Vex Marlow Sabre",10);pilotShipFollow.Pilot="SecondScout";
                ChannelIntel.Context(pilotShipFollow,new[]{one}.ToList());
                Check(pilotShipFollow.At==one.At && pilotShipFollow.Inferred && pilotShipFollow.Kind=="危险" && pilotShipFollow.Hull=="剑齿虎级","pilot+ship follow-up inferred across reporters");
                // #11: New accurate ID replaces old inaccurate/ambiguous ID; already-identified spaced ID is never overwritten.
                var oldBroken=parseReport("T-ZWA1* 2 Vex Marlow Kira Vale nv",30);
                var newFixed=parseReport("T-ZWA1* Vex Marlow Sabre",5);
                var fixedFrame=IntelFrame.Build(new[]{oldBroken,newFixed},now,75,true);
                Check(fixedFrame.ActiveReports[one.At.Id].Targets.Single()=="Vex Marlow" && fixedFrame.ActiveReports[one.At.Id].Hull=="剑齿虎级","new accurate ID replaces old ambiguous entry");
                var firstSpaced=parseReport("T-ZWA1* Vex Marlow nv",25);
                var secondNoisy=parseReport("T-ZWA1* Vex Sabre",4);
                var lockedFrame=IntelFrame.Build(new[]{firstSpaced,secondNoisy},now,75,true);
                Check(lockedFrame.ActiveReports[one.At.Id].Targets.Single()=="Vex Marlow" && lockedFrame.ActiveReports[one.At.Id].Hull=="剑齿虎级","already-identified spaced ID preserved on second report");
                // #14: Confirmed shuttle gets low-priority bubble; subsequent other hull restores normal priority.
                var shuttleRep=parseReport("T-ZWA1* Vex Marlow Caldari Shuttle",20);
                var shuttleFrame=IntelFrame.Build(new[]{shuttleRep},now,75,true);
                Check(shuttleRep.IsShuttle && shuttleFrame.Shuttles.Contains(one.At.Id) && shuttleFrame.LowPriority.Contains(one.At.Id),"confirmed shuttle is low priority");
                var upgradedHull=parseReport("T-ZWA1* Vex Marlow Sabre",2);
                var restoredFrame=IntelFrame.Build(new[]{shuttleRep,upgradedHull},now,75,true);
                Check(!restoredFrame.Shuttles.Contains(one.At.Id) && !restoredFrame.LowPriority.Contains(one.At.Id),"subsequent other hull restores normal priority");
                var trip=new[]{one,two,three};
                var singleTrip=IntelFrame.Build(new[]{parseReport("T-ZWA1* +1 Vex Marlow nv",58),two},now,75,true);
                Check(singleTrip.Tracks.Count==1 && !singleTrip.Risk.Contains(one.At.Id),"+1 preserves single pilot tracking");
                var plotted=IntelFrame.Build(trip,now,75,true);
                Check(plotted.Tracks.Single().Stops.SequenceEqual(trip) && plotted.Bubbles.Single()==three && plotted.Risk.SetEquals(new[]{three.At.Id}),"latest pilot location with three stops");
                Check(IntelFrame.Build(trip,now,75,false).Tracks.Count==0,"disable motion");
                Check(IntelFrame.Build(trip,now.AddSeconds(72),75,true).Bubbles.Count==0 && IntelFrame.Build(trip,now.AddSeconds(72),75,true).Risk.Contains(three.At.Id),"timed bubbles leave risk marker");
                Check(IntelFrame.Build(trip,now.AddMinutes(16),75,true).Risk.Count==0,"stale reports expire");
                var clrReport=parseReport("ZA0L-U* clr",1);
                var cleared=IntelFrame.Build(trip.Concat(new[]{clrReport}),now,75,true);
                Check(cleared.Tracks.Count==0 && cleared.Risk.Count==0 && cleared.Missing.Contains(three.At.Id) && cleared.Bubbles.Single().Kind=="离开本地" && cleared.Bubbles.Single().Summary=="离开本地" && cleared.Bubbles.Single().PendingClear,"clr marks departure during the three-minute quiet period");
                Check(IntelFrame.Build(new[]{parseReport("ZA0L-U* safe",1)},now,75,true).Bubbles.Single().Kind=="去向不明","non-clr status retains its own label");
                foreach(string clearWord in new[]{"clear","已清","清空"})
                    Check(IntelFrame.Build(new[]{parseReport("ZA0L-U* "+clearWord,1)},now,75,true).Bubbles.Single().Kind=="离开本地","clear synonym: "+clearWord);
                var inferredClear=parseReport("CLR!",1);
                ChannelIntel.Context(inferredClear,new[]{three}.ToList());
                Check(inferredClear.Inferred && inferredClear.At==three.At && inferredClear.Summary.Contains("离开本地"),"standalone CLR follows the same reporter's previous location");
                var safeAfter3Min=IntelFrame.Build(trip.Concat(new[]{clrReport}),now.AddSeconds(180),75,true);
                Check(safeAfter3Min.Missing.Count==0 && safeAfter3Min.SafeConfirmed.ContainsKey(three.At.Id) && safeAfter3Min.Bubbles.Single().Kind=="安全" && safeAfter3Min.Bubbles.Single().Summary=="星系安全","3 minutes quiet after clr confirms system safe");
                var resumedAfterClr=IntelFrame.Build(trip.Concat(new[]{clrReport,parseReport("ZA0L-U* Vex Marlow nv",0)}),now.AddSeconds(5),75,true);
                Check(resumedAfterClr.Missing.Count==0 && resumedAfterClr.Risk.Contains(three.At.Id),"new intel cancels missing state");
                Check(IntelFrame.Build(new[]{one,parseReport("C-FP70*  Drifter Two",2)},now,75,true).Tracks.Count==0,"reporter not a target");
                Check(IntelFrame.Build(new[]{one,parseReport("Jita Vex Marlow nv",1)},now,75,true).Tracks.Count==0,"non-adjacent not joined");
                Check(IntelFrame.Build(new[]{parseReport("T-ZWA1  Vex Marlow",200),three},now,75,true).Tracks.Count==0,"gap resets trail");
                Check(parseReport("T-ZWA1 clr?",0).Kind=="询问" && parseReport("T-ZWA1 not clear",0).Kind=="危险","questions and negative clears");
                Check(parseReport("主赏金池：120 万  T-ZWA1*",0).Kind=="发言" && parseReport("频道置顶信息：范例 T-ZWA1 clr",0).At==null,"ignore topic and bounty");
                Check(parseReport("T-ZWA1* kill: Test Pilot (Sabre)",0).Kind=="战报","kill links not live threats");
                Check(parseReport("T-ZWA1 to C-FP70",0).At==null && parseReport("5+ nv",0).At==null,"do not guess missing or ambiguous systems");
                var mixedNames=parseReport("NFM-0V 5 Vex Marlow Kira Vale nv",1);
                Check(mixedNames.Summary.Contains("Vex Marlow Kira Vale") && mixedNames.Targets.Length==0,"ambiguous names remain visible without speculative links");
                Check(parseReport("T-ZWA1* Kill: Example (Sabre) CLR",0).Kind=="安全","explicit clear following kill");
                var stale=trip.Concat(new[]{parseReport("ZA0L-U*  Vex Marlow",0)});
                Check(IntelFrame.Build(stale,now.AddSeconds(73),75,true).Tracks.Count==0,"stationary reports do not extend stale motion");
                var camp=parseReport("4-HWWF* 5+ gate camp nv",0);
                Check(camp.Quantity=="5+" && camp.Targets.Length==0 && camp.Summary.Contains("堵门"),"postfix headcount retains gate camp without adding a pilot");
                Check(parseReport("NFM-0V +33",0).Quantity=="+33" && parseReport("NFM-0V 500KM",0).Quantity=="","count vs range");
                Check(parseReport("戴默斯级*  Vex Marlow  T-ZWA1*",0).Targets.Single()=="Vex Marlow","localized ship name");
                var extraShip=parseReport("苍鹭级*",32);
                ChannelIntel.Context(extraShip,trip.Take(1).ToList());
                Check(extraShip.At==one.At && extraShip.Inferred && extraShip.Hull=="苍鹭级","hull followup inferred");
                var unrelated=parseReport("clr",20);unrelated.Pilot="Other";
                ChannelIntel.Context(unrelated,trip.Take(1).ToList());
                Check(unrelated.At==null,"unrelated clear not applied");
                var cfg=Settings.Parse("{\"Version\":2}");
                Check(cfg.EffectiveChannels()=="wc.Vale" && cfg.BubbleSeconds==75 && cfg.TrackReports,"default intel rules");
                cfg.ChannelKeys="";Check(cfg.EffectiveChannels()=="","explicit opt out");
                var rulesPath=Path.Combine("check","intel-logs");
                Directory.CreateDirectory(rulesPath);
                string synthetic="[ 2026.12.15 01:02:03 ] Scout > NFM-0V*  Vex Marlow nv\r\n[ 2026.12.15 01:02:15 ] Scout > MY-T2P  4+  gate camp\r\n[ 2026.12.15 01:02:20 ] Scout > NFM-0V clr\r\n";
                foreach(string file in new[]{"wc.Vale+Tr+Ge_20261215_010200_111.txt","wc.Vale+Tr+Ge_20261215_010200_222.txt","Other_20261215_010200_333.txt"})
                    File.WriteAllText(Path.Combine(rulesPath,file),synthetic,System.Text.Encoding.Unicode);
                var matching=new LogBook(atlas);
                matching.Update(rulesPath,"wc.vale，警报");
                Check(matching.Intel.Count==3 && matching.Intel.All(r=>r.Channel=="wc.Vale+Tr+Ge"),"partial channel keyword and multiple clients deduplicated");
                matching.Update(rulesPath,"wc.Vale","CAMP,诱导");
                Check(matching.Intel.Count==2 && matching.Intel.Any(e=>e.Kind=="安全"),"body filter reapplied, clears preserved");
                matching.Update(rulesPath,"unrelated");
                Check(matching.Intel.Count==0 && matching.Events.Count==0,"changing channel clears stale reports");
                var localPath=Path.Combine("check","sample-logs");
                Directory.CreateDirectory(localPath);
                var sampleFile=Path.Combine(localPath,"本地_20261215_010217_0001.txt");
                File.WriteAllText(sampleFile,"  Listener: Test\r\n\uFEFF[ 2026.12.15 01:02:17 ] EVE系统 > 频道更换为本地：吉他*\r\n[ 2026.12.15 01:03:00 ] Test > ",System.Text.Encoding.Unicode);
                logs.Update(localPath,"");
                Check(logs.Positions.Count==1 && logs.Positions[0].At==jita && logs.Events.Count==1,"streaming partial record");
                Check(WindowGuard.PilotFromTitle("EVE - Test Pilot")=="Test Pilot" && WindowGuard.PilotFromTitle("EVE")=="" && WindowGuard.PilotFromTitle("Other - Test")=="","only EVE pilot titles");
                var moving=new[]{new Signal{Pilot="Test Two",Time=now,At=tama},new Signal{Pilot="Test",Time=now.AddSeconds(-10),At=jita}};
                Check(Tactical.PositionFor(moving,"test",now)==jita && Tactical.PositionFor(moving,"TEST TWO",now)==tama && Tactical.PositionFor(moving,"Tes",now)==null,"focus matches pilot exactly, not most recent log or prefix");
                Check(Tactical.PositionFor(moving,"Test",now.AddDays(2))==null,"reject stale client log position");
                File.AppendAllText(sampleFile,"Tama clear\r\n",System.Text.Encoding.Unicode);
                logs.Update(localPath,"");logs.Update(localPath,"");
                Check(logs.Events.Count==2 && logs.Events.First().Kind=="安全","incremental log deduplication");
                var sampleKill=Battle.Parse("{\"killmail_id\":10,\"sequence_id\":50,\"esi\":{\"killmail_time\":\"2026-12-15T00:03:04Z\",\"solar_system_id\":30000142,\"victim\":{\"ship_type_id\":585}},\"zkb\":{\"totalValue\":75000000,\"npc\":false,\"attackerCount\":3}}");
                Check(sampleKill.Link=="https://zkillboard.com/kill/10/" && sampleKill.Amount.Contains("75"),"r2z2");
                if(File.Exists("check/kill.json")){
                    var actual=Battle.Parse(File.ReadAllText("check/kill.json"));
                    Check(actual.Id>0 && actual.Seq>0 && atlas.Stars.ContainsKey(actual.SystemId),"real zKB payload");
                }
                Check(Feed.Backoff(1)>=6 && Feed.Backoff(4)>Feed.Backoff(1),"R2Z2 backoff");
                if(args.Length>0){
                    var root=Path.Combine("check","feed-test");
                    Directory.CreateDirectory(root);
                    string seed=Path.Combine(root,"r2z2.position");
                    if(!File.Exists(seed) && File.Exists("check/kill.json")){
                        var start=Battle.Parse(File.ReadAllText("check/kill.json"));
                        File.WriteAllText(seed,(start.Seq+1)+" "+DateTimeOffset.UtcNow.ToUnixTimeSeconds()+" 0 0");
                    }
                    var streamed=new System.Collections.Generic.List<Battle>();
                    using(var quit=new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(48))){
                        try{
                            Feed.Run(b=>{streamed.Add(b);if(streamed.Count==2)quit.Cancel();},
                                msg=>Console.WriteLine("Feed: "+msg),quit.Token,root).GetAwaiter().GetResult();
                        }catch(OperationCanceledException){}
                    }
                    Check(streamed.Count==2 && streamed[1].Seq==streamed[0].Seq+1,"live sequential feed");
                    var kb=streamed[0];
                    Check(File.ReadAllText(seed).StartsWith((streamed[1].Seq+1)+" "),"resume position");
                    var types=Feed.ShipNames(new[]{kb.ShipId},System.Threading.CancellationToken.None).GetAwaiter().GetResult();
                    Check(types.ContainsKey(kb.ShipId),"live type name");
                    Console.WriteLine("Live feed tested: "+kb.Link+" / "+types[kb.ShipId]);
                }
                tactical.Window.Width=1618;tactical.Window.Height=960;
                Func<Tuple<string,string>> distanceHud=()=>board.Main.Get<Border>("Plot").Tag as Tuple<string,string>;
                Check(distanceHud().Item2=="未定位","unknown origin is not displayed as zero");
                move.Time=DateTime.UtcNow.AddMinutes(-4);alerts.Time=DateTime.UtcNow.AddMinutes(-2);
                tactical.ChooseHome(new System.Collections.Generic.List<Signal>{move},false);
                Check(tactical.Chart.Projecting && tactical.Chart.Home==jita && tactical.Chart.Selected.Name=="4-HWWF","asynchronous position retains default umbrella");
                var expectedLy=jita.LightYears(tactical.Chart.Selected).ToString("0.00",System.Globalization.CultureInfo.InvariantCulture)+" 光年";
                tactical.Chart.Pointed(jita);Check(distanceHud().Item2==expectedLy,"pinned distance ignores hover and uses home not rally");tactical.Chart.Pointed(null);
                board.Main.Get<Button>("Locate").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(!tactical.Chart.Projecting && tactical.Chart.Selected==jita,"return to home from 4-H");
                Check(distanceHud().Item2=="0.00 光年","selected origin has zero distance");
                tactical.ShowLog(new System.Collections.Generic.List<Signal>{alerts,move},"模拟频道 布局测试");
                var shipLabels=new[]{"Rifter","Caracal","Venture","Capsule","Ishtar","Drake","Merlin","Manticore","Condor","Moa","Jackdaw"};
                int counter=0;
                var hubVale=atlas.Find("4-HWWF");var hubTribute=atlas.Find("W6VP-Y");var hubGem=atlas.Find("FDZ4-A");
                var branchStar=atlas.Stars.Values.First(a=>a.Region=="血脉" && a.Plotted);
                var fadeStar=atlas.Stars.Values.First(a=>a.Region=="斐德" && a.Plotted);
                Func<Star,int> kbGroup=s=>tactical.KbGroupOf(new Battle{SystemId=s.Id});
                Check(StarChart.CorePanelIds().Where(id=>atlas.Stars[id].IsLowSec).Count(id=>kbGroup(atlas.Stars[id])==0)==11,"core zKB covers 11 lowsec approaches");
                Check(StarChart.CorePanelIds(true).Count(id=>atlas.Stars[id].IsLowSec && kbGroup(atlas.Stars[id])==0)==19 && kbGroup(atlas.Find("Horkkisen"))==0,"core includes the ring low-sec systems without duplicates");
                Check(kbGroup(atlas.Find("Saranen"))==2 && kbGroup(atlas.Find("Mantenault"))==2 && kbGroup(jita)==-1,"west lowsec gate neighbours only");
                foreach(var star in new[]{hubVale,hubTribute,hubGem,jita,tama,atlas.Find("Amarr")}){
                    var testKill=new Battle{Id=100+counter,Time=DateTime.UtcNow.AddSeconds(-counter*10),SystemId=star.Id,Attackers=3+counter,
                        Value=(counter+1)*44620000,Ship=shipLabels[counter%shipLabels.Length]};
                    tactical.Add(testKill);tactical.Add(testKill);counter++;
                }
                tactical.PaintFeed(true);
                var feed=tactical.Window.Get<ListBox>("Battles");
                var visible=feed.Items.Cast<KillRow>().ToArray();
                Check(visible.Length==3 && visible.All(r=>new[]{"静寂谷","特布特","对舞之域"}.Contains(atlas.Stars[r.Kill.SystemId].Region)) && visible.Select(r=>r.Kill.Id).Distinct().Count()==visible.Length,"default zKB tab shows Vale+Tribute+Geminate with deduplicated IDs");
                Check(visible.Any(r=>r.RegionTag=="谷") && visible.Any(r=>r.RegionTag=="特") && visible.Any(r=>r.RegionTag=="对"),"zKB rows carry short region tags for all 3 core regions");
                Check((string)board.Main.Get<Button>("Locate").Content=="我的位置","Locate button restored to 我的位置");
                // #3: Outer tabs show red dots on unseen kills and clear them when visited; burst >=5 triggers special sound.
                var dotNorth=board.Main.Get<System.Windows.Shapes.Ellipse>("KbDotNorth");
                var dotWest=board.Main.Get<System.Windows.Shapes.Ellipse>("KbDotWest");
                Check(dotNorth.Visibility==Visibility.Collapsed && dotWest.Visibility==Visibility.Collapsed,"outer dots start hidden");
                tactical.Add(new Battle{Id=201,Time=DateTime.UtcNow,SystemId=branchStar.Id,ShipId=585,Attackers=2});
                Check(dotNorth.Visibility==Visibility.Visible && board.BurstCuesPlayed==0,"unseen North kill shows red dot without burst alarm");
                Check(board.Main.Get<System.Windows.Shapes.Ellipse>("MapDotNorth").Visibility==Visibility.Collapsed,"north map has no unread dot");
                board.Main.Get<Button>("KbTabNorth").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(dotNorth.Visibility==Visibility.Collapsed && feed.Items.Count==1 && ((KillRow)feed.Items[0]).Place==branchStar.Name,"visiting North tab clears red dot and shows Branch kill");
                for(int k=0;k<5;k++)tactical.Add(new Battle{Id=300+k,Time=DateTime.UtcNow.AddSeconds(-k*5),SystemId=fadeStar.Id,ShipId=585,Attackers=4,Npc=false});
                Check(dotWest.Visibility==Visibility.Visible && board.BurstCuesPlayed==1,"5 PvP kills in West outer group shows red dot and plays burst cue");
                Check(board.Main.Get<System.Windows.Shapes.Ellipse>("MapDotWest").Visibility==Visibility.Collapsed,"west map has no unread dot");
                board.Main.Get<Button>("KbTabWest").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(dotWest.Visibility==Visibility.Collapsed && feed.Items.Count==5,"visiting West tab clears red dot");
                board.Main.Get<Button>("KbTabCore").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Render(tactical.Window,"map");
                Action<string> nav=key=>board.Main.Get<Button>(key).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                nav("All");Render(tactical.Window,"universe");
                var chart=tactical.Chart;
                var anchorAt=chart.Project(jita);double oldZoom=chart.Zoom;
                chart.Scale(1.22,anchorAt);
                Check((chart.Project(jita)-anchorAt).Length<.00001 && chart.Zoom>oldZoom,"cursor anchored zoom");
                chart.Scale(100000);Check(chart.Zoom<=1250,"zoom bounded");
                chart.Scale(.000001);Check(chart.Zoom>=2,"zoom out bounded");
                settings.FeedBridges="Tama ↔ Jita";settings.EsiBridges="Jita ↔ Tama";
                settings.FeedUpdated=settings.BridgeUpdated=DateTime.UtcNow.Ticks;
                settings.UseBridges=true;tactical.RebuildRoutes();
                Check(chart.Links.Count==1&&tactical.Network.Distance[tama.Id]==1,"two online sources merge into one active route");
                settings.FeedUpdated=DateTime.UtcNow.AddHours(-25).Ticks;tactical.RebuildRoutes();
                Check(chart.Links.Count==1,"stale subscription keeps fresh ESI");
                settings.BridgeUpdated=settings.FeedUpdated;tactical.RebuildRoutes();
                Check(chart.Links.Count==0&&tactical.Network.Distance[tama.Id]==distances[tama.Id],"expired online data removed from pathfinding");
                string testList=Path.Combine("check","personal-test.txt");
                File.WriteAllText(testList,"jita tama\nTama Jita");
                tactical.LoadPersonal(testList);tactical.RebuildRoutes();
                Check(chart.Links.Count==1 && tactical.Network.Distance[tama.Id]==1,"load personal list and merge reverse lines");
                File.WriteAllText(testList,"Jita UnknownSystem");
                Check(tactical.LoadPersonal(testList).Contains("读取失败"),"reject broken personal list");
                tactical.RebuildRoutes();
                Check(chart.Links.Count==1,"preserve last valid personal list on failed reload");
                settings.Bridges="Jita ↔ Tama";settings.UseBridges=true;tactical.RebuildRoutes();
                Check(chart.Links.Count==1,"manual and private routes deduplicated");
                File.WriteAllText(testList,"");tactical.LoadPersonal(testList);
                settings.Bridges="";tactical.RebuildRoutes();
                Check(chart.Links.Count==0,"empty file clears personal list");
                settings.Bridges="Jita ↔ Tama";settings.UseBridges=false;tactical.RebuildRoutes();
                foreach(var term in new[]{"ansi","ANSIBLEX","跳桥"}){
                    var atBridge=parseReport("Tama* Sabre "+term,1);
                    Check(atBridge.Targets.Length==0 && atBridge.BridgeHint(chart.BridgeEndpoints)=="跳桥可能被堵","bridge terms are not pilot names: "+term);
                    Check(parseReport("Tama* Hound "+term,1).BridgeHint(chart.BridgeEndpoints)=="跳桥","bridge mention alone is not a blockade: "+term);
                }
                foreach(var hullName in new[]{"轻拦","dictors","interdictor","Flycatcher","Heretic","Eris","Sabres"})
                    Check(parseReport("Jita* "+hullName,1).BridgeHint(chart.BridgeEndpoints)=="跳桥可能被堵","light interdictor at either endpoint: "+hullName);
                foreach(var noCamp in new[]{"H-5GUI* Sabre","Tama* Onyx","Tama* no Sabre","Tama* clr","Tama* heavy interdictor"})
                    Check(parseReport(noCamp,1).BridgeHint(chart.BridgeEndpoints)!="跳桥可能被堵","no bridge false positive: "+noCamp);
                var campReport=parseReport("Tama* Sabre ansi",1);
                tactical.ShowLog(new[]{campReport}.ToList(),"Test");
                Check(chart.Links.Count==0 && board.Main.Get<ListBox>("ChannelLog").Items.Cast<Signal>().Single().Brief.Contains("跳桥可能被堵"),"channel warning independent of route setting");
                settings.Bridges="";tactical.RebuildRoutes();
                Check(!board.Main.Get<ListBox>("ChannelLog").Items.Cast<Signal>().Single().Brief.Contains("可能被堵"),"route removal clears warning without rewriting source");
                settings.Bridges="Jita ↔ Tama";settings.UseBridges=true;tactical.RebuildRoutes();
                tactical.ShowLog(new[]{parseReport("Tama* Vex Marlow nv",1)}.ToList(),"Test");
                Check(tactical.NearestJumps==1 && settings.RangeTone(tactical.NearestJumps)==3,"bridge path puts report in urgent sound range");
                var livePolicy=new SoundPolicy();
                Func<long,Notice> ring=ms=>{
                    var notice=livePolicy.Next(settings,board.ActiveSounds(),ms);
                    if(notice!=null)livePolicy.Played(notice,ms);
                    return notice;
                };
                var firstReport=parseReport("Tama* Vex Marlow nv",9);
                tactical.ShowLog(new[]{firstReport}.ToList(),"Test");
                Check(firstReport.Jumps==1 && firstReport.JumpBadge=="1跳","channel intel stamped with jump distance");
                Check(ring(0).Cue==Cue.Initial,"parsed pilot starts short cue");
                var followUp=parseReport("Sabre",7);
                ChannelIntel.Context(followUp,new[]{firstReport}.ToList());
                tactical.ShowLog(new[]{firstReport,followUp}.ToList(),"Test");
                Check(ring(2000).Cue==Cue.Details,"follow-up hull without repeated system triggers details");
                tactical.ShowLog(new[]{parseReport("Tama* +4 nv",5)}.ToList(),"Test");
                Check(ring(4000)==null && ring(7000).Cause=="人数增加","5s cooldown defers same-type Details then plays count growth");
                tactical.ShowLog(new[]{parseReport("Tama* Vex Marlow Helios",3)}.ToList(),"Test");
                Check(ring(8000).Cue==Cue.Suspected,"parsed scout triggers distinct cue");
                chart.Intel.Watches.Single().Tags=cyno;
                Check(ring(9000).Cue==Cue.Confirmed && ring(10000)==null,"CYNO alone rings once");
                var clrTama=parseReport("Tama* clr",1);
                tactical.ShowLog(new[]{clrTama}.ToList(),"Test");
                Check(!board.ActiveSounds().Any() && chart.Intel.Missing.Contains(tama.Id),"clear stops danger cues immediately");
                var departure=board.Main.Get<ListBox>("ChannelLog").Items.Cast<Signal>().Single();
                Check(departure.Kind=="离开本地" && departure.Summary==chart.Intel.Bubbles.Single().Summary && clrTama.Kind=="安全","list and bubble agree without mutating the source clear");
                int clearsBefore=board.ClearCuesPlayed;
                // Leave time for earlier audio to finish, before the 50s spike fixtures.
                tactical.UpdateOverlay(now.AddSeconds(118),29000);
                Check(board.ClearCuesPlayed==clearsBefore,"no early clear sound");
                tactical.UpdateOverlay(now.AddSeconds(121),30000);
                tactical.UpdateOverlay(now.AddSeconds(122),31000);
                Check(board.ClearCuesPlayed==clearsBefore+1,"single all-clear chime after quiet departure");
                var retry=clrTama.Clone();retry.Time=now.AddSeconds(200);
                tactical.ShowLog(new[]{retry}.ToList(),"Test");
                var nearby=atlas.Stars[tama.Gates.First()];
                foreach(int s in new[]{224,226,230})tactical.NoteAreaWarning(nearby,now.AddSeconds(s));
                tactical.UpdateOverlay(now.AddSeconds(320),40000);
                Check(board.ClearCuesPlayed==clearsBefore+1 && chart.Intel.MissingReports[tama.Id].SafeAt==now.AddSeconds(410) &&
                    board.Main.Get<ListBox>("ChannelLog").Items.Cast<Signal>().Single().PendingClear,"nearby alerts hold list, map and audio together");
                settings.ExcludedMuteAll=true;settings.ExcludedSystems.Add("Tama");
                tactical.UpdateOverlay(now.AddSeconds(410),42000);
                Check(chart.Intel.SafeConfirmed.ContainsKey(tama.Id) && board.ClearCuesPlayed==clearsBefore+1,"excluded all-mute suppresses the all-clear cue");
                settings.ExcludedSystems.Remove("Tama");settings.ExcludedMuteAll=false;
                tactical.ShowLog(new[]{firstReport}.ToList(),"Test");
                Check(ring(13000)==null,"rapid return does not reset quota");
                var history=board.PrepareHistory();
                Check(history.Title=="VIT 事件记录" && history.Get<TextBlock>("HistoryEmpty").Text=="暂无事件" && board.Main.Get<Button>("HistoryToggle").ToolTip.ToString()=="事件记录","event window and sidebar naming");
                Check(board.History.Count==3 && board.History.Count(x=>x.Cause=="BR 战报")==1,"history recorded burst, single BR and all-clear cues");
                settings.ChannelSound=false;
                board.RecordSiteEvents(board.ActiveSounds(true));
                board.RecordSiteEvents(board.ActiveSounds(true));
                Check(board.History.Count==4 && board.History[0].Place=="Tama" && history.Get<TextBlock>("Count").Text=="4 条","one event for repeated muted frames");
                Render(history,"events");
                var historyHome=chart.Home;
                Check(board.SelectHistory(board.History[0]) && chart.Selected==tama && chart.Home==historyHome && !chart.Projecting,"history locates system without moving player");
                Check(board.SelectHistory(board.History[0]) && !board.SelectHistory(new SoundEntry{Place="Jita"}) && !board.SelectHistory(new SoundEntry{Place="Tama / Jita",HasSystem=true}) && chart.Selected==tama,"repeat history activation, ignore region and channel names");
                string darkTint=board.History[0].Tint;
                var previousTheme=settings.Theme;
                board.ApplyTheme("mist",false);history.Width=history.MinWidth;
                Render(history,"events-light");
                Check(darkTint!=board.History[0].Tint && history.Get<Button>("HistoryTime").ActualWidth>0,"event window switches palette at minimum width");
                board.ApplyTheme(previousTheme,false);
                history.Get<Button>("ClearHistory").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                board.RecordSiteEvents(board.ActiveSounds(true));
                settings.ChannelSound=true;
                Check(board.History.Count==0,"history starts empty after clear");
                board.RecordSound(3,1,false,"首次");
                var stamp=new DateTime(2026,12,15,21,44,38,DateTimeKind.Utc);
                board.History.First().Time=stamp;
                Check(board.History.First().Clock==stamp.ToLocalTime().ToString("HH:mm:ss") && history.Get<Button>("HistoryTime").Content.ToString().Contains("本地"),"history defaults to system time");
                history.Get<Button>("HistoryTime").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(board.History.First().Clock=="21:44:38" && board.Main.Get<TextBlock>("Clock").Text.StartsWith("UTC") && !settings.LocalTime,"UTC updates recorded events and main clock");
                board.Main.Get<Button>("TimeMode").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(new Signal{Time=stamp}.ShortTime==stamp.ToLocalTime().ToString("HH:mm") && settings.LocalTime,"main clock restores local display for intel");
                Check(board.History.First().Place=="Tama" && board.History.First().Level=="紧急","channel sound history snapshots route and tier");
                for(int i=0;i<202;i++)board.RecordSound(3,1,false,"重复");
                Check(board.History.Count==200 && board.History.Last().Cause=="重复","sound history cap");
                history.Get<Button>("ClearHistory").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(board.History.Count==0,"clear sound history");
                Check(tactical.AppendBridge("","吉他","Amarr")=="Jita ↔ Amarr","accept two normalized endpoints");
                foreach(string destination in new[]{"","Jita","DoesNotExist","Tama"}){
                    try{tactical.AppendBridge("Tama ↔ Jita","Jita",destination);Check(false,"bad or duplicate endpoint accepted");}
                    catch(FormatException){passed++;}
                }
                chart.Pointed(tama);
                Check(board.Main.Get<TextBlock>("RouteLine").Text.Contains("跳桥") && chart.Route.Count==2,"hover shows bridge route");
                chart.Pointed(null);settings.UseBridges=false;tactical.RebuildRoutes();
                Check(tactical.Network.Distance[tama.Id]==distances[tama.Id],"toggle restores gate distances");
                Check(tactical.NearestJumps==distances[tama.Id],"channel sound follows active routing");
                tactical.ShowLog(new[]{parseReport("Jita* 1 nv",1),parseReport("Tama* 2 nv",1)}.ToList(),"Test");
                Check(tactical.NearestJumps==0,"closest report wins");
                tactical.ShowLog(new[]{parseReport("Jita* 1 nv",2),parseReport("Jita* clr",1)}.ToList(),"Test");
                Check(tactical.NearestJumps==-1&&settings.RangeTone(tactical.NearestJumps)==0,"clear mutes channel alarm");
                // The XAML name and preference retain their legacy keys.
                nav("Fit");Check(chart.Regional && !chart.Topology && board.Main.Get<TextBlock>("DotlanLabel").Text=="星门拓扑","enter regional 2D via merged tab");
                nav("Dotlan");Check(chart.Topology && chart.Regional && settings.Dotlan && board.Main.Get<TextBlock>("DotlanLabel").Text=="2D 布局","toggle regional topology via icon button");
                tactical.Select(nfm,true);nav("SetRally");
                Check(chart.Rally==nfm && !chart.Reach.Contains(h5.Id) && chart.Reach.Count>10 && chart.Reach.All(id=>atlas.Stars[id].LightYears(nfm)<=6),"3D range overlay");
                Render(board.Main,"range");
                Check(plottedSystems.Where(a=>a.Region==nfm.Region).All(a=>
                    Math.Abs(chart.Project(a).X-(chart.ActualWidth/2+a.TopologyX*(chart.ActualWidth-108)/2))<.001 &&
                    Math.Abs(chart.Project(a).Y-(chart.ActualHeight/2-5+a.TopologyY*(chart.ActualHeight-89)/2))<.001),"regional topology maps directly to the viewport without relaxation");
                int shortRange=chart.Reach.Count;
                nav("BlopsRange");
                Check(chart.Reach.Count>shortRange&&chart.Reach.SetEquals(atlas.Stars.Values.Where(a=>a.Plotted&&a!=nfm&&!a.IsTriglavian&&a.LightYears(nfm)<=8).Select(a=>a.Id)),"8 ly 3D membership excludes Triglavian");
                Check(Settings.Parse(codec.Serialize(settings)).RangeLy==8,"8 ly choice persists");
                nav("TitanRange");
                Check(chart.Reach.Count==shortRange&&settings.RangeLy==6,"back to 6 ly");
                var oldHome=chart.Home;var hub=atlas.Find("4-HWWF");
                nav("Projection");Render(board.Main,"projection");
                Check(board.Main.Get<Button>("Dotlan").Visibility==Visibility.Collapsed,"fixed distance rings have no coordinate switch");
                Action<int> checkPanelToggle=panel=>{
                    var selected=chart.Selected;var route=chart.Route.ToArray();var reach=chart.Reach.ToArray();
                    var slots=chart.ActiveSlots.ToArray();
                    Check(board.Main.Get<Button>("Dotlan").Visibility==Visibility.Visible && chart.Topology,"projection layout switch visible "+panel);
                    nav("Dotlan");

                    Check(chart.Projecting && chart.RegionCluster==panel && !chart.Topology && settings.Dotlan && (panel==2?!settings.WestTopology && settings.NorthTopology:!settings.NorthTopology && settings.WestTopology) && chart.Selected==selected &&
                        route.SequenceEqual(chart.Route) && chart.Reach.SetEquals(reach) && chart.ActiveSlots.Count==slots.Length &&
                        slots.Any(p=>chart.ActiveSlots[p.Key]!=p.Value),"official panel retains map, route and selection "+panel);
                    nav("Dotlan");
                    Check(chart.Topology && settings.Dotlan && settings.WestTopology && settings.NorthTopology && slots.All(p=>chart.ActiveSlots[p.Key]==p.Value),"restore exact diagram "+panel);
                };
                Check(chart.Projecting&&chart.Rally==hub&&chart.Home==oldHome&&settings.Rally==nfm.Name && settings.RangeLy==6,"fixed projection independent of manual rally and current location");
                var projected=atlas.Stars.Values.Where(chart.InProjection).ToArray();
                var nalvula=atlas.Find("Nalvula");var wirashoda=atlas.Find("Wirashoda");
                Check(jita.DisplayName=="吉他" && atlas.Find("Horkkisen").DisplayName=="霍尔吉森" && nalvula.DisplayName=="纳瓦拉" && wirashoda.DisplayName=="维拉希达" && hub.DisplayName=="4-HWWF","highsec, lowsec and Triglavian systems display Chinese names while nullsec keeps code names");
                Check(projected.Length==199 && chart.TriglavianCount==10 && chart.InProjection(nalvula) && chart.InProjection(wirashoda) && !chart.Reach.Contains(nalvula.Id) && !chart.Reach.Contains(wirashoda.Id),"4-H umbrella keeps 10 Triglavian stars visible but excluded from jump reach");
                Check(chart.IsUnclickable(nalvula) && chart.IsUnclickable(wirashoda) && !chart.IsUnclickable(hub),"Triglavian stars are non-clickable in 4-H umbrella");
                chart.Pointed(nalvula);
                Check(board.Main.Get<TextBlock>("RouteLine").Text.Contains("纳瓦拉") && board.Main.Get<TextBlock>("RouteLine").Text.Contains("不可诱导跳入") && chart.Route.Count==0,"hovering Triglavian star responds with unjumpable notice and no route");
                chart.Pointed(null);
                Check(chart.Reach.SetEquals(atlas.Stars.Values.Where(a=>a.Plotted&&a!=hub&&!a.IsTriglavian&&a.LightYears(hub)<=8).Select(a=>a.Id)),"projection jump reach matches CCP distances minus Triglavian");
                Check(projected.Select(chart.Project).Distinct().Count()==projected.Length,"unique ring layout positions");
                tactical.ShowLog(new[]{parseReport("4-HWWF* 3 nv",2)}.ToList(),"Test");Render(board.Main,"umbrella-alert");
                Check(chart.CloseButtons.Count>0,"umbrella shows live intel");
                Action<string> switchLayer=key=>{
                    var box=board.Main.Get<CheckBox>(key);box.IsChecked=box.IsChecked!=true;
                    box.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                };
                switchLayer("FocusLabels");switchLayer("ShowBubbles");Render(board.Main,"umbrella-quiet");
                Check(chart.FocusLabels && chart.CloseButtons.Count==0 && chart.Risk.Contains(hub.Id),"suppress cards without clearing risk");
                switchLayer("FocusLabels");switchLayer("ShowBubbles");
                chart.Scale(1.25);nav("CenterUmbrella");Render(board.Main,"umbrella-reset");
                Check(chart.Zoom==1 && chart.CloseButtons.Count>0 && chart.Projecting,"restore cards after recenter");
                var otherRegion=projected.First(a=>a.Region!=hub.Region&&chart.Reach.Contains(a.Id));
                chart.Chosen(otherRegion);
                Check(chart.Projecting && chart.Selected==otherRegion && chart.Rally==hub && chart.Home==oldHome,"click across region retains projection");
                Check(chart.CancelAt(chart.Project(hub)) && chart.Selected==null && chart.Route.Count==0 && distanceHud()==null && chart.Rally==hub && !board.Main.Get<Button>("CopyRoute").IsEnabled,"right click clears pin without changing projection or rally");
                chart.Chosen(otherRegion);
                nav("All");
                nav("Locate");Check(!chart.Regional && chart.Selected==oldHome && distanceHud().Item2=="0.00 光年","locate keeps universe view");
                Check(!chart.Projecting && !chart.Regional && chart.Rally==nfm && chart.Reach.Count==shortRange,"restore saved 6 ly after universe");
                nav("Projection");
                nav("UmbrellaIslands");Render(board.Main,"umbrella-islands");
                Check(board.Main.Get<Button>("Dotlan").Visibility==Visibility.Collapsed,"single umbrella island layout");
                var islandProjected=atlas.Stars.Values.Where(chart.InProjection).ToArray();
                Check(chart.InClusterView && chart.RegionCluster==3 && islandProjected.Length==267 && islandProjected.Count(a=>a.IsLowSec)==11 &&
                    atlas.Stars.Values.Where(a=>new[]{"静寂谷","特布特","对舞之域"}.Contains(a.Region)).All(chart.InProjection),"three complete regions plus nearby lowsec");
                var positions=islandProjected.Select(chart.Project).ToArray();
                Check(chart.CancelAt(chart.Project(hub)) && distanceHud()==null && chart.InClusterView,"card right-click clears fixed distance in place");
                chart.Home=hub;nav("Locate");
                Check(chart.InClusterView && chart.Selected==hub && distanceHud().Item2=="0.00 光年","locate within cluster keeps layout");
                chart.Home=oldHome;chart.Chosen(hub);
                Check(positions.Distinct().Count()==267 && positions.All(p=>p.X>0 && p.X<chart.ActualWidth && p.Y>0 && p.Y<chart.ActualHeight),"island nodes are distinct and on canvas");
                Check(board.Main.Get<Button>("ScreenLogButton").ActualWidth==34 && board.Main.Get<TextBlock>("ScreenStatus").Visibility==Visibility.Collapsed,"rail and opt-in log status");
                nav("LookupTab");Render(board.Main,"islands-drawer");
                var searchBox=board.Main.Get<TextBox>("SystemSearch");var modeButton=board.Main.Get<Button>("Projection");
                var bounds=searchBox.TransformToAncestor((FrameworkElement)board.Main.Content).TransformBounds(new Rect(searchBox.RenderSize));
                Check(bounds.Width>=86 && bounds.Bottom<=modeButton.TranslatePoint(new System.Windows.Point(),(FrameworkElement)board.Main.Content).Y,"drawer stacks the map tools without shrinking search");
                nav("LookupTab");
                nav("UmbrellaIslands");
                Check(chart.RegionCluster==3 && chart.Zoom==1,"refit full three-region diagram");
                nav("Projection");
                Check(chart.Projecting && chart.RegionCluster==0 && atlas.Stars.Values.Count(chart.InProjection)==199,"toggle back to concentric umbrella rings");
                // 2.4.3: North (Branch+Tenal+Venal) and West (Fade+Deklein+Pure Blind) cluster star-chart tabs + zKB fast/slow rules.
                Check(board.Main.WindowStyle==WindowStyle.None && board.Main.Get<Button>("WinMin")!=null && board.Main.Get<Button>("WinMax")!=null && board.Main.Get<Button>("WinClose")!=null,"frameless window with top-right min/max/close controls");
                Check(tactical.IsFastKbGroup(0) && !tactical.IsFastKbGroup(1) && !tactical.IsFastKbGroup(2),"zKB default: core fast, both outer tabs slow");
                nav("MapNorth");Render(board.Main,"cluster-north");
                checkPanelToggle(1);
                var northProjected=atlas.Stars.Values.Where(chart.InProjection).ToArray();
                Check(chart.InClusterView && chart.RegionCluster==1 && northProjected.Length==257 &&
                    northProjected.All(a=>new[]{"血脉","特纳","维纳尔"}.Contains(a.Region)),"MapNorth renders Branch+Tenal+Venal 257-system gate islands");
                Check(northProjected.Select(chart.Project).Distinct().Count()==257,"unique northern gate-island positions");
                Check(tactical.IsFastKbGroup(0) && tactical.IsFastKbGroup(1) && !tactical.IsFastKbGroup(2),"zKB North selected: core & North fast, West slow");
                nav("MapWest");Render(board.Main,"cluster-west");
                checkPanelToggle(2);
                var westProjected=atlas.Stars.Values.Where(chart.InProjection).ToArray();
                Check(chart.InClusterView && chart.RegionCluster==2 && westProjected.Length==180 &&
                    westProjected.All(a=>new[]{"斐德","德克廉","黑渊"}.Contains(a.Region)),"MapWest renders Fade+Deklein+Pure Blind 180-system gate islands");
                Check(westProjected.Select(chart.Project).Distinct().Count()==180,"unique western gate-island positions");
                Check(tactical.IsFastKbGroup(0) && !tactical.IsFastKbGroup(1) && tactical.IsFastKbGroup(2),"zKB West selected: core & West fast, North slow");
                nav("Projection");
                Check(!tactical.IsFastKbGroup(1) && !tactical.IsFastKbGroup(2) && board.Main.Get<TextBlock>("FeedRegion").Text.StartsWith("静寂谷"),"return to umbrella restores Vale feed");
                nav("Projection");
                Check(chart.Projecting && chart.RegionCluster==0,"reselect ring to refit");
                nav("Fit");
                Check(!chart.Projecting&&chart.Topology&&chart.Rally==nfm && chart.Reach.Count==shortRange,"toggle back to previous regional layout");
                var nearbyButton=board.Main.Get<Button>("Nearby");
                Check(nearbyButton.Visibility==Visibility.Collapsed,"no nearby action in regional view");
                nav("All");double closeZoom=chart.Zoom;nav("UniverseFit");double universeZoom=chart.Zoom;
                Check(closeZoom>universeZoom && plottedSystems.All(a=>new Rect(chart.RenderSize).Contains(chart.Project(a))),"open nearby, fit the complete world");nav("Nearby");
                Check(nearbyButton.Visibility==Visibility.Visible && chart.Zoom>universeZoom && !chart.Regional && !chart.Projecting,"nearby zoom stays in universe");
                nav("All");Check(chart.Zoom==closeZoom,"universe reopens on neighbourhood");nav("Fit");
                // 2.4.3: Set-location defaults to last focused star and ESI login tracking is temporarily disabled.
                Check(EsiLocation.EsiTrackingDisabled,"ESI login tracking temporarily disabled");
                tactical.Select(tama,false);
                Check(board.DefaultLocationSystem(new Place())=="Tama","set-location defaults to last focused star");
                var locWin=UI.Read<Window>("Location.xaml");
                Check(!locWin.Get<Button>("Connect").IsEnabled && !locWin.Get<TextBox>("Client").IsEnabled,"Location dialog disables ESI controls");
                // 2.4.3: Horkkisen (霍尔吉森) special activity tracking (departing, headcount increase, zKB, local spike).
                var horkNow=DateTime.UtcNow;
                var horkBase=new Signal{Time=horkNow.AddSeconds(-40),Channel="wc.Vale",Pilot="ScoutA",Text="霍尔吉森 12人 blops forming"};
                ChannelIntel.Analyze(atlas,horkBase,false,null,new[]{"unrelated"});
                Check(horkBase.SpecialWatch && horkBase.Kind=="危险" && horkBase.At!=null && horkBase.At.Id==ChannelIntel.HorkkisenId && horkBase.SpecialTag.Contains("加人"),"Horkkisen forming bypasses keyword filter and flags special watch");
                var horkMore=new Signal{Time=horkNow.AddSeconds(-15),Channel="wc.Vale",Pilot="ScoutB",Text="霍尔吉森 19人"};
                ChannelIntel.Analyze(atlas,horkMore,false,null,new[]{"unrelated"});
                ChannelIntel.ReconcileWithHistory(horkMore,new[]{horkBase}.ToList());
                Check(horkMore.SpecialWatch && horkMore.SpecialTag.Contains("加人") && horkMore.SpecialTag.Contains("+7"),"Horkkisen headcount delta flags +7 increase");
                var horkOut=new Signal{Time=horkNow.AddSeconds(-5),Channel="wc.Vale",Pilot="ScoutC",Text="Horkkisen blops fleet undocking moving to 4-HWWF"};
                ChannelIntel.Analyze(atlas,horkOut,false,null,new[]{"unrelated"});
                Check(horkOut.SpecialWatch && horkOut.At.Id==ChannelIntel.HorkkisenId && horkOut.SpecialTag.Contains("出发"),"Horkkisen departure with destination still tracked as Horkkisen departing");
                tactical.Select(atlas.Stars.Values.First(a=>a.Region=="波赫文" && a.Plotted),true);
                Check(chart.Topology && chart.Regional,"Pochven has a complete regional topology");
                tactical.Select(nfm,true);
                nav("Dotlan");Check(!settings.Dotlan && !chart.Topology && chart.Regional,"toggle back to 2D via icon button");
                var showRange=board.Main.Get<CheckBox>("Range");showRange.IsChecked=false;
                showRange.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
                Check(chart.Reach.Count==0 && chart.Rally==null,"turn range off");
                tactical.Select(atlas.Find("Amarr"),true);
                Check(tactical.Chart.Hits.ContainsKey(atlas.Find("Amarr").Id),"selected map region displays its recent kill dot");
                tactical.Select(atlas.Find("NFM-0V"),true);
                Check(!tactical.Chart.Hits.ContainsKey(nfm.Id),"no hits in empty system");
                tactical.Add(new Battle{Id=9001,SystemId=nfm.Id,ShipId=33697,Time=DateTime.UtcNow,Alliance="Example"});
                tactical.Add(new Battle{Id=9002,SystemId=atlas.Find("T-ZWA1").Id,ShipId=33697,Time=DateTime.UtcNow.AddMinutes(-3),Alliance="Old"});
                tactical.PaintFeed(true);
                Check(((KillRow)feed.Items[0]).Type=="掘金者级" && chart.Losses.First(l=>l.At==nfm).Hull=="掘金者级" && !chart.Losses.Any(l=>l.At==atlas.Find("T-ZWA1")) && chart.Intel.Watches.Count==0,"local zKB Chinese ship lookup and separate loss bubble");
                Check(chart.Hits.ContainsKey(nfm.Id) && !chart.Hits.ContainsKey(atlas.Find("T-ZWA1").Id),"#7 kill red dot retained for 2 minutes only");
                chart.ExpireKills(DateTime.UtcNow.AddSeconds(76));
                Check(chart.Losses.Count==0 && chart.Hits[nfm.Id]==1,"loss bubble independent of 2-minute hit dot");
                foreach(int beaconId in new[]{60244,92183})tactical.Add(new Battle{Id=beaconId,SystemId=h5.Id,ShipId=beaconId,Time=DateTime.UtcNow});
                tactical.PaintFeed(true);
                Check(!chart.Hits.ContainsKey(h5.Id) && !chart.Losses.Any(k=>k.At==h5) && !chart.Newest.Contains(h5.Id),"both analysis beacons feed only");
                tactical.ShowLog(new[]{parseReport("NFM-0V* Vex Marlow  Prospect",1),parseReport("H-5GUI* +10 Paladin nv",3)}.ToList(),"Test");
                Render(board.Main,"links");
                var watchHelp=chart.Intel.Watches.First(w=>w.Name=="Vex Marlow");
                var savedTags=watchHelp.Tags;
                watchHelp.Tags=new Threat.ActivityTags{Blops=2};chart.InvalidateVisual();
                Render(board.Main,"blops-help");
                var markRect=chart.HistoryMarks.Single().Item1;
                var helpPoint=new System.Windows.Point(markRect.X+10,markRect.Y+10);
                Check(chart.HistoryAt(helpPoint).Contains("90 天") && chart.HistoryAt(helpPoint).Contains("攻击方") && chart.CloseAt(helpPoint)==null && chart.PilotAt(helpPoint)==null,"BLOPS hover isolated from pilot and close");
                Check(board.Main.Get<Button>("TestConfirmed").ToolTip as string==PilotWatch.HistoryHelp,"preview button explains historical evidence");
                watchHelp.Tags=savedTags;chart.InvalidateVisual();Render(board.Main,"links");
                Check(chart.HistoryMarks.Count==0,"history hover removed for suspected pilot");
                var link=chart.PilotLinks.First(k=>k.Item2=="Vex Marlow");
                Check(chart.PilotAt(new System.Windows.Point(link.Item1.Left+1,link.Item1.Top+1))=="Vex Marlow" && chart.PilotAt(new System.Windows.Point(1,1))==null,"bubble name bounds");
                Check(chart.Intel.Crowds.Contains(h5.Id) && chart.Intel.Valuable.Contains(h5.Id),"simultaneous high value and large group");
                // #15: 4-segment pilot tag bar (Dropper / Solo / Gang / Harmless).
                Check(chart.TagButtons.Count(k=>k.Item2=="Vex Marlow")==4,"four-segment pilot tag button rendered");
                var mark=chart.MarkButtons.Single(k=>k.Item2=="Vex Marlow");
                var hit=new System.Windows.Point(mark.Item1.Left+3,mark.Item1.Top+3);
                Check(chart.MarkAt(hit)=="Vex Marlow" && chart.TagAt(hit).Item2==PilotTag.Dropper && chart.PilotAt(hit)==null,"tag hit area separate from zKB");
                var focused=chart.Intel.Watches.Single().Latest;
                var dismiss=chart.CloseButtons.Single(c=>c.Item2==focused.BubbleKey);
                var crossPoint=new System.Windows.Point(dismiss.Item1.Left+12,dismiss.Item1.Top+12);
                Check(chart.CloseAt(crossPoint)==focused.BubbleKey && chart.PilotAt(crossPoint)==null && chart.MarkAt(crossPoint)==null,"close control isolated");
                int beforeClose=tactical.NearestJumps;
                chart.DismissBubble(focused.BubbleKey);chart.DismissBubble("kb/9001");
                tactical.PaintFeed(true);Render(board.Main,"closed");
                var battleList=board.Main.Get<ListBox>("Battles");
                var renderedRows=battleList.ItemsSource;
                tactical.PaintFeed();
                Check(Object.ReferenceEquals(renderedRows,battleList.ItemsSource),"unchanged feed keeps the bound collection");
                tactical.PaintFeed(true);
                Check(!Object.ReferenceEquals(renderedRows,battleList.ItemsSource),"forced feed refresh rebuilds rows");
                Check(!chart.CloseButtons.Any(c=>c.Item2==focused.BubbleKey||c.Item2=="kb/9001") && chart.PilotLinks.Count==0 && chart.Intel.Watches.Count==1 && chart.Risk.Contains(nfm.Id)&&tactical.NearestJumps==beforeClose&&chart.Hits[nfm.Id]==1,"hide across feed refresh without clearing risk, range, watch or kill");
                var newer=parseReport("NFM-0V* Vex Marlow  Prospect",0);
                tactical.ShowLog(new[]{newer}.ToList(),"Test");Render(board.Main,"fresh-bubble");
                Check(chart.CloseButtons.Any(c=>c.Item2==newer.BubbleKey)&&chart.PilotLinks.Any(c=>c.Item2=="Vex Marlow"),"new observation restores bubble");
                chart.ToggleDropper("Vex Marlow");
                Check(chart.Intel.Watches.Single().Manual && settings.MarkedDroppers.Single()=="Vex Marlow" && chart.GetTag("Vex Marlow")==PilotTag.Dropper,"bubble mark persists");
                tactical.ShowLog(new[]{parseReport("NFM-0V* Vex Marlow nv",1)}.ToList(),"Test");
                Check(chart.Intel.Watches.Single().Manual&&chart.Intel.Watches.Single().Latest.At==nfm,"new report uses persistent tag");
                chart.SetPilotTag("Vex Marlow",PilotTag.Solo);
                Check(chart.GetTag("Vex Marlow")==PilotTag.Solo && settings.MarkedDroppers.Count==0 && settings.PilotTags["Vex Marlow"]=="Solo","switch to Solo tag");
                chart.SetPilotTag("Vex Marlow",PilotTag.Gang);
                Check(chart.GetTag("Vex Marlow")==PilotTag.Gang,"switch to Gang tag");
                chart.SetPilotTag("Vex Marlow",PilotTag.Harmless);
                Check(chart.GetTag("Vex Marlow")==PilotTag.Harmless && chart.Intel.LowPriority.Contains(nfm.Id),"Harmless tag lowers priority");
                chart.SetPilotTag("Vex Marlow",PilotTag.Harmless);
                Check(chart.GetTag("Vex Marlow")==PilotTag.None && chart.Intel.Watches.Count==0 && settings.PilotTags.Count==0,"toggle off Harmless clears tag");
                // #1 & #2: Pin icon color consistency, dark context menu style, and About dialog content.
                Check(((System.Windows.Media.SolidColorBrush)board.Main.Get<CheckBox>("Pin").Foreground).Color.ToString()=="#FFA1A1AA","Pin icon matches rail palette");
                WelcomeChecks(board,settings);
                var aboutWin=board.CreateAboutDialog();
                Check(aboutWin.Get<TextBlock>("AboutVersion").Text=="2.8.0.3" && aboutWin.Get<TextBlock>("AboutInspiration").Text.Contains("SMT") &&
                    aboutWin.Get<Button>("OpenSmt")!=null && aboutWin.Get<Button>("OpenWelcome")!=null,"About version, credit and guide links");
                Check(aboutWin.Get<TextBlock>("AboutAuthor").Text=="冬玥喵" && aboutWin.Get<TextBlock>("AboutGameId").Text=="black meow cat","About dialog shows author and game ID");
                Render(aboutWin,"about");
                var aboutText=new System.Text.StringBuilder();CollectText((DependencyObject)aboutWin.Content,aboutText);
                Check(aboutWin.Get<Button>("OpenChanges")!=null && aboutText.ToString().Contains(ExpectedSupport),"About links to release notes and displays the exact contact");
                // Theme switching: 10 redesigned high-contrast themes (5 dark + 5 light, 4 cute) + 4 crisp Windows-native fonts.
                Check(Themes.All.Length==10 && Themes.All.Count(t=>t.Light)==5 && Themes.All.Count(t=>t.Cute)==4 && Themes.Fonts.Length==4 && settings.Theme=="carbon" && settings.EffectiveFontStyle()=="default","ten redesigned themes (5 dark + 5 light, 4 cute) and four native font options with carbon default");
                Check(Themes.Find("paper").Id=="azure" && Themes.Find("sand").Id=="hdrlight" && Themes.Find("midnight").Id=="ribbon" && Themes.FindFont("marker").Id=="cute" && Themes.FindFont("kuaile").Id=="cute","legacy theme and font ids upgrade gracefully");
                board.ApplyTheme("teal",false);
                Check(Themes.Current.Id=="teal" && !Themes.Current.Light && settings.Theme=="teal" && ((System.Windows.Media.SolidColorBrush)board.Main.Resources["Accent"]).Color.ToString()=="#FF2DD4BF","switch to deep ocean teal theme");
                Render(board.Main,"theme-teal");
                board.ApplyTheme("mist",false);
                Check(Themes.Current.Id=="mist" && Themes.Current.Light && ((System.Windows.Media.SolidColorBrush)board.Main.Resources["InkInfo"]).Color.ToString()=="#FF0369A1" && ((System.Windows.Media.SolidColorBrush)board.Main.Resources["InkDanger"]).Color.ToString()=="#FFB91C1C","switch to high-contrast low-saturation mist light theme");
                Render(board.Main,"theme-mist");
                var lightGuide=board.CreateWelcomeDialog();
                Render(lightGuide,"first-run-light");lightGuide.Close();
                var lightChanges=Dashboard.CreateChanges(board.Main);Render(lightChanges,"changes-light");lightChanges.Close();
                board.ApplyTheme("azure",false);
                Check(Themes.Current.Id=="azure" && Themes.Current.Light && ((System.Windows.Media.SolidColorBrush)board.Main.Resources["CanvasBg"]).Color.ToString()=="#FFDCEBFB","switch to higher-saturation azure light theme");
                Render(board.Main,"theme-azure");
                board.ApplyTheme("hdrlight",false);
                Check(Themes.Current.Id=="hdrlight" && Themes.Current.Light && ((System.Windows.Media.SolidColorBrush)board.Main.Resources["CanvasBg"]).Color.ToString()=="#FFCFCBC4" && ((System.Windows.Media.SolidColorBrush)board.Main.Resources["TextBrush"]).Color.ToString()=="#FF111111","switch to HDR-friendly high-contrast warm grey light theme");
                Render(board.Main,"theme-hdrlight");
                var originalLabel=chart.ChartText("4-HWWF",12,"#38BDF8");
                Check(Object.ReferenceEquals(originalLabel,chart.ChartText("4-HWWF",12,"#38BDF8")),"map label cache hit");
                board.ApplyFontStyle("cute",false);
                var cuteLabel=chart.ChartText("4-HWWF",12,"#38BDF8");
                Check(!Object.ReferenceEquals(originalLabel,chart.ChartText("4-HWWF",12,"#38BDF8")),"font switch immediately invalidates map labels");
                board.ApplyTheme("berry",false);
                Check(Themes.Current.Id=="berry" && !Themes.Current.Light && Themes.Current.Cute && Themes.FontId=="cute" && ((System.Windows.Media.SolidColorBrush)board.Main.Resources["CanvasBg"]).Color.ToString()=="#FF1B1216" && board.Main.FontFamily.Source.Contains("Comic Sans MS"),"switch to dark cocoa berry cute theme with crisp native cute font");
                Render(board.Main,"theme-berry");
                board.ApplyTheme("ribbon",false);
                Check(Themes.Current.Id=="ribbon" && !Themes.Current.Light && Themes.Current.Cute && ((System.Windows.Media.SolidColorBrush)board.Main.Resources["CanvasBg"]).Color.ToString()=="#FF0A1324" && ((System.Windows.Media.SolidColorBrush)board.Main.Resources["Accent"]).Color.ToString()=="#FF38BDF8" && ((System.Windows.Media.SolidColorBrush)board.Main.Resources["AccentSoft"]).Color.ToString()=="#FFF9A8D4","switch to distinct deep navy ribbon pastel theme");
                Render(board.Main,"theme-ribbon");
                board.ApplyFontStyle("soft",false);
                Check(Themes.ActiveMapTypeface.FontFamily.Source.StartsWith("Segoe UI,") && !board.Main.FontFamily.Source.Contains("Comic Sans"),"soft uses normal English on map and UI");
                board.ApplyTheme("sakura",false);
                Check(Themes.Current.Id=="sakura" && Themes.Current.Light && Themes.Current.Cute && Themes.FontId=="soft" && board.Main.FontFamily.Source.Contains("DengXian"),"switch to high-contrast sakura theme with soft DengXian font");
                Render(board.Main,"theme-sakura");
                board.ApplyFontStyle("cute",false);
                board.ApplyTheme("cotton",false);
                Check(Themes.Current.Id=="cotton" && Themes.Current.Light && Themes.Current.Cute && ((System.Windows.Media.SolidColorBrush)board.Main.Resources["Accent"]).Color.ToString()=="#FF0284C7" && ((System.Windows.Media.SolidColorBrush)board.Main.Resources["AccentSoft"]).Color.ToString()=="#FFBE185D","switch to high-contrast cotton light pastel theme");
                Render(board.Main,"theme-cotton");
                Check(Settings.Parse(codec.Serialize(settings)).FontStyle=="cute","font style preference persists");
                board.ApplyFontStyle("default",false);
                Check(!Themes.CuteFont && board.Main.FontFamily.Source==Themes.DefaultUiFont,"restoring default font clears cute font");
                var restoredLabel=chart.ChartText("4-HWWF",12,"#38BDF8");
                Check(Themes.ActiveMapTypeface.FontFamily.Source==Themes.DefaultMapFont && restoredLabel.Width==originalLabel.Width && restoredLabel.Width!=cuteLabel.Width,"map glyph metrics revert to Segoe UI on a cute palette");
                // 2.4.9: ESS without timer -> 可能将被窃取, upgraded on timer; same-sender same-system consolidation.
                var essMaybe=new Signal{Text="4-HWWF* ESS RaiderOne",Time=DateTime.UtcNow.AddSeconds(-25),Channel="wc.Vale",Pilot="ScoutSame"};
                ChannelIntel.Analyze(atlas,essMaybe,false,null,new string[0]);
                Check(essMaybe.EssTheft && essMaybe.EssDurationSeconds==0 && essMaybe.Summary.Contains("ESS 可能将被窃取") && !essMaybe.Summary.Contains("ESS 正在被窃取"),"ESS without countdown displays as ESS 可能将被窃取");
                Func<string,int,Signal> essCase=(body,age)=>{
                    var row=new Signal{Text=body,Time=now.AddSeconds(-age),Pilot="Scout",Channel="wc.Vale"};
                    ChannelIntel.Analyze(atlas,row,false,null,new string[0]);return row;
                };
                var five=essCase("4-HWWF* +5 nv",15);var theft=essCase("4-HWWF* ESS",3);
                var other=essCase("Tama* ESS",4);var clearEss=essCase("4-HWWF* clr",7);clearEss.Channel="wc.North";
                var groupCounts=ChannelIntel.ActiveEssCounts(new[]{theft,five},now,16);
                Check(ChannelIntel.EssView(theft,groupCounts).Summary.Contains("ESS 可能将被抢夺") && !theft.EssRaid && !ChannelIntel.EssView(other,groupCounts).EssRaid,"five people: same system only, source intact");
                Check(!ChannelIntel.ActiveEssCounts(new[]{five,clearEss,theft},now,30).Any() && !ChannelIntel.ActiveEssCounts(new[]{five,theft},now,15).Any(),"clear and risk timeout reset ESS");
                Check(essCase("4-HWWF* ESS 4m 5人",1).Summary.Contains("ESS 正在被抢夺"),"confirmed group ESS");
                foreach(string text in new[]{"4人","5艘","5x Sabre","主赏金池 103M ISK","05:30"})
                    Check(!essCase("4-HWWF* ESS "+text,1).ReportedGroup,"not a five person report: "+text);
                var badges=new ChannelBadges();var duplicate=theft.Clone();duplicate.Channel="wc.Vale.A";
                var duplicate2=theft.Clone();duplicate2.Channel="wc.Vale.B";
                foreach(var row in new[]{theft,clearEss,duplicate,duplicate2,five})badges.Stamp(row);
                Check(theft.RegionLabel=="静寂谷" && theft.SourceTag=="Vale" && five.SourceTag==theft.SourceTag && theft.SourceTint!=clearEss.SourceTint && duplicate.SourceTag!=duplicate2.SourceTag && duplicate.RowHint.Contains("wc.Vale.A"),"short distinct channel labels, region, tooltip");
                var arriving=DateTime.UtcNow;
                five.Time=arriving.AddSeconds(-12);theft.Time=arriving.AddSeconds(-2);theft.Channel="wc.Vale+Tr+Ge";
                other.Time=arriving.AddSeconds(-4);other.Channel="低安情报";
                var signals=new[]{theft,other,five}.ToList();
                var raid=IntelFrame.Build(signals,arriving,75,true,15);
                Check(raid.EssAlerts[hubVale.Id].EssRaid && !raid.EssAlerts[other.At.Id].EssRaid &&
                    !IntelFrame.Build(signals,arriving.AddSeconds(3),75,true,15).EssAlerts[hubVale.Id].EssRaid,"cross-channel ESS evidence expires independently of alert");
                var channelBoard=new Dashboard(Settings.Parse("{}"),false);
                channelBoard.Tactical.ShowLog(signals,"示例");
                var channelRows=channelBoard.Main.Get<ListBox>("ChannelLog");
                var first=(Signal)channelRows.Items[0];
                Check(first.SourceTag=="静特对" && first.EssTitle==raid.EssAlerts[hubVale.Id].EssTitle && first.RegionLabel=="静寂谷","channel list agrees with ESS bubble and distinguishes region from source");
                var sampleRows=new ListBox{ItemTemplate=channelRows.ItemTemplate,ItemContainerStyle=channelRows.ItemContainerStyle,
                    Background=UI.Ink(Themes.Current.Card),ItemsSource=channelRows.ItemsSource,BorderThickness=new Thickness(0)};
                ScrollViewer.SetHorizontalScrollBarVisibility(sampleRows,ScrollBarVisibility.Disabled);
                var sampleLog=new Window{Resources=channelBoard.Main.Resources,Width=360,Height=119,Content=sampleRows};
                Render(sampleLog,"channel-badges");sampleLog.Close();channelBoard.Main.Close();
                var essTimerFollow=new Signal{Text="4:30",Time=DateTime.UtcNow.AddSeconds(-18),Channel="wc.Vale",Pilot="ScoutSame"};
                ChannelIntel.Analyze(atlas,essTimerFollow,false,null,new string[0]);
                ChannelIntel.Context(essTimerFollow,new[]{essMaybe}.ToList(),atlas);
                Check(essTimerFollow.At==hubVale && essTimerFollow.EssTheft && essTimerFollow.EssDurationSeconds==270 && essTimerFollow.Summary.Contains("ESS 正在被窃取") && essTimerFollow.Targets.Contains("RaiderOne"),"same-sender follow-up countdown upgrades ESS to 正在被窃取 and consolidates pilot");
                var same1=new Signal{Text="4-HWWF* PilotOne Heron",Time=DateTime.UtcNow.AddSeconds(-22),Channel="wc.Vale",Pilot="ScoutMulti"};
                var same2=new Signal{Text="PilotTwo Sabre",Time=DateTime.UtcNow.AddSeconds(-16),Channel="wc.Vale",Pilot="ScoutMulti"};
                var sameChat=new Signal{Text="ty",Time=DateTime.UtcNow.AddSeconds(-12),Channel="wc.Vale",Pilot="ScoutMulti"};
                ChannelIntel.Analyze(atlas,same1,false,null,new string[0]);
                ChannelIntel.Analyze(atlas,same2,false,null,new string[0]);
                ChannelIntel.Context(same2,new[]{same1}.ToList(),atlas);
                Check(same2.At==hubVale && same2.Targets.Contains("PilotOne") && same2.Targets.Contains("PilotTwo") && same2.Hull.Contains("苍鹭级") && same2.Hull.Contains("剑齿虎级"),"same sender consecutive messages consolidate targets and hulls into same system");
                ChannelIntel.Analyze(atlas,sameChat,false,null,new string[0]);
                ChannelIntel.Context(sameChat,new[]{same1,same2}.ToList(),atlas);
                Check(sameChat.At==null && sameChat.Kind=="发言","same sender casual chat is not falsely attached to active system");
                board.ApplyTheme("graphite",false);
                Check(Themes.Current.Id=="graphite" && settings.Theme=="graphite" && ((System.Windows.Media.SolidColorBrush)board.Main.Resources["CanvasBg"]).Color.ToString()=="#FF16181D","switch to deep graphite theme");
                Render(board.Main,"theme-graphite");
                Check(Settings.Parse(codec.Serialize(settings)).Theme=="graphite","theme preference persists");
                board.ApplyTheme("carbon",false);
                // 2.4.5: Capitalized/lowercase Likely/Probably/Maybe translated as 疑似 and stripped from pilot IDs.
                var likelyHull=parseReport("LZ-6SU Lockenfeller Likely Heron",1);
                Check(likelyHull.Likely && likelyHull.Targets.SequenceEqual(new[]{"Lockenfeller"}) && likelyHull.Hull=="苍鹭级" && likelyHull.Summary=="Lockenfeller 疑似苍鹭级","Likely Heron strips Likely from pilot ID and renders 疑似苍鹭级");
                var likelyOnly=new Signal{Text="LZ-6SU Lockenfeller Likely",Time=DateTime.UtcNow.AddSeconds(-25),Channel="wc.Vale",Pilot="ScoutL"};
                ChannelIntel.Analyze(atlas,likelyOnly,false,null,new string[0]);
                Check(likelyOnly.Likely && likelyOnly.Targets.SequenceEqual(new[]{"Lockenfeller"}) && likelyOnly.Summary=="Lockenfeller 疑似","standalone Likely strips from pilot ID and renders 疑似");
                var followHull=new Signal{Text="Heron",Time=DateTime.UtcNow.AddSeconds(-15),Channel="wc.Vale",Pilot="ScoutL"};
                ChannelIntel.Analyze(atlas,followHull,false,null,new string[0]);
                ChannelIntel.Context(followHull,new[]{likelyOnly}.ToList(),atlas);
                Check(followHull.At==atlas.Find("LZ-6SU") && followHull.Likely && followHull.Targets.SequenceEqual(new[]{"Lockenfeller"}) && followHull.Summary=="Lockenfeller 疑似苍鹭级","follow-up hull inherits Likely and renders 疑似苍鹭级");
                // 2.4.4: nv -> 船型不明, jump h-5 prefix context, Russian bounty bank, ESS theft countdown bubble, GitHub updater.
                var nvSig=parseReport("4-HWWF* Pilot Alpha nv",1);
                Check(nvSig.Summary.Contains("船型不明") && !nvSig.Summary.Contains("nv") && !nvSig.Summary.Contains("·"),"standalone nv displays as 船型不明 without middle dots");
                var jumpSingle=new Signal{Text="oleg24231 (Bellicose) jump h-5",Time=DateTime.UtcNow.AddSeconds(-15),Channel="wc.Vale",Pilot="KeSya Claproth"};
                ChannelIntel.Analyze(atlas,jumpSingle,false,null,new string[0]);
                Check(jumpSingle.At==atlas.Find("H-5GUI") && jumpSingle.Hull=="挑战级" && jumpSingle.Targets.Contains("oleg24231"),"single-line jump h-5 resolves H-5GUI with ship and pilot");
                var priorJump=new Signal{Text="4-HWWF* oleg24231 (Bellicose)",Time=DateTime.UtcNow.AddSeconds(-30),Channel="wc.Vale",Pilot="ScoutA"};
                var followJump=new Signal{Text="jump h-5",Time=DateTime.UtcNow.AddSeconds(-20),Channel="wc.Vale",Pilot="ScoutA"};
                ChannelIntel.Analyze(atlas,priorJump,false,null,new string[0]);
                ChannelIntel.Analyze(atlas,followJump,false,null,new string[0]);
                ChannelIntel.Context(followJump,new[]{priorJump}.ToList(),atlas);
                Check(followJump.At==atlas.Find("H-5GUI") && followJump.Hull=="挑战级" && followJump.Targets.Contains("oleg24231"),"follow-up jump h-5 resolves contextual system and carries pilot/ship");
                var expiredJump=new[]{priorJump,followJump}.ToList();
                ChannelIntel.ReconcileFrame(expiredJump,priorJump.Time.AddMinutes(30));
                Check(expiredJump[1].Hull=="" && !expiredJump[1].Summary.Contains("记忆") && followJump.Hull=="挑战级","jump context expires at the original timestamp without mutating history");
                var ruBankOnly=parseReport("Главный банк: 103 миллион ISK",1);
                Check(ruBankOnly.Kind=="发言" && ruBankOnly.EssBank=="主赏金池 103M ISK","standalone Russian bounty bank ignored as non-combat");
                var essSig=new Signal{Text="4-HWWF* ESS 4:30 Главный банк: 103 миллион ISK RaiderOne",Time=DateTime.UtcNow.AddSeconds(-10),Channel="wc.Vale",Pilot="ScoutEss"};
                ChannelIntel.Analyze(atlas,essSig,false,null,new string[0]);
                Check(essSig.EssTheft && essSig.EssDurationSeconds==270 && essSig.EssBank=="主赏金池 103M ISK" && essSig.Quantity=="" && essSig.Summary.Contains("ESS 正在被窃取"),"ESS theft parses timer and Russian bank without misparsing 103 as count");
                var essFrame=IntelFrame.Build(new[]{essSig},DateTime.UtcNow,180,true);
                Check(essFrame.EssAlerts.ContainsKey(hubVale.Id) && essFrame.EssAlerts[hubVale.Id].EssEndUtc>DateTime.UtcNow,"ESS alert active in IntelFrame");
                tactical.ShowLog(new[]{essSig}.ToList(),"EssTest");
                tactical.UpdateOverlay(DateTime.UtcNow,81000);
                Render(board.Main,"ess-bubble");
                var essClr=new Signal{Text="4-HWWF clr",Time=DateTime.UtcNow,Channel="wc.Vale",Pilot="ScoutEss"};
                ChannelIntel.Analyze(atlas,essClr,false,null,new string[0]);
                var essCleared=IntelFrame.Build(new[]{essSig,essClr},DateTime.UtcNow.AddSeconds(1),180,true);
                Check(!essCleared.EssAlerts.ContainsKey(hubVale.Id),"clr clears ESS alert");
                Check(Updater.CompareVersions("2.4.5","2.4.4")>0 && Updater.CompareVersions("2.4.4","2.4.4-beta.1")>0 && Updater.CompareVersions("2.4.4","2.4.3-beta.2")>0 && Updater.CompareVersions("2.4.4","2.4.4")==0,"GitHub semantic version comparison");
                Check(Updater.CompareVersions("2.7.1","2.7.1.0")==0 && Updater.CompareVersions("2.7.1.10","2.7.1.3")>0 && Updater.CompareVersions("2.8.0.3","2.7.1.99")>0,"four-part version ordering");
                Check(Updater.ParseLatest("[{\"tag_name\":\"v2.8.0-beta.3\"},{\"tag_name\":\"v2.7.1.3\"}]","2.7.1.1").Tag=="v2.7.1.3","stable ignores future beta");
                var parsedRel=Updater.ParseLatest("[{\"tag_name\":\"v2.5.0\",\"html_url\":\"https://github.com/gcasdfghjkl/VIT/releases/tag/v2.5.0\",\"draft\":false,\"prerelease\":false}]","2.4.4");
                Check(parsedRel!=null && parsedRel.IsNewer && parsedRel.Tag=="v2.5.0","GitHub release JSON parser detects newer release");
                string previews="[{\"tag_name\":\"v2.6.1-beta.3\",\"prerelease\":true},{\"tag_name\":\"v2.5.9-beta.1\"},{\"tag_name\":\"v2.5.4\"}]";
                Check(Updater.ParseLatest(previews,"2.5.3").Tag=="v2.5.4" && Updater.ParseLatest(previews,"2.6.0-beta.1").Tag=="v2.6.1-beta.3","stable and beta update channels");
                board.ApplyUpdateInfo(parsedRel);
                Check(board.Main.Get<Button>("UpdateBadge").Visibility==Visibility.Visible && ((string)board.Main.Get<Button>("UpdateBadge").Content).Contains("v2.5.0"),"top titlebar update badge shown when newer release found");
                var aboutUp=board.CreateAboutDialog();
                Check(aboutUp.Get<TextBlock>("AboutUpdate").Text.Contains("v2.5.0"),"About dialog shows newer GitHub release notice");
                board.ApplyUpdateInfo(null);
                Check(board.Main.Get<Button>("UpdateBadge").Visibility==Visibility.Collapsed,"clearing update info hides badge");
                // Mass-entry spike detection (>10 normal, >20 excluded) & excluded systems list (default 4-HWWF skips scanned whites).
                Check(settings.SpikeAlert && settings.SpikeThreshold==10 && settings.ExcludedSpikeThreshold==20 && settings.ExcludedSystems.Contains("4-HWWF"),"spike alert and 4-HWWF default exclusion");
                var oldJson=Settings.Parse("{\"Version\":3}");
                Check(oldJson.ExcludedSystems.Contains("4-HWWF") && oldJson.SpikeThreshold==10 && oldJson.ExcludedSpikeThreshold==20,"legacy settings get default 4-HWWF exclusion and >20 spike threshold");
                var spikesBefore=board.SpikeCuesPlayed;
                Check(board.CheckGroupSpikes("4-HWWF",10,50000)==0 && board.CheckGroupSpikes("4-HWWF",30,51000)==0 && board.SpikeCuesPlayed==spikesBefore,"excluded 4-HWWF suppresses <=20 jump");
                Check(board.CheckGroupSpikes("4-HWWF",31,52000)==21 && board.SpikeCuesPlayed==spikesBefore+1 && board.Main.Get<TextBlock>("Feedback").Text.Contains("人数大量增长，请注意观察。"),"excluded 4-HWWF reports >20 jump with required notice");
                Check(board.CheckGroupSpikes("T-ZWA1",10,60000)==0,"initial baseline does not fire spike");
                Check(board.CheckGroupSpikes("T-ZWA1",20,61000)==0,"+10 does not exceed threshold 10");
                Check(board.CheckGroupSpikes("T-ZWA1",21,62000)==11 && board.SpikeCuesPlayed==spikesBefore+2,"+11 triggers immediate mass-entry alert");
                Check(board.CheckGroupSpikes("T-ZWA1",21,63000)==0,"baseline resets after spike alert");
                Check(board.AddExcludedSystem("吉他")=="" && board.IsExcludedSystem("Jita"),"Chinese system name resolves into excluded list");
                Check(board.CheckGroupSpikes("Jita",5,70000)==0 && board.CheckGroupSpikes("Jita",25,71000)==0,"newly excluded Jita suppresses <=20 jump");
                Check(board.CheckGroupSpikes("Jita",26,72000)==21 && board.SpikeCuesPlayed==spikesBefore+3,"newly excluded Jita fires >20 jump");
                // 2.4.3: Horkkisen special audio, banner, zKB and local headcount spike tests (monotonic timestamps > 80000).
                int horkBefore=board.HorkCuesPlayed;
                tactical.ShowLog(new[]{horkOut}.ToList(),"HorkTest");
                tactical.UpdateOverlay(horkNow,82000);
                Render(board.Main,"hork-banner");
                Check(board.HorkCuesPlayed==horkBefore+1 && board.Main.Get<Border>("HorkBanner").Visibility==Visibility.Visible && board.Main.Get<TextBlock>("HorkText").Text.Contains("出发"),"Horkkisen channel report displays banner and plays dedicated cue");
                board.Main.Get<Button>("HorkDismiss").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(board.Main.Get<Border>("HorkBanner").Visibility==Visibility.Collapsed,"dismissing Horkkisen banner hides it");
                tactical.Add(new Battle{Id=99881,SystemId=ChannelIntel.HorkkisenId,ShipId=585,Time=DateTime.UtcNow,Attackers=8,Npc=false});
                Check(board.Main.Get<Border>("HorkBanner").Visibility==Visibility.Visible,"Horkkisen zKB kill surfaces special report banner");
                board.Main.Get<Button>("HorkDismiss").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                board.Spikes.Clear();
                board.CheckGroupSpikes("Horkkisen",10,92000);
                Check(board.CheckGroupSpikes("Horkkisen",15,96000)==5 && board.Main.Get<Border>("HorkBanner").Visibility==Visibility.Visible,"Horkkisen local population increase triggers special report");
                board.Main.Get<Button>("HorkDismiss").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                tactical.ShowLog(new Signal[0].ToList(),"Test");
                // Verify excluded system suppresses scanned whites in Poll() while keeping red/orange.
                using(var proto=Sample(1)){
                    var exBoard=new Dashboard(new Settings{LocalPreview=true,PreviewAccepted=true,LocalRiskAccepted=true},false);
                    var exZone=exBoard.Commit(null,new Zone{Device="one",Width=proto.Width,Height=proto.Height,NameStart=18,Location=new Place{Manual="4-HWWF"}});
                    exBoard.Poll(z=>Sample(1));exBoard.Poll(z=>Sample(1));
                    Check(exZone.Alarm.Confirmed==2,"excluded 4-HWWF skips scanned whites (only 2 red/orange counted out of 4 non-friendly)");
                }
                Check(board.RemoveExcludedSystem("Jita") && !board.IsExcludedSystem("Jita"),"remove excluded system");
                var persistedEx=Settings.Parse(codec.Serialize(settings));
                Check(persistedEx.ExcludedSystems.Single()=="4-HWWF" && persistedEx.SpikeThreshold==10 && persistedEx.ExcludedSpikeThreshold==20,"excluded systems persist");
                board.Main.Get<Button>("SoundLess").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(settings.SoundJumps==5,"range control applies to settings");
                board.Main.Get<Button>("DefaultRange").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(settings.SoundJumps==6&&settings.MediumJumps==4,"range control resets to defaults");
                board.ApplyLimit("Urgent","7");Check(settings.UrgentJumps==7&&settings.MediumJumps==7,"editable range keeps limits ordered");
                board.ApplyLimit("Sound","4");Check(settings.UrgentJumps==4 && settings.RangeTone(5)==0,"numeric outer limit");
                board.ApplyLimit("Sound","99");Check(settings.SoundJumps==4,"reject out of range input");
                board.Main.Get<Button>("DefaultRange").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var workspace=board.Main.Get<Grid>("Workspace");
                var layoutRoot=(FrameworkElement)board.Main.Content;
                var highDpi=new System.Windows.Size(2560,1440);
                layoutRoot.Measure(highDpi);layoutRoot.Arrange(new Rect(highDpi));layoutRoot.UpdateLayout();
                Check(workspace.ActualWidth==2558 && chart.ActualWidth>2000 && feed.ActualHeight>350,"4K at 150 percent Windows scale");
                var wide=new System.Windows.Size(3840,2160);layoutRoot.Measure(wide);layoutRoot.Arrange(new Rect(wide));layoutRoot.UpdateLayout();
                Check(workspace.ActualWidth==3838 && workspace.ActualHeight==2126 && chart.ActualWidth>3100 && feed.ActualHeight>600,"4K expands map and feed instead of magnifying");
                tactical.ShowLog(new System.Collections.Generic.List<Signal>(),"Test");Render(board.Main,"links-cleared");
                Check(chart.PilotLinks.Count==0 && chart.MarkButtons.Count==0,"expired link bounds removed");
                tactical.Select(jita,true);
                var dialog=UI.Read<Window>("Location.xaml");dialog.Resources=board.Main.Resources;
                dialog.Get<TextBlock>("Heading").Text="区域 1 星系定位";
                dialog.Get<TextBlock>("Pilot").Text="尚未授权，可直接框选或手填";
                dialog.Get<TextBox>("Callback").Text=EsiLocation.Callback;
                Render(dialog,"location");
                var demo=Dashboard.Sample(board.Main);
                Render(demo,"sample");
                var members=demo.Get<StackPanel>("WithHeader");
                var numbered=new RenderTargetBitmap(220,121,96,96,System.Windows.Media.PixelFormats.Pbgra32);
                numbered.Render(members);
                var numberPng=new PngBitmapEncoder();numberPng.Frames.Add(BitmapFrame.Create(numbered));
                using(var buffer=new MemoryStream()){
                    numberPng.Save(buffer);buffer.Position=0;
                    using(var b=new Bitmap(buffer)){
                        var zone=new Zone{Width=220,Height=121,Device="a",NameStart=20};
                        var read=Reader.Scan(b,zone);
                        Check(!read.CountBox.IsEmpty && read.Rows.Count==4 && read.Count(false)==0,"person header excluded from standings");
                        using(var crop=b.Clone(read.CountBox,PixelFormat.Format32bppRgb))
                            Check(RosterCount.Recognize(crop)==27,"first number after person icon");
                        var cal=new Calibration(board.Main,b,zone,"1",false);
                        Render(cal.Dialog,"count-tune");
                        Check(cal.Dialog.Get<TextBlock>("CountHint").Text.Contains("27"),"calibration detects local population");
                        zone.Population=new PopulationBox{X=18,Y=1,Width=55,Height=22};
                        var saved=Settings.Parse(codec.Serialize(new Settings{Zones={zone}})).Zones[0];
                        var marked=Reader.Scan(b,saved);
                        Check(marked.Rows.Count==4 && marked.CountBox==zone.Population.Bounds(),"manual ROI persistence");
                        var meter=new RosterCount();
                        for(int wait=0;wait<60 && !marked.Population.HasValue;wait++){
                            meter.Update(b,marked,wait*50);
                            System.Threading.Thread.Sleep(25);
                        }
                        Check(marked.HeaderInk && new RosterGuard().Inspect(saved,marked)==null,"valid digits in manual header");
                        var guard=new RosterGuard();var autoZone=new Zone{Width=220,Height=121,NameStart=20};
                        Check(guard.Inspect(autoZone,read)==null&&guard.Inspect(autoZone,read)==null,"learn existing person header");
                        Check(marked.Population==27,"background population OCR");
                        using(var g=Graphics.FromImage(b))g.FillRectangle(Brushes.Black,marked.CountBox);
                        var changed=Reader.Scan(b,saved);
                        Check(new RosterGuard().Inspect(saved,changed)!=null && guard.Inspect(autoZone,Reader.Scan(b,autoZone))!=null,"covered calibrated and automatic headers");
                        meter.Update(b,changed,4000);
                        Check(!changed.Population.HasValue,"changed crop does not carry stale total");
                    }
                }
                Check(RosterCount.Parse("1,204")==1204 && RosterCount.Parse("227 42")==227 && RosterCount.Parse("Pilot 7")==null,"reject names and parse first count");
                string[] ids={"Good","White","Missing","Yellow","Orange","Red"};
                int[] levels={0,1,0,1,2,3};
                for(int j=0;j<ids.Length;j++){
                    demo.Get<Button>(ids[j]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    var roster=members;roster.UpdateLayout();
                    var frame=new RenderTargetBitmap(220,121,96,96,System.Windows.Media.PixelFormats.Pbgra32);
                    frame.Render(roster);
                    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(frame));
                    using(var stream=new MemoryStream()){
                        png.Save(stream);stream.Position=0;
                        using(var bmp=new Bitmap(stream)){
                            var read=Reader.Scan(bmp,new Zone{NameStart=20});
                            Console.WriteLine(ids[j]+": "+String.Join(" ",read.Rows.Select(r=>r.Kind.ToString())));
                            if(ids[j]=="Yellow")Check(read.Yellows==1,"yellow tag");
                            Check(read.Rows.Count==4 && read.Level(false)==levels[j],"demo "+ids[j]);
                        }
                    }
                }
                using(var bmp=Sample(1)){
                    var z=new Zone{Width=bmp.Width,Height=bmp.Height,NameStart=18};
                    var cal=new Calibration(board.Main,bmp,z,"1",false);cal.Dialog.MaxHeight=650;
                    Render(cal.Dialog,"tune");
                    board.Main.Get<TextBox>("Input").Text="Chribba";
                    board.Main.Get<StackPanel>("Empty").Visibility=Visibility.Collapsed;
                    board.Main.Get<ListBox>("Pilots").ItemsSource=result;
                    var batch=new SelectionBatch(settings.Zones);
                    var left=new Rectangle(-1920,-100,1920,1080);
                    var right=new Rectangle(0,0,1920,1080);
                    Check(batch.Add(new Rectangle(-45,0,168,174),"left",left,1)!="","no spanning");
                    Check(batch.Add(new Rectangle(10,0,18,12),"right",right,1)!="","too small");
                    for(int i=0;i<4;i++)
                    {
                        var r=new Rectangle(i==0?-300:i*200,80,168,174);
                        Check(batch.Add(r,i==0?@"\\.\DISPLAY2":@"\\.\DISPLAY1",i==0?left:right,1)=="","multiple selections");
                    }
                    batch.Undo();Check(batch.Items.Count==3,"undo");
                    Check(batch.Add(new Rectangle(820,100,190,220),"right",right,1.5)=="" && batch.Items[3].NameStart==26 && batch.Items[0].NameStart==17,"mixed scaling");
                    batch.Undo();
                    Check(batch.Add(batch.Items[2].Bounds(),"right",right,1)!="","ignore duplicate");
                    foreach(var item in batch.Items){
                        item.Location=new Place{Manual="Jita"};
                        board.Commit(null,item);
                    }
                    Check(board.Areas.Count==3 && settings.Zones.Count==3 && board.Areas[2].Zone.Id==3,"append");
                    var stored=Settings.Parse(codec.Serialize(settings));
                    Check(stored.Zones.Count==3 && stored.Zones[0].X==-300 && stored.Zones[2].Id==3,"persist multiple");
                    board.Main.Get<Button>("Mute").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Func<Zone,Bitmap> capture=area=>Sample(1);
                    board.Poll(capture);board.Poll(capture);
                    var demoLocal=board.Areas[0].Delay;
                    demoLocal.Reset();for(int k=0;k<=4;k++)demoLocal.Tick(2,k*550);
                    board.RecordSound(3,0,true,"新增");
                    Check(board.History.First().Source=="本地"&&board.History.First().Place=="Jita","local history includes active system");
                    Check(board.Areas.All(a=>a.Alarm.Level==3) && board.Main.Get<TextBlock>("State").Text.Contains("3 区"),"all regions monitored");
                    board.Poll(zoneView=>zoneView.Id==1?new Bitmap(168,174):capture(zoneView));
                    Check(demoLocal.Audible==0 && board.Areas[0].Live==null && board.Areas[0].Paused!="" &&
                        board.Areas[1].Alarm.Level==3 && !board.Main.Get<Button>("CopyAlert").IsEnabled,"obstruction cancels one local alert and blocks stale copy");
                    board.Poll(capture);
                    Check(board.Areas[0].Paused=="" && demoLocal.Audible==0 && !board.Areas[0].Stable,"restored list starts confirmation from scratch");
                    for(int wait=0;wait<80 && !board.Main.Get<Button>("CopyAlert").IsEnabled;wait++){
                        System.Threading.Thread.Sleep(60);board.Poll(capture);
                    }
                    Check(board.Main.Get<TextBox>("Message").Text=="Jita 4人 War Target Orange Sky nv","three regions deduplicated");
                    var editor=board.Main.Get<TextBox>("Message");editor.Text="Jita 4 edited nv";board.Poll(capture);
                    Check(editor.Text=="Jita 4 edited nv" && board.Main.Get<Button>("ResetMessage").IsEnabled,"stable draft survives polling");
                    nav("ResetMessage");
                    Check(editor.Text=="Jita 4人 War Target Orange Sky nv" && board.Main.FindName("CopyKey")==null,"click to restore, no alert shortcut");
                    Check(stored.Zones[0].Location.Manual=="Jita","location persistence");
                    board.Main.Get<Button>("Toggle").Content="停止监控";
                    var strip=board.Main.Get<System.Windows.Controls.Primitives.UniformGrid>("GroupStrip");
                    Check(strip.Children.Count==1 && tactical.Chart.Local[jita.Id]==4,"three views one local badge");
                    foreach(var view in board.Areas)view.Live.Population=27;
                    board.RefreshReport();
                    Check(board.Main.Get<TextBlock>("Population").Text=="本地 27" && board.Main.Get<TextBox>("Message").Text=="Jita 4人 War Target Orange Sky nv","population distinct from threat count, never summed");
                    board.Areas[0].Live.Population=28;board.RefreshReport();
                    Check(board.Main.Get<TextBlock>("Population").Text=="本地 待核对" && tactical.Chart.Local[jita.Id]==4,"inconsistent counts do not change alarms");
                    board.Areas[0].Live.Population=27;board.RefreshReport();
                    Render(board.Main,"results");
                    board.Areas[2].Zone.Location.Manual="jita";
                    board.RefreshReport();
                    Check(!board.Main.Get<Button>("Next").IsEnabled,"case insensitive system grouping");
                    board.Areas[2].Zone.Location.Manual="Amarr";board.Poll(capture);
                    Check(!tactical.Chart.Local.ContainsKey(atlas.Find("Amarr").Id),"no old roster on first frame after travel");
                    board.Poll(capture);
                    Check(strip.Children.Count==2 && tactical.Chart.Local.Count==2,"two simultaneous local groups");
                    board.Areas[0].Source=(IntPtr)41;board.Areas[2].Source=(IntPtr)42;
                    board.RememberClient((IntPtr)42,"Pilot Two");board.RefreshReport();
                    Check(editor.Text.StartsWith("Amarr 4人 ") && board.DefaultLocationSystem(new Place())=="Amarr","focus picks the client's full roster and location, not a map click");
                    editor.Text="Amarr draft nv";board.RememberClient((IntPtr)41,"Pilot One");board.RefreshReport();
                    Check(editor.Text=="Amarr draft nv" && board.DefaultLocationSystem(new Place())=="Jita","changing focused client preserves manual edits");
                    nav("ResetMessage");board.RememberClient((IntPtr)42,"Pilot Two");board.RefreshReport();
                    board.RememberClient((IntPtr)41,"Pilot One");board.RefreshReport();
                    Check(editor.Text.StartsWith("Jita 4人 "),"switch back to first matching group");
                    board.Areas[0].Source=board.Areas[2].Source=IntPtr.Zero;
                    board.ApplyFontStyle("cute",false);board.ApplyTheme("cotton",false);
                    Render(board.Main,"theme-cotton-zones");
                    board.ApplyFontStyle("default",false);board.ApplyTheme("carbon",false);
                    ((Button)strip.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Check(tactical.Chart.Selected==atlas.Find("Amarr") && board.Main.Get<Button>("SetPlace").Visibility==Visibility.Visible,"monitor group selects map and shows SetPlace");
                    Check(board.Main.Get<TextBox>("Message").Text.StartsWith("Amarr 4人 "),"separate systems");
                    tactical.Select(jita,true);
                    Check(board.Main.Get<TextBox>("Message").Text.StartsWith("Amarr 4人 "),"map browsing does not redirect copy target");
                    settings.RedOnly=true;
                    board.Poll(capture);board.Poll(capture);
                    Check(board.Main.Get<TextBox>("Message").Text.StartsWith("Amarr 4人 ") && board.Areas[2].Alarm.Confirmed==2,"all four colors despite audio filter");
                    settings.RedOnly=false;
                    board.Poll(a=>a.Id==3?new Bitmap(168,174):capture(a));
                    Check(!board.Main.Get<Button>("CopyAlert").IsEnabled && !tactical.Chart.Local.ContainsKey(atlas.Find("Amarr").Id),"lost region suppresses alert");
                    board.Poll(capture);board.Poll(capture);
                    board.Main.Get<Button>("LookupTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Render(board.Main,"lookup");
                    Check(board.Main.Get<Border>("IntelPanel").Visibility==Visibility.Visible && board.Main.Get<Border>("Drawer").Visibility==Visibility.Visible,"query alongside monitoring");
                    for(int k=0;k<4;k++){
                        var extra=batch.Items[1].Copy();
                        extra.X+=600+k*200;
                        board.Commit(null,extra);
                    }
                    for(int index=3;index<7;index++)board.Areas[index].Zone.Location.Manual=new[]{"Tama","Perimeter","Uedama","NFM-0V"}[index-3];
                    board.Poll(capture);board.Poll(capture);
                    for(int step=0;step<4;step++)board.Main.Get<Button>("Next").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Check(board.Main.Get<TextBlock>("SystemName").Text=="NFM-0V" && strip.Children.Count==2,"page to sixth monitor group");
                    board.Main.Get<Button>("Next").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Check(board.Main.Get<TextBlock>("SystemName").Text=="Jita","wrap around monitor groups");
                    Render(board.Main,"many");
                    Check(board.Main.Get<ScrollViewer>("ZoneScroll").ScrollableHeight>0,"scrolling list");
                    var seven=Settings.Parse(codec.Serialize(settings));
                    Check(seven.Zones.Count==7 && seven.Zones.Last().Id==7,"restore seven areas");
                    while(board.Areas.Count>3)board.Remove(board.Areas.Last());
                    var third=board.Areas[2];
                    board.Remove(board.Areas[1]);
                    Check(board.Areas.Count==2 && board.Areas[1]==third && third.Alarm.Level==3,"remove middle without reset");
                    var replacement=third.Zone.Copy();replacement.X=500;
                    board.Commit(third,replacement);
                    Check(settings.Zones[1].X==500 && settings.Zones[1].Id==3 && third.Alarm.Level==0,"reselect");
                    var enabled=third.Card.Get<CheckBox>("Enable");
                    enabled.IsChecked=false;enabled.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    board.Poll(capture);board.Poll(capture);
                    Check(!third.Zone.Enabled && board.Main.Get<TextBlock>("State").Text.Contains("1 区"),"disabled area ignored");
                    board.Remove(third);board.Remove(board.Areas[0]);
                    Check(tactical.Chart.Local.Count==0 && !board.Main.Get<Button>("CopyAlert").IsEnabled,"clear local map markers and copy state");
                    Check(board.Areas.Count==0 && settings.Zones.Count==0 && board.Main.Get<StackPanel>("NoZones").Visibility==Visibility.Visible,"clear regions");
                }
                Console.WriteLine("PASSED "+passed+" checks + XAML render");return 0;
            }catch(Exception e){Console.WriteLine(e);return 1;}
        }
    }
}
