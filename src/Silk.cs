// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using P=System.Windows.Point;
using DC=System.Windows.Media.DrawingContext;

namespace YiShi {
    // A path is flattened once. Every frame walks its length, keeping both
    // the completed sections and the fractional end of the current curve.
    internal sealed class Silk {
        struct Step {internal P point;internal double length;internal bool start;}
        readonly Step[] knots;
        readonly double length;
        readonly Geometry complete;
        static readonly Dictionary<string,Silk> paths=new Dictionary<string,Silk>();
        Silk(string source){
            complete=Geometry.Parse(source);complete.Freeze();
            var list=new List<Step>();double distance=0;
            foreach(PathFigure fig in complete.GetFlattenedPathGeometry(.078,ToleranceType.Absolute).Figures){
                P prev=fig.StartPoint;
                list.Add(new Step{start=true,point=prev,length=distance});
                foreach(PathSegment seg in fig.Segments){
                    var line=seg as LineSegment;var chain=seg as PolyLineSegment;
                    if(line!=null){
                        distance+=(line.Point-prev).Length;prev=line.Point;
                        list.Add(new Step{point=prev,length=distance});
                    }else if(chain!=null){
                        foreach(P q in chain.Points){
                            distance+=(q-prev).Length;prev=q;
                            list.Add(new Step{point=prev,length=distance});
                        }
                    }
                }
                if(fig.IsClosed){
                    distance+=(fig.StartPoint-prev).Length;
                    list.Add(new Step{point=fig.StartPoint,length=distance});
                }
            }
            length=distance;knots=list.ToArray();
        }
        internal static double G(double x,double a,double b){
            x=Win.Limit((x-a)/(b-a),0,1);return x*x*(3-2*x);
        }
        internal static void Line(DC d,string source,Brush ink,double width,double p){
            if(p<=0)return;
            Silk path;if(!paths.TryGetValue(source,out path))paths[source]=path=new Silk(source);
            var pen=Ink.Pen(ink,width);
            if(p>=1){d.DrawGeometry(null,pen,path.complete);return;}
            double distance=p*path.length;
            var g=new StreamGeometry();
            using(var c=g.Open()){
                var last=new Step();
                foreach(Step v in path.knots){
                    if(v.start)c.BeginFigure(v.point,false,false);
                    else if(v.length>distance){
                        double u=(distance-last.length)/(v.length-last.length);
                        c.LineTo(last.point+(v.point-last.point)*u,true,false);break;
                    }else c.LineTo(v.point,true,false);
                    last=v;
                }
            }
            g.Freeze();d.DrawGeometry(null,pen,g);
        }
        // Trigram strokes are independent of captions and font availability.
        static void Bar(DC d,Brush ink,double x0,double x1,double y,double w,double p,bool split){
            if(p<=0)return;
            double end=x0+(x1-x0)*Math.Min(1,p);
            double taper=Math.Min(w*.52,(end-x0)*.29);
            var g=new StreamGeometry();
            using(var c=g.Open()){
                c.BeginFigure(new P(x0,y-w*.42),true,true);
                c.QuadraticBezierTo(new P((x0+end)*.5,y-w*.526),new P(end-taper*.17,y-w*.51),true,false);
                c.LineTo(new P(end,y+w*.37),true,false);
                c.QuadraticBezierTo(new P((x0+end)*.5,y+w*.49),new P(x0+taper*.36,y+w*.52),true,false);
            }
            g.Freeze();d.DrawGeometry(ink,null,g);
            if(split){
                var pen=Ink.Pen(ink,.63);
                Ink.Line(d,pen,x0,y+w*.92,end,y+w*.93);
            }
        }
        internal static void Marks(DC d,string marks,double angle,Brush ink,double radius,double pitch,double half,double weight,double p,bool split){
            if(p<=0)return;
            d.PushTransform(new RotateTransform(angle+90));
            for(int j=0;j<3;j++){
                double v=G(p,j*.258,.484+j*.258),y=-radius-j*pitch;
                if(marks[j]=='1')Bar(d,ink,-half,half,y,weight,v,split);
                else{
                    double gap=half*.172;
                    Bar(d,ink,-half,-gap,y,weight,2*v,split);
                    Bar(d,ink,gap,half,y,weight,2*v-1,split);
                }
            }
            d.Pop();
        }
        internal static void Arc(DC d,Brush ink,double width,double r,double a,double span,double p){
            if(p<=0)return;
            Ink.Arc(d,Ink.Pen(ink,width),r,a,Math.Max(-359.98,Math.Min(359.98,span*p)));
        }
    }

