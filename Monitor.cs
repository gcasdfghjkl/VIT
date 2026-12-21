using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Media;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Forms;

namespace LocalWatch
{
    public class Zone
    {
        public int Id, X, Y, Width, Height;
        public Place Location;
        public PopulationBox Population;
        public bool NoPopulation,HasHeader;
        public string Device = "";
        public int NameStart = 18, Light = 133;
        public string SelfHash = "";
        public bool Enabled = true;
        public Rectangle Bounds() { return new Rectangle(X,Y,Width,Height); }
        public bool Configured() { return Width >= 42 && Width <= 1200 && Height >= 16 && Height <= 5000; }
        public bool OnScreen()
        {
            return Configured() && Screen.AllScreens.Any(s => s.DeviceName == Device && s.Bounds.Contains(Bounds()));
        }
        public Zone Copy()
        {
            var copy=(Zone)MemberwiseClone();
            if(Location!=null)copy.Location=Location.Copy();
            if(Population!=null)copy.Population=new PopulationBox{X=Population.X,Y=Population.Y,Width=Population.Width,Height=Population.Height};
            return copy;
        }
    }

    [Flags]
    public enum PilotTag { None = 0, Dropper = 1, Solo = 2, Gang = 4, Harmless = 8, Bucket = 16, Whaler = 32, GateCamper = 64 }

    internal static class PilotTagSet
    {
        internal static readonly PilotTag[] Items={PilotTag.Dropper,PilotTag.Solo,PilotTag.Gang,PilotTag.Harmless,PilotTag.Bucket,PilotTag.Whaler,PilotTag.GateCamper};
        internal static PilotTag Parse(string value)
        {
            // Numeric values are legacy single-choice ordinals, never a bit mask.
            int ordinal;
            if(Int32.TryParse(value,NumberStyles.Integer,CultureInfo.InvariantCulture,out ordinal))
                return ordinal>=1 && ordinal<=5?Items[ordinal-1]:PilotTag.None;
            PilotTag result;
            return Enum.TryParse(value,true,out result) && (result & ~(PilotTag.Dropper|PilotTag.Solo|PilotTag.Gang|PilotTag.Harmless|PilotTag.Bucket|PilotTag.Whaler|PilotTag.GateCamper))==0
                ?result:PilotTag.None;
        }
    }

