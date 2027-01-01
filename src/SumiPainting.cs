// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Runtime.CompilerServices;
using P=System.Windows.Point;

namespace YiShi {
    // A drawing is a timeline of individual deposits on paper. All brushwork
    // is procedural. The texture, arrival and drying times are computed once,
    // then replayed on the UI thread without allocating thousands of paths.
    internal sealed class SumiPainting {
        internal const int N=1152;
        const double Unit=360.0/N,Rad=Math.PI/180;
        readonly byte[] coverage=new byte[N*N],pigment=new byte[N*N],when=new byte[N*N];
        readonly byte[] paper=new byte[N*N],wet=new byte[N*N],dry=new byte[N*N];
        readonly float[] field=new float[256*256];
        static readonly Lazy<SumiPainting> sheet=new Lazy<SumiPainting>(()=>new SumiPainting());
        public static void Prepare(){var ready=sheet.Value;}
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static double Limit(double n){return n<0?0:n>1?1:n;}
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static double S(double n){return n<=0?0:n>=1?1:n*n*(3-2*n);}
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        static double Gate(double x,double low,double high){return S((x-low)/(high-low));}
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        double F(double x,double y){
            x+=4096;y+=4096;
            int a=(int)x,b=(int)y,k=(a&255)+((b&255)<<8);
            double i=x-a,j=y-b;i*=i*(3-2*i);j*=j*(3-2*j);
            double m=field[k]+(field[(k+1)&65535]-field[k])*i;k=(k+256)&65535;
            double n=field[k]+(field[(k+1)&65535]-field[k])*i;
            return m+(n-m)*j;
        }
        double Cloud(double x,double y){
            return .56*F(x,y)+.26*F(x*2.61+7,y*2.61)+.13*F(x*6.34,y*6.34+15)+.05*F(x*13.5,y*13.5);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        void InkAt(int k,double opacity,double time,double shade){
            if(opacity<=.004)return;
            byte a=(byte)(Limit(opacity)*255+.5);
            if(a<coverage[k])return;
            coverage[k]=a;pigment[k]=(byte)(Limit(shade)*255);
            when[k]=(byte)(Limit(time)*240);
        }
        SumiPainting(){
            var random=new Random(1862);
            for(int i=0;i<field.Length;i++)field[i]=(float)(random.NextDouble()*2-1);
            Parallel.For(0,N,new ParallelOptions{MaxDegreeOfParallelism=4},y=>{
                for(int x=0;x<N;x++)Ground(x,y);
            });
            Trigrams();Five();Spatter();
        }
        void Ground(int x,int y){
            int k=y*N+x;
            double dx=(x+.5)*Unit-180,dy=(y+.5)*Unit-180;
            double r=Math.Sqrt(dx*dx+dy*dy);
            if(r>179)return;
            double a=Math.Atan2(dy,dx);
            double grain=F(dx*2.65,dy*2.95),mist=Cloud(dx*.057+52,dy*.057-12);
            double weave=Cloud(dx*.28+111,dy*.28-123);
            double bleed=mist*12+weave*3.7+grain*.58;
            // A wet wash advances ahead of the bristles. It feathers out
            // beyond the outer stroke, leaving the rest of the desktop clear.
            double baseAlpha=(.945+.041*mist+.021*weave+.012*grain)*(1-Gate(r+bleed,116,161));
            double edge=.5+.5*Math.Sin(a*2.0-1.33+r*.025);
            double start=(r/355)*(.75+.29*edge)+.053*mist+.018*weave;
            paper[k]=(byte)(Limit(baseAlpha)*255);
            wet[k]=(byte)(Limit(start-.05)*240);
            dry[k]=(byte)(Limit(.29+.27*mist+.175*weave+.09*grain+.24*r/165+.065*Math.Sin(a*3))*182);
            if(r<58)Fish(k,dx,dy,r,a,weave,grain);
            if(r>119 && r<177)Outer(k,r,a,weave,grain);
            if(r>48 && r<99){
                double jitter=weave*.29+grain*.065;
                if(r<60){
                    double u=Cycle(a+1.73);
                    double dist=Math.Abs(r-53.35-jitter-.41*Math.Sin(a*2+.84));
                    double w=1.37+.71*Math.Sin(a+1.73);
                    InkAt(k,S((w*.5+.32-dist)*2.2)*.89,.055+u*.433,.055+.063*weave);
                    double thin=Math.Abs(r-56.5-jitter*.57-.83*Math.Sin(a-1.05));
                    InkAt(k,Limit((.61-thin)*2.4)*Gate(u,.055,.19)*Gate(u,.975,.71)*.75,.077+u*.453,.13);
                }else if(r>84){
                    double u=Cycle(-a+.69);
                    double dist=Math.Abs(r-88.1-jitter-.29*Math.Cos(a*3));
                    double w=.42+.71*Gate(u,.63,.18);
                    InkAt(k,Limit((w+.26-dist)*2.4)*.83,.225+.497*u,.05);
                    double v=Math.Abs(r-90.72-jitter-.66*Math.Sin(a*2.1+.27));
                    InkAt(k,Limit((.62-v)*2.7)*Gate(u,.027,.15)*Gate(u,.847,.53)*.65,.22+.57*u,.13);
                }
            }
        }
        static double Cycle(double radians){double t=radians/(2*Math.PI);return t-Math.Floor(t);}
        void Fish(int k,double x,double y,double r,double a,double wash,double grain){
            const double radius=48.9,half=radius*.5;
            if(r>radius+1.4)return;
            double arc=Math.Sqrt(x*x+Math.Pow(Math.Abs(y)-half,2))-half;
            bool black=x<0;
            if(y<0 && x>=0 && arc<0)black=true;
            if(y>=0 && x<0 && arc<0)black=false;
            double bend=Cycle(a-(black?Math.PI*.5:-Math.PI*.5));
            double offset=F(r*.42+3.6*bend,1.9*bend);
            double entry=.026+.376*(.74*Limit(bend/.575)+.26*(black?1-y/radius:1+y/radius)*.5);
            entry+=.018*offset+.019*wash+.005*grain;
            double alpha=S((radius+.32-r+.27*grain+.46*wash)*1.66);
            double fiber=F(r*1.58+1.25*Math.Sin(4*a),bend*9+23);
            double tone=black?.047+.086*wash+.024*grain+.034*fiber:.979+.045*wash+.016*grain;
            if(r>39 && bend<.25 && black)tone+=Gate(r,39,49)*Gate(fiber+.33*wash,.11,.84)*.56;
            double eye=Math.Sqrt(x*x+Math.Pow(Math.Abs(y)-half,2));
            double iris=S((5.9-eye+.24*wash+.12*grain)*1.9);
            if(iris>0){
                tone+=(y<0?.982-tone:.036-tone)*iris;
                entry=.375+eye*.006+.01*wash;
            }
            if(r>48.28+wash*.24)tone=.054+.14*wash;
            InkAt(k,alpha,entry,tone);
        }
        void Outer(int k,double r,double a,double fiber,double grain){
            // Winding past the origin twice gives a loaded opening and a dry
            // tapered flick that overlaps it, each with its own curvature.
            double u=Cycle(a+2.70);
            Sweep(k,r,u,fiber,grain);
            if(u<.103)Sweep(k,r,u+1,fiber,grain);
        }
        void Sweep(int k,double r,double u,double fiber,double grain){
            double q=u/1.103;
            double distance=u*861;
            double start=Gate(q,0,.033),end=Gate(q,1,.80);
            double bend=2.1*Math.Sin(u*9.26+1.6)+2.0*Math.Sin(u*13.58+.4)-4.3*Math.Cos(u*6.28);
            double axis=141.2+bend+17*Gate(q,.81,1)+.43*F(distance*.03,.6);
            double weight=8.15+3.5*Math.Sin(8.5*u+1.15)+1.17*Math.Sin(15.7*u-1)+
                          2.1*Gate(u,.24,.05)+.54*F(distance*.018,18);
            weight*=.72+.28*start;
            double width=weight*(.32+.68*end);
            double norm=(r-axis)/width;
            double deflect=F(distance*.012,norm*3.1);
            double z=norm+.047*deflect+.021*fiber;
            double hair=F(z*24+deflect*.38,distance*.0097)+.24*F(z*63,distance*.017);
            double dryPen=.16+.8*Gate(q,.035,.42)+.45*Gate(q,.7,.91)-.39*Gate(q,.56,.72);
            double a=Math.Abs(z);
            double rim=1.0+.051*fiber+.035*grain+.071*hair;
            double cap=Gate(distance+z*7+hair*4,0,8);
            double tip=Gate(q+.036*hair-.01*grain-.028*norm,1,.965);
            double opacity=Gate(a,rim+.032,rim-.035)*cap*tip;
            double streak=Gate(hair*.69+fiber*.17+grain*.125+dryPen*.63+a*.22,.59,1.04);
            double skip=Gate(a,.4,1.03)*Gate(hair,-.34,.65);
            double ink=opacity*(1-.98*streak)*(1-skip*.78)*(.98+.059*fiber+.025*grain);
            if(a>1 && a<1.56){
                double strays=Gate(hair*.83+fiber*.25+grain*.08,.29,.76);
                ink=Math.Max(ink,strays*Gate(a,1.56,1.03)*cap*tip*.84);
            }
            double t=.095+.832*(q-.058*Math.Sin(q*2*Math.PI))+.0047*hair-.008*(norm-.13)*(norm-.13);
            double tone=.044+.054*fiber+.018*grain+.081*dryPen+.097*hair;
            InkAt(k,ink,t,tone);
            // Satellite bristles leave fine parallel, intermittently broken trails.
            for(int n=-1;n<=1;n+=2){
                double trail=axis+n*(weight+3.2+3.8*Math.Sin(u*4.2+2.23*n));
                double dab=Gate(Math.Abs(r-trail-fiber*.39),1.27,.06)*Gate(hair*.3+fiber*.1+Math.Cos(q*12.7+n*.88),-.58,.49);
                InkAt(k,dab*.67*start*end,t+.015,.11+.13*fiber);
            }
            double outer=Math.Abs(r-157.55-1.91*Math.Sin(u*9+3)-fiber*.35);
            InkAt(k,Gate(outer,1.04,.04)*Gate(q,.08,.21)*Gate(q,.89,.59)*.71,t+.03,.205);
        }
        static P Rotate(P p,double angle,P at){
            double a=angle*Rad;
            return new P(at.X+Math.Cos(a)*p.X-Math.Sin(a)*p.Y,at.Y+Math.Sin(a)*p.X+Math.Cos(a)*p.Y);
        }
        // Brush paths are reconstructed as smooth cubic splines. The nearest
        // length and signed perpendicular offset define the pigment at a pixel.
        void Stroke(P center,double angle,double from,double to,double width,int type,params double[] xy){
            var points=new List<P>();
            for(int i=0;i<xy.Length;i+=2)points.Add(Rotate(new P(xy[i],xy[i+1]),angle,center));
            var path=new List<P>();var lengths=new List<double>();double total=0;
            for(int i=0;i<points.Count-1;i++){
                P p0=points[Math.Max(0,i-1)],p1=points[i],p2=points[i+1],p3=points[Math.Min(points.Count-1,i+2)];
                int n=points.Count>2?5:1;
                for(int j=0;j<n;j++){
                    double t=j/(double)n,v=1-t;
                    P c1=p1+(p2-p0)/6,c2=p2-(p3-p1)/6;
                    P p=new P(v*v*v*p1.X+3*v*v*t*c1.X+3*v*t*t*c2.X+t*t*t*p2.X,
                              v*v*v*p1.Y+3*v*v*t*c1.Y+3*v*t*t*c2.Y+t*t*t*p2.Y);
                    if(path.Count>0)total+=(p-path[path.Count-1]).Length;
                    path.Add(p);lengths.Add(total);
                }
            }
            var end=points[points.Count-1];
            total+=(end-path[path.Count-1]).Length;path.Add(end);lengths.Add(total);
            var rect=Rect.Empty;
            foreach(var p in path)rect.Union(p);
            rect.Inflate(width*1.4,width*1.4);
            double seed=from*290;
            for(int iy=Math.Max(0,(int)((rect.Top+180)/Unit));iy<N && (iy+.5)*Unit<rect.Bottom+180;iy++)
            for(int ix=Math.Max(0,(int)((rect.Left+180)/Unit));ix<N && (ix+.5)*Unit<rect.Right+180;ix++){
                double x=(ix+.5)*Unit-180,y=(iy+.5)*Unit-180;
                double min=1E9,pos=0,side=0;
                for(int j=1;j<path.Count;j++){
                    P a=path[j-1],b=path[j];double vx=b.X-a.X,vy=b.Y-a.Y;
                    double l=lengths[j]-lengths[j-1];if(l<.001)continue;
                    double tx=x-a.X,ty=y-a.Y;
                    double t=Limit((tx*vx+ty*vy)/(l*l));
                    double X=tx-t*vx,Y=ty-t*vy;
                    double ds=X*X+Y*Y;
                    if(ds<min){min=ds;pos=lengths[j-1]+t*l;side=(tx*vy-ty*vx)/l;}
                }
                double v=pos/total;double h=width*.5;
                if(type==0)h*=.96+.088*Math.Cos(v*4.4+seed)+.04*Math.Sin(v*9.7);
                if(type==1)h*=.18+.97*Math.Pow(1-v,.56);
                if(type==2)h*=.36+.8*Math.Sin(v*2.28);
                if(type==3)h*=.2+.88*Gate(v,.02,.39)*Gate(v,1,.68);
                double grain=F(x*2.42,y*2.42);double wash=F(x*.39+seed,y*.37);
                double z=side/(h+.02);
                double bristle=F(z*6.7+seed,.018*pos)+.25*grain;
                double radius=(type==0?.44:.23)*wash+.14*grain+h+.19*bristle;
                double distance=Math.Sqrt(min);
                double a1=S((radius-distance+.28)/.56);
                if(type==0){
                    double pinch=(pos==0 || pos==total)?.53:1;
                    if(pinch<1 && Math.Abs(side)<distance*.87)a1*=Gate(distance,h*.68,h*.28);
                }
                double skip=Gate(bristle+v*.27+.22*Math.Abs(z)+grain*.175,.70,1.19);
                a1*=1-.94*skip*Gate(v,-.2,.9);
                double arrival=from+(to-from)*Limit(v+.035*bristle);
                InkAt(iy*N+ix,a1,arrival,.044+.061*wash+.02*grain+.037*bristle);
            }
        }
        void Trigrams(){
            string[] lines={"101","000","110","111","010","001","100","011"};
            for(int j=0;j<8;j++){
                int i=(7+j)%8;
                for(int n=0;n<3;n++){
                    double t=.235+.075*j+.035*n;
                    double r=101.6+n*9.2,angle=i*45;
                    double y=-r,slant=.32*Math.Sin(97*t);
                    if(lines[i][n]=='1'){
                        Stroke(new P(),angle,t,t+.068,5.05,0,-19.4,y+.36, -6,y-.1,5,y+.05,19.4,y-.2+slant);
                    }else{
                        Stroke(new P(),angle,t,t+.029,5.05,0,-19.4,y+.22,-11,y-.03,-5.1,y+.13);
                        Stroke(new P(),angle,t+.037,t+.068,5.05,0,5.1,y,12,y-.02,19.4,y-.28+slant);
                    }
                }
            }
        }
        void Five(){
            // Original brush paths for the five characters, in writing order.
            P p=Ink.Polar(72,-90);double t=.162;
            Stroke(p,0,t,t+.046,2.58,2,-5.6,-4.2,-5.55,-1.2,-6.67,1.2);
            Stroke(p,0,t+.024,t+.069,2.94,1,7.2,-5.6,5.24,-3.17,2.13,-1.11);
            Stroke(p,0,t+.049,t+.125,2.87,1,.38,-9.15,.8,-8.27,-.32,-1.42,-2.98,4.84,-8.92,9.11);
            Stroke(p,0,t+.088,t+.156,2.77,3,.45,-2.81,2.4,1.76,5.9,5.82,10.27,8.14);
            p=Ink.Polar(72,-18);t=.258;
            Stroke(p,0,t,t+.045,2.08,3,-7,-2.3,-3.96,-2.24,2.45,-3.44,6.62,-3.15);
            Stroke(p,0,t+.029,t+.102,2.76,1,-1.5,-9.1,.17,-8.06,-.36,-1.5,-.68,5.42);
            Stroke(p,0,t+.082,t+.156,2.52,3,-9.45,6.98,-5.42,6.68,4.14,5.81,9.48,6.53);
            p=Ink.Polar(72,54);t=.355;
            Stroke(p,0,t,t+.06,2.1,1,.45,-9.4,-2.63,-5,-6.3,-1.17,-10.81,1.44);
            Stroke(p,0,t+.018,t+.075,2.16,3,.5,-8.2,4.05,-4.1,7.3,-1.73,11.4,-.5);
            Stroke(p,0,t+.047,t+.077,1.29,3,-4.4,-1.72,.4,-2.5,4.05,-2.63);
            Stroke(p,0,t+.071,t+.095,1.53,3,-6.13,1.51,-1.4,.85,5.27,.29);
            Stroke(p,0,t+.08,t+.129,1.86,1,-.94,-2.41,-.11,-1.62,-.45,6.7);
            Stroke(p,0,t+.102,t+.125,1.96,2,-4.72,2.83,-3.16,5.14);
            Stroke(p,0,t+.123,t+.143,2.1,1,4.51,2.46,2.52,5.13);
            Stroke(p,0,t+.138,t+.171,1.98,3,-8.97,8.32,-4.3,7.38,3.95,6.99,8.26,7.61);
            p=Ink.Polar(72,126);t=.464;
            Stroke(p,0,t,t+.069,2.48,1,-1.65,-9.7,.02,-8.65,-.16,7.75,-1.37,9.11,-4.1,6.4);
            Stroke(p,0,t+.029,t+.098,2.07,1,-9.8,-.7,-6.51,-1.18,-3.44,-2.25,-5.71,2.46,-10.44,6.72);
            Stroke(p,0,t+.065,t+.109,2.46,1,7.34,-5.32,6.34,-3.96,2.26,-.73);
            Stroke(p,0,t+.093,t+.155,2.61,3,.45,-4.7,2.47,.51,5.86,4.09,10.82,6.42);
            p=Ink.Polar(72,198);t=.567;
            Stroke(p,0,t,t+.048,2.08,3,-8.42,-1.9,-5.6,-1.89,3.68,-3.28,7.84,-3.32);
            Stroke(p,0,t+.026,t+.10,2.54,1,-1.37,-9.8,.13,-8.62,-.15,-2.48,-.56,9.91);
            Stroke(p,0,t+.062,t+.127,2.54,1,-.18,-2.6,-3.61,1.65,-7.64,5.41,-10.42,6.8);
            Stroke(p,0,t+.095,t+.165,2.62,3,.54,-2.64,3.35,1.32,6.1,4.07,10.55,6.47);
        }
        void Drop(double x,double y,double radius,double time,double strength){
            for(int j=Math.Max(0,(int)((y-radius-1+180)/Unit));j<N && j*Unit<y+radius+181;j++)
            for(int i=Math.Max(0,(int)((x-radius-1+180)/Unit));i<N && i*Unit<x+radius+181;i++){
                double dx=(i+.5)*Unit-180-x,dy=(j+.5)*Unit-180-y;
                double r=Math.Sqrt(dx*dx+dy*dy);double grain=F(dx*1.9,dy*2.1);
                double alpha=S((radius-r+.255+grain*radius*.28)/.49)*strength;
                InkAt(j*N+i,alpha,time+.006*r,.053+.12*grain);
            }
        }
        void Spatter(){
            var rand=new Random(39);
            foreach(double u in new[]{.002,.32,.633,.962}){
                int n=u==.002?48:u>.9?24:13;
                for(int i=0;i<n;i++){
                    double dir=u*360-154.7+(rand.NextDouble()-.42)*(i==0?4:18);
                    double radius=151+rand.NextDouble()*19;
                    if(i%7==0)radius=126+rand.NextDouble()*9;
                    var a=Ink.Polar(radius,dir);
                    double s=(.18+Math.Pow(rand.NextDouble(),5)*1.23)*(i==0?2.03:1);
                    Drop(a.X,a.Y,s,.122+u*.785+rand.NextDouble()*.058,.36+.64*rand.NextDouble());
                }
            }
        }

#if DEV
        public static bool Snapshot=true;
#endif
        WriteableBitmap bitmap;
        double last=-1,lastFade=-1;
        bool negative;
        unsafe BitmapSource Image(double progress,bool dark,double fade){
            if(bitmap==null)bitmap=new WriteableBitmap(N,N,96,96,PixelFormats.Pbgra32,null);
            if(progress==last && lastFade==fade && dark==negative)return bitmap;
            last=progress;negative=dark;lastFade=fade;
            int tick=Win.Px(progress*256),recede=Win.Px(fade*275);
            bitmap.Lock();
            try{
                int* pixels=(int*)bitmap.BackBuffer;
                fixed(byte* amount=coverage,ink=pigment,arrival=when,wash=paper,bleed=wet,trail=dry){
                    for(int i=0;i<N*N;i++){
                        int a=amount[i],b=wash[i];
                        int j=tick-arrival[i],w=tick-bleed[i];
                        if(w<46)b=w<=0?0:b*w/46;
                        if(j<7)a=j<=0?0:a*j/7;
                        int under=(b*(255-a)+127)/255;
                        int alpha=under+a;
                        if(alpha==0){pixels[i]=0;continue;}
                        int v=(under*250+a*ink[i]+127)/255;
                        if(dark)v=alpha-v;
                        if(recede>0){
                            int h=trail[i]-recede+92;
                            if(h<=0){pixels[i]=0;continue;}
                            if(h<92){alpha=alpha*h/92;v=v*h/92;}
                        }
                        pixels[i]=(alpha<<24)|(v*0x10101);
                    }
                }
                bitmap.AddDirtyRect(new Int32Rect(0,0,N,N));
            }finally{bitmap.Unlock();}
            return bitmap;
        }
        public static void Draw(DrawingContext dc,double cx,double cy,double scale,double progress,bool dark,double fade){
            var img=sheet.Value.Image(progress,dark,fade);
            double r=180*scale;
#if DEV
            if(Snapshot)img=img.Clone();
#endif
            dc.DrawImage(img,new Rect(cx-r,cy-r,r*2,r*2));
        }
    }
}
