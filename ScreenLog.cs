using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Controls;
using Windows.Media.Ocr;

namespace LocalWatch
{
    // A color is evidence of a link boundary, not of the entity type.
    enum LinkInk { Unknown, Plain, Entity, Channel }
    sealed class ScreenWord
    {
        internal readonly string Text;
        internal readonly LinkInk Ink;
        internal readonly bool Gap;
        internal ScreenWord(string text,LinkInk ink,bool gap=false){Text=text;Ink=ink;Gap=gap;}
    }
    sealed class ScreenFrame
    {
        static readonly Regex linkBreak=new Regex(@"\*|\s{2,}|[,，;；/|:：()（）]",RegexOptions.Compiled);
        static readonly Regex pilotShape=new Regex(@"^[A-Za-z0-9_][A-Za-z0-9'._ -]*$",RegexOptions.Compiled);
        static readonly Regex latinLetter=new Regex("[A-Za-z]",RegexOptions.Compiled);
        static long nextSample;
        internal long SampleId=System.Threading.Interlocked.Increment(ref nextSample);
        internal volatile bool NeedsReview;
        internal readonly DateTime At=DateTime.UtcNow;
        internal readonly List<ScreenWord[]> Rows=new List<ScreenWord[]>();
        static readonly Regex words=new Regex(@"[a-zA-Z0-9'._-]+|[\u4e00-\u9fff]+",RegexOptions.Compiled);
        readonly HashSet<int> engineStarts=new HashSet<int>();
        internal void BeginEngine(){engineStarts.Add(Rows.Count);}
        static readonly Regex chatHeader=new Regex(@"^\s*\[?\s*\d{1,2}:\d\d(?::\d\d)?\s*\]?\s+",RegexOptions.Compiled);
        static readonly Regex shortTail=new Regex(@"(?<![a-z0-9_-])[a-z0-9]{1,3}-\s*$",RegexOptions.IgnoreCase|RegexOptions.Compiled);
        static string Key(string s){return new string(s.Where(Char.IsLetterOrDigit).Select(Char.ToUpperInvariant).ToArray());}
        static string FuzzyKey(string key)
        {
            if(String.IsNullOrEmpty(key))return "";
            var chars=key.ToCharArray();
            for(int i=0;i<chars.Length;i++){
                if(chars[i]=='O')chars[i]='0';
                else if(chars[i]=='I' || chars[i]=='L')chars[i]='1';
                else if(chars[i]=='S')chars[i]='5';
                else if(chars[i]=='Z')chars[i]='2';
            }
            return new string(chars);
        }

