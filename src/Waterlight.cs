// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Windows;
using System.Windows.Media;
using P=System.Windows.Point;
using DC=System.Windows.Media.DrawingContext;

namespace YiShi {
    // Water is drawn as a separate foreground. The moon remains stationary in
    // the sky while the reflected path, mist and near waves move at depth.
    internal static class Waterlight {
        static double L(double x){return x<=0?0:x>=1?1:x;}
        static double G(double x,double a,double b){x=L((x-a)/(b-a));return x*x*(3-2*x);}
        static double Sq(double x){return x*x;}
        static double V(double x){return Math.Exp(-x*x);}
        static void Sliver(DC d,Brush fill,double x,double y,double rx,double ry,double angle){
            d.PushTransform(new TranslateTransform(x,y));
            if(angle!=0)d.PushTransform(new RotateTransform(angle));
            d.PushTransform(new ScaleTransform(rx,ry));
            Ink.Shape(d,"M-1,0 C-.56,-.38 -.2,-1 .26,-.65 Q.61,-.12 1,0 Q.24,.16 -.085,.65 C-.36,.97 -.76,.13 -1,0Z",fill,null);
            d.Pop();if(angle!=0)d.Pop();d.Pop();
        }
        internal static void Strike(DC d,double cx,double cy,double radius,double p,double t,double strength){
            double u=MoonTide.Sweep(p);
            double lit=G(u,.62,.746)*strength;
            if(lit<.001)return;
            double k=radius/118;
            d.PushTransform(new TranslateTransform(cx,cy+radius));
            d.PushTransform(new ScaleTransform(k,k));
            d.PushOpacity(lit);
            double surge=G(u,.72,1),point=Math.Cos(u*Math.PI*2)*-118;
            double slide=point*(1-surge);
            double spread=45+110*G(u,.70,1)+42*G(p,.785,.938);
            d.DrawEllipse(Ink.Radial(.5,.5,"C8C3EFFF","744FA9F9","2E337DDA","000D3566"),null,new P(slide,2),spread,11);
            d.DrawEllipse(Ink.Radial(.5,.5,"FFEBFFFF","C991E7FF","58478BF9","000565F1"),null,new P(slide,0),spread*.97,2.25);
            for(int j=0;j<11;j++){
                double a=j*.73+t*.936;
                double x=slide+Math.Sin(a+j*6.25)*spread*.38;
                double y=1+j*.93+Math.Cos(a*2.5)*.85;
                double wide=spread*(.07+.17*(.5+.5*Math.Sin(1.73*a)));
                Sliver(d,Ink.B(j%3==0?"E2D3FAFF":"BA74BCFF"),x,y,wide,.37+.33*V(j*.21),.34*Math.Sin(j*12));
            }
            d.Pop();d.Pop();d.Pop();
        }
        internal static void Horizon(DC d,double w,double h,double cx,double water,double r,double t,double p,double fade){
            double force=G(p,.72,.94);
            if(force<.001)return;
            double unit=r/332;
            d.PushOpacity(force);
            for(int j=0;j<6;j++){
                double u=(j+.46)/6.0,phase=j*4.7;
                double x=u*w+unit*(32*Math.Sin(phase+t*.79)+(2*u-1)*46*force);
                double y=water-unit*(12+20*Math.Sin(phase+.3*t)+7*Math.Sin(t*1.1+j));
                d.DrawEllipse(Ink.Radial(.5,.5,"79EBF7FF","40D9ECFF","0090B9FF"),null,
                    new P(x,y),w*(.18+.04*Math.Sin(phase)),unit*(14+6*Math.Cos(j+t*.73)));
            }
            double flare=V((p-.87)*12.7)+G(fade,.054,.19)*(1-G(fade,.22,.55));
            d.DrawEllipse(Ink.Radial(.5,.5,"EDFFFFFF","81D6F3FF","008CC6FF"),null,
                new P(cx,water-2*unit),r*(1.68+flare),unit*(7+17*flare));
            d.Pop();
        }
        // Perspective projection of four deep-water components. x,z are
        // horizontal positions in metres. Height and lateral displacement
        // share the phase, with angular speed given by sqrt(g * wave number).
        static readonly double[] wave={.89,1.34,2.98,5.45};
        static readonly double[] waveX={.78,-.51,.95,.33};
        static readonly double[] waveZ={-.626,-.86,.312,-.944};
        static readonly double[] amplitude={.071,.039,.019,.009};
        static readonly double[] omega={Math.Sqrt(9.81*.89),Math.Sqrt(9.81*1.34),Math.Sqrt(9.81*2.98),Math.Sqrt(9.81*5.45)};
        static P Project(double x,double z,double time,double lens,double cx,double horizon,double depth,double front,
                         out double shine){
            double xx=x,zz=z,hh=0,grad=0;
            for(int i=0;i<4;i++){
                double phase=(x*waveX[i]+z*waveZ[i])*wave[i]-omega[i]*time+i*4.724;
                double c=Math.Cos(phase)*amplitude[i];
                hh+=Math.Sin(phase)*amplitude[i];
                xx+=c*waveX[i];zz+=c*waveZ[i];grad+=c*wave[i]*waveZ[i];
            }
            double d=Math.Sqrt(x*x+(z-12.0)*(z-12.0));
            double pulse=(d-front);
            hh+=.078*Math.Exp(-pulse*pulse*.64)*Math.Cos(pulse*1.72);
            double k=lens/Math.Max(1,zz);
            double u=k*xx;
            shine=G(.06-grad+.30*V(u/(lens*.19)),.015,.29);
            return new P(cx+u,horizon+(1.215-hh)*k*depth);
        }
        static Geometry Mesh(P[] contour,double bottom){
            var geo=new StreamGeometry();
            using(var c=geo.Open()){
                c.BeginFigure(contour[0],true,true);c.PolyLineTo(contour,true,true);
                c.LineTo(new P(contour[contour.Length-1].X,bottom),true,false);
                c.LineTo(new P(contour[0].X,bottom),true,false);
            }
            geo.Freeze();return geo;
        }
        static Geometry Foam(P[] points,double[] intensity,double unit){
            var geo=new StreamGeometry();
            using(var c=geo.Open()){
                c.BeginFigure(points[0],true,true);
                c.PolyLineTo(points,true,true);
                for(int i=points.Length-1;i>=0;i--){
                    var q=points[i];q.Y+=unit*(.17+intensity[i]*1.47);c.LineTo(q,true,true);
                }
            }
            geo.Freeze();return geo;
        }
        internal static void Draw(DC d,double w,double h,double cx,double horizon,double radius,double t,double p,double fade){
            double lift=G(p,.757,.909);
            if(lift<=.001)return;
            double lens=radius*2.89;
            double span=h-horizon;
            if(span<=1)return;
            double unit=radius/332;
            double time=t*.55;
            double burst=G(p,.699,.986);
            double pressure=4.6+9*burst+1.82*t;
            d.PushOpacity(lift);
            var back=Ink.Fade(0,"CC081736","7B163761","245477B2","002B79A4","295982C3","8D0B2548","AD091934");
            var rim=Ink.Fade(0,"394789C3","B998BCEA","FFE8F3FF","FFFFFFFF","FFF9FCFF","A7B7D1F4","4B6D91CC");
            var shade=Ink.Fade(0,"110F294F","4D153663","A099C4F9","DDE8F2FF","8399BFEF","39153A74","260B1D54");
            const int N=196;
            var pts=new P[N+1];var gloss=new double[N+1];
            double depth=span/(unit*268);
            for(int j=0;j<9;j++){
                double near=(j+.32)/9;
                double z=1.215*lens*depth/(span*(.134+.91*near*near));
                double opacity=(.178+.36*near*near)*(.51+.49*G(near,.25,.92));
                for(int i=0;i<=N;i++){
                    double x=(i/(double)N-.5)*w*z/lens*1.08;
                    pts[i]=Project(x,z,time,lens,cx,horizon,depth,pressure,out gloss[i]);
                }
                d.PushOpacity(opacity);
                d.DrawGeometry(back,null,Mesh(pts,h+7));
                d.Pop();
                d.PushOpacity(.47+.36*near);
                d.DrawGeometry(rim,null,Foam(pts,gloss,unit*(.23+near*1.32)));
                d.Pop();
            }
            // The reflection widens towards the eye. Highlights travel on the
            // projected wave crests instead of being scattered in screen space.
            for(int j=0;j<78;j++){
                double a=j*.61803398875,frac=a-Math.Floor(a),near=(j+.5)/78;
                double z=1.215*lens*depth/(span*(.016+.952*near*near));
                double x=(frac-.5)*(.82+.72*near)*(1+.28*Math.Cos(j*3.1+time*1.47));
                double glint;P q=Project(x,z,time,lens,cx,horizon,depth,pressure,out glint);
                double wide=(4+25*glint+24*near)*unit*(.31+.76*near);
                double light=G(Math.Cos(3.1*time+j)*.12+glint,.11,.99);
                Sliver(d,light>.46?rim:shade,q.X,q.Y,wide,unit*(.34+1.3*near)*(.47+light),1.67*near*Math.Sin(a+t));
            }
            d.Pop();
        }
    }
}
