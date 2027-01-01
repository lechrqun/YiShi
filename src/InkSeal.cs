// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Windows;
using System.Windows.Media;
using P=System.Windows.Point;
using DC=System.Windows.Media.DrawingContext;

namespace YiShi {
    internal static partial class Magic {
        // Two inks only. The octants use the Later Heaven order, with solid
        // and divided strokes square-ended as in printed hexagrams.
        static readonly Brush Paper=Ink.B("FBFBFB");
        static readonly Brush Sumi=Ink.B("101010");
        static readonly Brush SumiShadow=Ink.Radial(.5,.5,"60000000","60000000","60000000","60000000","60000000","60000000","60000000","60000000","48000000","00000000");
        static Pen Square(Brush ink,double size){
            var p=new Pen(ink,size){StartLineCap=PenLineCap.Flat,EndLineCap=PenLineCap.Flat};
            p.Freeze();return p;
        }
        static void Symbol(DC d,int i,double start,double pitch,double half,Pen pen,double u){
            if(u<=0)return;
            d.PushTransform(new RotateTransform(i*45));
            for(int k=0;k<3;k++){
                double y=-start-k*pitch;
                double a=Ease(Seg(u,k*.267,k*.267+.466));
                if(a<=0)break;
                if(Lines[i][k]=='1')Stroke(d,pen,new P(-half,y),new P(half,y),a);
                else{
                    double gap=half*.189;
                    Stroke(d,pen,new P(-half,y),new P(-gap,y),a*2);
                    Stroke(d,pen,new P(gap,y),new P(half,y),a*2-1);
                }
            }
            d.Pop();
        }
        static Geometry Sector(double r,double from,double value){
            var g=new StreamGeometry();
            using(var c=g.Open()){
                c.BeginFigure(new P(),true,true);
                c.LineTo(Ink.Polar(r,from),true,false);
                c.ArcTo(Ink.Polar(r,from+360*value),new Size(r,r),0,value>.5,SweepDirection.Clockwise,true,false);
            }
            g.Freeze();return g;
        }
        static void YinYang(DC d,double r,double u,double turn){
            if(u<=0)return;
            d.PushTransform(new RotateTransform(turn));d.PushTransform(new ScaleTransform(r/50,r/50));
            if(u<1)d.PushClip(Sector(52,-90,u));
            Ink.Ring(d,Paper,null,50);
            Ink.Shape(d,"M0,-50 A50,50 0 0 0 0,50 A25,25 0 0 1 0,0 A25,25 0 0 0 0,-50 Z",Sumi,null);
            Ink.Dot(d,Paper,0,-25,6.2);
            Ink.Dot(d,Sumi,0,25,6.2);
            Ink.Ring(d,null,Ink.Pen(Sumi,1.2),50);
            if(u<1)d.Pop();
            d.Pop();d.Pop();
        }
        static void MonoButton(DC d,double x,double y,double scale,double hover,double phase,double busy,string id){
            d.PushTransform(new TranslateTransform(x,y));double k=scale*(1+.052*hover);
            d.PushTransform(new ScaleTransform(k,k));
            Ink.Dot(d,SumiShadow,0,1.6,28.4);
            bool dark=id==InkId||id==GoldId||id==ChalkId;
            Brush fore=dark?Paper:Sumi,body=dark?Sumi:Paper;
            if(id==LineId){
                d.DrawEllipse(Paper,Ink.Pen(Sumi,1.6),new P(0,-24),4.1,4.1);
                Ink.Dot(d,Sumi,0,-24.9,1.63);
                Ink.Ring(d,Paper,Ink.Pen(Sumi,1.13),23.6);
                Ink.Ring(d,null,Ink.Pen(Sumi,.71),21.68);
                Ink.Arc(d,Ink.Pen(Sumi,1.38),24.77,37,106);
            }else if(id==ChalkId){
                Ink.Shape(d,"M-9.7,-23 L9.7,-23 23,-9.7 23,9.7 9.7,23 -9.7,23 -23,9.7 -23,-9.7 Z",Sumi,Ink.Pen(Paper,1.16));
                for(int j=0;j<8;j++){
                    d.PushTransform(new RotateTransform(j*45+22.5));
                    Ink.Shape(d,"M0,-23 L1.48,-19 0,-17 -1.48,-19 Z",Paper,null);
                    d.Pop();
                }
            }else if(id==GoldId){
                // Five lobes in monochrome anticipate the five enamel colours.
                Ink.Ring(d,Sumi,Ink.Pen(Paper,1),21.92);
                for(int j=0;j<5;j++){
                    P p=Ink.Polar(13.8,j*72-90);
                    d.DrawEllipse(Sumi,Ink.Pen(Paper,1.32),p,13.2,13.2);
                }
                Ink.Ring(d,Sumi,null,22);
                for(int j=0;j<5;j++){
                    P p=Ink.Polar(23.3,j*72-90);
                    Ink.Dot(d,Paper,p.X,p.Y,1.54);
                }
            }else{
                Ink.Ring(d,body,Ink.Pen(fore,.76),23.2);
                BrushArc(d,23.45,dark?75:-125,347,3.85,1,fore);
                BrushArc(d,25.35,dark?103:-160,268,1.55,1,fore);
                BrushArc(d,26.62,dark?150:-80,107,1,1,fore);
                for(int j=0;j<4;j++){
                    P p=Ink.Polar(26.4+j%2,dark?27+j*7:137+j*7);
                    Ink.Dot(d,fore,p.X,p.Y,j==2?1.12:.62);
                }
            }
            var narrow=Square(fore,id==LineId?1.36:1.6);
            for(int i=0;i<8;i++)Symbol(d,i,14.32,2.64,4.91,narrow,1);
            Ink.Ring(d,Paper,null,11.93);
            YinYang(d,11.35,1,(id==InkId?180:0)+hover*24+busy*phase*165);
            if(busy>0){
                Ink.Arc(d,Ink.Pen(Sumi,1.95),25.88,phase*220,93);
                Ink.Arc(d,Ink.Pen(Paper,1.35),25.1,phase*220,92);
            }
            d.Pop();d.Pop();
        }
        public static void Seal(DC d,double cx,double cy,double scale,double t,double p,double end,bool dark){
            if(p>0)SumiPainting.Draw(d,cx,cy,scale,p,dark,0);
        }
    }
}
