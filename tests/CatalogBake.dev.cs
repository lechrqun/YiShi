// SPDX-License-Identifier: GPL-3.0-only
// Offline development export. Input is a fully equipped, local art build.
// One transparent sheet contains a stage still plus both small buttons.
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace YiShi {
    internal static class CatalogBake {
        static void Save(BitmapSource frame,string file){
            var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(frame));
            using(var output=File.Create(file))encoder.Save(output);
        }
        static BitmapSource Render(string id,int side,int icon){
            int k=Friends.Index(id);
            bool wide=Magic.FullScene(id) || Magic.BladeTheme(id) || Friends.Full(k);
            int w=wide?(int)Math.Round(side*1.30):side;
            int h=wide?(int)Math.Round(w*9.0/16):side;
            double p=Friends.Cel(k)?.64:k==Friends.Noel?.81:Magic.BladeTheme(id)?.89:id==Magic.MoonId?.81:.925;
            var chart=new ChartFace{Width=w,Height=h,Demo=true,StyleId=id,Progress=p,
                Time=p*(k>=0?Friends.Duration(k,true,false):Magic.BladeTheme(id)?SwordArt.Length(id==Magic.RiftId,true,false):4.1)};
            RenderOptions.SetBitmapScalingMode(chart,BitmapScalingMode.HighQuality);
            chart.Measure(new Size(w,h));chart.Arrange(new Rect(0,0,w,h));chart.UpdateLayout();
            var still=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            still.Render(chart);still.Freeze();
            var visual=new DrawingVisual();
            using(var d=visual.RenderOpen()){
                d.DrawImage(still,new Rect(0,0,w,h));
                Magic.Button(d,id,icon*.5,h+icon*.5,icon/66.0,false,0,.15,0);
                Magic.Button(d,id,icon*1.5,h+icon*.5,icon/66.0,true,0,.15,0);
            }
            var sheet=new RenderTargetBitmap(w,h+icon,96,96,PixelFormats.Pbgra32);
            sheet.Render(visual);sheet.Freeze();return sheet;
        }
        [STAThread] static int Main(string[] args){
            if(args.Length!=3)return 64;
            string folder=args[0];
            int side=int.Parse(args[1]),icon=int.Parse(args[2]);
            Directory.CreateDirectory(folder);
            int n=0;long size=0;
            var contact=new DrawingVisual();
            try{
                using(var d=contact.RenderOpen()){
                    d.DrawRectangle(Ink.B("EEF0F4"),null,new Rect(0,0,1040,1140));
                    foreach(string id in Magic.Styles){
                        if(Friends.Local(Friends.Index(id)))continue;
                        var sheet=Render(id,side,icon);
                        string path=Path.Combine(folder,id+".png");
                        Save(sheet,path);
                        size+=new FileInfo(path).Length;
                        int x=(n%6)*172,y=(n/6)*227;
                        double scale=Math.Min(161.0/sheet.PixelWidth,196.0/sheet.PixelHeight);
                        double w=sheet.PixelWidth*scale,h=sheet.PixelHeight*scale;
                        d.DrawImage(sheet,new Rect(x+(172-w)*.5,y+5,w,h));
                        Ink.Center(d,Magic.StyleName(id),x+86,y+211,14,"20262F",false,1);
                        n++;
                    }
                }
                var overview=new RenderTargetBitmap(1040,1140,96,96,PixelFormats.Pbgra32);
                overview.Render(contact);Save(overview,Path.Combine(folder,"..","CatalogOverview.png"));
                Console.WriteLine("PASS "+n+" public themes; "+size+" bytes.");
                return n==27?0:1;
            }catch(Exception ex){Console.WriteLine("FAIL "+ex);return 1;}
            finally{Panorama.Shutdown();Friends.DropPaint();MotionStrip.Clear();}
        }
    }
}