    public sealed class HullReview
    {
        public long LastTicks;
        public int Ordinary;
    }
    public class Settings
    {
        public bool FirstRunSeen;
        public string LastSeenVersion="";
        public bool NeedsUpdateNotice(){return FirstRunSeen && Updater.CompareVersions(Updater.CurrentVersion,LastSeenVersion)>0;}
        public List<Zone> Zones = new List<Zone>();
        public Zone LogZone;
        public int Version = 4;
        public const int DefaultVolume = 30;
        public int NextId() { return Zones.Select(z=>z.Id).DefaultIfEmpty(0).Max()+1; }
        public string LogPath="",IntelChannel="",IntelWords="";
        public const int DefaultBubbleSeconds=90,DefaultRiskSeconds=180;
        public int BubbleSeconds=DefaultBubbleSeconds,RiskSeconds=DefaultRiskSeconds,WatchSeconds=600,PollMs=500;
        public bool TrackReports=true;
        public bool DScanEnabled;
        public bool AutoCovertReview;
        public bool ReviewHorkkisen=true,ReviewBare=true,ReviewKnownHull=true,ReviewUnknownHull;
        public int ReviewBareCount=3;
        public Dictionary<string,CovertRecord> Covert=new Dictionary<string,CovertRecord>(StringComparer.OrdinalIgnoreCase);
        public List<string> MarkedDroppers=new List<string>();
        public Dictionary<string,HullReview> HullReviews=new Dictionary<string,HullReview>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string,string> PilotTags=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        public VerifiedPilot[] VerifiedPilots=new VerifiedPilot[0];
        public long AutoMarksSince;
        public Dictionary<string,long> AutoBuckets=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
        public List<string> UnverifiedMarks=new List<string>();
        public Dictionary<string,string> Favorites=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
        public string Theme=Themes.DefaultId;
        public bool CuteFont;
        public string FontStyle="";
        public string EffectiveFontStyle(){return !String.IsNullOrEmpty(FontStyle)?Themes.FindFont(FontStyle).Id:(CuteFont?"cute":"default");}
        public bool SpikeAlert=true,ExcludedMuteAll;
        public int SpikeThreshold=10,ExcludedSpikeThreshold=20;
        public List<string> ExcludedSystems=new List<string>{"4-HWWF"};
        public string ChannelKeys=null;
        public string EffectiveChannels(){return ChannelKeys??(String.IsNullOrWhiteSpace(IntelChannel)?"wc.Vale\r\nwc.Dek":IntelChannel);}
        public bool RedOnly;
        public bool AutoMonitor=true,LocalTime=true;
        public bool UseBridges,Dotlan,RangeEnabled;
        public bool WestTopology=true,NorthTopology=true;
        public string MapPage="Projection";
        public int MapAnchor;
        public double WindowWidth,WindowHeight;
        public bool WindowMaximized;
        public int RangeLy=6;
        public string Bridges="",Rally="";
        public long FeedUpdated;
        public string BridgeUrl="",FeedBridges="";
        public bool AutoAuthorBridges=true;
        public string AuthorBridgeHash="";
        public long AuthorBridgeStamp;
        public const int DefaultSidebar=408;
        public int Sidebar=DefaultSidebar,RosterHeight=253,FeedShare=50,LookupWidth=400;
        public int Repeat = 15;
        public bool ChannelSound=true,ShowHistory,ShowOutbound;
        public bool EdgeAlerts=true,BigLossAlerts;
        public bool EdgeLeft,LocalRiskAccepted;
        public bool LocalPreview,PreviewAccepted;
        internal bool LocalAllowed(){return LocalPreview && PreviewAccepted && LocalRiskAccepted;}
        public string EdgeScreen="";
        public int EdgeSeconds=5,EntrySeconds=8,LossSeconds=12;
        public int EdgeScale=100;
        public int UrgentJumps=2,MediumJumps=4,SoundJumps=6;
        public void ResetBands(){UrgentJumps=2;MediumJumps=4;SoundJumps=6;}
        public int RangeTone(int jumps)
        {
            return jumps<0||jumps>SoundJumps?0:jumps<=UrgentJumps?3:jumps<=MediumJumps?2:1;
        }
        public void ClampRanges()
        {
            UrgentJumps=Math.Max(0,Math.Min(50,UrgentJumps));
            MediumJumps=Math.Max(UrgentJumps,Math.Min(50,MediumJumps));
            SoundJumps=Math.Max(MediumJumps,Math.Min(50,SoundJumps));
        }
        public int Volume = DefaultVolume;
        public static string FilePath()
        {
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LocalWatch","settings.json");
        }
        public static Settings Load()
        {
            if (!File.Exists(FilePath())) return new Settings();
            return Parse(File.ReadAllText(FilePath()));
        }
        internal static string FavoriteName(string raw)
        {
            string name=(raw??"").Trim().Trim('\uFEFF','\u200B').Trim();
            // Same character set as Lookup.Names, but only one complete name per entry.
            return name.Length<=37 && name.Any(Char.IsLetterOrDigit) &&
                System.Text.RegularExpressions.Regex.IsMatch(name,@"^[\p{L}\p{M}\p{Nd} .'\-]+\z")?name:"";
        }
        internal static string FavoriteId(string raw)
        {
            long id;
            string text=(raw??"").Trim();
            return text.All(c=>c>='0' && c<='9') && Int64.TryParse(text,NumberStyles.None,CultureInfo.InvariantCulture,out id) && id>0
                ?id.ToString(CultureInfo.InvariantCulture):"";
        }
        public static Settings Parse(string json)
        {
            var codec = new System.Web.Script.Serialization.JavaScriptSerializer();
            var fields=codec.Deserialize<Dictionary<string,object>>(json);
            // A damaged optional cache must not prevent loading the user's settings.
            object verified;
            fields.TryGetValue("VerifiedPilots",out verified);
            fields.Remove("VerifiedPilots");
            // Ignore malformed optional view state without discarding unrelated preferences.
            object value;int anchor;
            if(fields.TryGetValue("MapAnchor",out value) && !Int32.TryParse(Convert.ToString(value,CultureInfo.InvariantCulture),out anchor))fields.Remove("MapAnchor");
            if(fields.TryGetValue("MapPage",out value) && !(value is string))fields.Remove("MapPage");
            if(fields.TryGetValue("WindowMaximized",out value) && !(value is bool))fields.Remove("WindowMaximized");
            foreach(string key in new[]{"AutoCovertReview","ReviewHorkkisen","ReviewBare","ReviewKnownHull","ReviewUnknownHull"})
                if(fields.TryGetValue(key,out value) && !(value is bool))fields.Remove(key);
            if(fields.TryGetValue("ReviewBareCount",out value)){
                int count;
                fields["ReviewBareCount"]=Int32.TryParse(Convert.ToString(value,CultureInfo.InvariantCulture),out count)?Math.Max(2,Math.Min(5,count)):3;
            }
            foreach(string key in new[]{"WindowWidth","WindowHeight"}){
                double extent;
                if(fields.TryGetValue(key,out value) && (!Double.TryParse(Convert.ToString(value,CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out extent) ||
                    !(extent>0) || Double.IsInfinity(extent)))fields.Remove(key);
            }
            var s=codec.ConvertToType<Settings>(fields);
            if(!fields.ContainsKey("LocalPreview") && s.LocalRiskAccepted && s.FirstRunSeen)
                s.LocalPreview=s.PreviewAccepted=true;
            // Migrate only the previous default, not a manually resized sidebar.
            if(!fields.ContainsKey("LastSeenVersion") && s.Sidebar==372)s.Sidebar=DefaultSidebar;
            s.MarkedDroppers=(s.MarkedDroppers??new List<string>()).Where(n=>!String.IsNullOrWhiteSpace(n)&&n.Length<=37)
                .Select(n=>n.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var normalizedTags=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            var reviews=new Dictionary<string,HullReview>(StringComparer.OrdinalIgnoreCase);
            if(s.HullReviews!=null)foreach(var kv in s.HullReviews)
                if(!String.IsNullOrWhiteSpace(kv.Key) && kv.Key.Length<=37 && kv.Value!=null && kv.Value.Ordinary>=0 && kv.Value.Ordinary<=2)
                    reviews[kv.Key]=kv.Value;
            s.HullReviews=reviews;
            if(s.PilotTags!=null){
                foreach(var kv in s.PilotTags){
                    var parsed=PilotTagSet.Parse(kv.Value);
                    if(String.IsNullOrWhiteSpace(kv.Key) || kv.Key.Trim().Length>37 || parsed==PilotTag.None)continue;
                    string name=kv.Key.Trim(),prior;
                    if(normalizedTags.TryGetValue(name,out prior))parsed|=PilotTagSet.Parse(prior);
                    normalizedTags[name]=parsed.ToString();
                }
            }
            foreach(var d in s.MarkedDroppers){
                string prior;normalizedTags.TryGetValue(d,out prior);
                normalizedTags[d]=(PilotTagSet.Parse(prior)|PilotTag.Dropper).ToString();
            }
            s.PilotTags=normalizedTags;
            var utc=DateTime.UtcNow;
            var rows=verified as System.Collections.IList;
            if(rows!=null){
                var accepted=new List<VerifiedPilot>();
                foreach(var row in rows){
                    var data=row as Dictionary<string,object>;
                    object name,id,time;long number,ticks;
                    if(data!=null && data.TryGetValue("Name",out name) && data.TryGetValue("Id",out id) && data.TryGetValue("VerifiedTicks",out time) &&
                        Int64.TryParse(Convert.ToString(id,CultureInfo.InvariantCulture),NumberStyles.None,CultureInfo.InvariantCulture,out number) &&
                        Int64.TryParse(Convert.ToString(time,CultureInfo.InvariantCulture),NumberStyles.None,CultureInfo.InvariantCulture,out ticks))
                        accepted.Add(new VerifiedPilot{Name=name as string,Id=number,VerifiedTicks=ticks});
                }
                s.VerifiedPilots=Lookup.Normalize(accepted.ToArray(),utc);
            }
            CovertRecord.Normalize(s,utc);
            s.UnverifiedMarks=(s.UnverifiedMarks??new List<string>()).Where(n=>!String.IsNullOrWhiteSpace(n)&&n.Length<=37).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if(!fields.ContainsKey("AutoMarksSince")){
                // Pre-ledger automatic and manual Dropper entries were serialized identically.
                s.AutoMarksSince=utc.Ticks;
                foreach(var pair in s.Covert.ToArray()){
                    string tag;s.PilotTags.TryGetValue(pair.Key,out tag);
                    bool legacy=pair.Value.Source=="旧版标记";
                    if(pair.Value.Manual && !legacy)continue;
                    var tags=PilotTagSet.Parse(tag);
                    if((tags&PilotTag.Dropper)!=0){
                        if(legacy && !s.UnverifiedMarks.Contains(pair.Key,StringComparer.OrdinalIgnoreCase))s.UnverifiedMarks.Add(pair.Key);
                        tags&=~PilotTag.Dropper;
                        if(tags==PilotTag.None)s.PilotTags.Remove(pair.Key);else s.PilotTags[pair.Key]=tags.ToString();
                    }
                    if(pair.Value.Rank>0 || legacy)s.Covert.Remove(pair.Key);
                    else pair.Value.DismissedTicks=utc.Ticks;
                }
            }
            var buckets=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
            if(s.AutoBuckets!=null)foreach(var p in s.AutoBuckets){
                string tag;
                if(p.Value>s.AutoMarksSince && p.Value<=utc.Ticks && s.PilotTags.TryGetValue(p.Key,out tag) && (PilotTagSet.Parse(tag)&PilotTag.Bucket)!=0)buckets[p.Key]=p.Value;
            }
            s.AutoBuckets=buckets;
            var favorites=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            if(s.Favorites!=null)foreach(var kv in s.Favorites){
                string name=FavoriteName(kv.Key);
                if(name!="" && (!favorites.ContainsKey(name) || favorites[name]==""))favorites[name]=FavoriteId(kv.Value);
            }
            s.Favorites=favorites;
            s.MarkedDroppers=s.PilotTags.Where(kv=>(PilotTagSet.Parse(kv.Value)&PilotTag.Dropper)!=0).Select(kv=>kv.Key).OrderBy(n=>n,StringComparer.OrdinalIgnoreCase).ToList();
            s.Theme=Themes.Find(s.Theme).Id;
            s.SpikeThreshold=Math.Max(3,Math.Min(200,s.SpikeThreshold<=0?10:s.SpikeThreshold));
            s.ExcludedSpikeThreshold=Math.Max(5,Math.Min(500,s.ExcludedSpikeThreshold<=0?20:s.ExcludedSpikeThreshold));
            if(!fields.ContainsKey("ExcludedSystems"))s.ExcludedSystems=new List<string>{"4-HWWF"};
            else s.ExcludedSystems=(s.ExcludedSystems??new List<string>()).Where(n=>!String.IsNullOrWhiteSpace(n)&&n.Length<=40)
                .Select(n=>n.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if(s.Zones==null) throw new InvalidDataException();
            if(s.LogZone!=null && (!s.LogZone.Configured() || String.IsNullOrWhiteSpace(s.LogZone.Device)))s.LogZone=null;
            if(!fields.ContainsKey("Version") || s.Version<2)
            {
                // Apply the quieter default once, including existing custom volumes.
                if(fields.ContainsKey("Volume")) s.Volume=(int)Math.Round(s.Volume*DefaultVolume/65.0);
                s.Version=2;
            }
            if(s.Version<3){
                if(s.UrgentJumps==2&&s.MediumJumps==5&&s.SoundJumps==8)s.ResetBands();
                s.Version=3;
            }
            if(s.Version<4){
                if(s.BubbleSeconds==75)s.BubbleSeconds=DefaultBubbleSeconds;
                if(s.RiskSeconds==150)s.RiskSeconds=DefaultRiskSeconds;
                s.Version=4;
            }
            if(s.RangeLy!=8)s.RangeLy=6;
            s.Zones.RemoveAll(z=>z==null || !z.Configured() || String.IsNullOrWhiteSpace(z.Device));
            var ids=new HashSet<int>();
            int next=1;
            foreach (Zone z in s.Zones)
            {
                if(z.Id<1 || z.Id==int.MaxValue || !ids.Add(z.Id))
                {
                    while(!ids.Add(next)) next++;
                    z.Id=next++;
                }
                z.Light = Math.Max(65,Math.Min(235,z.Light));
                z.NameStart = Math.Max(4,Math.Min(z.Width-22,z.NameStart));
            }
            s.BubbleSeconds=Math.Max(10,Math.Min(s.BubbleSeconds,600));
            s.RiskSeconds=Math.Max(15,Math.Min(s.RiskSeconds,900));
            s.WatchSeconds=Math.Max(30,Math.Min(s.WatchSeconds,3600));
            s.PollMs=Math.Max(250,Math.Min(s.PollMs,3000));
            s.ClampRanges();
            s.Repeat = Math.Max(0, Math.Min(120,s.Repeat));
            s.EdgeSeconds=Math.Max(1,Math.Min(60,s.EdgeSeconds));
            s.EdgeScale=Math.Max(75,Math.Min(150,s.EdgeScale));
            s.EntrySeconds=Math.Max(1,Math.Min(60,s.EntrySeconds));
            s.LossSeconds=Math.Max(1,Math.Min(60,s.LossSeconds));
            s.Volume = Math.Max(1,Math.Min(100,s.Volume));
            return s;
        }
        public void Save()
        {
            string path = FilePath();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string tmp = path+"."+Guid.NewGuid().ToString("N")+".tmp";
            File.WriteAllText(tmp,new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(this));
            if (File.Exists(path)) File.Replace(tmp,path,null);
            else File.Move(tmp,path);
        }
    }

    enum Relation { Friendly, Self, Unknown, Yellow, Orange, Red }
    class PilotLine
    {
        public int Top, Bottom;
        public Relation Kind;
        public string Signature;
        public bool Threat(bool redOnly)
        {
            return Kind == Relation.Red || Kind == Relation.Orange || (!redOnly && (Kind == Relation.Unknown || Kind == Relation.Yellow));
        }
    }

    class Reading
    {
        public Rectangle CountBox;
        public bool HeaderInk;
        public int BackgroundLight;
        public bool BrightBackground;
        public string CountKey="";
        public int? Population;
        public List<PilotLine> Rows = new List<PilotLine>();
        public int Count(bool redOnly) { return Rows.Count(r=>r.Threat(redOnly)); }
        public int SelfCount {get{return Rows.Count(r=>r.Kind==Relation.Self);}}
        public int Reds { get { return Rows.Count(r=>r.Kind==Relation.Red); } }
        public int Yellows { get { return Rows.Count(r=>r.Kind==Relation.Yellow); } }
        public int Oranges { get { return Rows.Count(r=>r.Kind==Relation.Orange); } }
        public int Level(bool redOnly)
        {
            if(Reds>0)return 3;
            if(Oranges>0)return 2;
            return Count(redOnly)>0?1:0;
        }
        public string Description()
        {
            if (Rows.Count==0) return "未识别到名字行，请检查选区";
            return (Population.HasValue?"本地 "+Population+"  ":"")+String.Format("可见 {0}  本人 {1}  白 {2}  黄 {5}  橙 {3}  红 {4}",
                Rows.Count,SelfCount,Count(false)-Reds-Oranges-Yellows,Oranges,Reds,Yellows);
        }
    }

    static class Reader
    {
        public static Bitmap Capture(Zone z)
        {
            if (!z.OnScreen()) throw new InvalidOperationException("显示器或布局已变，请重新框选");
            var bmp = new Bitmap(z.Width,z.Height,PixelFormat.Format32bppRgb);
            try
            {
                using(var g=Graphics.FromImage(bmp))
                    g.CopyFromScreen(z.X,z.Y,0,0,bmp.Size,CopyPixelOperation.SourceCopy);
                return bmp;
            }
            catch { bmp.Dispose(); throw; }
        }

        static int Luma(int p){return (((p>>16)&255)+2*((p>>8)&255)+(p&255))/4;}

        // Retain a usable white range even on a nearly washed-out panel,
        // but never turn a uniform white surface into ink by clipping at 255.
        static int InkFloor(int background){return background+Math.Max(12,Math.Min(20,(255-background)/2));}

        // Sample the lower quartile of each short strip: white strokes usually
        // occupy less than half of it. Keep the RGB sample for tinted backdrops.
        static int Backdrop(int[] rgb,int from,int to,int[] samples)
        {
            int n=0;
            bool sorted=true;
            for(int i=from;i<to;i++){
                int p=rgb[i];
                samples[n++]=((Luma(p)-128)<<24)|(p&0xffffff);
                if(n>1 && samples[n-1]<samples[n-2])sorted=false;
            }
            if(!sorted)Array.Sort(samples,0,n);
            return samples[n/4]&0xffffff;
        }

        // Keep the raw capture for OCR and color checks. On a bright header,
        // remove only the local background from the silhouette/digit masks.
        static int[] HeaderPixels(int[] rgb,int w,int h,Zone z,int[] samples)
        {
            bool manual=z.Population!=null && z.Population.Fits(w,h);
            if(!manual && z.NoPopulation)return rgb;
            // Automatic location scans 94 rows plus two pixels of crop padding.
            int top=manual?z.Population.Y:0,bottom=manual?z.Population.Bounds().Bottom:Math.Min(h,96);
            int[] pixels=rgb;
            for(int y=top;y<bottom;y++){
                int offset=y*w;
                int level=Luma(Backdrop(rgb,offset,offset+Math.Min(48,w),samples));
                int floor=InkFloor(level);
                if(floor<=Math.Min(110,Math.Max(72,z.Light-16)))continue;
                if(pixels==rgb){
                    pixels=new int[w*bottom];
                    Array.Copy(rgb,pixels,pixels.Length);
                }
                for(int x=offset;x<offset+w;x++)if(Luma(rgb[x])<floor)pixels[x]=0;
            }
            return pixels;
        }

        // In compact mode the name and the standing tag occupy different columns.
        // Group horizontal strokes into text lines, then inspect only the tag beside each line.
        public static Reading Scan(Bitmap bmp,Zone z)
        {
            int w=bmp.Width,h=bmp.Height,start=Math.Max(4,Math.Min(w-22,z.NameStart));
            var data=bmp.LockBits(new Rectangle(0,0,w,h),ImageLockMode.ReadOnly,PixelFormat.Format32bppRgb);
            int[] rgb = new int[w*h];
            try { Marshal.Copy(data.Scan0,rgb,0,rgb.Length); }
            finally { bmp.UnlockBits(data); }
            bool[] ink=new bool[w*h];
            bool[] strokes=new bool[h];
            int end=Math.Min(w,start+310);
            var result = new Reading();
            var samples=new int[48];
            var backgrounds=new int[h];
            int backgroundSum=0,rows=0;
            var header=HeaderPixels(rgb,w,h,z,samples);
            result.CountBox=RosterCount.Locate(header,w,h,z);
            result.CountKey=RosterCount.Key(header,w,result.CountBox);
            if(z.Population!=null)result.HeaderInk=RosterCount.HasDigits(header,w,result.CountBox,z.Light);
            for(int y=result.CountBox.Bottom;y<h;y++)
            {
                int runs=0,n=0,first=end,threshold=z.Light;
                bool prev=false;
                for(int x=start;x<end;x++)
                {
                    if((x-start)%32==0 && (x==start || end-x>=16)){
                        int bg=Backdrop(rgb,y*w+x,y*w+Math.Min(end,x+32),samples);
                        int level=Luma(bg);
                        threshold=Math.Max(z.Light,InkFloor(level));
                        if(x==start){
                            backgrounds[y]=bg;
                            backgroundSum+=level;rows++;
                        }
                    }
                    int p=rgb[y*w+x],r=(p>>16)&255,g=(p>>8)&255,b=p&255;
                    bool bright=(r+g*2+b)/4>=threshold && Math.Max(r,Math.Max(g,b))-Math.Min(r,Math.Min(g,b))<=76;
                    ink[y*w+x]=bright;
                    if (bright) { if(!prev)runs++; n++; if(first==end)first=x; }
                    prev=bright;
                }
                strokes[y]=runs>=2 && n>=3 && first<=start+28 && n<(end-start)*0.88;
            }
            result.BackgroundLight=backgroundSum/Math.Max(1,rows);
            result.BrightBackground=result.BackgroundLight>=Math.Min(120,z.Light-20);
            using(var sha=SHA256.Create())
            for(int y=result.CountBox.Bottom;y<h;y++)
            {
                if(!strokes[y]) continue;
                int t=y,b=y;
                while(y+1<h && (strokes[y+1] || (y+2<h && strokes[y+2])))
                {
                    y++;
                    if(strokes[y]) b=y;
                }
                int size=b-t+1;
                if(size<4 || size>50) continue;
                int total=0,maxX=0;
                for(int j=t;j<=b;j++) for(int i=start;i<end;i++) if(ink[j*w+i]) { total++; maxX=Math.Max(i,maxX); }
                if(total<18 || maxX<start+7) continue;
                var line=new PilotLine{Top=t,Bottom=b};
                // An empty tag column identifies this client's own pilot. A gray or white
                // glyph still counts as neutral, even when it has no chromatic pixels.
                int contrastRows=0,brightRun=0;
                int good=0,bad=0, orange=0,yellow=0,yellowRows=0,goodRows=0,badRows=0;
                for(int j=t;j<=b;j++)
                {
                    int fg=0,fb=0,fy=0,run=0,light=0,min=255,max=0;
                    int bg=backgrounds[j],level=Luma(bg),contrast=InkFloor(level)-level;
                    for(int x=0;x<start;x++)
                    {
                        int p=rgb[j*w+x],r=(p>>16)&255,g=(p>>8)&255,blue=p&255;
                        int luma=(r+2*g+blue)/4;
                        min=Math.Min(min,luma);max=Math.Max(max,luma);
                        // A blank bright column is not a neutral glyph. Gray tags
                        // can be darker than the panel; colored tags can have the
                        // same luminance, so test their channel contrast separately.
                        if(luma>=82 && Math.Abs(luma-level)>=contrast){
                            light++;run++;
                            if(luma>=140)brightRun=Math.Max(brightRun,run);
                        }else run=0;
                        if(Math.Abs(r-(bg>>16))<20 && Math.Abs(g-((bg>>8)&255))<20 && Math.Abs(blue-(bg&255))<20)continue;
                        // Red/orange takes priority. Purple, blue, cyan and green are friendly.
                        if(r>=114 && r-g>=32 && r-blue>=52 && g<=r*0.81)
                        {
                            fb++;
                            if(g>=r*0.30 && g-blue>=34) orange++;
                        }
                        else if(r>=108 && g>=r*0.78 && g<=r*1.12 && Math.Min(r,g)-blue>=48)fy++;
                        else if((blue>=95 && blue-r>=27 && blue-g>=14) ||
                            (g>=86 && g-r>=28 && g>=blue-25) ||
                            (blue>=117 && blue-g>=54 && r-g>=36 && blue>=r-10)) fg++;
                    }
                    if(light>=2 && max-min>=30)contrastRows++;
                    if(fy>=2) { yellow+=fy;yellowRows++; }
                    if(fg>=2) { good+=fg;goodRows++; }
                    if(fb>=2) { bad+=fb;badRows++; }
                }
                int need=Math.Max(8,Math.Min(34,size*2));
                if (bad>=need && badRows>=3) line.Kind=orange*2>bad?Relation.Orange:Relation.Red;
                else if(yellow>=need && yellowRows>=3) line.Kind=Relation.Yellow;
                else if(good>=need && goodRows>=3) line.Kind=Relation.Friendly;
                else if(contrastRows>=2 || brightRun>=4)line.Kind=Relation.Unknown;
                else line.Kind=Relation.Self;
                if(line.Kind!=Relation.Friendly)
                {
                    // Only an exact match for the user-selected glyph mask may be ignored.
                    byte[] bits=new byte[(size*(end-start)+7)/8];
                    int k=0;
                    for(int j=t;j<=b;j++) for(int i=start;i<end;i++,k++)
                        if(ink[j*w+i]) bits[k/8]|=(byte)(1<<(k%8));
                    line.Signature=Convert.ToBase64String(sha.ComputeHash(bits));
                    if(line.Kind==Relation.Unknown && line.Signature==z.SelfHash) line.Kind=Relation.Self;
                }
                result.Rows.Add(line);
            }
            return result;
        }

        public static void Annotate(Bitmap bmp,Reading reading,Zone z,bool redOnly)
        {
            using(var g=Graphics.FromImage(bmp))
            {
                using(var divider=new Pen(Color.FromArgb(185,85,224,255)))
                    g.DrawLine(divider,z.NameStart-1,reading.CountBox.Bottom,z.NameStart-1,bmp.Height-1);
                if(!reading.CountBox.IsEmpty){
                    var box=reading.CountBox;
                    using(var outline=new Pen(Color.FromArgb(69,225,212))){
                        g.DrawRectangle(outline,Math.Max(0,box.Left-1),box.Top,box.Width,box.Height-1);
                        g.DrawLine(outline,0,box.Bottom,bmp.Width-1,box.Bottom);
                    }
                }
                foreach(var r in reading.Rows)
                {
                    Color c=r.Kind==Relation.Red?Color.FromArgb(255,87,107):
                        r.Kind==Relation.Orange?Color.FromArgb(255,155,53):
                        r.Kind==Relation.Yellow?Color.FromArgb(255,223,62):
                        r.Kind==Relation.Unknown?(redOnly?Color.SlateGray:Color.FromArgb(226,234,247)):
                        r.Kind==Relation.Self?Color.FromArgb(173,150,255):Color.FromArgb(63,223,184);
                    using(var pen=new Pen(c))
                    using(var brush=new SolidBrush(c))
                    {
                        g.DrawRectangle(pen,0,r.Top-1,bmp.Width-1,r.Bottom-r.Top+2);
                        g.FillRectangle(brush,bmp.Width-5,r.Top,5,r.Bottom-r.Top+1);
                    }
                }
            }
        }
    }

    class Alarm
    {
        int previous,previousLevel;
        long next;
        public int Confirmed { get; private set; }
        public int Level { get; private set; }
        // A new level or count must be visible in two samples. A single missed frame
        // cannot clear an active alert or re-arm its sound.
        public bool Tick(int n,int level,long now,int repeatSeconds)
        {
            int stable=Math.Max(Math.Min(previous,n),Math.Min(Confirmed,Math.Max(previous,n)));
            int severity=Math.Max(Math.Min(previousLevel,level),Math.Min(Level,Math.Max(previousLevel,level)));
            previous=n;previousLevel=level;
            bool fire=stable>0 && (stable>Confirmed || severity>Level ||
                (n>0 && repeatSeconds>0 && now>=next));
            Confirmed=stable;Level=severity;
            if(fire) next=now+repeatSeconds*1000L;
            return fire;
        }
    }

    class Chime : IDisposable
    {
        SoundPlayer player;
        const int rate=22050;
        enum Voice { Tone, Classic, Burst, Echo }
        struct Note
        {
            public readonly int Hz,Samples,Slide;
            public readonly Voice Sound;
            public Note(int hz,int ms,int slide=0) : this(Voice.Tone,hz,rate*ms/1000,slide) {}
            public Note(Voice sound,int hz,int samples,int slide=0)
            {
                Hz=hz;Samples=samples;Slide=slide;Sound=sound;
            }
        }
        // Keep beta.2's exact beat lengths (notably 3675 samples per clear note).
        static Note[] Classic(int beatsPerSecond,params int[] pitches)
        {
            return pitches.Select(hz=>new Note(Voice.Classic,hz,rate/beatsPerSecond)).ToArray();
        }
        static Note[] Pattern(int level,Cue cue)
        {
            if(cue==Cue.Suspected)return Classic(10,880,659,440,0,659);
            if(cue==Cue.Confirmed)return Classic(10,880,659,440,0,988,1319,988);
            if(cue==Cue.Horkkisen){
                var call=Classic(10,880,659,440,0,740,1175,1568,1760);
                return call.Concat(new[]{new Note(0,200)}).Concat(call).ToArray();
            }
            if(cue==Cue.Clear)return Classic(6,523,659,784);

            // Fast triplets. Reports answer the same call with a descending echo.
            if(cue==Cue.Local||cue==Cue.MassEntry||cue==Cue.KillBurst)
            {
                var call=new[]{new Note(988,80),new Note(1319,80),new Note(1568,80)};
                var group=call.Concat(new[]{new Note(0,80)});
                if(cue==Cue.KillBurst)return group.Concat(call.Reverse()).ToArray();
                if(cue==Cue.MassEntry)return group.Concat(group).Concat(call).ToArray();
                return group.Concat(call).ToArray();
            }
            if(cue==Cue.BigLoss)return new[]{new Note(520,300,1180),new Note(0,40),new Note(Voice.Burst,0,rate*3/5)};
            if(cue==Cue.Wormhole)return new[]{new Note(310,140,780),new Note(0,20),new Note(1470,60,-940),
                new Note(620,60,430),new Note(0,40),new Note(910,160,-720)};

            // The middle-distance opening note, with two quiet, short reflections.
            var single=new Note(Voice.Echo,784,rate*280/1000);
            if(cue==Cue.Details)return new[]{single,new Note(0,80),new Note(659,220)};
            if(cue!=Cue.Initial || level<=1)return new[]{single};
            if(level==2)return new[]{new Note(784,120),new Note(988,120)};
            var pair=new[]{new Note(1175,80),new Note(1568,80)};
            return pair.Concat(new[]{new Note(0,60)}).Concat(pair).ToArray();
        }
        static double ToneAt(int hz,int slide,int index,int samples)
        {
            if(index<0 || index>=samples)return 0;
            double progress=(double)index/samples;
            double envelope=Math.Min(1,index/132.0)*Math.Min(1,(samples-1-index)/882.0);
            double phase=2*Math.PI*index/rate*(hz+0.5*slide*progress);
            return envelope*(Math.Sin(phase)+(1-progress)*(0.20*Math.Sin(2*phase)+0.08*Math.Sin(3*phase)));
        }
        // Low-pass the seeded crackle, leaving the falling bass thump intact.
        static void Firework(BinaryWriter bw,int samples,double gain)
        {
            var noise=new Random(523);
            int next=rate/12;
            double spark=0,filtered=0;
            for(int i=0;i<samples;i++)
            {
                double t=(double)i/rate;
                if(i==next)
                {
                    spark=0.65*(1-(double)i/samples);
                    next+=noise.Next(180,850)+i/14;
                }
                double boom=Math.Sin(2*Math.PI*(85*t+4*(1-Math.Exp(-32*t))));
                filtered+=0.42*(2*noise.NextDouble()-1-filtered);
                double tone=0.48*boom*Math.Exp(-13*t)+filtered*(0.44*Math.Exp(-32*t)+spark);
                double fade=Math.Min(1,i/22.0)*Math.Min(1,(samples-1-i)/220.0);
                bw.Write((short)(gain*fade*tone));
                spark*=0.994;
            }
        }
        public static int Duration(int level,Cue cue)
        {
            return Pattern(level,cue).Sum(n=>n.Samples)*1000/rate;
        }
        public static byte[] Wave(int level,int volume,Cue cue=Cue.Initial)
        {
            var notes=Pattern(level,cue);
            int bytes=notes.Sum(n=>n.Samples)*2;
            double gain=225*Math.Max(0,Math.Min(100,volume));
            if(cue==Cue.BigLoss)gain*=0.76;
            using(var stream=new MemoryStream())
            using(var bw=new BinaryWriter(stream))
            {
                bw.Write(Encoding.ASCII.GetBytes("RIFF"));bw.Write(36+bytes);bw.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                bw.Write(16);bw.Write((short)1);bw.Write((short)1);bw.Write(rate);bw.Write(rate*2);
                bw.Write((short)2);bw.Write((short)16);bw.Write(Encoding.ASCII.GetBytes("data"));bw.Write(bytes);
                foreach(Note note in notes)
                {
                    if(note.Sound==Voice.Burst)
                    {
                        Firework(bw,note.Samples,gain);
                        continue;
                    }
                    for(int i=0;i<note.Samples;i++)
                    {
                        if(note.Sound==Voice.Echo)
                        {
                            int dry=rate*120/1000,delay=rate*80/1000;
                            double echo=ToneAt(note.Hz,0,i,dry)+0.16*ToneAt(note.Hz,0,i-delay,dry)+0.06*ToneAt(note.Hz,0,i-2*delay,dry);
                            bw.Write((short)(gain*echo));
                            continue;
                        }
                        if(note.Sound==Voice.Classic)
                        {
                            double a=Math.Min(1,i/110.0)*Math.Min(1,(note.Samples-1-i)/740.0);
                            double t=2*Math.PI*i*note.Hz/rate;
                            bw.Write((short)(gain*a*(Math.Sin(t)+0.22*Math.Sin(t*2))));
                            continue;
                        }
                        bw.Write((short)(gain*ToneAt(note.Hz,note.Slide,i,note.Samples)));
                    }
                }
                return stream.ToArray();
            }
        }
        public void Play(int level,int volume,Cue cue=Cue.Initial)
        {
            Dispose();
            player=new SoundPlayer(new MemoryStream(Wave(level,volume,cue)));
            player.Load();
            player.Play();
        }
        public void Dispose()
        {
            if(player==null) return;
            player.Stop(); player.Stream.Dispose(); player.Dispose();player=null;
        }
    }

    class SelectionBatch
    {
        public readonly List<Zone> Items=new List<Zone>();
        readonly HashSet<Rectangle> existing;
        public SelectionBatch(IEnumerable<Zone> saved)
        {
            existing=new HashSet<Rectangle>(saved.Select(z=>z.Bounds()));
        }
        public string Add(Rectangle bounds,string device,Rectangle screen,double scale)
        {
            var z=new Zone{X=bounds.X,Y=bounds.Y,Width=bounds.Width,Height=bounds.Height,Device=device,
                NameStart=Math.Max(8,(int)Math.Round(17*scale))};
            if(!screen.Contains(bounds))return "每个框请画在同一块屏幕内";
            if(!z.Configured())return "宽度需为 42–1200 像素，高度需为 16–5000 像素";
            if(existing.Contains(bounds) || Items.Any(item=>item.Bounds()==bounds))return "这个区域已经选过了";
            Items.Add(z);
            return "";
        }
        public void Undo() {if(Items.Count>0)Items.RemoveAt(Items.Count-1);}
        public static Rectangle DeleteBox(Rectangle bounds)
        {
            int size=Math.Min(26,bounds.Height);
            return new Rectangle(bounds.Right-size,bounds.Top,size,size);
        }
        public bool DeleteAt(Point screenPoint)
        {
            int i=Items.FindLastIndex(z=>DeleteBox(z.Bounds()).Contains(screenPoint));
            if(i<0)return false;
            Items.RemoveAt(i);
            return true;
        }
    }

    class Picker : Form
    {
        Point? from;
        Rectangle selection;
        readonly bool multiple;
        internal bool ChatArea;
        readonly SelectionBatch batch;
        string error="";
        public List<Zone> Result {get;private set;}
        static Color ThemeColor(string hex)
        {
            return ColorTranslator.FromHtml(hex);
        }
        static string PickerFontName()
        {
            string source=Themes.ActiveUiFontFamily.Source??Themes.DefaultUiFont;
            int comma=source.IndexOf(',');
            return (comma<0?source:source.Substring(0,comma)).Trim();
        }
        // WM_SETCURSOR for the client area uses the actual Windows arrow, including
        // the user's pointer theme and accessibility settings. Never change ShowCursor's count.
        [DllImport("user32.dll")] static extern IntPtr SetCursor(IntPtr cursor);
        protected override void WndProc(ref Message m)
        {
            if(m.Msg==0x20 && (m.LParam.ToInt64()&0xffff)==1)
            {
                SetCursor(Cursors.Arrow.Handle);
                m.Result=new IntPtr(1);return;
            }
            base.WndProc(ref m);
        }
        public static Rectangle Normalize(Point a,Point b)
        {
            return Rectangle.FromLTRB(Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),Math.Max(a.X,b.X),Math.Max(a.Y,b.Y));
        }
        void Finish()
        {
            if(from.HasValue || batch.Items.Count==0)return;
            Result=batch.Items;Close();
        }
        void Undo()
        {
            if(from.HasValue) {from=null;Capture=false;selection=Rectangle.Empty;}
            else batch.Undo();
            error="";Invalidate();
        }
        Rectangle DoneBox(Rectangle screen)
        {
            var r=RectangleToClient(screen);
            return new Rectangle(r.Right-193,r.Top+24,165,50);
        }
        public Picker(bool multi,IEnumerable<Zone> saved)
        {
            multiple=multi;batch=new SelectionBatch(saved);
            FormBorderStyle=FormBorderStyle.None; StartPosition=FormStartPosition.Manual;
            AutoScaleMode=AutoScaleMode.None; ShowInTaskbar=false; TopMost=true;
            Bounds=SystemInformation.VirtualScreen;
            BackColor=ThemeColor(Themes.Current.Canvas); Opacity=0.52; Cursor=Cursors.Arrow;
            DoubleBuffered=true; KeyPreview=true;
            Shown+=delegate {
                var area=SystemInformation.VirtualScreen;
                SetWindowPos(Handle,new IntPtr(-1),area.X,area.Y,area.Width,area.Height,0x0040);
                Activate();Focus();SetCursor(Cursors.Arrow.Handle);
            };
            MouseEnter+=delegate{SetCursor(Cursors.Arrow.Handle);};
            MouseDown+=(s,e)=>{
                if(e.Button==MouseButtons.Right){if(multiple)Undo();else Close();return;}
                if(e.Button!=MouseButtons.Left)return;
                error="";from=Control.MousePosition;Capture=true;
            };
            MouseMove+=(s,e)=>{
                if(from.HasValue)
                {
                    var dirty=selection;
                    selection=Normalize(from.Value,Control.MousePosition);
                    dirty=dirty.IsEmpty?selection:Rectangle.Union(dirty,selection);
                    dirty.Inflate(96,38);Invalidate(RectangleToClient(dirty));
                }
            };
            MouseUp+=(s,e)=>{
                if(!from.HasValue || e.Button!=MouseButtons.Left)return;
                var start=from.Value;
                var bounds=Normalize(start,Control.MousePosition);
                Capture=false;from=null;selection=Rectangle.Empty;
                var screen=Screen.FromPoint(start);
                if(multiple && batch.Items.Count>0 && bounds.Width<5 && bounds.Height<5 &&
                    DoneBox(screen.Bounds).Contains(e.Location)) {Finish();return;}
                if(multiple && bounds.Width<5 && bounds.Height<5 && batch.DeleteAt(start)){
                    error="";Invalidate();return;
                }
                error=batch.Add(bounds,screen.DeviceName,screen.Bounds,ScaleAt(start));
                if(!multiple && error=="") Finish();
                else Invalidate();
            };
        }
        [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hwnd,IntPtr after,int x,int y,int w,int h,uint flags);
        protected override bool ProcessCmdKey(ref Message msg,Keys key)
        {
            if(key==Keys.Escape){Close();return true;}
            if(key==Keys.Back || key==Keys.Delete){Undo();return true;}
            if(key==Keys.Enter){Finish();return true;}
            return base.ProcessCmdKey(ref msg,key);
        }
        [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(Point point,uint flags);
        [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr monitor,int kind,out uint x,out uint y);
        static double ScaleAt(Point start)
        {
            // A virtual-desktop overlay has only one window DPI. Use the drag's monitor instead.
            uint x,y;
            IntPtr h=MonitorFromPoint(start,2);
            return h!=IntPtr.Zero && GetDpiForMonitor(h,0,out x,out y)==0 ? x/96.0 : 1;
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g=e.Graphics;
            var palette=Themes.Current;
            BackColor=ThemeColor(palette.Canvas);
            using(var font=new Font(PickerFontName(),18,FontStyle.Bold,GraphicsUnit.Pixel))
            using(var pen=new Pen(ThemeColor(palette.Accent),3))
            {
                foreach(var s in Screen.AllScreens)
                {
                    Point p=PointToClient(s.Bounds.Location);
                    string guide=ChatArea?"框选 EVE 情报频道的聊天记录，松开即保存  Esc 取消":multiple?"连续拖框选择名单  点 × 删除选框  回车完成  右键撤销  Esc 取消":
                        "拖动重新框选一个区域，松开后校准  Esc 取消";
                    using(var guideBrush=new SolidBrush(ThemeColor(palette.Text)))
                    using(var helpBrush=new SolidBrush(ThemeColor(error!=""?palette.Warning:palette.AccentSoft)))
                    {
                        g.DrawString(guide,font,guideBrush,p.X+26,p.Y+24);
                        g.DrawString(error!=""?error:ChatArea?"请禁用频道「浅色背景」。保留完整消息和时间，避开频道标签、输入框及成员列表。":"框入顶部小人头人数、色标和名字，每个框限一块屏幕。",font,helpBrush,p.X+26,p.Y+55);
                    }
                    if(multiple && batch.Items.Count>0)
                    {
                        var box=DoneBox(s.Bounds);
                        using(var doneBrush=new SolidBrush(ThemeColor(palette.PrimaryBg)))
                        using(var doneTextBrush=new SolidBrush(ThemeColor(palette.PrimaryFg)))
                        {
                            g.FillRectangle(doneBrush,box);
                            g.DrawString("完成  ("+batch.Items.Count+")",font,doneTextBrush,box.X+26,box.Y+12);
                        }
                    }
                }
                for(int i=0;i<batch.Items.Count;i++)
                {
                    var r=RectangleToClient(batch.Items[i].Bounds());
                    g.DrawRectangle(pen,r);
                    using(var accentBrush=new SolidBrush(ThemeColor(palette.Accent)))
                        g.DrawString("#"+(i+1),font,accentBrush,r.X+3,r.Y+3);
                    var close=SelectionBatch.DeleteBox(r);
                    using(var dangerBrush=new SolidBrush(ThemeColor(palette.Danger)))
                        g.FillRectangle(dangerBrush,close);
                    close.Inflate(-close.Width/4,-close.Height/4);
                    using(var cross=new Pen(ThemeColor(palette.PrimaryFg),2)){
                        g.DrawLine(cross,close.Left,close.Top,close.Right,close.Bottom);
                        g.DrawLine(cross,close.Right,close.Top,close.Left,close.Bottom);
                    }
                }
                if(selection.Width>0)
                {
                    var r=RectangleToClient(selection);
                    g.DrawRectangle(pen,r);
                    using(var sizeBrush=new SolidBrush(ThemeColor(palette.Text)))
                        g.DrawString(r.Width+" × "+r.Height,font,sizeBrush,r.X,r.Y-31);
                }
            }
        }
    }
}
