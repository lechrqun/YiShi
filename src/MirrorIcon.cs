// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Windows.Media;
using P=System.Windows.Point;
using DC=System.Windows.Media.DrawingContext;

namespace YiShi {
    internal static partial class Magic {
        public const string MirrorId="mirror-lake";
        static readonly Brush SeaPearl=Ink.Radial(.33,.27,"FFFFFF","F6FAFF","D4E9FF","90B7DE","FFF8FC");
        static readonly Brush Nacre=Ink.Fade(1.3,"ECFCFF","A4CFF2","A4A3DD","476E98","FBFFFF");
        static void MirrorFace(DC d,double hover,double phase,double busy){
            Ink.Dot(d,Shadow,0,2,31.5);
            Ink.Ring(d,Lake,Ink.Pen(Lake,3.6),23.9);
            Ink.Ring(d,Ink.Radial(.5,.34,"4067A3","172846","051329"),Ink.Pen(SeaPearl,1.26),24.2);
            Ink.Arc(d,Ink.Pen("6F90C6",1.14),21.5,195,150);
            Ink.Dot(d,MoonLight,0,-5,17);
            Ink.Dot(d,SeaPearl,0,-5.3,9.6);
            Ink.Dot(d,SeaPearl,-14.75,2.2,4.02);
            Ink.Dot(d,SeaPearl,14.9,1.15,3.26);
            Ink.Dot(d,SeaPearl,-11.85,-11.4,1.57);
            Ink.Dot(d,SeaPearl,11.91,-11.15,1.99);
            Ink.Shape(d,"M-21,8 Q-2,6 20,8 L9,8.5 Q4,10 -6,9 Z M-11,12 L5,11 10,12 -2,13 Z M-5,15 L7,14.25 2,16 Z M-3,18 L5,17.6 -1,19 Z",MoonIce,null);
            Ink.Shape(d,"M-16,11 L-12,11 M10,14 L14,14 M-9,16 L-6,16",null,Ink.Pen("88B9E4",1.2));
            if(busy>0)Ink.Arc(d,Ink.Pen(SeaPearl,1.7),27,phase*190,104);
        }
        static void PearlShell(DC d,double open,double hover){
            Ink.Dot(d,Shadow,0,2,30);
            double k=.55+.45*open;
            d.PushTransform(new ScaleTransform(1,k,0,13));
            const string shell="M-7,18 Q-28,1 -23,-6 Q-26,-14 -16,-14 Q-14,-23 -5,-19 Q0,-26 6,-19 Q14,-23 16,-14 Q26,-14 23,-6 Q28,1 7,18 Z";
            Ink.Shape(d,shell,Nacre,Ink.Pen(Lake,4.45));
            Ink.Shape(d,shell,Nacre,Ink.Pen(MoonIce,1.44));
            Ink.Shape(d,"M-22,-5 Q-16,-4 -6,9 L-11,4 Z M-16,-13 Q-9,-6 -5,6 Z M-5,-18 Q-1,-10 -2,5 Z M6,-18 Q1,-11 2,5 Z M16,-13 Q9,-7 5,6 Z M22,-5 Q12,0 6,9 Z",Ink.B("255882"),Ink.Pen("456F9C",1.14));
            d.Pop();
            double y=6-8.5*open-1.4*hover;
            Ink.Dot(d,MoonLight,0,y,19);
            d.DrawEllipse(SeaPearl,Ink.Pen(Lake,1.91),new P(0,y),9.55,9.55);
            Ink.Star(d,Brushes.White,-4.46,y-4.8,3.7,0);
            const string lip="M-25,1 C-12,10 12,10 25,1 Q15,19 5,18 Q2,22 0,22 Q-2,22 -5,18 Q-15,19 -25,1 Z";
            Ink.Shape(d,lip,Lake,Ink.Pen(Lake,4.15));
            Ink.Shape(d,lip,Ink.Fade(1.45,"1B3754","638CBB","D8F3FF"),Ink.Pen(SeaPearl,1.65));
            Ink.Shape(d,"M-13,11 Q0,16 13,11 Q1,21 -13,11 Z",MoonIce,null);
        }
    }
}
