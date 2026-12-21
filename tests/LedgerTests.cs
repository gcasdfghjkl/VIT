using System;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Controls;
namespace LocalWatch
{
    partial class Tests
    {
        static void ReviewTriggerChecks(Universe atlas,Tactical t,Settings config,DateTime now)
        {
            var book=new LogBook(atlas);
            Func<string,int,Signal> report=(text,seconds)=>{
                var entry=book.Parse("[ "+now.ToString("yyyy.MM.dd HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture)+" ] Observer > "+text,"Reader",null,false);
                entry.Time=now.AddSeconds(seconds);return entry;
            };
            const string bare="4-HWWF CedarFox nv";
            var first=report(bare,-20);var second=report(bare,-18);var third=report(bare,-16);
            var staging=report("霍尔吉森 12人 blops forming: AmberFin, HazelBee, LimeAnt, SnowJay, AshFox",-19);
            t.ObservePilots(new[]{staging},now);
            Check(!t.Candidates().Any(),"Horkkisen honors opt-in");
            config.AutoCovertReview=true;
            var inferred=report(bare,-17);inferred.Inferred=true;
            var rows=new[]{first,second,second.Clone(),inferred,staging};
            t.ObservePilots(rows,now);t.ObservePilots(rows,now);
            Check(t.Candidates().Count()==5 && t.Candidates().All(n=>staging.Targets.Contains(n)),"every staging pilot queues despite unmatched count; inference and replay do not count");
            config.ReviewHorkkisen=false;config.ReviewBareCount=2;t.ObservePilots(rows,now);
            Check(t.Candidates().Single()=="CedarFox" && config.Covert["CedarFox"].ReviewReason.Contains("2 次") && t.ReviewPendingCount()==1,"disable staging independently and accept two distinct bare reports");
            config.ReviewHorkkisen=true;config.ReviewBareCount=3;
            t.ObservePilots(new[]{third},now);
            var r=config.Covert["CedarFox"];
            Check(r.PilotId==0 && r.ReviewStatus=="排队核验" && t.Candidates().Count()==6 && t.Candidates().Last()=="CedarFox","third distinct report queues an unknown pilot behind Horkkisen");
            r.CheckUntil=now.AddMinutes(1);Check(!t.Candidates().Contains("CedarFox"),"bare streak respects retry time");r.ResetReview();
            r.DeathTicks=second.Time.Ticks;Check(!t.Candidates().Contains("CedarFox"),"late death invalidates earlier reports");
            t.ObservePilots(new[]{report(bare,-15),report("4-HWWF CedarFox Vexor",-14),report(bare,-13),report(bare,-12)},now);
            Check(!t.Candidates().Contains("CedarFox"),"reported hull resets streak");
            t.ObservePilots(new[]{report("4-HWWF clr",-11),report(bare,-10),report("Horkkisen clr",-9)},now);
            Check(!t.Candidates().Any(),"clear ends staging and resets ordinary streak");
            t.ObservePilots(new[]{report("Horkkisen PineFox Vexor",-8)},now);
            Check(t.Candidates().Single()=="PineFox","ordinary ship in Horkkisen needs no prior ID");
            t.ObservePilots(new[]{report("4-HWWF PineFox Vexor",-7)},now);
            Check(t.Candidates().Single()=="PineFox","moving before the queue drains keeps the Horkkisen request");
            var moving=config.Covert["PineFox"];
            Check(!t.CanAutoReview("PineFox",moving,new DateTime(moving.HorkUntil,DateTimeKind.Utc)),"a move cannot extend the staging authorization");
            t.ObservePilots(new[]{report(bare,-7),report(bare,-6)},now);
            Check(t.Candidates().Contains("CedarFox"),"new three-alert streak after clear");
            t.ObservePilots(new[]{report(bare,601)},now.AddSeconds(601));
            Check(!t.CanAutoReview("CedarFox",config.Covert["CedarFox"],now.AddSeconds(601)),"expired sightings cannot complete a new streak");
            config.ReviewBareCount=5;
            var five=Enumerable.Range(-8,5).Select(i=>report("4-HWWF DuneFox nv",i)).ToArray();
            t.ObservePilots(five.Take(4),now);
            Check(!t.Candidates().Contains("DuneFox") && config.Covert["DuneFox"].ReviewReason.Contains("4 / 5"),"show incomplete streak without queuing");
            t.ObservePilots(five,now);
            Check(t.Candidates().Contains("DuneFox"),"fifth distinct bare report queues at the configured threshold");
            t.RetractPilots(five.Skip(4));t.ObservePilots(five.Take(4),now);
            Check(config.Covert["DuneFox"].BareCount==4 && !t.Candidates().Contains("DuneFox"),"white correction restores the exact five-report streak");
            config.ReviewBare=false;t.ObservePilots(five,now);
            config.ReviewBare=true;config.ReviewBareCount=3;t.ObservePilots(five,now);
            Check(config.Covert["DuneFox"].BareCount==0 && !t.Candidates().Contains("DuneFox"),"turning off bare review clears the streak without replay on re-enable");
            config.Covert.Clear();config.AutoCovertReview=false;
        }
        static void LedgerChecks(Universe atlas)
        {
            var now=DateTime.UtcNow;
            var config=new Settings();var board=new Dashboard(config,false,atlas);
            var t=board.Tactical;
            ReviewTriggerChecks(atlas,t,config,now);
            const string name="Vex Marlow";
            var e=new Signal{Time=now,At=atlas.Stars.Values.First(),Targets=new[]{name},Kind="危险",Text="PRIVATE REPORT",Hull=Ships.Name(33697)};
            var rows=new[]{e}.ToList();
            Check(t.ObservePilots(rows,now) && config.Covert[name].Rank==3,"prospect retained immediately");
            var frame=IntelFrame.Build(rows,now,75,true,150,600,null,null,null,config.Covert);
            t.UpdateLedger(frame,rows,now);
            var r=config.Covert[name];
            config.Covert["Other"]=new CovertRecord{SeenTicks=now.Ticks,UntilTicks=now.AddMinutes(1).Ticks};
            Check(!config.AutoCovertReview && !t.Candidates().Any() && r.ReviewStatus=="","automatic reviews opt in; no phantom queue");
            Check(t.RequestReview(name,r) && t.Candidates().Single()==name,"manual one-shot review works for new ID when disabled");
            r.ResetReview();config.AutoCovertReview=true;
            Check(!t.Candidates().Any(),"unknown ID hull resolution requires separate permission");
            config.ReviewUnknownHull=true;t.ObservePilots(rows,now);
            Check(t.Candidates().Single()==name && r.ReviewReason.Contains("未知 ID") && r.ReviewHelp(r.ReviewStatus).Contains(r.ReviewReason),"opt-in strong direct hull explains first unknown ID resolution");
            r.DirectReviewHull=false;Check(!t.Candidates().Any(),"inherited or inferred hull cannot resolve an unknown ID");r.DirectReviewHull=true;
            r.Hull=Ships.Translate("Sabre");Check(CovertRules.ReviewHull(r.Hull) && !t.Candidates().Any(),"weak clue cannot resolve an unknown ID");r.Hull=e.Hull;
            r.PilotId=123;
            config.ReviewKnownHull=false;
            Check(!t.Candidates().Any() && t.ReviewAllowed(Tactical.ReviewRule.UnknownHull,name,r,now),"ESI match finishes the original opt-in, but cannot start known ID reviews while disabled");
            config.ReviewKnownHull=true;config.ReviewUnknownHull=false;
            Check(!t.ReviewAllowed(Tactical.ReviewRule.UnknownHull,name,r,now) && t.ReviewAllowed(Tactical.ReviewRule.KnownHull,name,r,now),"a new ID cannot bypass revocation of the original permission");
            config.AutoCovertReview=false;
            Check(!t.ReviewAllowed(Tactical.ReviewRule.KnownHull,name,r,now) && t.ReviewAllowed(Tactical.ReviewRule.Manual,name,r,now),"master revocation excludes manual requests");
            var cache=new Lookup.Memory(new Settings(),null,()=>now);
            var revoked=cache.Resolve(new[]{name},batch=>System.Threading.Tasks.Task.FromResult(new[]{new Pilot{Name=name,Id=123}}),()=>false).GetAwaiter().GetResult();
            Check(revoked.Count==0 && cache.KnownId(name)==0,"revoked automatic lookup cannot populate shared verified IDs");
            config.AutoCovertReview=true;
            r.HullTicks--;Check(!t.Candidates().Any(),"remembered hull cannot authorize automatic review");r.HullTicks++;
            r.Hull=Ships.Translate("Vexor");Check(!t.Candidates().Any(),"ordinary hull overrides previous high rank for review");r.Hull=e.Hull;
            t.ObservePilots(rows,now);
            Check(r.ReviewStatus=="排队核验" && t.Candidates().First()==name,"prioritize direct evidence even with known ID");
            config.Covert.Remove("Other");
            r.Verification="zKB 核验中";
            Check(t.ReviewPendingCount()==1 && t.ReviewRunningCount()==1 && !t.Candidates().Any(),"in-flight counted once and not queued again");
            Check(IntelFrame.Build(rows,now,75,true,150,600,null,null,null,config.Covert).Watches.Single().Detail.Contains("zKB 核验中"),"in-progress state reaches the active watch");
            r.Verification="ESI 限流";r.CheckUntil=now.AddMinutes(2);
            Check(t.ReviewPendingCount()==0 && t.ReviewRunningCount()==0 && !t.Candidates().Any() && r.ReviewHelp(r.Verification).Contains(r.CheckUntil.ToLocalTime().ToString("HH:mm:ss")),"rate limits show the retry deadline outside the pending count");
            r.CheckUntil=now.AddSeconds(-1);Check(t.Candidates().Single()==name && r.RetryHint=="","eligible automatic retry resumes at the deadline");
            r.Verification="部分核验 · 统计失败";r.CheckUntil=now.AddMinutes(2);
            Check(!t.Candidates().Any() && IntelFrame.Build(rows,now,75,true,150,600,null,null,null,config.Covert).Watches.Single().Verification==r.Verification,"partial result reaches watch and defers retry");
            r.ResetReview();r.DismissedTicks=now.Ticks;
            Check(!t.Candidates().Any() && r.ReviewStatus=="","dismissal prevents stale requests");
            r.DismissedTicks=0;
            Check(!t.ObservePilots(rows,now.AddSeconds(20)) && r.UntilTicks==now.AddSeconds(300).Ticks,"replay cannot renew");
            r.Merge(new Threat.ActivityTags{BlackKnown=true,Black=7,Known=true,Rank=3});
            r.Merge(new Threat.ActivityTags{BlopsKnown=true,Blops=2,Known=true,StatsOk=true});
            Check(r.Counters.Contains("上次") && r.Counters.Contains("黑：7") && r.Tags.Rank==0 && r.Tags.Black==0,"last known counts visible but excluded from fresh classification");
            var js=new JavaScriptSerializer();var json=js.Serialize(config);
            Check(Settings.Parse(json).AutoCovertReview && !Settings.Parse("{\"Version\":3}").AutoCovertReview,"auto review preference round trips and defaults off on upgrade");
            var defaults=Settings.Parse("{\"Version\":4}");
            Check(defaults.ReviewHorkkisen && defaults.ReviewKnownHull && defaults.ReviewBare && defaults.ReviewBareCount==3 && !defaults.ReviewUnknownHull,"legacy automatic rules retain defaults, unknown resolution opt-in only");
            var reviewOptions=Settings.Parse(js.Serialize(new Settings{ReviewHorkkisen=false,ReviewBare=false,ReviewKnownHull=false,ReviewBareCount=5,ReviewUnknownHull=true}));
            Check(!reviewOptions.ReviewHorkkisen && !reviewOptions.ReviewBare && !reviewOptions.ReviewKnownHull && reviewOptions.ReviewBareCount==5 && reviewOptions.ReviewUnknownHull && !reviewOptions.AutoCovertReview,"all review choices persist independently of the master");
            Check(Settings.Parse("{\"ReviewBareCount\":1}").ReviewBareCount==2 && Settings.Parse("{\"ReviewBareCount\":8}").ReviewBareCount==5 &&
                !Settings.Parse("{\"ReviewUnknownHull\":\"true\"}").ReviewUnknownHull && !json.Contains("ReviewReason"),"clamp thresholds, reject malformed opt-in and keep review reasons transient");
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
            var clear=new Signal{Kind="安全",Text="本地清空",At=later.At,Time=later.Time.AddSeconds(1)};
            kept.PilotId=888;
            t.ObservePilots(new[]{clear},clear.Time);
            Check(config.Covert[name].Manual && config.Covert[name].Rank==2 && config.Covert[name].PilotId==0 && config.Covert[name].State=="已离开","clear detaches active ID but preserves manual identity");
            var auto=e.Clone();auto.Targets=new[]{"Auto Scout"};auto.Time=clear.Time.AddSeconds(1);
            var gone=new Signal{At=auto.At,Kind="去向不明",DuPilot="Auto Scout",Time=auto.Time.AddSeconds(1)};
            t.ObservePilots(new[]{auto},auto.Time);
            var oldReview=config.Covert["Auto Scout"];oldReview.PilotId=123;oldReview.Verification="zKB 核验中";
            var back=auto.Clone();back.Hull="";back.Time=gone.Time.AddSeconds(1);back.At=later.At;
            var sequence=new[]{auto,gone,back};t.ObservePilots(sequence,back.Time);
            var fresh=config.Covert["Auto Scout"];
            Check(fresh!=oldReview && fresh.Rank==0 && fresh.PilotId==0 && fresh.ReviewStatus=="" && fresh.Trail.Count==2 && !t.ObservePilots(sequence,back.Time),"DU invalidates pending review before same-batch return, preserves history and is replay-safe");
            var legacy=Settings.Parse(js.Serialize(new{Version=3,MarkedDroppers=new[]{"Old","Explicit"},PilotTags=new{Scout="Solo"},
                Covert=new{Explicit=new CovertRecord{Manual=true,Rank=3,Source="手动确认"},Auto=new CovertRecord{Rank=3,Source="现场掘金者"}},Favorites=new{Auto="123",Old="456"}}));
            Check(legacy.UnverifiedMarks.Single()=="Old" && legacy.MarkedDroppers.Single()=="Explicit" && legacy.PilotTags["Scout"]=="Solo" && !legacy.Covert.ContainsKey("Auto"),"separate legacy, manual and automatic identities");
            Check(legacy.Favorites["Auto"]=="123" && legacy.Favorites["Old"]=="456","same-name favorites survive one-time reset");
            var ordinals=Settings.Parse(js.Serialize(new{Version=3,AutoMarksSince=0,PilotTags=new{A=1,B="2",C=3,D="4",E=5,F="gAng, wHalEr",Invalid="64"}}));
            Check(ordinals.PilotTags.Count==6 && ordinals.PilotTags["A"]=="Dropper" && ordinals.PilotTags["B"]=="Solo" && ordinals.PilotTags["C"]=="Gang" &&
                ordinals.PilotTags["D"]=="Harmless" && ordinals.PilotTags["E"]=="Bucket" && ordinals.PilotTags["F"]=="Gang, Whaler","legacy numeric ordinals never interpreted as bit masks; names canonicalized");
            var migrated=new Dashboard(legacy,false,atlas);var mt=migrated.Tactical;
            var menu=mt.Chart.CreatePilotTagMenu("Scout");
            var items=menu.Items.Cast<MenuItem>().ToArray();
            Check(items.Select(i=>(string)i.Header).SequenceEqual(new[]{"单浪","踢桶人","捕鲸者","堵门党"}) &&
                items.All(i=>i.IsCheckable && i.StaysOpenOnClick) && (PilotTag)items.Single(i=>i.IsChecked).Tag==PilotTag.Solo,"more identities uses current checks and keeps the menu open for multiple choices");
            var gate=items.Single(i=>(PilotTag)i.Tag==PilotTag.GateCamper);
            gate.RaiseEvent(new System.Windows.RoutedEventArgs(MenuItem.ClickEvent));
            Check(gate.IsChecked && mt.Chart.GetTag("Scout")== (PilotTag.Solo|PilotTag.GateCamper) && !legacy.Covert.ContainsKey("Scout") &&
                mt.ManagedMarks().Any(x=>x.Name=="Scout" && !x.Automatic && x.Label=="堵门党"),"manual gate camper coexists with solo without covert evidence");
            mt.SetPilotTag("Explicit",PilotTag.Whaler);mt.SetPilotTag("Explicit",PilotTag.Gang);
            Check(legacy.Covert["Explicit"].Rank==3 && legacy.Covert["Explicit"].Source=="手动确认" && legacy.MarkedDroppers.Single()=="Explicit" &&
                mt.ManagedMarks().Count(x=>x.Name=="Explicit")==3,"adding independent tags preserves confirmed manual dropper and shows one row per identity");
            mt.EditMark(mt.ManagedMarks().Single(x=>x.Name=="Explicit" && x.Tag==PilotTag.Gang),PilotTag.None);
            Check(mt.Chart.GetTag("Explicit")== (PilotTag.Dropper|PilotTag.Whaler) && legacy.Covert["Explicit"].Rank==3,"remove only selected manual identity");
            mt.SetPilotTag("Old",PilotTag.Solo);
            Check(legacy.UnverifiedMarks.Single()=="Old" && !legacy.Covert.ContainsKey("Old"),"unrelated toggle neither confirms nor dismisses pending identity");
            mt.SetPilotTag(name,PilotTag.Whaler);
            Check(!legacy.Covert.ContainsKey(name),"manual whaler creates no covert evidence");
            mt.ObservePilots(rows,now);
            Check(!legacy.Covert.ContainsKey(name),"pre-upgrade log cannot reapply old auto tag");
            var signal=e.Clone();signal.Time=DateTime.UtcNow;signal.Hull="";signal.Text=name+" 踢桶";
            mt.ObservePilots(new[]{signal},signal.Time);
            Check(mt.ManagedMarks().Any(x=>x.Name==name && x.Automatic && x.Tag==PilotTag.Bucket) && mt.ManagedMarks().Any(x=>x.Name==name && !x.Automatic && x.Tag==PilotTag.Whaler),"bucket marked automatically beside manual tag");
            mt.SetPilotTag(name,PilotTag.Gang);mt.SetPilotTag(name,PilotTag.Gang);
            var roundtrip=Settings.Parse(js.Serialize(legacy));
            Check(roundtrip.PilotTags["Scout"]=="Solo, GateCamper" && PilotTagSet.Parse(roundtrip.PilotTags["Scout"])==(PilotTag.Solo|PilotTag.GateCamper),"gate camper survives save and reload as named flags beside legacy solo");
            Check(roundtrip.AutoBuckets.ContainsKey(name) && roundtrip.PilotTags[name]=="Bucket, Whaler" && roundtrip.UnverifiedMarks.Count==1 &&
                roundtrip.MarkedDroppers.Single()=="Explicit" && roundtrip.Covert["Explicit"].Rank==3,"mixed tags and sources survive round trip without second migration");
            var dialog=mt.CreateTagManager();Render(dialog,"marks");
            var controls=((DockPanel)dialog.Content).Children;
            var list=controls.OfType<ListBox>().Single();
            var options=controls.OfType<WrapPanel>().Single().Children.OfType<CheckBox>().ToArray();
            list.SelectedIndex=0; // Explicit: confirmed dropper + manual whaler.
            Check(options.Length==7 && options.Where(o=>o.IsChecked==true).Select(o=>(PilotTag)o.Tag).SequenceEqual(new[]{PilotTag.Dropper,PilotTag.Whaler}),"manager checks every manual identity independently");
            var gang=options.Single(o=>(PilotTag)o.Tag==PilotTag.Gang);
            gang.RaiseEvent(new System.Windows.RoutedEventArgs(CheckBox.ClickEvent));
            Check(gang.IsChecked==true && legacy.Covert["Explicit"].Rank==3 && options.Count(o=>o.IsChecked==true)==3,"manager adds an independent identity without replacing selection");
            gang.RaiseEvent(new System.Windows.RoutedEventArgs(CheckBox.ClickEvent));
            Check(gang.IsChecked==false && options.Count(o=>o.IsChecked==true)==2,"manager toggle removes only its own identity");
            dialog.Close();
            mt.EditMark(mt.ManagedMarks().Single(x=>x.Pending),PilotTag.None);
            Check(!legacy.UnverifiedMarks.Any() && mt.Chart.GetTag("Old")==PilotTag.Solo,"declining a pending mark preserves same-name manual identity");
            mt.RetractPilots(new[]{signal});Check(mt.Chart.GetTag(name)==PilotTag.Whaler,"white correction withdraws only automatic bucket tag");
            mt.ObservePilots(new[]{signal},signal.Time);
            mt.EditMark(mt.ManagedMarks().Single(x=>x.Name==name && x.Automatic),PilotTag.None);
            mt.ObservePilots(new[]{signal},signal.Time);
            Check(mt.Chart.GetTag(name)==PilotTag.Whaler && !legacy.AutoBuckets.ContainsKey(name) && legacy.Covert[name].DismissedTicks==0,"cancelling auto bucket blocks replay without dismissing covert evidence");
            signal.Time=DateTime.UtcNow.AddSeconds(1);
            mt.ObservePilots(new[]{signal},signal.Time);
            mt.EditMark(mt.ManagedMarks().Single(x=>x.Name==name && x.Automatic),PilotTag.Bucket);
            var explicitBucket=signal.Clone();explicitBucket.Targets=new[]{"Explicit"};explicitBucket.Text="Explicit 踢桶";
            mt.ObservePilots(new[]{explicitBucket},signal.Time);
            Check(legacy.AutoBuckets.ContainsKey("Explicit") && !legacy.AutoBuckets.ContainsKey(name),"independent conversion only affects selected bucket");
            mt.ClearAutomaticMarks();
            var reopened=mt.Chart.CreatePilotTagMenu("Scout").Items.Cast<MenuItem>().Single(i=>(PilotTag)i.Tag==PilotTag.GateCamper);
            Check(reopened.IsChecked,"manual gate camper survives automatic cleanup and menu reopening");
            reopened.RaiseEvent(new System.Windows.RoutedEventArgs(MenuItem.ClickEvent));
            Check(!reopened.IsChecked && mt.Chart.GetTag("Scout")==PilotTag.Solo,"menu removal preserves sibling identity");
            Check(mt.Chart.GetTag(name)==(PilotTag.Bucket|PilotTag.Whaler) && legacy.Favorites.Count==2 && legacy.Covert["Explicit"].Rank==3 &&
                mt.Chart.GetTag("Explicit")== (PilotTag.Dropper|PilotTag.Whaler),"bulk cleanup removes only automatic bits; converted tag and explicit favorites survive");
            migrated.Main.Close();
            board.Main.Close();
        }
    }
}
