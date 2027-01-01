// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Windows;
using System.Windows.Media;
using P=System.Windows.Point;
using DC=System.Windows.Media.DrawingContext;

namespace YiShi {
    internal static partial class Magic {
        static readonly Brush White=Ink.Fade(.8,"FFFFFF","F4F4F4","DDDDDD");
        static readonly Brush Night=Ink.Radial(.37,.25,"282828","141414","050505");
        static readonly Brush DiskTao=Ink.Radial(.5,.5,"ED0E211F","ED112A28","ED091C1C","EF101F20","ED131E20","9A112726","00061018");
        static readonly string[] ElementsInk={"FFA38A","FFDC88","FFFCF1","91D8FF","8AF4BF"};
        static readonly FontFamily Script=new FontFamily("STXingkai, STKaiti, KaiTi, SimSun, Microsoft YaHei UI");
        static readonly FontFamily Song=new FontFamily("STSong, SimSun, Microsoft YaHei UI");
        static void Trigram(DC d,int index,double radius,double width,double pitch,Pen pen,double u){
            if(u<=0)return;
            d.PushTransform(new RotateTransform(index*45));
            for(int j=0;j<3;j++){
                double f=Seg(u, j*.25, .5+j*.25); if(f<=0)break;
                double y=-radius-j*pitch,w=width/2;
                if(Lines[index][j]=='1')Stroke(d,pen,new P(-w,y),new P(w,y),f);
                else{
                    double gap=width*.122;
                    Stroke(d,pen,new P(-w,y),new P(-gap,y),Math.Min(1,f*2));
                    Stroke(d,pen,new P(gap,y),new P(w,y),Math.Max(0,f*2-1));
                }
            }
            d.Pop();
        }
        static void Taiji(DC d,double r,double u,double turn,bool small){
            if(u<=0)return;
            d.PushTransform(new RotateTransform(turn));
            d.PushTransform(new ScaleTransform(r/20,r/20));
            if(u<1){
                var g=new StreamGeometry();
                using(var c=g.Open()){
                    c.BeginFigure(new P(),true,true);
                    c.LineTo(new P(0,-21),true,false);
                    c.ArcTo(Ink.Polar(21,-90+360*u),new Size(21,21),0,u>.5,SweepDirection.Clockwise,true,false);
                }
                g.Freeze();d.PushClip(g);
            }
            Ink.Ring(d,Night,null,20);
            Ink.Shape(d,"M0,-20 A20,20 0 0 1 0,20 A10,10 0 0 1 0,0 A10,10 0 0 0 0,-20 Z",White,null);
            Ink.Dot(d,White,0,-10,3.05);
            Ink.Dot(d,Ink.B("080808"),0,10,3.05);
            if(u<1)d.Pop();
            Sweep(d,20,-90,360,u,Ink.Pen(small?White:Metal,small?1.3:1.1),small?null:WarmLight);
            d.Pop();d.Pop();
        }
        static void Bagua(DC d,double u,double t){
            // A seal drawn from the taiji outwards. The pentagon and pentagram
            // follow the generating and controlling cycles respectively.
            Taiji(d,17.9,Ease(Seg(u,0,.345)), -26+36*Ease(Seg(u,.05,.64))+6*Math.Sin(t*.8),false);
            Sweep(d,19.55,90,-360,Seg(u,.06,.43),Ink.Pen("B1FFDC99",.7),null);
            var nodes=new P[6];var star=new P[6];
            for(int i=0;i<=5;i++){
                nodes[i]=Ink.Polar(66,-90+i*72);
                star[i]=Ink.Polar(66,-90+i*144);
            }
            double poly=Seg(u,.105,.67),pent=Seg(u,.17,.79);
            Trace(d,nodes,Ink.Pen("7068D0AD",3.1),poly,null);
            Trace(d,nodes,Ink.Pen("FFDBBA",.92),poly,WarmLight);
            Trace(d,star,Ink.Pen("5BFFE4AC",3.9),pent,null);
            Trace(d,star,Ink.Pen(Metal,1.15),pent,WarmLight);
            Sweep(d,66,-90,360,poly,Ink.Pen("88F2DBA3",.65),null);
            Sweep(d,84,-90,-360,Seg(u,.22,.79),Ink.Pen(Jade,.86),Mint);
            Sweep(d,87,90,360,Seg(u,.29,.865),Ink.Pen("B2FFF3CE",.52),null);
            var gold=Ink.Pen(Metal,3.05);
            var stroke=Ink.Pen("A4D1C195",.68);
            for(int j=0;j<8;j++){
                double a=j*45-90;
                double v=Seg(u,.28+.064*j,.51+.064*j);
                if(v<=0)continue;
                Trace(d,new[]{Ink.Polar(88,a-22.5),Ink.Polar(124,a-22.5),Ink.Polar(135,a-22.5)},stroke,v,null);
                Trigram(d,j,94.3,27,6.45,gold,Seg(v,.05,.88));
                Glyph(d,Names.Substring(j,1),Ink.Polar(122,a),13.5,"FFF0C5",Seg(v,.55,1));
                for(int k=-1;k<=1;k+=2){
                    P p=Ink.Polar(122,a+k*12.8);
                    Ink.Gem(d,Metal,null,p.X,p.Y,1.53*v);
                    Sweep(d,122,a+k*5.9,k*4.4,v,stroke,null);
                }
            }
            for(int i=0;i<5;i++){
                double v=Seg(u,.1+.111*i,.25+.111*i);if(v<=0)continue;
                var c=nodes[i];
                d.PushTransform(new TranslateTransform(c.X,c.Y));
                Ink.Dot(d,i==0 || i==1?WarmLight:i==4?Mint:Frost,0,0,21*v);
                Ink.Dot(d,Ink.B("0C2122"),0,0,13.15*Ease(v));
                Sweep(d,13.1,-90,360,v,Ink.Pen(ElementsInk[i],1.1),null);
                Sweep(d,15,30,-232,v,Ink.Pen("99FBF0D1",.54),null);
                Glyph(d,Elements[i],new P(0,-.15),15.35,ElementsInk[i],Seg(v,.25,1));
                d.Pop();
            }
        }

