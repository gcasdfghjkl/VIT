using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace LocalWatch
{
    // Saved relative to this region. Re-selecting the region replaces the calibration.
    public sealed class PopulationBox
    {
        public int X,Y,Width,Height;
        public Rectangle Bounds(){return new Rectangle(X,Y,Width,Height);}
        public bool Fits(int w,int h)
        {
            return Width>=3 && Width<=200 && Height>=5 && Height<=90 &&
                X>=0 && Y>=0 && X<=w-Width && Y<=h-Height;
        }
    }

    sealed class RosterCount
    {
        static readonly Regex countPrefix=new Regex(@"^(\d{1,3}(?:[,，]\d{3})+|\d{1,5})(?=$|\s|/|\|)",RegexOptions.Compiled);
        static bool Glyph(int pixel,int threshold)
        {
            int r=(pixel>>16)&255,g=(pixel>>8)&255,b=pixel&255;
            return (r+2*g+b)/4>=threshold && Math.Max(r,Math.Max(g,b))-Math.Min(r,Math.Min(g,b))<69;
        }
        // The first symbol in the member header has a compact head over wider shoulders.
        // A rectangular standing tag, a minus sign or a blank tag is not a header.
        static bool Silhouette(int[] pixels,int w,int left,int right,int top,int bottom,int light)
        {
            int width=right-left;
            if(width<6 || width>40)return false;
            int[] spans=new int[bottom-top];
            int first=bottom,last=top;
            for(int y=top;y<bottom;y++){
                int a=right,b=left-1;
                for(int x=left;x<right;x++)if(Glyph(pixels[y*w+x],light)){
                    a=Math.Min(a,x);b=x;
                }
                if(b<a)continue;
                spans[y-top]=b-a+1;first=Math.Min(first,y);last=Math.Max(last,y);
            }
            int height=last-first+1;
            if(height<7 || height>43 || height<width*.66 || height>width*1.9)return false;
            int head=0,baseRows=0,neck=width;
            for(int y=first;y<=last;y++){
                int span=spans[y-top];double frac=(y-first)/(double)height;
                if(frac<.42)head=Math.Max(head,span);
                if(frac>=.34 && frac<=.7)neck=Math.Min(neck,span);
                if(frac>=.56 && span>=width*.77)baseRows++;
            }
            return head>=width*.25 && head<=width*.82 && neck<=head && baseRows>=2;
        }
        internal static Rectangle Locate(int[] pixels,int w,int h,Zone zone)
        {
            if(zone.Population!=null && zone.Population.Fits(w,h))return zone.Population.Bounds();
            if(zone.NoPopulation)return Rectangle.Empty;
            int light=Math.Max(72,Math.Min(152,zone.Light-16));
            int top=-1,bottom=0,limit=Math.Min(h,94);
            for(int y=0;y<limit;y++){
                int n=0;
                for(int x=0;x<w;x++)if(Glyph(pixels[y*w+x],light))n++;
                if(n>=2 && n<w*.85){
                    if(top<0)top=y;
                    bottom=y+1;
                }else if(top>=0 && y-bottom>=2){
                    if(bottom-top>=5)break;
                    top=-1;
                }
            }
            if(top<0 || bottom-top<7 || bottom-top>44)return Rectangle.Empty;
            bool[] cols=new bool[w];
            for(int y=top;y<bottom;y++)for(int x=0;x<w;x++)
                if(Glyph(pixels[w*y+x],light))cols[x]=true;
            int start=Array.IndexOf(cols,true);
            if(start<0 || start>Math.Max(zone.NameStart+16,w/2))return Rectangle.Empty;
            int right=start;
            while(right<w && cols[right])right++;
            if(!Silhouette(pixels,w,start,right,top,bottom,light))return Rectangle.Empty;
            int digits=right;
            while(digits<w && !cols[digits])digits++;
            if(digits>=w || digits-right>Math.Max(20,bottom-top))return Rectangle.Empty;
            int gap=Math.Max(6,(bottom-top+1)*3/5),end=digits;
            for(int x=digits;x<w && x-end<gap;x++)if(cols[x])end=x+1;
            if(end-digits<2 || end-digits>Math.Min(175,5*(bottom-top)))return Rectangle.Empty;
            return Rectangle.FromLTRB(Math.Max(right,digits-2),Math.Max(0,top-2),Math.Min(w,end+2),Math.Min(h,bottom+2));
        }
        internal static bool HasDigits(int[] rgb,int w,Rectangle box,int light)
        {
            int rows=0,pixels=0;
            for(int y=box.Top;y<box.Bottom;y++){
                int before=pixels;
                for(int x=box.Left;x<box.Right;x++)
                    if(Glyph(rgb[y*w+x],Math.Max(72,Math.Min(152,light-16))))pixels++;
                if(pixels>before)rows++;
            }
            return rows>=4 && pixels>=6 && pixels<box.Width*box.Height*.85;
        }
        internal static int? Parse(string text)
        {
            var m=countPrefix.Match((text??"").Trim().TrimStart('.','·',':',' '));
            int n;
            return m.Success && int.TryParse(m.Value.Replace(",","").Replace("，",""),out n) && n>0 && n<=99999?(int?)n:null;
        }
        internal static int? Recognize(Bitmap crop)
        {
            int? n=Parse(NameOcr.Recognize(new[]{crop})[0]);
            if(n.HasValue)return n;
            // At small UI scales Windows may omit a lone "1". Require its
            // narrow stem and a wider cap, never infer a count from a blank crop.
            int left=crop.Width,right=-1,top=crop.Height,bottom=-1;
            int[] columns=new int[crop.Width];
            for(int y=0;y<crop.Height;y++)for(int x=0;x<crop.Width;x++){
                if(crop.GetPixel(x,y).G<106)continue;
                left=Math.Min(left,x);right=Math.Max(right,x);
                top=Math.Min(top,y);bottom=Math.Max(bottom,y);columns[x]++;
            }
            int width=right-left+1,height=bottom-top+1;
            if(width>=2 && height>=5 && (crop.Width>width+5 || crop.Height>height+7)){
                var bounds=Rectangle.FromLTRB(Math.Max(0,left-2),Math.Max(0,top-3),Math.Min(crop.Width,right+3),Math.Min(crop.Height,bottom+4));
                using(var tight=crop.Clone(bounds,PixelFormat.Format32bppRgb)){
                    n=Parse(NameOcr.Recognize(new[]{tight})[0]);
                    if(n.HasValue)return n;
                }
            }
            return width>=2 && height>=6 && width<=height*.50 && columns.Max()>=height*.82 &&
                columns[left]<height*.7?(int?)1:null;
        }

        // Only send a new image to Windows OCR when the header pixels change.
        // A result for a previous crop must never be shown on a different frame.
        string activeKey="",finishedKey="";
        Task<int?> job;
        int? number;
        long retry;
        internal void Update(Bitmap source,Reading read,long now)
        {
            if(job!=null && job.IsCompleted){
                number=job.Status==TaskStatus.RanToCompletion?job.Result:null;
                if(job.IsFaulted){var ignored=job.Exception;}
                finishedKey=activeKey;retry=now+2500;job=null;
            }
            if(read.CountBox.IsEmpty)return;
            if(read.CountKey==finishedKey){
                read.Population=number>=read.Rows.Count?number:null;
                if(number.HasValue || now<retry)return;
            }
            if(job!=null)return;
            activeKey=read.CountKey;
            var crop=source.Clone(read.CountBox,PixelFormat.Format32bppRgb);
            job=Task.Run(()=>{using(crop)return Recognize(crop);});
        }
        internal static string Key(int[] pixels,int width,Rectangle box)
        {
            if(box.IsEmpty)return "";
            byte[] mask=new byte[box.Width*box.Height];int i=0;
            for(int y=box.Top;y<box.Bottom;y++)for(int x=box.Left;x<box.Right;x++)
                mask[i++]=(byte)(Glyph(pixels[y*width+x],110)?1:0);
            return box.Width+"x"+box.Height+":"+Convert.ToBase64String(mask);
        }
    }
}