    internal static partial class Magic {
        static double Flow(double x,double a,double b){return Silk.G(x,a,b);}


        static void JadeDragon(DC d,double p){
            if(p<=0)return;
            var ink=Ink.B("131616");var mid=Ink.B("545855");
            // The outer ridge runs from the upper lip through the antler
            // and neck into the curled tail. Its partner is half a turn away.
            const string crest="M31,-62 C38,-66 33,-74 26,-72 L15,-73 Q7,-83 -4,-80 C-16,-80 -23,-89 -37,-85 Q-22,-85 -17,-76 C-27,-80 -35,-79 -46,-74 Q-38,-75 -34,-72 C-59,-65 -79,-37 -82,-12 C-85,11 -76,39 -51,52 C-58,43 -55,36 -48,35 C-40,35 -38,43 -44,46 Q-50,48 -50,42";
            const string lower="M30,-66 Q34,-62 27,-62 Q22,-60 16,-63 Q9,-65 5,-59 C13,-57 22,-58 24,-54 Q27,-50 21,-48 Q18,-47 16,-50 C12,-49 3,-49 -3,-54 Q-7,-57 -16,-55 Q-21,-54 -19,-49 C-32,-50 -57,-35 -59,-8 C-59,7 -54,12 -49,16 C-43,21 -41,28 -46,30 Q-53,32 -56,26 Q-58,22 -54,20 Q-51,19 -50,23";
            Silk.Line(d,crest,ink,1.82,Flow(p,0,.65));
            Silk.Line(d,lower,ink,1.3,Flow(p,.107,.707));
            Silk.Line(d,"M15,-73 Q8,-72 1,-75 Q-4,-76 -9,-73 Q-3,-75 1,-68 Q8,-65 14,-70 M8,-71 Q4,-65 0,-72 M18,-69 C24,-68 26,-75 31,-69 Q32,-65 28,-66 Q26,-68 29,-69",ink,1.08,Flow(p,.153,.368));
            if(p>.221)Ink.Dot(d,ink,4.83,-71.4,1.76*Flow(p,.221,.312));
            Silk.Line(d,"M-15,-73 Q-22,-68 -19,-63 C-16,-58 -11,-61 -12,-65 Q-14,-68 -16,-65 M-12,-73 Q-6,-73 -7,-66 C-8,-57 -1,-56 4,-59 M-11,-56 Q-3,-56 2,-54 Q10,-51 18,-54",ink,.97,Flow(p,.227,.492));
            Silk.Line(d,"M19,-62 Q22,-54 27,-58 Q24,-56 23,-61 M15,-63 L15,-59 11,-62 M8,-58 Q10,-59 10,-61 M12,-50 Q19,-42 27,-46 C19,-37 6,-47 5,-49",ink,.89,Flow(p,.313,.566));
            Silk.Line(d,"M26,-70 C40,-80 45,-61 54,-65 Q60,-67 55,-72 Q53,-74 51,-70 M24,-64 C39,-60 31,-48 37,-38 Q42,-30 48,-34 Q51,-38 47,-38 Q44,-38 46,-36",ink,1.11,Flow(p,.33,.78));
            Silk.Line(d,"M21,-65 C35,-63 29,-43 37,-32 M8,-78 C28,-79 34,-98 48,-81 Q41,-86 37,-81 Q31,-75 19,-76",mid,.77,Flow(p,.421,.75));
            Silk.Line(d,"M-18,-72 C-47,-62 -69,-40 -72,-12 Q-74,13 -63,28 Q-62,34 -60,40 M-26,-69 Q-64,-49 -67,-22 C-67,-13 -61,-22 -57,-29 Q-50,-43 -33,-50 M-29,-65 Q-22,-58 -31,-55 Q-37,-54 -35,-60 C-34,-63 -30,-60 -32,-59",ink,1.03,Flow(p,.361,.827));
            Silk.Line(d,"M-75,-10 Q-83,12 -61,39 M-61,33 C-65,14 -55,11 -61,4 Q-66,-2 -64,-14 C-71,-6 -67,9 -62,7 C-59,6 -62,3 -64,4 M-53,-60 Q-84,-41 -88,-9 Q-97,-34 -66,-53 M-82,-38 Q-84,-48 -73,-55 M-78,17 Q-80,33 -70,44 Q-89,34 -89,12 Q-87,29 -78,32",ink,1.12,Flow(p,.472,.973));
            Silk.Line(d,"M-66,44 C-55,61 -43,57 -39,48 M-67,-31 Q-58,-46 -43,-52 M-5,-80 Q-14,-82 -19,-89 Q-12,-86 1,-87 Q9,-87 19,-81",mid,.71,Flow(p,.64,1));
        }
        static void JadeWheel(DC d,double p){
            for(int n=0;n<2;n++){
                d.PushTransform(new RotateTransform(n*180-17));
                JadeDragon(d,Flow(p,.093+n*.069,.807+n*.063));
                d.Pop();
            }
            var edge=Ink.B("272925");
            for(int j=0;j<2;j++){
                double a=-118+180*j;
                Silk.Arc(d,edge,1.23,97.86,a,174,Flow(p,.293,.781));
                Silk.Arc(d,edge,.6,100.8,a+167,-156,Flow(p,.441,.842));
            }
            for(int i=0;i<8;i++){
                double phase=.401+.083*(i%4);
                Silk.Marks(d,Lines[i],i*45-90,edge,111.7,9.37,20.91,4.56,Flow(p,phase,phase+.234),false);
                double u=Flow(p,phase+.03,phase+.258);
                if(u<=0)continue;
                d.PushTransform(new RotateTransform(i*45+22.5));
                Silk.Line(d,"M0,-109 C0,-115 -3.35,-115 -3.35,-120 C-3.35,-124 0,-124 0,-131 C0,-124 3.35,-124 3.35,-120 C3.35,-115 0,-115 0,-109 M0,-117 L0,-122",edge,.88,u);
                d.Pop();
            }
            for(int j=0;j<2;j++){
                Silk.Arc(d,edge,.88,140.1,180*j-84,171,Flow(p,.58,.955));
                Silk.Arc(d,edge,1.65,144,180*j-84,153,Flow(p,.68,.997));
                Silk.Arc(d,edge,.68,147.9,180*j-78,92,Flow(p,.725,1));
            }
        }

