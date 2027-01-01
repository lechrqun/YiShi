// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Windows;
using System.Windows.Media;
using P=System.Windows.Point;
using DC=System.Windows.Media.DrawingContext;

namespace YiShi {
    internal static partial class Magic {
        // Each trigram reads from its inner to its outer stroke. The carp
        // turn below Qian, and the other seven signs open out on two arcs.
        internal const string OriginNames="乾兑离震巽坎艮坤";
        internal static readonly string[] OriginBars={"111","110","101","100","011","010","001","000"};
        internal static readonly double[] OriginAngles={-90,-135,-180,-225,-45,0,45,90};
        static readonly Brush Snow=Ink.B("FAFAFA"),Carbon=Ink.B("0B0B0B");
        static void Twins(DC d,double r,double emerge,double rot){
            if(r<=.01)return;
            d.PushTransform(new RotateTransform(rot));
            d.PushTransform(new ScaleTransform(r/50,r/50));
            // Two distinct comma-shaped forms enter tangentially, with the
            // opposing eye held until the two negative spaces meet.
            for(int i=0;i<2;i++){
                Brush body=i==0?Carbon:Snow,eye=i==0?Snow:Carbon;
                d.PushTransform(new RotateTransform(180*i));
                double q=1-emerge;
                d.PushTransform(new TranslateTransform(-18*q,-12*q));
                d.PushTransform(new RotateTransform(-33*q,0,-25));
                Ink.Shape(d,"M0,-50 A50,50 0 0 0 0,50 A25,25 0 0 1 0,0 A25,25 0 0 0 0,-50 Z",body,Ink.Pen(body,.42));
                Ink.Dot(d,eye,0,-25,6.9*emerge);
                d.Pop();d.Pop();d.Pop();
            }
            Ink.Ring(d,null,Ink.Pen(Carbon,.98),50*emerge);
            d.Pop();d.Pop();
        }
        static void OriginButton(DC d,double x,double y,double scale,double hover,double t,double busy){
            d.PushTransform(new TranslateTransform(x,y));
            double k=scale*(1+.045*hover);
            d.PushTransform(new ScaleTransform(k,k));
            Ink.Dot(d,SumiShadow,0,1.4,28.8);
            Ink.Ring(d,Carbon,Ink.Pen(Snow,1.2),24.2);
            d.PushTransform(new RotateTransform(22.5));
            Ink.Shape(d,"M0,-24.25 A24.25,24.25 0 0 0 0,24.25 Z",Snow,null);
            Ink.Arc(d,Ink.Pen(Carbon,1),24.21,90,180);
            d.Pop();
            for(int j=0;j<8;j++){
                var pn=Square(j<4?Carbon:Snow,1.53);
                d.PushTransform(new RotateTransform(90+OriginAngles[j]));
                for(int i=0;i<3;i++){
                    double yy=-14.8-2.79*i;
                    if(OriginBars[j][i]=='1')Ink.Line(d,pn,-5,yy,5,yy);
                    else {Ink.Line(d,pn,-5,yy,-1,yy);Ink.Line(d,pn,1,yy,5,yy);}
                }
                d.Pop();
            }
            Ink.Ring(d,Snow,Ink.Pen(Carbon,.8),12.45);
            Twins(d,11.7,1,22.5+hover*33+busy*t*171);
            if(busy>0){
                Ink.Arc(d,Ink.Pen(Carbon,1.9),26.2,t*210,90);
                Ink.Arc(d,Ink.Pen(Snow,1.9),26.2,t*210+180,90);
            }
            d.Pop();d.Pop();
        }

