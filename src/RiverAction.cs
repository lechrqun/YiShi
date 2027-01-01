// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Windows;
using System.Windows.Media;
using P=System.Windows.Point;
using DC=System.Windows.Media.DrawingContext;

namespace YiShi {
    internal sealed partial class RiverScroll {
        // Separate shoulder, elbow and pinion motion keeps the outer feathers
        // trailing the wing on both the downstroke and the return.
        static void Gull(DC d,double x,double y,double size,double ang,double phase,bool near){
            d.PushTransform(new TranslateTransform(x,y));
            d.PushTransform(new ScaleTransform(size,size));
            d.PushTransform(new RotateTransform(ang));
            Brush dark=Ink.B(near?"2F3437":"AF33383C");
            for(int i=0;i<2;i++){
                double side=i==0?1:-1;
                double rise=-Math.Sin(phase+.17*i);
                double lag=-Math.Sin(phase-.74+.17*i);
                var g=new StreamGeometry();
                using(var c=g.Open()){
                    double span=(72-14*Math.Abs(rise))*(i==0?1:.82);
                    double a=rise*32+(i==0?-5:0),b=rise*29+lag*19;
                    c.BeginFigure(new P(0,2),true,true);
                    c.QuadraticBezierTo(new P(14*side,a*.91-7),new P(32*side,a-5),true,false);
                    c.QuadraticBezierTo(new P(48*side,a+lag*6-2),new P(span*side,b),true,false);
                    c.QuadraticBezierTo(new P(47*side,a+lag*11+6),new P(31*side,a+3),true,false);
                    c.QuadraticBezierTo(new P(13*side,a*.83+7),new P(3*side,7),true,false);
                }
                g.Freeze();d.DrawGeometry(dark,null,g);
            }
            Ink.Shape(d,"M-8,4 Q-1,-3 6,1 L13,3 7,4 4,9 -3,11 -2,8 -10,10 -6,6 Z",dark,null);
            d.Pop();d.Pop();d.Pop();
        }
        static void Atmosphere(DC d,double t,double rush){
            var veil=Ink.Fade(-.12,"00F4F5F3","16E9EEED","37FCFDFB","1AE2EBEF","00EDF3F6");
            double wind=18*Math.Sin(.921*t)-52*rush;
            d.PushTransform(new TranslateTransform(wind,8*Math.Sin(t*.57)));
            Ink.Shape(d,"M-938,234 C-513,156 -507,252 -238,191 Q-272,204 -322,209 Q-223,208 -149,213 C-302,226 -394,246 -524,219 Q-662,187 -938,234 Z M-526,187 C-428,160 -453,192 -314,171 Q-472,207 -526,187 Z",veil,null);
            d.Pop();
            d.PushTransform(new TranslateTransform(-wind*.517,-4.82*Math.Cos(t*.86)));
            Ink.Shape(d,"M793,59 C505,89 399,191 187,203 Q226,196 280,175 Q125,226 -22,227 C249,205 354,125 461,122 Q395,129 374,146 C525,116 509,87 793,59 Z M523,211 Q417,234 217,236 Q478,195 523,211 Z",veil,null);
            d.Pop();
            // A loose line of wild geese passes once above the traveller.
            for(int i=0;i<4;i++){
                double u=.025*t+.041*rush+.278+.043*i;
                double a=u-Math.Floor(u);
                double x=1850*(a-.5);
                double y=-137+21*Math.Sin(.017*i+u*5.899)+((i==1||i==3)?-17:9)+8*i;
                double phase=t*(3.75+.133*i)+3.58*i;
                double amount=G(Math.Abs(x),894,709);
                double width=i==0?.458:i==1?.292:i==2?.187:.135;
                if(amount>.001)Gull(d,x,y+4*Math.Cos(phase),amount*width,-9+i*3,phase,i==0);
            }
        }
        // A silk tie, stray hairs and the cloak's frayed edge share the gust.
        // Integrate tangent directions along each strip, preserving its length.
        static void Streamer(DC d,P anchor,double length,double wide,double pitch,double wind,double clock,double seed,Brush tone,double tip){
            const int n=52;
            var edge=new P[n+1];var back=new P[n+1];
            var path=new StreamGeometry();
            P pos=anchor;
            double step=length/n;
            for(int j=0;j<=n;j++){
                double s=(double)j/n;
                double a=clock-7.75*s+seed;
                double b=1.63*clock-14.1*s+seed;
                double bend=.36*Math.Sin(a)+.204*Math.Sin(b)+.069*Math.Sin(2.3*b);
                double theta=pitch+.438*Math.Exp(-8.34*s)+(.31+.92*s)*bend+.239*Math.Cos(3.281*s+seed)-wind*(.153+.19*s);
                double dx=Math.Cos(theta),dy=Math.Sin(theta);
                if(j>0)pos+=new Vector(-step*dx,step*dy);
                double ribbon=(.72+.28*Math.Cos(1.91*a))*G(s,1,.56);
                double f=wide*(.28+.72*G(s,0,.231))*ribbon+tip*G(s,1,.89);
                edge[j]=new P(pos.X-f*dy,pos.Y-f*dx);
                back[j]=new P(pos.X+f*dy,pos.Y+f*dx);
            }
            using(var c=path.Open()){
                c.BeginFigure(edge[0],true,true);
                for(int j=1;j<=n;j++)c.LineTo(edge[j],true,true);
                for(int j=n;j>=0;j--)c.LineTo(back[j],true,true);
            }
            path.Freeze();d.DrawGeometry(tone,null,path);
        }
        static void Strands(DC d,double t,double rush,bool upper){
            double gust=.41+.159*Math.Sin(1.93*t)+.68*Math.Sin(Math.PI*rush);
            double clock=4.15*t+2.4*rush;
            if(!upper){
                for(int i=0;i<5;i++){
                    Streamer(d,new P(796,166+i*19),798+i*53,21+i*4.7,.412+.016*i,gust,clock*.825,.355*i,
                        Ink.B(i%2==0?"1B2023":"292F35"),.14);
                }
                for(int i=0;i<7;i++){
                    Streamer(d,new P(845,81+i*3.2),360+i*37.6,1.2+2.38*(i%4),.158+i*.017,gust,clock*1.025,.28*i,
                        Ink.B(i%2==0?"130F13":"26232A"),.4);
                }
                Streamer(d,new P(881,315),1201,15.82,.313,gust,clock*.85,.11,Ink.B("17191C"),.31);
                return;
            }
            // The only warm colour in the shot. Its source sits at the nape.
            var crimson=Ink.Fade(.1,"641117","A41916","E12717","9D130E","421015");
            Streamer(d,new P(863,119),1148,20.76,.135,gust,clock,1.55,crimson,.41);
            Streamer(d,new P(863,119),1177,2.31,.119,gust,clock,1.47,Ink.B("981E1B"),.05);
            Streamer(d,new P(869,117),701,9.75,.208,gust,clock,2.031,Ink.B("AC2017"),.15);
            Ink.Shape(d,"M843,118 Q871,98 911,113 Q927,120 935,134 C899,114 856,111 842,128 Z",crimson,null);
            Streamer(d,new P(814,316),776,13.09,.39,gust,clock*.79,1.27,Ink.B("1C2024"),.3);
            Streamer(d,new P(804,467),767,24.33,.517,gust,clock*.712,1.27,Ink.Fade(.12,"0C1115","21252C","0F1419"),.1);
            Streamer(d,new P(804,467),881,2.5,.544,gust,clock*.712,1.234,Ink.B("373F46"),.1);
        }

