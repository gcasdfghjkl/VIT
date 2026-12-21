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
    // Proposal B ("Stealth Vector") carbon-obsidian startup stage with kinetic delta-wing assembly & diagonal scan animation.
    sealed class SplashArt : FrameworkElement
    {
        public const int W=760,H=410;
        readonly Point stageCenter=new Point(552,172);
        readonly Rect bounds=new Rect(.5,.5,W-1,H-1);
        readonly DrawingGroup background=new DrawingGroup(),identity=new DrawingGroup();
        readonly Geometry bladeGeom,wingGeom,notchGeom,squircleClip;
        readonly Brush cyanHalo=Halo("#B838BDF8"),amberHalo=Halo("#CCFB923C"),softGlow=Halo("#5238BDF8");
        readonly Brush bladeFill,wingFill,chassisFill,chassisStroke;
        double phase;
        string status="正在读取本地设置";
        bool complete;

        public SplashArt()
        {
            Width=W;Height=H;
            bladeGeom=FreezeGeom("M 22,85 L 104,23 L 81,100 L 62,72 Z");
            wingGeom=FreezeGeom("M 22,85 L 56,79 L 77,106 L 45,98 Z");
            notchGeom=FreezeGeom("M 66,53 L 88,37 L 77,62 Z");
            squircleClip=new RectangleGeometry(new Rect(4,4,120,120),24,24);
            squircleClip.Freeze();

            bladeFill=Grad("#FFFFFF","#CBD5E1",0,0,1,1,"#E8EEF5",0.5);
            wingFill=Grad("#56D2FF","#0284C7",0,0,1,1,"#38BDF8",0.48);
            chassisFill=Grad("#171A24","#08090D",0,0,1,1,"#0E1017",0.55);
            chassisStroke=Grad("#464F64","#1F2633",0,0,1,1,"#2C3344",0.5);

            using(var d=background.Open())DrawBackdrop(d);
            using(var d=identity.Open())DrawIdentity(d);
            background.Freeze();identity.Freeze();
        }

        static Color ColorOf(string value){return (Color)ColorConverter.ConvertFromString(value);}

        static Geometry FreezeGeom(string data)
        {
            var g=Geometry.Parse(data);
            g.Freeze();
            return g;
        }

        static Brush Grad(string c0,string c1,double x0,double y0,double x1,double y1,string mid,double midOff)
        {
            var b=new LinearGradientBrush{StartPoint=new Point(x0,y0),EndPoint=new Point(x1,y1)};
            b.GradientStops.Add(new GradientStop(ColorOf(c0),0));
            if(!string.IsNullOrEmpty(mid))b.GradientStops.Add(new GradientStop(ColorOf(mid),midOff));
            b.GradientStops.Add(new GradientStop(ColorOf(c1),1));
            b.Freeze();
            return b;
        }

        static double Clamp01(double v){return v<0?0:(v>1?1:v);}
        static double EaseOutCubic(double t){t=Clamp01(t);double u=1-t;return 1-u*u*u;}
        static double EaseOutQuint(double t){t=Clamp01(t);double u=1-t;return 1-u*u*u*u*u;}

        static Brush Ink(string value){return UI.Ink(value);}

        static Brush Halo(string value)
        {
            var c=ColorOf(value);
            var b=new RadialGradientBrush(c,Color.FromArgb(0,c.R,c.G,c.B));
            b.Freeze();return b;
        }

        Point Polar(double radius,double angle)
        {
            double a=angle*Math.PI/180;
            return stageCenter+new Vector(radius*Math.Cos(a),radius*Math.Sin(a));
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

        void DrawBackdrop(DrawingContext d)
        {
            // Carbon-obsidian stealth canvas
            var bg=new LinearGradientBrush(ColorOf("#07080C"),ColorOf("#111520"),24);
            bg.GradientStops.Add(new GradientStop(ColorOf("#0B0D13"),0.52));
            d.DrawRectangle(bg,null,bounds);

            // Subtle cold sky-cyan & deep slate ambient washes around right emblem stage
            d.DrawEllipse(Halo("#2E38BDF8"),null,stageCenter,245,215);
            d.DrawEllipse(Halo("#1C0284C7"),null,new Point(468,64),260,150);
            d.DrawEllipse(Halo("#16F97316"),null,new Point(648,256),155,120);

            // Precision orthogonal micro-grid (right stage)
            var gridPen=StarChart.PenOf("#142C364A",.8);
            for(int i=0;i<14;i++){
                double x=stageCenter.X+36*(i-8);
                if(x>220 && x<W)d.DrawLine(gridPen,new Point(x,0),new Point(x,344));
            }
            for(int i=0;i<9;i++){
                double y=stageCenter.Y+36*(i-4);
                if(y>0 && y<344)d.DrawLine(gridPen,new Point(220,y),new Point(W,y));
            }

            // Signature diagonal stealth vector guide rails (-37 deg, parallel to Proposal B blade)
            var diagPen=StarChart.PenOf("#1C38BDF8",.9);
            var diagFaint=StarChart.PenOf("#123F495E",.8);
            d.DrawLine(diagPen,new Point(358,320),new Point(744,28));
            d.DrawLine(diagFaint,new Point(324,296),new Point(692,16));
            d.DrawLine(diagFaint,new Point(392,344),new Point(760,64));

            // Sparse high-contrast deep-space starfield
            var rand=new Random(242);
            for(int i=0;i<360;i++){
                double x=rand.Next(W),y=rand.Next(344),r=.25+rand.NextDouble()*.7;
                if(x<345 && y<315 && i%6!=0)continue;
                string starTint=i%15==0?"#B0E0F2FE":i%5==0?"#687D8FA8":"#38525F75";
                d.DrawEllipse(Ink(starTint),null,new Point(x,y),r,r);
            }

            // Static precision outer stealth compass rings
            d.DrawEllipse(null,StarChart.PenOf("#223B4559",.9),stageCenter,124,124);
            d.DrawEllipse(null,StarChart.PenOf("#1B38BDF8",.85),stageCenter,148,148);
            for(int i=0;i<72;i++){
                double deg=i*5.0;
                bool major=i%6==0;
                d.DrawLine(StarChart.PenOf(major?"#667DD3FC":"#2E475569",major?1.3:.7),
                    Polar(143,deg),Polar(major?153:147,deg));
            }

            // Subtle 6 LY / 8 LY range ticks on outer ring
            d.DrawRoundedRectangle(Ink("#D80B0E14"),StarChart.PenOf("#3C38BDF8",.8),new Rect(stageCenter.X-148-20,stageCenter.Y-9,40,18),3,3);
            Text(d,"8 LY","Consolas",10,"#7DD3FC",stageCenter.X-148-13,stageCenter.Y-6.5,FontWeights.Bold);
            d.DrawRoundedRectangle(Ink("#D80B0E14"),StarChart.PenOf("#38F97316",.8),new Rect(stageCenter.X+128-18,stageCenter.Y+74,56,18),3,3);
            Text(d,"4-HWWF","Consolas",9.5,"#FDBA74",stageCenter.X+128-12,stageCenter.Y+76.5,FontWeights.Bold);

            // Left deck dark vignette for crisp typography contrast
            var leftMask=new LinearGradientBrush(ColorOf("#F807080C"),ColorOf("#0007080C"),0);
            leftMask.GradientStops.Add(new GradientStop(ColorOf("#E2090B10"),0.68));
            d.DrawRectangle(leftMask,null,new Rect(0,0,412,344));
            d.DrawRectangle(new LinearGradientBrush(ColorOf("#0007080C"),ColorOf("#F507080C"),90),null,new Rect(0,296,W,48));

            // Bottom telemetry footer deck
            d.DrawRectangle(Ink("#08090D"),null,new Rect(0,344,W,H-344));
            d.DrawLine(StarChart.PenOf("#1E2330",1),new Point(0,344),new Point(W,344));

            // Minimalist machined corner HUD brackets
            var bracket=StarChart.PenOf("#5238BDF8",1.2);
            d.DrawLine(bracket,new Point(18,26),new Point(18,16));d.DrawLine(bracket,new Point(18,16),new Point(28,16));
            d.DrawLine(bracket,new Point(W-18,26),new Point(W-18,16));d.DrawLine(bracket,new Point(W-18,16),new Point(W-28,16));
            d.DrawLine(bracket,new Point(18,322),new Point(18,332));d.DrawLine(bracket,new Point(18,332),new Point(28,332));
            d.DrawLine(bracket,new Point(W-18,322),new Point(W-18,332));d.DrawLine(bracket,new Point(W-18,332),new Point(W-28,332));
        }

        void DrawIdentity(DrawingContext d)
        {
            // Proposal B brand icon with clean ambient glow
            d.DrawEllipse(Halo("#3438BDF8"),null,new Point(64,58),34,34);
            d.DrawImage(Brand.Mark,new Rect(42,36,44,44));

            // Top telemetry capsule
            d.DrawRoundedRectangle(Ink("#11141C"),StarChart.PenOf("#272D3B",1),new Rect(100,40,152,20),4,4);
            d.DrawEllipse(Ink("#38BDF8"),null,new Point(111,50),2.7,2.7);
            Tracked(d,"TRANQUILITY TQ",120,44,122,10.5,"#CBD5E1");
            Tracked(d,"STEALTH VECTOR INTEL",101,65,168,9.5,"#71717A");

            // Hero geometric wordmark & subtitle
            d.DrawImage(Brand.Wordmark,new Rect(43,116,228,62));
            Tracked(d,"VALE INTEL TOOL",45,192,224,15,"#7DD3FC");

            // Accent divider rule echoing Proposal B twin amber/cyan signal bars
            d.DrawLine(new Pen(new LinearGradientBrush(ColorOf("#38BDF8"),ColorOf("#0038BDF8"),0),1.2),new Point(74,222),new Point(292,222));
            d.DrawRoundedRectangle(Ink("#F97316"),null,new Rect(44,219.5,14,4.5),1,1);
            d.DrawRoundedRectangle(Ink("#38BDF8"),null,new Rect(61,219.5,9,4.5),1,1);
        }

        void DrawStage(DrawingContext d,double y,string code,string label,bool active,bool done)
        {
            string dotColor=done?"#38BDF8":active?"#F97316":"#2E3442";
            string textColor=done?"#E2E8F0":active?"#FAFAFA":"#6B7280";
            if(done||active)d.DrawEllipse(Halo(done?"#4D38BDF8":"#55F97316"),null,new Point(50,y+7),8,8);
            d.DrawEllipse(Ink(dotColor),null,new Point(50,y+7),2.9,2.9);
            Text(d,code,"Consolas",10.5,done?"#7DD3FC":active?"#FDBA74":"#64748B",63,y,FontWeights.Bold);
            Text(d,label,"Segoe UI Semibold",11,textColor,90,y-.5,FontWeights.SemiBold);
        }

        void DrawStealthHero(DrawingContext d)
        {
            // Rotating dual stealth vernier arcs around emblem
            d.PushTransform(new RotateTransform(-28+140*phase,stageCenter.X,stageCenter.Y));
            d.DrawGeometry(null,StarChart.PenOf("#8838BDF8",1.8),Arc(136,-42,58));
            d.DrawGeometry(null,StarChart.PenOf("#66F97316",1.5),Arc(136,138,34));
            d.Pop();

            d.PushTransform(new RotateTransform(22-96*phase,stageCenter.X,stageCenter.Y));
            d.DrawGeometry(null,StarChart.PenOf("#447DD3FC",1.3),Arc(114,35,72));
            d.DrawGeometry(null,StarChart.PenOf("#3694A3B8",1.2),Arc(114,215,52));
            d.Pop();

            // Expanding stealth pulse ring
            double pulseWave=(phase*1.35)%1.0;
            d.PushOpacity((1-pulseWave)*0.42);
            d.DrawEllipse(null,StarChart.PenOf("#38BDF8",1.3),stageCenter,72+88*pulseWave,72+88*pulseWave);
            d.Pop();

            // Hero Proposal B emblem rendered in 0..128 vector space scaled to 164x164 centered on stageCenter
            const double size=164.0;
            double scale=size/128.0;
            double ox=stageCenter.X-size*.5,oy=stageCenter.Y-size*.5;

            double frameT=EaseOutCubic(phase/0.24);
            double axisT=EaseOutCubic((phase-0.04)/0.34);
            double bladeT=EaseOutQuint((phase-0.06)/0.48);
            double wingT=EaseOutQuint((phase-0.14)/0.50);
            double barT=EaseOutCubic((phase-0.44)/0.36);

            // Ambient under-chassis glow intensifies as wings lock
            double glowR=74+24*bladeT;
            d.PushOpacity(0.32+0.48*bladeT);
            d.DrawEllipse(softGlow,null,stageCenter,glowR,glowR);
            d.Pop();

            d.PushTransform(new TranslateTransform(ox,oy));
            d.PushTransform(new ScaleTransform(scale,scale));

            // 1. Carbon squircle chassis
            double chassisScale=0.92+0.08*frameT;
            d.PushOpacity(0.28+0.72*frameT);
            d.PushTransform(new ScaleTransform(chassisScale,chassisScale,64,64));
            d.DrawRoundedRectangle(chassisFill,new Pen(chassisStroke,2.2),new Rect(3,3,122,122),25,25);

            // Clipped interior animations
            d.PushClip(squircleClip);

            // 2. Diagonal radar vector axis drawing itself from (18,106) -> (108,20)
            if(axisT>0.01){
                Point a0=new Point(18,106);
                Point a1=new Point(18+(108-18)*axisT,106+(20-106)*axisT);
                d.DrawLine(StarChart.PenOf("#293244",1.8),a0,a1);
                if(axisT<0.98){
                    d.DrawLine(StarChart.PenOf("#9938BDF8",2.2),new Point(a1.X-14,a1.Y+13.4),a1);
                    d.DrawEllipse(Ink("#E0F2FE"),null,a1,2.6,2.6);
                }
            }

            // 3. Lower sky-cyan kinetic wing flying in along stealth vector
            double wingShift=(1-wingT);
            d.PushOpacity(0.12+0.88*wingT);
            d.PushTransform(new TranslateTransform(-28*wingShift,22*wingShift));
            if(wingShift>0.04){
                d.PushOpacity(wingShift*0.55);
                d.DrawLine(StarChart.PenOf("#6638BDF8",5.0),new Point(22,85),new Point(22-22*wingShift,85+17*wingShift));
                d.Pop();
            }
            d.DrawGeometry(wingFill,null,wingGeom);
            d.Pop();
            d.Pop();

            // 4. Main titanium stealth delta blade gliding in & locking into place
            double bladeShift=(1-bladeT);
            d.PushOpacity(0.18+0.82*bladeT);
            d.PushTransform(new TranslateTransform(-36*bladeShift,27*bladeShift));
            d.DrawGeometry(bladeFill,null,bladeGeom);
            d.DrawGeometry(Ink("#0B0D12"),null,notchGeom);

            // 5. Diagonal specular scanline sweep across the assembled blade (phase 0.28 -> 0.96)
            if(phase>=0.24){
                double scanT=Clamp01((phase-0.24)/0.72);
                double sweepPos=-36+188*scanT;
                d.PushClip(bladeGeom);
                d.PushTransform(new RotateTransform(-38,64,64));
                var beam=new LinearGradientBrush{StartPoint=new Point(0,0),EndPoint=new Point(1,0)};
                beam.GradientStops.Add(new GradientStop(ColorOf("#0038BDF8"),0));
                beam.GradientStops.Add(new GradientStop(ColorOf("#4038BDF8"),0.38));
                beam.GradientStops.Add(new GradientStop(ColorOf("#C8E0F2FE"),0.52));
                beam.GradientStops.Add(new GradientStop(ColorOf("#00FFFFFF"),1));
                d.DrawRectangle(beam,null,new Rect(sweepPos-16,-20,34,168));
                d.Pop();
                d.Pop();
            }
            d.Pop();
            d.Pop();

            // 6. Twin telemetry lock bars (amber + cyan) expanding & pulsing on lock
            if(barT>0.01){
                double w1=15*barT,w2=10*barT;
                d.DrawRoundedRectangle(Ink("#F97316"),null,new Rect(90,87,w1,5.5),1.2,1.2);
                d.DrawRoundedRectangle(Ink("#38BDF8"),null,new Rect(90,96.5,w2,4.5),1.2,1.2);
                if(phase>0.55){
                    double lockPulse=0.55+0.45*Math.Sin((phase-0.55)*Math.PI*6);
                    d.PushOpacity(0.65*lockPulse);
                    d.DrawEllipse(amberHalo,null,new Point(97.5,89.7),16,9);
                    d.Pop();
                }
            }

            d.Pop(); // squircleClip
            d.Pop(); // chassisScale
            d.Pop(); // chassisOpacity
            d.Pop(); // scale
            d.Pop(); // translate

            // Live micro-beacon nodes on outer compass ring
            double[] nodeAngles={-38,142,226};
            for(int i=0;i<nodeAngles.Length;i++){
                Point p=Polar(148,nodeAngles[i]);
                double blink=0.45+0.55*Math.Sin(phase*Math.PI*5+i*2.1);
                bool hotNode=(i==0);
                d.PushOpacity(blink);
                d.DrawEllipse(hotNode?amberHalo:cyanHalo,null,p,8,8);
                d.DrawEllipse(Ink(hotNode?"#F97316":"#38BDF8"),null,p,2.6,2.6);
                d.Pop();
            }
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

            // Proposal B Stealth Vector kinetic hero animation
            DrawStealthHero(d);

            // Smooth reveal of left identity & live boot telemetry stages
            double reveal=1-Math.Pow(1-Math.Min(1,phase*3.6),3);
            d.PushOpacity(.32+.68*reveal);
            d.PushTransform(new TranslateTransform(0,8*(1-reveal)));
            d.DrawDrawing(identity);
            DrawStage(d,240,"[01]","LOCAL MONITOR & OCR ENGINE",phase>=0.05 && phase<0.38,phase>=0.38 || complete);
            DrawStage(d,264,"[02]","NEW EDEN SDE  8,490 SYSTEMS",phase>=0.38 && phase<0.78,phase>=0.78 || complete);
            DrawStage(d,288,"[03]","4-HWWF UMBRELLA  8.0 LY SHELL",phase>=0.78 && !complete,complete || phase>=0.98);
            d.Pop();
            d.Pop();

            // Precision glowing progress bar along footer top edge
            double effective=complete?phase:Math.Min(.92,phase);
            double barWidth=676*effective;
            d.DrawRoundedRectangle(Ink("#181C26"),null,new Rect(42,343,676,3),1.5,1.5);
            if(barWidth>1){
                var barFill=new LinearGradientBrush(ColorOf("#0284C7"),ColorOf("#38BDF8"),0);
                barFill.GradientStops.Add(new GradientStop(ColorOf("#7DD3FC"),0.88));
                barFill.GradientStops.Add(new GradientStop(ColorOf("#F97316"),1.0));
                d.DrawRoundedRectangle(barFill,null,new Rect(42,343,barWidth,3),1.5,1.5);
                d.DrawEllipse(cyanHalo,null,new Point(42+barWidth,344.5),14,6);
                d.DrawEllipse(Ink("#F8FAFC"),null,new Point(42+barWidth,344.5),2.4,2.4);
            }

            // Footer status message & live percentage / version tag
            Text(d,status,"Microsoft YaHei UI",13,"#E2E8F0",42,366,FontWeights.Normal);
            string pct=((int)Math.Round(effective*100)).ToString()+"%";
            Text(d,pct,"Consolas",12.5,"#7DD3FC",556,367,FontWeights.Bold);
            d.DrawLine(StarChart.PenOf("#272D3B",1),new Point(598,367),new Point(598,383));
            Tracked(d,"V "+Updater.CurrentVersion,609,368,101,11,"#94A3B8");

            d.Pop();

            // Crisp carbon-titanium dual bevel window frame
            d.DrawRoundedRectangle(null,StarChart.PenOf("#32394A",1.2),bounds,10,10);
            d.DrawRoundedRectangle(null,StarChart.PenOf("#2238BDF8",1),new Rect(1.5,1.5,W-3,H-3),9,9);
        }
    }

    static class Launch
    {
        internal static string ReadyText(Settings config)
        {
            int count=config.Zones.Count(z=>z.Enabled && z.Configured());
            if(!config.LocalAllowed())return "本地预警（灰度）已关闭 · 可在设置中开启";
            if(count==0)return config.Zones.Count==0?"尚未设置监控区域，请先框选本地名单":"所有监控区域均已停用";
            if(config.AutoMonitor && !config.LocalRiskAccepted)return count+" 个监控区域等待账号风险确认";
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
