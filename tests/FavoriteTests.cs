using System;
using System.Linq;
using System.Windows.Controls;

namespace LocalWatch
{
    partial class Tests
    {
        static void FavoriteChecks(Universe atlas)
        {
            var settings=new Settings{ChannelSound=false,EdgeAlerts=false};
            var board=new Dashboard(settings,false,atlas);
            var chart=board.Tactical.Chart;
            chart.SetPilotTag("Vex Marlow",PilotTag.Solo);
            chart.ToggleFavorite("Vex Marlow");
            Check(chart.IsFavorite("VEX MARLOW") && !chart.IsFavorite("Vex Marlow II") && chart.GetTag("Vex Marlow")==PilotTag.Solo,"favorite independent from threat tag");
            Check(board.Main.Get<Button>("EditFavorites").Content.ToString().Contains("(1)"),"favorite count");
            var editor=new WatchEditor(board.Main,settings);
            Render(editor,"favorites");editor.Close();
            var now=DateTime.UtcNow;
            var report=new Signal{Time=now,At=atlas.Find("Tama"),Kind="危险",Channel="wc.Vale",Pilot="Reporter",Text="test",Targets=new[]{"Vex Marlow II","Vex Marlow"}};
            var rows=new[]{report};
            board.NotifyChannelReports(rows,now);
            board.NotifyChannelReports(rows,now.AddSeconds(1));
            var hit=board.History.Single(e=>e.Cause=="特别关注");
            Check(hit.Detail.Contains("Vex Marlow") && !hit.Detail.Contains("Marlow II"),"only matched pilot recorded even with sound and edge disabled");
            Check(new EdgeItem(0,Cue.FavoritePilot,1,"Pilot","test").Label=="特别关注","dedicated edge label");
            report.Time=now.AddSeconds(179);board.NotifyChannelReports(rows,report.Time);
            Check(board.History.Count(e=>e.Cause=="特别关注")==1,"favorite per-name cooldown");
            report.Time=now.AddSeconds(181);board.NotifyChannelReports(rows,report.Time);
            Check(board.History.Count(e=>e.Cause=="特别关注")==2,"favorite cooldown expires");
            settings.ExcludedMuteAll=true;settings.ExcludedSystems.Add("Tama");
            report.Time=now.AddSeconds(400);board.NotifyChannelReports(rows,report.Time);
            Check(board.History.Count(e=>e.Cause=="特别关注")==2,"favorite honors excluded system");
            chart.ToggleFavorite("vex marlow");
            Check(!chart.IsFavorite("Vex Marlow") && chart.GetTag("Vex Marlow")==PilotTag.Solo,"unfollow preserves tags");
            board.Main.Close();
        }
    }
}
