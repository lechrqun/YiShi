// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DC=System.Windows.Media.DrawingContext;
using P=System.Windows.Point;
using Shot=YiShi.LunarDevice.Uniforms;

namespace YiShi {
    // WPF fallback for a machine on which neither hardware nor WARP works.
    // Dimensions are in picture heights. The lens, time, axial roll, centre of
    // the blade and the waterline are all taken from the real-time camera.
    internal static class SwordWash {
#if DEV
        internal static bool Snapshot=true;
#endif
        internal static void Preload(bool dark=false){Panorama.Preload(dark?Magic.RiftId:Magic.LightId);}
        internal static void Prepare(bool dark=false){Panorama.Prepare(dark?Magic.RiftId:Magic.LightId);}
        sealed class Painting {
            internal readonly BitmapSource Scene,Opening,Hilt,Strike,Hand,Clouds,Scale,Head;
            internal readonly Relief Dragon;
            static BitmapSource Load(string id){
                using(var stream=ResourceStore.Art("YiShi."+id+".png")){
                    var raw=BitmapDecoder.Create(stream,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
                    var image=new FormatConvertedBitmap(raw.Frames[0],PixelFormats.Pbgra32,null,0);
                    image.Freeze();return image;
                }
            }
            // Cache only the small foreground crop. These are the same
            // depth cues as in bambooDepth and muzzle in Swords.hlsl.
            internal readonly BitmapSource Near;
            internal readonly Rect NearBounds;
            static double Luma(byte[] data,int offset){
                return (data[offset]*.108+data[offset+1]*.644+data[offset+2]*.248)/255;
            }
            static BitmapSource Front(BitmapSource source,bool dragon,out Rect norm){
                int w=source.PixelWidth,h=source.PixelHeight;
                int x0=(int)((dragon?.235:.685)*w),y0=dragon?(int)(.49*h):0;
                int x1=dragon?(int)(.694*w):w,y1=(int)((dragon?.79:.701)*h);
                int stride=(x1-x0)*4;
                var raw=new byte[stride*(y1-y0)];
                source.CopyPixels(new Int32Rect(x0,y0,x1-x0,y1-y0),raw,stride,0);
                var front=new byte[raw.Length];
                int step=(int)Math.Round(.014*h)*stride;
                for(int yy=y0;yy<y1;yy++){
                    double y=(yy+.5)/h;
                    for(int xx=x0,i=(yy-y0)*stride;xx<x1;xx++,i+=4){
                        double x=(xx+.5)/w,light=Luma(raw,i),alpha=0;
                        if(!dragon){
                            alpha=G(x,.686,.782)*G(y,.695,.548)*G(light,.24,.117);
                        }else{
                            double ridge=.671+.073*G(x,.325,.27)-.112*G(x,.385,.53);
                            double muzzle=G(x,.241,.289)*G(x,.552,.393)*G(y,.784,.686)*G(y,.53,.63);
                            alpha=G(y-ridge,.009,-.001)*muzzle;
                            double t=Win.Limit((y-.691)/.066,0,1),s=Math.Sin(Math.PI*t);
                            double l=.353+.0175*t-.0023*s,r=.377-.0065*t-.0042*s;
                            double fang=G(y,.674,.701)*G(y,.761,.755)*G(x,l-.0005,l+.0004)*G(x,r+.0005,r-.0004);
                            alpha=Math.Max(alpha,fang*G(light,.054,.202));
                            if(i>=step && i+step+3<raw.Length && y<.749 && light>.47){
                                double nearby=Math.Min(Luma(raw,i-step),Luma(raw,i+step));
                                double veil=G(x,.245,.328)*G(x,.684,.54)*G(y,.497,.555)*G(y,.749,.678);
                                alpha=Math.Max(alpha,veil*G(light-nearby,.072,.363)*G(light,.47,.79));
                            }
                        }
                        if(alpha<=0)continue;
                        for(int j=0;j<4;j++)front[i+j]=(byte)Math.Round(raw[i+j]*alpha);
                    }
                }
                norm=new Rect((double)x0/w,(double)y0/h,(double)(x1-x0)/w,(double)(y1-y0)/h);
                var result=BitmapSource.Create(x1-x0,y1-y0,96,96,PixelFormats.Pbgra32,null,front,stride);
                result.Freeze();return result;
            }
            internal void Overlay(DC d,Rect frame){
                var r=NearBounds;
                d.DrawImage(Near,new Rect(frame.X+r.X*frame.Width,frame.Y+r.Y*frame.Height,r.Width*frame.Width,r.Height*frame.Height));
            }
            internal Painting(bool dark){
                Opening=Load(dark?"InkCloud":"RainGorge");
                Scene=Load(dark?"Vermilion":"PineShore");
                Near=Front(Opening,dark,out NearBounds);
                if(dark){Dragon=new Relief(Opening,Near,NearBounds);Strike=Load("Sever");Hand=Load("Talon");Clouds=Load("CloudGap");Scale=Load("DragonScale");Head=Load("LongShou");}
                var map=Load("SwordFittings");
                var trim=new CroppedBitmap(map,new Int32Rect(0,dark?378:22,626,324));
                trim.Freeze();Hilt=trim;
            }
        }
        // Last-resort path if *neither* D3D nor the Windows rasterizer is
        // available. A small triangular relief is projected on the CPU.
        // All moving bones follow the primary renderer's shot clock.
        sealed class Relief {
            const int NX=108,NY=72;
            struct Vertex {
                internal double X,Y,Z,Jaw;
                internal int U,V;
            }
            readonly Vertex[] bind=new Vertex[(NX+1)*(NY+1)];
            readonly P[] projected=new P[(NX+1)*(NY+1)];
            readonly int[] material;
            readonly int[] closeLayer;
            readonly int width,height;
            int[] data,detail;
            int outputWidth,outputHeight;
            static double Smooth(double x,double lo,double hi){return SwordArt.G(x,lo,hi);}
            internal Relief(BitmapSource colour,BitmapSource near,Rect crop){
                width=colour.PixelWidth;height=colour.PixelHeight;
                material=new int[width*height];colour.CopyPixels(material,4*width,0);
                closeLayer=new int[width*height];
                int left=(int)Math.Round(crop.Left*width),top=(int)Math.Round(crop.Top*height);
                near.CopyPixels(Int32Rect.Empty,closeLayer,4*width,top*width+left);
                var fields=DragonStage.Sculpt();
                for(int v=0;v<height;v++){
                    double y=v/(double)height;
                    for(int u=0;u<width;u++){
                        double x=u/(double)width;
                        int i=v*width+u;
                        int k=4*((v*DragonStage.H/height)*DragonStage.W+u*DragonStage.W/width);
                        int value=material[i],b=value&255,g=(value>>8)&255,r=(value>>16)&255;
                        double light=(b*.108+g*.644+r*.248)/255;
                        double shell=fields[k+1]/255.0;
                        double alpha=Smooth(shell,.138,.52)*Smooth(light,.824,.307)*1.12;
                        alpha=Math.Max(alpha,Smooth(shell,.56,.85)*Smooth(light,.847,.565));
                        if(fields[k+3]>26 && x>.319 && y>.526 && y<.737)alpha=Math.Max(.93,alpha);
                        alpha*=Smooth(x,.223,.244)*Smooth(x,1,.908)*Smooth(y,0,.069)*Smooth(y,.818,.721);
                        int a=(int)(255*Win.Limit(alpha,0,1));
                        material[i]=(a<<24)|((r*a/255)<<16)|((g*a/255)<<8)|(b*a/255);
                    }
                }
                for(int j=0;j<=NY;j++)for(int i=0;i<=NX;i++){
                    double x=.214+.786*i/NX,y=.851*j/NY;
                    int k=4*((int)(y*DragonStage.H)*DragonStage.W+Math.Min(DragonStage.W-1,(int)(x*DragonStage.W)));
                    double jaw=Smooth(fields[k+2]/255.0,.44,.709)*Smooth(x,.27,.338)*Smooth(x,.539,.374);
                    bind[j*(NX+1)+i]=new Vertex{
                        X=(x-DragonStage.EyeX)*DragonStage.A,Y=y-DragonStage.EyeY,Z=(fields[k]/255.0-.5)/1.84,
                        Jaw=jaw,U=(int)Math.Round((width-1)*x),V=(int)Math.Round((height-1)*y)
                    };
                }
            }
            void Facet(int a,int b,int c){
                P o=projected[a],v=projected[b],w=projected[c];
                double vx=v.X-o.X,vy=v.Y-o.Y,wx=w.X-o.X,wy=w.Y-o.Y;
                double det=vx*wy-vy*wx;
                if(det<=.001)return;
                int left=Math.Max(0,(int)Math.Floor(Math.Min(o.X,Math.Min(v.X,w.X))));
                int right=Math.Min(outputWidth-1,(int)Math.Ceiling(Math.Max(o.X,Math.Max(v.X,w.X))));
                int top=Math.Max(0,(int)Math.Floor(Math.Min(o.Y,Math.Min(v.Y,w.Y))));
                int end=Math.Min(outputHeight-1,(int)Math.Ceiling(Math.Max(o.Y,Math.Max(v.Y,w.Y))));
                if(right<left || end<top)return;
                var m=bind[a];int x1=bind[b].U-m.U,y1=bind[b].V-m.V,x2=bind[c].U-m.U,y2=bind[c].V-m.V;
                vx/=det;vy/=det;wx/=det;wy/=det;
                bool mark=m.V>.496*height && m.U<.714*width;
                for(int y=top;y<=end;y++){
                    double r=(left+.5-o.X)*wy-(y+.5-o.Y)*wx;
                    double s=(y+.5-o.Y)*vx-(left+.5-o.X)*vy;
                    int at=y*outputWidth+left;
                    for(int x=left;x<=right;x++,at++,r+=wy,s-=vy){
                        if(r<-.0001 || s<-.0001 || r+s>1.0001)continue;
                        int u=Math.Min(width-1,(int)(m.U+r*x1+s*x2+.5)),j=(int)(m.V+r*y1+s*y2+.5);
                        int colour=material[j*width+u];
                        if((uint)colour<0x01000000u)continue;
                        data[at]=colour;
                        if(mark)detail[at]=closeLayer[j*width+u];
                    }
                }
            }
            internal void Draw(DC d,Shot f,DragonStage.Pose h,bool near){
                if(!near){
                    outputHeight=Math.Max(144,(int)Math.Min(468.0,898.0/f.aspect));
                    outputWidth=(int)Math.Round(f.aspect*outputHeight);
                    int count=outputWidth*outputHeight;
                    if(data==null || data.Length!=count){data=new int[count];detail=new int[count];}
                    else {Array.Clear(data,0,count);Array.Clear(detail,0,count);}
                    double ax=(.553-DragonStage.EyeX)*DragonStage.A,ay=.603-DragonStage.EyeY;
                    for(int i=0;i<bind.Length;i++){
                        var v=bind[i];
                        double ang=-v.Jaw*h.Jaw*.22;
                        double ca=Math.Cos(ang),sa=Math.Sin(ang);
                        double x=ax+ca*(v.X-ax)-sa*(v.Y-ay);
                        double y=ay+sa*(v.X-ax)+ca*(v.Y-ay);
                        P screen=h.Project(x,y,v.Z);
                        projected[i]=new P((screen.X+.5*f.aspect)*outputHeight,(screen.Y+.5)*outputHeight);
                    }
                    for(int y=0;y<NY;y++)for(int x=0;x<NX;x++){
                        int m=y*(NX+1)+x;
                        Facet(m,m+1,m+NX+2);Facet(m,m+NX+2,m+NX+1);
                    }
                }
                var image=BitmapSource.Create(outputWidth,outputHeight,96,96,PixelFormats.Pbgra32,null,near?detail:data,outputWidth*4);
                image.Freeze();d.DrawImage(image,new Rect(0,0,f.aspect,1));
            }
        }
        static void Visit(DC d,Painting set,Shot f,bool front){
            double u=f.contact;
            var h=DragonStage.At(f.aspect,u);
            Rect screen=new Rect(0,0,f.aspect,1);
            if(!front){
                d.DrawImage(set.Clouds,Crop(f));
                if(u<.204){
                    d.PushOpacity(G(u,.198,.096));d.DrawImage(set.Scene,Crop(f));d.Pop();
                }
                d.PushOpacity(.932*G(u,.043,.148)*G(u,.402,.155));
                d.DrawRectangle(Ink.B("131112"),null,screen);d.Pop();
            }
            double presence=G(u,.131,.266)*G(u,.875,.789);
            if(presence<.001 || (front && (u<.412 || u>.866)))return;
            d.PushOpacity(presence);
            set.Dragon.Draw(d,f,h,front);
            if(!front){
                P eye=new P(.5*f.aspect+h.X,.5+h.Y);
                d.PushTransform(new TranslateTransform(eye.X,eye.Y));
                d.PushTransform(new RotateTransform(h.Roll*180/Math.PI-32));
                d.PushTransform(new ScaleTransform(h.Zoom,h.Zoom));
                d.PushOpacity(Win.Limit(1-h.Lid,0,1));
                d.DrawEllipse(Ink.B("171310"),null,new P(.009,.001),.062,.023);d.Pop();
                d.PushOpacity(Win.Limit(.342*h.Lid+.51*h.Glare,0,1));
                Ink.Dot(d,Ink.Radial(.5,.5,"B3FF260B","50B51700","00BD2106"),.013,.002,.092);d.Pop();
                d.Pop();d.Pop();d.Pop();
            }
            d.Pop();
        }
        static readonly Lazy<Painting> spring=new Lazy<Painting>(()=>new Painting(false));
        static readonly Lazy<Painting> autumn=new Lazy<Painting>(()=>new Painting(true));
        static double G(double x,double a,double b){return SwordArt.G(x,a,b);}
        static StreamGeometry Polygon(params P[] p){
            var area=new StreamGeometry();
            using(var path=area.Open()){
                path.BeginFigure(p[0],true,true);
                for(int i=1;i<p.Length;i++)path.LineTo(p[i],true,false);
            }
            area.Freeze();return area;
        }
        static P Offset(P p,double x,double y){return new P(p.X+x,p.Y+y);}
        static Rect Crop(Shot f){return new Rect(-f.aspect*f.eyeHeight/f.leafX,-f.cutDepth/f.leafY,f.aspect/f.leafX,1/f.leafY);}
        static P Mix(P a,P b,double amount){return a+(b-a)*amount;}
        static void Grip(DC d,Painting set,Shot f){
            var hand=SwordSpine.Pose(f);
            if(hand.Grip<.001)return;
            double rad=hand.Angle,r=hand.Width;
            double x=r*Math.Cos(hand.Yaw),y=r*Math.Cos(hand.Roll)/1.5;
            double a=Math.Cos(rad),b=Math.Sin(rad);
            d.PushOpacity(.768*hand.Grip);
            d.PushTransform(new MatrixTransform(a*x,b*x,-b*y,a*y,hand.X,hand.Y));
            d.PushOpacityMask(Ink.Fade(0,"F8FFFFFF","DDFFFFFF","00FFFFFF"));
            d.DrawImage(set.Hand,new Rect(-.385,-.618,1,1));
            d.Pop();d.Pop();d.Pop();
        }
        static readonly float[] joints=new float[SwordSpine.Count*SwordSpine.Rows*4];
        // Project the same moving brush stations as the shader. Split at
        // each depth crossing so the ink winds over and under the blade.
        static void InkWake(DC d,Shot f,bool near){
            if(f.phase<.278 || f.phase>.71)return;
            if(!near)SwordSpine.Evaluate(f,joints);
            P point=SwordArt.Project(f,0,0);
            Vector X=SwordArt.Project(f,-1,0)-point;
            Vector Y=new Vector(-X.Y,X.X);
            int n=SwordSpine.Count,from=-1;
            for(int j=0;j<=n;j++){
                bool shown=j<n && (joints[j*4+2]>.0)==near;
                if(shown){if(from<0)from=j;continue;}
                if(from<0)continue;
                int length=Math.Min(n-1,j)-from+1;
                if(length>1){
                    var polygon=new P[2*length];
                    var thread=new StreamGeometry();
                    using(var path=thread.Open()){
                        for(int index=0;index<length;index++){
                            int l=4*(from+index),state=4*n+l;
                            var pivot=point+joints[l]*X+joints[l+1]*Y;
                            double size=joints[l+3]*joints[state+2]*(1-joints[state+1]);
                            polygon[index]=pivot-.747*size*Y;polygon[2*length-index-1]=pivot+.279*size*Y;
                            var pale=pivot+.195*size*Y;
                            if(index==0)path.BeginFigure(pale,false,false);
                            else path.LineTo(pale,true,false);
                        }
                    }
                    d.DrawGeometry(Ink.B("9D221E1B"),null,Polygon(polygon));
                    d.PushClip(Polygon(polygon));
                    d.DrawGeometry(null,Ink.Pen("79F7E6CD",.0012),thread);d.Pop();
                }
                from=-1;
            }
        }
        static void Blade(DC d,Shot f,Painting set,bool dark){
            if(dark?(f.phase<SwordArt.Enter || f.phase>SwordArt.Leave):f.phase<.232 || f.phase>SwordArt.Exit)return;
            P tip=SwordArt.Project(f,0,0),mid=SwordArt.Project(f,-1,0);
            P neck=SwordArt.Project(f,-.954,0),heel=SwordArt.Project(f,-1.274,0);
            if(heel.X>f.aspect+1 && tip.X>f.aspect+1)return;
            if(tip.X<-.05 && heel.X<-.05)return;
            if(dark){
                var trail=Ink.Fade(f.angle,"07171413","AD171414","F5D33D21");
                d.PushOpacity(.36*G(f.phase,.187,.253)*G(f.phase,.381,.269));
                d.DrawGeometry(trail,null,Polygon(Offset(heel,.31,-.146),SwordArt.Project(f,-1.19,-.006),tip,SwordArt.Project(f,-1.19,.012)));
                d.Pop();
            }
            var tint=dark?Ink.Fade(f.angle,"3C3130","0B0A0B","382C29","060607"):
                Ink.Fade(f.angle,"93B9B4","F9FFFF","81A8AD","D3E3E1");
            var under=dark?Ink.B("0D0D0D"):Ink.B("527276");
            double w=dark?.034:.0176,a=dark?.0329:.0112,end=dark?-.071:-.067;
            P top=SwordArt.Project(f,-.991,-w),bot=SwordArt.Project(f,-.991,w);
            P left=SwordArt.Project(f,end,-a),right=SwordArt.Project(f,end,a);
            var outline=Polygon(top,left,tip,right,bot);
            d.DrawGeometry(under,Ink.Pen("271F1A",.0024),outline);
            d.DrawGeometry(tint,null,Polygon(mid,top,left,tip));
            d.DrawGeometry(null,Ink.Pen(dark?"DDC299":"EBF5EF",Math.Max(.00075,f.brush*(dark?.003:.0013))),outline);
            if(dark){
                P bottom=SwordArt.Project(f,0,-.032),upper=SwordArt.Project(f,0,.032);
                Vector X=mid-tip,Y=(bottom-upper)/.064;
                double take=G(f.phase,.453,.703);
                d.PushClip(outline);
                d.PushTransform(new MatrixTransform(X.X,X.Y,Y.X,Y.Y,tip.X,tip.Y));
                d.PushClip(new RectangleGeometry(new Rect(Math.Max(.036,1.074-1.071*take),-.025,1.1,.05)));
                d.PushOpacity(.28);
                for(int rep=0;rep<3;rep++)d.DrawImage(set.Scale,new Rect(.036+rep*.332,-.052,.335,.104));
                d.Pop();
                d.DrawLine(Ink.Pen("B9DA873C",.001),new P(.072,-.023),new P(.923,-.023));
                d.DrawLine(Ink.Pen("9CE0A44B",.001),new P(.072,.023),new P(.923,.023));
                d.PushOpacity(.92*G(f.phase,.633,.694));d.DrawImage(set.Head,new Rect(.067,-.044,.158,.077));
                d.Pop();d.Pop();d.Pop();d.Pop();
            }
            d.DrawLine(Ink.Pen(dark?"D03620":"EAF9F5",.0019*f.brush),mid,tip);
            if(dark){
                d.PushClip(outline);
                var hot=SwordArt.Project(f,-1.119+1.213*G(f.phase,.455,.683),0);
                Ink.Dot(d,Ink.Radial(.5,.5,"DDFFF2CF","66FFB455","00EF8430"),hot.X,hot.Y,.144*f.brush);
                d.Pop();
            }
            // The ornamental bronze is projected separately from the bevel.
            P hi=SwordArt.Project(f,-1,.052),lo=SwordArt.Project(f,-1,-.052);
            var v=(hi-lo)/(.104*1652);
            var u=(neck-heel)/(.32*1652);
            if(u.Length<.068 && v.Length<.068){
                d.PushTransform(new MatrixTransform(u.X,u.Y,v.X,v.Y,mid.X,mid.Y));
                d.DrawImage(set.Hilt,new Rect(-479,-162,626,324));d.Pop();
            }
            double flash=dark?G(f.phase,.585,.686):G(f.phase,.229,.324)*G(f.phase,.597,.483);
            d.PushOpacity(flash);
            Ink.Dot(d,Ink.Radial(.5,.5,dark?"FFFFFAE6":"FFFFFFFF",dark?"90FF9A36":"8CBFEFFA","00FFFFFF"),tip.X,tip.Y,dark?.043:.025);
            Ink.Dot(d,Brushes.White,tip.X,tip.Y,.0029);
            d.Pop();
        }
        static void Sheet(DC d,Shot f){
            double p=f.phase,lake=f.horizon;
            if(p<.081 || p>.423)return;
            P tip=SwordArt.Project(f,0,0),guard=SwordArt.Project(f,-1,0);
            double u=Win.Limit((p-SwordArt.Launch)/(SwordArt.Skim-SwordArt.Launch),0,1);
            double front=Math.Max(0,G(p,.214,.417)*1.573-.042);
            double anchor=(SwordArt.SourceX*f.aspect-tip.X)/Math.Max(.01,guard.X-tip.X);
            double end=anchor+(1.52-anchor)*G(p,.272,.368);
            if(end<=front)return;
            double loose=G(p,.349,.253);
            double wet=G(p,.081,.119)*G(p,.423,.356);
            d.PushOpacity(wet);
            for(int lane=-1;lane<=1;lane++){
                const int n=63;
                var taper=new P[2*n];
                for(int i=0;i<n;i++){
                    double k=i/(double)(n-1);
                    double x=front+(end-front)*k;
                    P s=Mix(tip,guard,x);
                    double past=u*Win.Limit(1-x/Math.Max(.001,anchor),0,1);
                    double fold=G(x-front,.0,.269);
                    double y=SwordArt.WaterHeight(past,lake);
                    s.Y+=(y-s.Y)*loose*(1+(fold-1)*G(p,.188,.224));
                    double ripple=.013*Math.Sin(14.9*x+p*18.29)+.008*Math.Sin(27.84*x-31*p);
                    double tail=G(k,1,.79)*G(k,.0,.155);
                    s.Y+=fold*tail*(ripple+lane*(.031+.018*Math.Sin(x*7.8+lane+29*p)));
                    double r=f.brush*(.011+.027*G(x-front,0,.227)+.011*Math.Sin(x*11.11+p*19));
                    r*=G(x,.0,.056)*(.15+.85*G(k,1,.7))*(lane==0?1:.17);
                    taper[i]=Offset(s,0,-r);taper[2*n-i-1]=Offset(s,0,r);
                }
                Brush wash=lane==0?(Brush)Ink.Fade(1.57,"8FD9F1EF","6233595E","8FCCEAEA"):Ink.B("633C636D");
                d.DrawGeometry(wash,Ink.Pen(lane==0?"D8E2F9F8":"8EC5E3E3",lane==0?.0016:.0009),Polygon(taper));
            }
            d.Pop();
        }
        static void Crystal(DC d,Painting set,Shot f){
            double edge=1.573*G(f.phase,.214,.417)-.042;
            if(edge<.001 || f.phase>SwordArt.Exit)return;
            // Cutting edge first, bronze and pommel last.
            if(edge<1.30){
                d.PushClip(Polygon(SwordArt.Project(f,.07,-.18),SwordArt.Project(f,.07,.18),
                    SwordArt.Project(f,-edge,.18),SwordArt.Project(f,-edge,-.18)));
            }
            Blade(d,f,set,false);
            if(edge<1.30)d.Pop();
        }
        static void Water(DC d,Painting set,Shot f){
            double p=f.phase,age=p-SwordArt.Skim,x=SwordArt.SkimX*f.aspect,y=f.horizon;
            var source=new P(SwordArt.SourceX*f.aspect,y);
            if(p>.077 && p<.369){
                double wet=G(p,.077,.132)*G(p,.37,.242);
                d.PushOpacity(wet);
                for(int i=0;i<2;i++){
                    double r=.025+.618*(p-.065)+i*.04;
                    d.DrawEllipse(null,Ink.Pen("96628F94",.004),source,r,r*.126);
                    d.DrawEllipse(null,Ink.Pen("B1DCEDEE",.0018),Offset(source,0,-.002),r,r*.126);
                }
                d.Pop();
            }
            if(age>.023){
                if(age<.395){
                    double r=.104+1.963*G(age,.018,.379);
                    var mask=new RadialGradientBrush(Colors.White,Colors.Transparent){
                        MappingMode=BrushMappingMode.Absolute,Center=new P(x,y),GradientOrigin=new P(x,y),
                        RadiusX=r*Math.Max(1,f.aspect),RadiusY=r
                    };
                    mask.GradientStops.Insert(1,new GradientStop(Colors.White,.521));
                    d.PushOpacity(G(age,.025,.164));d.PushOpacityMask(mask);
                    d.DrawImage(set.Scene,Crop(f));d.Pop();d.Pop();
                }else d.DrawImage(set.Scene,Crop(f));
            }
            if(age<-.035 || age>.253)return;
            double alpha=G(age,-.035,.016)*G(age,.251,.075);
            var start=SwordArt.Project(f,0,0);
            double run=Math.Max(.045,x-start.X+.002)+.025;
            d.PushOpacity(alpha);
            for(int i=0;i<2;i++){
                double sign=i==0?1:-1;
                var trail=new StreamGeometry();
                using(var path=trail.Open()){
                    path.BeginFigure(start,false,false);
                    path.QuadraticBezierTo(new P(start.X+.29*run,y+.009*sign),
                        new P(x+.133,y+sign*(.018+.261*Math.Max(0,age))),true,true);
                }
                d.DrawGeometry(null,Ink.Pen("6942686A",.006),trail);
                d.DrawGeometry(null,Ink.Pen("D8DDF8F8",.0024),trail);
            }
            Ink.Dot(d,Ink.Radial(.5,.5,"F6FAFFFF","5FC9F0EF","00CAF6FF"),start.X,start.Y,.067);
            d.Pop();
        }
        static void Pass(DC d,Painting set,Shot f){
            double p=f.phase;
            if(p<SwordArt.Release)return;
            P target=new P(f.leafZ*f.aspect,f.leafSpin);
            double alpha=Math.PI-Math.Atan(SwordArt.Rise(f.aspect));
            double r=Math.Sqrt(1+f.aspect*f.aspect);
            double sweep=G(p,.757,.786)*G(p,.839,.796);
            if(sweep>.002){
                // Inverse of the diagonal texture basis used by the impact.
                double t=Math.Sin(alpha),b=Math.Cos(alpha);
                double h=-1/(b*.928),w=f.aspect/.779;
                double k=h+t/b*w;
                d.PushOpacity(sweep*.904);
                d.PushTransform(new MatrixTransform(w,k,0,h,target.X,target.Y));
                d.PushOpacityMask(Ink.Fade(1.5708,"00FFFFFF","FFFFFFFF","FFFFFFFF","00FFFFFF"));
                d.DrawImage(set.Strike,new Rect(-.501,-.516,1,1));d.Pop();d.Pop();d.Pop();
            }
            if(p<.777)return;
            if(p>.963){d.DrawImage(set.Scene,Crop(f));return;}
            double width=(1.08*G(p,.777,.985)+.035*G(p,.777,.844))*r;
            var clip=new StreamGeometry();
            using(var brush=clip.Open()){
                brush.BeginFigure(new P(-r,-width),true,true);
                foreach(int sign in new[]{-1,1})for(int j=0;j<=84;j++){
                    int i=sign<0?j:84-j;
                    double delta=.024*Math.Sin(i*2.41)+.036*Math.Sin(i*.417+sign);
                    brush.LineTo(new P(-r+2*i*r/84,sign*width*(1+delta)),true,true);
                }
            }
            clip.Transform=new TransformGroup{Children=new TransformCollection{
                new RotateTransform(alpha*180/Math.PI),new TranslateTransform(target.X,target.Y)
            }};
            d.PushClip(clip);d.DrawImage(set.Scene,Crop(f));d.Pop();
        }
        internal static void Vector(DC d,double w,double h,bool dark,Shot f){
            var set=(dark?autumn:spring).Value;
            d.PushClip(new RectangleGeometry(new Rect(0,0,w,h)));
            d.PushOpacity(G(dark?f.contact:f.phase,.002,dark?.068:.104)*G(f.fade,1,0));
            d.PushTransform(new ScaleTransform(h,h));
            var opening=Crop(f);
            if(!dark)opening.X=-f.aspect*f.leafZ/f.leafX;
            else opening.Y=-.636*(1-f.leafY)/f.leafY;
            if(!dark)d.DrawImage(set.Opening,opening);else Visit(d,set,f,false);
            if(dark){
                double cloud=G(f.contact,.809,.883);
                if(cloud>.001){
                    d.PushOpacity(cloud);d.DrawImage(set.Clouds,Crop(f));d.Pop();
                }
                Grip(d,set,f);
                InkWake(d,f,false);
                Blade(d,f,set,true);
                if(cloud<1){
                    d.PushOpacity(1-cloud);Visit(d,set,f,true);d.Pop();
                }
                InkWake(d,f,true);
                if(f.phase>.374 && f.phase<.739){
                    double t=G(f.phase,.526,.681);
                    P glint=SwordArt.Project(f,-.686+.562*t,.004);
                    d.PushOpacity(G(f.phase,.374,.539)*G(f.phase,.739,.702));
                    Ink.Dot(d,Ink.Radial(.5,.5,"FFFFC584","8FFF4421","00D1230F"),glint.X,glint.Y,.028);
                    d.Pop();
                }
                Pass(d,set,f);
            }else{
                Water(d,set,f);
                Sheet(d,f);Crystal(d,set,f);
                if(f.phase<.674){
                    d.PushOpacity(G(f.phase,.674,.513));set.Overlay(d,opening);d.Pop();
                }
            }
            d.Pop();d.Pop();d.Pop();
        }
    }
}