        static void CompassClouds(DC d,double p){
            var moon=Ink.B("F6F5F0");var haze=Ink.B("B3B5B8");
            double near=Flow(p,.159,.562),far=Flow(p,.083,.415),sea=Flow(p,.24,.739);
            d.PushClip(new EllipseGeometry(new P(),82.48,82.48));
            // Peaks terminate against the open sky. The long cloud silhouettes
            // continue as thinner broken reflections below the waterline.
            Silk.Line(d,"M-81,-21 Q-75,-26 -68,-23 Q-64,-22 -59,-33 Q-56,-40 -53,-39 Q-48,-44 -47,-50 C-44,-51 -43,-65 -39,-65 Q-33,-62 -32,-56 L-30,-56 Q-27,-51 -26,-49 L-22,-47 Q-15,-38 -12,-50 Q-7,-55 -3,-53 L0,-54 Q4,-51 11,-44 M27,-55 Q32,-66 37,-62 L41,-56 Q46,-55 49,-43 Q54,-34 58,-36 L61,-32 Q68,-29 71,-32 Q81,-29 86,-17",haze,.86,far);
            Silk.Line(d,"M-84,-14 Q-70,-17 -63,-21 Q-60,-25 -55,-23 C-50,-25 -46,-33 -44,-42 Q-40,-43 -38,-51 Q-34,-54 -32,-48 L-29,-47 Q-28,-43 -24,-42 L-20,-33 M32,-30 Q37,-40 46,-41 Q49,-42 52,-36 Q57,-34 57,-31 Q57,-29 64,-23 C75,-22 84,-13 87,-14",moon,1.54,near);
            Silk.Line(d,"M-53,-25 Q-45,-31 -42,-39 L-40,-38 -38,-48 -37,-42 -33,-48 M-39,-35 L-35,-42 -33,-39 -32,-43 M-44,-31 Q-42,-35 -41,-28 M39,-34 Q43,-35 46,-40 Q45,-32 48,-31 M50,-36 Q50,-31 53,-30 M53,-27 L61,-23",haze,.73,near);
            Silk.Line(d,"M-82,-4 C-64,-3 -39,-14 -48,-18 C-54,-21 -59,-13 -56,-12 Q-53,-11 -53,-15 M-77,3 C-67,6 -47,0 -49,-6 Q-50,-10 -56,-8 Q-60,-5 -56,-4 M-84,10 C-66,15 -55,8 -43,8 M42,-13 C51,-9 73,-4 71,-13 Q70,-18 66,-15 Q64,-11 68,-12 M42,-8 C66,0 72,-2 88,-9 M49,-3 Q62,1 77,0",moon,1.18,Flow(p,.22,.62));
            Silk.Line(d,"M-86,19 Q-63,17 -40,18 M33,17 Q56,19 84,17 M-79,23 Q-61,22 -49,23 M57,22 L81,21 M-71,28 Q-52,27 -35,28 M17,40 Q33,39 42,40 M31,45 Q40,43 57,45 M-5,68 Q13,65 30,67 M29,61 Q40,60 56,61 M-69,33 L-54,32 M-60,37 L-44,38 M-51,42 L-40,41 M3,74 L22,74",haze,.83,sea);
            Silk.Line(d,"M24,54 C34,58 37,53 48,53 Q61,54 63,42 Q67,47 69,45 Q72,39 80,36 M48,50 Q57,46 58,43 Q59,39 62,39 L66,32 Q72,34 82,29 M-73,44 Q-65,43 -62,51 Q-58,55 -53,55 L-50,59 Q-42,59 -38,65 M-71,52 Q-60,51 -60,59 M-54,64 L-47,64",moon,1.29,Flow(p,.31,.707));
            Silk.Line(d,"M43,12 Q47,15 61,13 Q65,12 66,10 Q58,11 49,10 Q47,10 43,9 M53,9 L53,-2 46,8 53,8 M55,8 L55,1 60,8 Z M41,14 L50,14 M59,15 L68,15",moon,.93,Flow(p,.478,.736));
            Silk.Line(d,"M-33,32 Q-29,29 -34,27 M-61,36 Q-54,34 -49,36 M-9,50 Q-.5,49 6,50 M34,29 Q42,30 49,29 M-64,6 L-52,4 M-10,54 L4,54 M-9,60 L-1,60 M-1,55 L20,56 M-4,-70 Q2,-69 3,-66 Q5,-70 11,-71 M5,-62 Q8,-62 9,-60 Q11,-62 15,-62",haze,.72,Flow(p,.338,.762));
            d.Pop();
        }

