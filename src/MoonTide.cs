// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using P=System.Windows.Point;
using DC=System.Windows.Media.DrawingContext;

namespace YiShi {
    internal static class MoonTide {
#if DEV
        internal static bool Snapshot=true;
#endif
        internal const double R=118, End=.785, Stage=.592;
        const double Tau=2*Math.PI, Start=.065;
        static readonly Lazy<BitmapSource> ink=new Lazy<BitmapSource>(Wet);
        static readonly Lazy<BitmapSource> grove=new Lazy<BitmapSource>(()=>Map("MoonGrove.png"));
        internal static BitmapSource Grove {get{return grove.Value;}}
        internal static void Prepare(){Panorama.Prepare(Magic.MoonId);}
        static double L(double x){return x<=0?0:x>=1?1:x;}
        static double G(double x,double a,double b){x=L((x-a)/(b-a));return x*x*(3-2*x);}
        internal static double Sweep(double p){
            if(p>=End)return 1;
            double v=L((p-Start)/(End-Start));
            return L(v-.034*Math.Sin(Tau*v));
        }
        static BitmapSource Map(string name){
            using(var src=ResourceStore.Art("YiShi."+name)){
                var img=BitmapFrame.Create(src,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                img.Freeze();return img;
            }
        }
        static BitmapSource Wet(){
            var brush=new FormatConvertedBitmap(Map("MoonBrush.png"),PixelFormats.Gray8,null,0);
            int w=brush.PixelWidth,h=brush.PixelHeight;
            byte[] mask=new byte[w*h];brush.CopyPixels(mask,w,0);
            byte[] pixels=new byte[4*w*h];
            for(int i=0;i<mask.Length;i++){
                int a=Math.Max(0,Math.Min(255,(247-mask[i])*116/100));
                pixels[i*4]=(byte)(29*a/255);pixels[i*4+1]=(byte)(16*a/255);
                pixels[i*4+2]=(byte)(6*a/255);pixels[i*4+3]=(byte)a;
            }
            var bmp=BitmapSource.Create(w,h,96,96,PixelFormats.Pbgra32,null,pixels,w*4);
            bmp.Freeze();return bmp;
        }
        static P Polar(double turn,double r){
            double a=turn*Tau;
            return new P(-Math.Sin(a)*r,-Math.Cos(a)*r);
        }
        static Geometry Sector(double turn,double radius){
            var shape=new StreamGeometry();
            using(var c=shape.Open()){
                c.BeginFigure(new P(),true,true);
                c.LineTo(new P(0,-radius),true,false);
                c.ArcTo(Polar(turn,radius),new Size(radius,radius),0,turn>.5,SweepDirection.Counterclockwise,true,false);
            }
            shape.Freeze();return shape;
        }
        internal static void Stroke(DC d,double x,double y,double radius,double p,double t,double fade){
            if(p<=0 || fade>=1 || radius<=0)return;
            double u=Sweep(p);
            d.PushTransform(new TranslateTransform(x,y));
            d.PushTransform(new ScaleTransform(radius/R,radius/R));
            d.PushOpacity(1-L(fade));
            if(u>0){
                if(u<1)d.PushClip(Sector(u,R*2));
                double h=R/.776;
                d.DrawImage(ink.Value,new Rect(-h,-h,h*2,h*2));
                if(u<1)d.Pop();
            }
            var front=Polar(u,R);
            d.PushTransform(new TranslateTransform(front.X,front.Y));
            d.PushTransform(new RotateTransform(-u*360));
            d.PushOpacity(G(p,0,.06)*(1-G(p,End,.936)));
            d.DrawEllipse(Ink.Radial(.5,.5,"C5CDF5FF","554499D5","00061128"),null,new P(7,1),38,13);
            Ink.Shape(d,"M-17,1 Q13,-9 57,14 Q32,2 5,1 L-17,1Z",Ink.Fade(0,"FFFFFFFF","D28BE7FF","005195D6"),null);
            Ink.Shape(d,"M-19,1 Q8,-6 58,15 Q17,-4 -19,1Z",Brushes.White,null);
            d.Pop();d.Pop();d.Pop();
            d.Pop();d.Pop();d.Pop();
        }
        internal static void Draw(DC d,double x,double y,double scale,double p,double t,double fade){
            if(p<=0 || fade>=1)return;
            if(p>End)Panorama.Disc(d,x,y,scale*R,p,t,fade);
            Stroke(d,x,y,scale*R,p,t,fade);
        }
    }
}
