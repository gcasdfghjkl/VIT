using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace LocalWatch
{
    sealed class BattleSummary
    {
        internal const int LocalThreshold=6,OutsideThreshold=15,MaxAgeMinutes=10;
        internal string Title,Detail,Primary,Backup,Snapshot;
        internal static bool ShipLoss(Battle b)
        {
            return b.Id>0 && !b.Npc && b.ShipId!=670 && b.ShipId!=33328 && Ships.Name(b.ShipId)!=null;
        }
        internal static BattleSummary Create(Star system,IEnumerable<Battle> feed,DateTime now,int threshold)
        {
            // R2Z2 can publish KMs late and out of order. Bound replay age separately
            // from combat duration: a ten-minute backlog is not a ten-minute fight.
            var cutoff=now.AddMinutes(-MaxAgeMinutes);
            var sorted=feed.Where(b=>b.SystemId==system.Id && b.Time>=cutoff && b.Time<=now && ShipLoss(b))
                .GroupBy(b=>b.Id).Select(g=>g.First()).OrderBy(b=>b.Time).ToList();
            int first=0,count=0;
            for(int i=0,left=0;i<sorted.Count;i++){
                while((sorted[i].Time-sorted[left].Time).TotalSeconds>120)left++;
                if(i-left+1>=count){first=left;count=i-left+1;}
            }
            if(count<threshold)return null;
            var rows=sorted.GetRange(first,count);
            var stamp=rows[0].Time;
            var culture=CultureInfo.InvariantCulture;
            var epoch=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc);
            var minute=(stamp.Ticks-epoch.Ticks)/TimeSpan.TicksPerMinute;
            var json=String.Format(culture,"[{{\"id\":{0},\"startTime\":{1},\"duration\":{2}}}]",system.Id,(minute-5)*60000,15);
            return new BattleSummary{
                Title=system.Name+" · "+rows.Count+" 艘",
                Detail=stamp.ToString("HH:mm",culture)+" UTC · "+new Battle{Value=rows.Sum(b=>b.Value)}.Amount+" ISK",
                Snapshot="同星系 2 分钟内 · 触发阈值 "+threshold+" 条 KM\n"+String.Join("\n",rows.Select(b=>
                    b.Time.ToString("HH:mm:ss",culture)+" UTC  "+(b.Ship??Ships.Name(b.ShipId))+"  ·  "+b.Amount+" ISK  ·  KM #"+b.Id)),
                Primary="https://br.evetools.org/related/"+system.Id.ToString(culture)+"/"+stamp.ToString("yyyyMMddHHmm",culture),
                Backup="https://warbeacon.net/br/create?editLocations="+Uri.EscapeDataString(json)
            };
        }
    }
    partial class Tactical
    {
        readonly Dictionary<int,DateTime> nextBattleReport=new Dictionary<int,DateTime>();
        readonly Dictionary<int,List<Battle>> pendingBattles=new Dictionary<int,List<Battle>>();
        DateTime nextBattleCleanup,progressUntil;
        internal int BattleThreshold(int id)
        {
            // Use the same nine regions and low-sec approaches as the three feed tabs.
            return kbSystems.ContainsKey(id)?BattleSummary.LocalThreshold:BattleSummary.OutsideThreshold;
        }
        internal void ExpireBattleProgress(DateTime now)
        {
            if(progressUntil==DateTime.MinValue || now<progressUntil)return;
            Get<System.Windows.Controls.TextBlock>("BattleProgress").Visibility=System.Windows.Visibility.Collapsed;
            progressUntil=DateTime.MinValue;
        }
        void CheckBattleReport(Battle hit,DateTime now)
        {
            DateTime next;Star system;
            var cutoff=now.AddMinutes(-BattleSummary.MaxAgeMinutes);
            if(hit.Time<cutoff || hit.Time>now || !BattleSummary.ShipLoss(hit) ||
                !Map.Stars.TryGetValue(hit.SystemId,out system) || (nextBattleReport.TryGetValue(hit.SystemId,out next) && next>now))return;
            // Independent of the 1200-row display cache, selected tab and exclusion settings.
            if(now>=nextBattleCleanup){
                foreach(var pair in pendingBattles.ToArray()){
                    pair.Value.RemoveAll(b=>b.Time<cutoff);
                    if(pair.Value.Count==0)pendingBattles.Remove(pair.Key);
                }
                nextBattleCleanup=now.AddMinutes(1);
            }
            List<Battle> pending;
            if(!pendingBattles.TryGetValue(hit.SystemId,out pending))pendingBattles[hit.SystemId]=pending=new List<Battle>();
            pending.Add(hit);
            int threshold=BattleThreshold(hit.SystemId);
            if(pending.Count<threshold)return;
            var report=BattleSummary.Create(system,pending,now,threshold);
            if(report==null)return;
            pendingBattles.Remove(hit.SystemId);
            nextBattleReport[hit.SystemId]=now.AddMinutes(3);
            NoteAreaWarning(system,now);
            var progress=Get<System.Windows.Controls.TextBlock>("BattleProgress");
            progress.Text="创建战报中 · "+report.Title;
            progress.Visibility=System.Windows.Visibility.Visible;
            progressUntil=now.AddSeconds(4);
            board.Log(progress.Text,false);
            board.ShowBattleEdge(report.Title,report.Detail,report.Primary,report.Backup);
            board.RecordSound(1,-1,false,"BR 战报",new SoundSite(system.Name,-1),report.Title+" · "+report.Detail+"\n"+report.Snapshot,"zKB",primary:report.Primary,backup:report.Backup);
        }
    }
}
