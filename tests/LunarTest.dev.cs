// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace YiShi {
    internal static class LunarTest {
        [STAThread]static int Main(string[] args){
            var clock=Stopwatch.StartNew();
            if(args.Length>0 && args[0]=="--warp"){
                MoonTide.Snapshot=false;
                using(var warp=new LunarDevice(true)){
                    Console.WriteLine("Software initialization {0}ms",clock.ElapsedMilliseconds);
                    foreach(int size in new[]{384,512,640,800,960}){
                        var f=new LunarDevice.Uniforms{aspect=16f/9,close=.46472f,seconds=3.1f,phase=.74f,turn=1,angle=1.25f,brush=1};
                        int h2=size*9/16;
                        var bmp=warp.Render(size,h2,f);
                        clock.Restart();
                        const int n=18;
                        for(int j=0;j<n;j++){
                            f.phase=.65f+.02f*j;f.seconds=4.1f*f.phase;
                            bmp=warp.Render(size,h2,f);
                        }
                        Console.WriteLine("Software {0}x{1} {2:F1} ms/frame",size,h2,clock.Elapsed.TotalMilliseconds/n);
                        File.WriteAllBytes("tests/warp-"+size+".png",Preview.Bytes(bmp));
                    }
                }
                return 0;
            }
            Panorama.Prepare(Magic.MoonId);
            Console.WriteLine("Renderer available {0} init {1}ms",Panorama.Ready,clock.ElapsedMilliseconds);
            if(!Panorama.Ready)return 2;
            MoonTide.Snapshot=false;
            int w=args.Length>0?int.Parse(args[0]):960,h=9*w/16;
            try{
                foreach(string arg in args.Length>1?args:new[]{"1",".29",".8","1"}){
                    if(!arg.Contains(".") && arg!="1")continue;
                    double p=Double.Parse(arg,System.Globalization.CultureInfo.InvariantCulture);
                    clock.Restart();
                    var bmp=Panorama.Frame(w,h,Math.Min(1,p),4.1*p,Win.Limit((p-1.21)*4.1/.72,0,1),false,w/(double)h);
                    Console.WriteLine("Rendered {0}x{1} at {2} in {3:F2}ms",w,h,p,clock.Elapsed.TotalMilliseconds);
                    if(bmp==null)return 1;
                    File.WriteAllBytes("tests/lunar-"+Win.Px(1000*p)+".png",Preview.Bytes(bmp));
                }
                if(Array.IndexOf(args,"--still")>=0)return Panorama.Ready?0:1;
                foreach(int size in new[]{960,w,1920,2400}){
                    int total=24;
                    clock.Restart();
                    for(int j=0;j<total;j++)Panorama.Frame(size,size*9/16,.67+j*.013,2.75+j/60.0,0,false,16.0/9);
                    Console.WriteLine("{0} {1:F2} ms/frame",size,clock.Elapsed.TotalMilliseconds/total);
                }
                return Panorama.Ready?0:3;
            }finally{Panorama.Shutdown();}
        }
    }
}
