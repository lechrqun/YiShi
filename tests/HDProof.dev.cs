// SPDX-License-Identifier: GPL-3.0-only
// Offline private album verification: no capture or audio. Exports synthetic comparisons.
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows;
using System.Collections.Generic;
namespace YiShi {
    internal static class HDProof {
        static void Assert(bool value){if(!value)throw new Exception("comparison failed");}
        static void Panel(BitmapSource a,BitmapSource b,string label,string path,double x,double y,double size){
            var v=new DrawingVisual();RenderOptions.SetBitmapScalingMode(v,BitmapScalingMode.HighQuality);
            int n=640;
            using(var d=v.RenderOpen()){
                d.DrawRectangle(Ink.B("111A29"),null,new Rect(0,0,n*2,n+75));
                for(int i=0;i<2;i++){
                    var source=i==0?a:b;
                    d.PushClip(new RectangleGeometry(new Rect(i*n,0,n,n)));
                    d.DrawRectangle(Ink.B("E3E6EF"),null,new Rect(i*n,0,n,n));
                    d.DrawImage(source,new Rect(n*i-x*n/size,-y*n/size,n/size,n/size));
                    d.Pop();
                    Ink.Txt(d,(i==0?"上版    720 × 720":"本轮    1440 × 1440")+"    /    "+label,i*n+24,n+35,23,"FFFFFF",true,1);
                }
                d.DrawRectangle(Ink.B("556075"),null,new Rect(n-1,0,2,n));
            }
            var image=new RenderTargetBitmap(n*2,n+75,96,96,PixelFormats.Pbgra32);image.Render(v);
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(image));using(var f=File.Create(path))enc.Save(f);
        }
        [STAThread] static int Main(string[] args){
            if(!Package.Preview || !File.Exists("hd-test.tag"))return 9;
            using(var log=new StreamWriter("checks.txt",false,System.Text.Encoding.UTF8){AutoFlush=true}){
                try{
                    string folder=args.Length>1?args[1]:ResourceStore.MotionDir(20);
                    Assert(Directory.Exists(folder));var all=new List<double>();
                    for(int id=20;id<=28;id++){
                        var hd=MotionStrip.FindAt(folder,id);
                        var old=MotionStrip.FindAt(args[0],id);
                        Assert(hd!=null && old!=null && hd.Count==120 && hd.Side==1440 && old.Side==720 && hd.Seconds==5);
                        Assert(hd.Id==old.Id && hd.Start==old.Start && hd.Active==old.Active && hd.Idle==old.Idle && hd.Length==old.Length && hd.Name==old.Name);
                        var times=new List<double>();int top=0,left=0,right=0,bottom=0;long visible=0,green=0;
                        for(int i=0;i<hd.Count;i++){
                            var sw=Stopwatch.StartNew();var frame=hd.Decode(i);sw.Stop();times.Add(sw.Elapsed.TotalMilliseconds);
                            Assert(frame.IsFrozen && frame.PixelWidth==1440);
                            if(i==hd.Active){
                                var pixels=hd.ReadFrame(i);left=top=1440;bottom=right=0;
                                for(int j=0;j<pixels.Length;j+=4)if(pixels[j+3]>80){
                                    int x=(j/4)%1440,y=(j/4)/1440;
                                    top=Math.Min(top,y);bottom=Math.Max(bottom,y);left=Math.Min(left,x);right=Math.Max(right,x);visible++;
                                    if(pixels[j+1]>pixels[j]+65&&pixels[j+1]>pixels[j+2]+65)green++;
                                }
                                Assert(visible>1000);
                                Panel(old.Decode(i),frame,hd.Name,"pair-"+id+".png",0,0,1);
                                double size=.34;
                                Panel(old.Decode(i),frame,hd.Name,"detail-"+id+".png",Math.Max(0,(left+right)/2880.0-size*.5),Math.Max(0,top/1440.0-.04),size);
                            }
                        }
                        all.AddRange(times);
                        log.WriteLine("PASS {0} {1} 120 frames at 24 fps. mean {2:F2} ms, max {3:F2} ms. bounds ({4},{5})–({6},{7}) green {8}/{9}",id,hd.Name,times.Average(),times.Max(),left,top,right,bottom,green,visible);
                    }
                    log.WriteLine("PASS "+all.Count+" frames. Median "+all.OrderBy(t=>t).ElementAt(all.Count/2).ToString("0.00")+" ms, P95 "+all.OrderBy(t=>t).ElementAt((int)(all.Count*.95)).ToString("0.00")+" ms.");return 0;
                }catch(Exception e){log.WriteLine(e);return 1;}
            }
        }
    }
}
