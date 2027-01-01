// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Diagnostics;
using DC=System.Windows.Media.DrawingContext;
namespace YiShi {
    // Off-screen film of the actual compositing path. No desktop is captured.
    internal static class Blades {
        const int W=1920,H=1080,Fps=60;
        static void Frame(DC d,bool dark,double p,double t,double fade,bool poster=false){
            d.DrawRectangle(Ink.B(dark?"141416":"E9E9E5"),null,new Rect(0,0,W,H));
            if(poster)SwordArt.Screen(d,W,H,p,t,dark,fade);
            else SwordArt.PlayFrame(d,W,H,p,t,dark,fade);
        }
        static void Still(bool dark,string name){
            double p=SwordArt.Poster(dark);
            File.WriteAllBytes("docs/"+name+".png",Preview.Paint(W,H,1,
                d=>Frame(d,dark,p,(dark?6.40:SwordArt.Length(dark,true))*p,0,true)));
        }
        static void Clip(bool dark,string name,string ffmpeg){
            string flag="-hide_banner -loglevel error -f rawvideo -pix_fmt bgra -video_size 1920x1080 -framerate 60 -i pipe:0 -an -c:v libx264 -crf 15 -preset veryfast -threads 5 -pix_fmt yuv420p -movflags faststart -y docs/"+name+".mp4";
            var start=new ProcessStartInfo(ffmpeg,flag){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true};
            var pixels=new byte[W*H*4];
            var target=new RenderTargetBitmap(W,H,96,96,PixelFormats.Pbgra32);
            using(var proc=Process.Start(start)){
                // Studio first, then the short playback used for quick reading.
                foreach(bool preview in new[]{true,false}){
                    double dur=SwordArt.Length(dark,preview);
                    double hold=SwordArt.Hold(dark,preview),exit=SwordArt.Fade(dark,preview);
                    int frames=(int)Math.Ceiling((dur+hold+exit+.176)*Fps);
                    for(int i=0;i<frames;i++){
                        double t=i/(double)Fps,p=Math.Min(1,t/dur);
                        double fade=Win.Limit((t-dur-hold)/exit,0,1);
                        var v=new DrawingVisual();
                        using(var d=v.RenderOpen())Frame(d,dark,p,t,fade);
                        target.Clear();target.Render(v);target.CopyPixels(pixels,W*4,0);
                        proc.StandardInput.BaseStream.Write(pixels,0,pixels.Length);
                    }
                }
                proc.StandardInput.Close();proc.WaitForExit();
                if(proc.ExitCode!=0)throw new IOException("Encoder failed for "+name);
            }
            Console.WriteLine("Rendered "+name);
        }
        [STAThread]static void Main(string[] args){
            SwordWash.Snapshot=false;
            Still(false,"hanguang");Still(true,"powang");
            // Each panel is cropped from an independently rendered 16:9 still.
            File.WriteAllBytes("docs/swords.png",Preview.Paint(1920,540,1,d=>{
                for(int i=0;i<2;i++){
                    d.PushTransform(new TranslateTransform(i*960,0));
                    d.PushTransform(new ScaleTransform(.5,.5));
                    var b=new BitmapImage(new Uri(Path.GetFullPath(i==0?"docs/hanguang.png":"docs/powang.png")));
                    d.DrawImage(b,new Rect(0,0,W,H));
                    d.Pop();d.Pop();
                }
            }));
            if(args.Length==0)return;
            if(args.Length==2 && args[1]=="--water"){Clip(false,"hanguang",args[0]);return;}
            if(args.Length==2 && args[1]=="--ink"){Clip(true,"powang",args[0]);return;}
            Clip(false,"hanguang",args[0]);
            Clip(true,"powang",args[0]);
            string manifest="tests/swords-concat.txt";
            File.WriteAllText(manifest,"file '../docs/hanguang.mp4'\nfile '../docs/powang.mp4'\n",System.Text.Encoding.ASCII);
            var join=new ProcessStartInfo(args[0],"-hide_banner -loglevel error -f concat -safe 0 -i "+manifest+" -c copy -movflags faststart -y docs/swords.mp4"){UseShellExecute=false,CreateNoWindow=true};
            using(var proc=Process.Start(join)){
                proc.WaitForExit();if(proc.ExitCode!=0)throw new IOException("Join failed");
            }
        }
    }
}
