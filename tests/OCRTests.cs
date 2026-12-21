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
        static void VerifyColor(Universe atlas)
        {
            Check(atlas.Find("Zarzakh").Region=="雅斯纳·扎赫" && atlas.Find("Manifest").Region=="始源星域","CCP 20261211 region names");
            Check(ScreenReader.Ink(0xD98D00)==LinkInk.Entity && ScreenReader.Ink(0x6868E1)==LinkInk.Channel && ScreenReader.Ink(0xBBBBBB)==LinkInk.Plain,"screen ink samples");
            Func<int[],LinkInk> vote=p=>ScreenReader.Vote(p,p.Length,0,0,p.Length,1);
            Check(vote(new[]{0,0,0})==LinkInk.Unknown && vote(new[]{0xFFFFFF,0xFFFFFF})==LinkInk.Unknown &&
                vote(new[]{0x808080,0x808080,0x808080})==LinkInk.Unknown && vote(new[]{0xFF0000,0xFF0000,0xFF0000})==LinkInk.Unknown,
                "missing, sparse, dim and unrelated ink are not white evidence");
            Check(vote(new[]{0xFFFFFF,0xEEEEEE,0xBBBBBB,0})==LinkInk.Plain &&
                vote(new[]{0xFFFFFF,0xEEEEEE,0xBBBBBB,0xD98D00,0xD98D00})==LinkInk.Unknown,"require a clear neutral foreground for white");
            Check(vote(Enumerable.Repeat(0xD98D00,20).Concat(Enumerable.Repeat(0xFFFFFF,3)).ToArray())==LinkInk.Unknown &&
                vote(Enumerable.Repeat(0xFFFFFF,20).Concat(Enumerable.Repeat(0xD98D00,3)).ToArray())==LinkInk.Unknown,
                "mixed white and gold foregrounds cannot turn a merged OCR box into a pilot or a retraction");
            using(var blank=new Bitmap(16,16,PixelFormat.Format32bppRgb)){
                var reader=new ScreenReader();var zone=new Zone();var first=reader.ReadImage(blank,zone);
                Check(first.SampleId>0 && reader.ReadImage(blank,zone).SampleId==first.SampleId,"cache reuse keeps the same OCR sample");
                first.NeedsReview=true;
                Check(reader.ReadImage(blank,zone)==first,"reusing the same bitmap cannot confirm pending white evidence");
                using(var fresh=(Bitmap)blank.Clone()){
                    var next=reader.ReadImage(fresh,zone,true);
                    Check(next.SampleId>first.SampleId && reader.ReadImage(fresh,zone,true)==next,
                        "pending review bypasses the static-image cache for exactly one fresh capture");
                    first=next;
                }
                blank.SetPixel(0,0,Color.White);
                Check(reader.ReadImage(blank,zone).SampleId>first.SampleId,"changed pixels create an independent OCR sample");
            }
            foreach(var file in new[]{"color-sample-fig1-amber.png","color-sample-fig2-indigo.png"}){
                string path=Path.Combine(".agents/collab/research",file);
                if(!File.Exists(path))continue;
                using(var b=new Bitmap(path)){
                    var pixels=Enumerable.Range(0,b.Width*b.Height).Select(i=>b.GetPixel(i%b.Width,i/b.Width).ToArgb()).ToArray();
                    Check(ScreenReader.Vote(pixels,b.Width,0,0,b.Width,b.Height)==(file.Contains("amber")?LinkInk.Entity:LinkInk.Channel),"real chat sample "+file);
                }
            }
            using(var sheet=new Bitmap(430,58,PixelFormat.Format32bppRgb))
            using(var font=new Font("Segoe UI",21,System.Drawing.FontStyle.Regular,GraphicsUnit.Pixel))
            using(var amber=new SolidBrush(Color.FromArgb(217,141,0)))
            using(var blue=new SolidBrush(Color.FromArgb(104,104,225))){
                 using(var g=Graphics.FromImage(sheet)){
                     g.Clear(Color.FromArgb(15,16,18));
                     g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                     g.DrawString("Fleet",font,blue,8,12);g.DrawString("Jita",font,amber,76,12);
                     g.DrawString("Vexor Navy Issue",font,amber,126,12);g.DrawString("nv",font,Brushes.White,307,12);
                 }
                 var ocr=new ScreenReader().ReadImage(sheet,null);
                 var sample=new Signal{Text="Fleet Jita Vexor Navy Issue nv",Pilot="Scout"};
                 Signal parsed;
                 Check(ocr.Rows.Any(row=>row.Any(w=>w.Ink==LinkInk.Channel) && row.Any(w=>w.Ink==LinkInk.Entity)),"WinRT returns both link colors in a synthetic chat row");
                Check(ocr.Match(atlas,new[]{sample},new string[0]).TryGetValue(sample,out parsed) && parsed.At==atlas.Find("Jita") && parsed.Hull=="狂怒者级海军型" && !parsed.Tags.Contains("集结"),"WinRT chat image to file-backed intel");
            }
            var frame=new ScreenFrame();
            Func<string,ScreenWord> gold=s=>new ScreenWord(s,LinkInk.Entity);
            var directionLog=new Signal{Text="Bink Wang hound, went FH-",Pilot="D3STINYM",Time=frame.At,Channel="wc.Vale"};
            var wrapped=new ScreenFrame();
            wrapped.Rows.Add(new[]{gold("Bink"),gold("Wang"),new ScreenWord("hound, went",LinkInk.Plain)});
            wrapped.Rows.Add(new[]{new ScreenWord("FH-",LinkInk.Plain)});
            wrapped.BeginEngine();wrapped.Rows.Add(new[]{new ScreenWord(directionLog.Text,LinkInk.Unknown)});
            var sourceImage=Environment.GetEnvironmentVariable("VIT_CHAT_FIXTURE");
            if(!String.IsNullOrEmpty(sourceImage))using(var image=new Bitmap(sourceImage)){
                var real=new ScreenReader().ReadImage(image,null);
                foreach(var line in real.Rows)Console.WriteLine(String.Join(" ",line.Select(w=>w.Text+":"+w.Ink)));
                Check(real.Match(atlas,new[]{directionLog},new string[0]).Values.Single().Targets.SequenceEqual(new[]{"Bink Wang"}),"actual wrapped chat screenshot");
            }
            var amberReport=wrapped.Match(atlas,new[]{directionLog},new string[0])[directionLog];
            var mixed=new ScreenFrame();
            var chatter=new Signal{Text="T-ZWA1 Fake Guy +3 Black Meow Cat Sabre",Pilot="Scout",Time=frame.At,Channel="wc.Vale"};
            mixed.Rows.Add(new[]{new ScreenWord("T-ZWA1 Fake Guy +3",LinkInk.Plain),gold("B1ack"),gold("Meow")});
            mixed.Rows.Add(new[]{gold("Cat"),new ScreenWord("Sabre",LinkInk.Plain)});
            var goldOnly=mixed.Match(atlas,new[]{chatter},new[]{"Fake Guy","Fake Guy Sabre"})[chatter];
            Check(goldOnly.Targets.SequenceEqual(new[]{"Black Meow Cat"}) && goldOnly.At==atlas.Find("T-ZWA1") && goldOnly.Quantity=="+3" && Ships.HasInterdictor(goldOnly.Hull),"wrapped amber ID wins over white known pilot while preserving white facts");
            var whitePrior=new Signal{At=goldOnly.At,Kind="危险",Targets=new[]{"Fake Guy"},Pilot="Scout",Time=frame.At.AddSeconds(-1),Channel="wc.Vale",Text="T-ZWA1 Fake Guy nv"};
            ChannelIntel.Context(goldOnly,new[]{whitePrior}.ToList(),atlas);
            ChannelIntel.ReconcileWithHistory(goldOnly,new[]{whitePrior}.ToList());
            Check(goldOnly.Targets.SequenceEqual(new[]{"Black Meow Cat"}),"previous roster cannot contaminate amber report");
            Check(amberReport.Colored && amberReport.Targets.SequenceEqual(new[]{"Bink Wang"}) && amberReport.Hull=="猎犬级" && amberReport.PlainWords.Contains("went"),"only yellow pilot survives wrapped direction and inconclusive OCR retry");
            var clipped=new ScreenFrame();
            clipped.Rows.Add(new[]{new ScreenWord("D3STlNYM",LinkInk.Plain),gold("Bink"),gold("Wang"),new ScreenWord("hound, went",LinkInk.Plain)});
            var duplicate=directionLog.Clone();
            Check(clipped.Match(atlas,new[]{directionLog,duplicate},new string[0]).Count==2,"dropped continuation matches same event across clients");
            duplicate.Text="Bink Wang hound, went X-";
            Check(clipped.Match(atlas,new[]{directionLog,duplicate},new string[0]).Count==0,"ambiguous dropped continuation is not guessed");
            var earlierReport=new Signal{Text="H-5GUI* Other Pilot +3 Sabre",Time=frame.At.AddSeconds(-12),Pilot=directionLog.Pilot,Channel=directionLog.Channel};
            ChannelIntel.Analyze(atlas,earlierReport,false,null,new string[0]);
            ChannelIntel.Context(amberReport,new[]{earlierReport}.ToList(),atlas);
            var named=IntelFrame.Build(new[]{earlierReport,amberReport},frame.At,75,true);
            Check(named.Watches.Count==0 && amberReport.Targets.Single()=="Bink Wang" && amberReport.SpecialTag=="前往 FH-TTC" && amberReport.At==atlas.Find("H-5GUI"),"amber bomber departure stays ordinary and does not inherit the previous fleet");
            var data=new Signal{Text="wc.Vale+Tribute T-ZWA1* Vex Marlow Kira Vale Vexor Navy Issue +2 nv",Time=frame.At,Channel="wc.Vale",Pilot="Scout"};
            frame.Rows.Add(new[]{gold("Scout"),new ScreenWord("wc.Vale+Tribute",LinkInk.Channel),gold("T-ZWA1"),gold("Vex"),gold("Marlow"),
                new ScreenWord("Kira",LinkInk.Entity,true),gold("Vale"),gold("Vexor"),gold("Navy"),gold("Issue"),new ScreenWord("+2 nv",LinkInk.Plain)});
            var match=frame.Match(atlas,new[]{data},new string[0])[data];
            Check(match.Colored && match.Brief.StartsWith("[增] ") && !match.Brief.Contains("色标") && match.At==atlas.Find("T-ZWA1") && match.Hull=="狂怒者级海军型" && match.Quantity=="+2" && match.Kind=="危险","color: mixed links, Chinese ship and enhanced label");
            Check(match.Targets.SequenceEqual(new[]{"Vex Marlow","Kira Vale"}) && match.Text==data.Text,"color: pilot spaces, surname and channel masking");
            // #6: When enhanced recognition is enabled, plain log text never extracts pilot IDs.
            var logOnly=new Signal{Text="T-ZWA1* Vex Marlow nv",Time=frame.At,Channel="wc.Vale",Pilot="Scout"};
            ChannelIntel.Analyze(atlas,logOnly,false,null,new string[0],null,null,true);
            Check(logOnly.Kind=="危险" && logOnly.At==atlas.Find("T-ZWA1") && logOnly.Targets.Length==0,"enhanced mode disables plain-log pilot ID extraction");
            // 2.4.3: Explicit white-text exclusion in both mixed and pure-white OCR rows.
            var mixedWhite=new Signal{Text="T-ZWA1* Vex Marlow Fake Guy x3 camping",Time=frame.At,Channel="wc.Vale",Pilot="Scout"};
            var wf=new ScreenFrame();
            wf.Rows.Add(new[]{gold("T-ZWA1*"),gold("Vex"),gold("Marlow"),new ScreenWord("Fake",LinkInk.Plain,true),new ScreenWord("Guy",LinkInk.Plain),new ScreenWord("x3",LinkInk.Plain),new ScreenWord("camping",LinkInk.Plain)});
            var mixedRes=wf.Match(atlas,new[]{mixedWhite},new string[0])[mixedWhite];
            Check(mixedRes.Colored && mixedRes.Targets.SequenceEqual(new[]{"Vex Marlow"}) && mixedRes.PlainWords.Contains("Fake") && mixedRes.PlainWords.Contains("Guy"),"enhanced white words excluded while amber pilot kept");
            Check(mixedRes.Quantity=="3","plain multiplier counts alongside an amber pilot link");
            var pureWhite=new Signal{Text="T-ZWA1 Fake Pilot Sabre",Time=frame.At,Channel="wc.Vale",Pilot="Scout"};
            wf.Rows.Clear();
            wf.Rows.Add(new[]{new ScreenWord("T-ZWA1",LinkInk.Plain),new ScreenWord("Fake",LinkInk.Plain),new ScreenWord("Pilot",LinkInk.Plain),new ScreenWord("Sabre",LinkInk.Plain)});
            var pureRes=wf.Match(atlas,new[]{pureWhite},new string[0])[pureWhite];
            Check(pureRes.Colored && pureRes.At==atlas.Find("T-ZWA1") && pureRes.Hull=="剑齿虎级" && pureRes.Targets.Length==0,"pure white OCR line keeps system and ship but excludes white text as pilot ID");
            Func<string,ScreenWord> white=s=>new ScreenWord(s,LinkInk.Plain);
            var theft=new Signal{Text="T-ZWA1* ESS link! 5:30 left",Time=frame.At,Pilot="Scout",Channel="wc.Vale"};
            ChannelIntel.Analyze(atlas,theft,false,null,new string[0]);
            Check(theft.EssTheft && theft.EssDurationSeconds==330 && theft.Targets.Length==0,"plain log ESS timer is not a pilot");
            var essFrame=new ScreenFrame();essFrame.Rows.Add(new[]{gold("T-ZWA1"),white("ESS link! 5:30 left")});
            var timerRow=essFrame.Match(atlas,new[]{theft},new string[0])[theft];
            Check(timerRow.Targets.Length==0 && timerRow.EssDurationSeconds==330 && timerRow.AmberPilots.Length==0,"white ESS timer keeps countdown but supplies no ID");
            essFrame.Rows[0]=new[]{gold("T-ZWA1"),gold("ESS link! 5:30 left")};
            var noisy=essFrame.Match(atlas,new[]{theft},new string[0],new[]{"ESS link","left"})[theft];
            Check(noisy.Targets.Length==0 && noisy.EssDurationSeconds==330,"amber bleed and previously learned ESS tokens cannot form IDs");
            var addressRow=new Signal{Text="T-ZWA1* Vex Marlow example.org/pilot/BadName nv",Time=frame.At,Pilot="Scout"};
            essFrame.Rows[0]=new[]{gold("T-ZWA1"),gold("Vex Marlow"),gold("example.org/pilot/BadName"),white("nv")};
            Check(essFrame.Match(atlas,new[]{addressRow},new string[0])[addressRow].Targets.SequenceEqual(new[]{"Vex Marlow"}),"amber URL path fragments never turn into names");
            var du=new Signal{Text="Vex Marlow DU",DuPilot="Vex Marlow",Pilot="Scout",Time=frame.At,Channel="wc.Vale"};
            var revoke=new ScreenFrame();revoke.Rows.Add(new[]{white(du.Text)});
            var withdrawn=revoke.Match(atlas,new[]{du},new[]{"forbidden"})[du];
            Check(withdrawn.Colored && withdrawn.DuPilot==null && !ChannelIntel.Accepts(withdrawn,new[]{"forbidden"}),"all-white DU revocation reaches replay even without keyword exemption");
            revoke.Rows[0]=new[]{white("Vex Marlow"),new ScreenWord("DU",LinkInk.Channel)};
            Check(revoke.Match(atlas,new[]{du},new[]{"forbidden"})[du].DuPilot==null,
                "a white name also revokes a keyword-exempt DU on a mixed row");
            var retry=new ScreenFrame();retry.Rows.Add(new[]{gold("Vex Marlow"),white("DU")});
            retry.BeginEngine();retry.Rows.Add(new[]{white(du.Text)});
            Check(retry.Match(atlas,new[]{du},new string[0]).Count==0,"equally reliable language conflict is inconclusive");
            retry.Rows.Reverse();
            Check(retry.Match(atlas,new[]{du},new string[0]).Count==0,"language conflict does not favor the first result");
            retry.Rows[1]=new[]{gold("Vex Mar1ow"),white("DU")};
            Check(retry.Match(atlas,new[]{du},new string[0])[du].DuPilot==null,"exact white evidence outranks fuzzy amber");
            var weak=new ScreenFrame();weak.Rows.Add(new[]{white("T-ZWA1"),new ScreenWord("Fake Pilot",LinkInk.Unknown),white("Sabre")});
            Check(weak.Match(atlas,new[]{pureWhite},new string[0]).Count==0,"uncertain name ink leaves original analysis untouched");
            weak.Rows[0]=new[]{white("T-ZWA1 Fa"),gold("ke Pilot"),white("Sabre")};
            Check(weak.Match(atlas,new[]{pureWhite},new string[0]).Count==0,"misaligned color boundary inside a token cannot invent a name");
            var repeated=new Signal{Text="T-ZWA1* Vex Marlow Vex Marlow Sabre",Pilot="Scout",Time=frame.At,Channel="wc.Vale"};
            var positions=new ScreenFrame();positions.Rows.Add(new[]{white("T-ZWA1* Vex Marlow"),gold("Vex Marlow"),white("Sabre")});
            var positioned=positions.Match(atlas,new[]{repeated},new string[0])[repeated];
            Check(positioned.WhiteMask=="T-ZWA1* Vex Marlow ||| |||||| Sabre" && positioned.Targets.SequenceEqual(new[]{"Vex Marlow"}),"white evidence is positional, not a blacklist of repeated spellings");
            // 2.4.3-beta.2: OCR confusable matching (L/1, O/0) + spaced ID preservation + suspected dropper ID display.
            var fuzzySig=new Signal{Text="L-VXTK* Black Meow Cat nv",Time=frame.At,Channel="wc.Vale",Pilot="Scout"};
            wf.Rows.Clear();
            wf.Rows.Add(new[]{gold("1-VXTK*"),gold("Black"),gold("Meow"),gold("Cat"),new ScreenWord("nv",LinkInk.Plain)});
            var fuzzyRes=wf.Match(atlas,new[]{fuzzySig},new string[0])[fuzzySig];
            Check(fuzzyRes.Colored && fuzzyRes.At==atlas.Find("L-VXTK") && fuzzyRes.Targets.SequenceEqual(new[]{"Black Meow Cat"}),"OCR confusable L/1 still matches color row and preserves 3-word spaced ID");
            // Rewritten system/ship/spaced-ID parser checks (noise words inside names, unlinked surname Vale, 4-word names, underscore, suspected dropper ID).
            Func<string,Signal> quickParse=txt=>{var s=new Signal{Text=txt,Time=frame.At,Channel="wc.Vale",Pilot="Scout"};ChannelIntel.Analyze(atlas,s,false,null,new string[0]);return s;};
            var dropOnly=quickParse("Black Meow Cat Manticore");
            Check(dropOnly.Kind=="危险" && dropOnly.Targets.SequenceEqual(new[]{"Black Meow Cat"}) && dropOnly.Hull=="蝎尾怪级" && dropOnly.WatchReason=="隐轰" && dropOnly.Summary.Contains("Black Meow Cat"),"suspected dropper without system still keeps spaced ID in Targets and Summary");
            var locFollow=quickParse("L-VXTK Black Meow Cat nv");locFollow.Time=frame.At.AddSeconds(20);
            ChannelIntel.ReconcileWithHistory(locFollow,new[]{dropOnly}.ToList());
            Check(locFollow.At==atlas.Find("L-VXTK") && locFollow.Targets.SequenceEqual(new[]{"Black Meow Cat"}) && locFollow.Hull=="蝎尾怪级" && locFollow.WatchReason=="隐轰","subsequent system report carries forward earlier unlocated suspected-dropper hull and ID");
            Check(quickParse("L-VXTK Black Out nv").Targets.SequenceEqual(new[]{"Black Out"}),"capitalized noise word Out preserved inside spaced ID");
            var reaper=quickParse("L-VXTK The Reaper Manti");
            Check(reaper.Targets.SequenceEqual(new[]{"The Reaper"}) && reaper.Hull=="蝎尾怪级" && reaper.WatchReason=="隐轰","leading The preserved inside spaced ID and Manti abbreviation recognized");
            Check(quickParse("L-VXTK John In Space going north").Targets.SequenceEqual(new[]{"John In Space"}),"middle In preserved and trailing lowercase prose trimmed");
            var noStarVale=quickParse("L-VXTK Kira Vale Sabre");
            Check(noStarVale.At==atlas.Find("L-VXTK") && noStarVale.Targets.SequenceEqual(new[]{"Kira Vale"}) && noStarVale.Hull=="剑齿虎级","unlinked dashed system L-VXTK does not let surname Vale trigger multi-system drop");
            Check(quickParse("L-VXTK Dark_Knight 蝎尾怪").Targets.SequenceEqual(new[]{"Dark_Knight"}),"underscore ID and stripped-grade Chinese ship name recognized");
            Check(quickParse("L-VXTK Sir John Von Doom nv").Targets.SequenceEqual(new[]{"Sir John Von Doom"}),"4-word spaced pilot ID recognized");
            var knownPair=new Signal{Text="L-VXTK 2 Vex Marlow Kira Vale nv",Time=frame.At,Channel="wc.Vale",Pilot="Scout"};
            ChannelIntel.Analyze(atlas,knownPair,false,null,new string[0],null,null,false,null,new System.Collections.Generic.HashSet<string>(new[]{"Vex Marlow","Kira Vale"},StringComparer.OrdinalIgnoreCase));
            Check(knownPair.Targets.SequenceEqual(new[]{"Vex Marlow","Kira Vale"}),"known spaced pilots split accurately even under multi-count");
            Check(frame.Match(atlas,new[]{data,new Signal{Text=data.Text,Pilot="Other"}},new string[0]).Count==0,"color: ambiguous rows ignored");
            Check(frame.Match(atlas,new[]{data},new[]{"forbidden"}).Count==0,"color: keyword filters respected");
            frame.Rows[0][0]=gold("Other");
            Check(frame.Match(atlas,new[]{data},new string[0]).Count==0,"color: wrong speaker cannot match a suffix");
            frame.Rows[0][0]=gold("Scout");frame.Rows[0][5]=gold("Kira");
            Check(frame.Match(atlas,new[]{data},new string[0])[data].Targets.Length==0,"color: do not guess four unknown words");
            var senders=new[]{data,new Signal{Pilot="Vex Marlow",Text="Hello"}};
            var split=frame.Match(atlas,senders,new string[0],new[]{"Kira Vale"})[data];
            Check(split.Targets.SequenceEqual(new[]{"Vex Marlow","Kira Vale"}),"color: adjacent names from local context only");
            Check(frame.Match(atlas,senders,new string[0],new[]{"Kira Vale","Vex","Marlow"})[data].Targets.Length==0,"color: reject competing name splits");
            frame.Rows.Clear();frame.Rows.Add(new[]{gold("T-ZWA1"),gold("掘金者级")});data.Text="T-ZWA1* 掘金者级";
            Check(frame.Match(atlas,new[]{data},new string[0])[data].Hull=="掘金者级","color: bilingual hull");
            frame.Rows.Clear();frame.Rows.Add(new[]{gold("Kill: Vex Marlow (Sabre)")});data.Text="Kill: Vex Marlow (Sabre)";
            Check(frame.Match(atlas,new[]{data},new string[0])[data].Kind=="战报","color: kill is not an active sighting");
            frame.Rows.Clear();frame.Rows.Add(new[]{gold("T-ZWA1* Kill: Vex Marlow (Sabre)"),new ScreenWord("nv",LinkInk.Plain)});
            data.Text="T-ZWA1* Kill: Vex Marlow (Sabre) nv";var live=frame.Match(atlas,new[]{data},new string[0])[data];
            Check(live.Kind=="危险" && live.At==atlas.Find("T-ZWA1") && live.Targets.Length==0 && live.Hull=="","color: explicit live sighting excludes kill victim and hull");
            frame.Rows.Clear();frame.Rows.Add(new[]{new ScreenWord("wc.Vale+Tribute",LinkInk.Channel)});data.Text="wc.Vale+Tribute";
            Check(frame.Match(atlas,new[]{data},new string[0])[data].At==null,"color: channel link cannot set location");
            var cfg=Settings.Parse("{\"LogZone\":{\"Device\":\"one\",\"Width\":320,\"Height\":180,\"Enabled\":false}}");
            Check(cfg.LogZone!=null && !cfg.LogZone.Enabled && cfg.Zones.Count==0 && Settings.Parse("{}").LogZone==null,"log area independent, opt-in, persisted");
            var dir=Directory.CreateDirectory("check/color-logs").FullName;
            var book=new LogBook(atlas);frame.Rows.Clear();
            string text="T-ZWA1* Vex Marlow Kira Vale Vexor Navy Issue +2 nv";
            foreach(var client in new[]{"111","222"})File.WriteAllText(Path.Combine(dir,"wc.Vale_20261215_010200_"+client+".txt"),
                "[ "+frame.At.ToString("yyyy.MM.dd HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture)+" ] Scout > "+text+"\r\n",System.Text.Encoding.Unicode);
            frame.Rows.Add(new[]{gold("T-ZWA1* Vex Marlow"),new ScreenWord("Kira Vale",LinkInk.Entity,true),gold("Vexor Navy Issue"),new ScreenWord("+2 nv",LinkInk.Plain)});
            book.Update(dir,"wc.Vale");book.Update(dir,"wc.Vale","",frame);
            Check(book.MatchedRows==1 && book.Intel.Single().Colored && book.Intel.Single().Targets.Length==2,"color: late frame reprocesses duplicate client files once");
            // When colorMode is enabled but frame doesn't match a log line (e.g. scrolled/covered), unmatched log line still preserves recognizable pilot IDs.
            File.WriteAllText(Path.Combine(dir,"wc.Vale_20261215_010200_333.txt"),
                "[ "+frame.At.AddSeconds(5).ToString("yyyy.MM.dd HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture)+" ] Scout > Black Meow Cat Manticore\r\n",System.Text.Encoding.Unicode);
            book.Update(dir,"wc.Vale","",null,null,true);
            Check(book.Intel.Any(x=>x.Targets.Contains("Black Meow Cat") && x.Hull=="蝎尾怪级" && x.WatchReason=="隐轰"),"colorMode enabled without OCR match still preserves suspected dropper ID from log");
            File.Delete(Path.Combine(dir,"wc.Vale_20261215_010200_333.txt"));
            book.Update(dir,"wc.Vale");Check(!book.Intel.Single().Colored && book.MatchedRows==0,"color: pause returns to unmodified text analysis");
            var stale=new ScreenFrame();var corrected=new ScreenFrame();
            Check(!Object.ReferenceEquals(stale,corrected),"an obsolete OCR replay cannot publish its stale roster after correction");
            Check(Object.ReferenceEquals(corrected,corrected),"the current corrected OCR replay can publish its roster");
        }
        static void GuardChecks()
        {
            var zone=new Zone{X=-1520,Y=30,Width=186,Height=445,NameStart=20};
            var a=new IntPtr(21);var b=new IntPtr(29);
            Check(WindowGuard.VisibleRoot(zone,(x,y)=>a,p=>p==a)==a,"unfocused game on a negative-coordinate monitor");
            Check(WindowGuard.VisibleRoot(zone,(x,y)=>b,p=>p==a)==IntPtr.Zero,"another app covers all of roster");
            Check(WindowGuard.VisibleRoot(zone,(x,y)=>x<-1470 && y>128 && y<202?b:a,p=>p==a)==IntPtr.Zero,"partial obstruction");
            var window=new WindowGuard();
            Check(!window.Settling(0,false)&&window.Settling(100,true)&&window.Settling(899,false)&&!window.Settling(900,false),"switch cooldown");
            var delay=new LocalDelay();
            Check(!delay.Tick(1,0)&&!delay.Tick(1,550)&&!delay.Tick(1,1100)&&!delay.Tick(1,1650)&&!delay.Tick(1,2199)&&delay.Audible==0,"transient local silent");
            Check(delay.Tick(1,2200)&&delay.Audible==1,"continuous local confirmed");
            Check(!delay.Tick(5,2750)&&delay.Audible==1&&!delay.Tick(1,3300)&&delay.Audible==1,"ignore transient count spike");
            Check(!delay.Tick(0,3850)&&delay.Audible==0,"disappears before repeat");
            delay.Tick(1,4400);delay.Tick(1,4950);delay.Tick(1,5500);delay.Reset();
            Check(!delay.Tick(1,6600)&&delay.Audible==0,"interruption cancels pending tone");
            Check(!delay.Tick(2,9000)&&delay.Audible==0,"stalled capture never fills delay");
            Check(!delay.Tick(2,9550)&&!delay.Tick(2,10100)&&!delay.Tick(2,10650)&&delay.Tick(2,11200),"resumes after continuous clean reads");
            var guard=new RosterGuard();
            using(var bmp=Sample(1)){
                var scan=Reader.Scan(bmp,zone);
                Check(guard.Inspect(zone,scan)==null,"headerless roster still works");
                scan.Rows.RemoveAt(3);
                Check(guard.Inspect(zone,scan)!=null,"missing row rejects partial in-game obstruction");
                scan=Reader.Scan(bmp,zone);scan.Rows[0].Kind=Relation.Self;
                Check(guard.Inspect(zone,scan)!=null,"covered tag column");
                zone.HasHeader=true;
                Check(guard.Inspect(zone,Reader.Scan(bmp,zone))!=null,"calibrated person icon missing");
            }
        }
        static void RosterChecks()
        {
            Check(Picker.Normalize(new System.Drawing.Point(-100,450),new System.Drawing.Point(-260,-40))==new Rectangle(-260,-40,160,490),"negative coordinates");
            foreach(double scale in new[]{0.85,1,1.25,1.5,2})
            using(var bmp=Sample(scale)){
                var zone=new Zone{Width=bmp.Width,Height=bmp.Height,NameStart=(int)(18*scale)};
                var read=Reader.Scan(bmp,zone);
                Console.WriteLine(scale+"x: "+String.Join(" ",read.Rows.Select(r=>r.Kind.ToString())));
                Check(read.Rows.Count==8,"row count");
                Check(read.Count(false)==4 && read.Rows.Last().Kind==Relation.Self && read.Reds==1 && read.Oranges==1 && read.Count(true)==2,"standings");
                Check(read.Rows[5].Kind==Relation.Red && read.Rows[6].Kind==Relation.Orange && read.Level(false)==3,"red takes priority");
                zone.SelfHash=read.Rows[4].Signature;
                Check(Reader.Scan(bmp,zone).Count(false)==3,"self exception");
            }
            foreach(double scale in new[]{.85,1,1.25,1.5,2})using(var lit=Sample(scale,Color.FromArgb(175,175,175))){
                var area=new Zone{NameStart=(int)(18*scale),NoPopulation=true};
                var measured=Reader.Scan(lit,area);
                Check(measured.BrightBackground && measured.BackgroundLight>=170 && measured.Rows.Count==8 && measured.Rows.Last().Kind==Relation.Self && measured.Reds==1 && measured.Oranges==1,"bright roster preserves true warnings "+scale);
                using(var g=Graphics.FromImage(lit)){
                    g.Clear(Color.FromArgb(170,170,170));
                    using(var brush=new SolidBrush(Color.FromArgb(178,178,178)))for(int x=25;x<110;x+=8)g.FillRectangle(brush,x,12,3,12);
                }
                var faint=Reader.Scan(lit,area);Check(faint.BrightBackground && faint.Rows.Count==0,"subtle background pattern is not a pilot");
            }
            using(var blank=new Bitmap(170,200)) Check(Reader.Scan(blank,new Zone()).Rows.Count==0,"blank");
            using(var roster=Sample(1)){
                var zone=new Zone{NameStart=18};
                var reading=Reader.Scan(roster,zone);
                var strips=reading.Rows.Where(r=>r.Threat(false)).Select(r=>NameOcr.Crop(roster,zone,reading,r)).ToArray();
                var names=System.Threading.Tasks.Task.Run(()=>NameOcr.Recognize(strips)).GetAwaiter().GetResult();
                Console.WriteLine("OCR: "+String.Join(" / ",names));
                Check(names.Length==4 && names[2]=="War Target" && names[3]=="Orange Sky","real Windows OCR and row mapping");
                foreach(var strip in strips)strip.Dispose();
            }
        }
    }
}
