using System;
using System.Collections.Generic;

namespace LocalWatch
{
    partial class Tests
    {
        static void CovertSoundChecks(Universe atlas)
        {
            var settings=new Settings{Repeat=0};
            var now=DateTime.UtcNow;
            var scout=new Signal{At=atlas.Find("Tama"),Kind="危险",Time=now,Targets=new[]{"Scout"},Text="Scout"};
            var tackle=new Signal{At=atlas.Find("Jita"),Kind="危险",Time=now,Targets=new[]{"Dictor"},Text="Dictor"};
            Func<Signal,int,SoundSite> make=(report,rank)=>{
                var site=new SoundSite(report.At.Name,report==tackle?2:1);
                if(rank==0)site.AddReport(report);
                else site.AddWatch(new PilotWatch{Name=report.Targets[0],Latest=report,Evidence=report,Rank=rank,
                    GroupKey=rank==5?"Dictor|Scout":"",PartnerName=report==tackle?"Scout":"Dictor",
                    Whaler=rank==3,Firepower=rank==3,Tags=new Threat.ActivityTags{White=3,Black=12}});
                return site;
            };
            var audio=new SoundPolicy();
            Func<long,SoundSite[],Notice> poll=(ms,sites)=>{
                var notice=audio.Next(settings,sites,ms);
                if(notice!=null)audio.Played(notice,ms);
                return notice;
            };
            var possible=make(scout,1);var suspected=make(scout,2);var probable=make(scout,3);
            Check(poll(0,new[]{possible}).Cause=="可能隐投" && poll(4999,new[]{suspected})==null &&
                poll(5000,new[]{suspected}).Cue==Cue.Suspected,"possible to suspected respects shared cue cooldown");
            Check(poll(7000,new[]{probable}).Cue==Cue.Confirmed && poll(12000,new[]{probable})==null,
                "verification replaces initial alert; whaler and firepower have no separate cue");
            var both=new[]{make(tackle,5),make(scout,5)};
            Check(poll(13000,both).Cause=="确认投子小组" && poll(19000,both)==null,"one group cue across two systems");
            Check(poll(25000,new[]{probable})==null,"losing a partner silently restores individual risk");
            var ordinary=scout.Clone();ordinary.Time=now.AddSeconds(2);ordinary.Hull="普通舰型";
            var reverted=make(ordinary,0);reverted.AddRecords(null,new HashSet<string>{"Scout"});
            var second=poll(31000,new[]{reverted});
            Check(second.Cue==Cue.Initial && second.Tone==settings.RangeTone(1) && second.Cause==SoundSite.FallbackLabel &&
                poll(38000,new[]{reverted})==null,"ordinary distance motif bypasses play quota once, never clear");
            audio=new SoundPolicy();
            Check(poll(0,new[]{reverted}).Cause=="首次","already reverted on first sighting uses ordinary rules");
            Check(poll(2000,new[]{probable}).Cue==Cue.Confirmed,"ordinary to covert on verification");
            var records=new Dictionary<string,CovertRecord>{{"Scout",new CovertRecord{Rank=3,Source="来源测试",State="已击毁",DeathTicks=now.Ticks}}};
            var dead=make(scout,0);dead.AddRecords(records,new HashSet<string>{"Scout"});
            Check(dead.Fallbacks.Count==0 && poll(8000,new[]{dead})==null,"death is never a stand-down cue");
            Check(poll(14000,new[]{probable}).Cue==Cue.Confirmed,"reappearance after death rearms");
            var board=new Dashboard(settings,false);
            records["Scout"].DeathTicks=0;probable.AddRecords(records);
            board.RecordSiteEvents(new List<SoundSite>{possible});board.RecordSiteEvents(new List<SoundSite>{probable});
            var entry=board.History[0];
            Check(board.History.Count==2 && entry.Cause=="概率隐投" && entry.Body.Contains("来源测试") &&
                entry.Body.Contains("诱导记录：白：3 黑：12") && entry.Body.Contains("捕鲸者") && entry.Body.Contains("活跃隐投火力") &&
                !entry.Detail.Contains("来源测试") && !entry.Caption.Contains("来源测试"),"marker provenance only in event body");
            board.RecordSiteEvents(new List<SoundSite>(both));board.RecordSiteEvents(new List<SoundSite>(both));
            Check(board.History.Count==3 && board.History[0].Cause=="确认投子小组","single linked history notification");
            board.Main.Close();
            var queue=new EdgeQueue();
            queue.Add(new EdgeItem(0,Cue.Suspected,2,"Tama","Scout",pilots:scout.Targets),0);
            queue.Add(new EdgeItem(100,Cue.Initial,2,"Tama","Scout",label:SoundSite.FallbackLabel,pilots:scout.Targets),100);
            Check(queue.Items.Count==1 && queue.Items[0].Label==SoundSite.FallbackLabel && queue.Items[0].Color==Themes.Current.Warning,
                "second floating notice replaces the first with ordinary distance color");
        }
    }
}
