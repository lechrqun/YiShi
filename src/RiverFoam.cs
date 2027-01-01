// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading.Tasks;
using P=System.Windows.Point;
using DC=System.Windows.Media.DrawingContext;
namespace YiShi {
    internal sealed partial class RiverScroll {
        // Foam is surface coverage, never a spray of disconnected particles.
        // Two correlated noise fields advect along the hull and break where
        // the crests shear. Their envelope follows the boat's displacement.
        const int WW=1384,WH=244;
        const double Dx=2.5,Top=-146;
        struct Wash {public float p,q,r,grain;}
        readonly Wash[] field=new Wash[WW*WH];
        WriteableBitmap surf;
        void PrepareWater(){
            Parallel.For(0,WH,new ParallelOptions{MaxDegreeOfParallelism=3},j=>{
                for(int i=0;i<WW;i++){
                    double x=(i-WW*.5)*Dx,y=j*Dx+Top;
                    double a=Math.Abs(x);
                    double v=y+.069*a+.000029*a*a;
                    double k=Noise(x*.003,v*.018);
                    double b=Noise(x*.014+3,v*.053+k*.72);
                    double g=Noise(x*.17,v*.234-17);
                    double e=Noise(x*.031-.82*b,v*.129+k*.85);
                    double v2=y+.086*a+12*k-3*b;
                    field[i*WH+j]=new Wash{
                        p=(float)(k+.39*b+.22*e+.135*g),
                        q=(float)(Noise(x*.006+31,v2*.026)+.39*Noise(x*.018-16,v2*.071)+.25*Noise(x*.05,v2*.18)),
                        r=(float)(e+.29*b+.41*g),
                        grain=(float)(g+.59*Noise(x*.068+9,y*.071))
                    };
                }
            });
        }
        static readonly int lanes=Environment.ProcessorCount>=12?4:Environment.ProcessorCount>=6?2:1;
        static readonly ParallelOptions waveWorkers=new ParallelOptions{MaxDegreeOfParallelism=lanes};
        unsafe void Foam(DC d,double t,double rush){
            if(surf==null)surf=new WriteableBitmap(WW,WH,96,96,PixelFormats.Pbgra32,null);
            double energy=Math.Sin(rush*Math.PI);
            double sp=t*3.09+rush*4.81;
            double f=.42*Math.Sin(sp),g=.42*Math.Cos(sp);
            surf.Lock();
            try{
                // Keep the WPF surface locked until all disjoint strips finish.
                IntPtr buffer=surf.BackBuffer;
                Parallel.For(0,lanes,waveWorkers,lane=>{
                    int* pixel=(int*)buffer;
                    int begin=WW*lane/lanes,endX=WW*(lane+1)/lanes;
                    fixed(Wash* data=field)
                    for(int i=begin;i<endX;i++){
                        double x=(i-WW*.5)*Dx,a=Math.Abs(x);
                        double side=G(x,380,-850);
                        double end=G(a,1728,1187);
                        double bow=G(a,445,970)*G(a,1550,1076);
                        double crest=(9+14*energy)*(.22+.78*bow)*Math.Sin(sp*.67-x*.0056);
                        double roll=Math.Sin(sp-x*.012)-.68*Math.Sin(sp*.793-a*.0081);
                        double keel=155-55*Math.Pow(a/1025,2.6)-31*Math.Pow(a/990,5.9);
                        double spray=Math.Max(keel,-28)+crest*1.73+13*side+(6+12*bow)*roll-9;
                        double curl=120+.67*crest+16*roll+64*side-.118*(a-831);
                        double height=20+bow*(52+18*roll+64*energy);
                        double line=spray+11+(6+10*bow)*Math.Sin(sp-(a-810)*.0071);
                        for(int j=0;j<WH;j++){
                            int index=j*WW+i;
                            double y=j*Dx+Top;
                            if(y<spray-height*1.6-37 || end<=0){pixel[index]=0;continue;}
                            Wash* q=data+i*WH+j;
                            double flow=q->p+f*q->q+g*q->r;
                            double shear=q->r+g*q->p-f*q->q;
                            double z=y-spray+flow*height*.538+shear*5.7;
                            double belt=G(z,-height*.85,7)*G(z,53,11);
                            double black=G(y-keel,-29,-7)*G(y-keel+flow*33,112,18)*G(a,1319,761);
                            double lip=G(Math.Abs(z+4*shear),17.7,1);
                            double rip=G(Math.Abs(y-line+(q->p+.37*flow)*16),12,1.1);
                            double splash=G(Math.Abs(y-curl+(q->q+g*flow)*44),height,0);
                            double white=L((.54*lip+.5*rip+.52*belt)*(.55+.61*bow)+bow*splash*.8);
                            double co=G(white+.26*q->grain+.36*shear,.04,.839);
                            double surface=G(y-line+49*flow,4,67)*G(y-line,252,107);
                            double broken=G(Math.Abs(flow+q->grain*.09),.196,0)*G(shear,.83,-.57);
                            double paint=L(white*(.42+.93*co)+surface*broken*.587);
                            double tn=.28+.39*co+.12*q->grain+.25*lip+.49*rip;
                            double strength=L(paint+black*.72*(1-paint));
                            double ink=L(paint*(tn+.128)+black*.057);
                            double dry=G(y,Top,Top+26)*G(y,Top+WH*Dx,Top+WH*Dx-110)*end;
                            int alpha=(int)(255*strength*dry+.5);
                            int light=(int)(245*Math.Min(strength,ink)*dry+.5);
                            int cool=(int)(Math.Min(alpha-light,13*strength*dry));
                            pixel[index]=(alpha<<24)|(light<<16)|((light+cool)<<8)|(light+cool);
                        }
                    }
                });
                surf.AddDirtyRect(new Int32Rect(0,0,WW,WH));
            }finally{surf.Unlock();}
            BitmapSource frame=surf;
#if DEV
            if(Xuan.Snapshot)frame=surf.Clone();
#endif
            d.DrawImage(frame,new Rect(-WW*.5*Dx,Top,WW*Dx,WH*Dx));
        }

