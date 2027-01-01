// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Windows;
using System.Windows.Media;
using DC=System.Windows.Media.DrawingContext;
using P=System.Windows.Point;

namespace YiShi {
    internal static partial class Magic {
        static readonly Brush BlackScales=Ink.Fade(1.72,"080808","141414","353535","070707");
        static readonly Brush WhiteScales=Ink.Fade(1.72,"FFFFFF","FFFFFF","E4E4E4","FEFEFE");

        static void OneKoi(DC d,bool white,double wave){
            Brush b=white?WhiteScales:BlackScales,edge=white?Carbon:Snow;
            Pen outline=Ink.Pen(edge,2.15);
            var marking=Ink.Pen(edge,1.62);
            // The two lobes of the caudal fin move about the same peduncle.
            d.PushTransform(new RotateTransform(wave,-32,13));
            Ink.Shape(d,"M-37,9 C-35,22 -52,18 -49,37 C-46,31 -40,36 -33,24 C-35,38 -24,34 -20,45 C-15,25 -30,24 -30,11 Z",b,outline);
            Ink.Shape(d,"M-33,18 Q-36,25 -44,29 M-31,20 Q-29,26 -23,34",null,Ink.Pen(edge,1.2));
            d.Pop();
            Ink.Shape(d,"M-28,-22 Q-32,-36 -18,-43 C-21,-38 -10,-45 1,-36 L-11,-27 Z",b,outline);
            Ink.Shape(d,"M-23,-22 Q-21,-35 -11,-37 M-19,-25 Q-14,-32 -8,-33",null,Ink.Pen(edge,1.18));
            Ink.Shape(d,"M-13,-14 Q-10,-4 -20,5 C-8,5 0,1 -1,-13 Z",b,outline);
            Ink.Shape(d,"M16,-18 C15,-29 8,-36 -6,-36 C-25,-36 -41,-19 -40,1 Q-40,14 -34,20 Q-28,14 -29,7 C-29,-9 -21,-13 -10,-11 C-1,-8 12,-9 16,-18 Z",b,outline);
            Ink.Shape(d,"M-1,-33 Q-10,-28 -5,-15",null,marking);
            Ink.Shape(d,"M12,-22 Q20,-24 21,-15 M11,-17 Q19,-12 14,-7",null,marking);
            Ink.Dot(d,edge,5,-24,4.75);
            Ink.Dot(d,b,6,-24.7,2.36);
            Ink.Dot(d,edge,7.1,-25.5,.87);
            Ink.Shape(d,"M-14,-25 Q-9,-22 -13,-19 M-21,-22 Q-15,-20 -19,-16 M-19,-30 Q-13,-30 -15,-26 M-27,-17 Q-21,-16 -24,-11 M-32,-11 Q-26,-10 -29,-6",null,Ink.Pen(edge,1.55));
            Ink.Shape(d,"M-20,-27 C-30,-24 -30,-16 -46,-19 Q-43,-29 -28,-30 Z",b,outline);
            Ink.Shape(d,"M-26,-27 L-40,-23 M-37,-8 Q-39,4 -34,12",null,Ink.Pen(edge,1.24));
        }
        static void Koi(DC d,double hover,double phase,double busy,double unfold){
            d.PushTransform(new RotateTransform(-17+hover*23+busy*phase*62-110*(1-unfold)));
            d.PushTransform(new ScaleTransform(.521,.521));
            Ink.Dot(d,Ink.Radial(.5,.5,"0A000000","1C000000","16000000","00000000"),0,2,51.5);
            BrushArc(d,48,-63,129,3.1,unfold,Paper);
            BrushArc(d,48,117,129,3.1,unfold,Sumi);
            BrushArc(d,51,139,100,.98,unfold,Sumi);
            BrushArc(d,51,-41,100,.98,unfold,Paper);
            for(int j=0;j<2;j++){
                d.PushTransform(new RotateTransform(j*180));
                d.PushTransform(new TranslateTransform(-6*(1-unfold),-3*(1-unfold)));
                OneKoi(d,j==1,(hover+busy)*6.1*Math.Sin(phase*3.7)+11*Math.Sin(unfold*Math.PI*2));
                d.Pop();
                Ink.Dot(d,j==0?Carbon:Snow,22,-29,2.22);
                Ink.Dot(d,j==0?Carbon:Snow,16,-36,1.42);
                d.Pop();
            }
            d.Pop();d.Pop();
        }

