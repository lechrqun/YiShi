// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Diagnostics;
namespace YiShi {
    internal static class Confluence {
        [STAThread] static int Main(string[] args){
            var culture=CultureInfo.InvariantCulture;
            bool dark=args[0]=="p";
            string id=args[0];
            int w=int.Parse(args[1]),h=int.Parse(args[2]);
            double dur=SwordArt.Length(dark,true);
            Panorama.ForceVector=Array.IndexOf(args,"vector")>=0;
            Panorama.ForceSoftware=Array.IndexOf(args,"warp")>=0;
            var sw=Stopwatch.StartNew();
            int count=0;
            foreach(var term in args[3].Split(',')){
                double t=double.Parse(term,culture)/1000;
                var result=Preview.Paint(w,h,1,d=>{
                    d.DrawRectangle(Ink.B("E9E8E4"),null,new Rect(0,0,w,h));
                    SwordArt.Screen(d,w,h,t,dur*t,dark,0);
                });
                File.WriteAllBytes("tests/"+id+"-"+w+"-"+term+".png",result);
                count++;
            }
            Console.WriteLine("{0} {1} frames at {2} x {3}. {4} ms incl. encoding; D3D={5}, WARP={6}. {7}",id,count,w,h,sw.ElapsedMilliseconds,Panorama.Ready,Panorama.Software,Panorama.Issue);
            var pass=Panorama.Ready!=Panorama.ForceVector;
            Panorama.Shutdown();return pass?0:1;
        }
    }
}
