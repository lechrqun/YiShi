// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace YiShi {
    internal static class InkFilm {
        static double Fade(double t){t=Win.Limit(t,0,1);return t*t*(3-2*t);}
        [STAThread]static void Main(string[] args){
            const int w=1440,h=900,fps=60;
            SumiPainting.Prepare();SumiPainting.Snapshot=false;
            var flag="-hide_banner -loglevel error -f rawvideo -pix_fmt bgra -video_size 1440x900 -framerate 60 -i pipe:0 -an -c:v libx264 -crf 15 -preset veryfast -threads 5 -pix_fmt yuv420p -movflags faststart -y docs/ink.mp4";
            var start=new ProcessStartInfo(args[0],flag){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true};
            var pixels=new byte[w*h*4];
            var target=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            var clock=Stopwatch.StartNew();long paint=0;
            using(var proc=Process.Start(start)){
                for(int f=0;f<fps*8;f++){
                    double t=f/(double)fps;
                    bool dark=t>=4;double u=t%4;
                    var visual=new DrawingVisual();
                    using(var d=visual.RenderOpen()){
                        Brush bg=dark?Ink.Fade(1.1,"202020","111111","1F1F1F"):Ink.Fade(1.1,"EAEAEA","FDFDFD","EAEAEA");
                        d.DrawRectangle(bg,null,new Rect(0,0,w,h));
                        double blend=1-Fade((t-3.8)/.2)+Fade((t-4)/.2);
                        if(blend<1){d.PushOpacity(1-blend);d.DrawRectangle(Ink.B("757575"),null,new Rect(0,0,w,h));d.Pop();}
                        Ink.Txt(d,"一式",69,69,24,dark?"EAEAEA":"232323",true,1);
                        Ink.Txt(d,"五行八卦",70,112,17,dark?"BFBFBF":"4C4C4C",false,1);
                        Ink.Line(d,Ink.Pen(dark?"9D9D9D":"616161",1),72,152,72,191);
                        Ink.Txt(d,dark?"玄":"素",64,220,17,dark?"CFCFCF":"444444",false,1);
                        Ink.Txt(d,dark?"墨":"白",64,250,17,dark?"CFCFCF":"444444",false,1);
                        double turn=Win.Limit((u-2.64)/.41,0,1)-Win.Limit((u-3.67)/.29,0,1);
                        Magic.SwitchIcon(d,dark?Magic.InkId:Magic.TaoId,1352,453,1.46,turn,0,t,0);
                        long elapsed=clock.ElapsedTicks;
                        double step=Win.Limit((u-.04)/2.62,0,1);
                        double p=.68*step+.32*Fade(step);
                        SumiPainting.Draw(d,w*.5,h*.5,2.32,p,dark,Fade((u-3.07)/.795));
                        paint+=clock.ElapsedTicks-elapsed;
                    }
                    target.Render(visual);target.CopyPixels(pixels,w*4,0);
                    proc.StandardInput.BaseStream.Write(pixels,0,pixels.Length);
                }
                proc.StandardInput.Close();proc.WaitForExit();if(proc.ExitCode!=0)throw new IOException("Encoder failed");
            }
            Console.WriteLine("Ink raster per frame: {0:N2} ms",paint*1000.0/(fps*8*Stopwatch.Frequency));
        }
    }
}