        static void Fan(DC d,double hover,double phase,double busy,double unfold){
            d.PushTransform(new RotateTransform(-9+hover*9+busy*6*Math.Sin(phase*4)));
            d.PushTransform(new ScaleTransform(.522,.522));
            d.PushTransform(new TranslateTransform(0,8.5));
            if(unfold<1){
                double half=8+57*unfold;
                var open=Sector(82,-90-half,half/180.0).Clone();
                open.Transform=new TranslateTransform(0,30);
                d.PushClip(Geometry.Combine(open,new RectangleGeometry(new Rect(-10,28,65,20)),GeometryCombineMode.Union,null));
            }
            var rim=Ink.Pen(Carbon,2.45);
            var body="M-52,0 A60,60 0 0 1 52,0 L19,19 A22,22 0 0 0 -19,19 Z";
            Ink.Shape(d,"M-52,0 A60,60 0 0 1 52,0 L0,32 Z",null,Ink.Pen(Snow,6.6));
            Ink.Shape(d,body,Ink.Fade(1.24,"CCCDCD","FCFCFC","EFEFEF"),rim);
            var clip=Geometry.Parse(body);clip.Freeze();
            d.PushClip(clip);
            Ink.Dot(d,Carbon,17.6,-13.3,6.15);
            Ink.Shape(d,"M-50,2 L-38,-4 -30,-2 -19,-19 -13,-12 -7,-16 9,-1 13,-3 18,1 35,-9 48,-3 58,11 -29,13 Z",Ink.B("9C9D9F"),null);
            Ink.Shape(d,"M-51,3 L-36,-3 -29,1 -18,-10 -10,1 -4,-3 7,7 16,2 20,4 32,-7 38,-4 45,-13 57,-5 58,5 7,28 -33,17 Z",Ink.Fade(1.6,"202020","424242","D8D8D8"),null);
            Ink.Shape(d,"M-40,8 L-19,6 -27,9 0,10 -19,14 18,16 22,27 -26,21 Z M-4,5 L15,4 12,6 Z",Snow,null);
            Ink.Shape(d,"M-36,1 L-29,7 -25,5 -10,16 19,12 33,4 42,6 53,-4 54,25 -38,24 Z",Carbon,null);
            Ink.Shape(d,"M-6,-16 L-2,-14 1,-16 M3,-10 L5,-9 8,-11",null,Ink.Pen(Carbon,1.55));
            for(int i=0;i<=12;i++){
                P p=Ink.Polar(61,-150+10*i);
                Ink.Line(d,Ink.Pen(i%2==0?"4AFFFFFF":"4E070707",1.1),0,30,p.X,p.Y+30);
            }
            d.Pop();
            Ink.Shape(d,body,null,rim);
            for(int i=0;i<=12;i++){
                P p=Ink.Polar(i==0||i==12?60:21,-150+10*i);
                if(i!=0 && i!=12)Ink.Line(d,Ink.Pen(Snow,3.24),0,30,p.X,p.Y+30);
                Ink.Line(d,Ink.Pen(Carbon,i==0||i==12?4.35:1.95),0,30,p.X,p.Y+30);
            }
            Ink.Shape(d,"M0,31 Q8,40 18,34 Q20,33 25,36 L38,33",null,Ink.Pen(Snow,4.8));
            Ink.Shape(d,"M0,31 Q8,40 18,34 Q20,33 25,36 L38,33",null,Ink.Pen(Carbon,2.57));
            Ink.Dot(d,Carbon,0,30,4.7);
            Ink.Dot(d,Snow,0,30,2.1);
            Ink.Shape(d,"M22,33 C31,28 40,34 49,26 Q44,41 22,38 Z",Carbon,Ink.Pen(Snow,1.31));
            if(unfold<1)d.Pop();
            d.Pop();d.Pop();d.Pop();
        }

