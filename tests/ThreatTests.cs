using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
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
        static void ThreatChecks(bool live)
        {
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
