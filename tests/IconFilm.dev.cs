// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Diagnostics;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace YiShi {
    internal static class IconFilm {
        [STAThread]static void Main(string[] args){
            const int w=Choices.W,h=Choices.H,fps=60;
            MoonTide.Snapshot=false;
            var flag="-hide_banner -loglevel error -f rawvideo -pix_fmt bgra -video_size "+w+"x"+h+" -framerate 60 -i pipe:0 -an -c:v libx264 -crf 14 -preset veryfast -threads 5 -pix_fmt yuv420p -movflags faststart -y docs/icons.mp4";
            var start=new ProcessStartInfo(args[0],flag){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true};
            var pixels=new byte[w*h*4];
            var target=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            using(var proc=Process.Start(start)){
                for(int f=0;f<fps*9;f++){
                    var v=new DrawingVisual();using(var d=v.RenderOpen())Choices.Page(d,f/(double)fps%4.5);
                    target.Render(v);target.CopyPixels(pixels,w*4,0);
                    proc.StandardInput.BaseStream.Write(pixels,0,pixels.Length);
                }
                proc.StandardInput.Close();proc.WaitForExit();if(proc.ExitCode!=0)throw new IOException("Encoder failed");
            }
        }
    }
}