        // Water contours and the compass needle are independent pen paths.
        // The needle turns once to find its bearing and then stops.
        static void NightNeedle(DC d,double p){
            var snow=Ink.B("F5F5F2");var soft=Ink.B("C4C8CA");
            CompassClouds(d,p);
            Silk.Arc(d,soft,.73,85.3,19,359.97,Flow(p,.207,.687));
            Silk.Arc(d,snow,1.4,89.1,187,-359.97,Flow(p,.262,.752));
            for(int i=0;i<8;i++){
                double t=.336+i*.048,stage=Flow(p,t,t+.197);
                double angle=-90+i*45,steady=Flow(p,t+.021,t+.196);
                if(stage<=0)continue;
                Silk.Marks(d,Lines[i],angle,snow,108.3,8.24,19.7,4.84,stage,false);
                d.PushTransform(new RotateTransform(angle+90+22.5));
                Silk.Line(d,"M0,-103 L4,-113 0,-131 -4,-113 Z M0,-113 L0,-125",soft,.86,steady);
                if(steady>=.51)Ink.Gem(d,snow,null,0,-113,2.44*Flow(steady,.51,1));
                d.Pop();
                Silk.Arc(d,soft,.67,136.25,angle-20,40,stage);
                Silk.Arc(d,snow,1.53,140.5,angle-18.5,37,stage);
            }
            double aim=Flow(p,.438,.973);
            for(int i=0;i<2;i++){
                Silk.Arc(d,soft,.7,145.1,i*180+24,177,Flow(p,.562,1));
                d.PushTransform(new RotateTransform(-133+154*aim+5*Math.Sin(aim*Math.PI)+i*180));
                if(aim>.001){
                    double span=Flow(aim,.05,.84);
                    d.PushClip(new RectangleGeometry(new Rect(-23,-104*span,46,105*span)));
                    const string needle="M0,-97 L9,-42 0,-28 -9,-42 Z";
                    Ink.Shape(d,needle,Carbon,Ink.Pen("101114",5.2));
                    Ink.Shape(d,needle,Carbon,Ink.Pen(snow,1.42));
                    Ink.Shape(d,i==0?"M0,-90 L7.8,-42 0,-30 Z":"M0,-90 L-7.8,-42 0,-30 Z",snow,null);
                    Ink.Gem(d,Carbon,Ink.Pen(snow,1.03),0,-46,4.03);
                    d.Pop();
                }
                d.Pop();
            }
        }
        static void Seed(DC d,double p,double r,bool dark){
            if(p<=0)return;
            double u=Flow(p,0,.257),rise=Flow(p,.015,.326),turn=Flow(p,0,.516);
            double k=(.17*u+.83*rise)*r;
            if(k<.04)return;
            var foreground=dark?Snow:Carbon;
            Silk.Arc(d,foreground,1.33,k+3.2,15,359.98,Flow(p,.058,.372));
            Silk.Arc(d,foreground,.77,k+6,191,343,Flow(p,.121,.472));
            d.PushTransform(new ScaleTransform(k/50,k/50));
            d.PushTransform(new RotateTransform(-156+turn*173));
            Ink.Ring(d,dark?Carbon:Snow,Ink.Pen(foreground,.88),50);
            const string lobe="M0,-50 A50,50 0 0 0 0,50 A25,25 0 0 1 0,0 A25,25 0 0 0 0,-50 Z";
            Silk.Line(d,lobe,foreground,1.38,Flow(p,.025,.255));
            if(u<1){
                var front=new LinearGradientBrush{StartPoint=new P(.36,0),EndPoint=new P(.72,1)};
                front.GradientStops.Add(new GradientStop(Colors.White,Math.Max(0,1.23*u-.23)));
                front.GradientStops.Add(new GradientStop(Colors.Transparent,Math.Max(0.001,1.23*u+.002)));front.Freeze();
                d.PushOpacityMask(front);
            }
            Ink.Shape(d,lobe,foreground,null);
            Ink.Dot(d,dark?Carbon:Snow,0,-25,7.14*rise);
            Ink.Dot(d,foreground,0,25,7.14*rise);
            if(u<1)d.Pop();
            d.Pop();d.Pop();
        }
        static void PlainSeal(DC d,double cx,double cy,double scale,double t,double p,double end,bool dark){
            if(p<=0||scale<=0)return;
            d.PushTransform(new TranslateTransform(cx,cy));d.PushTransform(new ScaleTransform(scale,scale));
            Xuan.Draw(d,Xuan.Kind.Line,p,0,dark);
            if(dark)NightNeedle(d,p);else JadeWheel(d,p);
            if(dark)Ink.Dot(d,Carbon,0,0,40.5*Flow(p,0,.273));
            Seed(d,p,dark?31.7:34.8,dark);
            d.Pop();d.Pop();
        }
    }
}
