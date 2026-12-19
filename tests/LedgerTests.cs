using System;
using System.Linq;
using System.Web.Script.Serialization;
namespace LocalWatch
{
    partial class Tests
    {
        static void LedgerChecks(Universe atlas)
        {
            var now=DateTime.UtcNow;
            var config=new Settings();var board=new Dashboard(config,false,atlas);
            var t=board.Tactical;
            const string name="Vex Marlow";
            var e=new Signal{Time=now,At=atlas.Stars.Values.First(),Targets=new[]{name},Kind="危险",Text="PRIVATE REPORT",Hull=Ships.Name(33697)};
            var rows=new[]{e}.ToList();
            Check(t.ObservePilots(rows,now) && config.Covert[name].Rank==3,"prospect retained immediately");
            var frame=IntelFrame.Build(rows,now,75,true,150,600,null,null,null,config.Covert);
            t.UpdateLedger(frame,rows,now);
            var r=config.Covert[name];
            Check(!t.ObservePilots(rows,now.AddSeconds(20)) && r.UntilTicks==now.AddSeconds(300).Ticks,"replay cannot renew");
            r.Merge(new Threat.ActivityTags{BlackKnown=true,Black=7,Known=true,Rank=3});
            var js=new JavaScriptSerializer();var json=js.Serialize(config);
            Check(!json.Contains("PRIVATE REPORT"),"ledger excludes chat");
            var restored=js.Deserialize<Settings>(json);CovertRecord.Normalize(restored,now.AddMinutes(6));
            var old=restored.Covert[name.ToUpperInvariant()];
            Check(old.State=="已失联" && old.Tags.Black==7 && old.SeenTicks==now.Ticks && old.SystemId==e.At.Id,"restart retains evidence not alert");
            Check(t.RetractPilots(rows) && !config.Covert.ContainsKey(name),"white correction removes unsupported observation and invalidates query");
            config.Covert[name]=new CovertRecord{Manual=true,Rank=2,Source="手动疑似"};
            t.ObservePilots(rows,now);
            var later=e.Clone();later.Time=now.AddSeconds(2);later.At=atlas.Stars.Values.Skip(1).First();later.Hull="";
            t.ObservePilots(new[]{later},later.Time);
            t.RetractPilots(rows);t.ObservePilots(new[]{later},later.Time);
            var kept=config.Covert[name];
            Check(kept.Manual && kept.Rank==2 && kept.Trail.SequenceEqual(new[]{later.At.Id}) && kept.Hull=="","replay preserves manual identity and independent location only");
            board.Main.Close();
        }
    }
}
