using System;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace LocalWatch
{
    partial class StarChart
    {
        internal IntelFrame Intel=new IntelFrame();
        int duration,lossSeconds;
        // Per-system arrival pulse stamps: value = (utc stamp, isKill).  Bounded at 64 entries.
        readonly Dictionary<int,Tuple<DateTime,bool>> _pulses=new Dictionary<int,Tuple<DateTime,bool>>();
        static readonly TimeSpan PulseDuration=TimeSpan.FromSeconds(1.3);
        internal void PulseArrival(int systemId,bool kill)
        {
            if(!SystemParameters.ClientAreaAnimation)return;
            if(_pulses.Count>=64 && !_pulses.ContainsKey(systemId)){
                // Evict oldest entry.
                int oldest=0;DateTime min=DateTime.MaxValue;
                foreach(var kv in _pulses)if(kv.Value.Item1<min){min=kv.Value.Item1;oldest=kv.Key;}
                _pulses.Remove(oldest);
            }
            _pulses[systemId]=Tuple.Create(DateTime.UtcNow,kill);
            InvalidateVisual();
        }
        void DrawArrivalPulses(DrawingContext d)
        {
            if(_pulses.Count==0)return;
            if(!SystemParameters.ClientAreaAnimation)return;
            var now=DateTime.UtcNow;
            var expired=new List<int>();
            foreach(var kv in _pulses){
                double age=(now-kv.Value.Item1).TotalSeconds;
                if(age<0 || age>=PulseDuration.TotalSeconds){expired.Add(kv.Key);continue;}
                Star star;if(!map.Stars.TryGetValue(kv.Key,out star)||!OnMap(star))continue;
                var p=P(star);
                bool isKill=kv.Value.Item2;
                double maxRadius=isKill?38:46;
                // Radius: 11 → maxRadius over PulseDuration.
                var radAnim=new DoubleAnimation(11,maxRadius,new Duration(PulseDuration)){
                    BeginTime=TimeSpan.FromSeconds(-age),FillBehavior=FillBehavior.Stop};
                // Opacity: 0.72 → 0 over PulseDuration.
                var opAnim=new DoubleAnimation(0.72,0,new Duration(PulseDuration)){
                    BeginTime=TimeSpan.FromSeconds(-age),FillBehavior=FillBehavior.Stop};
                var radClock=radAnim.CreateClock();
                var opClock=opAnim.CreateClock();
                d.PushOpacity(0,opClock);
                string ringColor=isKill?"#FFA970":"#65D9F1";
                d.DrawEllipse(null,PenOf(ringColor,isKill?1.4:1.6),p,null,11,radClock,11,radClock);
                d.Pop();
            }
            foreach(var id in expired)_pulses.Remove(id);
        }
        internal List<Signal> Losses=new List<Signal>();
        internal void SetKills(List<Signal> losses,int seconds)
        {
            lossSeconds=seconds;Losses=losses;if(hovered!=null)RefreshHover();InvalidateVisual();
        }
        internal void ExpireKills(DateTime now)
        {
            if(horkFlashAt!=default(DateTime) && now>=horkFlashAt.AddSeconds(15)){horkFlashAt=default(DateTime);InvalidateVisual();}
            if(replay!=null && now>=replay.Until){replay=null;InvalidateVisual();}
            if(horkNotice!=null && now>=horkNotice.Until){horkNotice=null;InvalidateVisual();}
            if(Losses.RemoveAll(x=>(now-x.Time).TotalSeconds>=lossSeconds)>0){if(hovered!=null)RefreshHover();InvalidateVisual();}
        }
        internal string HoverIntel(Star s)
        {
            var watch=Intel.Watches.FirstOrDefault(w=>w.Latest.At==s);
            var item=Intel.Bubbles.FirstOrDefault(b=>b.At==s);
            var loss=Losses.FirstOrDefault(b=>b.At==s);
            return String.Join("   /   ",new[]{watch==null?"":watch.Detail,
                item==null?"":item.Brief,loss==null?"":"zKB 损失 "+loss.Brief}.Where(t=>t!=""));
        }
        void DrawMissing(DrawingContext d,Point p)
        {
            var pen=PenOf("#CA8A04",1.5,DashStyles.Dash);
            d.PushOpacity(0.75);
            d.DrawEllipse(null,pen,p,11,11);
            d.Pop();
        }
        void Warning(DrawingContext d,Star a,Point p)
        {
            if(Intel.EssAlerts.ContainsKey(a.Id)){
                d.DrawEllipse(Ink("#38F59E0B"),PenOf("#F59E0B",2.2,essDash),p,15.5,15.5);
                d.DrawEllipse(Ink("#FBBF24"),null,new Point(p.X+11,p.Y-11),3.2,3.2);
            }
            bool crowd=Intel.Crowds.Contains(a.Id),valuable=Intel.Valuable.Contains(a.Id);
            if(crowd){
                d.DrawEllipse(Ink("#A80B1937"),PenOf("#FF526E",1.8),p,14,14);
                d.DrawEllipse(Ink("#920D28"),PenOf("#EF4562",2.6),p,10,10);
            }
            if(valuable){
                var crown=PenOf("#FFE053",2.4);
                d.PushTransform(new RotateTransform(45,p.X,p.Y));
                d.DrawRectangle(null,crown,new Rect(p.X-10,p.Y-10,20,20));d.Pop();
                if(!crowd)d.DrawEllipse(Ink("#FFD640"),null,p,5,5);
            }
            if(Intel.Watches.Any(w=>w.Latest.At==a)){
                var pulse=new DoubleAnimation(.45,1,TimeSpan.FromSeconds(.95)){AutoReverse=true,
                    RepeatBehavior=RepeatBehavior.Forever,BeginTime=TimeSpan.FromSeconds(-(DateTime.UtcNow.TimeOfDay.TotalSeconds%1.9))};
                d.PushOpacity(1,pulse.CreateClock());
                d.DrawEllipse(null,PenOf("#FF85DB",2.7),p,17,17);
                d.Pop();
                d.DrawEllipse(Ink("#FF85DB"),null,new Point(p.X,p.Y-17),3.3,3.3);
                return;
            }
            if(crowd || valuable)return;
            double energy;if(!Intel.Strength.TryGetValue(a.Id,out energy))return;
            bool low=Intel.LowPriority.Contains(a.Id);
            d.PushOpacity(low?0.42:(.16+.84*energy));
            var warning=PenOf(low?"#71717A":"#FFAA79",low?1.2:1.3+energy);
            d.PushTransform(new RotateTransform(45,p.X,p.Y));
            d.DrawRectangle(null,warning,new Rect(p.X-10,p.Y-10,20,20));d.Pop();
            d.DrawEllipse(Ink(low?"#94A3B8":"#FF935E"),null,p,low?3.8:4.5,low?3.8:4.5);
            d.Pop();
        }
        Typeface uiFont=Themes.ActiveUiTypeface;
        internal readonly HashSet<int> BridgeEndpoints=new HashSet<int>();
        readonly Dictionary<string,FormattedText> noteCache=new Dictionary<string,FormattedText>();
        internal void SetIntel(IntelFrame next,int seconds)
        {
            bool refresh=next.Watches.Count>0 || next.EssAlerts.Count>0 || next.Strength.Count>0 || next.Missing.Count>0 || next.SafeConfirmed.Count>0 ||
                !Intel.Watches.Select(w=>w.Latest).SequenceEqual(next.Watches.Select(w=>w.Latest)) || duration!=seconds ||
                !next.Risk.SetEquals(Risk) || !Intel.Missing.SetEquals(next.Missing) || !Intel.LowPriority.SetEquals(next.LowPriority) ||
                !Intel.Bubbles.SequenceEqual(next.Bubbles) ||
                !Intel.Tracks.SelectMany(t=>t.Stops).SequenceEqual(next.Tracks.SelectMany(t=>t.Stops));
            Intel=next;Risk=next.Risk;duration=seconds;
            if(refresh && hovered!=null)RefreshHover();
            if(refresh || next.Bubbles.Any(b=>(b is BucketBubble?BucketBubble.Seconds:b.Kind=="安全"?Math.Min(seconds,12):seconds)-(DateTime.UtcNow-(b.Kind=="安全"?b.SafeAt:b.Time)).TotalSeconds<5))InvalidateVisual();
        }
        bool OnMap(Star a)
        {
            return a!=null && a.Plotted && (cluster==null || layout.ContainsKey(a.Id)) && Inside(P(a));
        }
        FormattedText Note(string value,string color,double size,double width)
        {
            string key=color+"|"+size+"|"+width+"|"+renderDpi+"|"+value;
            FormattedText text;
            if(!noteCache.TryGetValue(key,out text)){
                if(noteCache.Count>=512)noteCache.Clear();
                text=new FormattedText(value,CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,uiFont,size,Ink(color),renderDpi)
                    {MaxTextWidth=width,MaxLineCount=1,Trimming=TextTrimming.CharacterEllipsis};
                noteCache.Add(key,text);
            }
            return text;
        }
        void Trail(DrawingContext d,Trace track,DateTime now)
        {
            var steps=track.Stops;
            double energy;
            if(!Intel.Strength.TryGetValue(steps.Last().At.Id,out energy))energy=1;
            d.PushOpacity(.16+.84*energy);
            var arrow=PenOf("#FFDF86",2.1);
            for(int i=1;i<steps.Count;i++){
                if(!OnMap(steps[i-1].At)||!OnMap(steps[i].At))continue;
                Point start=P(steps[i-1].At),end=P(steps[i].At);
                Vector unit=end-start;
                if(unit.Length<24)continue;
                unit.Normalize();
                var normal=new Vector(-unit.Y,unit.X);
                start+=unit*8;end-=unit*11;
                d.PushOpacity(i==steps.Count-1?1:.62);
                d.DrawLine(PenOf("#804E291E",6),start,end);
                var tail=new LinearGradientBrush(Color.FromArgb(12,255,170,48),Color.FromRgb(255,197,91),start,end){MappingMode=BrushMappingMode.Absolute};
                var trailPen=new Pen(tail,2.8);trailPen.Freeze(); // Absolute endpoints vary on pan/zoom.
                d.DrawLine(trailPen,start,end);
                d.DrawLine(arrow,end,end-unit*7+normal*4);
                d.DrawLine(arrow,end,end-unit*7-normal*4);
                if(i==steps.Count-1){
                    double age=Math.Max(0,(now-steps.Last().Time).TotalSeconds);
                    var move=new PointAnimation(start,end,new Duration(TimeSpan.FromSeconds(1.65))){
                        RepeatBehavior=RepeatBehavior.Forever,BeginTime=TimeSpan.FromSeconds(-(age%1.65))};
                    var motion=move.CreateClock();
                    d.DrawEllipse(Ink("#66FFB956"),null,start,motion,8,null,8,null);
                    d.DrawEllipse(Ink("#FFF4C3"),null,start,motion,3.7,null,3.7,null);
                }
                d.Pop();
            }
            d.Pop();
        }
        internal FrameworkElement DistanceHud;
        internal Rect DistanceBounds {
            get {
                var hud=DistanceHud;
                if(hud==null || hud.Visibility!=Visibility.Visible || hud.ActualWidth<=0 || hud.ActualHeight<=0 ||
                    FindCommonVisualAncestor(hud)==null)return Rect.Empty;
                return hud.TransformToVisual(this).TransformBounds(new Rect(hud.RenderSize));
            }
        }
        // Display only: never feed a replay back into risk, sound or the pilot ledger.
        sealed class EventBubble : Signal
        {
            internal DateTime Until;
            internal SoundEntry Entry;
            internal string Heading,Line;
        }
        EventBubble replay,horkNotice;
        DateTime horkFlashAt;
        internal bool HorkFlashing {get{return horkFlashAt!=default(DateTime) && (DateTime.UtcNow-horkFlashAt).TotalSeconds<15;}}
        internal bool HorkBackdropActive {get{return Projecting && !InClusterView && Rally!=null && Rally.Id==30000240 && HorkFlashing;}}
        void DrawHorkBackdrop(DrawingContext d)
        {
            if(!HorkBackdropActive)return;
            bool light=Themes.Current.Light;
            var accent=(Color)ColorConverter.ConvertFromString(Themes.Current.Accent);
            var warm=light?Color.FromRgb(226,139,143):Color.FromRgb(132,63,79);
            var tint=Color.FromRgb((byte)((warm.R*3+accent.R)/4),(byte)((warm.G*3+accent.G)/4),(byte)((warm.B*3+accent.B)/4));
            var wash=new SolidColorBrush(tint){Opacity=light?.12:.18};
            double age=Math.Max(0,(DateTime.UtcNow-horkFlashAt).TotalSeconds);
            wash.BeginAnimation(Brush.OpacityProperty,new DoubleAnimation(light?.12:.18,light?.20:.29,new Duration(TimeSpan.FromSeconds(2.5))){
                AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever,BeginTime=TimeSpan.FromSeconds(-(age%5))});
            d.DrawRectangle(wash,null,new Rect(RenderSize));
            var glow=new RadialGradientBrush(Color.FromArgb(light?(byte)38:(byte)45,tint.R,tint.G,tint.B),Colors.Transparent);
            var star=map.Find("Horkkisen");if(star==null)return;
            var p=P(star);
            d.DrawEllipse(glow,null,p,Math.Max(180,ActualWidth*.35),Math.Max(130,ActualHeight*.35));
            d.DrawRoundedRectangle(null,PenOf(light?"#665E3440":"#667E5365",2),new Rect(2,2,Math.Max(0,ActualWidth-4),Math.Max(0,ActualHeight-4)),6,6);
        }
        void DrawHorkFlash(DrawingContext d)
        {
            var star=map.Find("Horkkisen");
            if(!HorkFlashing || !OnMap(star))return;
            var p=P(star);
            double age=Math.Max(0,(DateTime.UtcNow-horkFlashAt).TotalSeconds);
            for(int i=0;i<2;i++){
                var animation=new DoubleAnimation(8,34,new Duration(TimeSpan.FromSeconds(1.5))){
                    BeginTime=TimeSpan.FromSeconds(-((age+i*.75)%1.5)),RepeatBehavior=RepeatBehavior.Forever};
                var radius=animation.CreateClock();
                d.DrawEllipse(null,PenOf("#DDE8A5FF",2),p,null,8,radius,8,radius);
            }
            d.DrawEllipse(Ink("#5AE879FF"),null,p,17,17);
            d.DrawEllipse(Ink("#FFF0C7FF"),null,p,5.5,5.5);
        }
        internal void ShowEvent(Star star,SoundEntry entry,bool history)
        {
            var notice=new EventBubble{At=star,Time=entry.Time,Until=DateTime.UtcNow.AddSeconds(history?30:Math.Max(15,duration)),
                KillKey=(history?"replay/":"hork/")+Guid.NewGuid().ToString("N"),Kind="事件",
                Heading=(history?"回放 · ":"")+entry.Cause,Line=(entry.Preview??entry.Note??entry.Cause).Replace('\n',' ').Replace('\r',' ').Trim(),
                Entry=entry,Colored=entry.Enhanced,Targets=entry.Pilots??new string[0]};
            if(history)replay=notice;else{horkNotice=notice;horkFlashAt=DateTime.UtcNow;}
            InvalidateVisual();
        }
        internal void ClearReplay(){replay=null;InvalidateVisual();}
        internal void RetractEvent(SoundEntry entry)
        {
            if(replay!=null && replay.Entry==entry)ClearReplay();
            if(horkNotice!=null && horkNotice.Entry==entry){horkNotice=null;horkFlashAt=default(DateTime);InvalidateVisual();}
        }
        Rect ChooseBox(Point p,double width,double height,List<Rect> taken,List<Point> points)
        {
            Rect best=Rect.Empty;
            double score=double.MaxValue;
            var offsets=Projecting?new[]{-width/2,14,-width-14,-width*.8,-width*.2,95,-width-95}:new[]{-width/2,14,-width-14};
            foreach(double gap in Projecting?new[]{25.0,65.0,110.0,165.0,225.0,ActualHeight}:new[]{24.0,65.0,108.0}){
                foreach(double dx in offsets){
                    foreach(double dy in new[]{-height-gap,gap}){
                        double x=Math.Min(ActualWidth-width-6,Math.Max(6,p.X+dx));
                        double y=Math.Min(ActualHeight-height-6,Math.Max(6,p.Y+dy));
                        var rect=new Rect(x,y,width,height);
                        var padded=rect;padded.Inflate(7,7);
                        if(padded.Contains(p) || taken.Any(q=>q.IntersectsWith(padded)))continue;
                        double cost=Math.Abs(p.X-(x+width/2))*.11+(dy>0?15:0);
                        if(!Projecting)cost+=gap;
                        if(Projecting){
                            // A leader ends at the nearest edge. Avoid crossing earlier cards.
                            var edge=new Point(Math.Max(x,Math.Min(p.X,rect.Right)),Math.Max(y,Math.Min(p.Y,rect.Bottom)));
                            var v=edge-p;
                            double distance=v.Length;
                            cost+=distance+Math.Max(0,distance-170)*3;
                            if(cost>=score)continue;
                            foreach(var card in taken){
                                if(card.Contains(p))continue;
                                if(card.Contains(p+v*.33)||card.Contains(p+v*.66))cost+=100;
                            }
                        }
                        foreach(var point in points){
                            if(padded.Contains(point))cost+=Projecting?55:38;
                            if(cost>=score)break;
                        }
                        if(cost<score){score=cost;best=rect;}
                    }
                }
            }
            return best;
        }
        readonly Dictionary<string,DateTime> dismissed=new Dictionary<string,DateTime>();
        internal readonly List<Tuple<Rect,string>> CloseButtons=new List<Tuple<Rect,string>>();
        internal readonly List<Tuple<Rect,string>> HistoryMarks=new List<Tuple<Rect,string>>();
        internal string HistoryAt(Point p){foreach(var mark in HistoryMarks)if(mark.Item1.Contains(p))return mark.Item2;return null;}
        string pressedClose;
        internal string CloseAt(Point point)
        {
            foreach(var button in CloseButtons)if(button.Item1.Contains(point))return button.Item2;
            return null;
        }
        internal void DismissBubble(string key)
        {
            if(String.IsNullOrEmpty(key))return;
            if(replay!=null && key==replay.BubbleKey){ClearReplay();return;}
            if(horkNotice!=null && key==horkNotice.BubbleKey){horkNotice=null;InvalidateVisual();return;}
            dismissed[key]=DateTime.UtcNow.AddHours(1);
            InvalidateVisual();
        }
        bool VisibleBubble(Signal report)
        {
            return OnMap(report.At) && (dismissed.Count==0 || !dismissed.ContainsKey(report.BubbleKey));
        }
        void DrawIntel(DrawingContext d)
        {
            if(ActualWidth<260 || ActualHeight<126)return;
            var now=DateTime.UtcNow;
            if(dismissed.Count!=0)foreach(var expired in dismissed.Where(p=>p.Value<=now).Select(p=>p.Key).ToArray())dismissed.Remove(expired);
            var essItems=Intel.EssAlerts.Values.Where(VisibleBubble).OrderByDescending(e=>e.Time).Take(3).ToList();
            var watches=Intel.Watches.Where(w=>VisibleBubble(w.Latest)).GroupBy(w=>w.Latest.At).Select(g=>g.First()).ToList();
            var shown=essItems.Concat(watches.Select(w=>w.Latest).Take(3)).Concat(Intel.Bubbles.Where(b=>VisibleBubble(b)&&!essItems.Contains(b)&&!watches.Any(w=>w.Latest==b))
                .OrderByDescending(b=>b is BucketBubble?4:b.Crowd?3:b.HighValue?2:b.Kind=="安全"?1:Intel.LowPriority.Contains(b.At.Id)?-1:0))
                .Take(6).Concat(Losses.Where(VisibleBubble).Take(3)).ToList();
            var tracks=Intel.Tracks.Where(t=>OnMap(t.Stops.Last().At)).Take(6).ToList();
            foreach(var track in tracks)Trail(d,track,now);
            if(Projecting&&!ShowBubbles)shown.Clear();
            else if(Projecting && !InClusterView && horkNotice!=null && horkNotice.Until>now && OnMap(horkNotice.At)){
                shown.RemoveAll(s=>s.At==horkNotice.At && (s.SpecialWatch || s.Kind=="击毁"));
                shown.Insert(0,horkNotice);
            }
            if(replay!=null && replay.Until>now && Selected==replay.At && OnMap(replay.At)){
                shown.RemoveAll(s=>s.At==replay.At);
                shown.Insert(0,replay);
            }
            if(shown.Count==0)return;
            var taken=new List<Rect>();
            var hud=DistanceBounds;
            if(!hud.IsEmpty)taken.Add(hud);
            var points=(cluster??InBox(x,y,ActualWidth/(2*zoom),ActualHeight/(2*zoom))).Select(P).Where(p=>Inside(p)).ToList();
            foreach(var a in Local.Keys.Select(id=>map.Stars[id]).Concat(new[]{Home,Selected}).Where(OnMap)){
                var anchor=P(a);
                taken.Add(new Rect(anchor.X-30,anchor.Y-19,60,49));
            }
            if(Projecting){
                foreach(var star in (Rally==null?new Star[0]:new[]{Rally}).Concat(Risk.Select(id=>map.Stars[id])).Where(OnMap).Distinct()){
                    var a=P(star);taken.Add(new Rect(a.X-22,a.Y-12,44,38));
                }
            }
            foreach(var track in tracks)foreach(var step in track.Stops.Where(e=>OnMap(e.At))){
                var dot=P(step.At);taken.Add(new Rect(dot.X-16,dot.Y-14,32,35));
            }
            foreach(var item in shown){
                var notice=item as EventBubble;
                var bucket=item as BucketBubble;
                bool ess=item.EssTheft && essItems.Contains(item);
                var itemWatches=ess?new List<PilotWatch>():watches.Where(w=>w.Latest==item).OrderByDescending(w=>w.Rank).ToList();
                var watch=itemWatches.FirstOrDefault();
                bool focus=watch!=null,loss=item.Kind=="击毁",clear=item.Kind=="安全",missing=item.PendingClear;
                double age=Math.Max(0,(now-item.Time).TotalSeconds);
                double clearAge=clear?Math.Max(0,(now-(item.SafeAt>DateTime.MinValue?item.SafeAt:item.Time)).TotalSeconds):age;
                double left=ess?(item.EssDurationSeconds>0?(item.EssEndUtc-now).TotalSeconds:(Math.Max(duration,360)-age)):
                    focus?(watch.Until-now).TotalSeconds:missing?(item.SafeAt-now).TotalSeconds:
                    clear?(Math.Min(duration,12)-clearAge):(bucket!=null?BucketBubble.Seconds:loss?lossSeconds:duration)-age;
                if(notice!=null)left=(notice.Until-now).TotalSeconds;
                if(left<=0)continue;
                var p=P(item.At);
                var track=notice==null?tracks.FirstOrDefault(t=>t.Stops.Last().At==item.At && item.Targets.Contains(t.Target,StringComparer.OrdinalIgnoreCase)):null;
                bool crowd=!ess&&!loss&&!clear&&!missing&&item.Crowd,valuable=!ess&&!loss&&!clear&&!missing&&item.HighValue,special=!ess&&!loss&&!clear&&!missing&&item.SpecialWatch;
                bool lowPri=bucket==null&&!ess&&!loss&&!clear&&!missing&&!focus&&!crowd&&!valuable&&!special&&Intel.LowPriority.Contains(item.At.Id);
                bool soloFocus=focus && item.Targets.Length<2;
                string accent=ess?"#FCD34D":special?"#F5D0FE":crowd?"#FFE2E7":valuable?"#FFDE62":soloFocus?"#FFB4EC":loss?"#FFB8A0":clear?"#6AE6C5":missing?"#EAB308":lowPri?"#A1A1AA":track!=null?"#FFD16F":"#FF9486";
                string border=ess?"#F59E0B":special?"#C026D3":crowd?"#E33652":valuable?"#E9B532":soloFocus?"#E475CA":loss?"#C06651":clear?"#3CA58F":missing?"#854D0E":lowPri?"#52525B":track!=null?"#CD9341":"#CF6859";
                string jumpTag=item.JumpBadge==""?"":" "+item.JumpBadge;
                string statusTitle=ess?item.EssTitle:special?(String.IsNullOrEmpty(item.SpecialTag)?"霍尔吉森活动报告":item.SpecialTag):crowd?"大量敌对 "+item.Quantity:focus?watch.Level:valuable?"高价值舰型":loss?"zKB 损失":clear?"星系安全":missing?item.Kind:
                    lowPri?(item.IsShuttle?"穿梭机 低优":"无威胁 低优"):track!=null?"连续报点":"危险报告";
                if(bucket!=null)statusTitle=bucket.Kind;
                if(notice!=null){statusTitle=notice.Heading;accent=notice==replay?"#9FDCFF":"#F5D0FE";border=notice==replay?"#53B6E5":"#C026D3";lowPri=false;}
                string title=item.Place+jumpTag+"  "+(Intel.SquadRows.Contains(item.BubbleKey)?"小队 · ":"")+statusTitle;
                string hull=item.Hull;
                if(focus && hull=="")hull=watch.Evidence.Hull;
                string[] pilots=loss||clear||missing?new string[0]:item.Targets;
                if(bucket!=null && bucket.PreviousPilot!=null)pilots=new[]{bucket.PreviousPilot};
                string essCountdown=ess?(item.EssDurationSeconds>0?"倒计时 "+ChannelIntel.FormatCountdown((int)Math.Ceiling(left)):"等待倒计时确认")+(item.EssBank!=""?" "+item.EssBank:""):"";
                string row=bucket!=null?(pilots.Length==0?bucket.Summary:"此前预警的踢桶人 · 非击毁归因"):ess?essCountdown:missing?"四跳及同星座 · 还需 "+(int)Math.Ceiling(left)+"s":loss?item.Brief:soloFocus?(hull==""?watch.Label:hull):
                    pilots.Length==0?item.Brief:ChannelIntel.PilotRow(item);

                string detail=ess?(hull!=""?hull:(item.Quantity!=""?item.Quantity+"人":"")):focus?(watch.Interdictor!=null?watch.Label+" · 轻拦 "+watch.Interdictor.Place:watch.Name==""?"星系线索":"预警剩余")+"  "+(int)Math.Ceiling(left)+"s":
                    track!=null?String.Join(" → ",track.Stops.Select(s=>s.At.Name)):"";
                bool scan=item.Scan!=null && !clear && !missing && !loss;
                if(focus && !soloFocus){
                    var pair=Intel.Watches.FirstOrDefault(w=>w.Latest==item && w.Interdictor!=null);
                    detail=(pair!=null?"轻拦联判 · "+String.Join("、",pair.Partners):
                        pilots.Any(name=>RowHistory(item,name)!=null)?"紫色：历史身份":"投子现场预警")+"  "+(int)Math.Ceiling(left)+"s";
                }
                if(scan && !ess && !focus)row=item.Summary;
                if(focus && item.SpecialTag.StartsWith("前往 ",StringComparison.Ordinal))row+=" · "+item.SpecialTag;
                var bridge=item.BridgeHint(BridgeEndpoints);
                if(bridge!="")row=bridge+" · "+row;
                if(notice!=null)row=notice.Line;
                var pilotRows=pilots.Select(name=>MeasurePilot(item,name)).ToArray();
                bool explain=soloFocus && watch.Confirmed && statusTitle==watch.Level;
                double headerReserve=explain?98:77;
                // Distances are part of the heading, not extra columns on every pilot row.
                double preferred=notice!=null?344:scan?360:clear?224:pilotRows.Length>0?Math.Max(252,20+pilotRows.Max(r=>r.PreferredWidth)):
                    ess?268:missing?248:crowd?272:focus||track!=null?264:lowPri?242:loss?250:254;
                if(jumpTag!="" || pilotRows.Length>0)preferred=Math.Max(preferred,headerReserve+Note(title,accent,13,344).Width);
                double width=Math.Min(ActualWidth-15,Math.Min(scan?360:344,Math.Ceiling(preferred)));
                double pilotHeight=pilotRows.Sum(r=>r.Height);
                double height=clear?32:33+pilotHeight+20*((row!=""?1:0)+(detail!=""?1:0)+(scan?1:0));
                // Keep the full verification roster in the ledger even on small maps.
                if(height>ActualHeight-12 && pilotRows.Length>0){
                    if(row=="")height+=20;
                    int count=pilotRows.Length;
                    while(count>0 && height>ActualHeight-12)height-=pilotRows[--count].Height;
                    row="另有 "+(pilotRows.Length-count)+" 位角色 · 在「角色标记」查看核验状态";
                    pilotRows=pilotRows.Take(count).ToArray();
                }
                Rect box=ChooseBox(p,width,height,taken,points);
                // Prioritize a requested event over labels, but never over the distance HUD.
                if(box.IsEmpty && notice!=null){
                    double bottom=hud.IsEmpty?ActualHeight:hud.Top;
                    int count=pilotRows.Length;
                    while(count>0 && height>bottom-15)height-=pilotRows[--count].Height;
                    if(count<pilotRows.Length){
                        pilotRows=pilotRows.Take(count).ToArray();
                        row="其余角色请在「角色标记」查看核验状态";
                    }
                    box=new Rect(Math.Max(6,Math.Min(ActualWidth-width-6,p.X-width/2)),p.Y<bottom/2?Math.Max(6,bottom-height-9):6,width,height);
                    if(box.IntersectsWith(hud) || (notice!=replay && replay!=null && taken.Any(b=>b.IntersectsWith(box))))continue;
                }
                if(box.IsEmpty)continue;
                taken.Add(box);
                var edge=new Point(Math.Min(box.Right-12,Math.Max(box.Left+12,p.X)),p.Y<box.Top?box.Top:box.Bottom);
                if(p.Y>=box.Top && p.Y<=box.Bottom)edge=new Point(p.X<box.Left?box.Left:box.Right,Math.Min(box.Bottom-8,Math.Max(box.Top+8,p.Y)));
                var line=PenOf(border,lowPri?1.0:1.4);
                Vector dir=edge-p;dir.Normalize();
                double maxOpacity=lowPri?0.78:missing?0.88:1.0;
                d.PushOpacity(Math.Min(maxOpacity,left/4));
                d.DrawLine(line,p+dir*12,edge);
                d.DrawRoundedRectangle(Ink("#96030810"),null,new Rect(box.X+2,box.Y+3,width,height),8,8);
                d.DrawRoundedRectangle(Ink(ess?"#FC2A1E08":crowd?"#FC6E0D22":valuable?"#FC2E2410":soloFocus?"#FC2C1734":loss?"#FA1E1520":clear?"#F80B2B2D":missing?"#F51B1810":lowPri?"#EB141418":track!=null?"#FB241E1D":"#FB271B24"),line,box,7,7);
                var heading=Note(title,accent,13,width-headerReserve);
                d.DrawText(heading,new Point(box.X+10,box.Y+6));
                if(explain){
                    var center=new Point(box.X+10+Math.Min(heading.Width,width-headerReserve)+12,box.Y+14);
                    DrawHistoryMark(d,center,accent,watch.Help);
                }
                d.DrawText(Note(item.ShortTime,"#C1C6CD",11,40),new Point(box.Right-63,box.Y+8));
                var close=new Rect(box.Right-25,box.Top+1,24,24);
                CloseButtons.Add(Tuple.Create(close,item.BubbleKey));
                var cross=PenOf(accent,1.6);
                d.DrawLine(cross,new Point(close.X+8,close.Y+9),new Point(close.X+16,close.Y+17));
                d.DrawLine(cross,new Point(close.X+16,close.Y+9),new Point(close.X+8,close.Y+17));
                if(!clear){
                    double top=box.Y+27;
                    foreach(var pilot in pilotRows)top+=DrawPilot(d,item,pilot,new Point(box.X+10,top),width-20);
                    if(scan){d.DrawText(Note("DScan  "+item.Scan.Summary,"#67E8F9",12,width-20),new Point(box.X+10,top));top+=20;}
                    if(row!=""){d.DrawText(Note(row,ess?"#FDE68A":valuable?"#FFDF6A":lowPri?"#A1A1AA":missing?"#FDE68A":"#F6F2E9",13,width-20),new Point(box.X+10,top));top+=20;}
                    if(detail!="")d.DrawText(Note(detail,accent,11.5,width-20),new Point(box.X+10,top));
                }
                d.Pop();
            }
        }
    }
}
