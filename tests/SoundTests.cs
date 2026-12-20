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
            HistoryDetailChecks();
        }
        static void HistoryDetailChecks()
        {
            const string primary="https://br.evetools.org/related/30002813/202612150830";
            const string backup="https://warbeacon.net/br/create?editLocations=%5B%5D";
            const string km="https://zkillboard.com/kill/123/";
            foreach(string bad in new[]{"http://br.evetools.org/","https://br.evetools.org.example.org/","https://example.org/warbeacon.net",
                "https://user@warbeacon.net/","https://zkillboard.com:444/","file:///C:/report.htm","javascript:alert(1)"})
                Check(new SoundEntry(bad,bad).Primary==null && new SoundEntry(bad,bad).Backup==null,"reject history URL: "+bad);
            Check(new SoundEntry(km).Primary==km,"explicit zKB links permitted");
            var board=new Dashboard(new Settings{LocalTime=true},false);
            var win=board.PrepareHistory();var rows=win.Get<ListBox>("HistoryRows");
            var detail=win.Get<Grid>("HistoryDetail");var body=win.Get<TextBlock>("HistoryBody");
            var locate=win.Get<Button>("HistoryLocate");var main=win.Get<Button>("HistoryPrimary");var alt=win.Get<Button>("HistoryBackup");
            Action<string> click=id=>win.Get<Button>(id).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var report=new Signal{Time=DateTime.UtcNow,Channel="Vale Intel",Pilot="Scout",Text="Tama +2 Sabre gate camp "+km,
                Targets=new[]{"First Pilot","Second Pilot"},Hull="剑齿虎级",Quantity="+2",WatchReason="联判测试"};
            var site=new SoundSite("Tama",3);site.AddReport(report);site.Evidence.Add("CYNO · First Pilot");
            board.RecordSound(2,3,false,PilotWatch.HistoryLabel,site);
            var entry=board.History[0];var chart=board.Tactical.Chart;var selected=chart.Selected;var home=chart.Home;
            report.Text="edited";report.Targets[0]="edited";report.Hull="edited";site.Evidence.Clear();site.Facts.Clear();
            Check(board.ShowHistoryDetail(entry) && detail.Visibility==Visibility.Visible && rows.Visibility==Visibility.Collapsed && chart.Selected==selected,"opening details does not navigate");
            Check(new[]{entry.Clock,"频道","Tama","距我3跳",PilotWatch.HistoryLabel,"Vale Intel","Scout","Sabre gate camp",km,"First Pilot","Second Pilot","剑齿虎级","联判测试","CYNO · First Pilot"}.All(body.Text.Contains) && !body.Text.Contains("edited"),"history freezes original report and evidence");
            Check(locate.Visibility==Visibility.Visible && main.Visibility==Visibility.Collapsed && alt.Visibility==Visibility.Collapsed,"URLs in chat do not create actions");
            Render(win,"history-detail");
            Check(((ScrollViewer)body.Parent).ScrollableHeight>0 && body.TextWrapping==TextWrapping.Wrap,"long history details wrap and scroll");
            string before=body.Text;click("HistoryTime");
            Check(body.Text!=before && body.Text==entry.Body && !DisplayTime.Local,"detail follows event clock");
            board.ToggleTime();Check(body.Text==before,"detail follows main clock");
            board.RecordSound(1,-1,false,"BR 战报",new SoundSite("Tama",-1),"Tama · 6 艘","zKB",primary:primary,backup:backup);
            Check(body.Text==before && main.Visibility==Visibility.Collapsed,"incoming report does not replace open snapshot");
            click("HistoryLocate");Check(chart.Selected==board.Tactical.Map.Find("Tama") && chart.Home==home,"separate locate action preserves home");
            click("HistoryBack");Check(rows.Visibility==Visibility.Visible && rows.SelectedItem==entry && detail.Visibility==Visibility.Collapsed,"back restores original row after insert");
            board.ShowHistoryDetail(board.History[0]);win.Width=win.MinWidth;Render(win,"history-detail-br");
            Check(main.Visibility==Visibility.Visible && alt.Visibility==Visibility.Visible && (string)main.ToolTip==primary && (string)alt.ToolTip==backup && locate.ActualWidth>0,"explicit report links and map action coexist at minimum width");
            click("HideHistory");Check(rows.Visibility==Visibility.Visible && body.Text=="" && board.History.Count==2,"hide resets details without deleting history");
            board.RecordSound(1,-1,false,"虫洞活动",new SoundSite("Tama",-1),"频道消息 "+primary,hasSystem:false);
            Check(board.ShowHistoryDetail(board.History[0]) && body.Text.Contains("频道消息") && locate.Visibility==Visibility.Collapsed && main.Visibility==Visibility.Collapsed && alt.Visibility==Visibility.Collapsed,"systemless entry is readable without stale actions");
            click("ClearHistory");
            Check(board.History.Count==0 && body.Text=="" && rows.Visibility==Visibility.Visible && win.Get<TextBlock>("HistoryEmpty").Visibility==Visibility.Visible,"clear resets detail and list");
            board.Main.Close();
        }
        static void KillLinkChecks(Universe atlas)
        {
            var board=new Dashboard(new Settings(),false,atlas);
            var t=board.Tactical;var chart=t.Chart;var now=DateTime.UtcNow;
            var hork=atlas.Find("Horkkisen");var home=chart.Home;
            var msg=new Signal{Time=now.AddSeconds(-25),Pilot="Scout",Channel="Fleet",Text="Kill: Test Victim (Sabre)"};
            ChannelIntel.Analyze(atlas,msg,false,null,new string[0]);
            board.RecordSound(1,-1,false,"击毁消息",new SoundSite("Fleet",-1){Report=msg},msg.Text,hasSystem:false);
            var entry=board.History.Single();var win=board.PrepareHistory();
            var link=win.Get<Button>("HistoryPrimary");board.ShowHistoryDetail(entry);
            Check(entry.Kill.Victim=="Test Victim" && entry.Kill.Hull==Ships.Name(22456) && link.Visibility==Visibility.Collapsed,"pending victim exact hull parsed without a fabricated link");
            entry.Kill.VictimId=99;
            Func<int,long,int,int,Battle> km=(id,victim,ship,ago)=>new Battle{Id=id,VictimId=victim,ShipId=ship,Time=now.AddSeconds(-ago),SystemId=hork.Id};
            board.MatchPendingKills(km(1,98,22456,30));board.MatchPendingKills(km(2,99,638,30));board.MatchPendingKills(km(3,99,22456,500));
            Check(entry.Primary==null && !entry.HasSystem,"reject wrong victim, hull and time");
            var hit=km(4,99,22456,30);t.Add(hit);board.MatchPendingKills(hit);
            Check(entry.Primary==hit.Link && entry.HasSystem && entry.Place==hork.Name && link.Visibility==Visibility.Visible && (string)link.ToolTip==hit.Link,"late KM updates open detail and fills missing system");
            board.MatchPendingKills(km(5,99,22456,48));
            Check(entry.Primary==null && !entry.HasSystem && link.Visibility==Visibility.Collapsed && entry.Body.Contains("无法唯一"),"withdraw ambiguous match including stale button");
            msg.Text="<url=killReport:111:hash>Kill: Test Victim (Sabre)</url>";
            Check(KillMatch.ExplicitLink(msg)=="https://zkillboard.com/kill/111/","native KM ID opens canonical zKB path");
            msg.Text+=" https://zkillboard.com/kill/112/";
            Check(KillMatch.ExplicitLink(msg)==null && new KillMatch(msg).Ambiguous,"multiple different IDs never guessed");
            var special=board.History.First(e=>e.Primary==hit.Link);
            Render(board.Main,"hork-live");
            Check(chart.HorkFlashing && chart.HorkBackdropActive && chart.CloseButtons.Any(b=>b.Item2.StartsWith("hork/")),"live Horkkisen strike and animated flash/backdrop on ring map");
            var savedTheme=Themes.Current;
            foreach(var palette in Themes.All){
                board.ApplyTheme(palette.Id,false);chart.InvalidateVisual();Render(board.Main,"hork-"+palette.Id);
                Check(chart.HorkBackdropActive,"Horkkisen backdrop renders in theme "+palette.Id);
            }
            board.ApplyTheme(savedTheme.Id,false);
            foreach(var mode in new[]{0,1,2,3}){
                if(mode==0)chart.All();else t.OpenCluster(mode);
                Check(!chart.HorkBackdropActive,"Horkkisen backdrop stays out of non-4H mode "+mode);
                t.Select(hork,true,false,true);
                Check(chart.Projecting && !chart.InClusterView && chart.Selected==hork && chart.InProjection(hork),"all Horkkisen selections choose 4-H umbrella from mode "+mode);
            }
            chart.FitProjection(atlas.Find("Jita"));t.Select(hork,true,false,true);
            Check(chart.Rally.Id==30000240 && chart.InProjection(hork) && chart.HorkBackdropActive,"Horkkisen selection also replaces a custom umbrella center");
            t.Select(atlas.Find("Jita"),true,false,true);chart.ShowBubbles=false;
            int n=board.History.Count;var frame=chart.Intel;
            win.Get<Button>("HistoryBack").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Render(win,"events-links");
            var rows=win.Get<ListBox>("HistoryRows");
            var row=(ListBoxItem)rows.ItemContainerGenerator.ContainerFromItem(special);
            var button=FindEventLink(row);
            Check(button!=null && button.Visibility==Visibility.Visible,"known system link rendered");
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Render(board.Main,"hork-replay");
            Check(chart.Projecting && !chart.InClusterView && chart.Selected==hork && chart.Home==home && frame==chart.Intel && n==board.History.Count && rows.Visibility==Visibility.Visible,"link selects Horkkisen in 4-H without new activity or detail navigation");
            var replay=chart.CloseButtons.Single(b=>b.Item2.StartsWith("replay/"));
            Check(!chart.DistanceBounds.IsEmpty && !new Rect(replay.Item1.Right-343,replay.Item1.Top-1,344,53).IntersectsWith(chart.DistanceBounds),"replay avoids measured distance strip");
            chart.DismissBubble(replay.Item2);special.Time=now.AddHours(-2);board.SelectHistory(special);Render(board.Main,"hork-reopen");
            Check(chart.CloseButtons.Any(b=>b.Item2.StartsWith("replay/") && b.Item2!=replay.Item2),"dismissed and expired event reopens");
            chart.ExpireKills(now.AddHours(1));Render(board.Main,"hork-expire");
            Check(!chart.HorkFlashing && !chart.HorkBackdropActive && !chart.CloseButtons.Any(),"flash, backdrop and explicit replay expire even with normal bubbles disabled");
            var plain=new Signal{Channel="Fleet",Pilot="Scout",Time=now,Kind="危险",At=hork,Text="Horkkisen hello",Targets=new[]{"hello"}};
            t.ShowLog(new System.Collections.Generic.List<Signal>{msg,plain},"test");
            Render(board.Main,"channel-km");
            var channel=board.Main.Get<ListBox>("ChannelLog");
            Func<int,Button> action=i=>FindEventLink(channel.ItemContainerGenerator.ContainerFromIndex(i));
            Check(action(0)!=null && action(0).Visibility==Visibility.Visible && action(1)!=null && action(1).Visibility==Visibility.Collapsed,"channel link reserved only for kill messages");
            var provisional=board.History.First(e=>e.ReportKey==plain.BubbleKey);
            board.SelectHistory(provisional);board.ShowHistoryDetail(provisional);
            board.RetractHistory(new[]{plain});Render(board.Main,"corrected-event");
            Check(!board.History.Contains(provisional) && board.History.Contains(special) && rows.Visibility==Visibility.Visible && !chart.CloseButtons.Any(b=>b.Item2.StartsWith("replay/")),"white retraction clears stale pilot details and replay only for corrected report");
            board.Main.Close();
        }
        static Button FindEventLink(DependencyObject node)
        {
            if(node==null || node is Button)return node as Button;
            for(int i=0;i<System.Windows.Media.VisualTreeHelper.GetChildrenCount(node);i++){
                var found=FindEventLink(System.Windows.Media.VisualTreeHelper.GetChild(node,i));
                if(found!=null)return found;
            }
            return null;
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
                    Check(Chime.Duration(2,cue)==(clip.Length-44)*500/22050 && Chime.Duration(2,cue)<(cue==Cue.Horkkisen?2500:1000),"WAV duration agrees with cooldown: "+cue);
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
                var horkPcm=pcm(Cue.Horkkisen);int part=22050*800/1000*2,gap=22050*200/1000*2;
                Check(Chime.Duration(3,Cue.Horkkisen)==1800 && horkPcm.Length==part*2+gap &&
                    horkPcm.Take(part).SequenceEqual(horkPcm.Skip(part+gap)) && horkPcm.Skip(part).Take(gap).All(b=>b==0),
                    "Horkkisen original motif plays twice with a 200ms silent pause");
                Check(Chime.Duration(1,Cue.Initial)==280 && Chime.Wave(1,30).Skip(44).SequenceEqual(ordinary) &&
                    new[]{Cue.OwnLoss,Cue.BattleReport,Cue.NotablePilot,Cue.FavoritePilot}.All(c=>pcm(c).SequenceEqual(ordinary)),
                    "far and ordinary events share the same echoed middle opening tone");
                Check(ordinary.Take(22050*80/1000*2).SequenceEqual(pcm(Cue.Initial).Take(22050*80/1000*2)) &&
                    ordinary.Skip(22050*120/1000*2).Any(b=>b!=0),"ordinary tone preserves the middle opening and has an audible quiet echo tail");
                Check(Chime.Duration(1,Cue.Clear)==500 && Chime.Duration(1,Cue.Wormhole)==480,"three clear notes and tighter wormhole sweeps");
                File.WriteAllBytes("check/local-entry.wav",Chime.Wave(3,Settings.DefaultVolume,Cue.Local));
                var near=Chime.Wave(3,30).Skip(44).ToArray();
                Check(near.Take(7056).SequenceEqual(near.Skip(9702)) && pcm(Cue.BigLoss).SequenceEqual(pcm(Cue.BigLoss)) && !pcm(Cue.Wormhole).SequenceEqual(pcm(Cue.Initial)),"repeated near pair and distinct deterministic effects");
            }
        }
        static void AlarmChecks()
        {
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
        }
    }
}
