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
    // One cached star field and one rotating sweep, rendered in WPF device-independent units.
    sealed class SplashArt : FrameworkElement
    {
        public const int W=720,H=390;
        readonly Point origin=new Point(514,169);
        readonly Rect bounds=new Rect(.5,.5,W-1,H-1);
        readonly DrawingGroup background=new DrawingGroup(),sweep=new DrawingGroup(),wordmark=new DrawingGroup();
        readonly Dictionary<string,Brush> colors=new Dictionary<string,Brush>();
        readonly Point[] sites={
            new Point(368,137),new Point(402,152),new Point(427,104),new Point(476,118),
            new Point(492,73),new Point(556,57),new Point(578,103),new Point(628,122),
            new Point(653,173),new Point(590,181),new Point(558,146),new Point(514,169),
            new Point(461,190),new Point(419,218),new Point(474,238),new Point(515,267),
            new Point(552,219),new Point(594,281),new Point(626,226),new Point(533,309)};
        readonly Brush glow=Halo("#BB41FFDB"),hot=Halo("#FFFF955E");
        double phase;
        string status="正在读取本地设置";
        bool complete;
        public SplashArt()
        {
            Width=W;Height=H;
            using(var d=background.Open())Sky(d);
            using(var d=sweep.Open())Sector(d);
            using(var d=wordmark.Open())DrawIdentity(d);
            background.Freeze();sweep.Freeze();wordmark.Freeze();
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
        void Text(DrawingContext d,string value,string face,double size,string color,double x,double y)
        {
            var t=new FormattedText(value,CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                new Typeface(face),size,Ink(color),VisualTreeHelper.GetDpi(this).PixelsPerDip);
            d.DrawText(t,new Point(x,y));
        }
        void Sky(DrawingContext d)
        {
            d.DrawRectangle(new LinearGradientBrush(ColorOf("#07101B"),ColorOf("#0A1C2C"),10),null,bounds);
            d.DrawEllipse(Halo("#45176973"),null,origin,245,236);
            d.DrawEllipse(Halo("#292A498E"),null,new Point(371,40),315,183);
            for(int i=0;i<16;i++){
                double x=origin.X+40*(i-10);
                d.DrawLine(new Pen(Ink("#143F6B88"),.8),new Point(x,0),new Point(x,328));
            }
            for(int i=0;i<9;i++){
                double y=origin.Y+40*(i-4);
                d.DrawLine(new Pen(Ink("#143F6B88"),.8),new Point(100,y),new Point(W,y));
            }
            var rand=new Random(506);
            for(int i=0;i<620;i++){
                double x=rand.Next(W),y=rand.Next(H),r=.25+rand.NextDouble()*.72;
                if(x<310 && y<290 && i%8!=0)continue;
                d.DrawEllipse(Ink(i%10==0?"#ABACD2F0":"#586A9ABA"),null,new Point(x,y),r,r);
            }
            foreach(double r in new[]{35,69,103,138,150,184,224,268})
                d.DrawEllipse(null,new Pen(Ink(r==138?"#8B59C1C1":r>150?"#3340778D":"#6659A0AA"),r==138?1.25:.7),origin,r,r);
            for(int i=0;i<144;i++){
                if(i%18==0)d.DrawLine(new Pen(Ink("#445798AE"),.75),Polar(13,i*2.5),Polar(180,i*2.5));
                d.DrawLine(new Pen(Ink(i%6==0?"#AF78E4D8":"#6073AABA"),i%6==0?1.6:.8),Polar(140,i*2.5),Polar(i%6==0?149:144,i*2.5));
            }
            foreach(var route in new[]{new[]{0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15,16,9,18,17,15,19},new[]{1,12,14,16,11,3,6,10}}){
                for(int i=1;i<route.Length;i++)d.DrawLine(new Pen(Ink("#865EAFBB"),1.1),sites[route[i-1]],sites[route[i]]);
            }
            foreach(var p in sites)d.DrawEllipse(Ink("#143C4B"),new Pen(Ink("#87BFCD"),1),p,3.3,3.3);
            d.DrawRectangle(new LinearGradientBrush(ColorOf("#FF07101B"),ColorOf("#0007101B"),0),null,new Rect(0,0,385,334));
            d.DrawRectangle(new LinearGradientBrush(ColorOf("#00070F1B"),ColorOf("#FF070F1B"),90),null,new Rect(0,288,W,55));
            d.DrawRectangle(Ink("#070F1B"),null,new Rect(0,343,W,47));
        }
        void Sector(DrawingContext d)
        {
            for(int i=0;i<74;i++){
                int opacity=(int)(77*Math.Pow(1-i/74.0,2));
                var piece=new StreamGeometry();
                using(var c=piece.Open()){
                    c.BeginFigure(origin,true,true);c.LineTo(Polar(137,-i),true,false);c.LineTo(Polar(137,-i-1.5),true,false);
                }
                d.DrawGeometry(Ink("#"+opacity.ToString("X2")+"32EEC3"),null,piece);
            }
            d.DrawLine(new Pen(Ink("#455AF9D9"),5),origin,Polar(137,0));
            d.DrawLine(new Pen(Ink("#ADFCE7"),1.55),origin,Polar(137,0));
            d.DrawEllipse(Ink("#EBFFFA"),null,Polar(137,0),2.6,2.6);
        }
        void Tracked(DrawingContext d,string value,double x,double y,double width,double size,string color)
        {
            var face=new Typeface("Segoe UI Semibold");
            var glyphs=value.Select(ch=>new FormattedText(ch.ToString(),CultureInfo.InvariantCulture,FlowDirection.LeftToRight,
                face,size,Ink(color),VisualTreeHelper.GetDpi(this).PixelsPerDip)).ToArray();
            double gap=(width-glyphs.Sum(t=>t.WidthIncludingTrailingWhitespace))/(glyphs.Length-1);
            foreach(var glyph in glyphs){
                d.DrawText(glyph,new Point(x,y));x+=glyph.WidthIncludingTrailingWhitespace+gap;
            }
        }
        void DrawIdentity(DrawingContext d)
        {
            d.DrawImage(Brand.Mark,new Rect(40,32,48,48));
            Tracked(d,"TRANQUILITY",101,48,113,11,"#97B6C6");
            d.DrawImage(Brand.Wordmark,new Rect(46,131,244,64));
            Tracked(d,"VALE INTEL TOOL",48,218,231,16,"#8CDED2");
            Text(d,"4-HWWF","Consolas",12,"#D6FFFC",527,165);
            d.DrawEllipse(Ink("#FF9D66"),null,sites[6],3.8,3.8);
        }
        public void Frame(double progress,string message,bool ready)
        {
            phase=Math.Max(0,Math.Min(1,progress));status=message;complete=ready;
            InvalidateVisual();
        }
        protected override void OnRender(DrawingContext d)
        {
            d.PushClip(new RectangleGeometry(bounds,3,3));
            d.DrawDrawing(background);
            double angle=-115+444*phase;
            d.PushTransform(new RotateTransform(angle,origin.X,origin.Y));
            d.DrawDrawing(sweep);
            d.Pop();
            foreach(int id in new[]{2,4,6,9,12,14,16,18}){
                Point p=sites[id];var delta=p-origin;
                double since=(angle-Math.Atan2(delta.Y,delta.X)*180/Math.PI+720)%360;
                double pulse=Math.Max(0,1-since/150);
                bool amber=id==6 || id==14;
                var color=Ink(amber?"#FFB47E":"#78FFE2");
                double r=10+13*pulse;
                d.PushOpacity(.5+.5*pulse);
                d.DrawEllipse(amber?hot:glow,null,p,r,r);
                d.DrawEllipse(color,null,p,3.5,3.5);
                if(pulse>0){
                    d.PushOpacity(pulse);
                    d.DrawEllipse(null,new Pen(color,1.4),p,5+18*(1-pulse),5+18*(1-pulse));d.Pop();
                }
                d.Pop();
            }
            d.DrawEllipse(glow,null,origin,23,23);
            d.DrawEllipse(Ink("#0B2930"),new Pen(Ink("#7BFCDA"),1.8),origin,10,10);
            d.DrawEllipse(Ink("#B5FFEE"),null,origin,4,4);
            double reveal=1-Math.Pow(1-Math.Min(1,phase*4),3);
            d.PushOpacity(.32+.68*reveal);d.PushTransform(new TranslateTransform(0,10*(1-reveal)));
            d.DrawDrawing(wordmark);d.Pop();d.Pop();
            d.DrawRectangle(Ink("#223D4B"),null,new Rect(45,327,630,2));
            double length=630*(complete?phase:Math.Min(.9,phase));
            d.DrawRectangle(new LinearGradientBrush(ColorOf("#20796A"),ColorOf("#78FFDF"),0),null,new Rect(45,327,length,2));
            d.DrawEllipse(glow,null,new Point(45+length,328),12,5);
            Text(d,status,"Microsoft YaHei UI",13,"#B8D2E3",45,346);
            Tracked(d,"BETA  01",599,347,75,11,"#A0BED0");
            d.Pop();
            d.DrawRoundedRectangle(null,new Pen(Ink("#416073"),1),bounds,3,3);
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
            var tick=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(20)};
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