        // Each carp is drawn along a curved spine, from the head to the
        // peduncle. A travelling bend drives the fins and the forked tail.
        sealed class Carp {
            readonly DC d;
            readonly Brush skin,rim,detail,fin;
            readonly double bend,side;
            readonly bool white;
            P Spine(double v){
                double m=1-v;
                double x=14*m*m*m-12*m*m*v-192*m*v*v-47*v*v*v;
                double y=-13*m*m*m-136*m*m*v-116*m*v*v+20*v*v*v;
                return new P(x+bend*v*v*v*2.93,y+side*v*v*1.45);
            }
            double Depth(double u){
                return 2.04+14.72*Math.Pow(Math.Max(0,Math.Sin(Math.PI*Math.Pow(u,.71))),.614)*(1-.17*u);
            }
            P Site(double u,double across){
                P at=Spine(u);Vector v=Spine(u+.001)-Spine(u-.001);v.Normalize();
                return at+new Vector(v.Y,-v.X)*across;
            }
            P Skin(double u,double q){return Site(u,q*Depth(u));}
            void Fin(double u,double v,double dir,double size,double rotate){
                P a=Skin(u,dir*.77);Vector chord=Spine(v)-Spine(u);
                double angle=Math.Atan2(-chord.Y,-chord.X)*180/Math.PI;
                d.PushTransform(new TranslateTransform(a.X,a.Y));
                d.PushTransform(new RotateTransform(angle+rotate+6.3*side));
                d.PushTransform(new ScaleTransform(size,-dir*size));
                const string shape="M0,0 C-4,-11 -17,-16 -29,-12 Q-22,-10 -18,-4 Q-20,-4 -23,-3 Q-14,-2 -10,4 Z";
                Ink.Shape(d,shape,fin,Ink.Pen(rim,1.22));
                for(int j=0;j<5;j++){
                    double k=j*.2;
                    var g=new StreamGeometry();
                    using(var c=g.Open()){
                        c.BeginFigure(new P(-2-k*7,-.12),false,false);
                        c.QuadraticBezierTo(new P(-11,-10+8*k),new P(-24+k*8,-11+k*9),true,false);
                    }
                    g.Freeze();d.DrawGeometry(null,Ink.Pen(rim,.5),g);
                }
                d.Pop();d.Pop();d.Pop();
            }
            void Tail(double u){
                if(u<=0)return;
                var q=Spine(1);
                d.PushTransform(new TranslateTransform(q.X,q.Y));
                d.PushTransform(new RotateTransform(-3.7*bend-1.72*side));
                d.PushTransform(new ScaleTransform(.845*u,1.048*u));
                const string outline="M-3,-2 C-1,10 -6,16 2,26 Q9,37 25,42 C15,34 13,27 14,22 Q22,35 36,33 Q46,32 53,38 C38,21 25,29 16,15 Q7,3 2,-4 Z";
                Ink.Shape(d,outline,fin,Ink.Pen(rim,1.15));
                Ink.Shape(d,"M-1,2 C3,18 -7,19 15,36 M1,1 C7,15 -1,23 18,37 M2,2 C12,12 4,26 18,35 M4,1 Q9,10 16,19 Q22,29 35,29 M3,0 Q10,13 18,21 Q26,26 40,29 M3,2 C7,7 13,31 36,31 M1,7 Q5,9 11,17",null,Ink.Pen(detail,.62));
                Ink.Shape(d,"M-2,0 C-2,20 -9,21 11,36 M5,1 C15,23 29,19 47,32",null,Ink.Pen(rim,.62));
                d.Pop();d.Pop();d.Pop();
            }
            void SideLine(double a,double b,double k0,double k1,double size,Brush shade){
                var g=new StreamGeometry();
                using(var c=g.Open()){
                    c.BeginFigure(Skin(a,k0),false,false);
                    for(int i=1;i<=23;i++){
                        double t=i/23.0;
                        c.LineTo(Skin(a+(b-a)*t,k0+(k1-k0)*t),true,false);
                    }
                }
                g.Freeze();d.DrawGeometry(null,Ink.Pen(shade,size),g);
            }
            void Gill(double u,double amp,double m,double w,Brush shade){
                var g=new StreamGeometry();
                using(var c=g.Open()){
                    c.BeginFigure(Skin(u,amp),false,false);
                    c.QuadraticBezierTo(Skin(Math.Min(1,u+m),0),Skin(u,-amp),true,false);
                }
                g.Freeze();d.DrawGeometry(null,Ink.Pen(shade,w),g);
            }
            internal Carp(DC dc,bool light,double p,double t){
                d=dc;white=light;
                skin=light?Ink.Fade(.86,"FFFFFF","EEEEED","FFFFFF","DADAD9"):Ink.Fade(2.53,"060606","131313","030303","222222");
                rim=light?Carbon:Ink.B("242424");
                detail=light?Ink.B("666664"):Ink.B("CFD0CF");
                fin=light?Ink.Fade(.83,"CACAC8","FFFFFF","F1F1EE"):Ink.Fade(1.05,"474745","101110","292927");
                bend=Math.Sin(t*3.64+(light?1.14:.042));side=Math.Sin(t*2.48);
                double length=Flow(p,.076,.298);
                if(length<=0)return;
                Tail(Flow(p,.247,.374));
                if(length>.416){
                    double size=Flow(length,.42,.71);
                    Fin(.296,.363,1,.76*size,4);
                    Fin(.256,.419,-1,.76*size,-12);
                }
                if(length>.823){
                    double size=Flow(length,.823,1);
                    Fin(.711,.862,1,.532*size,11);Fin(.702,.86,-1,.432*size,-9);
                }
                var body=new StreamGeometry();
                using(var c=body.Open()){
                    c.BeginFigure(Skin(0,1),true,true);
                    for(int i=1;i<=82;i++){
                        double u=i/82.0;
                        c.LineTo(Skin(u*length,1-(1-Flow(length,.883,1))*Math.Pow(u,4.74)),true,false);
                    }
                    for(int i=82;i>=0;i--){
                        double u=i/82.0;
                        c.LineTo(Skin(u*length,-1+(1-length)*Math.Pow(u,5)),true,false);
                    }
                    c.QuadraticBezierTo(new P(15.5,-10.9),Skin(0,1),true,false);
                }
                body.Freeze();d.DrawGeometry(skin,Ink.Pen(rim,1.43),body);

                if(length>.15){
                    d.PushOpacity(Flow(length,.15,.37));
                    for(int j=-1;j<=1;j+=2){
                        P eye=Skin(.105,j*.691);
                        Ink.Dot(d,white?Carbon:Snow,eye.X,eye.Y,2.375);
                        Ink.Dot(d,white?Snow:Carbon,eye.X+.28,eye.Y+.15,1.375);
                        Ink.Dot(d,Carbon,eye.X+.81,eye.Y+.25,.52);
                    }
                    Ink.Shape(d,"M13,-15 Q22,-13 23,-23 M12,-11 Q19,-4 27,-12",null,Ink.Pen(rim,.72));
                    d.Pop();
                }
                if(length>.34){
                    d.PushOpacity(Flow(length,.345,.56));
                    Gill(.24,.914,.083,.94,detail);Gill(.213,.79,.064,.55,detail);
                    d.Pop();
                }
                if(length>.58){
                    d.PushOpacity(Flow(length,.58,.87));
                    SideLine(.304,length*.97,.0,.07,1.12,detail);
                    SideLine(.413,length*.97,.12,.22,.55,detail);
                    for(int j=0;j<7;j++){
                        double q=.345+j*.071;
                        if(q+.052>length)break;
                        var g=new StreamGeometry();
                        using(var c=g.Open()){
                            double s=(j%2==0?.15:0);
                            for(double f=-.87+s;f<.66;f+=.36){
                                c.BeginFigure(Skin(q,f),false,false);
                                c.QuadraticBezierTo(Skin(q+.049,f+.19),Skin(q,f+.36),true,false);
                            }
                        }
                        g.Freeze();d.DrawGeometry(null,Ink.Pen(detail,.49),g);
                    }
                    d.Pop();
                }
            }
        }
        static void Origin(DC d,double cx,double cy,double scale,double t,double p,double end){
            if(p<=0||scale<=0)return;
            d.PushTransform(new TranslateTransform(cx,cy));d.PushTransform(new ScaleTransform(scale,scale));
            Xuan.Draw(d,Xuan.Kind.Twin,p,0,false);
            double dot=Flow(p,0,.077)*(1-Flow(p,.101,.228));
            if(dot>.001){
                var brush=Ink.Radial(.43,.37,"000000","030303","080808","121212","00111111");
                d.DrawEllipse(brush,null,new P(0,0),17*dot,18.13*dot);
            }
            double emerge=Flow(p,.067,.283);
            if(emerge>0){
                d.PushOpacity(Flow(p,.067,.146));
                double rotation=-204+Flow(p,.069,.497)*131+Flow(p,.38,.93)*77+.78*Math.Cos(t);
                d.PushTransform(new RotateTransform(rotation));
                d.PushTransform(new ScaleTransform(.918*emerge,.918*emerge));
                double k=Flow(p,.083,.38);
                for(int j=0;j<2;j++){
                    d.PushTransform(new RotateTransform(180*j));
                    d.PushTransform(new TranslateTransform((1-k)*-17,10*(1-k)));
                    new Carp(d,j==1,p,t);
                    d.Pop();d.Pop();
                }
                d.Pop();d.Pop();d.Pop();
            }
            for(int j=0;j<2;j++){
                double rad=74.1+Math.Sin(t+1.93*j)*.77;
                BrushArc(d,rad,179*j+18,148,2.27,Flow(p,.192,.497),Carbon);
                BrushArc(d,rad+3.6,180*j+39,113,1.21,Flow(p,.261,.536),Ink.B("6F6F6F"));
                BrushArc(d,rad+7,180*j+92,80,1.32,Flow(p,.333,.632),Ink.B("2A2A2A"));
            }
            // Three independent lines are written over the paired fish. The
            // eight trigrams then open like a fan, from Qian down to Kun.
            for(int j=0;j<8;j++){
                int order=Math.Abs((int)Math.Round((OriginAngles[j]+90)/45));
                double from=order==0?.277:.428+(order-1)*.087;
                double phase=Flow(p,from,from+(order==0?.235:.217));
                if(phase<=0)continue;
                double direction=j<4?-1:1;
                double a=OriginAngles[j]-(order==0?0:direction*19*(1-Flow(phase,0,.671)));
                double r=100.5-15*(1-Flow(phase,0,.75));
                Silk.Marks(d,OriginBars[j],a,Carbon,r,10.6,22.4,6.39,phase,false);
            }
            d.Pop();d.Pop();
        }
    }
}
