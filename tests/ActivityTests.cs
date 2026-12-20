using System;
using System.Linq;
using System.Collections.Generic;

namespace LocalWatch
{
    partial class Tests
    {
        static void ActivityChecks(Universe atlas)
        {
            var settings=new Settings{ChannelSound=false,ExcludedMuteAll=true,SoundJumps=0,EdgeAlerts=false};
            var board=new Dashboard(settings,false,atlas);
            var t=board.Tactical;
            var now=DateTime.UtcNow;
            var hub=atlas.Find("4-HWWF");
            Func<int,string,Signal> row=(age,text)=>new Signal{At=hub,Time=now.AddSeconds(-age),Channel="Fleet",Pilot="Scout",Text=text,Kind="危险"};
            var clear=row(25,"4-HWWF clr");clear.Kind="安全";
            var ess=row(20,"ESS");ess.EssTheft=true;
            var wh=row(18,"WH");wh.Wormhole=true;wh.Kind="虫洞";
            var latest=row(2,"4-HWWF +2");
            var rows=new List<Signal>{latest,wh,ess,clear,row(40,"4-HWWF +2"),latest.Clone()};
            t.ShowLog(rows,"test");
            Check(board.History.Count==5 && board.History.Count(e=>e.Cause=="危险情报")==2 &&
                board.History.Any(e=>e.Cause=="安全报告") && board.History.Any(e=>e.Cause=="虫洞活动") &&
                board.History.Any(e=>e.Cause=="ESS 预警") && board.History.All(e=>e.Inbound<0),
                "muted excluded system without home retains every observation, not just latest risk");
            t.Chart.Home=atlas.Find("Jita");t.RebuildRoutes();
            settings.ExcludedMuteAll=false;
            var far=row(1,"远处情报");rows.Insert(0,far);t.ShowLog(rows,"test");
            Check(board.History.Count==6 && board.History[0].Inbound>0 && !board.ActiveSounds(true).Any(),
                "out-of-range report still records route and never adds audio sites");
            settings.SoundJumps=100;
            t.ShowLog(rows.Select(r=>r.Clone()).ToList(),"rescan");
            board.RecordSiteEvents(board.ActiveSounds(true));
            Check(board.History.Count==6 && board.History[0].Body.Contains(far.Text),"route changes and rescan never double-record the active site");
            board.History.Clear();t.UpdateOverlay(now);board.RecordSiteEvents(board.ActiveSounds(true));
            Check(board.History.Count==0,"clear does not re-arm an existing activity");

            var earlier=row(10,"Horkkisen forming");earlier.SpecialWatch=true;earlier.At=atlas.Find("Horkkisen");
            var later=earlier.Clone();later.Text="Horkkisen departing";
            t.ShowLog(new List<Signal>{earlier,later},"test");t.UpdateOverlay(now);
            Check(board.History.Count==2 && board.History.All(e=>e.Note.Contains("霍尔吉森活动报告")) &&
                board.History.Any(e=>e.Body.Contains(earlier.Text)) && board.History.Any(e=>e.Body.Contains(later.Text)),
                "same-timestamp Horkkisen reports each leave evidence despite one banner");
            var hork=new Battle{Id=72001,ShipId=585,SystemId=earlier.At.Id,Time=now};
            t.Add(hork);t.Add(hork);t.PaintFeed(true);
            Check(board.History.Count==3 && board.History[0].Primary==hork.Link && board.History[0].Source=="zKB",
                "Horkkisen KM has one linked special event, not a second feed event");
            var hit=new Battle{Id=72002,ShipId=585,SystemId=hub.Id,Time=now};
            t.Add(hit);t.Add(hit);t.PaintFeed(true);
            t.Add(new Battle{Id=72003,ShipId=585,SystemId=31000001,Time=now});
            Check(board.History.Count==4 && board.History[0].Cause=="zKB 战报" && board.History[0].Primary==hit.Link,
                "visible KM is recorded once, unrelated universe feed is not");
            t.ShowLog(new List<Signal>{row(30,"MTU 损失"),row(10,"MTU 又被击毁")},"test");t.UpdateOverlay(now);
            Check(board.History.Count(e=>e.Cause=="MTU 连续损失")==1 && board.History.Count(e=>e.Cause=="MTU 损失")==2,
                "individual tractor losses and their rolling reminder are traceable independently");
            board.Main.Close();
        }
    }
}
