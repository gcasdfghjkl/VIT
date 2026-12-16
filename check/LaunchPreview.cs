using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Collections.Generic;
using System.IO;
namespace LocalWatch
{
    class LaunchPreview
    {
      [STAThread] public static void Main(){
        var app=new Application();
        var art=new SplashArt();
        var sample=new Settings();
        for(int i=0;i<2;i++)sample.Zones.Add(new Zone{Width=200,Height=300,Device="Monitor "+i});
        var ready=Launch.ReadyText(sample);
        var size=new Size(SplashArt.W,SplashArt.H);
        var gif=new GifBitmapEncoder();
        var unique=new HashSet<int>();
        for(int i=0;i<=29;i++){
            art.Frame(i/29.0,i<6?"正在加载星图和监控区域":ready,i>=6);
            art.Measure(size);art.Arrange(new Rect(size));art.UpdateLayout();
            var canvas=new RenderTargetBitmap(SplashArt.W,SplashArt.H,96,96,PixelFormats.Pbgra32);
            canvas.Render(art);
            if(i==24 || i==1){
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(canvas));
                using(var file=File.Create(i==24?"check/splash.png":"check/splash-start.png"))png.Save(file);
            }
            var pixels=new byte[4*SplashArt.W*SplashArt.H];canvas.CopyPixels(pixels,SplashArt.W*4,0);
            int hash=0;foreach(byte v in pixels)hash=unchecked(hash*31+v);
            unique.Add(hash);
            var indexed=new FormatConvertedBitmap(canvas,PixelFormats.Indexed8,new BitmapPalette(canvas,256),0);
            gif.Frames.Add(BitmapFrame.Create(indexed));
        }
    Console.WriteLine("Motion frames: "+unique.Count);
    if(unique.Count>3){
        using(var stream=new MemoryStream()){
            gif.Save(stream);var data=stream.ToArray();
            int at=13+((data[10]&128)==0?0:3*(2<<(data[10]&7)));
            using(var dest=File.Create("check/splash.gif")){
                dest.Write(data,0,at);
                var loop=new byte[]{33,255,11,78,69,84,83,67,65,80,69,50,46,48,3,1,0,0,0};
                dest.Write(loop,0,loop.Length);
                int index=0;while(at<data.Length && data[at]!=59){
                    int start=at;
                    if(data[at]==33){
                        at+=2;
                        while(data[at]!=0)at+=data[at]+1;
                        at++;
                        if(data[start+1]!=249)dest.Write(data,start,at-start);
                        continue;
                    }
                    if(data[at]!=44)throw new Exception("GIF block");
                    var delay=new byte[]{33,249,4,4,5,0,0,0};
                    if(index++==29)delay[4]=85;dest.Write(delay,0,delay.Length);
                    at+=10+((data[start+9]&128)==0?0:3*(2<<(data[start+9]&7)));
                    at++;
                    while(data[at]!=0)at+=data[at]+1;
                    at++;
                    dest.Write(data,start,at-start);
                }
                dest.WriteByte(59);
            }
        }
    }

      }
    }
}
