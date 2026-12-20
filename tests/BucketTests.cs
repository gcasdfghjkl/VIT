using System;
using System.Linq;
using System.Collections.Generic;

namespace LocalWatch
{
    partial class Tests
    {
        static void BucketChecks(Universe atlas)
        {
            var now=DateTime.UtcNow;
            var at=atlas.Find("4-HWWF");var other=atlas.Find("NFM-0V");
            var board=new Dashboard(new Settings(),false,atlas);
            var t=board.Tactical;
            const string pilot="Vex Marlow",second="Kit Amber";
            t.Chart.PilotTags[pilot]=t.Chart.PilotTags[second]=PilotTag.Bucket|PilotTag.Whaler;
            Func<int,string,Signal> report=(offset,text)=>new Signal{At=at,Time=now.AddSeconds(offset),Text=text,Kind="危险",Pilot="Scout"};
            Func<DateTime,BucketBubble> bubble=time=>{
                var frame=new IntelFrame();t.AddBucketAlerts(frame,time);
                Check(frame.Risk.Count==0 && frame.ActiveReports.Count==0 && frame.Tracks.Count==0,"MTU reminder never creates sightings");
                return frame.Bubbles.OfType<BucketBubble>().SingleOrDefault();
            };
            var clue=report(-80,pilot+" nv");clue.Targets=new[]{pilot};
            var wrong=report(-5,second);wrong.At=other;wrong.Targets=new[]{second};
            var future=report(1,second);future.Targets=new[]{second};
            var borrowed=report(-3,"+1");borrowed.Targets=new[]{second};
            var link=report(-60,"Loss: Scout (Mobile Tractor Unit)");link.Kind="战报";link.KillReport=true;link.ReportKillId=13001;
            var rows=new List<Signal>{clue,wrong,future,borrowed,link,link.Clone()};
            t.ShowLog(rows,"",rows);
            t.Add(new Battle{Id=13001,ShipId=33475,SystemId=at.Id,Time=now.AddSeconds(-280)});
            t.Add(new Battle{Id=13002,ShipId=33700,SystemId=other.Id,Time=now});
            t.Add(new Battle{Id=13003,ShipId=33701,SystemId=at.Id,Time=now});
            Check(bubble(now)==null,"same KM across channels and zKB counts once; ignore blueprint and other system");
            t.Add(new Battle{Id=13004,ShipId=33702,SystemId=at.Id,Time=now});
            var active=bubble(now);
            Check(active!=null && active.PreviousPilot==pilot && active.Targets.Length==0 && active.Summary.Contains("非击毁归因"),"previous explicit tagged pilot only, not an attacker");
            Check(bubble(now.AddSeconds(299))==active,"MTU keeps same dismissible bubble after first event leaves window");
            clue.Colored=true;clue.AmberPilots=new string[0];
            Check(bubble(now).PreviousPilot==null,"white correction revokes historical name");
            clue.Colored=false;t.Chart.PilotTags.Remove(pilot);
            Check(bubble(now).PreviousPilot==null,"tag removal revokes historical name");
            Check(bubble(now.AddSeconds(300))==null,"MTU expires at last loss plus five minutes");
            var next=report(290,"MTU 又被击毁");rows.Add(next);
            var renewed=bubble(now.AddSeconds(291));
            Check(renewed!=null && renewed.PreviousPilot==second && renewed.BubbleKey!=active.BubbleKey,"new loss rolls window and reopens under a new identity");
            Check(bubble(now.AddSeconds(590))==null,"rolling alert eventually expires");
            var mail=report(600,"Loss: MTU Jones (Vexor)");mail.KillReport=true;
            Check(!Tactical.BucketLossReport(mail),"pilot named MTU is not a tractor unit");
            mail.Text="Loss: Scout ('Packrat' Mobile Tractor Unit)";rows.Add(mail);
            rows.Add(report(900,"移动式牵引装置被击毁"));
            Check(bubble(now.AddSeconds(900))!=null,"chat alone qualifies at inclusive five-minute gap");
            rows.Add(report(1201,"MTU损失"));
            Check(bubble(now.AddSeconds(1201))==null,"gap over five minutes breaks the series");
            foreach(string text in new[]{"MTU","踢桶人","正在打 MTU","MTU 没有损失","MTU 被击毁？","MTU Jones nv","XMTU lost"})
                Check(!Tactical.BucketLossReport(report(0,text)),"not a confirmed MTU loss: "+text);
            foreach(string text in new[]{"MTU损失","损失了一个移动式牵引装置","my MTU was destroyed","lost my MTU"})
                Check(Tactical.BucketLossReport(report(0,text)),"explicit loss: "+text);
            Func<int,string,Signal> parse=(offset,text)=>{
                var e=new Signal{Time=now.AddSeconds(offset),Text="4-HWWF* "+text,Pilot="Scout"};
                ChannelIntel.Analyze(atlas,e,false,null,new string[0],knownPilots:new HashSet<string>(StringComparer.OrdinalIgnoreCase){second});return e;
            };
            var original=parse(-240,second+" nv");
            var chat=new List<Signal>{original,parse(-235,"MTU 损失"),parse(-10,"移动式牵引装置被击毁")};
            for(int i=1;i<=5;i++)chat.Add(parse(i*240,"MTU 损失"));
            t.ShowLog(chat,"");
            Check(t.Chart.Intel.Bubbles.OfType<BucketBubble>().Single().PreviousPilot==second,"parsed Chinese MTU loss reaches ShowLog and the overlay");
            for(int i=1;i<=5;i++){
                Check(bubble(now.AddSeconds(i*240)).PreviousPilot==second,"keep original clue through successive MTU windows");
            }
            t.RetractBucketPilots(new[]{original});
            Check(bubble(now.AddSeconds(1200)).PreviousPilot==null,"late white correction clears even an aged-out clue");
            board.Main.Close();
        }
    }
}
