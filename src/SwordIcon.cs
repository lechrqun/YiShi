// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DC=System.Windows.Media.DrawingContext;
using P=System.Windows.Point;

namespace YiShi {
    internal static partial class Magic {
        public const string LightId="sword-mist",RiftId="sword-night";
        public static bool BladeTheme(string id){return id==LightId || id==RiftId;}

        // The settings menu and inactive button decode only two small
        // medallions. Neither needs a 3D device or the fittings texture.
        static BitmapSource Medallion(string file,bool gray){
            using(var stream=ResourceStore.Art("YiShi."+file+".png")){
                var b=new BitmapImage();b.BeginInit();
                b.CacheOption=BitmapCacheOption.OnLoad;b.DecodePixelWidth=340;b.StreamSource=stream;b.EndInit();b.Freeze();
                if(!gray)return b;
                var mono=new FormatConvertedBitmap(b,PixelFormats.Gray8,null,0);mono.Freeze();
                return mono;
            }
        }
        static readonly Lazy<BitmapSource> pineMedal=new Lazy<BitmapSource>(()=>Medallion("PineShore",true));
        static readonly Lazy<BitmapSource> passMedal=new Lazy<BitmapSource>(()=>Medallion("Vermilion",false));
        static readonly Brush swordInk=Ink.B("151618"),swordPaper=Ink.B("FCFAF3");
        static readonly Brush steelEdge=Ink.Fade(.26,"686865","FFFFFF","A9A8A2","FDFCEF","696A68");
        static readonly Brush cinnabarDisc=Ink.Fade(1.47,"8F170D","C6311C","D93C24","922616");
        static void LandscapeSeal(DC d,bool dark,double hover){
            Ink.Ring(d,swordPaper,Ink.Pen("FCFCF9",1.44),23.88);
            Ink.Ring(d,null,Ink.Pen("14171A",1.64),23.42);
            d.PushClip(new EllipseGeometry(new P(),22.5,22.5));
            double h=46.3+hover*2.2,w=h*1672.0/941.0;
            if(!dark){
                // The same pine and waterline are retained across the switch.
                d.DrawImage(pineMedal.Value,new Rect(-27-hover,-.5*h,w,h));
                Ink.Shape(d,"M-19,14 Q-13,10 -8,15 L-1,16 -16,17 Z M-15,19 Q-5,17 6,18 L-11,20 Z",Ink.B("87202423"),null);
                Ink.Shape(d,"M-16,-5 Q-5,-14 5,-8 Q11,-5 16,-5 M-7,-10 Q-4,-12 -1,-16",null,Ink.Pen("AD1D201E",.88));
                Ink.Shape(d,"M3,13 Q9,11 16,13 M4,15 Q10,17 15,15",null,Ink.Pen("8D111618",.69));
            }else{
                d.DrawImage(passMedal.Value,new Rect(-27,-.5*h,w,h));
                Ink.Shape(d,"M-21,19 L-10,10 -3,11 0,9 4,9 8,4 12,3 16,-3 21,-6 24,-9 24,24 -21,24 Z",Ink.B("DB141315"),null);
                Ink.Shape(d,"M-9,18 L-2,16 5,11 2,12 9,7 M12,3 L19,-2",null,Ink.Pen("9EE2DDD7",.74));
            }
            d.Pop();
        }
        static void SilentBlade(DC d,double open,double hover){
            Ink.Ring(d,swordPaper,Ink.Pen("FFFFFF",1.5),20.88);
            Ink.Ring(d,null,Ink.Pen(swordInk,1.31),20.74);
            d.PushClip(new EllipseGeometry(new P(),20.01,20.01));
            d.DrawImage(pineMedal.Value,new Rect(-22,-22,78,44));
            d.DrawEllipse(Ink.Radial(.52,.48,"FCFFFEF9","E5FEFDF7","08FEFDF8"),null,new P(3,1),19,23);
            d.Pop();
            d.DrawEllipse(null,Ink.Pen("C4161718",.91),new P(0,15.7),10.6*open,1.9*open);
            Ink.Shape(d,"M-14.5,14.6 Q-9,11.9 -3,12.6 Q-13,13.7 -14.5,14.6 Z M3,12.7 Q11,11.9 15,14 Q12,13.5 3,12.7 Z",swordInk,null);
            d.PushTransform(new RotateTransform(6.3+hover*3,0,14.4));
            d.PushTransform(new TranslateTransform(0,-3.1*(1-open)));
            const string shape="M-3,-25 H3 L1.78,-22.2 1.64,-14.2 3.61,-12.57 8.53,-11 9.73,-8.22 4.1,-8.7 2.46,-7.52 1.51,9.4 0,15.49 -1.51,9.4 -2.46,-7.52 -4.1,-8.7 -9.73,-8.22 -8.53,-11 -3.61,-12.57 -1.64,-14.2 -1.78,-22.2 Z";
            Ink.Shape(d,shape,swordInk,Ink.Pen(swordPaper,2.75));
            Ink.Shape(d,shape,swordInk,Ink.Pen(swordInk,1.09));
            Ink.Shape(d,"M0,-6 L1.81,-7.74 1.05,9.4 0,14.25 Z",steelEdge,null);
            Ink.Shape(d,"M-8,-9.66 Q-2,-10 0,-12.5 Q2,-10 8,-9.66 M-2.84,-24 H2.84 M-1.48,-21 H1.48 M-1.41,-15.93 H1.41",null,Ink.Pen("FFFDF2",.91));
            Ink.Gem(d,swordPaper,null,0,-9.9,1.28);
            d.Pop();d.Pop();
        }
        static void PassBlade(DC d,double open,double hover){
            d.DrawEllipse(cinnabarDisc,Ink.Pen(swordPaper,1.22),new P(-3,-3),18.8,18.8);
            d.PushClip(new EllipseGeometry(new P(-3,-3),18.6,18.6));
            Ink.Shape(d,"M-23,-5 Q-8,-10 -7,-11 L-9,-9 -3,-11 Q-5,-9 1,-10 Q-6,-9 -9,-7 L-3,-8 -21,-3 Z",Ink.B("AEFAF8F2"),null);
            Ink.Shape(d,"M-23,12 L-8,4 -3,2 0,-1 7,-1 14,-6 18,-14 24,9 15,23 -24,23 Z",swordInk,null);
            d.Pop();
            d.PushTransform(new RotateTransform(234+hover*3.5));
            d.PushTransform(new TranslateTransform(0,-8*(1-open)));
            const string shape="M-3.3,-26 H3.3 L4,-23 2.09,-22 2.04,-12.9 8.34,-11.64 11.67,-6.3 5.08,-7.6 4.1,19.87 0,28.94 -4.1,19.87 -5.08,-7.6 -11.67,-6.3 -8.34,-11.64 -2.04,-12.9 -2.09,-22 -4,-23 Z";
            Ink.Shape(d,shape,swordInk,Ink.Pen(swordInk,3.47));
            Ink.Shape(d,shape,swordInk,Ink.Pen(swordPaper,1.42));
            Ink.Shape(d,"M-3.61,-5 L-2.16,-3.6 -2.16,18 0,27.5 -3.33,19 Z",steelEdge,null);
            Ink.Shape(d,"M0,-5.5 L.73,18 0,23 -.64,18 Z",Ink.B("F04729"),null);
            Ink.Shape(d,"M-9,-8.5 L-4,-10 0,-7 4,-10 9,-8.5 M-3,-24 H3 M-1.74,-14.6 H1.74",null,Ink.Pen("DFDFD9",.98));
            Ink.Shape(d,"M-1.73,-20 H1.73 M-1.73,-18.57 H1.73",null,Ink.Pen("D84327",1.17));
            d.Pop();d.Pop();
        }
        static void BladeIcon(DC d,bool split,double hover,double busy,double clock,double open){
            Ink.Dot(d,Shadow,0,2,30.12);
            if(split)PassBlade(d,open,hover);else SilentBlade(d,open,hover);
        }
    }
}
