// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using P=System.Windows.Point;
using DC=System.Windows.Media.DrawingContext;

namespace YiShi {
    // One continuous shot from the ink circle to the river. We paint the
    // same gorge, waterline, boat and traveller even inside the first stroke.
    internal sealed partial class RiverScroll {
        const double Tau=2*Math.PI;
        const double Radius=.236;
        static readonly Lazy<RiverScroll> set=new Lazy<RiverScroll>(()=>new RiverScroll());
        static int requested;
        readonly BitmapSource valley,guest;
        readonly double[] fog=new double[256*256];
        static double L(double x){return x<=0?0:x>=1?1:x;}
        static double G(double x,double a,double b){x=L((x-a)/(b-a));return x*x*(3-2*x);}
        static double Mix(double a,double b,double x){return a+(b-a)*x;}
        public static void Prepare(){var ready=set.Value;}
        static readonly Lazy<BitmapSource> boatStamp=new Lazy<BitmapSource>(delegate{
            // Boat and wood fibres do not change. Rasterise their vector paths
            // once at 2x the largest common 1440p on-screen size.
            const double k=.78;
            var picture=new DrawingVisual();
            using(var dc=picture.RenderOpen()){
                dc.PushTransform(new ScaleTransform(k,k));
                dc.PushTransform(new TranslateTransform(1500,267));
                Skiff(dc);dc.Pop();dc.Pop();
            }
            var bitmap=new RenderTargetBitmap(2122,364,96,96,PixelFormats.Pbgra32);
            bitmap.Render(picture);bitmap.Freeze();return bitmap;
        });
        static void PrepareBoat(){var ready=boatStamp.Value;}
        public static void Preload(){
            if(System.Threading.Interlocked.Exchange(ref requested,1)==0){
                Task.Run((Action)Prepare);
                if(Application.Current!=null)Application.Current.Dispatcher.BeginInvoke(
                    System.Windows.Threading.DispatcherPriority.ContextIdle,(Action)PrepareBoat);
            }
        }
        static BitmapSource Load(string name){
            using(var stream=ResourceStore.Art("YiShi."+name+".png")){
                var raw=BitmapDecoder.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                var image=new FormatConvertedBitmap(raw.Frames[0],PixelFormats.Pbgra32,null,0);
                image.Freeze();return image;
            }
        }
        RiverScroll(){
            valley=Load("RiverScroll");guest=Load("Traveller");
            Random random=new Random(7727);
            for(int i=0;i<fog.Length;i++)fog[i]=random.NextDouble()*2-1;
            PrepareWater();Xuan.Prepare(Xuan.Kind.Moon);
        }
        double Noise(double x,double y){
            x+=32768;y+=32768;
            int ix=(int)x,iy=(int)y;
            double u=G(x-ix,0,1),v=G(y-iy,0,1);
            int a=(ix&255)+((iy&255)<<8),b=(a&65280)|((a+1)&255);
            return Mix(Mix(fog[a],fog[b],u),Mix(fog[(a+256)&65535],fog[(b+256)&65535],u),v);
        }
        // The nib leaves pigment in front of the moving lens. First the wet
        // fibres meet inside the circle. The second pass follows the slant of
        // the wind, so the corners fill on different beats.
        int mw,mh;
        double ratio;
        float[] incoming,outgoing;
        WriteableBitmap reveal;
        void Wet(double w,double h){
            if(reveal!=null && Math.Abs(w/h-ratio)<.0001)return;
            ratio=w/h;
            mw=(int)Math.Round(Win.Limit(Math.Sqrt(354800*ratio),360,1160));
            mh=(int)Math.Round(Win.Limit(Math.Sqrt(354800/ratio),332,1160));
            double side=Math.Min(w,h),diag=Math.Sqrt(w*w+h*h)/(2*side);
            int cols=mw,rows=mh;
            incoming=new float[mw*mh];outgoing=new float[mw*mh];
            var mask=incoming;var exit=outgoing;
            Parallel.For(0,rows,new ParallelOptions{MaxDegreeOfParallelism=4},j=>{
                for(int i=0;i<cols;i++){
                    int at=j*cols+i;
                    double x=(i+.5-cols*.5)*w/(side*cols),y=(j+.5-rows*.5)*h/(side*rows);
                    double r=Math.Sqrt(x*x+y*y);
                    double u=(Math.Atan2(y,x)+Math.PI)/Tau;
                    double a=Noise(x*6.13+12,y*7.8-11),b=Noise(x*17.6,y*18.2);
                    double v=y+.206*x+.045*Math.Sin(4*x)+a*.011;
                    double grain=Noise(x*294+21,y*345);
                    double strands=Noise(x*4.35+31,v*41.4)+.55*Noise(x*8.1,v*114.6+19)+
                                     .38*Noise(x*24.7,v*340.4-39)+grain*.19;
                    double bleed=.43*a+.235*b+.35*strands+.09*grain;
                    double edge=r/Radius+.068*bleed;
                    double slope=G(edge,.89,1.214);
                    double start=Math.Sqrt((x+Radius)*(x+Radius)+y*y);
                    double meet=Math.Min(start*1.24,.559*u+1.27*Math.Abs(r-Radius));
                    double first=.061+.898*meet+.048*bleed;
                    first+=.061*G(y,-.08,.18);
                    double dist=(r-Radius)/(diag-Radius);
                    double grow=L(dist+.096*bleed-.049*Math.Sin(7.4*x-5*y)-.103*x/diag);
                    double late=.622+.294*Math.Pow(grow,.76)+.049*bleed;
                    mask[at]=(float)Mix(Math.Max(.05,Math.Min(.57,first)),late,slope);
                    double finish=Math.Sqrt(x*x*.65+v*v)*.95/diag+.147*bleed+.061*x/diag;
                    exit[at]=(float)(.122+.732*L(finish));
                }
            });
            reveal=new WriteableBitmap(mw,mh,96,96,PixelFormats.Pbgra32,null);
        }
        unsafe Brush Mask(double w,double h,double p,double fade){
            Wet(w,h);
            reveal.Lock();
            try{
                int* pixels=(int*)reveal.BackBuffer;
                int n=mw*mh;
                fixed(float* show=incoming,clear=outgoing){
                    for(int i=0;i<n;i++){
                        double v=G(p-show[i],-.037,.051);
                        if(fade>.001)v*=G(clear[i]-fade,-.132,.114);
                        int alpha=(int)(.5+255*v);
                        pixels[i]=alpha*0x01010101;
                    }
                }
                reveal.AddDirtyRect(new Int32Rect(0,0,mw,mh));
            }finally{reveal.Unlock();}
            BitmapSource ink=reveal;
#if DEV
            if(Xuan.Snapshot)ink=reveal.Clone();
#endif
            return new ImageBrush(ink){Stretch=Stretch.Fill,ViewportUnits=BrushMappingMode.Absolute,Viewport=new Rect(0,0,w,h)};
        }
        static void Rim(DC d,double w,double h,double p,double t,double k){
            double vanish=G(p,.598,.811);
            if(vanish>=1)return;
            double u=Win.Limit((p-.015)/.558,0,1),s=k*Radius/133;
            d.PushTransform(new TranslateTransform(w*.5,h*.5));
            d.PushTransform(new ScaleTransform(s,s));
            double a=u*Tau;
            double r=133+4.2*Math.Sin(a+.79)+2.33*Math.Sin(a*3-.23)+.91*Math.Cos(a*6);
            double stroke=Math.Min(1,p*1.466);
            Xuan.Draw(d,Xuan.Kind.Moon,stroke,vanish,false);
            double alpha=G(p,0,.086)*(1-G(p,.544,.644));
            if(alpha>0){
                d.PushOpacity(alpha);
                d.PushTransform(new RotateTransform(u*360));
                d.PushTransform(new TranslateTransform(-r,0));
                d.PushTransform(new ScaleTransform(1-.52*G(u,.09,.96),1));
                // A sharp, slightly split tip on a loaded brush.
                Ink.Shape(d,"M-10,12 Q-9,-1 -4,-5 L-3,-1 Q0,-6 3,-20 Q6,-13 4,-7 L10,-13 Q8,2 5,10 Z",Ink.Fade(1.57,"030708","0D0F10","00111314"),null);
                Ink.Shape(d,"M-4,9 Q-2,-8 7,-28 L-1,9 Z M5,2 L15,-35 8,-1 Z",Ink.B("80101618"),null);
                d.Pop();d.Pop();d.Pop();d.Pop();
            }
            d.Pop();d.Pop();
        }

