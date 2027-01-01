// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace YiShi {
    internal static class OriginFilm {
        static double Smooth(double x){
            double v=Win.Limit(x,0,1);return v*v*(3-2*v);
        }
        [STAThread]static void Main(string[] args){
            const int w=1440,h=900,fps=60;
            var flag="-hide_banner -loglevel error -f rawvideo -pix_fmt bgra -video_size 1440x900 -framerate 60 -i pipe:0 -an -c:v libx264 -crf 15 -preset veryfast -threads 5 -pix_fmt yuv420p -movflags faststart -y docs/origin.mp4";
            var start=new ProcessStartInfo(args[0],flag){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true};
            var pixels=new byte[w*h*4];
            var target=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            using(var proc=Process.Start(start)){
                for(int f=0;f<fps*9;f++){
                    double t=f/(double)fps;
                    var visual=new DrawingVisual();
                    using(var d=visual.RenderOpen()){
                        double dark=Smooth((t-5.25)/.57);
                        d.DrawRectangle(Ink.Fade(1.12,"E9E9E9","F9F9F9","F1F1F1"),null,new Rect(0,0,w,h));
                        d.PushOpacity(dark);
                        d.DrawRectangle(Ink.Fade(1.12,"191919","101010","202020"),null,new Rect(0,0,w,h));d.Pop();
                        string main=dark>.5?"F1F1F1":"101010",muted=dark>.5?"C4C4C4":"616161";
                        Ink.Txt(d,"一式",69,69,24,main,true,1);
                        Ink.Txt(d,"一生二",70,112,18,muted,false,1);
                        Ink.Line(d,Ink.Pen(muted,1.1),72,155,72,196);
                        double dur=dark>.5?1.48:3.48,s=t-(dark>.5?5.88:.26);
                        double p=Win.Limit(s/dur,0,1);
                        string caption=p<.115?"一墨":p<.33?"双鱼":p<.553?"三爻":"八卦";
                        Ink.Txt(d,caption.Substring(0,1),63,230,18,main,false,1);
                        Ink.Txt(d,caption.Substring(1),63,262,18,main,false,1);
                        if(s>=0 && s<dur+1.1){
                            double v=Win.Limit((s-dur-.64)/.39,0,1);
                            d.PushOpacity(1-v);
                            Magic.Draw(d,Magic.OriginId,720,450,2.26,s,p,s<dur?0:Win.Limit(1-(s-dur)/.3,0,1));
                            d.Pop();
                        }
                        double turn=Win.Limit((s-dur)/.41,0,1)-Win.Limit((s-dur-1.24)/.29,0,1);
                        Magic.SwitchIcon(d,Magic.OriginId,1352,450,1.52,turn,0,t,s>0&&s<dur?1:0);
                    }
                    target.Render(visual);target.CopyPixels(pixels,w*4,0);
                    proc.StandardInput.BaseStream.Write(pixels,0,pixels.Length);
                }
                proc.StandardInput.Close();proc.WaitForExit();if(proc.ExitCode!=0)throw new IOException("Encoder failed");
            }
        }
    }
}
