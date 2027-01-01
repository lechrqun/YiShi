// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Windows.Media;
using DC=System.Windows.Media.DrawingContext;
using P=System.Windows.Point;

namespace YiShi {
    internal static partial class Magic {
        public const string MoonId="moon-tide";
        static readonly Brush MoonSky=Ink.Radial(.44,.32,"5891AD","234465","102341","041325");
        static readonly Brush MoonRim=Ink.Fade(1.22,"FFFFFF","92D8FC","4F7297","E9FDFF","A2DFFC");
        static readonly Brush MoonIce=Ink.Radial(.34,.22,"FFFFFF","F9FEFF","CEEDFD","A1D3ED","F5FEFF");
        static readonly Brush MoonLight=Ink.Radial(.5,.5,"C5CFFFFF","4464C7FF","002596DC");
        static readonly Brush Lake=Ink.B("081932");
        static void MoonOrb(DC d,double hover,double phase,double busy){
            Ink.Dot(d,Shadow,0,2,31.5);
            Ink.Ring(d,MoonSky,Ink.Pen(Lake,2.41),24.25);
            Ink.Ring(d,null,Ink.Pen(MoonRim,1.28),24.48);
            d.PushClip(new EllipseGeometry(new P(),23.51,23.51));
            Ink.Dot(d,MoonLight,0,-4,23);
            Ink.Dot(d,MoonIce,0,-4.66,13.25);
            Ink.Shape(d,"M-10.8,-8.6 Q-8.1,-9 -8.7,-12.3 Q-6.2,-10.2 -5.9,-12.4 L-3,-12.6 -4.5,-7.8 -3.5,-4 -5.6,-1 Q-9.9,-1 -10.8,-8.6 Z M3.4,-11.2 Q9.5,-14 10.7,-9.65 L8.3,-7 6.1,-7 5.1,-9.4 Z",Ink.B("506DAAD4"),null);
            Ink.Shape(d,"M-26,-2 L-21,-5 -17,-3 -14,-5 -9,1 -7,.4 -2,6 4,7 13,1 15,2 20,-5 25,-3 28,14 -26,14 Z",Ink.B("284E74"),null);
            Ink.Shape(d,"M-26,.2 L-17,3 -13,2 -8,6 -5,6 0,8 12,5 15,2 19,3 25,.2 27,27 -26,27 Z",Lake,null);
            Ink.Shape(d,"M-22,12 L-12,11.5 M-9,14.7 L12,14.7 M-2,18.6 L5,18.6 M9,11.7 L17,11.7",null,Ink.Pen("74BDE9",1.25));
            Ink.Shape(d,"M-20,9 Q-4,7.25 19,9 Q3,10.4 -20,9 Z M-7,12 L6,11 1,13 Z M-4,15 L3,14 1,16 Z M-2,18.7 L3,18 0,19.7 Z",Ink.B("EEFFFF"),null);
            Ink.Star(d,Brushes.White,15,-10,2.34+.5*hover,0);
            Ink.Star(d,Brushes.White,-14,-13,1.66,0);
            d.Pop();
            if(busy>0){
                Ink.Arc(d,Ink.Pen("B5EDFF",1.6),26.44,phase*205,88);
                Ink.Arc(d,Ink.Pen("F3FCFF",1.55),26.44,phase*205+151,43);
            }
        }
        static void MoonSkiff(DC d,double open,double hover,double t,double busy){
            d.PushTransform(new RotateTransform((open-1)*-21-hover*3.3+busy*3.8*Math.Sin(t*3.7)));
            Ink.Dot(d,Shadow,0,3,27);
            Ink.Dot(d,MoonLight,0,-1,27);
            const string hook="M-17,4 L-14,-12 Q-13,-18 -6,-17 L-2,-17 -2,-12";
            Ink.Shape(d,hook,null,Ink.Pen(Lake,4.36));
            Ink.Shape(d,hook,null,Ink.Pen("C2EAFF",1.65));
            const string canopy="M-5,7 C-4,-4 4,-8 11,-6 Q16,-5 17,6 L11,11 -5,10 Z";
            Ink.Shape(d,canopy,Lake,Ink.Pen(Lake,3.4));
            Ink.Shape(d,canopy,Ink.Fade(1.51,"84CCEA","234768","082143"),Ink.Pen("DDF6FF",1.18));
            Ink.Shape(d,"M6,7 C7,-7 14,-11 17,5 L11,9 Z",Lake,Ink.Pen("B6DCFA",1.16));
            Ink.Shape(d,"M.4,7 Q1,-2 7,-5.3",null,Ink.Pen("88C0E0",1.15));
            const string hull="M-26,-8.2 Q-20,5.3 -2.8,6.1 Q16,6.9 25.8,-8 Q20.3,13.8 1.6,16 Q-20.1,16.6 -26,-8.2 Z";
            Ink.Shape(d,hull,MoonIce,Ink.Pen(Lake,3.75));
            Ink.Shape(d,hull,MoonIce,Ink.Pen("FFFFFF",1.07));
            Ink.Shape(d,"M-17,5 Q-2,14 17,4 C10,12 -5,17 -17,5 Z",Ink.B("3C739C"),null);
            Ink.Shape(d,"M-20,18 Q-5,16 19,18 M-10,21.5 L8,21.5",null,Ink.Pen(Lake,3.65));
            Ink.Shape(d,"M-20,18 Q-5,16 19,18 M-10,21.5 L8,21.5",null,Ink.Pen("A8E6FA",1.35));
            Ink.Star(d,Lake,15,-14,5.5,7);
            Ink.Star(d,Brushes.White,15,-14,3.75,7);
            d.PushTransform(new RotateTransform((open-1)*34+hover*5,-2,-16));
            Ink.Dot(d,Ink.Radial(.5,.5,"FBFFE4AD","D6FFB845","00FDB554"),-2,-8,12*open);
            d.DrawEllipse(Ink.Fade(0,"E99238","FFFACF","F9B24C"),Ink.Pen("482913",1.28),new P(-2,-8),4.2,5.28);
            Ink.Shape(d,"M-5,-13 L1,-13 M-5,-3 L1,-3 M-2,-3 L-2,.35",null,Ink.Pen("F3A944",1.78));
            d.Pop();d.Pop();
        }
    }
}
