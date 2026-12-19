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
            var legacy=Settings.Parse(js.Serialize(new{Version=3,MarkedDroppers=new[]{"Old","Explicit"},PilotTags=new{Scout="Solo"},
                Covert=new{Explicit=new CovertRecord{Manual=true,Rank=3,Source="手动确认"},Auto=new CovertRecord{Rank=3,Source="现场掘金者"}},Favorites=new{Auto="123",Old="456"}}));
            Check(legacy.UnverifiedMarks.Single()=="Old" && legacy.MarkedDroppers.Single()=="Explicit" && legacy.PilotTags["Scout"]=="Solo" && !legacy.Covert.ContainsKey("Auto"),"separate legacy, manual and automatic identities");
            Check(legacy.Favorites["Auto"]=="123" && legacy.Favorites["Old"]=="456","same-name favorites survive one-time reset");
            var migrated=new Dashboard(legacy,false,atlas);var mt=migrated.Tactical;
            mt.ObservePilots(rows,now);
            Check(!legacy.Covert.ContainsKey(name),"pre-upgrade log cannot reapply old auto tag");
            var signal=e.Clone();signal.Time=DateTime.UtcNow;signal.Hull="";signal.Text=name+" 踢桶";
            mt.ObservePilots(new[]{signal},signal.Time);
            Check(mt.ManagedMarks().Any(x=>x.Name==name && x.Automatic && x.Tag==PilotTag.Bucket),"bucket marked automatically");
            var roundtrip=Settings.Parse(js.Serialize(legacy));
            Check(roundtrip.AutoBuckets.ContainsKey(name) && roundtrip.UnverifiedMarks.Count==1,"no second migration");
            var dialog=mt.CreateTagManager();Render(dialog,"marks");dialog.Close();
            mt.RetractPilots(new[]{signal});Check(mt.Chart.GetTag(name)==PilotTag.None,"white correction withdraws bucket tag");
            mt.ObservePilots(new[]{signal},signal.Time);
            mt.EditMark(mt.ManagedMarks().Single(x=>x.Name==name),PilotTag.Bucket);
            mt.ClearAutomaticMarks();
            Check(mt.Chart.GetTag(name)==PilotTag.Bucket && legacy.Favorites.Count==2 && legacy.Covert["Explicit"].Rank==3,"converted tag and explicit favorites survive bulk cleanup");
            migrated.Main.Close();
            board.Main.Close();
        }
    }
}