        static void Swallow(DC d,double hover,double phase,double busy,double unfold){
            d.PushTransform(new ScaleTransform(.51,.51));
            Ink.Ring(d,Snow,Ink.Pen(Snow,3.7),40.25);
            BrushArc(d,40,-42,348,7.25,unfold,Carbon);
            BrushArc(d,43,118,156,3.9,unfold,Carbon);
            BrushArc(d,46,138,89,2,unfold,Carbon);
            BrushArc(d,37.4,143,-101,1.36,unfold,Carbon);
            BrushArc(d,43.8,28,63,1.16,unfold,Carbon);
            Ink.Dot(d,Carbon,35,25,2.41);
            Ink.Dot(d,Carbon,46,5,1.53);
            Ink.Dot(d,Carbon,44,13,2.08);
            Ink.Dot(d,Carbon,-12,-22,7.1);
            d.PushTransform(new TranslateTransform(-12*(1-unfold),12*(1-unfold)));
            d.PushTransform(new RotateTransform(-8-hover*11+busy*4*Math.Sin(phase*3.8)+24*(1-unfold)));
            string bird="M43,-11 L33,-12 Q29,-19 20,-15 L13,-11 Q14,-31 39,-49 Q10,-42 1,-15 Q-5,-3 -17,-3 Q-34,-5 -53,1 Q-31,0 -17,7 Q-35,12 -47,24 Q-29,16 -8,15 C9,27 26,34 51,23 Q30,25 12,7 Q22,3 26,-4 Q29,-9 33,-9 Z";
            Ink.Shape(d,bird,Carbon,Ink.Pen(Snow,4.3));Ink.Shape(d,bird,Carbon,null);
            Ink.Shape(d,"M-13,9 Q8,7 23,-8 Q20,3 10,4 Q5,7 -13,9 Z",Snow,null);
            Ink.Shape(d,"M18,17 Q29,23 36,24 M9,-19 Q14,-29 19,-32",null,Ink.Pen(Snow,1.37));
            Ink.Dot(d,Snow,26,-11.5,1.98);
            d.Pop();d.Pop();d.Pop();
        }
        // Keep one continuous hit area even when the current silhouette is
        // open at the centre. The actual native shape remains invisible to OCR.
        internal static void SwitchIcon(DC d,string theme,double x,double y,double scale,double u,double hover,double clock,double busy){
            Ink.Dot(d,Ink.B("01000000"),x,y,25.7*scale);
            int friend=Friends.Index(theme);
            if(friend>=0){Friends.Icon(d,friend,x,y,scale,u,hover,clock,busy);return;}
            if(u<=0 || u>=1){Button(d,theme,x,y,scale,u>=1,hover,clock,busy);return;}
            double lift=Ease(Seg(u,0,.55)),arrive=Ease(Seg(u,.15,1));
            if(lift<1){
                d.PushOpacity(1-lift);d.PushTransform(new RotateTransform(24*lift,x,y));
                Button(d,theme,x,y,scale*(1-.45*lift),false,hover,clock,busy);
                d.Pop();d.Pop();
            }
            if(arrive>0){
                d.PushOpacity(Ease(Seg(u,.15,.55)));
                double z=scale*(.66+.34*arrive+.115*Math.Sin(arrive*Math.PI));
                Translated(d,theme,x,y,z,hover,clock,busy,arrive);
                d.Pop();
            }
        }
    }
}
