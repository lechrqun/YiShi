// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DC=System.Windows.Media.DrawingContext;
namespace YiShi {
    // A brush circle broken at the tip of a single upright sword.
    // Cache one procedural texture, and keep the blade itself as vector paths.
    internal static class Emblem {
        static double S(double x){x=x<0?0:x>1?1:x;return x*x*(3-2*x);}
        static double G(double x,double a,double b){return S((x-a)/(b-a));}
        static readonly double[] grain=Field();
        static double[] Field(){var rnd=new Random(3877);var a=new double[16384];for(int k=0;k<a.Length;k++)a[k]=2*rnd.NextDouble()-1;return a;}
        static double N(double x,double y){
            x+=8192;y+=8192;
            int a=(int)x,b=(int)y,i=(a&127)+128*(b&127);
            double h=S(x-a),k=S(y-b);
            double p=grain[i]*(1-h)+grain[(i+1)&16383]*h;i=(i+128)&16383;
            return p*(1-k)+k*(grain[i]*(1-h)+grain[(i+1)&16383]*h);
        }
        static double Ring(double x,double y){
            double r=Math.Sqrt(x*x+y*y);
            if(r<33 || r>112)return 0;
            double a=(Math.Atan2(y,x)+1.31)/(2*Math.PI);a-=Math.Floor(a);
            double bend=4*Math.Sin(a*7.5+1.6)+1.9*Math.Sin(a*13+.5);
            double f=N(x*.25,y*.19)+.42*N(x*1.02,y*1.4);
            double width=(14.4+6.6*Math.Sin(7.6*a-.33))*(.09+.91*G(a,1.08,.39));
            double z=(r-74-bend+.77*f-13*G(a,.81,1))/width;
            double h=N(z*23+.46*N(a*7,z*2.2),a*11)+.35*N(z*70,a*29)+.15*f;
            double cap=G(a+.014*h+.016*z+.005*f,.0,.025);
            double taper=G(a+.021*h+z*.033,.987,.842);
            double line=G(Math.Abs(z)+.085*f+.082*h,1.07,.885);
            double hair=G(h+.61*Math.Abs(z)+a*.7,.69,1.18);
            double off=G(Math.Abs(z),1.64,.7)*G(h,.46,.91);
            return cap*taper*Math.Max(off,line*(1-.95*hair));
        }
        static BitmapSource Texture(){
            const int n=640;
            byte[] data=new byte[n*n*4];
            for(int i=0;i<n;i++)for(int j=0;j<n;j++){
                double x=256.0*(j+.5)/n-128,y=256.0*(i+.5)/n-128;
                double alpha=Ring(x,y);
                int k=4*(i*n+j);
                byte v=(byte)(255*alpha+.5);
                data[k+3]=v;data[k+2]=v;data[k+1]=v;data[k]=v;
            }
            var b=BitmapSource.Create(n,n,96,96,PixelFormats.Pbgra32,null,data,n*4);b.Freeze();return b;
        }
        static readonly Lazy<BitmapSource> ring=new Lazy<BitmapSource>(()=>Texture());
        public static void Draw(DC d,double x,double y,double diameter){
            d.PushTransform(new TranslateTransform(x,y));d.PushTransform(new ScaleTransform(diameter/256,diameter/256));
            var panel=Ink.Fade(1.15,"25282B","141619","08090B");
            var light=Ink.B("F7F7F5");var dark=Ink.B("0C0E10");var outline=Ink.Pen("62989996",2.2);
            Ink.Rounded(d,new Rect(-123,-123,246,246),54,panel,outline);
            d.DrawImage(ring.Value,new Rect(-123,-119,246,246));
            Ink.Shape(d,"M0,-107 L10,-69 10,26 Q24,28 40,12 Q35,34 7,41 L6,76 12,87 0,102 -12,87 -6,76 -7,41 Q-35,34 -40,12 Q-24,28 -10,26 L-10,-69 Z",light,Ink.Pen(dark,5.2));
            Ink.Shape(d,"M0,-90 L0,31 5.06,17 5.06,-67 Z",dark,null);
            Ink.Dot(d,dark,0,88,3.1);
            d.Pop();d.Pop();
        }
    }
}
