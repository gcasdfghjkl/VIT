using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace LocalWatch
{
    sealed class BattleSummary
    {
        internal string Title,Detail,Primary,Backup;
        internal static bool ShipLoss(Battle b)
        {
            return b.Id>0 && !b.Npc && b.ShipId!=670 && b.ShipId!=33328 && Ships.Name(b.ShipId)!=null;
        }
        internal static BattleSummary Create(Star system,IEnumerable<Battle> feed,DateTime now)
        {
            var start=now.AddMinutes(-2);
            var rows=feed.Where(b=>b.SystemId==system.Id && b.Time>=start && b.Time<=now && ShipLoss(b))
                .GroupBy(b=>b.Id).Select(g=>g.First()).ToList();
            if(rows.Count<5)return null;
            var stamp=rows.Min(b=>b.Time);
            var culture=CultureInfo.InvariantCulture;
            var epoch=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc);
            var minute=(stamp.Ticks-epoch.Ticks)/TimeSpan.TicksPerMinute;
            var json=String.Format(culture,"[{{\"id\":{0},\"startTime\":{1},\"duration\":{2}}}]",system.Id,(minute-5)*60000,15);
            return new BattleSummary{
                Title=system.Name+" · "+rows.Count+" 艘",
                Detail=stamp.ToString("HH:mm",culture)+" UTC · "+new Battle{Value=rows.Sum(b=>b.Value)}.Amount+" ISK",
                Primary="https://br.evetools.org/related/"+system.Id.ToString(culture)+"/"+stamp.ToString("yyyyMMddHHmm",culture),
                Backup="https://warbeacon.net/br/create?editLocations="+Uri.EscapeDataString(json)
            };
        }
    }
    partial class Tactical
    {
        readonly Dictionary<int,DateTime> nextBattleReport=new Dictionary<int,DateTime>();
        void CheckBattleReport(Battle hit,DateTime now)
        {
            DateTime next;Star system;
            if(hit.Time<now.AddMinutes(-2) || hit.Time>now || !BattleSummary.ShipLoss(hit) ||
                !Map.Stars.TryGetValue(hit.SystemId,out system) || (nextBattleReport.TryGetValue(hit.SystemId,out next) && next>now))return;
            var report=BattleSummary.Create(system,battles,now);
            if(report==null)return;
            nextBattleReport[hit.SystemId]=now.AddMinutes(3);
            NoteAreaWarning(system,now);
            if(config.ExcludedMuteAll && board.IsExcludedSystem(system.Name))return;
            board.ShowBattleEdge(report.Title,report.Detail,report.Primary,report.Backup);
            board.RecordSound(1,-1,false,"BR 战报",new SoundSite(system.Name,-1),report.Title+" · "+report.Detail+"\n"+report.Primary+"\n"+report.Backup,"zKB");
        }
    }
}
