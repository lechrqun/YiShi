// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading;
using DC=System.Windows.Media.DrawingContext;

namespace YiShi {
    // Synthetic desktop and settings samples, translated entirely offline.
    // The pointer is drawn here. No user desktop or input events are recorded.
    internal static class BladeWalkthrough {
        const int W=1600,H=1000,Fps=60;
        static BitmapSource Page(Frame src,Result output,bool desktop){
            var raw=BitmapSource.Create(src.Width,src.Height,96,96,PixelFormats.Bgra32,null,src.Data,src.Width*4);
            var view=new DrawingVisual();using(var d=view.RenderOpen()){
                if(!desktop){
                    d.DrawRectangle(Ink.Fade(.68,"152428","305456","1E3C44"),null,new Rect(0,0,W,H));
                    const int x=63,y=64;
                    d.PushTransform(new TranslateTransform(x,y));
                    var outline=new Rect(0,0,src.Width,src.Height);
                    for(int j=1;j<22;j+=2)Ink.Rounded(d,new Rect(-j*.54,11-j*.5,src.Width+j*1.08,src.Height+j),24,Ink.B("0B000B0D"),null);
                    d.PushClip(new RectangleGeometry(outline,20,20));
                }
                d.DrawImage(raw,new Rect(0,0,src.Width,src.Height));
                if(output!=null)TranslationFace.Draw(d,output,false);
                if(!desktop){d.Pop();d.Pop();}
            }
            var b=new RenderTargetBitmap(W,H,96,96,PixelFormats.Pbgra32);b.Render(view);b.Freeze();return b;
        }
        static void Cursor(DC d,double t){
            double u=SwordArt.G(t,-.95,-.08)-SwordArt.G(t,.1,.62);
            double press=1-.18*Math.Sin(Math.PI*Win.Limit((t+.07)/.23,0,1));
            d.PushTransform(new TranslateTransform(1412+107*u,660-157*u));
            d.PushTransform(new ScaleTransform(press*1.25,press*1.25));
            Ink.Shape(d,"M0,0 L1.5,22 7,16 11.5,25 16,22.8 11,14 19.6,14 Z",Brushes.White,Ink.Pen("172121",1.4));
            d.Pop();d.Pop();
        }
        static void Part(Stream output,Pipeline pipe,bool dark,bool slow){
            var cells=new DesktopTiles();
            var src=Proof.FrameFromPng(dark?DesktopProof.Draw(640,400,2.5,cells):
                    Preview.Paint(DemoScene.W,DemoScene.H,2,d=>DemoScene.Draw(d,false,2)));
            src.Tiles=cells;
            var result=pipe.Translate(src,"en","zh",true,CancellationToken.None,null);
            if(result.Labels.Count<(dark?12:7))throw new InvalidDataException("Missing fixture rows "+result.Labels.Count);
            Console.WriteLine((dark?"Desktop":"Preferences")+" translated "+result.Labels.Count+" items");
            var before=Page(src,null,dark);var after=Page(src,result,dark);
            double dur=SwordArt.Length(dark,false,slow),hold=SwordArt.Hold(dark,false),fade=SwordArt.Fade(dark,false);
            string style=dark?Magic.RiftId:Magic.LightId;
            int count=(int)Math.Ceiling((1+dur+hold+fade+2.25)*Fps);
            var buffer=new byte[W*H*4];var target=new RenderTargetBitmap(W,H,96,96,PixelFormats.Pbgra32);
            for(int i=0;i<count;i++){
                double t=i/(double)Fps-1;
                bool covered=t>=dur;
                double p=Win.Limit(t/dur,0,1),exit=Win.Limit((t-dur-hold)/fade,0,1);
                double hover=SwordArt.G(t,-.36,-.13)-SwordArt.G(t,.12,.27);
                var v=new DrawingVisual();using(var d=v.RenderOpen()){
                    d.DrawImage(covered?after:before,new Rect(0,0,W,H));
                    if(t>=0 && exit<1)SwordArt.PlayFrame(d,W,H,p,t,dark,exit);
                    Magic.SwitchIcon(d,style,1515,500,1.8,Win.Limit((t-dur)/.41,0,1),hover,t,t>=0 && !covered?1:0);
                    if(t>=0 && t<.30){
                        d.PushOpacity((1-t/.30)*.94);
                        d.DrawEllipse(null,Ink.Pen(dark?"FFCE8B":"E4FFEE",2.5),new Point(1515,500),42+95*t,42+95*t);
                        d.Pop();
                    }
                    Cursor(d,t);
                }
                target.Clear();target.Render(v);
                target.CopyPixels(buffer,W*4,0);
                output.Write(buffer,0,buffer.Length);
            }
        }
        [STAThread]static int Main(string[] args){
            try{
                SwordWash.Snapshot=false;
                var flag="-hide_banner -loglevel error -f rawvideo -pix_fmt bgra -video_size 1600x1000 -framerate 60 -i pipe:0 -an -c:v libx264 -crf 15 -preset veryfast -threads 5 -pix_fmt yuv420p -movflags faststart -y docs/translate-swords.mp4";
                var start=new ProcessStartInfo(args[0],flag){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true};
                using(var reader=new LocalEngine())
                using(var proc=Process.Start(start)){
                    var pipe=new Pipeline(reader);
                    try{
                        foreach(bool dark in new[]{false,true})Part(proc.StandardInput.BaseStream,pipe,dark,true);
                    }finally{proc.StandardInput.Close();proc.WaitForExit();}
                    if(proc.ExitCode!=0)throw new IOException("Film export failed");
                }
                return 0;
            }catch(Exception e){Console.WriteLine("FAIL "+e.Message);return 1;}
            finally{Panorama.Shutdown();}
        }
    }
}
