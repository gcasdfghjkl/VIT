using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media.Imaging;

namespace LocalWatch
{
    partial class Tests
    {
        static void OverlayChecks(Universe atlas)
        {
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
            Action render=()=>{
                chart.InvalidateVisual();chart.UpdateLayout();
                var image=new RenderTargetBitmap(1100,680,96,96,System.Windows.Media.PixelFormats.Pbgra32);
                image.Render(chart);
                Check(chart.PilotLinks.Count==report.Targets.Length,"one link per name");
                foreach(var link in chart.PilotLinks){
                    var pixel=new byte[4];var r=link.Item1;
                    image.CopyPixels(new Int32Rect((int)r.X-1,(int)r.Y+6,1,1),pixel,4,0);
                    bool violet=pixel[0]==111 && pixel[1]==49 && pixel[2]==101;
                    var matching=chart.RowWatch(report,link.Item2);
                    Check(violet==(matching!=null && matching.HasCovertHistory),"individual purple background: "+link.Item2);
                }
                if(chart.HistoryMarks.Count==2){
                    var box=chart.CloseButtons.Single().Item1;
                    var crop=new CroppedBitmap(image,new Int32Rect((int)box.Right-310,(int)box.Top-5,316,146));
                    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(crop));
                    using(var file=File.Create("check/pilot-rows.png"))png.Save(file);
                }
            };
            render();Check(chart.HistoryMarks.Count==0,"area evidence does not identify a pilot");
            a.Tags=new Threat.ActivityTags{Blops=2};render();
            Check(chart.HistoryMarks.Single().Item2.StartsWith("Vex Marlow\n",StringComparison.Ordinal) && chart.RowHistory(report,"Vex Marlow II")==null,"exact pilot only");
            b.Tags=new Threat.ActivityTags{Cyno=1};render();
            Check(chart.HistoryMarks.Count==2 && chart.TagButtons.Count==15,"independent histories and tags");
            Check(StarChart.TagName(PilotTag.Bucket)=="踢桶人","bucket tag caption");
            foreach(var link in chart.PilotLinks){
                var buttons=chart.TagButtons.Where(k=>k.Item2==link.Item2).ToArray();
                var bucket=buttons.Single(k=>k.Item3==PilotTag.Bucket).Item1;
                var center=new Point(bucket.X+bucket.Width/2,bucket.Y+bucket.Height/2);
                var hit=chart.TagAt(center);
                Check(hit!=null && hit.Item1==link.Item2 && hit.Item2==PilotTag.Bucket && chart.PilotAt(center)==null &&
                    buttons.Min(k=>k.Item1.Left)>link.Item1.Right && bucket.Right<=chart.CloseButtons.Single().Item1.Right,"bucket hit target within row: "+link.Item2);
            }
            foreach(var mark in chart.HistoryMarks){
                var point=new Point(mark.Item1.X+10,mark.Item1.Y+9);
                Check(chart.HistoryAt(point)==mark.Item2 && chart.PilotAt(point)==null && chart.TagAt(point)==null,"help hit target isolated");
            }
            Check(chart.RowHistory(report.Clone(),"Atlas Scout")==null,"same system different report");
            frame.Watches.Remove(area);frame.Watches.Remove(b);report.Targets=new[]{"Vex Marlow"};render();
            Check(chart.HistoryMarks.Single().Item1.Top<chart.PilotLinks.Single().Item1.Top,"single pilot keeps header help");
            var mixed=new Signal{Time=now,Text="4-HWWF Vex Marlow Shuttle, PilotTwo nv"};
            ChannelIntel.Analyze(atlas,mixed,false,null,new string[0]);
            var normal=IntelFrame.Build(new[]{mixed},now,75,true);
            chart.SetIntel(normal,75);chart.InvalidateVisual();chart.UpdateLayout();
            var bitmap=new RenderTargetBitmap(1100,680,96,96,System.Windows.Media.PixelFormats.Pbgra32);
            bitmap.Render(chart);
            Check(chart.PilotLinks.Count==2 && chart.TagButtons.Count==10 && !normal.LowPriority.Contains(at.Id),"mixed bubble keeps both pilots and normal priority");
            foreach(var link in chart.PilotLinks){
                var r=link.Item1;var pixel=new byte[4];
                bitmap.CopyPixels(new Int32Rect((int)r.X-1,(int)r.Y+6,1,1),pixel,4,0);
                bool grey=pixel[0]==79 && pixel[1]==69 && pixel[2]==69;
                Check(grey==(link.Item2=="Vex Marlow"),"shuttle background only on matching row: "+link.Item2);
            }
            var close=chart.CloseButtons.Single().Item1;
            var preview=new CroppedBitmap(bitmap,new Int32Rect((int)close.Right-310,(int)close.Top-5,316,104));
            var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(preview));
            using(var file=File.Create("check/shuttle-rows.png"))encoder.Save(file);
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
