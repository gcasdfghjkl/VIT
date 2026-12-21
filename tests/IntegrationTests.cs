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
        static void LogThemeChecks(Dashboard board,Settings settings)
        {
            var panel=board.Main.Get<StackPanel>("Log");
            string theme=settings.Theme;
            bool local=DisplayTime.Local;
            var rows=new TextBlock[2];
            string[] messages={"normal log regression","warning log regression"};
            try{
                if(!DisplayTime.Local)board.ToggleTime();
                var before=DateTime.UtcNow;
                for(int i=0;i<rows.Length;i++){
                    board.Log(messages[i],i==1);
                    rows[i]=(TextBlock)panel.Children[0];
                    Check(rows[i].Tag is DateTime && ((DateTime)rows[i].Tag).Kind==DateTimeKind.Utc &&
                        (DateTime)rows[i].Tag>=before && (DateTime)rows[i].Tag<=DateTime.UtcNow,
                        "log retains UTC timestamp for time switching "+i);
                }
                var stamps=rows.Select(row=>(DateTime)row.Tag).ToArray();
                for(int i=0;i<rows.Length;i++)
                    Check(rows[i].Text==stamps[i].ToLocalTime().ToString("HH:mm:ss")+"     "+messages[i] &&
                        Object.Equals(rows[i].ToolTip,DisplayTime.Both(stamps[i])),"new log shows local clock and both times "+i);
                board.ToggleTime();
                for(int i=0;i<rows.Length;i++)
                    Check(rows[i].Text==stamps[i].ToString("HH:mm:ss")+"     "+messages[i] &&
                        Object.Equals(rows[i].ToolTip,DisplayTime.Both(stamps[i])),"existing log switches to UTC with tooltip "+i);
                foreach(string id in new[]{"carbon","mist","high-contrast"}){
                    board.ApplyTheme(id,false);
                    Check(Object.ReferenceEquals(rows[0].Foreground,board.Main.Resources["SubText"]) &&
                        Object.ReferenceEquals(rows[1].Foreground,board.Main.Resources["WarnFg"]),
                        "existing normal and warning logs follow live theme resources "+id);
                    Check(rows.Select((row,i)=>Object.Equals(row.Tag,stamps[i]) &&
                        row.Text==stamps[i].ToString("HH:mm:ss")+"     "+messages[i] &&
                        Object.Equals(row.ToolTip,DisplayTime.Both(stamps[i]))).All(value=>value),
                        "theme switch preserves log timestamps text and tooltips "+id);
                }
                board.ToggleTime();
                for(int i=0;i<rows.Length;i++)
                    Check(rows[i].Text==stamps[i].ToLocalTime().ToString("HH:mm:ss")+"     "+messages[i] &&
                        Object.Equals(rows[i].ToolTip,DisplayTime.Both(stamps[i])) && Object.Equals(rows[i].Tag,stamps[i]),
                        "existing log restores local time after live theme switches "+i);
            }
            finally{
                foreach(var row in rows)if(row!=null)panel.Children.Remove(row);
                board.ApplyTheme(theme,false);
                if(DisplayTime.Local!=local)board.ToggleTime();
            }
        }

        static void SemanticThemeChecks(Dashboard board,Settings settings)
        {
            var codec=new System.Web.Script.Serialization.JavaScriptSerializer();
            Check(Themes.DefaultId=="midnight-cyan" && Themes.All[0].Id==Themes.DefaultId &&
                new Settings().Theme==Themes.DefaultId && Settings.Parse("{}").Theme==Themes.DefaultId,
                "new settings and absent theme use Midnight Cyan");
            foreach(string id in new[]{null,"","unknown-theme"})
                Check(Themes.Find(id).Id==Themes.DefaultId && Settings.Parse(codec.Serialize(new{Theme=id})).Theme==Themes.DefaultId,
                    "null empty and unknown themes safely fall back "+id);
            var legacy=new[]{"carbon=#09090B=#38BDF8","graphite=#16181D=#60A5FA","teal=#041216=#2DD4BF",
                "berry=#1B1216=#FF6FA5","ribbon=#0A1324=#38BDF8","mist=#E8ECEF=#1D4ED8",
                "azure=#DCEBFB=#0284C7","hdrlight=#CFCBC4=#0F5D73","sakura=#F9E6EE=#BE185D","cotton=#E6F2FC=#0284C7"};
            foreach(string entry in legacy){
                var parts=entry.Split('=');var p=Themes.Find(parts[0]);
                Check(p.Id==parts[0] && p.Canvas==parts[1] && p.Accent==parts[2] &&
                    Settings.Parse(codec.Serialize(new Settings{Theme=parts[0]})).Theme==parts[0],
                    "retain legacy palette values and saved selection "+parts[0]);
            }
            foreach(string entry in new[]{"paper=azure","sand=hdrlight","midnight=ribbon","amber=carbon"}){
                var parts=entry.Split('=');
                Check(Themes.Find(parts[0]).Id==parts[1] && Settings.Parse(codec.Serialize(new{Theme=parts[0]})).Theme==parts[1],
                    "preserve legacy theme alias meaning "+parts[0]);
            }
            string[] tokens={"AppBg","Surface","SurfaceRaised","SurfaceInset","Border","BorderStrong","Text","TextMuted","TextDim",
                "Accent","AccentSoft","Info","Success","Warning","Danger","Covert","Gold","Focus","MapNode","MapGate","MapRing",
                "OverlayDanger","OverlaySafe","InputBg","ButtonBg","ButtonHover","Scrollbar"};
            var resources=new ResourceDictionary();
            foreach(var p in Themes.All){
                Themes.ApplyResources(resources,p);
                Check(tokens.All(key=>resources[key] is System.Windows.Media.SolidColorBrush &&
                    ((System.Windows.Media.SolidColorBrush)resources[key]).IsFrozen),"complete frozen semantic token set "+p.Id);
                Check(Object.ReferenceEquals(resources["AppBg"],resources["CanvasBg"]) &&
                    Object.ReferenceEquals(resources["Text"],resources["TextBrush"]) &&
                    Object.ReferenceEquals(resources["Danger"],resources["InkDanger"]) &&
                    Object.ReferenceEquals(resources["OverlayDanger"],resources["DangerBg"]),"semantic and existing resources agree "+p.Id);
            }
            var named=new[]{"midnight-cyan=Midnight Cyan","carbon-amber=Carbon Amber","arctic-blue=Arctic Blue",
                "deep-space-violet=Deep Space Violet","high-contrast=High Contrast"};
            foreach(string entry in named){
                var parts=entry.Split('=');var p=Themes.Find(parts[0]);
                Check(p.Id==parts[0] && p.Name==parts[1] && !p.Light && !p.Cute &&
                    Themes.Find(parts[1].ToUpperInvariant())==p,"brief theme name and case-insensitive lookup "+parts[0]);
                var fixture=new Settings{Theme=p.Id,DScanEnabled=true,AutoCovertReview=true,EdgeAlerts=false,
                    ExcludedMuteAll=true,AutoMonitor=false,FontStyle="soft",ChannelKeys="custom-channel"};
                var restored=Settings.Parse(codec.Serialize(fixture));
                Check(restored.Theme==p.Id && restored.DScanEnabled && restored.AutoCovertReview && !restored.EdgeAlerts &&
                    restored.ExcludedMuteAll && !restored.AutoMonitor && restored.FontStyle=="soft" && restored.ChannelKeys=="custom-channel",
                    "theme round trip preserves opt-ins and preferences "+p.Id);
                string before=codec.Serialize(settings);
                string previous=settings.Theme;
                board.ApplyTheme(p.Id,false);
                Check(Themes.Current==p && settings.Theme==p.Id && tokens.All(key=>board.Main.Resources[key] is System.Windows.Media.SolidColorBrush) &&
                    Object.ReferenceEquals(board.Main.Resources["Accent"],UI.Ink(p.Accent)),"live brief theme resources "+p.Id);
                Render(board.Main,"theme-"+p.Id);
                board.ApplyTheme(previous,false);
                Check(codec.Serialize(settings)==before,"live theme switch preserves all other serialized settings "+p.Id);
            }
            var contrast=Themes.Find("high-contrast");
            Check(contrast.Canvas=="#000000" && contrast.Text=="#FFFFFF" && contrast.Info=="#52F0FF" &&
                contrast.Warning=="#FFFF5C" && contrast.Danger=="#FF8C8C","high contrast has explicit black white cyan yellow and red semantics");
            Check(named.Select(entry=>Themes.Find(entry.Split('=')[0]).Canvas).Distinct().Count()==5 &&
                named.Select(entry=>Themes.Find(entry.Split('=')[0]).Danger).Distinct().Count()==5,
                "five brief themes have distinct backgrounds and danger colors");
        }

        static void BattleReportChecks(Universe atlas)
        {
            var settings=new Settings{ExcludedMuteAll=true,EdgeAlerts=false};
            settings.ExcludedSystems.Add("4-HWWF");
            var board=new Dashboard(settings,false,atlas);
            var tactical=board.Tactical;
            var home=atlas.Find("4-HWWF");var low=atlas.Find("Saranen");var outside=atlas.Find("Jita");
            Check(tactical.BattleThreshold(home.Id)==6 && tactical.BattleThreshold(low.Id)==6 &&
                StarChart.CorePanelIds(true).Where(id=>atlas.Stars[id].IsLowSec).All(id=>tactical.BattleThreshold(id)==6),"all WC low-sec approaches share the low BR threshold");
            Check(tactical.BattleThreshold(outside.Id)==15,"unlisted system has higher threshold");
            var stamp=DateTime.UtcNow.AddMinutes(-5);
            Action<Star,int,int> add=(system,id,offset)=>tactical.Add(new Battle{Id=id,SystemId=system.Id,ShipId=585,Time=stamp.AddSeconds(offset),Value=1000000});
            Func<int> reports=()=>board.History.Count(e=>e.Cause=="BR 战报");
            for(int i=0;i<5;i++)add(home,100+i,30*i);
            add(home,100,15);add(home,150,-150);add(home,151,-420);
            Check(reports()==0,"five losses, duplicate, unrelated and stale KMs do not trigger BR");
            add(home,105,55);
            var progress=board.Main.Get<TextBlock>("BattleProgress");
            var entry=board.History.Single(e=>e.Cause=="BR 战报");
            Check(board.IsExcludedSystem(home.Name) && progress.Visibility==Visibility.Visible && progress.Text.Contains("创建战报中") && progress.Text.Contains(home.Name),"4-H BR bypasses all-mute and shows status even with edges off");
            Check(entry.Body.Contains("6 艘") && entry.Body.Contains("KM #105") && !entry.Body.Contains("KM #150") && entry.Primary!=null && entry.Backup!=null,"late out-of-order KM completes exact 120-second BR with snapshot and both links");
            var history=board.PrepareHistory();board.ShowHistoryDetail(entry);Render(history,"br-detail");
            Check(history.Get<Button>("HistoryPrimary").Visibility==Visibility.Visible && history.Get<Button>("HistoryBackup").Visibility==Visibility.Visible && history.Get<TextBlock>("HistoryBody").Text.Contains("4-HWWF"),"recorded BR can be reopened");
            Render(board.Main,"br-progress");
            tactical.ExpireBattleProgress(DateTime.UtcNow.AddSeconds(5));
            Check(progress.Visibility==Visibility.Collapsed,"BR progress expires independently of the feed");
            for(int i=0;i<10;i++)add(home,200+i,i);
            for(int i=0;i<14;i++)add(outside,300+i,i);
            Check(reports()==1,"per-system cooldown and 14 outside KMs stay silent");
            add(outside,315,14);
            for(int i=0;i<6;i++)add(low,400+i,i);
            Check(reports()==3 && board.History.Any(e=>e.Place==outside.Name && e.Body.Contains("15 艘")) && board.History.Any(e=>e.Place==low.Name && e.Body.Contains("6 艘")),"outside 15 and nearby lowsec 6 trigger independently");
            board.Main.Close();
        }
        static void IntegrationChecks(bool live)
        {
            var report=ExampleReport();
            var result=ExamplePilots();
            var cyno=ExampleCyno();
            var codec=new System.Web.Script.Serialization.JavaScriptSerializer();
            var ranges=new Settings();
            Check(Enumerable.Range(0,10).Select(ranges.RangeTone).SequenceEqual(new[]{3,3,3,2,2,1,1,0,0,0})&&ranges.RangeTone(-1)==0,"distance-only default bands");
            var upgrade=Settings.Parse(codec.Serialize(new Settings{Version=2,UrgentJumps=2,MediumJumps=5,SoundJumps=8}));
            Check(upgrade.Version==4 && upgrade.RangeTone(2)==3 && upgrade.RangeTone(4)==2 && upgrade.RangeTone(6)==1 && upgrade.RangeTone(7)==0,"upgrade old alarm bands");
            var customized=Settings.Parse(codec.Serialize(new Settings{Version=2,UrgentJumps=1,MediumJumps=3,SoundJumps=7}));
            Check(customized.RangeTone(2)==2&&customized.SoundJumps==7,"keep custom alarm thresholds");
            var customRanges=Settings.Parse(codec.Serialize(new Settings{UrgentJumps=1,MediumJumps=4,SoundJumps=6,ChannelSound=false,MarkedDroppers=new System.Collections.Generic.List<string>{"Vex Marlow","VEX MARLOW"}}));
            Check(customRanges.RangeTone(2)==2 && customRanges.RangeTone(5)==1&& customRanges.RangeTone(7)==0 && !customRanges.ChannelSound&&customRanges.MarkedDroppers.Count==1,"persist range preferences and normalized manual tags");
            var oldZone=new Zone{X=-1800,Y=-20,Width=128,Height=821,NameStart=21,Device="second",SelfHash="self",Enabled=false};
            var migrated=Settings.Parse(codec.Serialize(new{Zones=new[]{new Zone(),oldZone},Volume=65,RedOnly=true,Repeat=25}));
            Check(migrated.Zones.Count==1 && migrated.Volume==30 && migrated.RedOnly && migrated.Repeat==25,"migrate and skip empty");
            Check(migrated.Zones[0].Bounds()==oldZone.Bounds() && migrated.Zones[0].SelfHash=="self" && !migrated.Zones[0].Enabled,"preserve calibration");
            var pair=Settings.Parse(codec.Serialize(new{Zones=new[]{oldZone,oldZone.Copy()},Volume=40}));
            Check(pair.Zones.Count==2 && pair.Zones[1].Id==2 && pair.Volume==18,"both legacy zones and custom volume");
            pair.Volume=84;
            Check(Settings.Parse(codec.Serialize(pair)).Volume==84,"volume changes only once");
            var settings=new Settings();
            var board=new Dashboard(settings,false);
            Check(UI.Ink("#38BDF8").IsFrozen && Object.ReferenceEquals(UI.Ink("#38BDF8"),UI.Ink("#38bdf8")),"frozen case-insensitive WPF brush cache");
            Check(StarChart.PenOf("#38BDF8",1).IsFrozen && Object.ReferenceEquals(StarChart.PenOf("#38BDF8",1),StarChart.PenOf("#38bdf8",1)),"shared frozen map pens");
            Check(ChannelIntel.ContainsAsciiToken("Vex", "vex") && ChannelIntel.ContainsAsciiToken("aVex Vex9_veX中", "vex") &&
                ChannelIntel.ContainsAsciiToken("(Vex.Marlow)","vex.marlow"),"ASCII token case, punctuation and later valid occurrence");
            Check(!ChannelIntel.ContainsAsciiToken("9Vex VexA", "vex") && !ChannelIntel.ContainsAsciiToken("vex", "") &&
                !ChannelIntel.ContainsAsciiToken(null,"vex") && !ChannelIntel.ContainsAsciiToken("VexXMarlow","vex.marlow"),"ASCII token rejects partial, empty and regex wildcard matches");
            Check((System.Net.ServicePointManager.SecurityProtocol & System.Net.SecurityProtocolType.Tls12)==System.Net.SecurityProtocolType.Tls12,"TLS 1.2 remains available");
            Check(board.Areas.Count==0 && board.Main.Get<TextBlock>("VolLabel").Text=="30%","empty UI");
            board.Main.Width=1060;board.Main.Height=760;
            Render(board.Main,"main");
            LogThemeChecks(board,settings);
            var tactical=board.Tactical;
            var atlas=tactical.Map;
            Check(atlas.Stars.Count==8490 && atlas.Stars.Values.Count(s=>s.Plotted)==5485,"full SDE");
            var jita=atlas.Find("Jita");var tama=atlas.Find("Tama");
            var arrival=new Signal{Time=DateTime.UtcNow,At=jita,Text="Jita CedarFox nv",Kind="危险"};
            var correction=arrival.Clone();correction.Colored=true;correction.Summary="changed";
            Check(tactical.NewReports(new[]{arrival,correction},arrival.Time).Count==1 && tactical.NewReports(new[]{correction},arrival.Time.AddSeconds(2)).Count==0,"only a new report starts animation; rescans and corrections do not");
            var delayed=arrival.Clone();delayed.Text="older alert";
            Check(tactical.NewReports(new[]{delayed},arrival.Time.AddSeconds(16)).Count==0,"historical alerts do not animate on load");
            Check(atlas.Find("吉他")==jita && jita.Id==30000142 && jita.Gates.Length==7 && jita.Region=="伏尔戈","SDE bilingual names and official Chinese region");
            Check(atlas.Find("4-HWWF").Region=="静寂谷" && atlas.Find("W6VP-Y").Region=="特布特" && atlas.Find("FDZ4-A").Region=="对舞之域" &&
                atlas.Find("Amarr").Region=="多美" && atlas.Find("Dodixie").Region=="金纳泽" && atlas.Find("Tash-Murkon Prime").Region=="塔什蒙贡","official CCP Chinese region names");
            var distances=atlas.Distances(jita);
            var pairs=Routes.Parse(atlas,"Jita ↔ Tama\nTama -> Jita\n# note");
            var transit=new Routes(atlas,jita,pairs);
            Check(pairs.Count==1 && transit.Distance[tama.Id]==1 && transit.PathTo(tama).SequenceEqual(new[]{jita,tama}),"shortest bridge route");
            Check(new Routes(atlas,tama,pairs).Distance[jita.Id]==1,"bidirectional bridges");
            Check(new Routes(atlas,null,pairs).PathTo(jita).Count==0,"unknown origin");
            Check(new Routes(atlas,jita,Routes.Parse(atlas,"")).Distance[tama.Id]==distances[tama.Id],"disabled bridges");
            reject(()=>Routes.Parse(atlas,"Jita ↔ UnknownStar"));
            reject(()=>Routes.Parse(atlas,"Jita ↔ Jita"));
            var nfm=atlas.Find("NFM-0V");var h5=atlas.Find("H-5GUI");
            Check(nfm.Tint==h5.Tint && nfm.FactionId==0 && atlas.Find("H-PA29").FactionId==500010 && nfm.Tint!=atlas.Find("H-PA29").Tint,"null-sec and NPC palette");
            Check(atlas.Find("Amarr").Tint!=atlas.Find("Dodixie").Tint && atlas.Find("Amarr").FactionId==500003,"empire colors");
            var bridgeData=Feed.Json("{\"type_id\":35841,\"solar_system_id\":30000230,\"name\":\"NFM-0V » H-5GUI - Sample\"}");
            Check(BridgeSource.FromStructure(atlas,bridgeData)=="NFM-0V ↔ H-5GUI","validated ESI Ansiblex endpoints");
            bridgeData["type_id"]=123;
            Check(BridgeSource.FromStructure(atlas,bridgeData)==null,"ignore other structures");
            var onlineRows=BridgeSource.ParseFeed(atlas,"from,to\nNFM-0V,H-5GUI\nH-5GUI,NFM-0V\n# sample");
            Check(onlineRows=="NFM-0V ↔ H-5GUI","CSV subscription normalizes and deduplicates both directions");
            Check(BridgeSource.ParseFeed(atlas,"1020000333444 NFM-0V » H-5GUI - Test")==onlineRows,"game export subscription");
            Check(BridgeSource.ParseFeed(atlas,"{\"bridges\":[{\"from\":30000230,\"to\":\"H-5GUI\"},{\"from\":\"Jita\",\"to\":\"Tama\",\"disabled\":true}]}")==onlineRows,"JSON subscription resolves names and IDs");
            foreach(string rejected in new[]{"","<html>login</html>","NFM-0V,H-5GUI\nFake,Jita","[]","[{\"from\":\"Jita\"}]","Jita,Jita"}){
                try{BridgeSource.ParseFeed(atlas,rejected);Check(false,"invalid subscription accepted");}catch(FormatException){passed++;}
            }
            foreach(string url in new[]{"http://example.org/list","file:///C:/sample.txt","https://user:pass@example.org","https://localhost/data"}){
                try{BridgeSource.ValidateUrl(url);Check(false,"unsafe subscription accepted");}catch(FormatException){passed++;}
            }
            Check(Tactical.Fresh(DateTime.UtcNow.AddMinutes(-1).Ticks,30)&&!Tactical.Fresh(DateTime.UtcNow.AddHours(-25).Ticks,1440),"bridge TTL");
            var mapResources=typeof(Universe).Assembly.GetManifestResourceNames();
            Check(mapResources.Contains("Regions.tsv") && mapResources.Contains("TacticalMaps.tsv") && !mapResources.Contains("Dotlan.tsv") && !mapResources.Contains("Projection.tsv"),"only new map resources embedded");
            var plottedSystems=atlas.Stars.Values.Where(a=>a.Plotted).ToArray();
            Check(plottedSystems.Length>5000 && plottedSystems.All(a=>a.HasTopology && Math.Abs(a.TopologyX)<=1 && Math.Abs(a.TopologyY)<=1),"every plotted system has normalized topology coordinates");
            foreach(var groupByRegion in plottedSystems.GroupBy(a=>a.Region))
                Check(groupByRegion.Select(a=>new System.Windows.Point(a.TopologyX,a.TopologyY)).Distinct().Count()==groupByRegion.Count(),"distinct regional positions: "+groupByRegion.Key);
            Check(Math.Abs(nfm.LightYears(h5)-8.61)<.01 && h5.LightYears(nfm)==nfm.LightYears(h5),"SDE 3D light years");
            Check(distances[atlas.Find("Perimeter").Id]==1 && distances[tama.Id]>1 && distances.Count>5000,"gate graph");
            var logs=new LogBook(atlas);
            var move=logs.Parse("\uFEFF[ 2026.12.15 01:02:17 ] EVE系统 > 频道更换为本地：吉他*","Test",null,true);
            Check(move.At==jita && move.Kind=="移动","Chinese channel");
            var move2=logs.Parse("[ 2026.12.15 01:03:17 ] EVE System > Channel changed to Local : Tama","Test",null,true);
            Check(move2.At==tama,"English channel");
            var alerts=logs.Parse("[ 2026.12.15 01:04:17 ] Scout > Tama 5 Test Pilot nv","Test",jita,false);
            Check(alerts.Kind=="危险" && alerts.At==tama,"intel system parsing");
            var now=DateTime.UtcNow;
            var obsoleteFrame=new ScreenFrame();var currentFrame=new ScreenFrame();
            Check(Tactical.ShouldPublishFrame(currentFrame,currentFrame) && !Tactical.ShouldPublishFrame(obsoleteFrame,currentFrame),
                "only the current OCR correction frame is publishable");
            Func<string,int,Signal> parseReport=(text,age)=>{
                var e=logs.Parse("[ 2026.12.15 01:05:00 ] Echo > "+text,"Client",null,false);
                e.Time=now.AddSeconds(-age);e.Channel="wc.Vale+Tr+Ge";return e;
            };
            var one=parseReport("Vex Marlow  T-ZWA1*",58);
            Check(Notable.Find("CHRiBBA")!="" && Notable.Find("Chribba II")=="" && Notable.Find("Bjornson Thellere")!="","notable exact character names");
            Check(Dashboard.ChannelTitle(new Signal{Pilot="Echo",KillReport=true})=="Echo：","KM reporter punctuation");
            BattleReportChecks(atlas);
            var burst280=Enumerable.Range(1,6).Select(i=>new Battle{Id=i,SystemId=tama.Id,ShipId=22456,Time=now.AddSeconds(-i),Value=200000000}).ToArray();
            Func<Battle[],BattleSummary> summarize=items=>BattleSummary.Create(tama,items,now,6);
            var br280=summarize(burst280);
            Check(br280.Title.Contains("6 艘") && br280.Detail.Contains("1.20 B") && br280.Primary.Contains("/related/"+tama.Id+"/") && Uri.UnescapeDataString(br280.Backup).Contains("\"id\":"+tama.Id),"two BR destinations and value");
            Check(summarize(burst280.Take(5).Concat(burst280.Take(1)).ToArray())==null,"duplicate KM cannot create BR");
            foreach(long id in new long[]{670,33328,35832,0,60244}){burst280[0].ShipId=id;Check(summarize(burst280)==null,"exclude non-ship "+id);}
            burst280[0].ShipId=22456;burst280[0].Npc=true;Check(summarize(burst280)==null,"exclude NPC battle");
            burst280[0].Npc=false;burst280[0].SystemId=jita.Id;Check(summarize(burst280)==null,"no cross-system battle");
            burst280[0].SystemId=tama.Id;burst280[0].Time=now.AddSeconds(-123);Check(summarize(burst280)==null,"BR time limit");
            foreach(var b in burst280)b.Time=now.AddSeconds(-601);
            Check(summarize(burst280)==null,"do not announce stale BR backlog");
            var link280=new EdgeItem(0,Cue.BattleReport,1,"","",primary:br280.Primary,backup:br280.Backup);
            Check(link280.Link!=null && link280.BackupLink!=null && new EdgeItem(0,Cue.BattleReport,1,"","",primary:"https://br.evetools.org.example.net").Link==null,"BR trusted hosts only");
            foreach(var suffix in new[]{" + DU"," du","＋DU","+Du"}){
                var leave=parseReport("Vex Marlow"+suffix,1);
                ChannelIntel.Context(leave,new[]{one}.ToList(),atlas);
                Check(leave.At==one.At && leave.Kind=="安全" && ChannelIntel.ClearState(leave)=="去向不明","DU exact pilot "+suffix+" "+leave.Summary);
                var gone=IntelFrame.Build(new[]{one,leave},now,75,true);
                Check(gone.Missing.Contains(one.At.Id) && !gone.Risk.Contains(one.At.Id),"DU starts quiet period");
            }
            var stray=parseReport("Vex DU",1);ChannelIntel.Context(stray,new[]{one}.ToList(),atlas);
            var coloredDu=new ScreenFrame();coloredDu.Rows.Add(new[]{new ScreenWord("Vex",LinkInk.Entity),new ScreenWord("Marlow",LinkInk.Entity),new ScreenWord("DU",LinkInk.Plain)});
            var duRaw=parseReport("Vex Marlow DU",1);
            var duView=coloredDu.Match(atlas,new[]{duRaw},new string[0])[duRaw];
            ChannelIntel.Context(duView,new[]{one}.ToList(),atlas);
            Check(duView.At==one.At && duView.Kind=="安全","amber pilot and white DU");
            var otherPilot=parseReport("T-ZWA1 Other Pilot nv",4);otherPilot.Channel="Other";
            var multiDu=IntelFrame.Build(new[]{one,otherPilot,duView},now,75,true);
            Check(multiDu.Risk.Contains(one.At.Id) && !multiDu.Missing.Contains(one.At.Id),"DU preserves unrelated threats across channels");
            Check(stray.At==null && stray.Kind!="安全","partial pilot never clears a system");
            var scout272=parseReport("4-HWWF Vex Marlow Helios",8);
            Check(parseReport("4-HWWF ALT",1).Targets.Length==0 && parseReport("4-HWWF Vex Marlow alt Hound",1).Targets.SequenceEqual(new[]{"Vex Marlow"}),"standalone alt is not a pilot");
            Check(parseReport("4-HWWF BaltickMan Hound",1).Targets.Single()=="BaltickMan","alt substring stays intact");
            Check(parseReport("alt DU",1).DuPilot==null,"alt DU cannot clear a pilot");
            var altRow=new Signal{Text="4-HWWF Vex Marlow alt",Time=now,Colored=true};
            ChannelIntel.Analyze(atlas,altRow,false,null,new string[0],"4-HWWF | alt",new[]{"Vex Marlow","Alt"},true);
            Check(altRow.Targets.SequenceEqual(new[]{"Vex Marlow"}),"alt excluded even if OCR marks it as linked");
            var distances272=atlas.Distances(scout272.At);
            Func<int,int,Signal> tackle272=(d,age)=>parseReport(atlas.Stars[distances272.First(k=>k.Value==d).Key].Name+" PilotTwo Sabre",age);
            Func<Signal[],IntelFrame> joint272=rows=>IntelFrame.Build(rows,now,75,true);
            foreach(int d in new[]{0,1,2,3,4}){
                var jointFrame=joint272(new[]{scout272,tackle272(d,3)});
                Check(jointFrame.Watches.Any(w=>w.Confirmed && w.Name=="Vex Marlow")== (d<=2),"covert pair gate distance "+d+" "+String.Join(";",jointFrame.Watches.Select(w=>w.Detail)));
            }
            Check(joint272(new[]{scout272,tackle272(1,Settings.DefaultRiskSeconds+7)}).Watches.Any(w=>w.Confirmed),"last second of ordinary alert still overlaps the scout");
            foreach(var invalid in new[]{tackle272(1,Settings.DefaultRiskSeconds+8),tackle272(2,-1),parseReport("4-HWWF no Sabre",1),parseReport("4-HWWF PilotTwo Onyx",2)})
                Check(!joint272(new[]{scout272,invalid}).Watches.Any(w=>w.Confirmed),"no invalid pair "+invalid.Text);
            var dictor272=tackle272(2,5);
            Check(!joint272(new[]{scout272,dictor272,parseReport(dictor272.At.Name+" clr",1)}).Watches.Any(w=>w.Confirmed),"clr ends pairing");
            Check(!joint272(new[]{parseReport("4-HWWF Hound Sabre",2)}).Watches.Any(),"no mixed anonymous pairing");
            var joined272=joint272(new[]{scout272,dictor272}).Watches;
            Check(joined272.Count==2 && joined272.All(w=>w.Rank==5 && w.Basis.Contains("联判")) && joined272.Single(w=>w.IsTackle).Name=="PilotTwo","joint watch keeps distinct roles");
            var identity272=new System.Collections.Generic.Dictionary<string,CovertRecord>{{"Vex Marlow",new CovertRecord{Rank=3}}};
            var normalA=parseReport("4-HWWF Vex Marlow Hurricane",4);
            var normalB=parseReport("4-HWWF Vex Marlow Drake",2);
            var reviewBatch=new System.Collections.Generic.List<Signal>{scout272,dictor272,normalA,normalA.Clone()};
            Check(IntelFrame.Build(reviewBatch,now,75,true,records:identity272).Watches.Any(w=>w.Name=="Vex Marlow"),"duplicate ordinary report counts once");
            reviewBatch.Add(normalB);
            var reviewed272=IntelFrame.Build(reviewBatch,now,75,true,records:identity272);
            Check(reviewed272.Watches.Count==0 && reviewed272.Risk.Contains(normalA.At.Id) && identity272["Vex Marlow"].Rank==3,"two independent reports restore ordinary risk without touching identity");
            reviewBatch.Add(parseReport("4-HWWF Vex Marlow Helios",1));
            Check(IntelFrame.Build(reviewBatch,now,75,true,records:identity272).Watches.Any(w=>w.Rank==5),"new covert hull reopens pairing");
            string hullPilot;
            foreach(string type in new[]{"Hound","Sabre","Onyx","Falcon","Rook","Crow"})
                Check(CovertRules.HullEvidence(parseReport("4-HWWF Vex Marlow "+type,1),out hullPilot)!=1,"protected hull "+type);
            var groupA=new Signal{At=scout272.At,Time=now.AddSeconds(-10),Kind="危险",Targets=new[]{"Vex Marlow","Test Two","Test Three"}};
            var groupB=groupA.Clone();groupB.Time=now.AddSeconds(-2);groupB.At=atlas.Find("YMJG-4");
            Check(joint272(new[]{groupA,groupB}).SquadRows.Count==2,"three repeated pilots within region");
            Check(joint272(new[]{groupA,groupA.Clone()}).SquadRows.Count==0,"duplicate log is not a squad");
            groupB.At=atlas.Find("Jita");Check(joint272(new[]{groupA,groupB}).SquadRows.Count==0,"no cross-region squad");
            var originReport=parseReport("H-5GUI* Bink Wang",18);
            var wentReport=parseReport("Bink Wang hound, went FH-",2);
            ChannelIntel.Context(wentReport,new[]{originReport}.ToList(),atlas);
            Check(wentReport.At==h5 && wentReport.Inferred && wentReport.Summary.Contains("前往 FH-TTC") && wentReport.Hull=="猎犬级" && wentReport.Targets.SequenceEqual(new[]{"Bink Wang"}),"went FH- is a direction, not an arrival or pilot");
            Check(IntelFrame.Build(new[]{originReport,wentReport},now,75,true).Watches.Count==0,"unmarked Hound remains ordinary pending verification");
            const string binkStats=@"{""type"":""characterID"",""id"":2114061886,""info"":{""name"":""Bink Wang""},""activityTags"":{""blops"":7},""cyno"":{""count"":2,""standard"":2,""covert"":0,""industrial"":0}}";
            var binkTags=Threat.ParseTags(binkStats,2114061886,"Bink Wang");
            Check(binkTags.Blops==7 && binkTags.Cyno==2 && binkTags.Rank==1,"Bink Wang independent zKB counters, firepower alone");
            Check(Threat.ParseTags(binkStats.Replace("count", "missing"),2114061886,"Bink Wang").White==2,"standard count is independent of aggregate including industrial");
            reject(()=>Threat.ParseTags(binkStats,2114061886,"went FH"));
            var hurricanes=parseReport("3A1P-N BaltickMan +16 hurricanes",1);
            Check(hurricanes.At==atlas.Find("3A1P-N") && hurricanes.Hull=="暴风级" && hurricanes.Targets.SequenceEqual(new[]{"BaltickMan"}) && hurricanes.Quantity=="+16" && hurricanes.Crowd,"plural hurricanes is a hull, not a second hostile pilot");
            foreach(string hullCase in new[]{"HURRICANES=暴风级","Hurricane Fleet Issues=暴风级舰队型","Helios=太阳神级","Proteus=海神级","Deimos=戴默斯级","Helioses=太阳神级","harpies=女妖级","feroxes=猛鲑级","Ospreys=鱼鹰级"}){
                var parts=hullCase.Split('=');var parsed=parseReport("3A1P-N BaltickMan +16 "+parts[0],1);
                Check(parsed.Hull==parts[1] && parsed.Targets.SequenceEqual(new[]{"BaltickMan"}),"preserve exact name before plural: "+parts[0]);
            }
            Check(parseReport("3A1P-N HurricanesX +16",1).Hull=="" && parseReport("3A1P-N The Hurricanes +16",1).Hull=="","do not stem inside names");
            Check(parseReport("3A1P-N no hounds no prospects",1).WatchReason=="","negated plural hulls do not trigger scouts");
            Check(parseReport("T-ZWA1* +10 nv",1).Crowd && !parseReport("T-ZWA1* +9 nv",1).Crowd,"deep red threshold");
            foreach(string value in new[]{"10", "2000", "-20", "+500 km", "+12:30", "500 ISK", "-3人", "+20 M ISK", "+3+", "2000人民币", "第20名", "+3.5", "12:30+", "x500 km", "10+ ISK", "AX3", "3x4"}){
                var ignored=parseReport("T-ZWA1* "+value+" nv",1);
                Check(ignored.Quantity=="" && !ignored.Crowd,"non-headcount: "+value);
            }
            foreach(string value in new[]{"x3","X3","x 3","×3","3x","3×","3个","3艘"}){
                var counted=parseReport("T-ZWA1* "+value+" nv",1);
                Check(counted.Quantity=="3" && !counted.Crowd && counted.Targets.Length==0,"headcount, not pilot: "+value);
            }
            foreach(string value in new[]{"x20","20个","20艘"}){
                var group=parseReport("T-ZWA1* "+value+" nv",1);
                Check(group.Quantity=="20" && group.Crowd,"explicit crowd: "+value);
            }
            Check(parseReport("T-ZWA1* +5艘 nv",1).Quantity=="+5","ship unit preserves a signed increase");
            var tenPlus=parseReport("T-ZWA1* 10+ nv",1);
            Check(parseReport("T-ZWA1* 10+",1).Kind=="危险" && parseReport("T-ZWA1* x3",1).Kind=="危险","marked counts suffice without nv");
            var multiplierReport=parseReport("Jita x3 Kira Vale nv",1);
            Check(multiplierReport.At==jita && multiplierReport.Quantity=="3","multiplier before a pilot surname that is also a system");
            Check(tenPlus.Quantity=="10+" && tenPlus.Crowd && parseReport("T-ZWA1* 10＋ nv",1).Quantity=="10+","postfix plus reaches crowd threshold");
            Check(parseReport("T-ZWA1* +3 nv",1).Quantity=="+3" && parseReport("T-ZWA1* 42 x3 nv",1).Quantity=="3","prefix plus and multiplier after incidental number");
            var largeFleet=parseReport("T-ZWA1* 2000人 nv",1);
            Check(largeFleet.Quantity=="2000" && largeFleet.Crowd && largeFleet.Summary.Contains("2000人"),"explicit four-digit headcount");
            var countSite=new SoundSite("T-ZWA1",1);
            countSite.AddReport(parseReport("T-ZWA1* 2000 nv",1));
            Check(countSite.Count==1 && parseReport("T-ZWA1* 2000",1).Kind!="危险","bare numbers cannot inflate an alarm or create a threat alone");
            countSite.AddReport(tenPlus);
            Check(countSite.Count==10,"postfix plus contributes its lower bound to audio headcount");
            countSite.AddReport(parseReport("T-ZWA1* 12名敌对",1));
            Check(countSite.Count==12,"explicit pilot unit contributes to audio headcount");
            Check(parseReport("T-ZWA1* 42 ＋12 nv",1).Quantity=="+12" && parseReport("T-ZWA1* 7 人 nv",1).Quantity=="7","ignore incidental numbers before a real headcount");
            report.Incomplete=false;
            Check(parseReport(report.Message,1).Quantity=="5","copied report round-trips an absolute count");
            Check(parseReport("T-ZWA1*  Vex Marlow  Redeemer",1).HighValue && parseReport("T-ZWA1*  帕拉丁级",1).HighValue &&
                !parseReport("T-ZWA1*  Vex Marlow Sabre",1).HighValue,"valuable reported hulls only");
            Check(Ships.Name(33697)=="掘金者级" && Ships.Description(33697).Contains("掘金者") && Ships.Name(0)==null,"embedded Chinese ship catalog");
            Check(parseReport("T-ZWA1* Vex Marlow Vexor Navy Issue",0).Hull=="狂怒者级海军型","longest ship first translated to Chinese");
            Check(parseReport("T-ZWA1* Vex Marlow  掘金者级",0).Hull=="掘金者级","SDE Chinese ship name");
            foreach(var keyword in new[]{"dropper","投子","隐投","掘金","prospect","Prospect作战探针","combat scanner probes","战斗探针","blops"}){
                var suspect=parseReport("T-ZWA1*  Vex Marlow  "+keyword,0);
                var watched=IntelFrame.Build(new[]{suspect},now,75,true).Watches;
                Check(suspect.WatchReason!="" && (suspect.Hull=="掘金者级"?watched.Count==1 && watched[0].Name=="Vex Marlow":watched.Count==0),"distinguish explicit hull from unsupported claim "+keyword);
            }
            foreach(string keyword in new[]{"秃鹰","秃鹰级","太阳神","太阳神级","咒逐","猎豹","猎犬","纳美西斯","净化","蝎尾怪","安抚者","克雷默斯","凯帝斯","收藏家","九头蛇","侧进蛇","Buzzard","Helios","Anathema","Cheetah","Nemesis","Manticore","Hound","Purifier","Chremoas","Caedes","Pacifier","Virtuoso","Hydra","Sidewinder","隐轰","隐形特勤舰","covert ops","covops","stealth bomber","bombers"}){
                var intel=parseReport("T-ZWA1*  Vex Marlow  "+keyword,0);
                Check(intel.Hull!="" && intel.WatchReason!="" && intel.Targets.Single()=="Vex Marlow" && !intel.HighValue,"scout tag "+keyword);
            }
            foreach(string negative in new[]{"不是秃鹰","没有隐轰","not a Helios","no bombers","Heron","Rifter","Houndish"})
                Check(parseReport("T-ZWA1*  Vex Marlow  "+negative,0).WatchReason=="","avoid scout false alarm "+negative);
            var tagged=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase){"vex marlow"};
            var manual=IntelFrame.Build(new[]{one},now,75,true,150,600,tagged);
            Check(manual.Watches.Single().Manual && !manual.Watches.Single().HasCovertHistory && one.WatchReason=="","manual watch is not historical evidence");
            var fleet=parseReport("T-ZWA1* 2 Alpha, Bravo  Buzzard",1);
            tagged.Add("Bravo");
            Check(IntelFrame.Build(new[]{fleet},now,75,true,150,600,tagged).Watches.Single().Name=="Bravo","manual watch respects a single marked fleet member");
            Check(!IntelFrame.Build(new[]{one,parseReport("T-ZWA1 clr",0)},now,75,true,150,600,tagged).Watches.Any() && tagged.Contains("Vex Marlow"),"clr clears last location not saved tag");
            Check(!IntelFrame.Build(new[]{one},now.AddSeconds(600),75,true,150,600,tagged).Risk.Any(),"expired manual position");
            var linkedName=parseReport("T-ZWA1* Kira Vale dropper",8);
            Check(linkedName.At==one.At && linkedName.Targets.Single()=="Kira Vale","linked system resolves pilot surname");
            var note=parseReport("Vex Marlow dropper",20);
            Check(IntelFrame.Build(new[]{note},now,75,true).Watches.Count==0 &&
                IntelFrame.Build(new[]{note,parseReport("T-ZWA1* Vex Marlow",0)},now,75,true).Watches.Count==0,
                "unlocated claim alone does not establish identity");
            var suspectReport=parseReport("T-ZWA1* Vex Marlow Prospect作战探针",100);
            var again=parseReport("C-FP70* Vex Marlow nv",8);
            var latestWatch=IntelFrame.Build(new[]{suspectReport,again},now,45,true);
            Check(latestWatch.Watches.Single().Latest.At==again.At && latestWatch.Watches[0].Evidence.Hull=="掘金者级" &&
                !latestWatch.Risk.Contains(suspectReport.At.Id),"watch transfer and evidence");
            Check(IntelFrame.Build(new[]{suspectReport,again},now.AddSeconds(500),45,true).Watches.Count==0,"unconfirmed sightings do not renew suspicion");
            Check(IntelFrame.Build(new[]{suspectReport,again,parseReport("C-FP70 clr",0)},now,45,true).Watches.Count==0,"clr releases watch");
            var probeReport=parseReport("4-HWWF combat probes",0);
            Check(probeReport.Targets.Length==0 && probeReport.Hull=="" && IntelFrame.Build(new[]{probeReport},now,45,true).Watches.Count==0,"probe report not a Probe ship or author");
            Check(IntelFrame.Build(new[]{probeReport},now.AddSeconds(150),45,true).Watches.Count==0,"anonymous watch expires as ordinary alert");
            Check(parseReport("4-HWWF Vex Marlow not a dropper",0).WatchReason=="" && parseReport("4-HWWF 不是隐投",0).WatchReason=="","negation");
            Check(IntelFrame.Build(new[]{parseReport("4-HWWF 2 Alpha, Bravo dropper",0)},now,45,true).Watches.Count==0,"no blanket attribution");
            Check(IntelFrame.Build(new[]{parseReport("4-HWWF Prospect?",0),parseReport("4-HWWF kill: Prospect",0)},now,45,true).Watches.Count==0,"questions and kill links are not watches");
            var followup=parseReport("投子",40);ChannelIntel.Context(followup,new[]{one}.ToList());
            Check(followup.At==one.At && followup.Targets.SequenceEqual(one.Targets) && followup.Inferred,"related follow-up");
            var oldDanger=parseReport("T-ZWA1* Vex Marlow nv",179);
            Check(IntelFrame.Build(new[]{oldDanger},now,75,true).Strength[one.At.Id]<.01 &&
                !IntelFrame.Build(new[]{oldDanger},now.AddSeconds(1),75,true).Risk.Any(),"comet fades then expires without clr");
            Check(IntelFrame.Build(new[]{oldDanger,one},now,75,true).Strength[one.At.Id]>.5,"renew by new report");
            var two=parseReport("C-FP70*  Vex Marlow  Sabre",28);
            var three=parseReport("ZA0L-U*  Vex Marlow  Sabre",3);
            Check(one.Targets.Single()=="Vex Marlow" && two.Targets.Single()==one.Targets.Single() && two.Hull=="剑齿虎级","linked names before and after systems with Chinese ship");
            // #8: Follow-up with only "pilot + ship" from another reporter attaches to the active system.
            var pilotShipFollow=parseReport("Vex Marlow Sabre",10);pilotShipFollow.Pilot="SecondScout";
            ChannelIntel.Context(pilotShipFollow,new[]{one}.ToList());
            Check(pilotShipFollow.At==one.At && pilotShipFollow.Inferred && pilotShipFollow.Kind=="危险" && pilotShipFollow.Hull=="剑齿虎级","pilot+ship follow-up inferred across reporters");
            // #11: New accurate ID replaces old inaccurate/ambiguous ID; already-identified spaced ID is never overwritten.
            var oldBroken=parseReport("T-ZWA1* 2 Vex Marlow Kira Vale nv",30);
            var newFixed=parseReport("T-ZWA1* Vex Marlow Sabre",5);
            var fixedFrame=IntelFrame.Build(new[]{oldBroken,newFixed},now,75,true);
            Check(fixedFrame.ActiveReports[one.At.Id].Targets.Single()=="Vex Marlow" && fixedFrame.ActiveReports[one.At.Id].Hull=="剑齿虎级","new accurate ID replaces old ambiguous entry");
            var firstSpaced=parseReport("T-ZWA1* Vex Marlow nv",25);
            var secondNoisy=parseReport("T-ZWA1* Vex Sabre",4);
            var lockedFrame=IntelFrame.Build(new[]{firstSpaced,secondNoisy},now,75,true);
            Check(lockedFrame.ActiveReports[one.At.Id].Targets.Single()=="Vex Marlow" && lockedFrame.ActiveReports[one.At.Id].Hull=="剑齿虎级","already-identified spaced ID preserved on second report");
            // #14: Confirmed shuttle gets low-priority bubble; subsequent other hull restores normal priority.
            var shuttleRep=parseReport("T-ZWA1* Vex Marlow Caldari Shuttle",20);
            var shuttleFrame=IntelFrame.Build(new[]{shuttleRep},now,75,true);
            Check(shuttleRep.IsShuttle && shuttleFrame.Shuttles.Contains(one.At.Id) && shuttleFrame.LowPriority.Contains(one.At.Id),"confirmed shuttle is low priority");
            var upgradedHull=parseReport("T-ZWA1* Vex Marlow Sabre",2);
            var restoredFrame=IntelFrame.Build(new[]{shuttleRep,upgradedHull},now,75,true);
            Check(!restoredFrame.Shuttles.Contains(one.At.Id) && !restoredFrame.LowPriority.Contains(one.At.Id),"subsequent other hull restores normal priority");
            var trip=new[]{one,two,three};
            var singleTrip=IntelFrame.Build(new[]{parseReport("T-ZWA1* +1 Vex Marlow nv",58),two},now,75,true);
            Check(singleTrip.Tracks.Count==1 && !singleTrip.Risk.Contains(one.At.Id),"+1 preserves single pilot tracking");
            var plotted=IntelFrame.Build(trip,now,75,true);
            Check(plotted.Tracks.Single().Stops.SequenceEqual(trip) && plotted.Bubbles.Single()==three && plotted.Risk.SetEquals(new[]{three.At.Id}),"latest pilot location with three stops");
            Check(IntelFrame.Build(trip,now,75,false).Tracks.Count==0,"disable motion");
            Check(IntelFrame.Build(trip,now.AddSeconds(72),75,true).Bubbles.Count==0 && IntelFrame.Build(trip,now.AddSeconds(72),75,true).Risk.Contains(three.At.Id),"timed bubbles leave risk marker");
            Check(IntelFrame.Build(trip,now.AddMinutes(16),75,true).Risk.Count==0,"stale reports expire");
            var clrReport=parseReport("ZA0L-U* clr",1);
            var cleared=IntelFrame.Build(trip.Concat(new[]{clrReport}),now,75,true);
            Check(cleared.Tracks.Count==0 && cleared.Risk.Count==0 && cleared.Missing.Contains(three.At.Id) && cleared.Bubbles.Single().Kind=="离开本地" && cleared.Bubbles.Single().Summary=="离开本地" && cleared.Bubbles.Single().PendingClear,"clr marks departure during the three-minute quiet period");
            Check(IntelFrame.Build(new[]{parseReport("ZA0L-U* safe",1)},now,75,true).Bubbles.Single().Kind=="去向不明","non-clr status retains its own label");
            foreach(string clearWord in new[]{"clear","已清","清空"})
                Check(IntelFrame.Build(new[]{parseReport("ZA0L-U* "+clearWord,1)},now,75,true).Bubbles.Single().Kind=="离开本地","clear synonym: "+clearWord);
            var inferredClear=parseReport("CLR!",1);
            ChannelIntel.Context(inferredClear,new[]{three}.ToList());
            Check(inferredClear.Inferred && inferredClear.At==three.At && inferredClear.Summary.Contains("离开本地"),"standalone CLR follows the same reporter's previous location");
            var safeAfter3Min=IntelFrame.Build(trip.Concat(new[]{clrReport}),now.AddSeconds(180),75,true);
            Check(safeAfter3Min.Missing.Count==0 && safeAfter3Min.SafeConfirmed.ContainsKey(three.At.Id) && safeAfter3Min.Bubbles.Single().Kind=="安全" && safeAfter3Min.Bubbles.Single().Summary=="星系安全","3 minutes quiet after clr confirms system safe");
            var resumedAfterClr=IntelFrame.Build(trip.Concat(new[]{clrReport,parseReport("ZA0L-U* Vex Marlow nv",0)}),now.AddSeconds(5),75,true);
            Check(resumedAfterClr.Missing.Count==0 && resumedAfterClr.Risk.Contains(three.At.Id),"new intel cancels missing state");
            Check(IntelFrame.Build(new[]{one,parseReport("C-FP70*  Drifter Two",2)},now,75,true).Tracks.Count==0,"reporter not a target");
            Check(IntelFrame.Build(new[]{one,parseReport("Jita Vex Marlow nv",1)},now,75,true).Tracks.Count==0,"non-adjacent not joined");
            Check(IntelFrame.Build(new[]{parseReport("T-ZWA1  Vex Marlow",200),three},now,75,true).Tracks.Count==0,"gap resets trail");
            Check(parseReport("T-ZWA1 clr?",0).Kind=="询问" && parseReport("T-ZWA1 not clear",0).Kind=="危险","questions and negative clears");
            Check(parseReport("主赏金池：120 万  T-ZWA1*",0).Kind=="发言" && parseReport("频道置顶信息：范例 T-ZWA1 clr",0).At==null,"ignore topic and bounty");
            Check(parseReport("T-ZWA1* kill: Test Pilot (Sabre)",0).Kind=="战报","kill links not live threats");
            Check(parseReport("T-ZWA1 to C-FP70",0).At==null && parseReport("5+ nv",0).At==null,"do not guess missing or ambiguous systems");
            var mixedNames=parseReport("NFM-0V 5 Vex Marlow Kira Vale nv",1);
            Check(mixedNames.Summary.Contains("Vex Marlow Kira Vale") && mixedNames.Targets.Length==0,"ambiguous names remain visible without speculative links");
            Check(parseReport("T-ZWA1* Kill: Example (Sabre) CLR",0).Kind=="安全","explicit clear following kill");
            var stale=trip.Concat(new[]{parseReport("ZA0L-U*  Vex Marlow",0)});
            Check(IntelFrame.Build(stale,now.AddSeconds(73),75,true).Tracks.Count==0,"stationary reports do not extend stale motion");
            var camp=parseReport("4-HWWF* 5+ gate camp nv",0);
            Check(camp.Quantity=="5+" && camp.Targets.Length==0 && camp.Summary.Contains("堵门"),"postfix headcount retains gate camp without adding a pilot");
            Check(parseReport("NFM-0V +33",0).Quantity=="+33" && parseReport("NFM-0V 500KM",0).Quantity=="","count vs range");
            Check(parseReport("戴默斯级*  Vex Marlow  T-ZWA1*",0).Targets.Single()=="Vex Marlow","localized ship name");
            var extraShip=parseReport("苍鹭级*",32);
            ChannelIntel.Context(extraShip,trip.Take(1).ToList());
            Check(extraShip.At==one.At && extraShip.Inferred && extraShip.Hull=="苍鹭级","hull followup inferred");
            var unrelated=parseReport("clr",20);unrelated.Pilot="Other";
            ChannelIntel.Context(unrelated,trip.Take(1).ToList());
            Check(unrelated.At==null,"unrelated clear not applied");
            var cfg=Settings.Parse("{\"Version\":2}");
            Check(ChannelIntel.Terms(cfg.EffectiveChannels()).SequenceEqual(new[]{"wc.Vale","wc.Dek"}) && cfg.BubbleSeconds==90 && cfg.RiskSeconds==180 && cfg.TrackReports,"default intel rules");
            Check(Settings.Parse(codec.Serialize(new Settings{ChannelKeys="wc.Vale"})).EffectiveChannels()=="wc.Vale" &&
                Settings.Parse(codec.Serialize(new Settings{IntelChannel="Fleet"})).EffectiveChannels()=="Fleet","explicit single channel and legacy selection take precedence");
            var moved=Settings.Parse(codec.Serialize(new Settings{Version=3,BubbleSeconds=75,RiskSeconds=150}));
            Check(moved.BubbleSeconds==90 && moved.RiskSeconds==180,"upgrade old intel defaults");
            moved.BubbleSeconds=75;moved.RiskSeconds=150;
            var restoredTimes=Settings.Parse(codec.Serialize(moved));
            Check(restoredTimes.BubbleSeconds==75 && restoredTimes.RiskSeconds==150,"legacy durations may be explicitly selected again");
            var customTimes=Settings.Parse(codec.Serialize(new Settings{Version=3,BubbleSeconds=48,RiskSeconds=192}));
            Check(customTimes.BubbleSeconds==48 && customTimes.RiskSeconds==192,"keep custom durations");
            cfg.ChannelKeys="";Check(cfg.EffectiveChannels()=="","explicit opt out");
            var rulesPath=Path.Combine("check","intel-logs");
            Directory.CreateDirectory(rulesPath);
            string synthetic="[ 2026.12.15 01:02:03 ] Scout > NFM-0V*  Vex Marlow nv\r\n[ 2026.12.15 01:02:15 ] Scout > MY-T2P  4+  gate camp\r\n[ 2026.12.15 01:02:20 ] Scout > NFM-0V clr\r\n";
            foreach(string file in new[]{"wc.Vale+Tr+Ge_20261215_010200_111.txt","wc.Vale+Tr+Ge_20261215_010200_222.txt","Other_20261215_010200_333.txt"})
                File.WriteAllText(Path.Combine(rulesPath,file),synthetic,System.Text.Encoding.Unicode);
            var matching=new LogBook(atlas);
            matching.Update(rulesPath,"wc.vale，警报");
            Check(matching.Intel.Count==3 && matching.Intel.All(r=>r.Channel=="wc.Vale+Tr+Ge"),"partial channel keyword and multiple clients deduplicated");
            matching.Update(rulesPath,"wc.Vale","CAMP,诱导");
            Check(matching.Intel.Count==2 && matching.Intel.Any(e=>e.Kind=="安全"),"body filter reapplied, clears preserved");
            matching.Update(rulesPath,"unrelated");
            Check(matching.Intel.Count==0 && matching.Events.Count==0,"changing channel clears stale reports");
            var localPath=Path.Combine("check","sample-logs");
            Directory.CreateDirectory(localPath);
            var sampleFile=Path.Combine(localPath,"本地_20261215_010217_0001.txt");
            File.WriteAllText(sampleFile,"  Listener: Test\r\n\uFEFF[ 2026.12.15 01:02:17 ] EVE系统 > 频道更换为本地：吉他*\r\n[ 2026.12.15 01:03:00 ] Test > ",System.Text.Encoding.Unicode);
            logs.Update(localPath,"");
            Check(logs.Positions.Count==1 && logs.Positions[0].At==jita && logs.Events.Count==1,"streaming partial record");
            Check(WindowGuard.PilotFromTitle("EVE - Test Pilot")=="Test Pilot" && WindowGuard.PilotFromTitle("EVE")=="" && WindowGuard.PilotFromTitle("Other - Test")=="","only EVE pilot titles");
            var moving=new[]{new Signal{Pilot="Test Two",Time=now,At=tama},new Signal{Pilot="Test",Time=now.AddSeconds(-10),At=jita}};
            Check(Tactical.PositionFor(moving,"test",now)==jita && Tactical.PositionFor(moving,"TEST TWO",now)==tama && Tactical.PositionFor(moving,"Tes",now)==null,"focus matches pilot exactly, not most recent log or prefix");
            Check(Tactical.PositionFor(moving,"Test",now.AddDays(2))==null,"reject stale client log position");
            File.AppendAllText(sampleFile,"Tama clear\r\n",System.Text.Encoding.Unicode);
            logs.Update(localPath,"");logs.Update(localPath,"");
            Check(logs.Events.Count==2 && logs.Events.First().Kind=="安全","incremental log deduplication");
            var sampleKill=Battle.Parse("{\"killmail_id\":10,\"sequence_id\":50,\"esi\":{\"killmail_time\":\"2026-12-15T00:03:04Z\",\"solar_system_id\":30000142,\"victim\":{\"ship_type_id\":585}},\"zkb\":{\"totalValue\":75000000,\"npc\":false,\"attackerCount\":3}}");
            Check(sampleKill.Link=="https://zkillboard.com/kill/10/" && sampleKill.Amount.Contains("75"),"r2z2");
            if(File.Exists("check/kill.json")){
                var actual=Battle.Parse(File.ReadAllText("check/kill.json"));
                Check(actual.Id>0 && actual.Seq>0 && atlas.Stars.ContainsKey(actual.SystemId),"real zKB payload");
            }
            Check(Feed.Backoff(1)>=6 && Feed.Backoff(4)>Feed.Backoff(1),"R2Z2 backoff");
            if(live){
                var root=Path.Combine("check","feed-test");
                Directory.CreateDirectory(root);
                string seed=Path.Combine(root,"r2z2.position");
                if(!File.Exists(seed) && File.Exists("check/kill.json")){
                    var start=Battle.Parse(File.ReadAllText("check/kill.json"));
                    File.WriteAllText(seed,(start.Seq+1)+" "+DateTimeOffset.UtcNow.ToUnixTimeSeconds()+" 0 0");
                }
                var streamed=new System.Collections.Generic.List<Battle>();
                using(var quit=new System.Threading.CancellationTokenSource(TimeSpan.FromSeconds(48))){
                    try{
                        Feed.Run(b=>{streamed.Add(b);if(streamed.Count==2)quit.Cancel();},
                            msg=>Console.WriteLine("Feed: "+msg),quit.Token,root).GetAwaiter().GetResult();
                    }catch(OperationCanceledException){}
                }
                Check(streamed.Count==2 && streamed[1].Seq==streamed[0].Seq+1,"live sequential feed");
                var kb=streamed[0];
                Check(File.ReadAllText(seed).StartsWith((streamed[1].Seq+1)+" "),"resume position");
                var types=Feed.ShipNames(new[]{kb.ShipId},System.Threading.CancellationToken.None).GetAwaiter().GetResult();
                Check(types.ContainsKey(kb.ShipId),"live type name");
                Console.WriteLine("Live feed tested: "+kb.Link+" / "+types[kb.ShipId]);
            }
            tactical.Window.Width=1618;tactical.Window.Height=960;
            Func<Tuple<string,string>> distanceHud=()=>board.Main.Get<Border>("Plot").Tag as Tuple<string,string>;
            Check(distanceHud().Item2=="未定位","unknown origin is not displayed as zero");
            move.Time=DateTime.UtcNow.AddMinutes(-4);alerts.Time=DateTime.UtcNow.AddMinutes(-2);
            tactical.ChooseHome(new System.Collections.Generic.List<Signal>{move},false);
            Check(tactical.Chart.Projecting && tactical.Chart.Home==jita && tactical.Chart.Selected.Name=="4-HWWF","asynchronous position retains default umbrella");
            var expectedLy=jita.LightYears(tactical.Chart.Selected).ToString("0.00",System.Globalization.CultureInfo.InvariantCulture)+" 光年";
            tactical.Chart.Pointed(jita);Check(distanceHud().Item2==expectedLy,"pinned distance ignores hover and uses home not rally");tactical.Chart.Pointed(null);
            board.Main.Get<Button>("Locate").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(!tactical.Chart.Projecting && tactical.Chart.Selected==jita,"return to home from 4-H");
            Check(distanceHud().Item2=="0.00 光年","selected origin has zero distance");
            tactical.ShowLog(new System.Collections.Generic.List<Signal>{alerts,move},"模拟频道 布局测试");
            var shipLabels=new[]{"Rifter","Caracal","Venture","Capsule","Ishtar","Drake","Merlin","Manticore","Condor","Moa","Jackdaw"};
            int counter=0;
            var hubVale=atlas.Find("4-HWWF");var hubTribute=atlas.Find("W6VP-Y");var hubGem=atlas.Find("FDZ4-A");
            var branchStar=atlas.Stars.Values.First(a=>a.Region=="血脉" && a.Plotted);
            var fadeStar=atlas.Stars.Values.First(a=>a.Region=="斐德" && a.Plotted);
            Func<Star,int> kbGroup=s=>tactical.KbGroupOf(new Battle{SystemId=s.Id});
            Check(StarChart.CorePanelIds().Where(id=>atlas.Stars[id].IsLowSec).Count(id=>kbGroup(atlas.Stars[id])==0)==11,"core zKB covers 11 lowsec approaches");
            Check(StarChart.CorePanelIds(true).Count(id=>atlas.Stars[id].IsLowSec && kbGroup(atlas.Stars[id])==0)==19 && kbGroup(atlas.Find("Horkkisen"))==0,"core includes the ring low-sec systems without duplicates");
            Check(kbGroup(atlas.Find("Saranen"))==2 && kbGroup(atlas.Find("Mantenault"))==2 && kbGroup(jita)==-1,"west lowsec gate neighbours only");
            foreach(var star in new[]{hubVale,hubTribute,hubGem,jita,tama,atlas.Find("Amarr")}){
                var testKill=new Battle{Id=100+counter,Time=DateTime.UtcNow.AddSeconds(-counter*10),SystemId=star.Id,Attackers=3+counter,
                    Value=(counter+1)*44620000,Ship=shipLabels[counter%shipLabels.Length]};
                tactical.Add(testKill);tactical.Add(testKill);counter++;
            }
            tactical.PaintFeed(true);
            var feed=tactical.Window.Get<ListBox>("Battles");
            var visible=feed.Items.Cast<KillRow>().ToArray();
            Check(visible.Length==3 && visible.All(r=>new[]{"静寂谷","特布特","对舞之域"}.Contains(atlas.Stars[r.Kill.SystemId].Region)) && visible.Select(r=>r.Kill.Id).Distinct().Count()==visible.Length,"default zKB tab shows Vale+Tribute+Geminate with deduplicated IDs");
            Check(visible.Any(r=>r.RegionTag=="谷") && visible.Any(r=>r.RegionTag=="特") && visible.Any(r=>r.RegionTag=="对"),"zKB rows carry short region tags for all 3 core regions");
            Check((string)board.Main.Get<Button>("Locate").Content=="我的位置","Locate button restored to 我的位置");
            // #3: Outer tabs show red dots on unseen kills and clear them when visited; burst >=5 triggers special sound.
            var dotNorth=board.Main.Get<System.Windows.Shapes.Ellipse>("KbDotNorth");
            var dotWest=board.Main.Get<System.Windows.Shapes.Ellipse>("KbDotWest");
            Check(dotNorth.Visibility==Visibility.Collapsed && dotWest.Visibility==Visibility.Collapsed,"outer dots start hidden");
            tactical.Add(new Battle{Id=201,Time=DateTime.UtcNow,SystemId=branchStar.Id,ShipId=585,Attackers=2});
            Check(dotNorth.Visibility==Visibility.Visible && board.BurstCuesPlayed==0,"unseen North kill shows red dot without burst alarm");
            Check(board.Main.Get<System.Windows.Shapes.Ellipse>("MapDotNorth").Visibility==Visibility.Collapsed,"north map has no unread dot");
            board.Main.Get<Button>("KbTabNorth").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(dotNorth.Visibility==Visibility.Collapsed && feed.Items.Count==1 && ((KillRow)feed.Items[0]).Place==branchStar.Name,"visiting North tab clears red dot and shows Branch kill");
            for(int k=0;k<5;k++)tactical.Add(new Battle{Id=300+k,Time=DateTime.UtcNow.AddSeconds(-k*5),SystemId=fadeStar.Id,ShipId=585,Attackers=4,Npc=false});
            Check(dotWest.Visibility==Visibility.Visible && board.BurstCuesPlayed==1,"5 PvP kills in West outer group shows red dot and plays burst cue");
            Check(board.Main.Get<System.Windows.Shapes.Ellipse>("MapDotWest").Visibility==Visibility.Collapsed,"west map has no unread dot");
            board.Main.Get<Button>("KbTabWest").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(dotWest.Visibility==Visibility.Collapsed && feed.Items.Count==5,"visiting West tab clears red dot");
            Check(!board.History.Any(e=>e.Cause=="BR 战报") && board.History.Any(e=>e.Body.Contains(fadeStar.Name+" × 5")),"five trigger traceable group surge but not BR");
            tactical.Add(new Battle{Id=305,Time=DateTime.UtcNow,SystemId=fadeStar.Id,ShipId=585,Attackers=4});
            board.Main.Get<Button>("KbTabCore").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Render(tactical.Window,"map");
            Action<string> nav=key=>board.Main.Get<Button>(key).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            nav("All");Render(tactical.Window,"universe");
            var chart=tactical.Chart;
            var anchorAt=chart.Project(jita);double oldZoom=chart.Zoom;
            chart.Scale(1.22,anchorAt);
            Check((chart.Project(jita)-anchorAt).Length<.00001 && chart.Zoom>oldZoom,"cursor anchored zoom");
            chart.Scale(100000);Check(chart.Zoom<=1250,"zoom bounded");
            chart.Scale(.000001);Check(chart.Zoom>=2,"zoom out bounded");
            settings.FeedBridges="Tama ↔ Jita\nJita ↔ Tama";
            settings.FeedUpdated=DateTime.UtcNow.Ticks;
            settings.UseBridges=true;tactical.RebuildRoutes();
            Check(chart.Links.Count==1&&tactical.Network.Distance[tama.Id]==1,"reverse subscription routes merge into one active route");
            settings.FeedUpdated=DateTime.UtcNow.AddHours(-25).Ticks;tactical.RebuildRoutes();
            Check(chart.Links.Count==0&&tactical.Network.Distance[tama.Id]==distances[tama.Id],"expired online data removed from pathfinding");
            string testList=Path.Combine("check","personal-test.txt");
            File.WriteAllText(testList,"jita tama\nTama Jita");
            tactical.LoadPersonal(testList);tactical.RebuildRoutes();
            Check(chart.Links.Count==1 && tactical.Network.Distance[tama.Id]==1,"load personal list and merge reverse lines");
            File.WriteAllText(testList,"Jita UnknownSystem");
            Check(tactical.LoadPersonal(testList).Contains("读取失败"),"reject broken personal list");
            tactical.RebuildRoutes();
            Check(chart.Links.Count==1,"preserve last valid personal list on failed reload");
            settings.Bridges="Jita ↔ Tama";settings.UseBridges=true;tactical.RebuildRoutes();
            Check(chart.Links.Count==1,"manual and private routes deduplicated");
            File.WriteAllText(testList,"");tactical.LoadPersonal(testList);
            settings.Bridges="";tactical.RebuildRoutes();
            Check(chart.Links.Count==0,"empty file clears personal list");
            settings.Bridges="Jita ↔ Tama";settings.UseBridges=false;tactical.RebuildRoutes();
            foreach(var term in new[]{"ansi","ANSIBLEX","跳桥"}){
                var atBridge=parseReport("Tama* Sabre "+term,1);
                Check(atBridge.Targets.Length==0 && atBridge.BridgeHint(chart.BridgeEndpoints)=="跳桥可能被堵","bridge terms are not pilot names: "+term);
                Check(parseReport("Tama* Hound "+term,1).BridgeHint(chart.BridgeEndpoints)=="跳桥","bridge mention alone is not a blockade: "+term);
            }
            foreach(var hullName in new[]{"轻拦","dictors","interdictor","Flycatcher","Heretic","Eris","Sabres"})
                Check(parseReport("Jita* "+hullName,1).BridgeHint(chart.BridgeEndpoints)=="跳桥可能被堵","light interdictor at either endpoint: "+hullName);
            foreach(var noCamp in new[]{"H-5GUI* Sabre","Tama* Onyx","Tama* no Sabre","Tama* clr","Tama* heavy interdictor"})
                Check(parseReport(noCamp,1).BridgeHint(chart.BridgeEndpoints)!="跳桥可能被堵","no bridge false positive: "+noCamp);
            var campReport=parseReport("Tama* Sabre ansi",1);
            tactical.ShowLog(new[]{campReport}.ToList(),"Test");
            Check(chart.Links.Count==0 && board.Main.Get<ListBox>("ChannelLog").Items.Cast<Signal>().Single().Brief.Contains("跳桥可能被堵"),"channel warning independent of route setting");
            settings.Bridges="";tactical.RebuildRoutes();
            Check(!board.Main.Get<ListBox>("ChannelLog").Items.Cast<Signal>().Single().Brief.Contains("可能被堵"),"route removal clears warning without rewriting source");
            settings.Bridges="Jita ↔ Tama";settings.UseBridges=true;tactical.RebuildRoutes();
            tactical.ShowLog(new[]{parseReport("Tama* Vex Marlow nv",1)}.ToList(),"Test");
            Check(tactical.NearestJumps==distances[tama.Id] && tactical.OutboundJumps("Tama")==1 && distances[tama.Id]>1,"bridge helps outbound only");
            var dual=board.Main.Get<CheckBox>("ShowOutbound");
            Check(dual.IsChecked==false && tactical.AlertDistance("Tama",distances[tama.Id])=="距我"+distances[tama.Id]+"跳","inbound only by default");
            dual.IsChecked=true;dual.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(Settings.Parse(codec.Serialize(settings)).ShowOutbound && board.Main.Get<ListBox>("ChannelLog").Items.Cast<Signal>().Single().JumpBadge=="距我"+distances[tama.Id]+"跳 / 我到1跳","enable and save both distances");
            var intelList=board.Main.Get<ListBox>("ChannelLog");
            var intelRow=(Grid)intelList.ItemTemplate.LoadContent();
            Check(intelRow.ColumnDefinitions.Take(4).All(c=>c.Width.IsAbsolute),"time, channel, system and region use stable columns across reports");
            var intelSignal=(Signal)intelList.Items[0];
            Check(intelRow.ColumnDefinitions.Count==6 && intelRow.ColumnDefinitions[4].Width.IsStar && intelRow.ColumnDefinitions[5].Width.IsAuto && !intelSignal.RowHint.Contains("距我") && !intelSignal.RowHint.Contains("我到") && intelSignal.Explanation.Contains(intelSignal.JumpBadge),"channel row and tooltip omit hops while other alerts retain both");
            settings.UseBridges=false;tactical.RebuildRoutes();
            Check(tactical.Network.Distance[tama.Id]==distances[tama.Id] && tactical.OutboundJumps("Tama")==1 && tactical.NearestJumps==distances[tama.Id],"navigation toggle never changes alert distances");
            settings.UseBridges=true;tactical.RebuildRoutes();
            dual.IsChecked=false;dual.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            settings.SoundJumps=Math.Max(settings.SoundJumps,distances[tama.Id]);
            var livePolicy=new SoundPolicy();
            Func<long,Notice> ring=ms=>{
                var notice=livePolicy.Next(settings,board.ActiveSounds(),ms);
                if(notice!=null)livePolicy.Played(notice,ms);
                return notice;
            };
            var firstReport=parseReport("Tama* Vex Marlow nv",9);
            tactical.ShowLog(new[]{firstReport}.ToList(),"Test");
            Check(firstReport.Jumps==distances[tama.Id] && firstReport.JumpBadge=="距我"+distances[tama.Id]+"跳","channel intel stamped with gate distance");
            Check(ring(0).Cue==Cue.Initial,"parsed pilot starts short cue");
            var followUp=parseReport("Sabre",7);
            ChannelIntel.Context(followUp,new[]{firstReport}.ToList());
            tactical.ShowLog(new[]{firstReport,followUp}.ToList(),"Test");
            Check(ring(2000).Cue==Cue.Details,"follow-up hull without repeated system triggers details");
            tactical.ShowLog(new[]{parseReport("Tama* +4 nv",5)}.ToList(),"Test");
            Check(ring(4000)==null && ring(7000).Cause=="人数增加","5s cooldown defers same-type Details then plays count growth");
            tactical.ShowLog(new[]{parseReport("Tama* Vex Marlow Helios",3)}.ToList(),"Test");
            Check(ring(8000).Cue==Cue.Suspected,"parsed scout triggers distinct cue");
            chart.Intel.Watches.Single().Tags=cyno;
            chart.Intel.Watches.Single().Rank=cyno.Rank;
            Check(cyno.Black==12 && cyno.Rank==3 && ring(9000).Cue==Cue.Confirmed && ring(10000)==null,"covert-only confirmation rings once");
            var clrTama=parseReport("Tama* clr",1);
            tactical.ShowLog(new[]{clrTama}.ToList(),"Test");
            Check(!board.ActiveSounds().Any() && chart.Intel.Missing.Contains(tama.Id),"clear stops danger cues immediately");
            var departure=board.Main.Get<ListBox>("ChannelLog").Items.Cast<Signal>().Single();
            Check(departure.Kind=="离开本地" && departure.Summary==chart.Intel.Bubbles.Single().Summary && clrTama.Kind=="安全","list and bubble agree without mutating the source clear");
            int clearsBefore=board.ClearCuesPlayed;
            // Leave time for earlier audio to finish, before the 50s spike fixtures.
            tactical.UpdateOverlay(now.AddSeconds(118),29000);
            Check(board.ClearCuesPlayed==clearsBefore,"no early clear sound");
            tactical.UpdateOverlay(now.AddSeconds(121),30000);
            tactical.UpdateOverlay(now.AddSeconds(122),31000);
            Check(board.ClearCuesPlayed==clearsBefore+1,"single all-clear chime after quiet departure");
            var retry=clrTama.Clone();retry.Time=now.AddSeconds(200);
            tactical.ShowLog(new[]{retry}.ToList(),"Test");
            var nearby=atlas.Stars[tama.Gates.First()];
            foreach(int s in new[]{224,226,230})tactical.NoteAreaWarning(nearby,now.AddSeconds(s));
            tactical.UpdateOverlay(now.AddSeconds(320),40000);
            Check(board.ClearCuesPlayed==clearsBefore+1 && chart.Intel.MissingReports[tama.Id].SafeAt==now.AddSeconds(410) &&
                board.Main.Get<ListBox>("ChannelLog").Items.Cast<Signal>().Single().PendingClear,"nearby alerts hold list, map and audio together");
            settings.ExcludedMuteAll=true;settings.ExcludedSystems.Add("Tama");
            tactical.UpdateOverlay(now.AddSeconds(410),42000);
            Check(chart.Intel.SafeConfirmed.ContainsKey(tama.Id) && board.ClearCuesPlayed==clearsBefore+1,"excluded all-mute suppresses the all-clear cue");
            settings.ExcludedSystems.Remove("Tama");settings.ExcludedMuteAll=false;
            tactical.ShowLog(new[]{firstReport}.ToList(),"Test");
            Check(ring(13000)==null,"rapid return does not reset quota");
            var history=board.PrepareHistory();
            Check(history.Title=="VIT 事件记录" && history.Get<TextBlock>("HistoryEmpty").Text=="暂无事件" && board.Main.Get<Button>("HistoryToggle").ToolTip.ToString()=="事件记录","event window and sidebar naming");
            Check(board.History.Any(x=>x.Cause.StartsWith("战报激增")) && board.History.Any(x=>x.Cause=="解除警报") && board.History.Count(x=>x.Cause=="BR 战报")==1,"history recorded burst, single BR and all-clear cues");
            var historyCount=board.History.Count;
            var tamaEntry=board.History.First(e=>e.Place=="Tama" && e.Body.Contains(firstReport.Text));
            settings.ChannelSound=false;
            board.RecordSiteEvents(board.ActiveSounds(true));
            board.RecordSiteEvents(board.ActiveSounds(true));
            Check(board.History.Count==historyCount && history.Get<TextBlock>("Count").Text==historyCount+" 条","one event for repeated muted frames");
            Render(history,"events");
            var historyHome=chart.Home;
            Check(board.SelectHistory(tamaEntry) && chart.Selected==tama && chart.Home==historyHome && !chart.Projecting,"history locates system without moving player");
            Check(board.SelectHistory(tamaEntry) && !board.SelectHistory(new SoundEntry{Place="Jita"}) && !board.SelectHistory(new SoundEntry{Place="Tama / Jita",HasSystem=true}) && chart.Selected==tama,"repeat history activation, ignore region and channel names");
            string darkTint=board.History[0].Tint;
            var previousTheme=settings.Theme;
            board.ApplyTheme("mist",false);history.Width=history.MinWidth;
            Render(history,"events-light");
            Check(darkTint!=board.History[0].Tint && history.Get<Button>("HistoryTime").ActualWidth>0,"event window switches palette at minimum width");
            board.ApplyTheme(previousTheme,false);
            history.Get<Button>("ClearHistory").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            board.RecordSiteEvents(board.ActiveSounds(true));
            settings.ChannelSound=true;
            Check(board.History.Count==0,"history starts empty after clear");
            board.RecordSound(3,1,false,"首次");
            var stamp=new DateTime(2026,12,15,21,44,38,DateTimeKind.Utc);
            board.History.First().Time=stamp;
            Check(board.History.First().Clock==stamp.ToLocalTime().ToString("HH:mm:ss") && history.Get<Button>("HistoryTime").Content.ToString().Contains("本地"),"history defaults to system time");
            history.Get<Button>("HistoryTime").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(board.History.First().Clock=="21:44:38" && board.Main.Get<TextBlock>("Clock").Text.StartsWith("UTC") && !settings.LocalTime,"UTC updates recorded events and main clock");
            board.Main.Get<Button>("TimeMode").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(new Signal{Time=stamp}.ShortTime==stamp.ToLocalTime().ToString("HH:mm") && settings.LocalTime,"main clock restores local display for intel");
            Check(board.History.First().Place=="Tama" && board.History.First().Level=="紧急","channel sound history snapshots route and tier");
            for(int i=0;i<202;i++)board.RecordSound(3,1,false,"重复");
            Check(board.History.Count==200 && board.History.Last().Cause=="重复","sound history cap");
            history.Get<Button>("ClearHistory").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(board.History.Count==0,"clear sound history");
            Check(tactical.AppendBridge("","吉他","Amarr")=="Jita ↔ Amarr","accept two normalized endpoints");
            foreach(string destination in new[]{"","Jita","DoesNotExist","Tama"}){
                try{tactical.AppendBridge("Tama ↔ Jita","Jita",destination);Check(false,"bad or duplicate endpoint accepted");}
                catch(FormatException){passed++;}
            }
            chart.Pointed(tama);
            Check(board.Main.Get<TextBlock>("RouteLine").Text.Contains("跳桥") && chart.Route.Count==2,"hover shows bridge route");
            chart.Pointed(null);settings.UseBridges=false;tactical.RebuildRoutes();
            Check(tactical.Network.Distance[tama.Id]==distances[tama.Id],"toggle restores gate distances");
            Check(tactical.NearestJumps==distances[tama.Id],"channel sound follows active routing");
            tactical.ShowLog(new[]{parseReport("Jita* 1 nv",1),parseReport("Tama* 2 nv",1)}.ToList(),"Test");
            Check(tactical.NearestJumps==0,"closest report wins");
            tactical.ShowLog(new[]{parseReport("Jita* 1 nv",2),parseReport("Jita* clr",1)}.ToList(),"Test");
            Check(tactical.NearestJumps==-1&&settings.RangeTone(tactical.NearestJumps)==0,"clear mutes channel alarm");
            // The XAML name and preference retain their legacy keys.
            nav("Fit");Check(chart.Regional && !chart.Topology && board.Main.Get<TextBlock>("DotlanLabel").Text=="星门拓扑","enter regional 2D via merged tab");
            nav("Dotlan");Check(chart.Topology && chart.Regional && settings.Dotlan && board.Main.Get<TextBlock>("DotlanLabel").Text=="2D 布局","toggle regional topology via icon button");
            tactical.Select(nfm,true);nav("SetRally");
            Check(chart.Rally==nfm && !chart.Reach.Contains(h5.Id) && chart.Reach.Count>10 && chart.Reach.All(id=>atlas.Stars[id].LightYears(nfm)<=6),"3D range overlay");
            Render(board.Main,"range");
            Check(plottedSystems.Where(a=>a.Region==nfm.Region).All(a=>
                Math.Abs(chart.Project(a).X-(chart.ActualWidth/2+a.TopologyX*(chart.ActualWidth-108)/2))<.001 &&
                Math.Abs(chart.Project(a).Y-(chart.ActualHeight/2-5+a.TopologyY*(chart.ActualHeight-89)/2))<.001),"regional topology maps directly to the viewport without relaxation");
            int shortRange=chart.Reach.Count;
            nav("BlopsRange");
            Check(chart.Reach.Count>shortRange&&chart.Reach.SetEquals(atlas.Stars.Values.Where(a=>a.Plotted&&a!=nfm&&!a.IsTriglavian&&a.LightYears(nfm)<=8).Select(a=>a.Id)),"8 ly 3D membership excludes Triglavian");
            Check(Settings.Parse(codec.Serialize(settings)).RangeLy==8,"8 ly choice persists");
            nav("TitanRange");
            Check(chart.Reach.Count==shortRange&&settings.RangeLy==6,"back to 6 ly");
            var oldHome=chart.Home;var hub=atlas.Find("4-HWWF");
            nav("Projection");Render(board.Main,"projection");
            Check(board.Main.Get<Button>("Dotlan").Visibility==Visibility.Collapsed,"fixed distance rings have no coordinate switch");
            Action<int> checkPanelToggle=panel=>{
                var selected=chart.Selected;var route=chart.Route.ToArray();var reach=chart.Reach.ToArray();
                var slots=chart.ActiveSlots.ToArray();
                Check(board.Main.Get<Button>("Dotlan").Visibility==Visibility.Visible && chart.Topology,"projection layout switch visible "+panel);
                nav("Dotlan");

                Check(chart.Projecting && chart.RegionCluster==panel && !chart.Topology && settings.Dotlan && (panel==2?!settings.WestTopology && settings.NorthTopology:!settings.NorthTopology && settings.WestTopology) && chart.Selected==selected &&
                    route.SequenceEqual(chart.Route) && chart.Reach.SetEquals(reach) && chart.ActiveSlots.Count==slots.Length &&
                    slots.Any(p=>chart.ActiveSlots[p.Key]!=p.Value),"official panel retains map, route and selection "+panel);
                nav("Dotlan");
                Check(chart.Topology && settings.Dotlan && settings.WestTopology && settings.NorthTopology && slots.All(p=>chart.ActiveSlots[p.Key]==p.Value),"restore exact diagram "+panel);
            };
            Check(chart.Projecting&&chart.Rally==hub&&chart.Home==oldHome&&settings.Rally==nfm.Name && settings.RangeLy==6,"fixed projection independent of manual rally and current location");
            var projected=atlas.Stars.Values.Where(chart.InProjection).ToArray();
            var nalvula=atlas.Find("Nalvula");var wirashoda=atlas.Find("Wirashoda");
            Check(jita.DisplayName=="吉他" && atlas.Find("Horkkisen").DisplayName=="霍尔吉森" && nalvula.DisplayName=="纳瓦拉" && wirashoda.DisplayName=="维拉希达" && hub.DisplayName=="4-HWWF","highsec, lowsec and Triglavian systems display Chinese names while nullsec keeps code names");
            Check(projected.Length==200 && chart.TriglavianCount==10 && chart.InProjection(nalvula) && chart.InProjection(wirashoda) && !chart.Reach.Contains(nalvula.Id) && !chart.Reach.Contains(wirashoda.Id),"4-H umbrella keeps 10 Triglavian stars visible but excluded from jump reach");
            Check(chart.IsUnclickable(nalvula) && chart.IsUnclickable(wirashoda) && !chart.IsUnclickable(hub),"Triglavian stars are non-clickable in 4-H umbrella");
            chart.Pointed(nalvula);
            Check(board.Main.Get<TextBlock>("RouteLine").Text.Contains("纳瓦拉") && board.Main.Get<TextBlock>("RouteLine").Text.Contains("不可诱导跳入") && chart.Route.Count==0,"hovering Triglavian star responds with unjumpable notice and no route");
            chart.Pointed(null);
            Check(chart.Reach.SetEquals(atlas.Stars.Values.Where(a=>a.Plotted&&a!=hub&&!a.IsTriglavian&&a.LightYears(hub)<=8).Select(a=>a.Id)),"projection jump reach matches CCP distances minus Triglavian");
            Check(projected.Select(chart.Project).Distinct().Count()==projected.Length,"unique ring layout positions");
            tactical.ShowLog(new[]{parseReport("4-HWWF* 3 nv",2)}.ToList(),"Test");Render(board.Main,"umbrella-alert");
            Check(chart.CloseButtons.Count>0,"umbrella shows live intel");
            var situation=board.Main.Get<StackPanel>("SituationStrip");
            var plot=board.Main.Get<Border>("Plot");
            var mapTabs=new[]{"Fit","Projection","UmbrellaIslands","MapNorth","MapWest","All"}.Select(k=>board.Main.Get<Button>(k)).ToArray();
            Check(mapTabs.All(b=>b.ActualWidth>0 && b.TranslatePoint(new System.Windows.Point(),situation).Y<0) && situation.TranslatePoint(new System.Windows.Point(),plot).Y<0,"six maps above live situation above chart");
            var dangerLabel=situation.Children.OfType<StackPanel>().First().Children.OfType<TextBlock>().Last();
            Check(dangerLabel.Text=="1 系","hostile metric reports systems, not pilot count");
            situation.Children.OfType<Button>().Last().RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var reviewDrawer=board.Main.Get<Border>("ReviewPanel");
            Render(board.Main,"review-drawer");
            Check(reviewDrawer.Visibility==Visibility.Visible && reviewDrawer.ActualHeight>200 && !settings.AutoCovertReview,"queue opens opt-in settings without enabling review");
            reviewDrawer.Visibility=Visibility.Collapsed;
            Action<string> switchLayer=key=>{
                var box=board.Main.Get<CheckBox>(key);box.IsChecked=box.IsChecked!=true;
                box.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            };
            switchLayer("FocusLabels");switchLayer("ShowBubbles");Render(board.Main,"umbrella-quiet");
            Check(chart.FocusLabels && chart.CloseButtons.Count==0 && chart.Risk.Contains(hub.Id),"suppress cards without clearing risk");
            switchLayer("FocusLabels");switchLayer("ShowBubbles");
            chart.Scale(1.25);nav("CenterUmbrella");Render(board.Main,"umbrella-reset");
            Check(chart.Zoom==1 && chart.CloseButtons.Count>0 && chart.Projecting,"restore cards after recenter");
            var otherRegion=projected.First(a=>a.Region!=hub.Region&&chart.Reach.Contains(a.Id));
            chart.Chosen(otherRegion);
            Check(chart.Projecting && chart.Selected==otherRegion && chart.Rally==hub && chart.Home==oldHome,"click across region retains projection");
            Check(chart.CancelAt(chart.Project(hub)) && chart.Selected==null && chart.Route.Count==0 && distanceHud()==null && chart.Rally==hub && !board.Main.Get<Button>("CopyRoute").IsEnabled,"right click clears pin without changing projection or rally");
            chart.Chosen(otherRegion);
            nav("All");
            nav("Locate");Check(!chart.Regional && chart.Selected==oldHome && distanceHud().Item2=="0.00 光年","locate keeps universe view");
            Check(!chart.Projecting && !chart.Regional && chart.Rally==nfm && chart.Reach.Count==shortRange,"restore saved 6 ly after universe");
            nav("Projection");
            nav("UmbrellaIslands");Render(board.Main,"umbrella-islands");
            Check(board.Main.Get<Button>("Dotlan").Visibility==Visibility.Collapsed,"single umbrella island layout");
            var islandProjected=atlas.Stars.Values.Where(chart.InProjection).ToArray();
            Check(chart.InClusterView && chart.RegionCluster==3 && islandProjected.Length==267 && islandProjected.Count(a=>a.IsLowSec)==11 &&
                atlas.Stars.Values.Where(a=>new[]{"静寂谷","特布特","对舞之域"}.Contains(a.Region)).All(chart.InProjection),"three complete regions plus nearby lowsec");
            var positions=islandProjected.Select(chart.Project).ToArray();
            Check(chart.CancelAt(chart.Project(hub)) && distanceHud()==null && chart.InClusterView,"card right-click clears fixed distance in place");
            chart.Home=hub;nav("Locate");
            Check(chart.InClusterView && chart.Selected==hub && distanceHud().Item2=="0.00 光年","locate within cluster keeps layout");
            chart.Home=oldHome;chart.Chosen(hub);
            Check(positions.Distinct().Count()==267 && positions.All(p=>p.X>0 && p.X<chart.ActualWidth && p.Y>0 && p.Y<chart.ActualHeight),"island nodes are distinct and on canvas");
            Check(board.Main.Get<Button>("ScreenLogButton").ActualWidth==34 && board.Main.Get<TextBlock>("ScreenStatus").Visibility==Visibility.Collapsed,"rail and opt-in log status");
            nav("LookupTab");Render(board.Main,"islands-drawer");
            var searchBox=board.Main.Get<TextBox>("SystemSearch");var modeButton=board.Main.Get<Button>("Projection");
            var bounds=searchBox.TransformToAncestor((FrameworkElement)board.Main.Content).TransformBounds(new Rect(searchBox.RenderSize));
            var mapBounds=modeButton.TransformToAncestor((FrameworkElement)board.Main.Content).TransformBounds(new Rect(modeButton.RenderSize));
            Check(bounds.Width>=86 && bounds.Left>mapBounds.Right && Math.Abs(bounds.Top+bounds.Height/2-mapBounds.Top-mapBounds.Height/2)<2 &&
                bounds.Bottom<=situation.TranslatePoint(new System.Windows.Point(),(FrameworkElement)board.Main.Content).Y,"drawer keeps full-size search next to map tabs above tactical metrics");
            nav("LookupTab");
            nav("UmbrellaIslands");
            Check(chart.RegionCluster==3 && chart.Zoom==1,"refit full three-region diagram");
            nav("Projection");
            Check(chart.Projecting && chart.RegionCluster==0 && atlas.Stars.Values.Count(chart.InProjection)==200,"toggle back to concentric umbrella rings");
            // 2.4.3: North (Branch+Tenal+Venal) and West (Fade+Deklein+Pure Blind) cluster star-chart tabs + zKB fast/slow rules.
            Check(board.Main.WindowStyle==WindowStyle.None && board.Main.Get<Button>("WinMin")!=null && board.Main.Get<Button>("WinMax")!=null && board.Main.Get<Button>("WinClose")!=null,"frameless window with top-right min/max/close controls");
            Check(tactical.IsFastKbGroup(0) && !tactical.IsFastKbGroup(1) && !tactical.IsFastKbGroup(2),"zKB default: core fast, both outer tabs slow");
            nav("MapNorth");Render(board.Main,"cluster-north");
            checkPanelToggle(1);
            var northProjected=atlas.Stars.Values.Where(chart.InProjection).ToArray();
            Check(chart.InClusterView && chart.RegionCluster==1 && northProjected.Length==257 &&
                northProjected.All(a=>new[]{"血脉","特纳","维纳尔"}.Contains(a.Region)),"MapNorth renders Branch+Tenal+Venal 257-system gate islands");
            Check(northProjected.Select(chart.Project).Distinct().Count()==257,"unique northern gate-island positions");
            Check(tactical.IsFastKbGroup(0) && tactical.IsFastKbGroup(1) && !tactical.IsFastKbGroup(2),"zKB North selected: core & North fast, West slow");
            nav("MapWest");Render(board.Main,"cluster-west");
            checkPanelToggle(2);
            var westProjected=atlas.Stars.Values.Where(chart.InProjection).ToArray();
            Check(chart.InClusterView && chart.RegionCluster==2 && westProjected.Length==180 &&
                westProjected.All(a=>new[]{"斐德","德克廉","黑渊"}.Contains(a.Region)),"MapWest renders Fade+Deklein+Pure Blind 180-system gate islands");
            Check(westProjected.Select(chart.Project).Distinct().Count()==180,"unique western gate-island positions");
            Check(tactical.IsFastKbGroup(0) && !tactical.IsFastKbGroup(1) && tactical.IsFastKbGroup(2),"zKB West selected: core & West fast, North slow");
            nav("Projection");
            Check(!tactical.IsFastKbGroup(1) && !tactical.IsFastKbGroup(2) && board.Main.Get<TextBlock>("FeedRegion").Text.StartsWith("静寂谷"),"return to umbrella restores Vale feed");
            nav("Projection");
            Check(chart.Projecting && chart.RegionCluster==0,"reselect ring to refit");
            nav("Fit");
            Check(!chart.Projecting&&chart.Topology&&chart.Rally==nfm && chart.Reach.Count==shortRange,"toggle back to previous regional layout");
            var nearbyButton=board.Main.Get<Button>("Nearby");
            Check(nearbyButton.Visibility==Visibility.Collapsed,"no nearby action in regional view");
            nav("All");double closeZoom=chart.Zoom;nav("UniverseFit");double universeZoom=chart.Zoom;
            Check(closeZoom>universeZoom && plottedSystems.All(a=>new Rect(chart.RenderSize).Contains(chart.Project(a))),"open nearby, fit the complete world");nav("Nearby");
            Check(nearbyButton.Visibility==Visibility.Visible && chart.Zoom>universeZoom && !chart.Regional && !chart.Projecting,"nearby zoom stays in universe");
            nav("All");Check(chart.Zoom==closeZoom,"universe reopens on neighbourhood");nav("Fit");
            // 2.4.3: Set-location defaults to last focused star and ESI login tracking is temporarily disabled.
            Check(typeof(Place).GetField("ProtectedRefresh")==null && typeof(Settings).GetField("BridgePilot")==null,"account credentials removed from runtime model");
            tactical.Select(tama,false);
            Check(board.DefaultLocationSystem(new Place())=="Tama","set-location defaults to last focused star");
            var locWin=UI.Read<Window>("Location.xaml");
            Check(locWin.FindName("Connect")==null && locWin.FindName("Client")==null,"Location dialog removes ESI controls");
            // 2.4.3: Horkkisen (霍尔吉森) special activity tracking (departing, headcount increase, zKB, local spike).
            var horkNow=DateTime.UtcNow;
            var horkBase=new Signal{Time=horkNow.AddSeconds(-40),Channel="wc.Vale",Pilot="ScoutA",Text="霍尔吉森 12人 blops forming"};
            ChannelIntel.Analyze(atlas,horkBase,false,null,new[]{"unrelated"});
            Check(horkBase.SpecialWatch && horkBase.Kind=="危险" && horkBase.At!=null && horkBase.At.Id==ChannelIntel.HorkkisenId && horkBase.SpecialTag.Contains("加人"),"Horkkisen forming bypasses keyword filter and flags special watch");
            var horkMore=new Signal{Time=horkNow.AddSeconds(-15),Channel="wc.Vale",Pilot="ScoutB",Text="霍尔吉森 19人"};
            ChannelIntel.Analyze(atlas,horkMore,false,null,new[]{"unrelated"});
            ChannelIntel.ReconcileWithHistory(horkMore,new[]{horkBase}.ToList());
            Check(horkMore.SpecialWatch && horkMore.SpecialTag.Contains("加人") && horkMore.SpecialTag.Contains("+7"),"Horkkisen headcount delta flags +7 increase");
            var horkOut=new Signal{Time=horkNow.AddSeconds(-5),Channel="wc.Vale",Pilot="ScoutC",Text="Horkkisen blops fleet undocking moving to 4-HWWF"};
            ChannelIntel.Analyze(atlas,horkOut,false,null,new[]{"unrelated"});
            Check(horkOut.SpecialWatch && horkOut.At.Id==ChannelIntel.HorkkisenId && horkOut.SpecialTag.Contains("出发"),"Horkkisen departure with destination still tracked as Horkkisen departing");
            tactical.Select(atlas.Stars.Values.First(a=>a.Region=="波赫文" && a.Plotted),true);
            Check(chart.Topology && chart.Regional,"Pochven has a complete regional topology");
            tactical.Select(nfm,true);
            nav("Dotlan");Check(!settings.Dotlan && !chart.Topology && chart.Regional,"toggle back to 2D via icon button");
            var showRange=board.Main.Get<CheckBox>("Range");showRange.IsChecked=false;
            showRange.RaiseEvent(new RoutedEventArgs(CheckBox.ClickEvent));
            Check(chart.Reach.Count==0 && chart.Rally==null,"turn range off");
            tactical.Select(atlas.Find("Amarr"),true);
            Check(tactical.Chart.Hits.ContainsKey(atlas.Find("Amarr").Id),"selected map region displays its recent kill dot");
            tactical.Select(atlas.Find("NFM-0V"),true);
            Check(!tactical.Chart.Hits.ContainsKey(nfm.Id),"no hits in empty system");
            tactical.Add(new Battle{Id=9001,SystemId=nfm.Id,ShipId=33697,Time=DateTime.UtcNow,Alliance="Example"});
            tactical.Add(new Battle{Id=9002,SystemId=atlas.Find("T-ZWA1").Id,ShipId=33697,Time=DateTime.UtcNow.AddMinutes(-3),Alliance="Old"});
            tactical.PaintFeed(true);
            Check(((KillRow)feed.Items[0]).Type=="掘金者级" && chart.Losses.First(l=>l.At==nfm).Hull=="掘金者级" && !chart.Losses.Any(l=>l.At==atlas.Find("T-ZWA1")) && chart.Intel.Watches.Count==0,"local zKB Chinese ship lookup and separate loss bubble");
            Check(chart.Hits.ContainsKey(nfm.Id) && !chart.Hits.ContainsKey(atlas.Find("T-ZWA1").Id),"#7 kill red dot retained for 2 minutes only");
            chart.ExpireKills(DateTime.UtcNow.AddSeconds(Settings.DefaultBubbleSeconds+1));
            Check(chart.Losses.Count==0 && chart.Hits[nfm.Id]==1,"loss bubble independent of 2-minute hit dot");
            foreach(int beaconId in new[]{60244,92183})tactical.Add(new Battle{Id=beaconId,SystemId=h5.Id,ShipId=beaconId,Time=DateTime.UtcNow});
            tactical.PaintFeed(true);
            Check(!chart.Hits.ContainsKey(h5.Id) && !chart.Losses.Any(k=>k.At==h5) && !chart.Newest.Contains(h5.Id),"both analysis beacons feed only");
            tactical.ShowLog(new[]{parseReport("NFM-0V* Vex Marlow  Helios",1),parseReport("H-5GUI* +10 Paladin nv",3)}.ToList(),"Test");
            Render(board.Main,"links");
            var watchHelp=chart.Intel.Watches.First(w=>w.Name=="Vex Marlow");
            var savedTags=watchHelp.Tags;
            watchHelp.Tags=new Threat.ActivityTags{Blops=2};chart.InvalidateVisual();
            Render(board.Main,"blops-help");
            var markRect=chart.HistoryMarks.Single().Item1;
            var helpPoint=new System.Windows.Point(markRect.X+10,markRect.Y+10);
            Check(chart.HistoryAt(helpPoint).Contains("90 天") && chart.HistoryAt(helpPoint).Contains("攻击方") && chart.CloseAt(helpPoint)==null && chart.PilotAt(helpPoint)==null,"BLOPS hover isolated from pilot and close");
            Check(board.Main.Get<Button>("TestConfirmed").ToolTip as string==PilotWatch.HistoryHelp,"preview button explains historical evidence");
            watchHelp.Tags=savedTags;chart.InvalidateVisual();Render(board.Main,"links");
            Check(chart.HistoryMarks.Count==0,"history hover removed for suspected pilot");
            var link=chart.PilotLinks.First(k=>k.Item2=="Vex Marlow");
            Check(chart.PilotAt(new System.Windows.Point(link.Item1.Left+1,link.Item1.Top+1))=="Vex Marlow" && chart.PilotAt(new System.Windows.Point(1,1))==null,"bubble name bounds");
            Check(chart.Intel.Crowds.Contains(h5.Id) && chart.Intel.Valuable.Contains(h5.Id),"simultaneous high value and large group");
            Check(chart.TagButtons.Count(k=>k.Item2=="Vex Marlow")==3 && chart.TagMenuButtons.Count(k=>k.Item2=="Vex Marlow")==1,"three pilot identity toggles and one menu rendered");
            var mark=chart.MarkButtons.Single(k=>k.Item2=="Vex Marlow");
            var hit=new System.Windows.Point(mark.Item1.Left+3,mark.Item1.Top+3);
            Check(chart.MarkAt(hit)=="Vex Marlow" && chart.TagAt(hit).Item2==PilotTag.Dropper && chart.PilotAt(hit)==null,"tag hit area separate from zKB");
            var focused=chart.Intel.Watches.Single().Latest;
            var dismiss=chart.CloseButtons.Single(c=>c.Item2==focused.BubbleKey);
            var crossPoint=new System.Windows.Point(dismiss.Item1.Left+12,dismiss.Item1.Top+12);
            Check(chart.CloseAt(crossPoint)==focused.BubbleKey && chart.PilotAt(crossPoint)==null && chart.MarkAt(crossPoint)==null,"close control isolated");
            int beforeClose=tactical.NearestJumps;
            chart.DismissBubble(focused.BubbleKey);chart.DismissBubble("kb/9001");
            tactical.PaintFeed(true);Render(board.Main,"closed");
            var battleList=board.Main.Get<ListBox>("Battles");
            var renderedRows=battleList.ItemsSource;
            tactical.PaintFeed();
            Check(Object.ReferenceEquals(renderedRows,battleList.ItemsSource),"unchanged feed keeps the bound collection");
            tactical.PaintFeed(true);
            Check(!Object.ReferenceEquals(renderedRows,battleList.ItemsSource),"forced feed refresh rebuilds rows");
            Check(!chart.CloseButtons.Any(c=>c.Item2==focused.BubbleKey||c.Item2=="kb/9001") && chart.PilotLinks.Count==0 && chart.Intel.Watches.Count==1 && chart.Risk.Contains(nfm.Id)&&tactical.NearestJumps==beforeClose&&chart.Hits[nfm.Id]==1,"hide across feed refresh without clearing risk, range, watch or kill");
            var newer=parseReport("NFM-0V* Vex Marlow  Helios",0);
            tactical.ShowLog(new[]{newer}.ToList(),"Test");Render(board.Main,"fresh-bubble");
            Check(chart.CloseButtons.Any(c=>c.Item2==newer.BubbleKey)&&chart.PilotLinks.Any(c=>c.Item2=="Vex Marlow"),"new observation restores bubble");
            chart.ToggleDropper("Vex Marlow");
            Check(chart.Intel.Watches.Single().Manual && settings.MarkedDroppers.Single()=="Vex Marlow" && chart.GetTag("Vex Marlow")==PilotTag.Dropper,"bubble mark persists");
            tactical.ShowLog(new[]{parseReport("NFM-0V* Vex Marlow nv",1)}.ToList(),"Test");
            Check(chart.Intel.Watches.Single().Manual&&chart.Intel.Watches.Single().Latest.At==nfm,"new report uses persistent tag");
            chart.SetPilotTag("Vex Marlow",PilotTag.Solo);
            Check(chart.GetTag("Vex Marlow")== (PilotTag.Dropper|PilotTag.Solo) && settings.MarkedDroppers.Single()=="Vex Marlow","solo does not evict dropper");
            chart.SetPilotTag("Vex Marlow",PilotTag.Gang);
            chart.SetPilotTag("Vex Marlow",PilotTag.Whaler);
            chart.SetPilotTag("Vex Marlow",PilotTag.Bucket);
            chart.SetPilotTag("Vex Marlow",PilotTag.Harmless);
            chart.SetPilotTag("Vex Marlow",PilotTag.GateCamper);
            var combined=PilotTag.Dropper|PilotTag.Solo|PilotTag.Gang|PilotTag.Whaler|PilotTag.Bucket|PilotTag.Harmless|PilotTag.GateCamper;
            Check(chart.GetTag("vEx Marlow")==combined && !chart.Intel.LowPriority.Contains(nfm.Id) && chart.Intel.Watches.Single().Manual,"multiple identities never mute a dropper");
            Check(PilotTagSet.Parse(Settings.Parse(codec.Serialize(settings)).PilotTags["Vex Marlow"])==combined,"all identities persist on restart");
            foreach(var tag in new[]{PilotTag.Gang,PilotTag.Solo,PilotTag.Whaler,PilotTag.Bucket,PilotTag.Dropper,PilotTag.GateCamper}){
                chart.SetPilotTag("Vex Marlow",tag);combined&=~tag;
                Check(chart.GetTag("Vex Marlow")==combined,"toggle removes only "+tag);
            }
            Check(chart.GetTag("Vex Marlow")==PilotTag.Harmless && chart.Intel.LowPriority.Contains(nfm.Id),"Harmless tag lowers priority");
            chart.SetPilotTag("Vex Marlow",PilotTag.Harmless);
            Check(chart.GetTag("Vex Marlow")==PilotTag.None && chart.Intel.Watches.Count==0 && settings.PilotTags.Count==0,"toggle off Harmless clears tag");
            var autoRecord=new CovertRecord{SeenTicks=DateTime.UtcNow.AddSeconds(-5).Ticks,UntilTicks=DateTime.UtcNow.AddMinutes(3).Ticks};
            autoRecord.Merge(Threat.Classify(new Threat.ActivityTags{Black=26,BlackKnown=true,WhiteKnown=true}));
            settings.Covert["Ready to Roll"]=autoRecord;
            chart.SetPilotTag("Ready to Roll",PilotTag.Gang);
            Check(chart.AutoDropper("Ready to Roll") && chart.GetTag("Ready to Roll")==PilotTag.Gang && !chart.AutoDropper("Vex Marlow") && Settings.Parse(codec.Serialize(settings)).Covert["Ready to Roll"].Rank==3,"26 black cynos persist as one automatic identity, independent of manual gang");
            chart.ToggleDropper("Ready to Roll");
            Check(!chart.AutoDropper("Ready to Roll") && autoRecord.DismissedTicks>0 && !autoRecord.Manual && chart.GetTag("Ready to Roll")==PilotTag.Gang && settings.MarkedDroppers.Count==0,"dismiss automatic identity without converting or removing other tags");
            chart.SetPilotTag("Ready to Roll",PilotTag.Gang);
            settings.Covert.Remove("Ready to Roll");
            // #1 & #2: Pin icon color consistency, dark context menu style, and About dialog content.
            Check(Object.Equals(((System.Windows.Media.SolidColorBrush)board.Main.Get<CheckBox>("Pin").Foreground).Color,
                ((System.Windows.Media.SolidColorBrush)UI.Ink(Themes.Current.Dim)).Color),"Pin icon matches rail palette");
            // Continue as an opted-in user without invoking the Welcome suite.
            settings.FirstRunSeen=true;settings.LastSeenVersion=Updater.CurrentVersion;
            board.SetLocalPreview(true,n=>true);
            // Five semantic dark themes supplement every existing palette and font choice.
            Check(Themes.All.Length==15 && Themes.All.Count(t=>t.Light)==5 && Themes.All.Count(t=>t.Cute)==4 && Themes.Fonts.Length==4 && settings.Theme==Themes.DefaultId && settings.EffectiveFontStyle()=="default","fifteen themes retain five light and four cute palettes with Midnight Cyan default");
            SemanticThemeChecks(board,settings);
            Check(Themes.Find("paper").Id=="azure" && Themes.Find("sand").Id=="hdrlight" && Themes.Find("midnight").Id=="ribbon" && Themes.FindFont("marker").Id=="cute" && Themes.FindFont("kuaile").Id=="cute","legacy theme and font ids upgrade gracefully");
            board.ApplyTheme("teal",false);
            Check(Themes.Current.Id=="teal" && !Themes.Current.Light && settings.Theme=="teal" && ((System.Windows.Media.SolidColorBrush)board.Main.Resources["Accent"]).Color.ToString()=="#FF2DD4BF","switch to deep ocean teal theme");
            Render(board.Main,"theme-teal");
            board.ApplyTheme("mist",false);
            Check(Themes.Current.Id=="mist" && Themes.Current.Light && ((System.Windows.Media.SolidColorBrush)board.Main.Resources["InkInfo"]).Color.ToString()=="#FF0369A1" && ((System.Windows.Media.SolidColorBrush)board.Main.Resources["InkDanger"]).Color.ToString()=="#FFB91C1C","switch to high-contrast low-saturation mist light theme");
            Render(board.Main,"theme-mist");
            var lightGuide=board.CreateWelcomeDialog();
            Render(lightGuide,"first-run-light");lightGuide.Close();
            var lightChanges=Dashboard.CreateChanges(board.Main);Render(lightChanges,"changes-light");lightChanges.Close();
            board.ApplyTheme("azure",false);
            Check(Themes.Current.Id=="azure" && Themes.Current.Light && ((System.Windows.Media.SolidColorBrush)board.Main.Resources["CanvasBg"]).Color.ToString()=="#FFDCEBFB","switch to higher-saturation azure light theme");
            Render(board.Main,"theme-azure");
            board.ApplyTheme("hdrlight",false);
            Check(Themes.Current.Id=="hdrlight" && Themes.Current.Light && ((System.Windows.Media.SolidColorBrush)board.Main.Resources["CanvasBg"]).Color.ToString()=="#FFCFCBC4" && ((System.Windows.Media.SolidColorBrush)board.Main.Resources["TextBrush"]).Color.ToString()=="#FF111111","switch to HDR-friendly high-contrast warm grey light theme");
            Render(board.Main,"theme-hdrlight");
            var originalLabel=chart.ChartText("4-HWWF",12,"#38BDF8");
            Check(Object.ReferenceEquals(originalLabel,chart.ChartText("4-HWWF",12,"#38BDF8")),"map label cache hit");
            board.ApplyFontStyle("cute",false);
            var cuteLabel=chart.ChartText("4-HWWF",12,"#38BDF8");
            Check(!Object.ReferenceEquals(originalLabel,chart.ChartText("4-HWWF",12,"#38BDF8")),"font switch immediately invalidates map labels");
            board.ApplyTheme("berry",false);
            Check(Themes.Current.Id=="berry" && !Themes.Current.Light && Themes.Current.Cute && Themes.FontId=="cute" && ((System.Windows.Media.SolidColorBrush)board.Main.Resources["CanvasBg"]).Color.ToString()=="#FF1B1216" && board.Main.FontFamily.Source.Contains("Comic Sans MS"),"switch to dark cocoa berry cute theme with crisp native cute font");
            Render(board.Main,"theme-berry");
            board.ApplyTheme("ribbon",false);
            Check(Themes.Current.Id=="ribbon" && !Themes.Current.Light && Themes.Current.Cute && ((System.Windows.Media.SolidColorBrush)board.Main.Resources["CanvasBg"]).Color.ToString()=="#FF0A1324" && ((System.Windows.Media.SolidColorBrush)board.Main.Resources["Accent"]).Color.ToString()=="#FF38BDF8" && ((System.Windows.Media.SolidColorBrush)board.Main.Resources["AccentSoft"]).Color.ToString()=="#FFF9A8D4","switch to distinct deep navy ribbon pastel theme");
            Render(board.Main,"theme-ribbon");
            board.ApplyFontStyle("soft",false);
            Check(Themes.ActiveMapTypeface.FontFamily.Source.StartsWith("Segoe UI,") && !board.Main.FontFamily.Source.Contains("Comic Sans"),"soft uses normal English on map and UI");
            board.ApplyTheme("sakura",false);
            Check(Themes.Current.Id=="sakura" && Themes.Current.Light && Themes.Current.Cute && Themes.FontId=="soft" && board.Main.FontFamily.Source.Contains("DengXian"),"switch to high-contrast sakura theme with soft DengXian font");
            Render(board.Main,"theme-sakura");
            board.ApplyFontStyle("cute",false);
            board.ApplyTheme("cotton",false);
            Check(Themes.Current.Id=="cotton" && Themes.Current.Light && Themes.Current.Cute && ((System.Windows.Media.SolidColorBrush)board.Main.Resources["Accent"]).Color.ToString()=="#FF0284C7" && ((System.Windows.Media.SolidColorBrush)board.Main.Resources["AccentSoft"]).Color.ToString()=="#FFBE185D","switch to high-contrast cotton light pastel theme");
            Render(board.Main,"theme-cotton");
            Check(Settings.Parse(codec.Serialize(settings)).FontStyle=="cute","font style preference persists");
            board.ApplyFontStyle("default",false);
            Check(!Themes.CuteFont && board.Main.FontFamily.Source==Themes.DefaultUiFont,"restoring default font clears cute font");
            var restoredLabel=chart.ChartText("4-HWWF",12,"#38BDF8");
            Check(Themes.ActiveMapTypeface.FontFamily.Source==Themes.DefaultMapFont && restoredLabel.Width==originalLabel.Width && restoredLabel.Width!=cuteLabel.Width,"map glyph metrics revert to Segoe UI on a cute palette");
            // 2.4.9: ESS without timer -> 可能将被窃取, upgraded on timer; same-sender same-system consolidation.
            var essMaybe=new Signal{Text="4-HWWF* ESS RaiderOne",Time=DateTime.UtcNow.AddSeconds(-25),Channel="wc.Vale",Pilot="ScoutSame"};
            ChannelIntel.Analyze(atlas,essMaybe,false,null,new string[0]);
            Check(essMaybe.EssTheft && essMaybe.EssDurationSeconds==0 && essMaybe.Summary.Contains("ESS 可能将被窃取") && !essMaybe.Summary.Contains("ESS 正在被窃取"),"ESS without countdown displays as ESS 可能将被窃取");
            Func<string,int,Signal> essCase=(body,age)=>{
                var row=new Signal{Text=body,Time=now.AddSeconds(-age),Pilot="Scout",Channel="wc.Vale"};
                ChannelIntel.Analyze(atlas,row,false,null,new string[0]);return row;
            };
            var five=essCase("4-HWWF* +5 nv",15);var theft=essCase("4-HWWF* ESS",3);
            var other=essCase("Tama* ESS",4);var clearEss=essCase("4-HWWF* clr",7);clearEss.Channel="wc.North";
            var groupCounts=ChannelIntel.ActiveEssCounts(new[]{theft,five},now,16);
            Check(ChannelIntel.EssView(theft,groupCounts).Summary.Contains("ESS 可能将被抢夺") && !theft.EssRaid && !ChannelIntel.EssView(other,groupCounts).EssRaid,"five people: same system only, source intact");
            Check(!ChannelIntel.ActiveEssCounts(new[]{five,clearEss,theft},now,30).Any() && !ChannelIntel.ActiveEssCounts(new[]{five,theft},now,15).Any(),"clear and risk timeout reset ESS");
            Check(essCase("4-HWWF* ESS 4m 5人",1).Summary.Contains("ESS 正在被抢夺"),"confirmed group ESS");
            foreach(string text in new[]{"4人","5艘","5x Sabre","主赏金池 103M ISK","05:30"})
                Check(!essCase("4-HWWF* ESS "+text,1).ReportedGroup,"not a five person report: "+text);
            var badges=new ChannelBadges();var duplicate=theft.Clone();duplicate.Channel="wc.Vale.A";
            var duplicate2=theft.Clone();duplicate2.Channel="wc.Vale.B";
            foreach(var row in new[]{theft,clearEss,duplicate,duplicate2,five})badges.Stamp(row);
            Check(theft.RegionLabel=="静寂谷" && theft.SourceTag=="Vale" && five.SourceTag==theft.SourceTag && theft.SourceTint!=clearEss.SourceTint && duplicate.SourceTag!=duplicate2.SourceTag && duplicate.RowHint.Contains("wc.Vale.A"),"short distinct channel labels, region, tooltip");
            var arriving=DateTime.UtcNow;
            five.Time=arriving.AddSeconds(-12);theft.Time=arriving.AddSeconds(-2);theft.Channel="wc.Vale+Tr+Ge";
            other.Time=arriving.AddSeconds(-4);other.Channel="低安情报";
            var signals=new[]{theft,other,five}.ToList();
            var raid=IntelFrame.Build(signals,arriving,75,true,15);
            Check(raid.EssAlerts[hubVale.Id].EssRaid && !raid.EssAlerts[other.At.Id].EssRaid &&
                !IntelFrame.Build(signals,arriving.AddSeconds(3),75,true,15).EssAlerts[hubVale.Id].EssRaid,"cross-channel ESS evidence expires independently of alert");
            var channelBoard=new Dashboard(Settings.Parse("{}"),false);
            channelBoard.Tactical.ShowLog(signals,"示例");
            var channelRows=channelBoard.Main.Get<ListBox>("ChannelLog");
            var first=(Signal)channelRows.Items[0];
            Check(first.SourceTag=="静特对" && first.EssTitle==raid.EssAlerts[hubVale.Id].EssTitle && first.RegionLabel=="静寂谷","channel list agrees with ESS bubble and distinguishes region from source");
            var sampleRows=new ListBox{ItemTemplate=channelRows.ItemTemplate,ItemContainerStyle=channelRows.ItemContainerStyle,
                Background=UI.Ink(Themes.Current.Card),ItemsSource=channelRows.ItemsSource,BorderThickness=new Thickness(0)};
            ScrollViewer.SetHorizontalScrollBarVisibility(sampleRows,ScrollBarVisibility.Disabled);
            var sampleLog=new Window{Resources=channelBoard.Main.Resources,Width=360,Height=119,Content=sampleRows};
            Render(sampleLog,"channel-badges");
            var rowProbe=(Grid)channelRows.ItemTemplate.LoadContent();
            rowProbe.DataContext=first;
            var probeWindow=new Window{Resources=channelBoard.Main.Resources,Content=rowProbe,Width=382,Height=65};
            Render(probeWindow,"channel-alignment");
            var badgeText=(TextBlock)((Border)rowProbe.Children[1]).Child;
            var cells=rowProbe.Children.OfType<TextBlock>().Concat(new[]{badgeText}).ToArray();
            Check(cells.Length==5 && cells.All(t=>t.ActualHeight==18 && Math.Abs(t.TranslatePoint(new System.Windows.Point(0,t.ActualHeight/2),rowProbe).Y-rowProbe.ActualHeight/2)<=1),"channel source, time, region, system and message share a centered line");
            Check(badgeText.ActualWidth>=33 && badgeText.Text=="静特对","source chip fits three Chinese glyphs");
            var hoverText=board.Main.Get<TextBlock>("Hover");
            var favButton=board.Main.Get<Button>("EditFavorites");
            Check(favButton.TranslatePoint(new System.Windows.Point(),hoverText).X-hoverText.ActualWidth>=11.5 && hoverText.TextTrimming==TextTrimming.CharacterEllipsis,"footer reserves space before favorites");
            probeWindow.Close();sampleLog.Close();channelBoard.Main.Close();
            var essTimerFollow=new Signal{Text="4:30",Time=DateTime.UtcNow.AddSeconds(-18),Channel="wc.Vale",Pilot="ScoutSame"};
            ChannelIntel.Analyze(atlas,essTimerFollow,false,null,new string[0]);
            ChannelIntel.Context(essTimerFollow,new[]{essMaybe}.ToList(),atlas);
            Check(essTimerFollow.At==hubVale && essTimerFollow.EssTheft && essTimerFollow.EssDurationSeconds==270 && essTimerFollow.Summary.Contains("ESS 正在被窃取") && essTimerFollow.Targets.Contains("RaiderOne"),"same-sender follow-up countdown upgrades ESS to 正在被窃取 and consolidates pilot");
            var same1=new Signal{Text="4-HWWF* PilotOne Heron",Time=DateTime.UtcNow.AddSeconds(-22),Channel="wc.Vale",Pilot="ScoutMulti"};
            var same2=new Signal{Text="PilotTwo Sabre",Time=DateTime.UtcNow.AddSeconds(-16),Channel="wc.Vale",Pilot="ScoutMulti"};
            var sameChat=new Signal{Text="ty",Time=DateTime.UtcNow.AddSeconds(-12),Channel="wc.Vale",Pilot="ScoutMulti"};
            ChannelIntel.Analyze(atlas,same1,false,null,new string[0]);
            ChannelIntel.Analyze(atlas,same2,false,null,new string[0]);
            ChannelIntel.Context(same2,new[]{same1}.ToList(),atlas);
            Check(same2.At==hubVale && same2.Targets.Contains("PilotOne") && same2.Targets.Contains("PilotTwo") && same2.Hull.Contains("苍鹭级") && same2.Hull.Contains("剑齿虎级"),"same sender consecutive messages consolidate targets and hulls into same system");
            ChannelIntel.Analyze(atlas,sameChat,false,null,new string[0]);
            ChannelIntel.Context(sameChat,new[]{same1,same2}.ToList(),atlas);
            Check(sameChat.At==null && sameChat.Kind=="发言","same sender casual chat is not falsely attached to active system");
            board.ApplyTheme("graphite",false);
            Check(Themes.Current.Id=="graphite" && settings.Theme=="graphite" && ((System.Windows.Media.SolidColorBrush)board.Main.Resources["CanvasBg"]).Color.ToString()=="#FF16181D","switch to deep graphite theme");
            Render(board.Main,"theme-graphite");
            Check(Settings.Parse(codec.Serialize(settings)).Theme=="graphite","theme preference persists");
            board.ApplyTheme("carbon",false);
            // 2.4.5: Capitalized/lowercase Likely/Probably/Maybe translated as 疑似 and stripped from pilot IDs.
            var likelyHull=parseReport("LZ-6SU Lockenfeller Likely Heron",1);
            Check(likelyHull.Likely && likelyHull.Targets.SequenceEqual(new[]{"Lockenfeller"}) && likelyHull.Hull=="苍鹭级" && likelyHull.Summary=="Lockenfeller 疑似苍鹭级","Likely Heron strips Likely from pilot ID and renders 疑似苍鹭级");
            var likelyOnly=new Signal{Text="LZ-6SU Lockenfeller Likely",Time=DateTime.UtcNow.AddSeconds(-25),Channel="wc.Vale",Pilot="ScoutL"};
            ChannelIntel.Analyze(atlas,likelyOnly,false,null,new string[0]);
            Check(likelyOnly.Likely && likelyOnly.Targets.SequenceEqual(new[]{"Lockenfeller"}) && likelyOnly.Summary=="Lockenfeller 疑似","standalone Likely strips from pilot ID and renders 疑似");
            var followHull=new Signal{Text="Heron",Time=DateTime.UtcNow.AddSeconds(-15),Channel="wc.Vale",Pilot="ScoutL"};
            ChannelIntel.Analyze(atlas,followHull,false,null,new string[0]);
            ChannelIntel.Context(followHull,new[]{likelyOnly}.ToList(),atlas);
            Check(followHull.At==atlas.Find("LZ-6SU") && followHull.Likely && followHull.Targets.SequenceEqual(new[]{"Lockenfeller"}) && followHull.Summary=="Lockenfeller 疑似苍鹭级","follow-up hull inherits Likely and renders 疑似苍鹭级");
            // 2.4.4: nv -> 船型不明, jump h-5 prefix context, Russian bounty bank, ESS theft countdown bubble, GitHub updater.
            var nvSig=parseReport("4-HWWF* Pilot Alpha nv",1);
            Check(nvSig.Summary.Contains("船型不明") && !nvSig.Summary.Contains("nv") && !nvSig.Summary.Contains("·"),"standalone nv displays as 船型不明 without middle dots");
            var jumpSingle=new Signal{Text="oleg24231 (Bellicose) jump h-5",Time=DateTime.UtcNow.AddSeconds(-15),Channel="wc.Vale",Pilot="KeSya Claproth"};
            ChannelIntel.Analyze(atlas,jumpSingle,false,null,new string[0]);
            Check(jumpSingle.At==atlas.Find("H-5GUI") && jumpSingle.Hull=="挑战级" && jumpSingle.Targets.Contains("oleg24231"),"single-line jump h-5 resolves H-5GUI with ship and pilot");
            var priorJump=new Signal{Text="4-HWWF* oleg24231 (Bellicose)",Time=DateTime.UtcNow.AddSeconds(-30),Channel="wc.Vale",Pilot="ScoutA"};
            var followJump=new Signal{Text="jump h-5",Time=DateTime.UtcNow.AddSeconds(-20),Channel="wc.Vale",Pilot="ScoutA"};
            ChannelIntel.Analyze(atlas,priorJump,false,null,new string[0]);
            ChannelIntel.Analyze(atlas,followJump,false,null,new string[0]);
            ChannelIntel.Context(followJump,new[]{priorJump}.ToList(),atlas);
            Check(followJump.At==atlas.Find("H-5GUI") && followJump.Hull=="挑战级" && followJump.Targets.Contains("oleg24231"),"follow-up jump h-5 resolves contextual system and carries pilot/ship");
            var expiredJump=new[]{priorJump,followJump}.ToList();
            ChannelIntel.ReconcileFrame(expiredJump,priorJump.Time.AddMinutes(30));
            Check(expiredJump[1].Hull=="" && !expiredJump[1].Summary.Contains("记忆") && followJump.Hull=="挑战级","jump context expires at the original timestamp without mutating history");
            var ruBankOnly=parseReport("Главный банк: 103 миллион ISK",1);
            Check(ruBankOnly.Kind=="发言" && ruBankOnly.EssBank=="主赏金池 103M ISK","standalone Russian bounty bank ignored as non-combat");
            var essSig=new Signal{Text="4-HWWF* ESS 4:30 Главный банк: 103 миллион ISK RaiderOne",Time=DateTime.UtcNow.AddSeconds(-10),Channel="wc.Vale",Pilot="ScoutEss"};
            ChannelIntel.Analyze(atlas,essSig,false,null,new string[0]);
            Check(essSig.EssTheft && essSig.EssDurationSeconds==270 && essSig.EssBank=="主赏金池 103M ISK" && essSig.Quantity=="" && essSig.Summary.Contains("ESS 正在被窃取"),"ESS theft parses timer and Russian bank without misparsing 103 as count");
            var essFrame=IntelFrame.Build(new[]{essSig},DateTime.UtcNow,180,true);
            Check(essFrame.EssAlerts.ContainsKey(hubVale.Id) && essFrame.EssAlerts[hubVale.Id].EssEndUtc>DateTime.UtcNow,"ESS alert active in IntelFrame");
            tactical.ShowLog(new[]{essSig}.ToList(),"EssTest");
            tactical.UpdateOverlay(DateTime.UtcNow,81000);
            Render(board.Main,"ess-bubble");
            var essClr=new Signal{Text="4-HWWF clr",Time=DateTime.UtcNow,Channel="wc.Vale",Pilot="ScoutEss"};
            ChannelIntel.Analyze(atlas,essClr,false,null,new string[0]);
            var essCleared=IntelFrame.Build(new[]{essSig,essClr},DateTime.UtcNow.AddSeconds(1),180,true);
            Check(!essCleared.EssAlerts.ContainsKey(hubVale.Id),"clr clears ESS alert");
            Check(Updater.CompareVersions("2.4.5","2.4.4")>0 && Updater.CompareVersions("2.4.4","2.4.4-beta.1")>0 && Updater.CompareVersions("2.4.4","2.4.3-beta.2")>0 && Updater.CompareVersions("2.4.4","2.4.4")==0,"GitHub semantic version comparison");
            Check(Updater.CompareVersions("2.7.1","2.7.1.0")==0 && Updater.CompareVersions("2.7.1.10","2.7.1.3")>0 && Updater.CompareVersions(ExpectedVersion,"2.7.1.99")>0,"four-part version ordering");
            Check(Updater.ParseLatest("[{\"tag_name\":\"v2.8.0-beta.3\"},{\"tag_name\":\"v2.7.1.3\"}]","2.7.1.1").Tag=="v2.7.1.3","stable ignores future beta");
            var parsedRel=Updater.ParseLatest("[{\"tag_name\":\"v2.5.0\",\"html_url\":\"https://github.com/gcasdfghjkl/VIT/releases/tag/v2.5.0\",\"draft\":false,\"prerelease\":false}]","2.4.4");
            Check(parsedRel!=null && parsedRel.IsNewer && parsedRel.Tag=="v2.5.0","GitHub release JSON parser detects newer release");
            string previews="[{\"tag_name\":\"v2.6.1-beta.3\",\"prerelease\":true},{\"tag_name\":\"v2.5.9-beta.1\"},{\"tag_name\":\"v2.5.4\"}]";
            Check(Updater.ParseLatest(previews,"2.5.3").Tag=="v2.5.4" && Updater.ParseLatest(previews,"2.6.0-beta.1").Tag=="v2.6.1-beta.3","stable and beta update channels");
            board.ApplyUpdateInfo(parsedRel);
            Check(board.Main.Get<Button>("UpdateBadge").Visibility==Visibility.Visible && ((string)board.Main.Get<Button>("UpdateBadge").Content).Contains("v2.5.0"),"top titlebar update badge shown when newer release found");
            var aboutUp=board.CreateAboutDialog();
            Check(aboutUp.Get<TextBlock>("AboutUpdate").Text.Contains("v2.5.0"),"About dialog shows newer GitHub release notice");
            board.ApplyUpdateInfo(null);
            Check(board.Main.Get<Button>("UpdateBadge").Visibility==Visibility.Visible && ((string)board.Main.Get<Button>("UpdateBadge").Content).Contains("反馈群 1134050509"),"clearing update info restores feedback group");
            // Mass-entry spike detection (>10 normal, >20 excluded) & excluded systems list (default 4-HWWF skips scanned whites).
            Check(settings.SpikeAlert && settings.SpikeThreshold==10 && settings.ExcludedSpikeThreshold==20 && settings.ExcludedSystems.Contains("4-HWWF"),"spike alert and 4-HWWF default exclusion");
            var oldJson=Settings.Parse("{\"Version\":3}");
            Check(oldJson.ExcludedSystems.Contains("4-HWWF") && oldJson.SpikeThreshold==10 && oldJson.ExcludedSpikeThreshold==20,"legacy settings get default 4-HWWF exclusion and >20 spike threshold");
            var spikesBefore=board.SpikeCuesPlayed;
            Check(board.CheckGroupSpikes("4-HWWF",10,50000)==0 && board.CheckGroupSpikes("4-HWWF",30,51000)==0 && board.SpikeCuesPlayed==spikesBefore,"excluded 4-HWWF suppresses <=20 jump");
            Check(board.CheckGroupSpikes("4-HWWF",31,52000)==21 && board.SpikeCuesPlayed==spikesBefore+1 && board.Main.Get<TextBlock>("Feedback").Text.Contains("人数大量增长，请注意观察。"),"excluded 4-HWWF reports >20 jump with required notice");
            Check(board.CheckGroupSpikes("T-ZWA1",10,60000)==0,"initial baseline does not fire spike");
            Check(board.CheckGroupSpikes("T-ZWA1",20,61000)==0,"+10 does not exceed threshold 10");
            Check(board.CheckGroupSpikes("T-ZWA1",21,62000)==11 && board.SpikeCuesPlayed==spikesBefore+2,"+11 triggers immediate mass-entry alert");
            Check(board.CheckGroupSpikes("T-ZWA1",21,63000)==0,"baseline resets after spike alert");
            Check(board.AddExcludedSystem("吉他")=="" && board.IsExcludedSystem("Jita"),"Chinese system name resolves into excluded list");
            Check(board.CheckGroupSpikes("Jita",5,70000)==0 && board.CheckGroupSpikes("Jita",25,71000)==0,"newly excluded Jita suppresses <=20 jump");
            Check(board.CheckGroupSpikes("Jita",26,72000)==21 && board.SpikeCuesPlayed==spikesBefore+3,"newly excluded Jita fires >20 jump");
            // 2.4.3: Horkkisen special audio, banner, zKB and local headcount spike tests (monotonic timestamps > 80000).
            int horkBefore=board.HorkCuesPlayed;
            tactical.ShowLog(new[]{horkOut}.ToList(),"HorkTest");
            tactical.UpdateOverlay(horkNow,82000);
            Render(board.Main,"hork-banner");
            Check(board.HorkCuesPlayed==horkBefore+1 && board.Main.Get<Border>("HorkBanner").Visibility==Visibility.Visible && board.Main.Get<TextBlock>("HorkText").Text.Contains("出发"),"Horkkisen channel report displays banner and plays dedicated cue");
            board.Main.Get<Button>("HorkLocate").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Render(board.Main,"hork-channel-replay");
            Check(chart.Projecting && !chart.InClusterView && chart.Selected.Id==ChannelIntel.HorkkisenId && chart.CloseButtons.Any(b=>b.Item2.StartsWith("replay/")),"banner replays its exact channel event in 4-H");
            board.Main.Get<Button>("HorkDismiss").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(board.Main.Get<Border>("HorkBanner").Visibility==Visibility.Collapsed,"dismissing Horkkisen banner hides it");
            tactical.Add(new Battle{Id=99881,SystemId=ChannelIntel.HorkkisenId,ShipId=585,Time=DateTime.UtcNow,Attackers=8,Npc=false});
            Check(board.Main.Get<Border>("HorkBanner").Visibility==Visibility.Visible,"Horkkisen zKB kill surfaces special report banner");
            board.Main.Get<Button>("HorkDismiss").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            board.Spikes.Clear();
            board.CheckGroupSpikes("Horkkisen",10,92000);
            Check(board.CheckGroupSpikes("Horkkisen",15,96000)==5 && board.Main.Get<Border>("HorkBanner").Visibility==Visibility.Visible,"Horkkisen local population increase triggers special report");
            board.Main.Get<Button>("HorkDismiss").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            tactical.ShowLog(new Signal[0].ToList(),"Test");
            // Verify excluded system suppresses scanned whites in Poll() while keeping red/orange.
            using(var proto=Sample(1)){
                var exBoard=new Dashboard(new Settings{LocalPreview=true,PreviewAccepted=true,LocalRiskAccepted=true},false);
                var exZone=exBoard.Commit(null,new Zone{Device="one",Width=proto.Width,Height=proto.Height,NameStart=18,Location=new Place{Manual="4-HWWF"}});
                exBoard.Poll(z=>Sample(1));exBoard.Poll(z=>Sample(1));
                Check(exZone.Alarm.Confirmed==2,"excluded 4-HWWF skips scanned whites (only 2 red/orange counted out of 4 non-friendly)");
            }
            Check(board.RemoveExcludedSystem("Jita") && !board.IsExcludedSystem("Jita"),"remove excluded system");
            var persistedEx=Settings.Parse(codec.Serialize(settings));
            Check(persistedEx.ExcludedSystems.Single()=="4-HWWF" && persistedEx.SpikeThreshold==10 && persistedEx.ExcludedSpikeThreshold==20,"excluded systems persist");
            board.Main.Get<Button>("SoundLess").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(settings.SoundJumps==5,"range control applies to settings");
            board.Main.Get<Button>("DefaultRange").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Check(settings.SoundJumps==6&&settings.MediumJumps==4,"range control resets to defaults");
            board.ApplyLimit("Urgent","7");Check(settings.UrgentJumps==7&&settings.MediumJumps==7,"editable range keeps limits ordered");
            board.ApplyLimit("Sound","4");Check(settings.UrgentJumps==4 && settings.RangeTone(5)==0,"numeric outer limit");
            board.ApplyLimit("Sound","99");Check(settings.SoundJumps==4,"reject out of range input");
            board.Main.Get<Button>("DefaultRange").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            var workspace=board.Main.Get<Grid>("Workspace");
            var layoutRoot=(FrameworkElement)board.Main.Content;
            var highDpi=new System.Windows.Size(2560,1440);
            layoutRoot.Measure(highDpi);layoutRoot.Arrange(new Rect(highDpi));layoutRoot.UpdateLayout();
            Check(workspace.ActualWidth==2558 && chart.ActualWidth>2000 && feed.ActualHeight>350,"4K at 150 percent Windows scale");
            var wide=new System.Windows.Size(3840,2160);layoutRoot.Measure(wide);layoutRoot.Arrange(new Rect(wide));layoutRoot.UpdateLayout();
            Check(workspace.ActualWidth==3838 && workspace.ActualHeight==2124 && chart.ActualWidth>3100 && feed.ActualHeight>600,
                "4K expands map and feed instead of magnifying (workspace="+workspace.ActualWidth+"x"+workspace.ActualHeight+", chart="+chart.ActualWidth+"x"+chart.ActualHeight+", feed="+feed.ActualWidth+"x"+feed.ActualHeight+")");
            tactical.ShowLog(new System.Collections.Generic.List<Signal>(),"Test");chart.ExpireKills(DateTime.UtcNow.AddHours(1));Render(board.Main,"links-cleared");
            Check(chart.PilotLinks.Count==0 && chart.MarkButtons.Count==0,"expired link bounds removed");
            tactical.Select(jita,true);
            var dialog=UI.Read<Window>("Location.xaml");dialog.Resources=board.Main.Resources;
            dialog.Get<TextBlock>("Heading").Text="区域 1 星系定位";
            Render(dialog,"location");
            var demo=Dashboard.Sample(board.Main);
            Render(demo,"sample");
            var members=demo.Get<StackPanel>("WithHeader");
            var numbered=new RenderTargetBitmap(220,121,96,96,System.Windows.Media.PixelFormats.Pbgra32);
            numbered.Render(members);
            var numberPng=new PngBitmapEncoder();numberPng.Frames.Add(BitmapFrame.Create(numbered));
            using(var buffer=new MemoryStream()){
                numberPng.Save(buffer);buffer.Position=0;
                using(var b=new Bitmap(buffer)){
                    var zone=new Zone{Width=220,Height=121,Device="a",NameStart=20};
                    var read=Reader.Scan(b,zone);
                    Check(!read.CountBox.IsEmpty && read.Rows.Count==4 && read.Count(false)==0,"person header excluded from standings");
                    using(var crop=b.Clone(read.CountBox,PixelFormat.Format32bppRgb))
                        Check(RosterCount.Recognize(crop)==27,"first number after person icon");
                    var cal=new Calibration(board.Main,b,zone,"1",false);
                    Render(cal.Dialog,"count-tune");
                    Check(cal.Dialog.Get<TextBlock>("CountHint").Text.Contains("27"),"calibration detects local population");
                    zone.Population=new PopulationBox{X=18,Y=1,Width=55,Height=22};
                    var saved=Settings.Parse(codec.Serialize(new Settings{Zones={zone}})).Zones[0];
                    var marked=Reader.Scan(b,saved);
                    Check(marked.Rows.Count==4 && marked.CountBox==zone.Population.Bounds(),"manual ROI persistence");
                    var meter=new RosterCount();
                    for(int wait=0;wait<60 && !marked.Population.HasValue;wait++){
                        meter.Update(b,marked,wait*50);
                        System.Threading.Thread.Sleep(25);
                    }
                    Check(marked.HeaderInk && new RosterGuard().Inspect(saved,marked)==null,"valid digits in manual header");
                    var guard=new RosterGuard();var autoZone=new Zone{Width=220,Height=121,NameStart=20};
                    Check(guard.Inspect(autoZone,read)==null&&guard.Inspect(autoZone,read)==null,"learn existing person header");
                    Check(marked.Population==27,"background population OCR");
                    using(var g=Graphics.FromImage(b))g.FillRectangle(Brushes.Black,marked.CountBox);
                    var changed=Reader.Scan(b,saved);
                    Check(new RosterGuard().Inspect(saved,changed)!=null && guard.Inspect(autoZone,Reader.Scan(b,autoZone))!=null,"covered calibrated and automatic headers");
                    meter.Update(b,changed,4000);
                    Check(!changed.Population.HasValue,"changed crop does not carry stale total");
                }
            }
            Check(RosterCount.Parse("1,204")==1204 && RosterCount.Parse("227 42")==227 && RosterCount.Parse("Pilot 7")==null,"reject names and parse first count");
            string[] ids={"Good","White","Missing","Yellow","Orange","Red"};
            int[] levels={0,1,0,1,2,3};
            for(int j=0;j<ids.Length;j++){
                demo.Get<Button>(ids[j]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                var roster=members;roster.UpdateLayout();
                var frame=new RenderTargetBitmap(220,121,96,96,System.Windows.Media.PixelFormats.Pbgra32);
                frame.Render(roster);
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(frame));
                using(var stream=new MemoryStream()){
                    png.Save(stream);stream.Position=0;
                    using(var bmp=new Bitmap(stream)){
                        var read=Reader.Scan(bmp,new Zone{NameStart=20});
                        Console.WriteLine(ids[j]+": "+String.Join(" ",read.Rows.Select(r=>r.Kind.ToString())));
                        if(ids[j]=="Yellow")Check(read.Yellows==1,"yellow tag");
                        Check(read.Rows.Count==4 && read.Level(false)==levels[j],"demo "+ids[j]);
                    }
                }
            }
            using(var bmp=Sample(1)){
                var z=new Zone{Width=bmp.Width,Height=bmp.Height,NameStart=18};
                var cal=new Calibration(board.Main,bmp,z,"1",false);cal.Dialog.MaxHeight=650;
                Render(cal.Dialog,"tune");
                board.Main.Get<TextBox>("Input").Text="Chribba";
                board.Main.Get<StackPanel>("Empty").Visibility=Visibility.Collapsed;
                board.Main.Get<ListBox>("Pilots").ItemsSource=result;
                var batch=new SelectionBatch(settings.Zones);
                var left=new Rectangle(-1920,-100,1920,1080);
                var right=new Rectangle(0,0,1920,1080);
                Check(batch.Add(new Rectangle(-45,0,168,174),"left",left,1)!="","no spanning");
                Check(batch.Add(new Rectangle(10,0,18,12),"right",right,1)!="","too small");
                for(int i=0;i<4;i++)
                {
                    var r=new Rectangle(i==0?-300:i*200,80,168,174);
                    Check(batch.Add(r,i==0?@"\\.\DISPLAY2":@"\\.\DISPLAY1",i==0?left:right,1)=="","multiple selections");
                }
                batch.Undo();Check(batch.Items.Count==3,"undo");
                Check(batch.Add(new Rectangle(820,100,190,220),"right",right,1.5)=="" && batch.Items[3].NameStart==26 && batch.Items[0].NameStart==17,"mixed scaling");
                batch.Undo();
                Check(batch.Add(batch.Items[2].Bounds(),"right",right,1)!="","ignore duplicate");
                foreach(var item in batch.Items){
                    item.Location=new Place{Manual="Jita"};
                    board.Commit(null,item);
                }
                Check(board.Areas.Count==3 && settings.Zones.Count==3 && board.Areas[2].Zone.Id==3,"append");
                var stored=Settings.Parse(codec.Serialize(settings));
                Check(stored.Zones.Count==3 && stored.Zones[0].X==-300 && stored.Zones[2].Id==3,"persist multiple");
                board.Main.Get<Button>("Mute").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Func<Zone,Bitmap> capture=area=>Sample(1);
                board.Poll(capture);board.Poll(capture);
                var demoLocal=board.Areas[0].Delay;
                demoLocal.Reset();for(int k=0;k<=4;k++)demoLocal.Tick(2,k*550);
                board.RecordSound(3,0,true,"新增");
                Check(board.History.First().Source=="本地"&&board.History.First().Place=="Jita","local history includes active system");
                Check(board.Areas.All(a=>a.Alarm.Level==3) && board.Main.Get<TextBlock>("State").Text.Contains("3 区"),"all regions monitored");
                board.Poll(zoneView=>zoneView.Id==1?new Bitmap(168,174):capture(zoneView));
                Check(demoLocal.Audible==0 && board.Areas[0].Live==null && board.Areas[0].Paused!="" &&
                    board.Areas[1].Alarm.Level==3 && !board.Main.Get<Button>("CopyAlert").IsEnabled,"obstruction cancels one local alert and blocks stale copy");
                board.Poll(capture);
                Check(board.Areas[0].Paused=="" && demoLocal.Audible==0 && !board.Areas[0].Stable,"restored list starts confirmation from scratch");
                for(int wait=0;wait<80 && !board.Main.Get<Button>("CopyAlert").IsEnabled;wait++){
                    System.Threading.Thread.Sleep(60);board.Poll(capture);
                }
                Check(board.Main.Get<TextBox>("Message").Text=="Jita 4人 War Target Orange Sky nv","three regions deduplicated");
                var editor=board.Main.Get<TextBox>("Message");editor.Text="Jita 4 edited nv";board.Poll(capture);
                Check(editor.Text=="Jita 4 edited nv" && board.Main.Get<Button>("ResetMessage").IsEnabled,"stable draft survives polling");
                nav("ResetMessage");
                Check(editor.Text=="Jita 4人 War Target Orange Sky nv" && board.Main.FindName("CopyKey")==null,"click to restore, no alert shortcut");
                Check(stored.Zones[0].Location.Manual=="Jita","location persistence");
                board.Main.Get<Button>("Toggle").Content="停止监控";
                var strip=board.Main.Get<System.Windows.Controls.Primitives.UniformGrid>("GroupStrip");
                Check(strip.Children.Count==1 && tactical.Chart.Local[jita.Id]==4,"three views one local badge");
                foreach(var view in board.Areas)view.Live.Population=27;
                board.RefreshReport();
                Check(board.Main.Get<TextBlock>("Population").Text=="本地 27" && board.Main.Get<TextBox>("Message").Text=="Jita 4人 War Target Orange Sky nv","population distinct from threat count, never summed");
                board.Areas[0].Live.Population=28;board.RefreshReport();
                Check(board.Main.Get<TextBlock>("Population").Text=="本地 待核对" && tactical.Chart.Local[jita.Id]==4,"inconsistent counts do not change alarms");
                board.Areas[0].Live.Population=27;board.RefreshReport();
                Render(board.Main,"results");
                board.Areas[2].Zone.Location.Manual="jita";
                board.RefreshReport();
                Check(!board.Main.Get<Button>("Next").IsEnabled,"case insensitive system grouping");
                board.Areas[2].Zone.Location.Manual="Amarr";board.Poll(capture);
                Check(!tactical.Chart.Local.ContainsKey(atlas.Find("Amarr").Id),"no old roster on first frame after travel");
                board.Poll(capture);
                Check(strip.Children.Count==2 && tactical.Chart.Local.Count==2,"two simultaneous local groups");
                board.Areas[0].Source=(IntPtr)41;board.Areas[2].Source=(IntPtr)42;
                board.RememberClient((IntPtr)42,"Pilot Two");board.RefreshReport();
                Check(editor.Text.StartsWith("Amarr 4人 ") && board.DefaultLocationSystem(new Place())=="Amarr","focus picks the client's full roster and location, not a map click");
                editor.Text="Amarr draft nv";board.RememberClient((IntPtr)41,"Pilot One");board.RefreshReport();
                Check(editor.Text=="Amarr draft nv" && board.DefaultLocationSystem(new Place())=="Jita","changing focused client preserves manual edits");
                nav("ResetMessage");board.RememberClient((IntPtr)42,"Pilot Two");board.RefreshReport();
                board.RememberClient((IntPtr)41,"Pilot One");board.RefreshReport();
                Check(editor.Text.StartsWith("Jita 4人 "),"switch back to first matching group");
                board.Areas[0].Source=board.Areas[2].Source=IntPtr.Zero;
                board.ApplyFontStyle("cute",false);board.ApplyTheme("cotton",false);
                Render(board.Main,"theme-cotton-zones");
                board.ApplyFontStyle("default",false);board.ApplyTheme("carbon",false);
                ((Button)strip.Children[1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(tactical.Chart.Selected==atlas.Find("Amarr") && board.Main.Get<Button>("SetPlace").Visibility==Visibility.Visible,"monitor group selects map and shows SetPlace");
                Check(board.Main.Get<TextBox>("Message").Text.StartsWith("Amarr 4人 "),"separate systems");
                tactical.Select(jita,true);
                Check(board.Main.Get<TextBox>("Message").Text.StartsWith("Amarr 4人 "),"map browsing does not redirect copy target");
                settings.RedOnly=true;
                board.Poll(capture);board.Poll(capture);
                Check(board.Main.Get<TextBox>("Message").Text.StartsWith("Amarr 4人 ") && board.Areas[2].Alarm.Confirmed==2,"all four colors despite audio filter");
                settings.RedOnly=false;
                board.Poll(a=>a.Id==3?new Bitmap(168,174):capture(a));
                Check(!board.Main.Get<Button>("CopyAlert").IsEnabled && !tactical.Chart.Local.ContainsKey(atlas.Find("Amarr").Id),"lost region suppresses alert");
                board.Poll(capture);board.Poll(capture);
                board.Main.Get<Button>("LookupTab").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Render(board.Main,"lookup");
                Check(board.Main.Get<Border>("IntelPanel").Visibility==Visibility.Visible && board.Main.Get<Border>("Drawer").Visibility==Visibility.Visible,"query alongside monitoring");
                for(int k=0;k<4;k++){
                    var extra=batch.Items[1].Copy();
                    extra.X+=600+k*200;
                    board.Commit(null,extra);
                }
                for(int index=3;index<7;index++)board.Areas[index].Zone.Location.Manual=new[]{"Tama","Perimeter","Uedama","NFM-0V"}[index-3];
                board.Poll(capture);board.Poll(capture);
                for(int step=0;step<4;step++)board.Main.Get<Button>("Next").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(board.Main.Get<TextBlock>("SystemName").Text=="NFM-0V" && strip.Children.Count==2,"page to sixth monitor group");
                board.Main.Get<Button>("Next").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(board.Main.Get<TextBlock>("SystemName").Text=="Jita","wrap around monitor groups");
                Render(board.Main,"many");
                Check(board.Main.Get<ScrollViewer>("ZoneScroll").ScrollableHeight>0,"scrolling list");
                var seven=Settings.Parse(codec.Serialize(settings));
                Check(seven.Zones.Count==7 && seven.Zones.Last().Id==7,"restore seven areas");
                while(board.Areas.Count>3)board.Remove(board.Areas.Last());
                var third=board.Areas[2];
                board.Remove(board.Areas[1]);
                Check(board.Areas.Count==2 && board.Areas[1]==third && third.Alarm.Level==3,"remove middle without reset");
                var replacement=third.Zone.Copy();replacement.X=500;
                board.Commit(third,replacement);
                Check(settings.Zones[1].X==500 && settings.Zones[1].Id==3 && third.Alarm.Level==0,"reselect");
                var enabled=third.Card.Get<CheckBox>("Enable");
                enabled.IsChecked=false;enabled.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                board.Poll(capture);board.Poll(capture);
                Check(!third.Zone.Enabled && board.Main.Get<TextBlock>("State").Text.Contains("1 区"),"disabled area ignored");
                board.Remove(third);board.Remove(board.Areas[0]);
                Check(tactical.Chart.Local.Count==0 && !board.Main.Get<Button>("CopyAlert").IsEnabled,"clear local map markers and copy state");
                Check(board.Areas.Count==0 && settings.Zones.Count==0 && board.Main.Get<StackPanel>("NoZones").Visibility==Visibility.Visible,"clear regions");
            }
        }
    }
}
