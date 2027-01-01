// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using DC=System.Windows.Media.DrawingContext;
using P=System.Windows.Point;
using V=System.Windows.Vector;
namespace YiShi {
    internal sealed partial class Friends {
        // The stroke head moves in distance along a curve, even when a path
        // combines long lines with very short Bézier handles. Each MoveTo
        // starts a new contour; the pen stays up between disconnected marks.
        sealed class Engraving {
            readonly Geometry full;
            readonly P[] point;
            readonly bool[] move;
            readonly double[] distance;
            readonly double length;
            internal Engraving(string path){
                full=PathOf(path);
                var pts=new List<P>();var up=new List<bool>();
                foreach(var figure in full.GetFlattenedPathGeometry(.105,ToleranceType.Absolute).Figures){
                    pts.Add(figure.StartPoint);up.Add(true);
                    foreach(var segment in figure.Segments){
                        var poly=segment as PolyLineSegment;
                        if(poly!=null)foreach(P v in poly.Points){pts.Add(v);up.Add(false);}
                        else if(segment is LineSegment){pts.Add(((LineSegment)segment).Point);up.Add(false);}
                        else throw new NotSupportedException(segment.GetType().Name);
                    }
                    if(figure.IsClosed){pts.Add(figure.StartPoint);up.Add(false);}
                }
                point=pts.ToArray();move=up.ToArray();
                distance=new double[point.Length];
                for(int j=1;j<point.Length;j++){
                    if(!move[j])length+=(point[j]-point[j-1]).Length;
                    distance[j]=length;
                }
            }
            internal Geometry Until(double progress,out P tip){
                tip=point[point.Length-1];
                if(progress>=.99995)return full;
                double end=progress*length;
                var trace=new StreamGeometry();
                using(var g=trace.Open()){
                    for(int i=0;i<point.Length;i++){
                        P v=point[i];
                        if(move[i]){g.BeginFigure(v,false,false);continue;}
                        if(distance[i]>=end){
                            double z=distance[i]-distance[i-1];
                            tip=z>.00001?point[i-1]+(v-point[i-1])*((end-distance[i-1])/z):v;
                            g.LineTo(tip,true,false);break;
                        }
                        g.LineTo(v,true,false);
                    }
                }
                trace.Freeze();return trace;
            }
        }
        const string Gilt="FFF1BC/E6B367/FFEFAD/A86D38/FFE6A7",Glimmer="FFF3BB",Ivory="FFFCE9";
        const string Silver="E5FCFF/93C6FF/F5F7FF/988EE9/C6EFFF";
        static readonly Dictionary<string,Engraving> trails=new Dictionary<string,Engraving>();
        static readonly bool[] prepared=new bool[4];
        static void WarmSign(int k){
            if(!Sigil(k) || prepared[k-Tarot])return;
            var cache=new DrawingGroup();
            using(var ctx=cache.Open()){
                new Friends(ctx,k,1,0,0,0,true).Sign();
            }
            prepared[k-Tarot]=true;
        }
        double W(double start,double end){return H(p,start,end);}
        double Flow(double start,double end){
            double u=Ramp(p,start,end);
            return .54*u+.46*Ease(u);
        }
        void Ember(P pt,double r,string c){
            if(r<.015)return;
            Dot(pt.X,pt.Y,r*3.9,"~9B"+c+"/3E"+c+"/00"+c);
            Glint(pt.X,pt.Y,2*r,c,16);
            Dot(pt.X,pt.Y,r*.52,Ivory);
        }
        void Script(string path,double q,string color,double width,string fill=null,string light=null,double glow=2.7){
            if(q<=.00001)return;
            Engraving g;
            if(!trails.TryGetValue(path,out g)){
                g=new Engraving(path);trails.Add(path,g);
            }
            if(fill!=null && q>.716){
                if(q>=1)S(path,fill);
                else{Alpha(H(q,.716,1));S(path,fill);End();}
            }
            P tip;
            d.DrawGeometry(null,Pen(color,width),g.Until(q,out tip));
            if(light!=null && q<.9999)Ember(tip,glow*(1-H(q,.9,1)),light);
        }
        void Track(double radius,double angle,double sweep,double q,string ink,double pen,string glow=null,double size=2.8){
            if(q<=.00001 || radius<.001)return;
            double run=sweep*Sat(q);
            if(Math.Abs(run)>=359.999)Ink.Ring(d,null,Pen(ink,pen),radius);
            else Ink.Arc(d,Pen(ink,pen),radius,angle,run);
            if(q<.9999 && glow!=null)Ember(Ink.Polar(radius,angle+run),size*(1-H(q,.91,1)),glow);
        }
        void StepLine(P from,P to,double q,string c,double width){
            if(q<=0)return;
            d.DrawLine(Pen(c,width),from,from+(to-from)*Sat(q));
        }
        void Facet(double x,double y,double r,string color,string line=Glimmer){
            if(r<.02)return;
            At(x,y,0,r);
            S("M0,-1.36 L.82,0 0,1.36 -.82,0Z",color,line,.19);
            S("M-.78,0 L0,-1.24 .03,.01Z","B3FFFFFF");
            S("M.76,0 L0,1.22 .01,.02Z","4D351433");End();
        }
        void Ground(double r,string shade,string mist,double to=.25){
            double grow=1-Math.Pow(1-Ramp(p,.002,to),2);
            if(grow<=0)return;
            Dot(0,0,r*grow+23,"~00"+mist+"/12"+mist+"/35"+mist+"/00"+mist);
            Dot(0,0,r*grow,shade);
        }
        void Watch(double r,int count,int major,double reach,double q,string ink,string fine,double offset=-90){
            if(q<=0)return;
            for(int j=0;j<count;j++){
                double t=q*(count+7)-j;
                if(t<=0)break;
                double a=offset+360.0*j/count;
                bool full=j%major==0;
                StepLine(Ink.Polar(r,a),Ink.Polar(r-(full?reach:reach*.42),a),H(t,0,6),full?ink:fine,full?1.18:.66);
            }
        }
        void StarOf(int count,double size,double valley,string c,string edge,double thin=1){
            var s=new StreamGeometry();
            using(var k=s.Open()){
                k.BeginFigure(new P(0,-size),true,true);
                for(int j=1;j<2*count;j++)k.LineTo(Ink.Polar(j%2==1?valley:size,j*180.0/count-90),true,false);
            }
            s.Freeze();d.DrawGeometry(B(c),Pen(edge,thin),s);
        }
        void Sign(){
            switch(id){
            case Tarot:ArcanaArt();break;
            case Halo:Sunfire();break;
            case Flora:FloraArt();break;
            case Night:NyxArt();break;
            }
        }
        void SignIcon(){
            switch(id){
            case Tarot:StarCard();break;
            case Halo:FireCrest();break;
            case Flora:RoseCameo();break;
            case Night:NightPearl();break;
            }
        }

    }
}
