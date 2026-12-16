using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace LocalWatch
{
    // Cached deep-space astrometric stage + dynamic multi-ring 4-HWWF umbrella boot telemetry (WPF DIPs).
    sealed class SplashArt : FrameworkElement
    {
        public const int W=760,H=410;
        readonly Point origin=new Point(548,176);
        readonly Rect bounds=new Rect(.5,.5,W-1,H-1);
        readonly DrawingGroup background=new DrawingGroup(),sweep=new DrawingGroup(),vernier=new DrawingGroup(),wordmark=new DrawingGroup();
        readonly Dictionary<string,Brush> colors=new Dictionary<string,Brush>();
        readonly Point[] sites={
            new Point(398,132),new Point(432,148),new Point(458,98),new Point(508,114),
            new Point(524,66),new Point(590,52),new Point(614,98),new Point(666,118),
            new Point(692,170),new Point(626,180),new Point(592,144),new Point(548,176),
            new Point(494,196),new Point(450,224),new Point(506,246),new Point(549,276),
            new Point(588,226),new Point(630,288),new Point(664,232),new Point(568,316)};
        readonly Brush glow=Halo("#CC4DF2CB"),hot=Halo("#FFFF8F5A"),hubGlow=Halo("#AA38D9FF");
        double phase;
        string status="正在读取本地设置";
        bool complete;

        public SplashArt()
        {
            Width=W;Height=H;
            using(var d=background.Open())Sky(d);
            using(var d=sweep.Open())Sector(d);
            using(var d=vernier.Open())DrawVernier(d);
            using(var d=wordmark.Open())DrawIdentity(d);
            background.Freeze();sweep.Freeze();vernier.Freeze();wordmark.Freeze();
        }

        static Color ColorOf(string value){return (Color)ColorConverter.ConvertFromString(value);}

        Brush Ink(string value)
        {
            Brush b;
            if(!colors.TryGetValue(value,out b)){b=UI.Ink(value);b.Freeze();colors.Add(value,b);}
            return b;
        }

        static Brush Halo(string value)
        {
            var c=ColorOf(value);
            var b=new RadialGradientBrush(c,Color.FromArgb(0,c.R,c.G,c.B));
            b.Freeze();return b;
        }

        Point Polar(double radius,double angle)
        {
            double a=angle*Math.PI/180;
            return origin+new Vector(radius*Math.Cos(a),radius*Math.Sin(a));
        }

        StreamGeometry Arc(double radius,double startDeg,double sweepDeg)
        {
            var g=new StreamGeometry();
            using(var c=g.Open()){
                Point start=Polar(radius,startDeg);
                Point end=Polar(radius,startDeg+sweepDeg);
                c.BeginFigure(start,false,false);
                c.ArcTo(end,new Size(radius,radius),0,Math.Abs(sweepDeg)>180,
                    sweepDeg>=0?SweepDirection.Clockwise:SweepDirection.Counterclockwise,true,false);
            }
            g.Freeze();
            return g;
        }

        void Text(DrawingContext d,string value,string face,double size,string color,double x,double y,FontWeight weight)
        {
            var t=new FormattedText(value,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                new Typeface(new FontFamily(face),FontStyles.Normal,weight,FontStretches.Normal),
                size,Ink(color),VisualTreeHelper.GetDpi(this).PixelsPerDip);
            d.DrawText(t,new Point(x,y));
        }

        void Tracked(DrawingContext d,string value,double x,double y,double width,double size,string color)
        {
            var face=new Typeface("Segoe UI Semibold");
            double dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
            var glyphs=value.Select(ch=>new FormattedText(ch.ToString(),CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                face,size,Ink(color),dpi)).ToArray();
            double gap=glyphs.Length>1?(width-glyphs.Sum(t=>t.WidthIncludingTrailingWhitespace))/(glyphs.Length-1):0;
            foreach(var glyph in glyphs){
                d.DrawText(glyph,new Point(x,y));x+=glyph.WidthIncludingTrailingWhitespace+gap;
            }
        }

        void Sky(DrawingContext d)
        {
            // Layered obsidian-midnight tactical canvas
            var bg=new LinearGradientBrush(ColorOf("#050A12"),ColorOf("#0B192B"),22);
            bg.GradientStops.Add(new GradientStop(ColorOf("#081220"),0.52));
            d.DrawRectangle(bg,null,bounds);

            // Deep astrometric nebulae
            d.DrawEllipse(Halo("#3E146B64"),null,origin,265,245);
            d.DrawEllipse(Halo("#2E244C8E"),null,new Point(445,58),320,190);
            d.DrawEllipse(Halo("#223F2A6E"),null,new Point(640,265),210,165);

            // Fine astrometric coordinate grid
            var gridPen=new Pen(Ink("#1248789C"),.8);
            for(int i=0;i<15;i++){
                double x=origin.X+38*(i-9);
                if(x>160 && x<W)d.DrawLine(gridPen,new Point(x,0),new Point(x,344));
            }
            for(int i=0;i<9;i++){
                double y=origin.Y+38*(i-4);
                if(y>0 && y<344)d.DrawLine(gridPen,new Point(160,y),new Point(W,y));
            }

            // Starfield
            var rand=new Random(506);
            for(int i=0;i<640;i++){
                double x=rand.Next(W),y=rand.Next(344),r=.28+rand.NextDouble()*.78;
                if(x<330 && y<310 && i%7!=0)continue;
                string starTint=i%14==0?"#C4D7F5FF":i%5==0?"#828EC2E6":"#4C5F8EAE";
                d.DrawEllipse(Ink(starTint),null,new Point(x,y),r,r);
            }

            // Concentric 4-HWWF umbrella projection shells (42 inner, 92 = 6 LY Titan, 138 = 8 LY BLOPS, 158 vernier, 198/244 fringe)
            d.DrawEllipse(null,new Pen(Ink("#3A5896B0"),.75),origin,42,42);
            d.DrawEllipse(null,new Pen(Ink("#7852C8F6"),1.15),origin,92,92);
            d.DrawEllipse(null,new Pen(Ink("#9657E2BC"),1.35),origin,138,138);
            d.DrawEllipse(null,new Pen(Ink("#384D7B98"),.75),origin,158,158);
            d.DrawEllipse(null,new Pen(Ink("#28436D88"),.7),origin,198,198);
            d.DrawEllipse(null,new Pen(Ink("#1C3A5E78"),.7),origin,244,244);

            // 144 precision degree ticks & radial spokes
            for(int i=0;i<144;i++){
                double deg=i*2.5;
                if(i%18==0)d.DrawLine(new Pen(Ink("#2E5590AA"),.75),Polar(16,deg),Polar(196,deg));
                bool major=i%6==0;
                d.DrawLine(new Pen(Ink(major?"#A66EEAD2":"#4D6A9EB4"),major?1.5:.75),
                    Polar(153,deg),Polar(major?162:157,deg));
            }

            // Range callout tags on rings
            d.DrawRoundedRectangle(Ink("#D8071322"),new Pen(Ink("#5552C8F6"),.8),new Rect(origin.X-92-18,origin.Y-9,36,17),3,3);
            Text(d,"6 LY","Consolas",10,"#7AD7FF",origin.X-92-12,origin.Y-6.5,FontWeights.Bold);
            d.DrawRoundedRectangle(Ink("#D8071322"),new Pen(Ink("#6657E2BC"),.8),new Rect(origin.X-138-18,origin.Y-9,36,17),3,3);
            Text(d,"8 LY","Consolas",10,"#72F2CE",origin.X-138-12,origin.Y-6.5,FontWeights.Bold);

            // Regional stargate network
            var gatePen=new Pen(Ink("#78569BC0"),1.05);
            foreach(var route in new[]{new[]{0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,9,18,17,15,19},new[]{1,12,14,16,11,3,6,10}}){
                for(int i=1;i<route.Length;i++)d.DrawLine(gatePen,sites[route[i-1]],sites[route[i]]);
            }

            // Curved dashed Ansiblex jump-bridge corridors from 4-HWWF (sites[11])
            var bridgePen=new Pen(Ink("#B5B58CFF"),1.35){DashStyle=new DashStyle(new double[]{3.2,2.4},0)};
            foreach(int target in new[]{3,9,14,17}){
                Point a=sites[11],b=sites[target];
                Vector mid=(b-a)*.5;
                Vector perp=new Vector(-mid.Y,mid.X)*.24;
                var curve=new StreamGeometry();
                using(var c=curve.Open()){
                    c.BeginFigure(a,false,false);
                    c.QuadraticBezierTo(a+mid+perp,b,true,false);
                }
                d.DrawGeometry(null,bridgePen,curve);
            }

            foreach(var p in sites)d.DrawEllipse(Ink("#0E2D3D"),new Pen(Ink("#7FB8CC"),1),p,3.2,3.2);

            // Left deck vignette & HUD framing
            var leftMask=new LinearGradientBrush(ColorOf("#F6050A13"),ColorOf("#00050A13"),0);
            leftMask.GradientStops.Add(new GradientStop(ColorOf("#DC060D19"),0.66));
            d.DrawRectangle(leftMask,null,new Rect(0,0,408,344));
            d.DrawRectangle(new LinearGradientBrush(ColorOf("#00050A12"),ColorOf("#F4050A12"),90),null,new Rect(0,294,W,50));

            // Bottom telemetry footer deck
            d.DrawRectangle(Ink("#060C15"),null,new Rect(0,344,W,H-344));
            d.DrawLine(new Pen(Ink("#1E334B"),1),new Point(0,344),new Point(W,344));

            // Corner HUD tactical brackets
            var bracket=new Pen(Ink("#5557E2BC"),1.2);
            d.DrawLine(bracket,new Point(18,26),new Point(18,16));d.DrawLine(bracket,new Point(18,16),new Point(28,16));
            d.DrawLine(bracket,new Point(W-18,26),new Point(W-18,16));d.DrawLine(bracket,new Point(W-18,16),new Point(W-28,16));
            d.DrawLine(bracket,new Point(18,322),new Point(18,332));d.DrawLine(bracket,new Point(18,332),new Point(28,332));
            d.DrawLine(bracket,new Point(W-18,322),new Point(W-18,332));d.DrawLine(bracket,new Point(W-18,332),new Point(W-28,332));
        }

        void Sector(DrawingContext d)
        {
            for(int i=0;i<70;i++){
                int opacity=(int)(82*Math.Pow(1-i/70.0,2.1));
                var piece=new StreamGeometry();
                using(var c=piece.Open()){
                    c.BeginFigure(origin,true,true);
                    c.LineTo(Polar(137,-i),true,false);
                    c.LineTo(Polar(137,-i-1.4),true,false);
                }
                d.DrawGeometry(Ink("#"+opacity.ToString("X2")+"38F0C8"),null,piece);
            }
            d.DrawLine(new Pen(Ink("#4A57F5D4"),5.2),origin,Polar(137,0));
            d.DrawLine(new Pen(Ink("#C2FFF0"),1.6),origin,Polar(137,0));
            d.DrawEllipse(Ink("#EEFFFA"),null,Polar(137,0),2.8,2.8);
        }

        void DrawVernier(DrawingContext d)
        {
            d.DrawGeometry(null,new Pen(Ink("#8857E2BC"),2.0),Arc(147,-38,52));
            d.DrawGeometry(null,new Pen(Ink("#7072C8FF"),1.6),Arc(147,142,44));
            d.DrawGeometry(null,new Pen(Ink("#66B48EFF"),1.5),Arc(104,55,64));
        }

        void DrawIdentity(DrawingContext d)
        {
            // Brand emblem with ambient back-halo
            d.DrawEllipse(Halo("#3A48F0C8"),null,new Point(66,58),38,38);
            d.DrawImage(Brand.Mark,new Rect(42,34,48,48));

            // Top telemetry capsule
            d.DrawRoundedRectangle(Ink("#0C1929"),new Pen(Ink("#233C56"),1),new Rect(102,40,148,20),4,4);
            d.DrawEllipse(Ink("#57E2BC"),null,new Point(113,50),2.8,2.8);
            Tracked(d,"TRANQUILITY · TQ",122,44,118,10.5,"#9CC0DA");
            Tracked(d,"ASTROMETRIC INTEL CONSOLE",103,65,176,9.5,"#5E84A4");

            // Hero geometric wordmark & subtitle
            d.DrawImage(Brand.Wordmark,new Rect(44,116,232,62));
            Tracked(d,"VALE INTEL TOOL",46,192,226,15,"#74F0CE");

            // Accent tactical divider rule with glowing diamond
            d.DrawLine(new Pen(new LinearGradientBrush(ColorOf("#57E2BC"),ColorOf("#0057E2BC"),0),1.2),new Point(45,222),new Point(288,222));
            d.PushTransform(new RotateTransform(45,48,222));
            d.DrawRectangle(Ink("#57E2BC"),null,new Rect(45.5,219.5,5,5));
            d.Pop();

            // 4-HWWF hub callout tag on chart
            d.DrawRoundedRectangle(Ink("#E6081626"),new Pen(Ink("#7757E2BC"),1),new Rect(origin.X+15,origin.Y-11,66,21),3.5,3.5);
            Tracked(d,"4-HWWF",origin.X+22,origin.Y-8,52,11,"#E8FFFA");
        }

        void DrawStage(DrawingContext d,double y,string code,string label,bool active,bool done)
        {
            string dotColor=done?"#57E2BC":active?"#7AD7FF":"#2A4159";
            string textColor=done?"#D6E8F8":active?"#F2F7FD":"#617D99";
            if(done||active)d.DrawEllipse(Halo(done?"#5557E2BC":"#447AD7FF"),null,new Point(50,y+7),8,8);
            d.DrawEllipse(Ink(dotColor),null,new Point(50,y+7),3.0,3.0);
            Text(d,code,"Consolas",10.5,done?"#6FF0CD":"#6F8FAD",63,y,FontWeights.Bold);
            Text(d,label,"Segoe UI Semibold",11,textColor,90,y-.5,FontWeights.SemiBold);
        }

        public void Frame(double progress,string message,bool ready)
        {
            phase=Math.Max(0,Math.Min(1,progress));status=message;complete=ready;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext d)
        {
            var clip=new RectangleGeometry(bounds,10,10);
            d.PushClip(clip);
            d.DrawDrawing(background);

            // Expanding sonar wavefront from 4-HWWF hub
            double wave=((phase*1.4)%1.0);
            double waveR=16+142*wave;
            d.PushOpacity((1-wave)*0.55);
            d.DrawEllipse(null,new Pen(Ink("#74FFE0"),1.5),origin,waveR,waveR);
            d.Pop();

            // Counter-rotating vernier arcs
            d.PushTransform(new RotateTransform(35-210*phase,origin.X,origin.Y));
            d.DrawDrawing(vernier);
            d.Pop();

            // Primary astrometric radar sweep
            double angle=-122+452*phase;
            d.PushTransform(new RotateTransform(angle,origin.X,origin.Y));
            d.DrawDrawing(sweep);
            d.Pop();

            // Dynamic node lock-on pulses & hostile diamond reticles
            foreach(int id in new[]{2,3,4,6,9,12,14,16,17,18}){
                Point p=sites[id];var delta=p-origin;
                double since=(angle-Math.Atan2(delta.Y,delta.X)*180/Math.PI+720)%360;
                double pulse=Math.Max(0,1-since/155);
                bool threat=id==6 || id==14;
                var color=Ink(threat?"#FFAA6E":"#72FFE0");
                double r=10+14*pulse;
                d.PushOpacity(.48+.52*pulse);
                d.DrawEllipse(threat?hot:glow,null,p,r,r);
                d.DrawEllipse(color,null,p,3.4,3.4);
                if(pulse>0){
                    d.PushOpacity(pulse);
                    if(threat){
                        double box=6+12*(1-pulse);
                        d.PushTransform(new RotateTransform(45,p.X,p.Y));
                        d.DrawRectangle(null,new Pen(color,1.45),new Rect(p.X-box,p.Y-box,box*2,box*2));
                        d.Pop();
                    }else{
                        d.DrawEllipse(null,new Pen(color,1.35),p,5+18*(1-pulse),5+18*(1-pulse));
                    }
                    d.Pop();
                }
                d.Pop();
            }

            // 4-HWWF central umbrella hub beacon
            double hubPulse=.85+.15*Math.Sin(phase*Math.PI*6);
            d.DrawEllipse(hubGlow,null,origin,28*hubPulse,28*hubPulse);
            d.DrawEllipse(glow,null,origin,20,20);
            d.DrawEllipse(Ink("#08222B"),new Pen(Ink("#74FFE0"),2.0),origin,10.5,10.5);
            d.DrawEllipse(Ink("#D4FFF4"),null,origin,4.2,4.2);

            // Smooth reveal of left identity & live boot telemetry stages
            double reveal=1-Math.Pow(1-Math.Min(1,phase*3.8),3);
            d.PushOpacity(.3+.7*reveal);
            d.PushTransform(new TranslateTransform(0,9*(1-reveal)));
            d.DrawDrawing(wordmark);
            DrawStage(d,240,"[01]","LOCAL MONITOR & OCR ENGINE",phase>=0.05 && phase<0.38,phase>=0.38 || complete);
            DrawStage(d,264,"[02]","NEW EDEN SDE · 8,490 SYSTEMS",phase>=0.38 && phase<0.78,phase>=0.78 || complete);
            DrawStage(d,288,"[03]","4-HWWF UMBRELLA · 8.0 LY SHELL",phase>=0.78 && !complete,complete || phase>=0.98);
            d.Pop();
            d.Pop();

            // Precision glowing progress bar along footer top edge
            double effective=complete?phase:Math.Min(.92,phase);
            double barWidth=676*effective;
            d.DrawRoundedRectangle(Ink("#16283C"),null,new Rect(42,343,676,3),1.5,1.5);
            if(barWidth>1){
                var barFill=new LinearGradientBrush(ColorOf("#1C8773"),ColorOf("#78FFE2"),0);
                d.DrawRoundedRectangle(barFill,null,new Rect(42,343,barWidth,3),1.5,1.5);
                d.DrawEllipse(glow,null,new Point(42+barWidth,344.5),15,6);
                d.DrawEllipse(Ink("#E8FFFA"),null,new Point(42+barWidth,344.5),2.5,2.5);
            }

            // Footer status message & live percentage / release tag
            Text(d,status,"Microsoft YaHei UI",13,"#D4E4F4",42,366,FontWeights.Normal);
            string pct=((int)Math.Round(effective*100)).ToString()+"%";
            Text(d,pct,"Consolas",12.5,"#6FF0CD",578,367,FontWeights.Bold);
            d.DrawLine(new Pen(Ink("#253D57"),1),new Point(622,367),new Point(622,383));
            Tracked(d,"BETA · 01",636,368,80,11,"#93B3CC");

            d.Pop();

            // Crisp dual bevel window frame
            d.DrawRoundedRectangle(null,new Pen(Ink("#2E4A66"),1.2),bounds,10,10);
            d.DrawRoundedRectangle(null,new Pen(Ink("#2057E2BC"),1),new Rect(1.5,1.5,W-3,H-3),9,9);
        }
    }

    static class Launch
    {
        internal static string ReadyText(Settings config)
        {
            int count=config.Zones.Count(z=>z.Enabled && z.Configured());
            if(count==0)return config.Zones.Count==0?"尚未设置监控区域，请先框选本地名单":"所有监控区域均已停用";
            return config.AutoMonitor?"即将启动 "+count+" 个监控区域":"已加载 "+count+" 个区域，自动监控已关闭";
        }
        internal static Window Create(SplashArt art)
        {
            return new Window{Title=Brand.Title,Icon=Brand.Mark,Width=SplashArt.W,Height=SplashArt.H,Content=art,
                WindowStyle=WindowStyle.None,AllowsTransparency=true,Background=Brushes.Transparent,
                ResizeMode=ResizeMode.NoResize,WindowStartupLocation=WindowStartupLocation.CenterScreen};
        }
        public static async void Start(object sender,StartupEventArgs args)
        {
            await ShowAsync((Application)sender,Settings.Load,(settings,atlas)=>new Dashboard(settings,true,atlas));
        }
        internal static async Task ShowAsync(Application app,Func<Settings> load,Func<Settings,Universe,Dashboard> createBoard)
        {
            Window splash=null;
            bool dismissed=false;
            var tick=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(16)};
            try{
                var art=new SplashArt();
                splash=Create(art);
                splash.Closed+=delegate{if(!dismissed){tick.Stop();app.Shutdown();}};
                splash.Show();
                await Dispatcher.Yield(DispatcherPriority.Background);
                var clock=Stopwatch.StartNew();
                const double interval=1250;
                string message="正在加载星图和监控区域";
                bool ready=false;
                tick.Tick+=delegate{art.Frame(clock.Elapsed.TotalMilliseconds/interval,message,ready);};
                bool animate=SystemParameters.ClientAreaAnimation;
                if(animate)tick.Start();else art.Frame(1,message,false);
                bool invalid=false;
                Settings settings=null;
                var atlas=await Task.Run(()=>{
                    try{settings=load();}catch{settings=new Settings();invalid=true;}
                    return new Universe();
                });
                message=invalid?"配置读取失败，请检查监控区域":ReadyText(settings);
                var board=createBoard(settings,atlas);
                if(invalid)board.Log("读取配置失败，已使用默认设置，请重新选择区域。",true);
                ready=true;
                art.Frame(animate?clock.Elapsed.TotalMilliseconds/interval:1,message,true);
                if(animate){
                    var remaining=Math.Max(0,(int)(interval-clock.Elapsed.TotalMilliseconds));
                    await Task.Delay(remaining);
                    art.Frame(1,message,true);
                    await Dispatcher.Yield(DispatcherPriority.Background);
                }
                tick.Stop();
                if(!splash.IsVisible)return;
                app.MainWindow=board.Main;
                app.ShutdownMode=ShutdownMode.OnMainWindowClose;
                dismissed=true;
                splash.Close();
                board.Main.Show();
            }
            catch(Exception e){
                dismissed=true;
                if(splash!=null && splash.IsVisible)splash.Close();
                MessageBox.Show(e.GetBaseException().Message,"Vale Intel Tool 启动失败");
                app.Shutdown(1);
            }
            finally{tick.Stop();}
        }
    }
}
