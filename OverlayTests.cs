using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LocalWatch
{
    partial class Tests
    {
        static string OverlayTestAlpha(string color,byte alpha)
        {
            return "#"+alpha.ToString("X2",System.Globalization.CultureInfo.InvariantCulture)+color.TrimStart('#').Substring(color.TrimStart('#').Length==8?2:0);
        }
        static System.Collections.Generic.IEnumerable<Drawing> BubbleDrawings(DrawingGroup group)
        {
            foreach(var part in group.Children){
                if(part is DrawingGroup){foreach(var child in BubbleDrawings((DrawingGroup)part))yield return child;}
                else yield return part;
            }
        }
        static void EssBubbleChecks(Universe atlas)
        {
            var at=atlas.Find("5ZO-NZ");var now=DateTime.UtcNow;
            var alert=new Signal{Time=now,At=at,Kind="危险",Text="5ZO-NZ ESS 3+",Quantity="3+",Jumps=18,Outbound=12,ShowOutbound=true,
                EssTheft=true,EssRaid=true,EssDurationSeconds=188,EssEndUtc=now.AddSeconds(188)};
            var frame=new IntelFrame();frame.EssAlerts.Add(at.Id,alert);
            var chart=new StarChart(atlas);chart.FitRegion(at);chart.SetIntel(frame,90);
            double fullHeight=0;
            foreach(int width in new[]{1100,260}){
                var size=new Size(width,680);chart.Measure(size);chart.Arrange(new Rect(size));chart.InvalidateVisual();chart.UpdateLayout();
                var image=new RenderTargetBitmap(width,680,96,96,PixelFormats.Pbgra32);image.Render(chart);
                var close=chart.CloseButtons.Single().Item1;
                var drawings=BubbleDrawings(VisualTreeHelper.GetDrawing(chart)).ToArray();
                var box=drawings.OfType<GeometryDrawing>().Where(g=>g.Geometry is RectangleGeometry && g.Pen!=null)
                    .Select(g=>g.Geometry.Bounds).Single(r=>Math.Abs(r.Right-close.Right-1)<.1 && Math.Abs(r.Top-close.Top+1)<.1);
                var natural=new FormattedText(alert.Place+" "+alert.JumpBadge+"  "+alert.EssTitle,System.Globalization.CultureInfo.CurrentUICulture,
                    FlowDirection.LeftToRight,Themes.ActiveUiTypeface,13,Brushes.White,1);
                var visible=String.Concat(drawings.OfType<GlyphRunDrawing>().Where(g=>box.Contains(g.GlyphRun.BaselineOrigin))
                    .Select(g=>new string(g.GlyphRun.Characters.ToArray()))).Replace(" ","");
                Check(visible.Contains("5ZO-NZ距我18跳/我到12跳ESS正在被抢夺") && visible.Contains("倒计时") && visible.Contains("3+人") && !visible.Contains("…"),
                    "ESS glyphs include complete status, jumps, countdown and count: "+visible);
                if(width==1100){
                    Check(box.Width>=natural.Width+77 && box.Width<natural.Width+82,"ESS reserves full heading plus clock and close");
                    fullHeight=box.Height;
                }else Check(box.Width<=width-12 && box.Height>fullHeight+10,"narrow ESS wraps above countdown");
                Check(box.Left>=5 && box.Right<width && chart.CloseAt(new Point(close.X+12,close.Y+12))==alert.BubbleKey,"ESS bubble stays on chart with active close");
                var crop=new CroppedBitmap(image,new Int32Rect((int)box.Left-3,(int)box.Top-3,(int)box.Width+7,(int)box.Height+7));
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(crop));
                using(var file=File.Create("check/ess-"+width+".png"))png.Save(file);
            }
        }
        static void PilotAlignmentChecks(Universe atlas)
        {
            var at=atlas.Find("KX-2UI");
            var report=new Signal{At=at,Time=DateTime.UtcNow,Kind="危险",Targets=new[]{"JG52-111"},
                Jumps=22,Outbound=10,ShowOutbound=true,Summary="船型不明",Text="KX-2UI JG52-111 nv"};
            var frame=new IntelFrame();frame.Bubbles.Add(report);
            var chart=new StarChart(atlas){AutoReviewEnabled=true};chart.FitRegion(at);chart.SetIntel(frame,90);
            var size=new Size(1100,680);chart.Measure(size);chart.Arrange(new Rect(size));
            foreach(int dpi in new[]{96,120,144,192}){
                report.Colored=dpi==120 || dpi==192;
                chart.InvalidateVisual();chart.UpdateLayout();
                double scale=dpi/96.0;
                var image=new RenderTargetBitmap((int)(size.Width*scale),(int)(size.Height*scale),dpi,dpi,PixelFormats.Pbgra32);
                image.Render(chart);
                var link=chart.PilotLinks.Single().Item1;var status=chart.ReviewMarks.Single().Item1;
                var arrow=chart.TagMenuButtons.Single().Item1;
                var cells=new[]{link,status}.Concat(chart.TagButtons.Select(t=>t.Item1)).ToList();
                if(report.Colored)cells.Add(new Rect(link.Right+2,link.Top,status.Left-link.Right-2,link.Height));
                Check(cells.All(r=>r.Top==arrow.Top && r.Height==arrow.Height),"one center for pilot, status and controls");
                var offsets=new System.Collections.Generic.List<double>();
                foreach(var cell in cells){
                    // Ignore the border and underline; sample foreground pixels, not the layout box.
                    int x=(int)Math.Ceiling((cell.Left+1)*scale),y=(int)Math.Ceiling((cell.Top+1)*scale);
                    int w=(int)Math.Floor((cell.Right-1)*scale)-x,h=(int)Math.Floor((cell.Bottom-1)*scale)-y;
                    var pixels=new byte[w*h*4];image.CopyPixels(new Int32Rect(x,y,w,h),pixels,w*4,0);
                    var ink=Enumerable.Range(0,h).Where(i=>Enumerable.Range(0,w).Any(j=>pixels[(i*w+j)*4+1]>100)).ToArray();
                    double delta=ink.Length==0?double.NaN:y+(ink.First()+ink.Last()+1)*.5-(arrow.Top+9)*scale;
                    offsets.Add(delta);
                    Check(Math.Abs(delta)<=1,
                        "visible glyphs centered at "+dpi+" DPI: "+cell+" rows "+String.Join(",",ink));
                }
                Check(offsets.Max()-offsets.Min()<=1,"pilot and tag ink centers differ by at most one pixel at "+dpi+" DPI");
                if(dpi!=144)continue;
                var close=chart.CloseButtons.Single().Item1;
                var crop=new CroppedBitmap(image,new Int32Rect((int)((link.Left-13)*scale),(int)((close.Top-4)*scale),
                    (int)((close.Right-link.Left+18)*scale),(int)(81*scale)));
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(crop));
                using(var file=File.Create("check/pilot-alignment.png"))png.Save(file);
            }
        }
        static void PilotIdentityChecks(Universe atlas)
        {
            var now=DateTime.UtcNow;var at=atlas.Find("4-HWWF");
            string[] names={"Ada","Ada II","Scout","Manual"};
            var report=new Signal{At=at,Time=now,Kind="危险",Text="4-HWWF",Colored=true,Targets=names};
            var frame=new IntelFrame();frame.Bubbles.Add(report);
            var chart=new StarChart(atlas){AutoReviewEnabled=true};chart.FitRegion(at);chart.SetIntel(frame,90);
            chart.PilotTags["Ada"]=PilotTag.Gang|PilotTag.Solo;
            chart.PilotTags["Manual"]=PilotTag.Dropper|PilotTag.Whaler;
            var confirmed=frame.Records["Ada"]=new CovertRecord{SeenTicks=now.Ticks,SystemId=at.Id,Hull="掘金者级",HullTicks=now.Ticks,
                Verification="部分核验 · 损失页失败",ReviewReason="本人触发",UntilTicks=now.AddMinutes(3).Ticks};
            confirmed.Merge(Threat.Classify(new Threat.ActivityTags{Black=26,BlackKnown=true}));
            frame.Records["Ada II"]=new CovertRecord{Rank=2,SeenTicks=now.AddMinutes(-1).Ticks,SystemId=atlas.Find("Jita").Id,ReviewReason="缺少角色 ID"};
            frame.Records["Scout"]=new CovertRecord{Rank=1,Blops=5,SeenTicks=now.Ticks,ManualReview=true,UntilTicks=now.AddMinutes(3).Ticks};
            frame.Records["Manual"]=new CovertRecord{Rank=3,Manual=true,Source="手动确认"};
            foreach(int width in new[]{1100,260}){
                var size=new Size(width,680);chart.Measure(size);chart.Arrange(new Rect(size));chart.InvalidateVisual();chart.UpdateLayout();
                var image=new RenderTargetBitmap(width,680,96,96,PixelFormats.Pbgra32);image.Render(chart);
                var drawings=BubbleDrawings(VisualTreeHelper.GetDrawing(chart)).ToArray();
                var shapes=drawings.OfType<GeometryDrawing>().Where(g=>g.Brush is SolidColorBrush).ToArray();
                string[] expected={"确认投子","疑似投子","隐投火力","确认投子"};
                string[] states={"待复核","未触发","待核验","未触发"};
                for(int i=0;i<names.Length;i++){
                    string name=names[i];var link=chart.PilotLinks.Single(l=>l.Item2==name).Item1;
                    var button=chart.MarkButtons.Single(l=>l.Item2==name).Item1;
                    var cell=new Rect(link.Left,link.Top,button.Left-link.Left,link.Height);
                    string visible=String.Concat(drawings.OfType<GlyphRunDrawing>().Where(g=>g.GlyphRun.Characters!=null && cell.Contains(g.GlyphRun.BaselineOrigin))
                        .Select(g=>new string(g.GlyphRun.Characters.ToArray())));
                    Check(visible.Contains(expected[i]) && visible.Contains(states[i]),"full identity and separate verification: "+name+" at "+width+" "+visible);
                    var local=shapes.Where(g=>button.Contains(g.Geometry.Bounds.TopLeft+new Vector(g.Geometry.Bounds.Width/2,g.Geometry.Bounds.Height/2)));
                    Check(local.Any(g=>g.Geometry is EllipseGeometry && g.Brush.ToString()==UI.Ink(Themes.Current.Gold).ToString())== (name=="Ada") &&
                        local.Any(g=>g.Geometry is RectangleGeometry && g.Brush.ToString()==UI.Ink(OverlayTestAlpha(Themes.Current.Covert,0x28)).ToString())== (name=="Ada" || name=="Manual"),
                        "gold dot only on automatic confirmation; manual fill retained: "+name);
                    string help=chart.PilotDetailAt(link.TopLeft,name);
                    Check(help==chart.PilotDetailAt(button.TopLeft,name) && help.Contains(expected[i]) && chart.PilotDetailAt(link.TopLeft,names[(i+1)%names.Length])==null,
                        "name and tag share this row's evidence only: "+name);
                }
                Check(chart.ReviewMarks.All(m=>!chart.TagButtons.Any(t=>m.Item1.IntersectsWith(t.Item1)) && !chart.HistoryMarks.Any(h=>m.Item1.IntersectsWith(h.Item1)) &&
                    !chart.PilotLinks.Any(l=>m.Item1.IntersectsWith(l.Item1))),"identity, review and actions remain separate at "+width);
            }
            string detail=chart.PilotHover("Ada");string other=chart.PilotHover("Ada II");
            Check(detail.Contains("黑灯 26 ≥ 6") && detail.Contains("zKillboard 历史核验") && detail.Contains("本人触发") && detail.Contains("最后目击") &&
                detail.Contains("4-HWWF") && detail.Contains("掘金者级") && !other.Contains("黑灯") && other.Contains("缺少角色 ID") && other.Contains("吉他") && !other.Contains("4-HWWF"),"per-pilot thresholds, reason and actual sighting: "+detail+" / "+other);
            Check(chart.AutoDropper("ADA") && !chart.AutoDropper("Ada II") && !chart.AutoDropper("Manual") && chart.GetTag("Ada")== (PilotTag.Gang|PilotTag.Solo) &&
                chart.GetTag("Manual")== (PilotTag.Dropper|PilotTag.Whaler) && chart.PilotTags.Count==2 && chart.Marked.Count==0,"automatic indication never writes through to manual tags");
            chart.ReviewOnly["Transient"]=new CovertRecord{Rank=3,SeenTicks=now.Ticks,UntilTicks=now.AddMinutes(1).Ticks};
            Check(!chart.AutoDropper("Transient") && !chart.PilotHover("Transient").Contains("最后目击"),"review-only request is neither a real sighting nor a persistent identity");
        }
        static void OverlayChecks(Universe atlas)
        {
            EssBubbleChecks(atlas);
            PilotAlignmentChecks(atlas);
            PilotIdentityChecks(atlas);
            var chart=new StarChart(atlas);
            var at=atlas.Find("4-HWWF");
            chart.FitRegion(at);
            var size=new Size(1100,680);
            chart.Measure(size);chart.Arrange(new Rect(size));
            var now=DateTime.UtcNow;
            var report=new Signal{Time=now,At=at,Kind="危险",Text="4-HWWF",Targets=new[]{"Vex Marlow","Vex Marlow II","Atlas Scout"}};
            var frame=new IntelFrame();frame.Bubbles.Add(report);
            Func<string,PilotWatch> add=name=>{
                var w=new PilotWatch{Name=name,Latest=report,Evidence=report,Until=now.AddMinutes(2)};
                frame.Watches.Add(w);return w;
            };
            var area=add("");area.Interdictor=report;
            var a=add("vex marlow");var b=add("Atlas Scout");
            chart.SetIntel(frame,75);
            Func<double> bubbleWidth=()=>chart.CloseButtons.Single().Item1.Right+1-chart.PilotLinks.First().Item1.Left+10;
            Action render=()=>{
                chart.InvalidateVisual();chart.UpdateLayout();
                var image=new RenderTargetBitmap(1100,680,96,96,System.Windows.Media.PixelFormats.Pbgra32);
                image.Render(chart);
                Check(chart.PilotLinks.Count==report.Targets.Length,"one link per name");
                var draws=BubbleDrawings(VisualTreeHelper.GetDrawing(chart)).OfType<GeometryDrawing>().ToArray();
                foreach(var link in chart.PilotLinks){
                    var r=link.Item1;
                    var row=new Rect(r.Left-2,r.Top,r.Width+4,r.Height);
                    bool violet=draws.Any(g=>g.Geometry is RectangleGeometry && g.Brush is SolidColorBrush &&
                        row.IntersectsWith(g.Geometry.Bounds) && g.Brush.ToString()==UI.Ink(OverlayTestAlpha(Themes.Current.Covert,0x28)).ToString());
                    var matching=chart.RowWatch(report,link.Item2);
                    Check(violet==(matching!=null && matching.HasCovertHistory),"individual purple background: "+link.Item2);
                }
                if(chart.HistoryMarks.Count==2){
                    var box=chart.CloseButtons.Single().Item1;
                    var crop=new CroppedBitmap(image,new Int32Rect((int)box.Right-(int)bubbleWidth()-3,(int)box.Top-5,(int)bubbleWidth()+8,142));
                    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(crop));
                    using(var file=File.Create("check/pilot-rows.png"))png.Save(file);
                }
            };
            render();Check(chart.HistoryMarks.Count==0,"area evidence does not identify a pilot");
            a.Tags=new Threat.ActivityTags{Blops=2};render();
            Check(chart.HistoryMarks.Single().Item2.StartsWith("Vex Marlow\n",StringComparison.Ordinal) && chart.RowHistory(report,"Vex Marlow II")==null,"exact pilot only");
            chart.PilotTags["Vex Marlow"]=PilotTag.Whaler|PilotTag.Bucket|PilotTag.Dropper;
            frame.Records["Vex Marlow"]=new CovertRecord{SeenTicks=now.Ticks,UntilTicks=now.AddMinutes(2).Ticks,Verification="已核验"};
            frame.Records["Atlas Scout"]=new CovertRecord{SeenTicks=now.Ticks,UntilTicks=now.AddMinutes(2).Ticks,Verification="部分核验 · 统计失败"};
            frame.Records["Vex Marlow II"]=new CovertRecord{SeenTicks=now.Ticks,UntilTicks=now.AddMinutes(2).Ticks,ManualReview=true};
            b.Tags=new Threat.ActivityTags{Cyno=1};render();
            Check(chart.HistoryMarks.Any(h=>h.Item2.Contains("部分核验 · 统计失败")),"per-pilot verification detail rendered");
            Check(chart.PilotHover("Atlas Scout").Contains("部分核验 · 统计失败") && chart.PilotHover("Vex Marlow II").Contains("排队核验"),"compact rows preserve full verification on name hover");
            Check(chart.PilotLinks.Last().Item1.Top-chart.PilotLinks.First().Item1.Top==40,"three normal pilots at 20px pitch");
            Check(chart.HistoryMarks.Count==2 && chart.TagButtons.Count==9 && chart.TagMenuButtons.Count==3,"independent histories and tags");
            Check(StarChart.ShortReview("已核验 · 诱导字段不全")=="待复核" && StarChart.ShortReview("ESI 限流")=="限流中","compact review preserves missing-field and retry distinction");
            var verified=new CovertRecord{SeenTicks=now.Ticks,Verification="已核验",Tags=Threat.CheckedSources(new Threat.ActivityTags{WhiteKnown=true,BlackKnown=true},true,true,now,DateTime.MinValue)};
            Check(StarChart.ShortReview("已核验",null,verified)=="低嫌疑" && StarChart.ShortReview("已核验",new PilotWatch{Rank=2},verified)=="已核验","current evidence prevents a low-suspicion label");
            verified.Rank=3;
            Check(StarChart.ShortReview("排队核验",null,verified)=="待核验" && StarChart.ShortReview("ESI 核验中",null,verified)=="核验中","history cannot hide queue and active verification");
            Check(StarChart.ShortReview("部分核验 · 统计失败",null,verified)=="待复核" && StarChart.ReviewColor("确认投子")!=StarChart.ReviewColor("疑似投子") &&
                StarChart.ReviewColor("低嫌疑")==Themes.Current.Sub,"incomplete verification remains separate from identity; low suspicion uses theme sub ink");
            var savedTheme=Themes.Current;
            try{
                foreach(var palette in Themes.All){
                    Themes.Current=palette;
                    Check(StarChart.ReviewColor("低嫌疑")==palette.Sub,"low suspicion uses semantic sub ink in theme "+palette.Id);
                }
            }finally{Themes.Current=savedTheme;}
            Check(StarChart.TagName(PilotTag.Bucket)=="踢桶人" && StarChart.TagName(PilotTag.Whaler)=="捕鲸者","bucket and whaler tag captions");
            foreach(var link in chart.PilotLinks){
                var buttons=chart.TagButtons.Where(k=>k.Item2==link.Item2).ToArray();
                Check(buttons.Select(k=>k.Item3).SequenceEqual(new[]{PilotTag.Dropper,PilotTag.Gang,PilotTag.Harmless}),"three main buttons: "+link.Item2);
                var arrow=chart.TagMenuButtons.Single(k=>k.Item2==link.Item2).Item1;
                var pointMenu=new Point(arrow.X+arrow.Width/2,arrow.Y+9);
                Check(chart.TagMenuAt(pointMenu)==link.Item2 && chart.TagAt(pointMenu)==null && chart.PilotAt(pointMenu)==null && chart.ReviewAt(pointMenu)==null && chart.HistoryAt(pointMenu)==null && arrow.Left>buttons.Last().Item1.Right,"isolated arrow: "+link.Item2);
                Check(buttons.All(k=>k.Item1.Top==link.Item1.Top && k.Item1.Height==link.Item1.Height && k.Item1.Height==18 && k.Item1.Left>link.Item1.Right) &&
                      arrow.Right-buttons.First().Item1.Left==121,"compact bar shares name line: "+link.Item2);
                foreach(var button in buttons){
                    var r=button.Item1;
                    var center=new Point(r.X+r.Width/2,r.Y+r.Height/2);
                    var hit=chart.TagAt(center);
                    Check(hit!=null && hit.Item1==link.Item2 && hit.Item2==button.Item3 && chart.PilotAt(center)==null &&
                        !chart.PilotLinks.Any(k=>k.Item1.IntersectsWith(r)) && !chart.HistoryMarks.Any(k=>k.Item1.IntersectsWith(r)) &&
                        chart.TagButtons.Count(k=>k.Item1.IntersectsWith(r))==1 && r.Right<=chart.CloseButtons.Single().Item1.Right,"isolated hit: "+link.Item2+" "+button.Item3);
                }
            }
            foreach(var mark in chart.HistoryMarks){
                var point=new Point(mark.Item1.X+10,mark.Item1.Y+9);
                Check(chart.HistoryAt(point)==mark.Item2 && chart.PilotAt(point)==null && chart.TagAt(point)==null,"help hit target isolated");
            }
            Check(chart.RowHistory(report.Clone(),"Atlas Scout")==null,"same system different report");
            var pendingPilot=frame.Records["Vex Marlow II"];
            verified.Rank=0;
            frame.Records["Vex Marlow II"]=verified;
            frame.Records["Vex Marlow"].Rank=2;
            render();
            frame.Records["Vex Marlow"].Rank=0;
            frame.Records["Vex Marlow II"]=pendingPilot;
            report.Colored=true;
            var noFields=Threat.CheckedSources(new Threat.ActivityTags{BlopsKnown=true},true,true,now,DateTime.MinValue);
            frame.Records["Vex Marlow"].Merge(noFields);
            frame.Records["Vex Marlow"].Verification=noFields.Verification;
            frame.Records["Atlas Scout"].Merge(Threat.CheckedSources(new Threat.ActivityTags(),false,true,now,DateTime.MinValue));
            Action<RenderTargetBitmap> checkEnhanced=image=>{
                Check(chart.ReviewMarks.Count==3 && chart.ReviewMarks[0].Item2.Contains("cyno.standard") &&
                    chart.ReviewMarks[1].Item2.Contains("等待查询") && chart.ReviewMarks[2].Item2.Contains("统计失败"),"missing, queued and partial review targets follow each pilot");
                foreach(var link in chart.PilotLinks){
                    var mark=chart.ReviewMarks.Single(m=>m.Item2.StartsWith(link.Item2+"\n",StringComparison.Ordinal));
                    var r=mark.Item1;var center=new Point(r.X+r.Width/2,r.Y+r.Height/2);
                    Check(chart.ReviewAt(center)==mark.Item2 && !chart.PilotLinks.Any(l=>l.Item1.IntersectsWith(r)) &&
                        !chart.HistoryMarks.Any(h=>h.Item1.IntersectsWith(r)) && !chart.TagButtons.Any(t=>t.Item1.IntersectsWith(r)),"isolated status hover: "+link.Item2);
                    int x=(int)Math.Ceiling(link.Item1.Right+2),w=(int)r.Left-x;
                    Check(w>=16,"enhanced badge reserved after ID: "+link.Item2);
                    var pixels=new byte[w*16*4];image.CopyPixels(new Int32Rect(x,(int)link.Item1.Y,w,16),pixels,4*w,0);
                    Check(Enumerable.Range(0,w*16).Any(i=>pixels[4*i]>175 && pixels[4*i+1]>155 && pixels[4*i+2]<140),"cyan enhanced badge shares ID line: "+link.Item2);
                }
            };
            chart.InvalidateVisual();chart.UpdateLayout();
            var enhanced=new RenderTargetBitmap(1100,680,96,96,System.Windows.Media.PixelFormats.Pbgra32);
            enhanced.Render(chart);checkEnhanced(enhanced);
            var enhancedPng=new PngBitmapEncoder();enhancedPng.Frames.Add(BitmapFrame.Create(enhanced));
            using(var file=File.Create("check/enhanced-badge.png"))enhancedPng.Save(file);
            var narrow=new Size(260,680);
            chart.Measure(narrow);chart.Arrange(new Rect(narrow));chart.InvalidateVisual();chart.UpdateLayout();
            var compact=new RenderTargetBitmap(260,680,96,96,System.Windows.Media.PixelFormats.Pbgra32);
            compact.Render(chart);checkEnhanced(compact);
            Check(chart.TagMenuButtons.Count==3 && chart.TagMenuButtons.All(k=>k.Item1.Right<260 && !chart.TagButtons.Any(t=>t.Item1.IntersectsWith(k.Item1))) && chart.TagButtons.Count==9 && chart.TagButtons.All(k=>k.Item1.Left>0 && k.Item1.Right<260 &&
                !chart.PilotLinks.Any(l=>l.Item1.IntersectsWith(k.Item1)) && !chart.HistoryMarks.Any(h=>h.Item1.IntersectsWith(k.Item1))),"minimum chart width preserves compact tag and pilot targets");
            chart.Measure(size);chart.Arrange(new Rect(size));
            frame.Watches.Remove(area);frame.Watches.Remove(b);report.Targets=new[]{"Vex Marlow"};a.Verification=noFields.Verification;render();
            Check(chart.HistoryMarks.Single().Item1.Top==chart.PilotLinks.Single().Item1.Top,"unconfirmed history stays centered on the pilot row");
            Check(chart.ReviewMarks.Single().Item1.Left>chart.PilotLinks.Single().Item1.Right && chart.ReviewMarks.Single().Item2.Contains("cyno.covert"),"solo review stays next to ID with its evidence hover");
            a.Rank=3;chart.InvalidateVisual();chart.UpdateLayout();enhanced.Render(chart);
            Check(chart.HistoryMarks.Single().Item1.Bottom<chart.PilotLinks.Single().Item1.Top,"confirmed solo pilot keeps help in the header");
            frame.Watches.Clear();report.Colored=false;report.Targets=new[]{"Ada"};render();
            Check(chart.ReviewMarks.Single().Item2.Contains("未启动") && chart.PilotHover("Ada").Contains("未启动"),"disabled status even without a ledger record");
            chart.AutoReviewEnabled=true;render();
            Check(chart.ReviewMarks.Single().Item2.Contains("未触发") && StarChart.ShortReview("未触发",a,verified)=="未触发","enabled but not queued is not a failure");
            chart.AutoReviewEnabled=false;
            double shortWidth=bubbleWidth();
            Check(shortWidth<=275 && chart.TagMenuButtons.Single().Item1.Right-chart.TagButtons.First().Item1.Left==121,"short name saves at least 20 percent without shrinking tag controls");
            report.Jumps=7;report.Outbound=9;report.ShowOutbound=true;render();
            Check(bubbleWidth()<=344 && bubbleWidth()>=shortWidth,"two distances share header space instead of adding 105 pixels");
            report.SpecialWatch=true;report.SpecialTag=new string('长',60);report.Targets=new[]{new string('W',60)};render();
            var longLink=chart.PilotLinks.Single().Item1;var cross=chart.CloseButtons.Single().Item1;
            Check(bubbleWidth()>344 && bubbleWidth()<=size.Width*.65 && longLink.Right<chart.TagButtons.First().Item1.Left && chart.PilotAt(new Point(longLink.X+5,longLink.Y+5))==report.Targets[0] &&
                chart.CloseAt(new Point(cross.X+12,cross.Y+12))==report.BubbleKey,"long name and title are bounded while full ID and close remain clickable");
            var mixed=new Signal{Time=now,Text="4-HWWF Vex Marlow Shuttle, PilotTwo nv"};
            ChannelIntel.Analyze(atlas,mixed,false,null,new string[0]);
            var normal=IntelFrame.Build(new[]{mixed},now,75,true);
            chart.SetIntel(normal,75);chart.InvalidateVisual();chart.UpdateLayout();
            var bitmap=new RenderTargetBitmap(1100,680,96,96,System.Windows.Media.PixelFormats.Pbgra32);
            bitmap.Render(chart);
            Check(chart.ReviewMarks.Count==2 && chart.ReviewMarks.All(m=>m.Item2.Contains("未启动")),"unrelated pilots have independent disabled status hits");
            Check(chart.PilotLinks.Count==2 && chart.TagButtons.Count==6 && chart.TagMenuButtons.Count==2 && !normal.LowPriority.Contains(at.Id),"mixed bubble keeps both pilots and normal priority");
            foreach(var link in chart.PilotLinks){
                var r=link.Item1;var pixel=new byte[4];
                bitmap.CopyPixels(new Int32Rect((int)r.X-1,(int)r.Y+6,1,1),pixel,4,0);
                var raised=(Color)ColorConverter.ConvertFromString(Themes.Current.Raised);
                bool grey=pixel[0]==raised.B && pixel[1]==raised.G && pixel[2]==raised.R;
                Check(grey==(link.Item2=="Vex Marlow"),"shuttle background only on matching row: "+link.Item2);
            }
            var close=chart.CloseButtons.Single().Item1;
            double mixedWidth=bubbleWidth();
            var preview=new CroppedBitmap(bitmap,new Int32Rect((int)close.Right-(int)mixedWidth-3,(int)close.Top-5,(int)mixedWidth+8,103));
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(preview));
            using(var file=File.Create("check/shuttle-rows.png"))encoder.Save(file);
            // Put the actual sibling HUD over the previously preferred card.
            var host=new System.Windows.Controls.Grid();host.Children.Add(chart);
            var hud=new System.Windows.Controls.Border{Width=220,Height=26,HorizontalAlignment=HorizontalAlignment.Left,
                VerticalAlignment=VerticalAlignment.Top,Margin=new Thickness(close.Right-mixedWidth+16,close.Top+28,0,0)};
            host.Children.Add(hud);chart.DistanceHud=hud;
            host.Measure(size);host.Arrange(new Rect(size));host.UpdateLayout();
            chart.InvalidateVisual();host.UpdateLayout();bitmap.Render(host);
            var relocated=chart.CloseButtons.Single().Item1;
            Check(chart.DistanceBounds.IntersectsWith(new Rect(close.Right+1-mixedWidth,close.Top-1,mixedWidth,93)) &&
                !chart.DistanceBounds.IntersectsWith(new Rect(relocated.Right+1-mixedWidth,relocated.Top-1,mixedWidth,93)),"live bubble avoids a real overlapping HUD");
            hud.Visibility=Visibility.Collapsed;
            Check(chart.DistanceBounds.IsEmpty,"hidden distance bar reserves no space");
            var crowd=Enumerable.Range(1,40).Select(i=>"Pilot "+i).ToArray();
            chart.ShowEvent(at,new SoundEntry{Time=now,Cause="霍尔吉森",Pilots=crowd,Note="多人报告"},true);
            chart.Selected=at;chart.InvalidateVisual();host.UpdateLayout();bitmap.Render(host);
            Check(chart.ReviewMarks.Count>4 && chart.ReviewMarks.Count<crowd.Length && chart.ReviewMarks.All(m=>m.Item1.Top>=0 && m.Item1.Bottom<=size.Height),"oversize event keeps visible status rows on the chart");
        }

        static void CovertRenderChecks(Universe atlas)
        {
            var chart=new StarChart(atlas);
            var at=atlas.Find("4-HWWF");
            chart.FitRegion(at);
            var size=new Size(1100,680);
            chart.Measure(size);chart.Arrange(new Rect(size));
            var now=DateTime.UtcNow;
            var report=new Signal{Time=now,At=at,Kind="危险",Text="4-HWWF",Targets=new[]{"Vex Marlow","Vex Marlow II","Atlas Scout"}};
            var frame=new IntelFrame();frame.Bubbles.Add(report);
            Func<string,int,bool,bool,string[],PilotWatch> add=(name,rank,whaler,fire,partners)=>{
                var w=new PilotWatch{Name=name,Latest=report,Evidence=report,Until=now.AddMinutes(2),
                    Rank=rank,Whaler=whaler,Firepower=fire,Partners=partners??new string[0]};
                if(partners!=null && partners.Length>0){w.PartnerName=partners[0];w.GroupKey=String.Join("|",partners);}
                frame.Watches.Add(w);return w;
            };
            var whale=add("Vex Marlow",5,true,true,new[]{"Vex Marlow II","Atlas Scout"});
            whale.Tags=new Threat.ActivityTags{White=3,Black=12,WhiteKnown=true,BlackKnown=true};
            var violet=add("Vex Marlow II",0,false,false,null);
            violet.Tags=new Threat.ActivityTags{Blops=2};
            add("Atlas Scout",2,false,false,null);
            frame.Records["Atlas Scout"]=new CovertRecord{Rank=3,Tags=new Threat.ActivityTags{White=1,Black=2,WhiteKnown=true,BlackKnown=true}};
            chart.SetIntel(frame,75);
            chart.InvalidateVisual();chart.UpdateLayout();
            var image=new RenderTargetBitmap(1100,680,96,96,System.Windows.Media.PixelFormats.Pbgra32);
            image.Render(chart);
            Check(chart.PilotLinks.Count==3 && chart.HistoryMarks.Count>=1,"three pilot rows render, history marks present");
            Check(chart.PilotLinks[1].Item1.Top-chart.PilotLinks[0].Item1.Top==34 && chart.PilotLinks[2].Item1.Top-chart.PilotLinks[1].Item1.Top==20,"automatic whaler and metadata fit a single extra 14px line");
            Func<string,byte[]> sample=name=>{
                var r=chart.PilotLinks.First(k=>k.Item2==name).Item1;var pixel=new byte[4];
                image.CopyPixels(new Int32Rect((int)r.X-1,(int)r.Y+6,1,1),pixel,4,0);return pixel;
            };
            var identity=chart.HistoryMarks.First(m=>m.Item2.StartsWith("Atlas Scout")).Item2;
            Check(identity.Contains("本机历史身份") && identity.Contains("诱导记录"),"record mark cites local identity and bait record");
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(image));
            if(!System.IO.Directory.Exists("check"))System.IO.Directory.CreateDirectory("check");
            using(var file=System.IO.File.Create("check/covert210.png"))png.Save(file);
        }
    }
}
