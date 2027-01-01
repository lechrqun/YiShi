// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Windows.Media;
using DC=System.Windows.Media.DrawingContext;
using P=System.Windows.Point;

namespace YiShi {
    internal static partial class Magic {
        public const string RiverId="river-scroll";
        static void RiverOrb(DC d,double hover,double phase,double busy){
            Ink.Dot(d,SumiShadow,0,1.9,30.1);
            Ink.Ring(d,Paper,Ink.Pen(Paper,1.5),24.7);
            d.PushClip(new EllipseGeometry(new P(),23.84,23.84));
            Ink.Ring(d,Ink.Fade(1.63,"0D1518","858E91","E6EAEB","485458"),null,25);
            Ink.Dot(d,Ink.B("FFFFFD"),0,-5.3,14.88);
            Ink.Shape(d,"M-25,-14 L-19,-10 -17,-11 -9,1 -8,-1 -3,6 0,9 7,2 9,4 17,-7 20,-3 25,-10 26,10 -25,10 Z",Ink.Fade(1.57,"0A1012","9FA7A7","F6F6F3"),null);
            Ink.Shape(d,"M-26,-7 L-20,-3 -17,-4 -13,3 -12,0 -7,6 -13,7 -6,10 -25,10 Z M8,9 L16,1 17,3 25,-5 26,11 Z",Carbon,null);
            Ink.Shape(d,"M-23,-13 Q-20,-11 -8,-8 Q-20,-9 -23,-13 Z M7,-9 Q13,-10 22,-17 Q20,-13 7,-9 Z M-4,10 L6,10 1,12 12,13 2,14 8,16 -8,18 -2,15 -15,14 -1,13 -10,12 2,11 Z",Snow,null);
            Ink.Shape(d,"M-8,-8 Q-4,-8 -2,-5 Q0,-9 6,-9 Q0,-7 -1,-3 Q-4,-7 -8,-8 Z M2,-12 Q4,-12 6,-11 L11,-14 Q7,-11 6,-9 Z",Carbon,null);
            d.Pop();
            BrushArc(d,23.6,181,359,2.4,1,Carbon);
            BrushArc(d,21.99,133,127,1.3,1,Carbon);
            BrushArc(d,24.46,12,125,.9,1,Carbon);
            if(busy>0){
                Ink.Arc(d,Ink.Pen(Carbon,1.81),26.61,phase*205,82);
                Ink.Arc(d,Ink.Pen(Paper,1.46),26.61,phase*205+155,52);
            }
        }
        static void RiverSkiff(DC d,double open,double hover,double t,double busy){
            d.PushTransform(new RotateTransform((open-1)*-15-hover*2.8+busy*2*Math.Sin(t*3.7)));
            Ink.Dot(d,Ink.Radial(.5,.5,"5410161B","35181818","00101010"),0,6,28.5);
            Ink.Dot(d,Ink.Radial(.5,.5,"FEFFFE","FEFEFB","EEEFEF","52EDEFEF","00FFFFFF"),0,-1,24.7);
            const string cloak="M2,-14 L6,-13 7,-11 9,-10 11,-4 10.9,-1 8,-1 6,-6 7,0 11,5 8,7 8,10 5,10 4,6 0,7 -2,10 -5,10 -4,8 -10,7 -16,8 Q-5,4 -2,-4 Q-12,2 -22,-1 Q-9,-4 -2,-10 L2,-12 Z";
            const string hat="M-6,-16 L4,-22.2 13,-13.2 Q4,-16 -6,-16 Z M1,-16 L7,-15.7 7,-11 2,-11 Z";
            const string sword="M8,-4 L22,9 12,2 10,2 11,1 Z";
            var border=Ink.Pen(Snow,2.6);
            foreach(string p in new[]{sword,cloak,hat})Ink.Shape(d,p,Carbon,border);
            foreach(string p in new[]{sword,cloak,hat})Ink.Shape(d,p,Carbon,null);
            Ink.Shape(d,"M-15,-2 L1,-10 -6,-4 Z M-8,6 L3,-5 -2,4 Z M4,-5 L7,4 5,3 Z M-1,-17 L3,-21 7,-18 Z",Ink.B("596065"),null);
            const string silk="M3,-13 C-8,-7 -15,-18 -25,-11 C-17,-21 -9,-11 3,-13 Z M3,-12 C-2,-9 -14,-12 -18,-9 Q-8,-10 -4,-9 Z";
            Ink.Shape(d,silk,null,Ink.Pen(Paper,1.15));Ink.Shape(d,silk,Ink.B("C42016"),null);
            const string hull="M-26,2 Q-18,9 -5,8.5 Q10,10 25,2 Q21,16 2,16 Q-18,16 -26,2 Z";
            Ink.Shape(d,hull,Carbon,Ink.Pen(Snow,3.4));Ink.Shape(d,hull,Carbon,null);
            Ink.Shape(d,"M-21,7 Q-4,15 19,7 Q2,16 -21,7 Z M-10,13 L10,12 3,14 Z",Snow,null);
            const string water="M-21,18 Q-7,16 20,18 M-12,21 L8,21";
            Ink.Shape(d,water,null,Ink.Pen(Paper,3.4));Ink.Shape(d,water,null,Ink.Pen(Carbon,1.26));
            d.Pop();
        }
    }
}
