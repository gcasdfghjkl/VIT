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
        static void CheckCurrentHull(Universe atlas)
        {
            var now=DateTime.UtcNow;
            Func<int,string,Signal> parse=(age,text)=>{
                var e=new Signal{Time=now.AddSeconds(-age),Text=text,Channel="Fleet",Pilot="Scout"+age};
                ChannelIntel.Analyze(atlas,e,false,null,new string[0]);return e;
            };
            var marked=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase){"GREY VEIL"};
            Func<Signal[],IntelFrame> frame=rows=>IntelFrame.Build(rows,now,75,true,150,600,marked);
            var normal=parse(41,"O-0ERG Grey Veil Osprey Navy Issue");
            var plain=frame(new[]{normal});
            Check(normal.Hull=="鱼鹰级海军型" && normal.Targets.Single()=="Grey Veil" && plain.Watches.Count==0 &&
                plain.Bubbles.Single().Kind=="危险" && plain.Risk.Contains(normal.At.Id) && marked.Contains("Grey Veil"),"ordinary current hull beats saved mark without deleting it");
            var scout=parse(65,"4-HWWF Grey Veil Helios");var dictor=parse(60,"4-HWWF PilotTwo Sabre");
            var corrected=frame(new[]{normal,dictor,scout});
            Check(corrected.Watches.Count==0 && corrected.ActiveReports.ContainsKey(normal.At.Id),"correction blocks stale cross-system covert pairing");
            Check(IntelFrame.Build(new[]{scout,dictor,normal},now,75,true).Watches.Count==0,"old pairing cannot recreate unmarked pilot");
            Check(frame(new[]{scout,dictor,normal,parse(1,"4-HWWF Grey Veil Helios")}).Watches.Single(w=>w.Name=="Grey Veil").Confirmed,"new scout evidence reopens pairing");
            var prior=parse(55,"O-0ERG Grey Veil Hound");
            var same=frame(new[]{prior,normal});
            Check(same.Watches.Count==0 && same.Bubbles.Single().WatchReason=="" && !same.Bubbles.Single().Summary.Contains("疑隐投") && prior.WatchReason!="","inherited suspicion removed from ordinary bubble only");
            var nv=parse(1,"T-ZWA1 Grey Veil nv");
            Check(frame(new[]{normal,nv}).Watches.Count==0,"fresh raw sighting covers a move");
            var old=parse(151,normal.Text);
            Check(frame(new[]{old,nv}).Watches.Single().Manual,"expired original and remembered hull cannot suppress a new watch");
            var memory=nv.Clone();ChannelIntel.ReconcileWithHistory(memory,new[]{normal}.ToList());
            Check(memory.HullMemoryAt==normal.Time && frame(new[]{memory}).Watches.Single().Manual,"memory alone cannot stand down");
            foreach(string text in new[]{"Grey Veil Osprey Navy Issue","Osprey Navy Issue"}){
                var follow=parse(3,text);follow.Pilot=prior.Pilot;
                ChannelIntel.Context(follow,new[]{prior}.ToList(),atlas);
                string name;
                Check(follow.Inferred && frame(new[]{prior,follow}).Watches.Single().Manual && CovertRules.HullEvidence(follow,out name)==0,"inferred follow-up is not independent counterevidence: "+text);
            }
            var uncertain=normal.Clone();uncertain.Likely=true;
            Check(frame(new[]{uncertain}).Watches.Single().Manual,"uncertain hull keeps watch");
            foreach(string ship in new[]{"Tengu","Legion","Proteus","Loki","Astero","Stratios","Crane"})
                Check(frame(new[]{parse(5,"O-0ERG Grey Veil "+ship)}).Watches.Single().Manual,"covert-capable hull remains protected: "+ship);
            var group=parse(50,"O-0ERG Grey Veil, PilotTwo Hound");var reply=parse(1,"Drake");reply.Pilot=group.Pilot;
            ChannelIntel.Context(reply,new[]{group}.ToList(),atlas);
            Check(frame(new[]{group,reply}).Watches.Any(w=>w.Name=="Grey Veil"),"ship-only follow-up cannot resolve a fleet");
            marked.Add("PilotTwo");
            var second=parse(55,"O-0ERG PilotTwo Hound");second.Pilot=normal.Pilot;
            Check(frame(new[]{second,normal}).Watches.Single().Name=="PilotTwo","original solo hull clears only that pilot after roster merge");
        }
        static void CheckShuttleRows(Universe atlas)
        {
            var now=DateTime.UtcNow;
            Func<int,string,Signal> parse=(age,text)=>{
                var e=new Signal{Time=now.AddSeconds(-age),Text=text,Channel="Fleet",Pilot="Reporter"};
                ChannelIntel.Analyze(atlas,e,false,null,new string[0]);return e;
            };
            Action<Signal[]> mixed=rows=>{
                var frame=IntelFrame.Build(rows,now,75,true);
                var shown=frame.Bubbles.Single();
                Check(shown.Targets.Length==2 && shown.ShuttleRow("VEX MARLOW") && !shown.ShuttleRow("PilotTwo") &&
                    !shown.IsShuttle && !frame.LowPriority.Contains(shown.At.Id) && !frame.Shuttles.Contains(shown.At.Id),
                    "only the shuttle pilot in a mixed report: "+shown.Text+" / "+String.Join(",",shown.Targets));
            };
            foreach(string text in new[]{"Vex Marlow Caldari Shuttle, PilotTwo nv","PilotTwo nv，Vex Marlow 穿梭机",
                "Vex Marlow Shuttle PilotTwo nv","Vex Marlow Shuttle, PilotTwo","PilotTwo unknown, Vex Marlow Shuttle",
                "Vex Marlow 穿梭机，PilotTwo 舰型不明","Vex Marlow Shuttle, PilotTwo Drake"})mixed(new[]{parse(1,"4-HWWF "+text)});
            var colored=new Signal{Time=now,Text="4-HWWF PilotTwo nv, Vex Marlow Shuttle",Colored=true};
            ChannelIntel.Analyze(atlas,colored,false,null,new string[0],colored.Text.Replace("PilotTwo","||||||||").Replace("Vex Marlow","||||||||||"),new[]{"PilotTwo","Vex Marlow"});
            mixed(new[]{colored});
            var solo=parse(10,"4-HWWF Vex Marlow Shuttle");
            var tags=new System.Collections.Generic.Dictionary<string,PilotTag>(StringComparer.OrdinalIgnoreCase){{"Vex Marlow",PilotTag.Harmless}};
            var sighting=parse(2,"4-HWWF Vex Marlow nv");
            Check(IntelFrame.Build(new[]{sighting},now,75,true,pilotTags:tags).LowPriority.Contains(sighting.At.Id),"only harmless still lowers priority");
            tags["Vex Marlow"]|=PilotTag.Whaler;
            var mixedTags=IntelFrame.Build(new[]{sighting},now,75,true,pilotTags:tags);
            Check(!mixedTags.LowPriority.Contains(sighting.At.Id) && !mixedTags.Watches.Any() && !IntelFrame.Build(new[]{solo},now,75,true,pilotTags:tags).LowPriority.Contains(solo.At.Id),"manual whaler prevents harmless demotion without fabricating a covert watch");
            tags["Vex Marlow"]|=PilotTag.Dropper;
            var dropper=IntelFrame.Build(new[]{sighting},now,75,true,pilotTags:tags).Watches.Single();
            Check(dropper.Manual && !dropper.Whaler,"mixed dropper works without parallel marked list; whaler evidence remains independent");
            tags["Vex Marlow"]=PilotTag.GateCamper;
            var camper=IntelFrame.Build(new[]{sighting},now,75,true,pilotTags:tags);
            Check(!camper.LowPriority.Contains(sighting.At.Id) && !camper.Watches.Any(),"manual gate camper stays ordinary without inventing a covert watch");
            mixed(new[]{solo,parse(1,"4-HWWF PilotTwo nv")});
            mixed(new[]{parse(10,"4-HWWF PilotTwo nv"),parse(1,"4-HWWF Vex Marlow Shuttle")});
            var follow=parse(1,"PilotTwo nv");ChannelIntel.Context(follow,new[]{solo}.ToList(),atlas);
            mixed(new[]{follow});
            Check(solo.IsShuttle && solo.Targets.Length==1,"merge does not mutate original shuttle report");
            var team=parse(2,"4-HWWF Vex Marlow, PilotTwo, Shuttle");
            Check(team.Targets.Length==2 && !team.IsShuttle && !team.Targets.Any(team.ShuttleRow),"unassigned fleet hull cannot tint a pilot");
            var list=parse(2,"4-HWWF Vex Marlow, PilotTwo Shuttle");
            Check(!list.IsShuttle && !list.Targets.Any(list.ShuttleRow),"a roster with one trailing ship is not an explicit pair");
            var truncated=parse(2,"4-HWWF PilotOne Shuttle, PilotTwo Shuttle, PilotThree Shuttle, PilotFour Shuttle, PilotFive nv");
            Check(truncated.Targets.Length==4 && truncated.Targets.All(truncated.ShuttleRow) && !truncated.IsShuttle,"unknown fifth pilot outside visible rows keeps the group at normal priority");
            Check(!parse(2,"4-HWWF +2 PilotTwo Shuttle").IsShuttle,"an unnamed second pilot also prevents demotion");
            Check(parse(2,"4-HWWF Vex Marlow Shuttle, PilotTwo Shuttle").IsShuttle,"two confirmed shuttles retain low priority");
            var changed=IntelFrame.Build(new[]{solo,parse(6,"4-HWWF PilotTwo nv"),parse(2,"4-HWWF Vex Marlow Drake")},now,75,true);
            Check(!changed.Bubbles.Single().ShuttleRow("Vex Marlow"),"replacement hull removes stale row");
            var memory=parse(1,"T-ZWA1 Vex Marlow, PilotTwo nv");
            ChannelIntel.ReconcileWithHistory(memory,new[]{solo}.ToList());
            mixed(new[]{memory});
        }
        static void CheckBucketReports(Universe atlas)
        {
            var known=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase){"MTU Jones","Vex Marlow"};
            Func<string,Signal> parse=text=>{
                var e=new Signal{Text="4-HWWF* "+text,Pilot="Scout"};
                ChannelIntel.Analyze(atlas,e,false,null,new string[0],knownPilots:known);return e;
            };
            foreach(string text in new[]{"Vex Marlow mtu","MTU Vex Marlow","Vex Marlow 垃圾桶","Vex Marlow正在踢桶","踢桶人 Vex Marlow","Vex Marlow 打移动式牵引装置","Vex Marlow shooting my Mobile Tractor Unit"}){
                var e=parse(text);
                Check(e.At==atlas.Find("4-HWWF") && e.Targets.SequenceEqual(new[]{"Vex Marlow"}) && ChannelIntel.BucketReport(e),"bucket report keeps only real ID: "+text);
            }
            foreach(string text in new[]{"MTU","Mobile Tractor Unit","垃圾桶","踢桶"}){
                var e=parse(text);
                Check(e.Targets.Length==0 && !ChannelIntel.BucketReport(e),"bucket keyword is not an ID: "+text);
            }
            foreach(string text in new[]{"Vex Marlow 踢桶吗","Vex Marlow MTU?","Vex Marlow safe MTU","Vex Marlow 不是踢桶人","XMTU","MTU-Wolf","MTU Jones nv"})
                Check(!ChannelIntel.BucketReport(parse(text)),"no bucket assignment: "+text);
            Check(parse("MTU Jones nv").Targets.SequenceEqual(new[]{"MTU Jones"}),"preserve known surname and given name");
            var white=new Signal{Text="4-HWWF Vex Marlow MTU",Colored=true};
            ChannelIntel.Analyze(atlas,white,false,null,new string[0],white.Text,new[]{"MTU"},true);
            Check(white.Targets.Length==0 && !ChannelIntel.BucketReport(white),"white pilot veto even with amber keyword");
            var amber=new Signal{Text=white.Text,Colored=true};
            ChannelIntel.Analyze(atlas,amber,false,null,new string[0],"4-HWWF |||||||||| MTU",new[]{"Vex Marlow"},true);
            Check(ChannelIntel.BucketReport(amber) && amber.Targets.Single()=="Vex Marlow","white keyword can describe an amber ID");
            amber.Targets=new[]{"Vex Marlow","Borrowed Pilot"};
            Check(!ChannelIntel.BucketReport(amber),"never persist an inherited target");
        }
        static void CheckHullMemory(Universe atlas)
        {
            CheckBucketReports(atlas);
            CheckCurrentHull(atlas);
            CheckShuttleRows(atlas);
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
            Check(book.Events.Count==423 && book.ReportHistory.Count==3 && book.ReportHistory.Last().Text==source.Text,
                "display archive preserves reports beyond the rolling parser window without injecting them into live intel");
        }
        static void CheckWhiteCorrections(Universe atlas)
        {
            var now=DateTime.UtcNow;
            Func<int,string,string> line=(age,text)=>"[ "+now.AddSeconds(-age).ToString("yyyy.MM.dd HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture)+" ] Scout > "+text;
            string dir=Directory.CreateDirectory("check/white-corrections").FullName;
            string file=Path.Combine(dir,"Fleet_20261218_010000_111.txt");
            string duplicate=Path.Combine(dir,"Fleet_20261218_010000_222.txt");
            const string body="T-ZWA1 Grey Veil";
            string[] rows={line(30,body),line(25,"Drake")};
            File.WriteAllLines(file,rows);File.WriteAllLines(duplicate,rows);
            var book=new LogBook(atlas);
            Action<ScreenFrame> update=f=>book.Update(dir,"Fleet","",f,null,true);
            Func<LinkInk,ScreenFrame> shot=ink=>{
                var f=new ScreenFrame();
                f.Rows.Add(new[]{new ScreenWord("T-ZWA1",LinkInk.Plain),new ScreenWord("Grey Veil",ink)});return f;
            };
            update(null);
            Check(book.Intel.Count==2 && book.Intel.All(e=>e.Targets.Contains("Grey Veil")),"text pilot and ship follow-up are provisional");
            update(shot(LinkInk.Unknown));
            Check(book.Intel.Count==2 && book.Retracted.Count==0,"unknown ink cannot veto a text pilot");
            update(shot(LinkInk.Plain));
            Check(book.Intel.Count==0 && book.Retracted.Count==2 && book.Retracted.All(e=>e.Targets.Single()=="Grey Veil") &&
                book.Events.Single(e=>e.Text==body).Colored,"white invalidates text-only danger and inferred ship, once per logical row");
            Check(book.MatchedRows==1 && book.ScreenMatches.Single().Text==body && book.ScreenMatches[0].WhiteMask==body &&
                book.ScreenMatches[0].Targets.Length==0,"preview keeps one verified white row even when no intel remains");
            var gold=shot(LinkInk.Entity);update(gold);
            Check(book.Intel.Count==2 && book.Retracted.Count==0,"new amber link restores context");
            var white=shot(LinkInk.Plain);update(white);
            Check(white.NeedsReview && book.ScreenMatches.Single().Targets.Length==0 && book.Intel.Count==2,
                "preview shows current white evidence while the saved amber link awaits a fresh capture");
            update(null);
            Check(book.ScreenMatches.Length==0 && book.MatchedRows==0,"no frame cannot preview saved evidence");
            update(white);
            var copy=shot(LinkInk.Plain);copy.SampleId=white.SampleId;update(copy);
            Check(book.Intel.Count==2 && book.Retracted.Count==0,"duplicate clients, cached frame and copy are one vote");
            update(shot(LinkInk.Unknown));update(shot(LinkInk.Plain));
            Check(book.Intel.Count==2,"unknown sample breaks consecutive white votes");
            update(shot(LinkInk.Entity));update(shot(LinkInk.Plain));
            Check(book.Intel.Count==2,"amber resets pending white");
            update(null);update(shot(LinkInk.Plain));
            Check(book.Intel.Count==0 && book.Retracted.Count==2,"two independent white captures remove a confirmed link");
            update(gold);
            Check(book.Intel.Count==0 && book.Retracted.Count==0 && book.ScreenMatches.Length==0,"replaying an old amber frame cannot restore or preview a corrected pilot");
            File.WriteAllLines(duplicate,rows.Take(1));update(null);
            Check(book.Intel.Count==0 && book.Events.All(e=>e.Targets.Length==0),"truncated client reread inherits correction without a frame");
            update(shot(LinkInk.Entity));
            Check(book.Intel.Any(e=>e.Targets.Contains("Grey Veil")),"fresh amber can restore a twice-corrected pilot");

            const string fact="4-HWWF Grey Veil Drake";
            File.WriteAllLines(file,new[]{line(20,fact),line(10,"O-0ERG Grey Veil nv")});
            File.WriteAllText(duplicate,"");book=new LogBook(atlas);update(null);
            Check(book.Intel.First().HullMemoryAt!=DateTime.MinValue,"provisional pilot seeds hull memory");
            var correction=new ScreenFrame();correction.Rows.Add(new[]{new ScreenWord(fact,LinkInk.Plain)});update(correction);
            Check(book.Intel.Count==2 && book.Intel.Last().Targets.Length==0 && book.Intel.Last().Hull!="" &&
                book.Intel.First().Hull=="" && book.Intel.First().Targets.Single()=="Grey Veil" && book.Retracted.Single().Text==fact,
                "independent hull danger remains, but corrected pilot cannot seed memory or veto another report");

            File.WriteAllLines(file,new[]{line(8,"T-ZWA1 Grey Veil, Vex Marlow nv")});book=new LogBook(atlas);
            Func<LinkInk,ScreenFrame> pair=ink=>{
                var f=new ScreenFrame();f.Rows.Add(new[]{new ScreenWord("T-ZWA1",LinkInk.Entity),new ScreenWord("Grey Veil",ink,true),
                    new ScreenWord("Vex Marlow",LinkInk.Entity,true),new ScreenWord("nv",LinkInk.Plain)});return f;
            };
            update(pair(LinkInk.Entity));update(pair(LinkInk.Plain));
            Check(book.Intel.Single().Targets.Length==2,"one white sample cannot remove one member of a confirmed roster");
            update(pair(LinkInk.Plain));
            Check(book.Intel.Single().Targets.Single()=="Vex Marlow" && book.Retracted.Single().Targets.Single()=="Grey Veil",
                "mixed correction retracts only the lost link and keeps the other amber pilot");

            File.WriteAllLines(file,new[]{line(8,"T-ZWA1 Grey Veil, Grey Veil nv")});book=new LogBook(atlas);
            Func<LinkInk,LinkInk,ScreenFrame> repeated=(left,right)=>{
                var f=new ScreenFrame();f.Rows.Add(new[]{new ScreenWord("T-ZWA1",LinkInk.Plain),new ScreenWord("Grey Veil",left),
                    new ScreenWord("Grey Veil",right),new ScreenWord("nv",LinkInk.Plain)});return f;
            };
            update(repeated(LinkInk.Entity,LinkInk.Channel));
            update(repeated(LinkInk.Channel,LinkInk.Plain));update(repeated(LinkInk.Channel,LinkInk.Plain));
            Check(book.Intel.Single().Targets.Single()=="Grey Veil" && book.Retracted.Count==0,
                "a channel link turning white is not evidence about an identically spelled amber link");
            update(repeated(LinkInk.Plain,LinkInk.Channel));update(repeated(LinkInk.Plain,LinkInk.Channel));
            Check(book.Intel.Single().Targets.Length==0 && book.Retracted.Single().Targets.Single()=="Grey Veil",
                "only the original amber occurrence needs two white samples");

            const string prose="T-ZWA1 Zexi Xafa Quibo Xava Tergi";
            File.WriteAllLines(file,new[]{line(8,prose),line(5,"clr")});book=new LogBook(atlas);update(null);
            Check(book.Intel.Count==2 && book.Intel.All(e=>e.Targets.Length==0),"ambiguous text can trigger anonymous danger and an inferred clear");
            var plain=new ScreenFrame();plain.Rows.Add(new[]{new ScreenWord(prose,LinkInk.Plain)});update(plain);
            Check(book.Intel.Count==1 && book.Intel.Single().At==null && book.Intel.Single().Kind=="安全" &&
                book.Retracted.Count==2 && book.Retracted.All(e=>e.Targets.Length==0),
                "withdraw invalid anonymous report and dependent clear by their original keys");
            update(plain);
            Check(book.Retracted.Count==0 && book.ScreenMatches.Length==1,"cached preview does not repeat a withdrawal");
        }
        static void CheckChannelHistory(Universe atlas)
        {
            var folder=Directory.CreateDirectory("check/channel-history").FullName;
            var start=DateTime.UtcNow.AddMinutes(-58);
            Func<int,string,string> line=(sec,text)=>"[ "+start.AddSeconds(sec).ToString("yyyy.MM.dd HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture)+" ] Scout > "+text;
            var lines=new[]{line(0,"T-ZWA1* Grey Veil nv"),line(1,"WH")}.Concat(Enumerable.Range(2,425).Select(i=>line(i,"loc status")))
                .Concat(new[]{line(3475,"4-HWWF* +1 nv"),line(3476,"虫洞")}).ToArray();
            foreach(string id in new[]{"111","222"})File.WriteAllLines(Path.Combine(folder,"Fleet_20261218_010000_"+id+".txt"),lines);
            var book=new LogBook(atlas);book.Update(folder,"Fleet");
            Check(book.MatchedChannels==1,"two clients do not count the same channel twice");
            Check(book.Events.Count==429 && book.ReportHistory.Count==4 && book.Intel.Count==2,"deduplicated archive is separate from active parsing and sound input");
            var board=new Dashboard(new Settings(),false,atlas);var ui=board.Tactical;
            var list=board.Main.Get<ListBox>("ChannelLog");
            ui.SetScanSource(book);ui.DisplayReports();
            var oldest=book.ReportHistory.Last();var clock=oldest.Time.AddSeconds(3599);
            ui.UpdateOverlay(clock);
            Check(list.Items.Count==4 && list.Items.Cast<Signal>().Last().Brief.StartsWith("已失效") && !oldest.IsExpired &&
                !ui.Chart.Intel.ActiveReports.ContainsKey(oldest.At.Id) && !ui.Chart.Intel.Bubbles.Any(e=>e.At==oldest.At) &&
                ui.Chart.Intel.ActiveReports.ContainsKey(atlas.Find("4-HWWF").Id),"59:59 keeps an expired report without renewing old map risk or suppressing new intel");
            int notices=board.History.Count;
            board.Main.Get<Button>("Filter").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            ui.UpdateOverlay(clock);
            Check(list.Items.Count==429 && list.Items.Cast<Signal>().Last().IsExpired,"all messages show the same hour of history");
            ui.UpdateOverlay(clock.AddSeconds(1));
            Check(list.Items.Count==428 && list.Items.Cast<Signal>().All(r=>r.Time>oldest.Time),"exactly 60:00 removes the report without a log append");
            board.Main.Get<Button>("Filter").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            ui.DisplayReports();ui.UpdateOverlay(clock.AddSeconds(1));
            Check(list.Items.Count==3 && board.History.Count==notices,"reopening the report filter and replaying the snapshot cannot repeat channel events");
            board.Main.Close();
        }
        static void CheckChannelFilters(Universe atlas)
        {
            var settings=new Settings();settings.Favorites["GREY VEIL"]="";
            var board=new Dashboard(settings,false,atlas);var ui=board.Tactical;
            var list=board.Main.Get<ListBox>("ChannelLog");
            var tools=board.Main.Get<StackPanel>("ChannelTools");
            var controls=tools.Children.OfType<Grid>().SelectMany(g=>g.Children.Cast<UIElement>()).ToArray();
            var search=controls.OfType<TextBox>().ToArray();
            var merge=controls.OfType<CheckBox>().Single();
            Action<string> click=label=>controls.OfType<Button>().Single(b=>label.Equals(b.Content)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var now=DateTime.UtcNow.AddSeconds(-1);
            var scout=new Signal{Kind="危险",Time=now,At=atlas.Find("4-HWWF"),Channel="wc.Vale",Pilot="Lookout",
                Targets=new[]{"Grey Veil"},Text="4-HWWF Grey Veil Helios",Hull=Ships.Translate("Helios"),WatchReason="隐形特勤舰",Summary="Grey Veil"};
            var prior=scout.Clone();prior.Time=now.AddSeconds(-12);prior.Pilot="Earlier";
            var other=scout.Clone();other.Channel="wc.Dek";
            var tackle=new Signal{Kind="危险",Time=now,At=atlas.Find("Jita"),Channel="wc.Dek",Pilot="Lookout",Text="Jita Sabre",Hull=Ships.Translate("Sabre")};
            var valuable=new Signal{Kind="危险",Time=now,At=atlas.Find("T-ZWA1"),Channel="wc.Vale",Pilot="Scout",HighValue=true,Text="T-ZWA1 Paladin"};
            var chat=new Signal{Kind="发言",Time=now,Channel="wc.Vale",Pilot="Lookout",Text="hello"};
            var source=new[]{prior,scout,other,tackle,valuable,chat}.ToList();
            ui.ShowLog(source,"test");var frame=ui.Chart.Intel;int notices=board.History.Count;
            Check(!ui.ChannelFilterActive && merge.IsChecked==false && list.Items.Count==5 && ReferenceEquals(ui.FilterChannelRows(source),source),
                "channel tools default to unmodified report scope");
            search[0].Text=" VALE ";search[1].Text="veil";
            Check(list.Items.Count==2 && list.Items.Cast<Signal>().All(e=>e.Channel=="wc.Vale"),"channel and contact are independent case-insensitive terms");
            merge.IsChecked=true;merge.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            var latest=list.Items.Cast<Signal>().Single();
            Check(latest.Time==scout.Time && latest.ShortTime==scout.ShortTime && latest.Brief.StartsWith("×2") && latest.At==scout.At &&
                latest.BubbleKey==scout.BubbleKey && !ReferenceEquals(latest,scout) && scout.Summary=="Grey Veil" && prior.Summary==scout.Summary,
                "merge picks the latest clickable report without changing evidence or arrival identity");
            search[1].Text="earlier";
            Check(list.Items.Cast<Signal>().Single().Time==prior.Time,"search applies before combining different reporters");
            search[0].Clear();search[1].Text="4-hww";
            Check(list.Items.Count==2,"system search keeps repeated sightings separate across channels");
            search[1].Text="不存在的角色";
            Check(list.Items.Count==0 && ui.Chart.Intel==frame && frame.Risk.Contains(scout.At.Id) && board.History.Count==notices,
                "hiding every row cannot rebuild risk, review or sound state");
            click("重置");click("特别关注");
            Check(merge.IsChecked==false && list.Items.Count==3,"reset clears search and merging; favorites match targets not the reporter");
            click("高价值");Check(list.Items.Cast<Signal>().Single().At==valuable.At,"valuable channel reports");
            click("隐投");Check(list.Items.Count==3,"covert clues survive display sorting");
            click("轻拦");Check(list.Items.Cast<Signal>().Single().At==tackle.At,"light interdictor hull group");
            var generic=tackle.Clone();generic.Hull="拦截舰";
            var heavy=tackle.Clone();heavy.Hull="重型拦截舰";
            var remembered=tackle.Clone();remembered.HullMemoryAt=prior.Time;
            Check(ui.FilterChannelRows(new[]{generic,heavy,remembered}.ToList()).Single()==generic,"generic light tackle, not heavy or remembered hulls");
            click("近距离");var distances=new[]{-1,0,2,3}.Select(j=>new Signal{Jumps=j}).ToList();
            Check(ui.FilterChannelRows(distances).Select(e=>e.Jumps).SequenceEqual(new[]{0,2}),"unknown distances never count as nearby");
            settings.UrgentJumps=3;Check(ui.FilterChannelRows(distances).Count==3,"nearby follows customized urgent range");
            click("全部");board.Main.Get<Button>("Filter").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(list.Items.Count==6 && list.Items.Contains(chat),"original all speech toggle still owns the base source");
            merge.IsChecked=true;
            var kill=new Signal{KillReport=true,Kind="战报",Text="Kill",Time=now,At=tackle.At};
            var expired=scout.Clone();expired.IsExpired=true;
            Check(ui.FilterChannelRows(new[]{chat,chat.Clone(),kill,kill.Clone(),scout,expired}.ToList()).Count==6,
                "merge preserves chat, kill links and active/expired boundaries");
            board.Main.Close();
        }
        static void VerifyChannelEvents(Universe atlas)
        {
            CheckChannelFilters(atlas);
            CheckChannelHistory(atlas);
            CheckWhiteCorrections(atlas);
            var book=new LogBook(atlas);
            var now=DateTime.UtcNow;
            string header="[ "+now.ToString("yyyy.MM.dd HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture)+" ] Vex Marlow > ";
            Func<string,Signal> parse=text=>book.Parse(header+text,"Observer",null,false);
            var staging=parse("霍尔吉森 12人 blops forming: CedarFox, AmberFin, HazelBee, LimeAnt, SnowJay, Vex Marlow");
            Check(staging.SpecialWatch && staging.Kind=="危险" && staging.Targets.SequenceEqual(new[]{"CedarFox","AmberFin","HazelBee","LimeAnt","SnowJay"}),"Horkkisen keeps every explicit pilot, not reporter, forming cue or count");
            var departure=parse("Horkkisen blops fleet undocking moving to 4-HWWF");
            ChannelIntel.ReconcileWithHistory(departure,new[]{staging}.ToList());
            Check(departure.SpecialWatch && departure.Targets.Length==0 && departure.SpecialTag.Contains("出发"),"Horkkisen movement prose does not invent or inherit IDs");
            Check(parse("Hork CedarFox nv").Targets.Single()=="CedarFox" && parse("霍尔吉森加人 AmberFin").Targets.Single()=="AmberFin","staging aliases and adjacent activity words are not pilot names");
            var amberHork=new Signal{Colored=true,Text="Horkkisen CedarFox WhiteFox",Pilot="Observer"};
            ChannelIntel.Analyze(atlas,amberHork,false,null,new string[0],"Horkkisen |||||||| WhiteFox",new[]{"CedarFox"},true);
            Check(amberHork.Targets.SequenceEqual(new[]{"CedarFox"}),"Horkkisen honors screen exclusions");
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
            Check(board.History.Count==3 && board.History.Any(e=>e.Cause=="击毁消息" && e.Level=="轻提示") && board.History.Any(e=>e.Cause=="虫洞活动"),"queued sounds do not duplicate events");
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
        static void HistoryChecks(Universe map)
        {
            var hork=map.Stars[ChannelIntel.HorkkisenId];
            var now=DateTime.UtcNow;
            var prior=new Signal{Kind="危险",At=map.Find("T-ZWA1"),Channel="a",Pilot="Scout",Targets=new[]{"Old Name"},Text="T-ZWA1 Old Name Helios",Hull="Helios",Time=now.AddSeconds(-20)};
            var cleared=new Signal{Channel="b",Pilot="Scout",Text="T-ZWA1 本地清空",Time=now.AddSeconds(-10)};
            ChannelIntel.Analyze(map,cleared,false,null,new string[0]);
            var other=new Signal{Kind="危险",At=prior.At,Channel="a",Pilot="Scout",Targets=new[]{"New Name"},Text="T-ZWA1 New Name nv",Time=now};
            var next=IntelFrame.Build(new[]{prior,cleared,other},now,75,true).ActiveReports[prior.At.Id];
            Check(cleared.Kind=="安全" && next.Targets.SequenceEqual(other.Targets) && next.Hull=="","cross-channel clear prevents same sender inheriting the previous local roster");
            var jump=new Signal{Kind="发言",Text="jump H-5GUI",Channel="a",Pilot="Scout",Time=now};
            cleared.Channel="a";
            ChannelIntel.Context(jump,new[]{prior,cleared}.ToList(),map);
            Check(jump.At==map.Find("H-5GUI") && jump.Targets.Length==0 && jump.Hull=="","a jump after local clear cannot resurrect a departed ID");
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
    }
}
