// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Windows;
using System.Windows.Media;
using P=System.Windows.Point;
using DC=System.Windows.Media.DrawingContext;

namespace YiShi {
    // A single cut. Distance is measured in turns from the nine o'clock
    // contact. The leading edge is shared by the blade, wake and moon.
    internal static class MirrorStroke {
        internal const double R=118, End=.785, Stage=.592;
        const double Tau=2*Math.PI, Start=.065;
        static double L(double x){return x<=0?0:x>=1?1:x;}
        static double G(double x,double a,double b){x=L((x-a)/(b-a));return x*x*(3-2*x);}
        static double Sq(double v){return v*v;}
        internal static double Sweep(double p){
            if(p>=End)return 1;
            double v=L((p-Start)/(End-Start));
            // Slower as the blade lifts, release into a fast downstroke.
            return v*(.53+v*(1.22-.75*v))+.017*Math.Sin(Tau*v)*Math.Sin(Math.PI*v);
        }
        static P Polar(double turn,double r){
            double a=turn*Tau;
            return new P(-Math.Cos(a)*r,-Math.Sin(a)*r);
        }
        static Geometry Sector(double turn,double radius){
            var shape=new StreamGeometry();
            using(var c=shape.Open()){
                c.BeginFigure(new P(),true,true);
                c.LineTo(new P(-radius,0),true,false);
                c.ArcTo(Polar(turn,radius),new Size(radius,radius),0,turn>.5,SweepDirection.Clockwise,true,false);
            }
            shape.Freeze();return shape;
        }
        static Brush Corona(){
            var g=new RadialGradientBrush();
            string[] colors={"00102655","04102A5F","1D0A1F4F","49164593","85296AF3","AD51CCFF",
                "F2DFFFFF","9868C9FF","600E61D9","30093177","0000184B"};
            double[] stops={0,.40,.571,.652,.692,.708,.715,.725,.744,.786,1};
            for(int i=0;i<colors.Length;i++)g.GradientStops.Add(new GradientStop(Ink.C(colors[i]),stops[i]));
            g.Freeze();return g;
        }
        static readonly Brush shine=Corona();
        // Each ribbon has an outer cutting edge and an independently tapered
        // inner edge. The channels narrow into hairlines, not loose particles.
        static void Ribbon(DC d,Brush fill,double from,double until,double radius,double drift,double bow,
                           double wide,double phase,double curl,double bias){
            double length=until-from;if(length<.0015)return;
            int steps=Math.Max(9,(int)(length*244));
            var shape=new StreamGeometry();
            using(var c=shape.Open()){
                for(int i=0;i<=steps;i++){
                    double v=i/(double)steps,turn=from+length*v;
                    double core=Band(v,turn,radius,drift,bow,phase,curl);
                    double taper=Taper(v,bias,phase,turn)*wide;
                    P p=Polar(turn,core+taper*.48);
                    if(i==0)c.BeginFigure(p,true,true);else c.LineTo(p,true,true);
                }
                for(int i=steps-1;i>=1;i--){
                    double v=i/(double)steps,turn=from+length*v;
                    double core=Band(v,turn,radius,drift,bow,phase,curl);
                    double taper=Taper(v,bias,phase,turn)*wide;
                    c.LineTo(Polar(turn,core-taper*.52),true,true);
                }
            }
            shape.Freeze();d.DrawGeometry(fill,null,shape);
        }
        static double Taper(double v,double bias,double phase,double turn){
            double envelope=4*v*(1-v);
            return envelope*(1+(2*v-1)*bias)*(.91+.062*Math.Sin(32*turn+phase)+.028*Math.Cos(73*turn+phase));
        }
        static double Band(double v,double turn,double radius,double drift,double bow,double phase,double curl){
            return radius+(1-v)*drift+v*(1-v)*4*(bow+curl*(.73*Math.Sin(turn*25+phase)+.23*Math.Sin(55*turn+phase)+.1*Math.Cos(turn*89-phase)));
        }
        static void Glare(DC d,double x,double y,double span,double tilt,double light){
            if(light<.002)return;
            d.PushOpacity(L(light));d.PushTransform(new TranslateTransform(x,y));
            d.PushTransform(new RotateTransform(tilt));d.PushTransform(new ScaleTransform(span,span));
            d.DrawEllipse(Ink.Radial(.5,.5,"FFC9FCFF","9A9DFAFF","354CACFF","000755FF"),null,new P(),32,25);
            d.DrawEllipse(Ink.Radial(.5,.5,"FFFFFFFF","BDE8FCFF","0072E8FF"),null,new P(),53,2.4);
            Ink.Shape(d,"M-61,0 C-9,-.43 -2,-.69 -.4,-19 C1.2,-.7 1.8,-.45 43,0 C2.6,.5 .9,1.1 .1,16 Q-.94,.61 -61,0Z",Brushes.White,null);
            d.Pop();d.Pop();d.Pop();d.Pop();
        }
        static void Wake(DC d,double u,double t){
            if(u<=.0001)return;
            if(u<.9999)d.PushClip(Sector(u,200));
            Ink.Dot(d,shine,0,0,165);
            if(u<.9999)d.Pop();
            // Variations in pressure survive behind the leading edge.
            double upper=Math.Min(1,u);
            Ribbon(d,Ink.B("DB10428F"),0,upper,R-.25,0,-1.9,8.4,.86,1.8,.14);
            Ribbon(d,Ink.B("D034A2F4"),0,upper,R+.11,0,-1.4,5.3,.52,1.46,.16);
            Ribbon(d,Ink.B("F5B0F5FF"),0,upper,R+.15,0,-.49,2.8,1.1,.86,-.21);
            // The contour itself is not the dominant stroke.
            if(upper>.003)Ink.Arc(d,Ink.Pen("FFF1FFFF",1.19),R,180,Math.Min(359.98,upper*360));
            for(int i=0;i<12;i++){
                double a=(i%4)*.233+(i/4)*.051+.007*Math.Sin(i*33.3);
                double b=a+.066+.173*(.5+.5*Math.Cos(i*7.6));
                if(a>=u)continue;
                double dir=i%3==0?-1:1;
                double v=Math.Min(b,u),q=G(v-a,0,.068);
                Ribbon(d,Ink.B(i%3==0?"B593D9FF":i%3==1?"8968B9FF":"CFD3F7FF"),
                    a,v,R+dir*(2+1.8*Math.Sin(t*1.4+i)),dir*(2.6+i%4*1.24),
                    dir*(-2.3+1.3*Math.Cos(i+t)) ,(.55+.38*(i%3))*q,i*3,.8,.3);
            }
        }
        static void Edge(DC d,double p,double u,double t){
            double lift=G(p,0,Start),join=G(p,.733,.84),travel=1-G(p,End,.867);
            if(travel<.001)return;
            double force=lift*(.69+.42*G(u,.09,.42)+.14*Math.Sin(u*Tau*2.0+.58));
            // The point first comes up from below the left-hand tangent.
            double v=u-.107*(1-lift);
            d.PushOpacity(travel*G(p,0,.046));
            var tip=Polar(v,R);
            double tail=.04+.384*force;
            double a=v-tail;
            d.PushTransform(new RotateTransform(v*360));
            d.PushTransform(new TranslateTransform(-R,0));
            d.PushTransform(new RotateTransform(13));
            d.DrawEllipse(Ink.Radial(.5,.5,"D889F8FF","9727A6FF","3D185FFA","000C4FCD"),null,new P(4,21),29,68);
            d.Pop();d.Pop();d.Pop();
            double flick=t*3.3,sw=Math.Sin(flick+u*Tau);
            // The back of the blade separates into a deep indigo undertow,
            // an icy facet and a razor edge. All strata converge at one tip.
            Ribbon(d,Ink.B("62124CB9"),a-.04,v,R,19.1,8.7+3*sw,26*force,flick,3.8,.84);
            Ribbon(d,Ink.B("93064EBE"),a+.06,v,R,-28,-6.5+4*sw,21.5*force,.3+flick,3.7,.77);
            Ribbon(d,Ink.B("952588E9"),a+.023,v,R,4,6.5,13.2*force,2+flick,1.95,.9);
            Ribbon(d,Ink.B("BF1A6CF6"),a+.079,v,R,-11,-2.3,13.7*force,1.69+flick,1.65,1);
            Ribbon(d,Ink.B("CE61CCFF"),a+.027,v,R,7,2.9,9.35*force,.74+flick,.86,.93);
            Ribbon(d,Ink.B("E346C0FC"),a+.052,v,R,-9,-1.6,8.7*force,flick,.54,.98);
            Ribbon(d,Ink.B("FDB9F3FF"),a+.071,v,R,4.1,1.1,7.3*force,flick,.5,.92);
            Ribbon(d,Brushes.White,a+.107,v,R,1.2,1.1,5.7*force,.5+flick,.23,1);
            Ribbon(d,Ink.B("FFEDFFFF"),a+.057,v,R,.41,-2.3,1.4*force,2+flick,.87,.73);
            for(int i=0;i<12;i++){
                double side=i%2==0?1:-1;
                double speed=.5+.5*Math.Cos(i*21.2);
                double from=v-tail*(.39+.73*speed);
                double to=v-(.009+.0087*(i%8));
                double slip=side*(8+17.6*speed+5.4*Math.Cos(flick+i*3.74));
                Ribbon(d,Ink.B(i%4==0?"D1F1FFFF":i%4==1?"C396DBFF":i%4==2?"B74EA2FF":"8099D8FF"),
                    from,to,R+side*(1+i%4)*1.14,slip,side*(-6.2+2.9*sw+1.8*Math.Sin(flick+3*i)),
                    (.48+.96*speed)*force,i+flick*.7,1.04,.44);
            }
            // This point is cut along the tangent, not centred on a round
            // cursor. Several long, foreshortened facets trail it.
            d.PushTransform(new TranslateTransform(tip.X,tip.Y));
            d.PushTransform(new RotateTransform(v*360));
            d.PushTransform(new ScaleTransform(.7+.28*force,.67+.39*force));
            Ink.Shape(d,"M0,-5.7 C-5.5,15 -4,33 8.2,53 Q4,40 9,39 C3.1,25 3.6,9 0,-5.7Z",Ink.Fade(1.43,"FCFFFFFF","EA8BE9FF","001049D9"),null);
            Ink.Shape(d,"M0,-6 Q-3.5,18 8.7,48 C5.5,31 8,33 5.2,17 Z",Ink.Fade(1.44,"FFFFFFFF","FFF3FFFF","00A6EEFF"),null);
            Ink.Shape(d,"M0,-5.7 Q-6.6,15 2.3,41 Q-3,20 0,-5.7 Z M1,-2 Q12,23 11,30 L8.9,27 Q4.6,10 1,-2Z",Ink.B("EAEEFFFF"),null);
            d.Pop();d.Pop();d.Pop();
            Glare(d,tip.X,tip.Y,.54+.29*join,360*v-16,1);
            d.Pop();
        }
        static void Contact(DC d,double p,double t){
            double beat=G(p,.755,.793)*(1-G(p,.799,.962));
            Glare(d,-R,0,.55+1.34*beat,-10,beat);
            if(beat<.001)return;
            d.PushOpacity(beat);
            double extent=G(p,.776,.995);
            for(int i=0;i<5;i++){
                double direction=i%2==0?-1:1;
                double path=.078+(.104+i*.018)*extent;
                double start=direction<0?1-path:0,end=direction<0?1:path;
                double gap=3+(42+i*6)*extent;
                Ribbon(d,Ink.B(i==0?"ECFFFFFF":i==3?"9DD6FBFF":"8B63ACFF"),
                    start,end,R+gap*.46,gap*.57,-gap*.106,1.1+.45*(i%3),i+t,1.2,.16);
            }
            d.Pop();
        }
        internal static void Stroke(DC d,double x,double y,double radius,double p,double t,double fade){
            if(p<=0 || fade>=1 || radius<=0)return;
            double u=Sweep(p);
            d.PushTransform(new TranslateTransform(x,y));
            d.PushTransform(new ScaleTransform(radius/R,radius/R));
            d.PushOpacity(1-L(fade));
            double born=G(p,.08,.40);
            if(born>0){
                d.PushOpacity(born*(1-G(p,End,.915)));
                Ink.Dot(d,Ink.Radial(.5,.5,"A6091936","A307204A","81041C41","2A051E53","00051B40"),0,0,167);
                d.Pop();
            }
            Wake(d,u,t);Edge(d,p,u,t);Contact(d,p,t);
            d.Pop();d.Pop();d.Pop();
        }
        internal static void Draw(DC d,double x,double y,double scale,double p,double t,double fade){
            if(p<=0 || fade>=1)return;
            if(p>End)Panorama.Disc(d,x,y,scale*R,p,t,fade);
            Stroke(d,x,y,scale*R,p,t,fade);
        }
    }
}