        static void SealText(DC d,P p,string ch,double size,Brush ink,FontFamily face,double u){
            if(u<=0)return;
            var txt=Ink.Words(ch,size,ink,false,1,face);
            if(u<1)d.PushClip(new RectangleGeometry(new Rect(p.X-size,p.Y-size*.72,size*2,size*1.44*u)));
            d.DrawText(txt,new P(p.X-txt.Width*.5,p.Y-txt.Height*.5));
            if(u<1)d.Pop();
        }

        static void BrushArc(DC d,double r,double start,double span,double width,double u,Brush ink){
            if(u<=0)return;
            int n=Math.Max(3,Win.Px(Math.Abs(span)*u*.78));
            var g=new StreamGeometry();
            using(var c=g.Open()){
                c.BeginFigure(Ink.Polar(r,start),true,true);
                for(int j=0;j<=2*n;j++){
                    bool outer=j<=n;
                    double v=(outer?j:2*n-j)/(double)n;
                    double q=v*u;
                    double press=(.44+.47*Math.Sin(.5+3.06*q)+.075*Math.Sin(q*16.1))*(1-Math.Pow(v,10));
                    double weight=width*Math.Max(.018,press);
                    double radial=r+(outer?.5:-.5)*weight+.165*Math.Sin(q*26)*Math.Min(width,1);
                    c.LineTo(Ink.Polar(radial,start+q*span),true,false);
                }
            }
            g.Freeze();d.DrawGeometry(ink,null,g);
        }

        static void Classic(DC d,double cx,double cy,double scale,double t,double u,double end){
            d.PushTransform(new TranslateTransform(cx,cy));d.PushTransform(new ScaleTransform(scale,scale));
            double breadth=Ease(Seg(u,0,.44));Ink.Dot(d,DiskTao,0,0,181*breadth);
            Compass(d,u,t,Metal,WarmLight);Bagua(d,u,t);
            if(end>0){
                d.PushOpacity(Win.Limit(end,0,1));Ink.Ring(d,null,Ink.Pen("AEFFF9E1",1.03),144+(1-end)*30);
                d.Pop();
            }
            d.Pop();d.Pop();
        }
    }
}