        IEnumerable<ScreenWord[]> CandidateRows(int maxBody)
        {
            for(int i=0;i<Rows.Count;i++){
                var row=Rows[i];yield return row;
                // Wrapping can split any part of a report, including a surname.
                // Never join OCR engines. Stop before another chat header or when
                // the continuation alone is too long to fit any log message.
                int tail=0;
                for(int j=i+1;j<Rows.Count && !engineStarts.Contains(j);j++){
                    var next=Rows[j];
                    if(next.Length==0 || chatHeader.IsMatch(String.Join(" ",next.Select(w=>w.Text))))break;
                    int length=next.Sum(w=>Key(w.Text).Length);
                    if(length==0)break;
                    tail+=length;
                    if(tail>=maxBody)break;
                    row=row.Concat(next).ToArray();
                    yield return row;
                }
            }
        }
        sealed class Evidence
        {
            internal int Rank;
            internal ScreenWord[] Colors;
            internal bool Conflict;
        }
        static void Record(Dictionary<Signal,Evidence> samples,Signal source,ScreenWord[] colors,int rank,int visible)
        {
            // Key strips punctuation, so compare at each original letter/digit,
            // not by spelling. A color break inside an ASCII token is unreliable.
            int n=0;
            for(int i=0;i<source.Text.Length && n<visible;i++){
                char c=source.Text[i];if(!Char.IsLetterOrDigit(c))continue;
                var word=colors[n];if(word.Ink==LinkInk.Unknown)return;
                if(n>0 && c<128 && source.Text[i-1]<128 && Char.IsLetterOrDigit(source.Text[i-1]) &&
                    (word.Ink!=colors[n-1].Ink || (word.Gap && word!=colors[n-1])))return;
                n++;
            }
            Evidence prior;
            if(!samples.TryGetValue(source,out prior) || rank>prior.Rank){
                samples[source]=new Evidence{Rank=rank,Colors=colors};return;
            }
            if(rank<prior.Rank)return;
            // Engines share the same pixels. Equal-quality disagreement is not
            // a vote for either reading, regardless of which one yields names.
            for(int i=0;i<colors.Length;i++){
                var a=prior.Colors[i];var b=colors[i];
                if(a.Ink!=b.Ink || (i>0 && a.Ink==LinkInk.Entity && colors[i-1].Ink==LinkInk.Entity &&
                    (a.Gap && a!=prior.Colors[i-1])!=(b.Gap && b!=colors[i-1]))){prior.Conflict=true;break;}
            }
        }
        internal Dictionary<Signal,Signal> Match(Universe map,Signal[] recent,string[] keywords,string[] marked=null)
        {
            var result=new Dictionary<Signal,Signal>();
            var samples=new Dictionary<Signal,Evidence>();
            var known=new HashSet<string>(recent.Select(e=>e.Pilot).Concat(recent.SelectMany(e=>e.Targets)).Concat(marked??new string[0]).Where(s=>!String.IsNullOrEmpty(s)),StringComparer.OrdinalIgnoreCase);
            var bodies=recent.Select(e=>{var body=Key(e.Text);return new{Entry=e,Body=body,Fuzzy=FuzzyKey(body)};}).Where(x=>x.Body.Length>=3).ToArray();
            if(bodies.Length==0)return result;
            foreach(var row in CandidateRows(bodies.Max(x=>x.Body.Length))){
                var glyphs=new List<ScreenWord>();
                foreach(var w in row)glyphs.AddRange(Enumerable.Repeat(w,Key(w.Text).Length));
                string text=Key(String.Concat(row.Select(w=>w.Text)));
                string fuzzyText=FuzzyKey(text);
                // WinRT can omit a two-letter continuation and misread the clock.
                // Match the sender AND entire visible body, then use only the log for the tail.
                if(row.Any(w=>w.Ink==LinkInk.Entity) && !bodies.Any(x=>fuzzyText.EndsWith(x.Fuzzy,StringComparison.Ordinal))){
                    var candidates=bodies.Where(x=>!String.IsNullOrWhiteSpace(x.Entry.Pilot) && shortTail.IsMatch(x.Entry.Text) &&
                        fuzzyText.EndsWith(FuzzyKey(Key(x.Entry.Pilot)+Key(shortTail.Replace(x.Entry.Text,""))),StringComparison.Ordinal))
                        .GroupBy(x=>new{x.Entry.Pilot,x.Entry.Channel,x.Entry.Time,x.Entry.Text}).Take(2).ToArray();
                    if(candidates.Length==1){
                        foreach(var candidate in candidates[0]){
                            int visible=Key(shortTail.Replace(candidate.Entry.Text,"")).Length;
                            int offset=text.Length-visible;
                            if(visible<3 || offset<=0 || glyphs[offset-1]==glyphs[offset])continue;
                            var colors=glyphs.Skip(offset).Concat(Enumerable.Repeat(new ScreenWord("",LinkInk.Unknown),candidate.Body.Length-visible)).ToArray();
                            Record(samples,candidate.Entry,colors,1,visible);
                        }
                    }
                }
                // Never match a substring in the sender/timestamp. Require a unique full-body suffix (with OCR confusable fallback).
                // A short exact suffix (e.g. a separate "Sabre" log) must not
                // hide a longer full report with one confusable OCR character.
                var options=bodies.Where(x=>x.Fuzzy.Length<=fuzzyText.Length && fuzzyText.EndsWith(x.Fuzzy,StringComparison.Ordinal))
                    .OrderByDescending(x=>x.Body.Length).ThenByDescending(x=>text.EndsWith(x.Body,StringComparison.Ordinal)).ToList();
                if(options.Count==0)continue;
                var best=options[0];var e=best.Entry;
                bool usedFuzzy=!text.EndsWith(best.Body,StringComparison.Ordinal);
                int start=text.Length-best.Body.Length;
                if(start>0){
                    if(glyphs[start-1]==glyphs[start] || String.IsNullOrEmpty(e.Pilot))continue;
                    string prefix=fuzzyText.Substring(0,start);
                    string sender=FuzzyKey(Key(e.Pilot));
                    if(sender.Length==0 || !prefix.EndsWith(sender,StringComparison.Ordinal) ||
                        !prefix.Take(prefix.Length-sender.Length).All(Char.IsDigit))continue;
                }
                var ties=options.Where(x=>usedFuzzy?x.Fuzzy==best.Fuzzy:x.Body==best.Body).ToArray();
                if(ties.Any(x=>x.Entry.Time!=e.Time || x.Entry.Pilot!=e.Pilot || x.Entry.Channel!=e.Channel || x.Entry.Text!=e.Text))continue;
                var color=glyphs.Skip(start).ToArray();
                if(color.Length==0)continue;
                foreach(var x in ties)Record(samples,x.Entry,color,usedFuzzy?2:3,color.Length);
            }
            foreach(var pair in samples){
                if(pair.Value.Conflict)continue;
                var enhanced=Analyze(map,pair.Key,keywords,pair.Value.Colors,known);
                if(enhanced!=null && (pair.Value.Rank!=1 || enhanced.Targets.Length>0))result[pair.Key]=enhanced;
            }
            return result;
        }
        static void CollectPlain(string body,int start,int end,HashSet<string> plain)
        {
            if(end<=start)return;
            string span=body.Substring(start,end-start).Trim();
            if(span.Length>=2)plain.Add(span);
            foreach(Match m in words.Matches(span))if(m.Value.Length>=2)plain.Add(m.Value);
        }
        static Signal Analyze(Universe map,Signal source,string[] keywords,ScreenWord[] color,HashSet<string> known)
        {
            string body=source.Text;
            var mask=body.ToCharArray();var white=body.ToCharArray();var amber=body.ToCharArray();var pilots=new List<string>();
            // A URL can span several OCR boxes and contain amber path fragments.
            var addresses=ChannelIntel.Address.Matches(body).Cast<Match>().ToArray();
            var plainWords=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int n=0,begin=-1,last=-1,plainBegin=-1,plainLast=-1;LinkInk ink=LinkInk.Plain;
            for(int i=0;i<=body.Length;i++){
                if(i<body.Length && !Char.IsLetterOrDigit(body[i]))continue;
                var w=i==body.Length?null:color[n];
                bool address=addresses.Any(m=>i>=m.Index && i<m.Index+m.Length);
                if(plainBegin>=0 && (w==null || w.Ink!=LinkInk.Plain || (w.Gap && color[n-1]!=w) ||
                    linkBreak.IsMatch(body.Substring(plainLast+1,i-plainLast-1)))){
                    CollectPlain(body,plainBegin,plainLast+1,plainWords);
                    plainBegin=-1;
                }
                if(begin>=0 && (w==null || address || w.Ink!=ink || (w.Gap && color[n-1]!=w) ||
                    linkBreak.IsMatch(body.Substring(last+1,i-last-1)))){
                    if(ink==LinkInk.Channel)Hide(mask,begin,last+1);
                    else Classify(map,body,begin,last+1,mask,pilots,known);
                    begin=-1;
                }
                if(w!=null){
                    ink=w.Ink;
                    if(ink!=LinkInk.Entity)amber[i]='|';
                    if(ink==LinkInk.Plain){if(plainBegin<0)plainBegin=i;plainLast=i;}
                    else{
                        white[i]='|';
                        if(ink!=LinkInk.Unknown && begin<0 && !address)begin=i;
                    }
                    last=i;n++;
                }
            }
            // Only Classify (amber spans) populated pilots. A white occurrence
            // of the same spelling is not evidence against the linked occurrence.
            var entry=new Signal{Pilot=source.Pilot,Text=body,Time=source.Time,Channel=source.Channel,Colored=true,
                PlainWords=plainWords.ToArray(),WhiteMask=new string(white),AmberMask=new string(amber)};
            // Apply the user's rule to the original text, never to invented OCR words.
            // In enhanced recognition mode, white words are explicitly excluded and only color-verified amber links may become pilot IDs.
            ChannelIntel.Analyze(map,entry,false,null,keywords,new string(mask),pilots.ToArray(),true,plainWords,known);
            // A verified white correction can revoke an earlier keyword exemption (e.g. DU).
            return ChannelIntel.Accepts(entry,keywords) || source.Kind=="安全" || source.DuPilot!=null || color.All(w=>w.Ink==LinkInk.Plain)?entry:null;
        }
        static void Hide(char[] mask,int start,int end){for(int i=start;i<end;i++)mask[i]='|';}
        static void Classify(Universe map,string body,int begin,int end,char[] mask,List<string> pilots,HashSet<string> known)
        {
            string fullSpan=body.Substring(begin,end-begin).Trim();
            if(fullSpan.Length>=3 && known!=null && known.Contains(fullSpan) && !ChannelIntel.IsReportCue(fullSpan) && !Ships.IsHull(fullSpan) && map.Find(fullSpan)==null){
                pilots.Add(fullSpan);Hide(mask,begin,end);return;
            }
            // Split only at vocabulary boundaries. A surname such as Vale and a hull such
            // as Vexor Navy Issue must survive spaces within the same amber run.
            var pieces=words.Matches(body.Substring(begin,end-begin)).Cast<Match>().ToArray();
            int pending=0;
            for(int i=0;i<=pieces.Length;){
                int length=0;
                for(int k=Math.Min(6,pieces.Length-i);k>0;k--){
                    string term=String.Join(" ",pieces.Skip(i).Take(k).Select(p=>p.Value));
                    if(k==1 && ChannelIntel.IsReportCue(term)){length=1;break;}
                    bool hull=Ships.IsHull(term);
                    if(!hull && map.Find(term)==null)continue;
                    if(k==1 && i>pending && !term.Contains("-") && !hull && term[0]<128)continue;
                    length=k;break;
                }
                if(i<pieces.Length && length==0){i++;continue;}
                if(i>pending){
                    int a=begin+pieces[pending].Index,b=begin+pieces[i-1].Index+pieces[i-1].Length;
                    string name=body.Substring(a,b-a);
                    if(name.Length>=3 && pilotShape.IsMatch(name) && latinLetter.IsMatch(name)){
                        if(ChannelIntel.SplitKnown(name,known,pilots)==0 && i-pending<=3 && name.Length<=37)pilots.Add(name);
                        Hide(mask,a,b);
                    }else if(i-pending>3)Hide(mask,a,b); // unresolved, don't invent several identities
                }
                if(i==pieces.Length)break;
                i+=length;pending=i;
            }
        }
    }

