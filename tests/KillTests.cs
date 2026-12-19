using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace LocalWatch
{
    partial class Tests
    {
        static void KillChecks(Universe atlas)
        {
            const string payload="{\"killmail_id\":123,\"sequence_id\":44,\"zkb\":{},\"esi\":{\"killmail_id\":123,\"killmail_time\":\"2026-12-12T03:04:05Z\",\"solar_system_id\":30000142,\"attackers\":[{\"character_id\":89}],\"victim\":{\"ship_type_id\":670,\"character_id\":87}}}";
            var hit=Battle.Parse(payload);
            var now=hit.Time.AddMinutes(6);
            Check(hit.VictimId==87 && hit.ShipId==670 && hit.Time.Kind==DateTimeKind.Utc && hit.Id==123,"KM reads capsule victim and UTC combat time, not attacker");
            Check(Battle.Parse(payload.Replace(",\"character_id\":87","")).VictimId==0 && Battle.Parse(payload.Replace(":87}",":87.2}")).VictimId==0,"KM structure or fractional victim ID is not a character");
            foreach(string bad in new[]{payload.Replace("03:04:05Z","03:04:05"),payload.Replace("2026-12-12T",""),payload.Replace("123,\"sequence_id","121,\"sequence_id")}){
                bool rejected=false;try{Battle.Parse(bad);}catch(InvalidDataException){rejected=true;}
                Check(rejected,"KM rejects ambiguous time or mismatched envelope");
            }
            var chat=new Signal{KillReport=true,Victim="Test Alpha",Text="Loss: Test Alpha (Prospect)"};
            Check(!CovertKills.Links(chat).Any(),"plain text victim cannot clear a warning");
            string hash=new string('a',40);
            chat.Text="<url=killReport:123:"+hash+">Kill: Test Alpha (Prospect)</url> https://zkillboard.com/kill/456/";
            chat.ReportKillId=456;
            var links=CovertKills.Links(chat).ToArray();
            Check(links.Length==2 && links[0].Key==123 && links[0].Value==hash && links[1].Key==456,"native and web KM links are independently verified");
            var seen=hit.Time.AddSeconds(-30);
            var record=new CovertRecord{PilotId=89,Rank=3,SeenTicks=seen.Ticks,UntilTicks=seen.AddSeconds(180).Ticks,State="预警中"};
            Check(!CovertKills.Apply(record,hit,now,0),"KM attacker stays active");
            record.PilotId=87;
            Check(!CovertKills.Apply(record,hit,hit.Time.AddTicks(-1),0) && !CovertKills.Apply(record,hit,now,hit.Time.AddTicks(1).Ticks),"future or superseded KM cannot end tracking");
            record.UntilTicks=hit.Time.Ticks;
            Check(!CovertKills.Apply(record,hit,now,0),"KM outside event does not end tracking");
            record.UntilTicks=seen.AddSeconds(180).Ticks;
            Check(CovertKills.Apply(record,hit,now,seen.Ticks) && record.SeenTicks==seen.Ticks && record.DeathTicks==hit.Time.Ticks && record.DeathSystem==30000142 && record.State=="已击毁" && record.Rank==3 && record.UntilTicks==0,"late pod KM stores death separately from last sighting and identity");
            Check(!CovertKills.Apply(record,hit,now,0),"duplicate Feed and channel KM only apply once");
            var records=new Dictionary<string,CovertRecord>(StringComparer.OrdinalIgnoreCase){{"Test Alpha",record}};
            var solo=new Signal{Kind="危险",At=atlas.Find("4-HWWF"),Targets=new[]{"Test Alpha"},Time=seen,Text="Test Alpha"};
            var team=solo.Clone();team.Targets=new[]{"Test Alpha","Test Beta"};team.Quantity="2";team.Hull=Ships.Name(33697);
            var fresh=solo.Clone();fresh.Time=hit.Time.AddSeconds(2);
            var other=team.Clone();other.Quantity="3";
            var filtered=CovertKills.Filter(new List<Signal>{solo,team,fresh,other,chat},records,now);
            Check(filtered.Count==4 && filtered[0].Targets.Single()=="Test Beta" && filtered[0].Quantity=="1" && filtered[0].Hull=="" && filtered[2].Quantity=="2" && team.Targets.Length==2 && team.Quantity=="2","cross-system KM removes only its victim without assigning a team hull or erasing anonymous contacts");
            Check(filtered[1]==fresh && filtered[3]==chat,"new sighting and KM message survive original event cutoff");
            var paired=team.Clone();paired.Text="Test Alpha Prospect, Test Beta Sabre";
            paired.Hull=Ships.Name(33697)+" / "+Ships.Name(22456);
            paired.Observation=new HullObservation(paired,paired.Text,paired.Targets,false);
            var survivor=CovertKills.Filter(new List<Signal>{paired},records,now).Single();
            Check(survivor.Targets.Single()=="Test Beta" && survivor.Hull==Ships.Translate("Sabre") && paired.Observation==survivor.Observation,"a surviving interdictor keeps only its own original ship evidence");
            record.State="移动中";record.SeenTicks=fresh.Time.Ticks;record.UntilTicks=fresh.Time.AddSeconds(300).Ticks;
            Check(!CovertKills.Apply(record,hit,now,0) && record.State=="移动中" && record.UntilTicks>fresh.Time.Ticks,"replayed KM leaves newer warning and deadline intact");
            record.DeathTicks=record.KillId=0;
            var prior=new SortedDictionary<long,long>{{seen.Ticks,seen.AddSeconds(180).Ticks}};
            Check(CovertKills.Apply(record,hit,now,fresh.Time.Ticks,prior) && record.DeathTicks==hit.Time.Ticks && record.State=="移动中" && record.UntilTicks==fresh.Time.AddSeconds(300).Ticks && record.SeenTicks==fresh.Time.Ticks,"delayed KM in known earlier window supplements history only");
        }
    }
}
