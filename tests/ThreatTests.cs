using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Image=System.Windows.Controls.Image;
using Rectangle=System.Drawing.Rectangle;

namespace LocalWatch
{
    partial class Tests
    {
        static Pilot[] ExamplePilots()
        {
            return Lookup.Parse("{\"characters\":[{\"id\":196379789,\"name\":\"Chribba\"}],\"alliances\":[]}");
        }
        const string tagBody="{\"type\":\"characterID\",\"id\":123,\"activityTags\":{\"blops\":12},\"info\":{\"id\":123,\"name\":\"Pilot One\"}}";
        static Threat.ActivityTags ExampleCyno()
        {
            return Threat.ParseTags(tagBody.Replace("\"activityTags\":{\"blops\"","\"cyno\":{\"covert\""),123,"Pilot One");
        }
        static void PilotMemoryChecks()
        {
            var start=DateTime.UtcNow.AddMinutes(-1);var now=start;
            var settings=new Settings();int saves=0,calls=0;
            var memory=new Lookup.Memory(settings,()=>saves++,()=>now);
            Func<string[],Task<Pilot[]>> fetch=batch=>{
                calls++;
                return Task.FromResult(new[]{new Pilot{Name="Pilot_One",Id=101},new Pilot{Name="Unrequested",Id=102},
                    new Pilot{Name="Missing",Id=0},new Pilot{Name="Twin",Id=1},new Pilot{Name="TWIN",Id=2},null});
            };
            var first=memory.Resolve(new[]{"pilot_one","Missing","Twin"},fetch).GetAwaiter().GetResult();
            Check(first.Select(p=>p.Id).SequenceEqual(new long[]{101,0,0}) && saves==1 && settings.VerifiedPilots.Single().Name=="Pilot_One", "only matching unambiguous ESI names with positive IDs persist");
            first[0].Favorite=true;first[0].Summary="private";first[0].Id=900;
            var copy=memory.Resolve(new[]{"Pilot_One"},fetch).GetAwaiter().GetResult().Single();
            Check(calls==1 && copy.Id==101 && !copy.Favorite && copy.Summary==null,"cached pilots do not share mutable lookup UI state");
            var codec=new System.Web.Script.Serialization.JavaScriptSerializer();
            var restored=Settings.Parse(codec.Serialize(settings));
            now=start.AddDays(3).AddTicks(-1);
            var restart=new Lookup.Memory(restored,()=>saves++,()=>now);
            var hit=restart.Resolve(new[]{"PILOT_ONE"},fetch).GetAwaiter().GetResult().Single();
            Check(hit.Id==101 && calls==1 && saves==1 && restored.VerifiedPilots.Single().VerifiedTicks==start.Ticks,"restart reuses the verified ID without refreshing its three-day lifetime");
            now=now.AddTicks(1);
            var miss=restart.Resolve(new[]{"Pilot_One"},batch=>Task.FromResult(new Pilot[0])).GetAwaiter().GetResult().Single();
            Check(!miss.Found && saves==1,"at exactly 72 hours an unmatched lookup cannot return the expired ID");
            try{restart.Resolve(new[]{"Pilot_One"},batch=>{throw new InvalidOperationException("offline");}).GetAwaiter().GetResult();Check(false,"failed lookup should propagate");}
            catch(InvalidOperationException ex){Check(ex.Message=="offline" && saves==1,"lookup failure is not cached");}
            var refreshed=restart.Resolve(new[]{"Pilot_One"},batch=>Task.FromResult(new[]{new Pilot{Name="Pilot_One",Id=202}})).GetAwaiter().GetResult().Single();
            Check(refreshed.Id==202 && saves==2 && restored.VerifiedPilots.Single().VerifiedTicks==now.Ticks,"successful retry replaces expired mapping");
            settings.VerifiedPilots=new[]{null,new VerifiedPilot{Name="Future",Id=1,VerifiedTicks=start.AddDays(1).Ticks},
                new VerifiedPilot{Name="Old",Id=1,VerifiedTicks=start.AddDays(-3).Ticks},new VerifiedPilot{Name="Bad/Name",Id=2,VerifiedTicks=start.Ticks},
                new VerifiedPilot{Name="Missing",Id=0,VerifiedTicks=start.Ticks}};
            Check(Settings.Parse(codec.Serialize(settings)).VerifiedPilots.Length==0,"settings discard future, expired and invalid pilot mappings");
            Check(Settings.Parse("{\"Version\":3,\"Volume\":17,\"VerifiedPilots\":[{\"Name\":\"Broken\",\"Id\":\"bad\",\"VerifiedTicks\":1}]}").Volume==17,"corrupt cache does not discard unrelated settings");
            var capped=Lookup.Normalize(Enumerable.Range(1,5001).Select(i=>new VerifiedPilot{Name="Pilot "+i,Id=i,VerifiedTicks=start.Ticks-i}).ToArray(),start);
            Check(capped.Length==5000 && capped.All(p=>p.Id!=5001),"keep at most the 5000 most recently verified names");
        }
        static void ThreatChecks(bool live)
        {
            PilotMemoryChecks();
            Check(Lookup.Names(" Chribba\r\n Test User\nchribba\n").Length==2,"deduplicate");
            Check(Lookup.Names("Pilot_One").Single()=="Pilot_One","allow underscore in reported pilot lookup");
            try{Lookup.Names("http://test");Check(false,"bad name accepted");}catch(ArgumentException){passed++;}
            var result=ExamplePilots();
            Check(result.Single().Link()=="https://zkillboard.com/character/196379789/","ESI response");
            Check(Lookup.Parse("{}").Length==0,"no matches");
            string ok="{\"id\":\"Test_123\",\"content\":[\"Chribba\"]}";
            string[] expectedRoster={"Chribba"};
            Check(Threat.Verify(ok,expectedRoster,"Test_123")=="Test_123","validate LT roster and report id");
            reject(()=>Threat.Verify(ok,expectedRoster,"wrong"));
            reject(()=>Threat.Verify(ok,new[]{"Other"}));
            reject(()=>Threat.Verify(ok.Replace("Test_123","../x"),expectedRoster));
            reject(()=>Threat.Verify(ok.Replace("\"Chribba\"","\"Chribba\",\"X\""),expectedRoster));
            string sampleStats="{\"type\":\"characterID\",\"id\":123,\"shipsDestroyed\":46,\"shipsLost\":75,\"dangerRatio\":17,\"gangRatio\":91}";
            Check(Threat.Stats(sampleStats,123).Contains("危险 17%"),"valid structured stats");
            Check(Threat.Stats("{\"type\":\"characterID\",\"id\":123,\"shipsLost\":11}",123).Contains("击杀 —"),"missing fields not treated as zero");
            reject(()=>Threat.Stats(sampleStats,321));
            reject(()=>Threat.Stats(sampleStats.Replace("91","101"),123));
            reject(()=>Threat.Stats(sampleStats.Replace("46","-1"),123));
            reject(()=>Threat.Stats("{\"error\":\"Invalid type or id\"}",123));
            Check(Threat.ParseTags(tagBody,123,"Pilot One").Blops==12 && Threat.ParseTags(tagBody.Replace("blops","capital"),123,"Pilot One").Label=="","unrelated tags do not confirm");
            var cyno=ExampleCyno();
            Check(cyno.Cyno==12 && !cyno.BlopsKnown && cyno.Rank==3,"covert count independently confirms");
            var dual=Threat.ParseTags(tagBody.Replace(":12}",":12},\"cyno\":{\"standard\":3}"),123,"Pilot One");
            Check(dual.Label=="BLOPS+CYNO" && dual.Status.Contains("白：3") && dual.Status.Contains("BLOPS ×12"),"independent historical counters");
            reject(()=>Threat.ParseTags(tagBody.Replace("blops","cyno").Replace(":12}",":-1}"),123,"Pilot One"));
            reject(()=>Threat.ParseTags(tagBody,124,"Pilot One"));
            reject(()=>Threat.ParseTags(tagBody,123,"Other Name"));
            reject(()=>Threat.ParseTags(tagBody.Replace(":12}",":-1}"),123,"Pilot One"));
            if(File.Exists("check/zk-blops.json"))
                Check(Threat.ParseTags(File.ReadAllText("check/zk-blops.json"),96829268,"Dankguy").Blops>0,"public positive BLOPS fixture");
            if(live){
                var online=Lookup.Resolve(new[]{"Chribba"}).GetAwaiter().GetResult();
                Check(EsiLocation.SystemName(30000142).GetAwaiter().GetResult()=="Jita","live ESI system");
                Check(online.First().Id==196379789,"live ESI lookup");Console.WriteLine("ESI online OK");
            }
        }
    }
}
