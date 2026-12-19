using System;
using System.Collections.Generic;
using System.Linq;

namespace LocalWatch
{
    partial class Tests
    {
        static void CovertChecks(Universe atlas)
        {
            var now=DateTime.UtcNow;
            const string scout="Vex Marlow",tackle="PilotTwo";
            var records=new Dictionary<string,CovertRecord>(StringComparer.OrdinalIgnoreCase);
            Func<int,string,Signal> parse=(age,text)=>{
                var e=new Signal{Time=now.AddSeconds(-age),Text="4-HWWF "+text,Channel="Intel",Pilot="Scout"+age};
                ChannelIntel.Analyze(atlas,e,false,null,new string[0]);return e;
            };
            Func<Signal[],IntelFrame> build=rows=>IntelFrame.Build(rows,now,75,true,records:records);
            foreach(string hull in new[]{"Venture","冲锋者","Buzzard","Crane","偷运舰","力场侦察舰","Rapier","Force Recon"}){
                var e=parse(179,scout+" "+hull);
                var w=build(new[]{e}).Watches.Single();
                Check(w.Name==scout && w.Rank==1 && !w.Whaler && w.Until==now.AddSeconds(1),"180s candidate: "+hull);
                Check(!IntelFrame.Build(new[]{e},now.AddSeconds(1),75,true).Watches.Any(),"candidate expiry: "+hull);
            }
            foreach(string hull in new[]{"Hound","隐轰","Loki","T3C","Rook","Drake","nv","Sabre"})
                Check(!build(new[]{parse(1,scout+" "+hull)}).Watches.Any(),"ordinary pending verification: "+hull);
            var direct=parse(299,scout+" Prospect");
            var prospect=build(new[]{direct}).Watches.Single();
            Check(prospect.Rank==4 && prospect.Confirmed && prospect.Until==now.AddSeconds(1),"Prospect confirms without network");
            var mixed=parse(7,"Vex Marlow, PilotTwo Prospect");
            Check(CovertRules.PilotHull(mixed,scout)=="" && CovertRules.PilotHull(mixed,tackle)=="","no attribution from trailing team hull");
            var paired=parse(6,"Vex Marlow Helios, PilotTwo Sabre");
            Check(CovertRules.PilotHull(paired,scout)==Ships.Name(11172) && CovertRules.PilotHull(paired,tackle)==Ships.Name(22456),"explicit multi-pilot clauses");
            Check(build(new[]{paired}).Watches.Count(w=>w.Rank==5)==2,"explicit group linked symmetrically");
            var first=parse(30,scout+" Helios");var second=parse(20,tackle+" Sabre");var third=parse(10,"PilotThree Heretic");
            var group=build(new[]{second,third,first}).Watches;
            Check(group.Count==3 && group.All(w=>w.Rank==5 && w.GroupKey==group[0].GroupKey) && group.Single(w=>!w.IsTackle).Partners.Length==2,"many-to-many membership");
            var moved=third.Clone();moved.Time=now;moved.At=atlas.Find("Jita");
            var reduced=build(new[]{first,second,third,moved}).Watches;
            Check(reduced.Count==2 && reduced.All(w=>w.Rank==5 && w.Until==second.Time.AddSeconds(300)),"removing one edge preserves remaining pair clock");
            var away=second.Clone();away.Time=now;away.At=moved.At;
            Check(build(new[]{first,second,away}).Watches.Single().Until==first.Time.AddSeconds(180),"disband restores original deadline");
            foreach(var invalid in new[]{parse(2,"Sabre"),parse(2,tackle+" Onyx"),parse(2,tackle+" heavy interdictor"),parse(2,tackle+" bubble"),parse(2,scout+" Sabre")})
                Check(!build(new[]{first,invalid}).Watches.Any(w=>w.Rank==5),"invalid tackle: "+invalid.Text);
            var memory=second.Clone();memory.HullMemoryAt=first.Time;
            Check(!build(new[]{first,memory}).Watches.Any(w=>w.Rank==5),"no pairing from memory");
            var record=records[scout]=new CovertRecord{Rank=1,Firepower=true};
            Check(!build(new[]{parse(1,scout+" nv")}).Watches.Any(),"firepower alone does not alert");
            var whale=build(new[]{parse(1,scout+" Falcon")}).Watches.Single();
            Check(whale.Firepower && whale.Whaler && whale.Rank==1,"force recon with firepower");
            record.Rank=2;
            var normal=parse(24,scout+" Drake");var later=parse(8,scout+" Hurricane");var unknown=parse(12,scout+" nv");
            var down=build(new[]{normal});
            Check(down.StandDown.Contains(scout) && down.Watches.Count==0 && down.Risk.Contains(normal.At.Id) && record.Rank==2,"suspected: one report restores ordinary risk");
            record.Rank=3;
            var duplicate=normal.Clone();duplicate.Channel="Second";
            var ocr=later.Clone();ocr.Colored=true;
            var scan=later.Clone();scan.ScanId="scan";
            var kill=later.Clone();kill.KillReport=true;
            var recalled=later.Clone();recalled.HullMemoryAt=first.Time;
            foreach(var invalid in new[]{duplicate,ocr,scan,kill,recalled,unknown})
                Check(build(new[]{normal,invalid}).Watches.Single().Rank==3,"not independent ordinary evidence: "+invalid.Text);
            Check(build(new[]{normal,unknown,later}).StandDown.Contains(scout) && record.Rank==3,"unknown does not interrupt independent ordinary evidence");
            Check(build(new[]{normal,parse(12,scout+" Hound"),later}).Watches.Single().Rank==3,"bomber resets ordinary counter");
            var clear=parse(15,"clr");
            Check(build(new[]{normal,clear,later}).Watches.Single().Rank==3,"clear resets ordinary counter");
            Check(build(new[]{parse(301,scout+" Drake"),parse(0,scout+" Drake")}).Watches.Single().Rank==3,"new event resets ordinary counter");
        }
    }
}