        void Paint(DC d,double w,double h,double p,double time,double fade){
            if(p<=0 || fade>=1 || w<=0 || h<=0)return;
            var canvas=new Rect(0,0,w,h);
            double side=Math.Min(w,h),q=G(p,.526,.905);
            double rush=G(p,.559,.883),settle=G(p,.80,1);
            double lens=G(p,.49,.848);
            double height=Mix(.604*side,h*1.055,lens)*(1+.009*Math.Sin(time*.77));
            double width=height*valley.PixelWidth/valley.PixelHeight;
            double moonX=w*.5-q*.008*side,moonY=Mix(h*.5-.019*side,h*.421,lens);
            var frame=new Rect(moonX-.48923*width,moonY-.421*height,width,height);
            d.PushClip(new RectangleGeometry(canvas));
            if(p>.018){
                bool wet=p<.999 || fade>0;
                if(wet)d.PushOpacityMask(Mask(w,h,p,fade));
                // A painted sky behind the action. On panoramic monitors the
                // dark outer banks continue into the wings. Never stretch the moon.
                if(frame.Left>0 || frame.Right<w || frame.Top>0 || frame.Bottom<h){
                    // Overscan through the left and right banks separately. Only
                    // the central lens sees the disk, even on a 32:9 desktop.
                    d.DrawRectangle(Ink.B("121B21"),null,canvas);
                    double wide=Math.Max(w*1.924,2.16*width),high=wide*valley.PixelHeight/valley.PixelWidth;
                    double top=h*.694-high*.686;
                    double across=Math.Max(0,(w-width)/w);
                    d.PushOpacity(.688);
                    d.PushClip(new RectangleGeometry(new Rect(0,0,moonX,h)));
                    d.DrawImage(valley,new Rect(-wide*.031,top,wide,high));d.Pop();
                    d.PushClip(new RectangleGeometry(new Rect(moonX,0,w-moonX,h)));
                    d.DrawImage(valley,new Rect(w-wide*.972,top-.024*high,wide,high));d.Pop();
                    d.Pop();
                    double wing=width*Math.Min(.164,.027+across*.52);
                    var mask=new LinearGradientBrush{StartPoint=new P(frame.Left,0),EndPoint=new P(frame.Right,0),MappingMode=BrushMappingMode.Absolute};
                    mask.GradientStops.Add(new GradientStop(Colors.Transparent,0));
                    mask.GradientStops.Add(new GradientStop(Colors.White,wing/width));
                    mask.GradientStops.Add(new GradientStop(Colors.White,1-wing/width));
                    mask.GradientStops.Add(new GradientStop(Colors.Transparent,1));
                    d.PushOpacityMask(mask);
                    d.DrawImage(valley,frame);d.Pop();
                    double shade=G(across,.01,.33);
                    d.PushOpacity(shade);
                    d.DrawRectangle(Ink.Fade(.075,"DD070D11","570D1518","00152227"),null,new Rect(0,0,Math.Max(1,frame.Left+width*.251),h));
                    double from=frame.Right-width*.207;
                    d.DrawRectangle(Ink.Fade(-.12,"00152227","280D1517","AC070D11"),null,new Rect(from,0,Math.Max(1,w-from),h));
                    d.Pop();
                }else d.DrawImage(valley,frame);
                d.PushTransform(new TranslateTransform(moonX,moonY));
                d.PushTransform(new ScaleTransform(height/941,height/941));
                Atmosphere(d,time,rush);
                d.Pop();d.Pop();

                double heave=Math.Sin(2.62*time)+.33*Math.Cos(4.21*time+.3);
                double bob=.0033*heave-.012*Math.Sin(Math.PI*G(p,.616,.929));
                double x=w*.5+side*(.006+.005*Math.Cos(time*.97)+.015*q);
                double y=Mix(h*.5+.181*side,.784*h,q)+bob*side;
                double tall=Mix(.223*side,Math.Min(.427*h,.678*w),rush)*(1+.027*settle+.006*Math.Sin(.99*time));
                d.PushTransform(new TranslateTransform(x,y));
                d.PushTransform(new ScaleTransform(tall/1015,tall/1015));
                double lean=.406*Math.Cos(2.56*time)+1.33*Math.Sin(Math.PI*G(p,.62,.958));
                Wake(d,time,rush,heave);
                d.PushTransform(new RotateTransform(lean));
                d.DrawImage(boatStamp.Value,new Rect(-1500,-267,2122/.78,364/.78));
                d.PushTransform(new TranslateTransform(-876,-1015));
                Strands(d,time,rush,false);
                d.DrawImage(guest,new Rect(0,0,1536,1024));
                Strands(d,time,rush,true);
                Edge(d,p,time);
                d.Pop();d.Pop();
                if(p>.316)Foam(d,time,rush);
                d.Pop();d.Pop();
                if(wet)d.Pop();
            }
            Rim(d,w,h,p,time,side*(1+.843*G(p,.566,.84)));
            d.Pop();
        }
        internal static void Stage(DC d,double w,double h,double p,double t,double fade){
            if(p>0 && fade<1)set.Value.Paint(d,w,h,p,t,fade);
        }
        internal static void Draw(DC d,double x,double y,double scale,double p,double t,double fade){
            if(p<=0 || fade>=1 || scale<=0)return;
            double n=scale*360;
            d.PushTransform(new TranslateTransform(x-n/2,y-n/2));
            Stage(d,n,n,p,t,fade);
            d.Pop();
        }
    }
}