        static void Edge(DC d,double p,double t){
            double pass=G(p,.511,.846),glow=Math.Sin(pass*Math.PI);
            Point a=new Point(1126,554),b=new Point(1527,937);
            var v=b-a;
            d.DrawLine(Ink.Pen("C7F3FFFF",2.33),a,b);
            if(glow<.001)return;
            var point=a+v*pass;
            d.PushTransform(new TranslateTransform(point.X,point.Y));
            d.PushOpacity(glow);
            var glint=Ink.Radial(.5,.5,"EDFFFFFF","B7CFFFFF","00CDF4FF");
            d.DrawEllipse(glint,null,new Point(),90,63);
            d.PushTransform(new RotateTransform(43.4));
            Ink.Shape(d,"M-217,0 Q-8,4 -6,-3 L0,-46 5,-2 151,0 3,4 0,44 -5,3 Z",Brushes.White,null);
            d.Pop();
            d.PushTransform(new RotateTransform(-8.5));
            d.DrawEllipse(glint,null,new Point(),365,7);
            d.Pop();d.Pop();d.Pop();
        }
        const string Hull="M-1478,-234 Q-1207,5 -519,-9 L203,-12 Q750,-14 1190,-241 Q1172,-126 1086,-16 Q1046,43 944,89 Q819,145 619,170 Q49,198 -687,139 Q-1122,122 -1301,-44 Z";
        static void Skiff(DC d){

            Ink.Shape(d,Hull,Ink.Fade(1.6,"1C2124","060C0F","0D1215","252D31"),Ink.Pen("101619",8));
            Ink.Shape(d,"M-1431,-191 Q-1160,-27 -565,-4 Q-39,9 486,-37 Q792,-64 1137,-209 L1001,-109 Q610,0 357,11 L-517,12 Q-1056,11 -1319,-113 Z",Ink.B("323B3E"),null);
            Ink.Shape(d,"M-948,-35 L-495,-8 336,-12 693,-53 493,-7 79,14 -578,12 Z",Ink.B("12181B"),null);
            Ink.Shape(d,"M-1372,-128 Q-1071,-22 -620,-12 Q-1087,-10 -1372,-128 Z M-689,0 L-259,7 -654,9 Z M318,-6 Q692,-37 1006,-151 Q661,-17 318,-6 Z",Ink.B("93A1A0"),null);
            Ink.Shape(d,"M-1455,-229 Q-1155,51 -523,7 Q575,76 1186,-236 L1161,-160 Q674,84 -606,42 Q-1200,29 -1423,-165 Z",Ink.B("101619"),null);
            Ink.Shape(d,"M-1380,-153 C-1078,65 -635,8 -98,24 Q-967,59 -1182,-55 Z M-398,49 C58,34 678,93 1135,-173 Q792,54 54,56 Z M-549,78 L-404,91 217,86 -145,84 Z M563,110 L1034,-36 970,13 Z M492,128 L619,104 456,126 Z",Ink.B("445056"),null);
            Ink.Shape(d,"M-1471,-229 Q-1203,31 -509,11 L-874,2 Q-1280,-33 -1471,-229 Z M25,18 Q771,25 1178,-240 Q1123,-184 964,-129 Q545,17 25,18 Z M504,0 Q863,-48 1127,-205 L883,-89 Z",Ink.B("C6D4D0"),null);
            Ink.Shape(d,"M1108,-178 L1202,-259 1193,-214 1138,-79 1095,-62 1135,-155 Z M-1488,-239 L-1436,-211 -1338,-99 -1445,-173 Z",Ink.B("101518"),null);
            for(int i=0;i<8;i++){
                double x=762+6.1*i;
                Ink.Line(d,Ink.Pen(i%3==0?"8B948C":"474E4C",6.2),x,-68-1.77*i,x+16,-21-1.79*i);
            }
            Ink.Shape(d,"M-973,-12 L-802,46 -970,31 Z M-938,37 L-570,90 -860,68 Z M-35,149 L324,119 73,140 Z M144,133 L287,102 672,72 397,114 Z",Ink.B("1B2428"),null);
            Grain(d);
        }
        // Perspective projection of the moonlit ripples and their dark
        // counterparts on the river. Longer crests pass nearer the lens.
        static void Wake(DC d,double time,double rush,double bob){
            d.DrawEllipse(Ink.Radial(.5,.5,"B4070E13","710D1519","00040004"),null,new P(-30,177),1530,86);
            var r=new Random(318);
            var light=Ink.B("83E8EFED");var silver=Ink.B("8BBBCAC9");var black=Ink.B("70152026");
            var white=new StreamGeometry();var ink=new StreamGeometry();var grey=new StreamGeometry();
            using(var a=white.Open())using(var b=ink.Open())using(var c=grey.Open()){
                for(int n=0;n<245;n++){
                    double z=(r.NextDouble()+time*.071+rush*.095)%1;
                    double t=r.NextDouble()*Tau;
                    double u=r.NextDouble()-.5;
                    double f=1/(1.14-z*.81);
                    double x=u*f*2284,y=271*f-254+bob*5+7*Math.Sin(time*3.14+t);
                    double w=(25+130*r.NextDouble())*f;
                    double h=(.56+6*r.NextDouble())*f*G(z,0,.24)*G(z,1,.74);
                    var group=n%4==1?c:Math.Abs(x)<830 && (n%7<5)?b:a;
                    group.BeginFigure(new P(x-w,y),true,true);
                    group.QuadraticBezierTo(new P(x-w*.1,y-h),new P(x+w*.78,y+.32*h),true,false);
                    group.QuadraticBezierTo(new P(x-.3*w,y+h*.62),new P(x-w,y),true,false);
                }
            }
            ink.Freeze();white.Freeze();grey.Freeze();
            d.DrawGeometry(black,null,ink);d.DrawGeometry(light,null,white);d.DrawGeometry(silver,null,grey);
        }

    }
}