    sealed class ScreenReader
    {
        readonly WindowGuard guard=new WindowGuard();
        readonly Stopwatch clock=Stopwatch.StartNew();
        long hash;ScreenFrame cached;Zone last;
        internal static LinkInk Ink(int rgb)
        {
            int r=(rgb>>16)&255,g=(rgb>>8)&255,b=rgb&255;
            int v=Math.Max(r,Math.Max(g,b)),d=v-Math.Min(r,Math.Min(g,b));
            if(v>=150 && d<=v*.15)return LinkInk.Plain;
            if(v<89 || d<v*.28)return LinkInk.Unknown;
            if(v==r && d>=v*.42 && g>=b && (g-b)*60>=24*d && (g-b)*60<=52*d)return LinkInk.Entity;
            if(v==b && (r-g)*60>=-25*d && (r-g)*60<=22*d)return LinkInk.Channel;
            return LinkInk.Unknown;
        }
        internal static LinkInk Vote(int[] pixels,int width,int x,int y,int right,int bottom)
        {
            int gold=0,blue=0,white=0,total=0;
            for(int j=Math.Max(0,y);j<Math.Min(bottom,pixels.Length/width);j++)
                for(int i=Math.Max(0,x);i<Math.Min(right,width);i++){
                    int p=pixels[j*width+i];if(((p>>16)&255)<89 && ((p>>8)&255)<89 && (p&255)<89)continue;
                    total++;var ink=Ink(p);if(ink==LinkInk.Entity)gold++;if(ink==LinkInk.Channel)blue++;if(ink==LinkInk.Plain)white++;
                }
            // A merged OCR box can span both an amber link and white prose.
            // Neither foreground is evidence for the other part of that box.
            if(gold>=3 && white>=3)return LinkInk.Unknown;
            if(gold>=3 && gold*2>total && white*5<total)return LinkInk.Entity;
            if(blue>=3 && blue*2>total)return LinkInk.Channel;
            return white>=3 && white*2>total && (gold+blue)*5<total?LinkInk.Plain:LinkInk.Unknown;
        }
        internal ScreenFrame Capture(Zone zone)
        {
            if(!zone.OnScreen())throw new InvalidOperationException("显示器已变，请重选");
            var root=guard.Visible(zone);
            if(root==IntPtr.Zero || guard.Switching(clock.ElapsedMilliseconds))throw new InvalidOperationException("请保持 EVE 频道可见");
            using(var image=Reader.Capture(zone)){
                if(guard.Visible(zone)!=root)throw new InvalidOperationException("窗口被遮挡");
                return ReadImage(image,zone,true);
            }
        }
        internal ScreenFrame ReadImage(Bitmap image,Zone zone,bool freshCapture=false)
        {
            int width=image.Width,height=image.Height;
            var data=image.LockBits(new Rectangle(0,0,width,height),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
            var pixels=new int[width*height];
            try{Marshal.Copy(data.Scan0,pixels,0,pixels.Length);}finally{image.UnlockBits(data);}
            long key=17;int links=0,lit=0;
            foreach(int p in pixels){
                var ink=Ink(p);
                int r=(p>>16)&255,g=(p>>8)&255,b=p&255;
                int v=Math.Max(r,Math.Max(g,b));
                if(ink==LinkInk.Entity || ink==LinkInk.Channel)links++;
                if(v>=120)lit++;
                key=unchecked(key*31+(int)ink+(v>145?4:v>=89?8:0));
            }
            // Only an independently captured image may supply a second vote.
            if(zone!=null && zone==last && cached!=null && hash==key && !(freshCapture && cached.NeedsReview) &&
                (DateTime.UtcNow-cached.At).TotalSeconds<15)return cached;
            var frame=new ScreenFrame();
            if(links>4 || lit>24){
                var english=NameOcr.Engine("en-US");
                var chinese=NameOcr.Engine("zh-Hans-CN");
                if(english==null && chinese==null)throw new InvalidOperationException("请安装 Windows OCR");
                int scale=Math.Min(3,(int)OcrEngine.MaxImageDimension/Math.Max(width,height));
                if(scale<1)throw new InvalidOperationException("选区过大，请缩小");
                // Preserve the original RGB pixels for voting. Max-channel contrast
                // keeps the low-luminance indigo links visible to Windows OCR.
                using(var bright=new Bitmap(width,height,PixelFormat.Format32bppRgb))
                using(var sheet=new Bitmap(width*scale,height*scale,PixelFormat.Format32bppArgb)){
                    var gray=new int[pixels.Length];
                    for(int i=0;i<gray.Length;i++){
                        int p=pixels[i],v=Math.Max((p>>16)&255,Math.Max((p>>8)&255,p&255));
                        gray[i]=Math.Min(255,Math.Max(0,(v-32)*3/2))*0x010101;
                    }
                    var bits=bright.LockBits(new Rectangle(0,0,width,height),ImageLockMode.WriteOnly,PixelFormat.Format32bppRgb);
                    try{Marshal.Copy(gray,0,bits.Scan0,gray.Length);}finally{bright.UnlockBits(bits);}
                    using(var g=Graphics.FromImage(sheet))g.DrawImage(bright,0,0,sheet.Width,sheet.Height);
                    foreach(var engine in new[]{english,chinese}.Where(t=>t!=null)){
                        frame.BeginEngine();
                        foreach(var line in NameOcr.RecognizeImage(sheet,engine).Lines){
                            var row=new List<ScreenWord>();double prev=0;
                            double lineH=line.Words.Count==0?12:line.Words.Max(w=>w.BoundingRect.Height);
                            foreach(var word in line.Words.OrderBy(w=>w.BoundingRect.X)){
                                var box=word.BoundingRect;
                                var ink=Vote(pixels,width,(int)(box.X/scale),(int)(box.Y/scale),(int)Math.Ceiling(box.Right/scale),(int)Math.Ceiling(box.Bottom/scale));
                                row.Add(new ScreenWord(word.Text,ink,row.Count>0 && box.X-prev>lineH*.68));prev=box.Right;
                            }
                            if(row.Count>0)frame.Rows.Add(row.ToArray());
                        }
                    }
                }
            }
            last=zone;hash=key;return cached=frame;
        }
    }

