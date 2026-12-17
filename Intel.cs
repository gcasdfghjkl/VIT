using System;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using Windows.Storage.Streams;
using Windows.Foundation;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using Windows.Media.Ocr;
using Windows.Graphics.Imaging;
using Windows.Globalization;

namespace LocalWatch
{
    static class NameOcr
    {
        static readonly Dictionary<string,OcrEngine> engines=new Dictionary<string,OcrEngine>(StringComparer.OrdinalIgnoreCase);
        internal static OcrEngine Engine(string language)
        {
            lock(engines){
                OcrEngine engine;
                if(engines.TryGetValue(language,out engine))return engine;
                engine=OcrEngine.TryCreateFromLanguage(new Language(language));
                if(engine!=null)engines[language]=engine;
                return engine;
            }
        }
        internal static Bitmap Crop(Bitmap source,Zone z,Reading reading,PilotLine line)
        {
            int pos=reading.Rows.IndexOf(line);
            int top=Math.Max(reading.CountBox.Bottom,line.Top-4), bottom=Math.Min(source.Height,line.Bottom+5);
            if(pos>0)top=Math.Max(top,(line.Top+reading.Rows[pos-1].Bottom+1)/2);
            if(pos+1<reading.Rows.Count)bottom=Math.Min(bottom,(line.Bottom+reading.Rows[pos+1].Top+1)/2);
            return source.Clone(new Rectangle(z.NameStart,top,Math.Min(source.Width-z.NameStart,480),bottom-top),PixelFormat.Format32bppRgb);
        }
        // One strip per pilot with a large vertical gap so missing names cannot shift later rows.
        internal static string[] Recognize(Bitmap[] strips)
        {
            const int rowHeight=96;
            int width=Math.Min(1400,Math.Max(260,strips.Max(b=>b.Width)*4+38));
            int count=strips.Length+1;
            using(var sheet=new Bitmap(width,rowHeight*count,PixelFormat.Format32bppArgb))
            using(var g=Graphics.FromImage(sheet))
            using(var adjust=new ImageAttributes())
            {
                g.Clear(Color.White);
                g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                adjust.SetColorMatrix(new ColorMatrix(new[]{
                    new[]{-.36f,-.36f,-.36f,0,0}, new[]{-.8f,-.8f,-.8f,0,0},
                    new[]{-.24f,-.24f,-.24f,0,0}, new[]{0f,0,0,1,0},new[]{1.22f,1.22f,1.22f,0,1}}));
                for(int i=0;i<strips.Length;i++)
                {
                    var b=strips[i];double scale=Math.Min(4,Math.Min(66.0/b.Height,1360.0/b.Width));
                    int height=(int)(scale*b.Height);
                    g.DrawImage(b,new Rectangle(16,rowHeight*i+(rowHeight-height)/2,(int)(scale*b.Width),height),
                        0,0,b.Width,b.Height,GraphicsUnit.Pixel,adjust);
                }
                // A separate baseline helps Windows OCR segment a lone short word.
                using(var font=new Font("Segoe UI",34,GraphicsUnit.Pixel))
                    g.DrawString("Local watch",font,Brushes.Black,16,strips.Length*rowHeight+22);
                g.Flush();
                return Read(sheet,count).Take(strips.Length).ToArray();
            }
        }
        internal static string[] Read(Bitmap sheet,int rows)
        {
            var engine=Engine("en-US");
            if(engine==null) throw new InvalidOperationException("未安装 Windows 英语 OCR");
            var result=RecognizeImage(sheet,engine);
            var names=new string[rows];
            foreach(var word in result.Lines.SelectMany(line=>line.Words).OrderBy(w=>w.BoundingRect.X))
            {
                var box=word.BoundingRect;
                int i=(int)((box.Y+box.Height/2)*rows/sheet.Height);
                if(i>=0 && i<rows)names[i]=((names[i]??"")+" "+word.Text).Trim();
            }
            return names;
        }
        internal static OcrResult RecognizeImage(Bitmap sheet,OcrEngine engine)
        {
            var data=sheet.LockBits(new Rectangle(0,0,sheet.Width,sheet.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            byte[] pixels=new byte[data.Stride*sheet.Height];
            try { Marshal.Copy(data.Scan0,pixels,0,pixels.Length); }
            finally { sheet.UnlockBits(data); }
            IBuffer buffer;
            using(var writer=new DataWriter()) { writer.WriteBytes(pixels); buffer=writer.DetachBuffer(); }
            using(var image=SoftwareBitmap.CreateCopyFromBuffer(buffer,BitmapPixelFormat.Bgra8,sheet.Width,sheet.Height,BitmapAlphaMode.Ignore))
            {
                lock(engine){
                    var operation=engine.RecognizeAsync(image);
                    var done=new System.Threading.ManualResetEventSlim(false);
                    bool closed=false;
                    try{
                        operation.Completed=delegate{lock(done){if(!closed)done.Set();}};
                        if(!done.Wait(6000)){operation.Cancel();throw new TimeoutException("OCR 超时");}
                        return operation.GetResults();
                    }finally{
                        // Cancellation can complete after the caller has already timed out.
                        lock(done){closed=true;done.Dispose();}
                    }
                }
            }
        }
    }

    class Contact
    {
        public Relation Kind;
        public string Key,Name;
        public int Area;
        public string Label {get{return Kind==Relation.Red?"红  敌对":Kind==Relation.Orange?"橙  敌对":Kind==Relation.Yellow?"黄  警戒":"白  未知";}}
        public string Tint {get{bool l=Themes.Current.Light;return Kind==Relation.Red?(l?"#B91C1C":"#FF7A89"):Kind==Relation.Orange?(l?"#C2410C":"#FFAB62"):Kind==Relation.Yellow?(l?"#A16207":"#FFDB5F"):(l?"#334155":"#C8D5E6");}}
        public string Display {get{return String.IsNullOrWhiteSpace(Name)?"暂未读出":Name;}}
        public string Source {get{return "#"+Area;}}
    }

    class Report
    {
        public string SystemName;
        public List<Contact> Members=new List<Contact>();
        public bool Incomplete;
        public int? Population;
        public bool PopulationConflict;
        public int Enemies {get{return Members.Count(c=>c.Kind==Relation.Red || c.Kind==Relation.Orange);}}
        public string[] Names {get{return Members.Where(c=>!String.IsNullOrWhiteSpace(c.Name)).Select(c=>c.Name).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();}}
        public string Message
        {
            get
            {
                if(Incomplete || String.IsNullOrEmpty(SystemName) || Members.Count==0 || Names.Length==0)return "";
                return SystemName+" "+Members.Count+"人 "+String.Join(" ",Names.Take(2))+" nv";
            }
        }
        // A repeated name can only be merged between different views of the same system.
        public static Report Merge(string system,IEnumerable<Contact> rows)
        {
            var report=new Report{SystemName=system};
            var seen=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
            foreach(var view in rows.GroupBy(r=>r.Area))
            {
                var occurrences=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
                foreach(var r in view)
                {
                    string id=String.IsNullOrEmpty(r.Name)?"?"+r.Key:"!"+r.Name;
                    int n;occurrences.TryGetValue(id,out n);occurrences[id]=++n;
                    string key=id+"|"+n;
                    int index;
                    if(!seen.TryGetValue(key,out index))
                    {
                        seen[key]=report.Members.Count;report.Members.Add(r);
                    }
                    else if(report.Members[index].Kind<r.Kind)report.Members[index]=r;
                }
            }
            report.Members=report.Members.OrderByDescending(c=>c.Kind).ThenBy(c=>String.IsNullOrEmpty(c.Name)).ThenBy(c=>c.Name).ToList();
            return report;
        }
    }

    // Keep only anonymised image keys and OCR text in RAM. A completed job never
    // replaces the roster: it can only supply a name for a currently visible key.
    class NameCache : IDisposable
    {
        static readonly Regex spaces=new Regex(@"\s+",RegexOptions.Compiled);
        static readonly Regex nameShape=new Regex(@"^[\p{L}0-9][\p{L}0-9.' -]{1,36}$",RegexOptions.Compiled);
        readonly Dictionary<string,string> names=new Dictionary<string,string>();
        readonly Dictionary<string,Bitmap> queue=new Dictionary<string,Bitmap>();
        Task<Dictionary<string,string>> job;
        long retry;
        public string Error="";
        public void Dispose()
        {
            // Submitted strips are owned and released by the worker's finally block.
            foreach(var pair in queue)pair.Value.Dispose();
            queue.Clear();names.Clear();
        }
        public void Begin(long now)
        {
            if(job==null || !job.IsCompleted)return;
            try
            {
                var found=job.GetAwaiter().GetResult();
                if(names.Count>4000)names.Clear();
                foreach(var pair in found)names[pair.Key]=pair.Value;
                Error="";
            }
            catch(Exception e){Error=e.GetBaseException().Message;retry=now+15000;}
            job=null;
        }
        public string Name(string key)
        {
            string text;return names.TryGetValue(key,out text)?text:null;
        }
        public static string Clean(string raw)
        {
            string text=spaces.Replace((raw??"").Replace('’','\'').Trim()," ");
            return nameShape.IsMatch(text) && !text.EndsWith("..")?text:"";
        }
        public void Collect(Bitmap bmp,Zone zone,Reading read,long now)
        {
            if(job!=null || now<retry)return;
            foreach(var row in read.Rows.Where(x=>x.Kind==Relation.Self || x.Threat(false)).OrderByDescending(x=>x.Kind))
            {
                if(queue.Count>=24)return;
                if(names.ContainsKey(row.Signature) || queue.ContainsKey(row.Signature))continue;
                queue.Add(row.Signature,NameOcr.Crop(bmp,zone,read,row));
            }
        }
        public void Submit()
        {
            if(queue.Count==0 || job!=null)return;
            var work=queue.ToArray();queue.Clear();
            job=Task.Run(()=>{
                try
                {
                    var result=NameOcr.Recognize(work.Select(e=>e.Value).ToArray());
                    var map=new Dictionary<string,string>();
                    for(int i=0;i<work.Length;i++)map.Add(work[i].Key,Clean(result[i]));
                    return map;
                }
                finally{foreach(var pair in work)pair.Value.Dispose();}
            });
        }
    }
}