        static StreamGeometry WoodGrain(int n,int seed){
            var g=new StreamGeometry();var rng=new Random(seed);
            using(var c=g.Open()){
                for(int i=0;i<n;i++){
                    double x=rng.NextDouble()*2700-1434,y=rng.NextDouble()*232-12;
                    double tail=12+Math.Pow(rng.NextDouble(),3)*287;
                    double wide=.35+Math.Pow(rng.NextDouble(),3.1)*3.72;
                    double edge=rng.NextDouble()*7;
                    double arc=x>=0?-92*Math.Pow(x/1055,2.56):-107*Math.Pow(-x/1280,2.96);
                    double slope=x>=0?-.214*Math.Pow(x/1055,1.56):.25*Math.Pow(-x/1280,1.96);
                    double z=y+arc;
                    c.BeginFigure(new P(x,z),true,true);
                    c.QuadraticBezierTo(new P(x+tail*.57,z+slope*tail*.57+edge-wide),new P(x+tail,z+slope*tail),true,false);
                    c.QuadraticBezierTo(new P(x+tail*.57,z+slope*tail*.57+edge+wide),new P(x,z),true,false);
                }
            }
            g.Freeze();return g;
        }
        static readonly Lazy<StreamGeometry> woodLight=new Lazy<StreamGeometry>(()=>WoodGrain(2356,140));
        static readonly Lazy<StreamGeometry> woodDark=new Lazy<StreamGeometry>(()=>WoodGrain(2171,294));
        static readonly Lazy<StreamGeometry> woodGloss=new Lazy<StreamGeometry>(()=>WoodGrain(418,431));
        static readonly Lazy<Geometry> hullClip=new Lazy<Geometry>(delegate{
            Geometry path=Geometry.Parse(Hull);path.Freeze();return path;
        });
        static void Grain(DC d){
            d.PushClip(hullClip.Value);
            d.DrawGeometry(Ink.B("3C617077"),null,woodLight.Value);
            d.DrawGeometry(Ink.B("9E05080A"),null,woodDark.Value);
            d.DrawGeometry(Ink.B("75B4C4C3"),null,woodGloss.Value);
            d.Pop();
        }
    }
}
