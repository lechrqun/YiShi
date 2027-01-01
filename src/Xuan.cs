// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Runtime.CompilerServices;
using P=System.Windows.Point;
using DC=System.Windows.Media.DrawingContext;

namespace YiShi {
    // Wet paper and dry, pressure-sensitive strokes. Arrival and drying are
    // stored per pixel so a stroke always follows the same path at any FPS.
    internal sealed class Xuan {
        internal enum Kind {Moon, Twin, Line}
        const int N=1008;
        const double Unit=360.0/N,Tau=Math.PI*2;
        readonly float[] f=new float[65536];
        readonly byte[] paper=new byte[N*N],entry=new byte[N*N],value=new byte[N*N],ink=new byte[N*N],when=new byte[N*N],dry=new byte[N*N];
        readonly Kind kind;
        static readonly Lazy<Xuan>[] sheets={
            new Lazy<Xuan>(()=>new Xuan(Kind.Moon)),new Lazy<Xuan>(()=>new Xuan(Kind.Twin)),new Lazy<Xuan>(()=>new Xuan(Kind.Line))
        };
        static readonly int[] queued=new int[3];
        internal static void Prepare(Kind id){var ready=sheets[(int)id].Value;}
        internal static void Preload(Kind id){
            if(System.Threading.Interlocked.Exchange(ref queued[(int)id],1)==0)Task.Run(()=>Prepare(id));
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static double L(double x){return x<=0?0:x>=1?1:x;}
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static double S(double x){return x<=0?0:x>=1?1:x*x*(3-2*x);}
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static double G(double x,double a,double b){return S((x-a)/(b-a));}
        static double Sq(double x){return x*x;}
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        double F(double x,double y){
            x+=65536;y+=65536;
            int a=(int)x,b=(int)y,i=(a&255)+((b&255)<<8);
            double h=x-a,k=y-b; h=h*h*(3-2*h);k=k*k*(3-2*k);
            int next=(i&65280)|((i+1)&255);
            double p=f[i]+h*(f[next]-f[i]);
            i=(i+256)&65535;next=(next+256)&65535;
            return p+k*(f[i]+h*(f[next]-f[i])-p);
        }
        double Vapor(double x,double y){
            double v=0,w=.51;
            for(int n=0;n<5;n++){
                v+=F(x,y)*w;
                double t=1.755*x+1.18*y+7;
                y=1.755*y-1.18*x-6;x=t;w*=.52;
            }
            return v;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static byte B(double x){return (byte)(255*L(x)+.5);}
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void Lay(int index,double strength,double onset,double tone){
            if(strength<.004)return;
            byte a=B(strength);
            if(a<ink[index])return;
            ink[index]=a;when[index]=(byte)(247*L(onset));value[index]=B(tone);
        }
        Xuan(Kind mode){
            kind=mode;
            var rng=new Random(mode==Kind.Moon?4507:mode==Kind.Twin?319:982);
            for(int k=0;k<f.Length;k++)f[k]=(float)(rng.NextDouble()*2-1);
            Parallel.For(0,N,new ParallelOptions{MaxDegreeOfParallelism=4},j=>{
                for(int i=0;i<N;i++)Paint(i,j);
            });
        }
        void Paint(int i,int j){
            int index=j*N+i;
            double x=(i+.5)*Unit-180,y=(j+.5)*Unit-180;
            double r=Math.Sqrt(x*x+y*y);
            if(r>179.8)return;
            double a=Math.Atan2(y,x),u=(a+Math.PI)/Tau;
            double cloud=Vapor(.032*x,.036*y+44),grain=F(x*2.09,y*2.34),tooth=Vapor(x*.179+43,y*.191);
            bool moon=kind==Kind.Moon,line=kind==Kind.Line;
            double fibre=cloud*13+tooth*4+grain;
            double rough=r+fibre*(moon?.67:line?.53:.77);
            double absorb=moon?G(rough,161,122):line?G(rough,169,143):G(rough,172,129);
            absorb*=G(r,179.7,161);
            double load=moon?Math.Sqrt(Sq(x+133)+y*y)*.00136:line?r*.00212:r*.00267;
            double time=load+cloud*.044+tooth*.023+grain*.007;
            paper[index]=B(absorb*(.978+cloud*.025+tooth*.013+grain*.008));
            entry[index]=(byte)(247*L(time-.023));
            dry[index]=B(.51+cloud*.32+tooth*.23+grain*.05+.14*Math.Sin(a*2)+.13*(r-90)/87);
            if(moon){
                // Only the rim of the scroll catches light. The actual scene shines through.
                paper[index]=B(absorb*.89*G(Math.Abs(rough-134),23,4));
                entry[index]=(byte)(247*L(.005+.835*u+.009*cloud));
                if(r>103)Sweep(index,u,r,cloud,tooth,grain,false);
            }else if(!line && r>119)Sweep(index,u,r,cloud,tooth,grain,true);
        }


        void Sweep(int index,double u,double r,double cloud,double tooth,double grain,bool twin){
            if(twin){u=(u+.143)*2;u-=Math.Floor(u);}
            // Pressure flares on the upstroke. Longer hairs lag the tip. As the
            // brush lifts the load breaks into continuous individual fibres.
            double a=u*Tau;
            double pressure=1+.21*Math.Sin(a*2+.82)+.16*Math.Sin(a*3-.75)+.08*Math.Cos(a*7-.05);
            double centre=twin?148+2.05*Math.Sin(2*a-.9)+.86*Math.Cos(5*a):133+4.2*Math.Sin(a+.79)+2.33*Math.Sin(a*3-.23)+.91*Math.Cos(a*6);
            double wet=twin?.71:.87;
            double head=twin?G(u,0,.075):G(u,0,.041);
            double release=G(u,twin?.53:.742,1);
            double size=twin?6.4:10.32;
            double half=size*pressure*(.09+.91*head)*(1-release*.891);
            double lean=G(u,.734,1)*(twin?-5.6:0);
            double path=r-centre+lean-.48*cloud-.26*tooth-.12*grain;
            double distance=Math.Abs(path);
            double q=path/(half+1.8);
            double v=path+.42*Math.Cos(a*8+path*.38)+1.2*Math.Sin(a*3+1.7)*path/13;
            double track=F(19*u+17,v*1.91)+.45*F(43*u-49,v*4.5)+.28*grain;
            double edge=distance-half;
            double dryPatch=G(u,.12,.34)*G(u,.63,.46);
            double loosen=.21+.73*dryPatch+.47*release+.46*G(Math.Abs(q),.08,.99);
            double indexTime=(twin?.56:.021)+(twin?.405:.838)*u;
            double start=indexTime+.019*Sq(L(Math.Abs(q)*.83))+.003*path/(.75+half)+.005*track+.00165*grain;
            double full=G(edge+track*.68+.29*grain+.61*tooth,.85,-.63);
            double load=1-loosen*.63+track*.57+.14*tooth+.085*grain;
            double body=full*G(load,-.092,.385);
            if(!twin)body=Math.Max(body,G(distance+.16*tooth+.08*grain,1.16,.11)*G(u,.822,.971));
            double fringe=G(edge,6.63,.26)*G(track,.21,.74)*G(u,0,.152)*G(u,1,.897);
            double bleed=G(edge+1.3*tooth+.6*grain,4.9+cloud*2,.19)*G(u,.001,.056)*G(u,1,.831);
            double black=.026+.073*cloud+.049*tooth+.029*grain+.112*dryPatch+.185*release+.024*track;
            double coverage=L(Math.Max(body,fringe*(.77-.41*release))+.23*bleed);
            if(!twin && u<.053){
                double tip=path+1.8*Math.Sin(42*u)+174*u;
                double hair=G(Math.Abs(tip),1.31-u*19,0)*G(u,.047,.017);
                Lay(index,hair*.86,.856+u*.86+.001*grain,.146);
            }
            if(coverage>.005){
                Lay(index,coverage,start,black);
                entry[index]=Math.Min(entry[index],(byte)(247*L(indexTime-.042)));
            }
            // Stray bristles echo the stroke; none are emitted as particles.
            for(int h=0;h<4;h++){
                double away=(h%2==0?1:-1)*(size+3.1+h*1.63+3*Math.Sin(a*2+h))+3*release;
                double lane=path-away-.23*track;
                double value=G(Math.Abs(lane),.78,.016)*G(u,.098*h,.27+.07*h)*G(u,.965-h*.053,.831-h*.075);
                Lay(index,value*(.387+.45*F(a*4,h+21)),indexTime+.002+grain*.004,.17);
            }
        }


#if DEV
        internal static bool Snapshot=true;
#endif
        WriteableBitmap bitmap;
        int tick=-1,removal=-1;
        bool inverse;
        unsafe BitmapSource Image(double p,double fade,bool negative){
            if(bitmap==null)bitmap=new WriteableBitmap(N,N,96,96,PixelFormats.Pbgra32,null);
            int step=Win.Px(p*260),leave=Win.Px(fade*345);
            if(step==tick && leave==removal && negative==inverse)return bitmap;
            tick=step;removal=leave;inverse=negative;
            bitmap.Lock();
            try{
                int* pix=(int*)bitmap.BackBuffer;
                fixed(byte* paperMask=paper,water=entry,paint=ink,trace=when,tint=value,evaporation=dry){
                    for(int i=0;i<N*N;i++){
                        int pa=paperMask[i],ia=paint[i];
                        int q=step-water[i],age=step-trace[i];
                        if(q<29)pa=q<1?0:pa*q/29;
                        if(age<7)ia=age<1?0:ia*age/7;
                        int ground=(pa*(255-ia)+128)/255;
                        int alpha=ia+ground;
                        if(alpha<1){pix[i]=0;continue;}
                        int grey=(ground*248+ia*tint[i]+127)/255;
                        if(leave>0){
                            int m=evaporation[i]-leave+86;
                            if(m<=0){pix[i]=0;continue;}
                            if(m<86){alpha=alpha*m/86;grey=grey*m/86;}
                        }
                        if(negative)grey=alpha-grey;
                        pix[i]=(alpha<<24)|(grey*0x10101);
                    }
                }
                bitmap.AddDirtyRect(new Int32Rect(0,0,N,N));
            }finally{bitmap.Unlock();}
            return bitmap;
        }
        internal static void Draw(DC d,Kind kind,double p,double fade,bool dark){
            if(p<=0||fade>=1)return;
            BitmapSource image=sheets[(int)kind].Value.Image(p,fade,dark);
#if DEV
            if(Snapshot)image=image.Clone();
#endif
            d.DrawImage(image,new Rect(-180,-180,360,360));
        }
    }
}