    partial class Tactical
    {
        readonly ScreenReader screenReader=new ScreenReader();
        ScreenFrame screenFrame;
        bool capturing,picking;
        string screenHint;
        const string ScreenBackgroundHint="使用时请禁用游戏频道的「浅色背景」。";
        void ScreenState(string text)
        {
            if(screenHint==text)return;
            screenHint=text;
            RefreshScreenFields(null);
            var button=Get<Button>("ScreenLogButton");
            button.SetResourceReference(Control.ForegroundProperty,config.LogZone!=null && config.LogZone.Enabled?"InkInfo":"Dim");
            button.ToolTip="彩色频道识别 "+text+"\n"+ScreenBackgroundHint+"\n点击框选、暂停或清除。仅增强已匹配的频道日志。";
            var label=Get<TextBlock>("ScreenStatus");label.Text=text;label.ToolTip=button.ToolTip;
            label.Visibility=config.LogZone==null?System.Windows.Visibility.Collapsed:System.Windows.Visibility.Visible;
        }
        void SetupScreenLog()
        {
            ScreenState(config.LogZone==null?"未框选":config.LogZone.Enabled?"等待画面":"已暂停");
            var button=Get<Button>("ScreenLogButton");
            button.Click+=delegate{
                var menu=new ContextMenu{PlacementTarget=button,Background=UI.Ink(Themes.Current.Raised),BorderBrush=UI.Ink(Themes.Current.Line),Foreground=UI.Ink(Themes.Current.Text)};
                menu.Items.Add(new MenuItem{Header="彩色频道  /  "+screenHint,IsEnabled=false});
                menu.Items.Add(new MenuItem{Header=ScreenBackgroundHint,IsEnabled=false});
                var pick=new MenuItem{Header="框选 EVE 频道正文…"};pick.Click+=delegate{PickLog();};menu.Items.Add(pick);
                var current=config.LogZone;
                if(current!=null){
                    var pause=new MenuItem{Header=current.Enabled?"暂停颜色增强":"恢复颜色增强"};
                    pause.Click+=delegate{var z=current.Copy();z.Enabled=!z.Enabled;SetLogZone(z);};menu.Items.Add(pause);
                    var clear=new MenuItem{Header="清除频道选区"};clear.Click+=delegate{SetLogZone(null);};menu.Items.Add(clear);
                }
                menu.IsOpen=true;
            };
        }
        void SetLogZone(Zone z)
        {
            config.LogZone=z;screenFrame=null;board.Save();
            ScreenState(z==null?"未框选":z.Enabled?"等待画面":"已暂停");ResetReports();
        }
        async void PickLog()
        {
            if(picking)return;
            picking=true;
            try{
                Window.Hide();await Task.Delay(180);if(closed)return;
                using(var picker=new Picker(false,new Zone[0]){ChatArea=true}){
                    picker.ShowDialog();if(picker.Result!=null && !closed)SetLogZone(picker.Result[0]);
                }
            }catch(Exception ex){ScreenState(ex.Message);}
            finally{picking=false;if(!closed){Window.Show();Window.Activate();}}
        }
        async void PollScreen()
        {
            var zone=config.LogZone;
            if(closed || capturing || picking || zone==null || !zone.Enabled)return;
            if(ChannelIntel.Terms(config.EffectiveChannels()).Length==0){
                screenFrame=null;ScreenState("请先配置情报频道");return;
            }
            capturing=true;
            try{
                var frame=await Task.Run(()=>screenReader.Capture(zone));
                if(closed || config.LogZone!=zone)return;
                if(frame!=screenFrame){screenFrame=frame;Reload();}
            }catch(Exception ex){
                if(!closed && config.LogZone==zone){screenFrame=null;ScreenState(ex.GetBaseException().Message);}
            }finally{capturing=false;}
        }
    }
}
