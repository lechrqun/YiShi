// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace YiShi {
    internal static class MirrorProof {
        static void Require(bool b,string s){if(!b)throw new Exception(s);}
        static byte[] Render(int w,int h,double p,double t,double fade){
            var v=new DrawingVisual();
            using(var d=v.RenderOpen())Panorama.Draw(d,Magic.MirrorId,w,h,p,t,fade);
            var target=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            target.Render(v);
            var pixels=new byte[w*h*4];target.CopyPixels(pixels,w*4,0);
            return pixels;
        }
        static int Opaque(byte[] pixels){
            int n=0;for(int i=3;i<pixels.Length;i+=4)if(pixels[i]>32)n++;
            return n;
        }
        static unsafe void Steady(double aspect){
            var f=new LunarDevice.Uniforms{aspect=(float)aspect};
            var positions=new double[MirrorLake.Count];
            float startX=0,startY=0,startZ=0,r=0,h=0;
            for(int k=0;k<=480;k++){
                f.phase=Math.Min(1,k/300f);f.seconds=k*.031f;f.fade=Math.Max(0,(k-300)/180f);
                MirrorLake.Pose(ref f);
                float* b=f.bodies;
                if(k==0){startX=b[0];startY=b[1];startZ=b[2];r=b[3];h=f.horizon;}
                Require(f.horizon==h && b[0]==startX && b[1]==startY && b[2]==startZ && b[3]==r && f.lens==.96f,"Anchor movement");
                for(int i=0;i<MirrorLake.Count;i++){
                    double x,y,radius;MirrorLake.Circle(i,aspect,f.phase,out x,out y,out radius);
                    Require(k==0 || Math.Abs(x)>=positions[i] && Math.Abs(x)-positions[i]<.00024,"Satellite jumped or reversed");
                    positions[i]=Math.Abs(x);
                    Require(y-radius>0 && y+radius<h,"Disc crosses water or top");
                }
            }
            Console.WriteLine("PASS 481 poses at "+aspect.ToString("F3")+" fixed main disc and horizon");
        }
        [STAThread]static int Main(string[] args){
            try{return Run(args);}catch(Exception e){Console.WriteLine(e.Message+" "+e.GetType().FullName);return 1;}
        }
        static int Run(string[] args){
            Panorama.ForceSoftware=Array.IndexOf(args,"--warp")>=0;
            Panorama.ForceVector=Array.IndexOf(args,"--vector")>=0;
            Panorama.Prepare(Magic.MirrorId);
            foreach(double a in new[]{.42,.563,1,1.3,16.0/9,2.37,3.15,4})Steady(a);
            for(int j=0;j<3;j++){
                int w=j==0?800:j==1?319:892,h=j==0?450:j==1?602:295;
                int clear=Opaque(Render(w,h,0,0,0)),pen=Opaque(Render(w,h,.237,.76,0));
                int full=Opaque(Render(w,h,.95,3.7,0)),end=Opaque(Render(w,h,1,5.4,1));
                Console.WriteLine("Alpha count "+clear+" "+pen+" "+full+" "+end);
                Require(clear==0 && end==0 && pen>0 && pen<w*h/2 && full>=w*h*.998,"Alpha progression");
                Console.WriteLine("PASS "+w+"x"+h+" opening stroke, full coverage, clear exit");
            }
            Require(Panorama.ForceVector?!Panorama.Ready:Panorama.Ready && (!Panorama.ForceSoftware || Panorama.Software),"Device selection");
            if(!Panorama.ForceVector){
                var mid=Render(720,405,1,5.2,.5);
                for(int k=3;k<mid.Length;k+=4)Require(Math.Abs(mid[k]-127.5)<2,"Uneven fade");
                Console.WriteLine("PASS no outward flash on release");
            }
            double[] pts={.105,.265,.421,.47,.522,.592,.628,.686,.735,.88,1,1.2};
            File.WriteAllBytes("tests/mirror-frames.png",Preview.Paint(1296,972,1,d=>{
                for(int i=0;i<pts.Length;i++){
                    double p=pts[i];
                    d.PushTransform(new TranslateTransform(i%3*432,i/3*243));
                    d.DrawRectangle(Ink.B("06101F"),null,new Rect(0,0,432,243));
                    Panorama.Draw(d,Magic.MirrorId,432,243,Math.Min(1,p),4.1*p,Math.Max(0,(p-1.1)*5));
                    d.Pop();
                }
            }));
            File.WriteAllBytes("tests/mirror-portrait.png",Preview.Paint(476,826,1,d=>Panorama.Draw(d,Magic.MirrorId,476,826,1,4,0)));
            File.WriteAllBytes("tests/mirror-wide.png",Preview.Paint(1344,440,1,d=>Panorama.Draw(d,Magic.MirrorId,1344,440,1,4,0)));
            Panorama.Shutdown();return 0;
        }
    }
}
