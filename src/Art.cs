// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using P=System.Windows.Point;
using DC=System.Windows.Media.DrawingContext;

namespace YiShi {
    internal static partial class Magic {
        static readonly Brush Pearl=Ink.Fade(.65,"FFFDE0","FFCF7D","FFF3C3","C68855");
        static readonly Brush Violet=Ink.Radial(.32,.12,"55518A","2D2C61","181A3B","101126");
        static readonly Brush Indigo=Ink.Radial(.28,.09,"436060","253954","192A44","0D1831");
        static readonly Brush Rim=Ink.Fade(1.2,"FFF5D1","CCBDFF","8275DB","5864BB","CFD8FF");
        static readonly Brush LightRim=Ink.Fade(1.2,"FFFAC5","A0FBFA","68E4F6","838FE5","D3F4FF");
        static readonly Brush Glow=Ink.Radial(.5,.5,"BBAC95FF","609E82FF","00706BE2");
        static readonly Brush Sun=Ink.Radial(.5,.5,"FFFFEDAA","70FFC66D","00FCA749");
        static readonly Brush Halo=Ink.Radial(.5,.5,"C58873F8","603426A8","00342297");
        static readonly Brush Shadow=Ink.Radial(.5,.5,"D0000217","BE01031A","9E01031A","6505081E","0003041A");
        static readonly Brush Teal=Ink.Radial(.5,.5,"FEA4FFF6","526AE5FC","003FF5EC");
        public static void Wand(DC d,double x,double y,double scale,bool active,double hover,double phase,double busy){
            if(active){Translated(d,WandId,x,y,scale,hover,phase,busy);return;}
            d.PushTransform(new TranslateTransform(x,y)); d.PushTransform(new ScaleTransform(scale,scale));
            Ink.Dot(d,Shadow,0,2.5,31);
            if(hover>.01 || busy>0){
                d.PushOpacity(Win.Limit(.46+hover*.48+busy*.2,0,1));
                Ink.Dot(d,Halo,0,0,32.5);
                d.Pop();
            }
            double grow=1+.05*hover;
            d.PushTransform(new ScaleTransform(grow,grow));
            Ink.Ring(d,Ink.B("101025"),Ink.Pen("81101E40",1.6),24.4);
            Ink.Ring(d,Violet,Ink.Pen(Rim,1.15),23.65);
            Ink.Arc(d,Ink.Pen("BAFCE8B9",.85),21.3,138,98);
            Ink.Arc(d,Ink.Pen("737CCEFF",.75),21.2,-37,116);
            Ink.Dot(d,Ink.B("E1DFFF"),-13.1,-5.3,.86);
            Ink.Dot(d,Ink.B("B7B8FF"),-5.6,-15.5,.72);
            Ink.Dot(d,Ink.B("A6C9E9"),11.8,4.8,.8);
            Ink.Dot(d,Ink.B("B09E9CF8"),-.4,13.6,.78);
            Ink.Dot(d,Ink.B("D4B1FF"),-16,4,.68);
            Ink.Dot(d,Ink.B("FFD6A6"),4.2,16.1,.6);
            Ink.Star(d,Ink.B("C5BDFF"),-8,-9,4.05,8);
            Ink.Star(d,Ink.B("94FFFA"),10.7,9.4,3.8,9);
            Ink.Star(d,Ink.B("FFE7B6"),-15.3,-1,1.6,8);
            Ink.Dot(d,Glow,5.8,-6.1,15.9);
            d.PushTransform(new RotateTransform(43+hover*3+busy*Math.Sin(phase*4)*3));
            Ink.Shape(d,"M-2.15,-5.2 L-1.42,15.4 Q0,18.3 1.42,15.4 L2.15,-5.2 Z",Ink.Fade(0,"917BCD","FFFBE6","CFD8FF","997BDE"),Ink.Pen("131434",1.2));
            Ink.Shape(d,"M-1.45,5 L-1.23,15 Q0,17.55 1.25,15 L1.55,5 Z",Ink.Fade(.23,"9C79DF","CEB9FF","8464D2"),Ink.Pen("F9DFA8",.7));
            Ink.Line(d,Ink.Pen("FFE7A5",1),-1.2,8,1.34,6.85);
            Ink.Line(d,Ink.Pen("FFE7A5",1),-1.25,11.7,1.34,10.48);
            Ink.Dot(d,Pearl,0,15.95,1.5);
            Ink.Shape(d,"M-3.6,-7 L-2.5,-2.8 L2.5,-2.8 L3.6,-7 L0,-5.4 Z",Pearl,null);
            Ink.Line(d,Ink.Pen("FFF5CA",1.25),-2.1,-1.5,2.1,-1.5);
            d.Pop();
            double pulse=1+.08*Math.Sin(phase*4);
            Ink.Dot(d,Sun,6.6,-7.25,10.7*pulse);
            Ink.Star(d,Ink.B("FFCE74"),6.6,-7.25,10.2*pulse,9);
            Ink.Star(d,Ink.B("FFF9D5"),6.6,-7.25,8.55*pulse,9);
            Ink.Star(d,Ink.B("FFFFFF"),6.6,-7.25,4.7*pulse,54);
            Ink.Dot(d,Ink.B("FFFFFF"),6.6,-7.25,1.65);
            if(busy>0){
                Ink.Arc(d,Ink.Pen("9BF7FF",1.8),25.45,phase*185,42);
                Ink.Arc(d,Ink.Pen(Pearl,1.6),25.45,phase*185+153,16);
            }
            d.Pop();d.Pop();d.Pop();
        }

    }
}
