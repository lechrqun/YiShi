// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Windows;
using System.Windows.Media;
using DC=System.Windows.Media.DrawingContext;

namespace YiShi {
    // Compose in units of screen height. Invert the stereographic projection
    // once per frame, so both the ray-traced view and the vector fallback
    // keep the same horizon, moon positions and proportions on every screen.
    internal static class MirrorLake {
        internal const int Count=11;
        internal const double Lens=.96, Eye=1.07;
        // offset, altitude above water, apparent radius, depth, outward travel
        static readonly double[,] orbs={
            { 0,   .402,.244,26.2,0},
            {-.665,.198,.128,11.3,.021},
            { .604,.172,.088,14.6,.015},
            {-.464,.407,.057,20.7,.009},
            { .708,.432,.076,22.9,.009},
            {-.332,.058,.045,16.2,.007},
            { .364,.075,.050,18.4,.007},
            { .145,.045,.016,20.5,.003},
            {-.121,.021,.012,23.7,.002},
            {-1.047,.515,.089,28.6,.013},
            {1.115,.308,.132,29.5,.012}
        };
        static double S(double u){u=Win.Limit(u,0,1);return u*u*(3-2*u);}
        internal static double Water(double aspect){return .5+.202*Math.Min(1,aspect/1.2);}
        internal static void Circle(int i,double aspect,double phase,out double x,out double y,out double r){
            double wide=Math.Min(1,aspect/1.7);
            double k=Math.Min(1,aspect/1.48);
            double travel=S((phase-.514)/.486);
            x=(orbs[i,0]-Math.Sign(orbs[i,0])*orbs[i,4]*(1-travel))*wide;
            r=orbs[i,2]*k;
            y=Water(aspect)-orbs[i,1]*Math.Sqrt(k);
        }
        internal static unsafe void Pose(ref LunarDevice.Uniforms f){
            f.horizon=(float)Water(f.aspect);
            f.lens=(float)Lens;
            fixed(float* b=f.bodies){
                for(int i=0;i<Count;i++){
                    double x,y,r;Circle(i,f.aspect,f.phase,out x,out y,out r);
                    if(i==0){f.cy=(float)y;f.radius=(float)r;}
                    x/=Lens;y=(f.horizon-y)/Lens;r/=Lens;
                    double d=orbs[i,3];
                    b[i*4]=(float)(x*d);b[i*4+1]=(float)(Eye+y*d);
                    b[i*4+2]=(float)((1-(x*x+y*y-r*r)*.25)*d);
                    b[i*4+3]=(float)(r*d);
                }
            }
        }
        internal static void Fallback(DC d,double w,double h,double p,double t,double fade){
            double x=w*.5,ratio=w/h,sea=h*Water(ratio);
            double k=S((p-.458)/.359);
            double radius=.275*Math.Min(w,h);
            d.PushClip(new RectangleGeometry(new Rect(0,0,w,h)));
            d.PushOpacity(1-S(fade));
            if(k>0){
                d.PushOpacity(k);
                d.DrawRectangle(Ink.Fade(Math.PI*.5,"020914","0F213B","254667"),null,new Rect(0,0,w,h));
                d.DrawRectangle(Ink.Fade(Math.PI*.5,"18416B","071728","010B18"),null,new Rect(0,sea,w,h-sea));
                for(int i=Count-1;i>=0;i--){
                    double ax,ay,r;
                    Circle(i,ratio,p,out ax,out ay,out r);
                    ax=ax*h+x;ay*=h;r*=h;
                    if(ax+r*2<0 || ax-r*2>w)continue;
                    Ink.Dot(d,Ink.Radial(.5,.5,"96C9E9FF","56A9DBFF","002B8FD4"),ax,ay,r*1.66);
                    var fill=i==0?Ink.Radial(.3,.26,"7AABCD","E8F6FD","BCDEF7","F5FFFF"):
                        Ink.Radial(ax>x?.78:.22,.78,"071833","164669","B9E9FF","FAFFFF");
                    Ink.Dot(d,fill,ax,ay,r);
                    d.PushOpacity(.28);
                    Ink.Dot(d,fill,ax,2*sea-ay,r);d.Pop();
                }
                Waterlight.Horizon(d,w,h,x,sea,radius,t*.42,1,0);
                Waterlight.Draw(d,w,h,x,sea,radius,t*.42,1,0);
                d.Pop();
            }
            MirrorStroke.Stroke(d,x,.5*h,radius,p/MirrorStroke.Stage,t,S((p-.518)/.198));
            d.Pop();d.Pop();
        }
    }
}
