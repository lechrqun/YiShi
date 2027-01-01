// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Windows;
using System.Windows.Media;
using DC=System.Windows.Media.DrawingContext;

namespace YiShi {
    // A sword is one world unit long from the guard to the point. Every shot
    // fixes a point on it in screen space and specifies camera depth, pitch,
    // roll, azimuth. Both renderers use this rig, including the impact hold.
    internal static class SwordArt {
        internal const double Enter=.122,Hit=.684,Release=.728,Leave=.818;
        internal const double Launch=.082,Skim=.494,Exit=.672,SourceX=.842,SkimX=.172,Focal=1.32;
        internal static double WaterHeight(double u,double lake){
            double flight=Math.Pow(Math.Max(0,Math.Sin(Math.PI*Win.Limit(u,0,1))),1.41);
            return lake-.318*flight-.009*G(u,.4,.944);
        }
        internal const double EyeX=.5954,EyeY=.424;
        internal static double Length(bool dark,bool preview,bool slow=false){
            return dark?(preview?cutFrame[cutFrame.Length-1]/60.0:slow?6.80:3.40):(preview?4.12:slow?2.66:1.41);
        }
        internal static double Hold(bool dark,bool preview){return dark?(preview?.42:.16):(preview?.39:.114);}
        internal static double Fade(bool dark,bool preview){return dark?(preview?.65:.38):(preview?.72:.365);}
        // Times on the 60 Hz study print and the corresponding rig poses.
        // Spend time on the eye, the jaw and the ink binding to the blade.
        // The blackout and final cut remain brief. There are no duplicated poses.
        static readonly double[] cutFrame={0,14,40,63,91,120,155,187,210,251,301,322,349,373,410,449,481,517,546,575,599,615,648};
        static readonly double[] poseAtCut={0,.036,.068,.096,.157,.195,.224,.250,.278,.334,.411,.446,.498,.535,.579,.612,.653,.710,.762,.806,.866,.908,1};
        static readonly double[] rate=CutRates();
        static double[] CutRates(){
            // Shape-preserving cubic Hermite slopes for non-uniform key times.
            int n=cutFrame.Length;
            var r=new double[n];
            for(int i=1;i<n;i++){
                double h=cutFrame[i]-cutFrame[i-1],v=(poseAtCut[i]-poseAtCut[i-1])/h;
                if(i==1)r[0]=v;
                else{
                    double before=cutFrame[i-1]-cutFrame[i-2];
                    double u=(poseAtCut[i-1]-poseAtCut[i-2])/before;
                    r[i-1]=3*(before+h)/((before+2*h)/u+(2*before+h)/v);
                }
                r[i]=v;
            }
            return r;
        }
        internal static double Cue(bool dark,double fraction){
            double x=Win.Limit(fraction,0,1);
            if(!dark || x==0 || x==1)return x;
            double f=x*cutFrame[cutFrame.Length-1];
            int k=1;
            while(k<cutFrame.Length-1 && cutFrame[k]<f)k++;
            double h=cutFrame[k]-cutFrame[k-1],t=(f-cutFrame[k-1])/h,s=1-t;
            return poseAtCut[k-1]*s*s*(1+2*t)+poseAtCut[k]*t*t*(1+2*s)
                +h*t*s*(s*rate[k-1]-t*rate[k]);
        }
        // Screen() and Shot() also serve static artwork and geometric tests.
        // Only a moving shot passes through this clock. Mist stays attached to
        // the pose when the viewer switches speed halfway through a take.
        internal static void PlayFrame(DC d,double w,double h,double position,double now,bool dark,double fade,double density=1){
            double u=Cue(dark,position);
            double air=dark?6.40*u+.55*fade:now;
            Screen(d,w,h,u,air,dark,fade,density);
        }
        internal static double Poster(bool dark){return dark?.601:.423;}
        internal static double G(double t,double a,double b){t=Win.Limit((t-a)/(b-a),0,1);return t*t*(3-2*t);}
        static double Mix(double a,double b,double t){return a+(b-a)*t;}
        static double Power(double t,double a,double b,double k){return Math.Pow(Win.Limit((t-a)/(b-a),0,1),k);}
        // Film time and blade time deliberately differ. Let the storm and
        // the dragon have the stage alone before the point crosses the frame.
        internal static double Rise(double aspect){
            // On a vertical monitor a steeper guard would pass over the eye.
            return Math.Min(Win.Limit(.521/aspect,.153,.94),.398+.526*G(aspect,.543,1.406));
        }
        internal const double Call=.412,Bind=.550,Check=.762,Send=.806,Away=.897;
        internal static double Beat(double u){
            if(u<Call)return u*Enter/Call;
            if(u<Bind)return Mix(Enter,.36,(u-Call)/(Bind-Call));
            if(u<Check)return Mix(.36,Hit,(u-Bind)/(Check-Bind));
            if(u<Send)return Hit+(u-Check);
            if(u<Away)return Mix(Release,Leave,(u-Send)/(Away-Send));
            return Mix(Leave,1,(u-Away)/(1-Away));
        }
        internal static LunarDevice.Uniforms Shot(double a,double u,double time,double fade,bool dark){
            if(!dark)return Pose(a,u,time,fade,false);
            var frame=Pose(a,Beat(u),time,fade,true);
            frame.contact=(float)u;
            return frame;
        }
        // Field of view is kept identical in x and y. Portrait crops retain
        // the eye and the distant tower. Ultrawide crops retain the waterline.
        internal static LunarDevice.Uniforms Pose(double aspect,double p,double t,double fade,bool dark){
            const double original=1672.0/941;
            double dx=Math.Min(1,aspect/original),dy=Math.Min(1,original/aspect);
            double cropX=(1-dx)*(dark?.544:.427);
            double cropY=(1-dy)*(dark?.425:.679);
            double unit,theta,azimuth,bank,ax,ay,at,speed;
            double strikeX=(EyeX-cropX)/dx,strikeY=(EyeY-cropY)/dy;
            // Match the shallow bamboo silhouette to tall windows without
            // shifting the distant pines or the point of impact in the pool.
            double nearCrop=Mix(cropX,(1-dx)*.835,G(aspect,1.43,.829));
            double reach=Math.Sqrt(aspect*aspect+1);
            double low=Win.Limit(.668+(.806-.668)/dy,.749,.887);
            double dropY=low;
            if(dark){
                // Point first, edge-on and foreshortened. The guard catches
                // up as the blade rolls past the fang. The tip keeps advancing
                // during the bind. The only hold is just before the release.
                double rise=Rise(aspect);
                double slope=Math.Atan(rise);
                double c=Math.Cos(slope),s=Math.Sin(slope);
                double to=Win.Limit(.071*aspect,.038,.349);
                double altitude=Win.Limit(.637+.278/dy,.886,.925)-.143*G(aspect,1.16,.563);
                double span=aspect*.641/c;
                double follow=G(p,.284,Hit);
                double u=Win.Limit((p-Enter)/(.323-Enter),0,1);
                double flight=u*(.85+u*(1.3-1.15*u));
                double lift=Power(p,Release,Leave,1.29);
                double run=span*1.54*(1-flight);
                double brace=G(p,.281,.391);
                double bind=span*(.205*(1-follow)+.035*(1-brace));
                double line=run+bind+.0034*(1-G(p,Hit,Release))
                   -(1.239*reach+1.32*Math.Max(0,aspect-2.081))*lift;
                ax=to+line*c;
                ay=altitude-line*s;
                at=0;
                strikeX=(to+.499*span*c)/aspect;
                strikeY=altitude-.499*span*s;
                double roll=G(p,.217,.333);
                double grip=G(p,.303,.453);
                double tilt=G(p,.422,.625);
                double lockIn=G(p,.583,.684);
                double attack=G(p,Release,.812);
                // Constrain both *projected* ends. One hand checks the guard
                // as the point clears the cloud. Reconstruct the rigid sword
                // and its camera-space depth instead of dragging the hilt
                // backwards whenever the bevel rolls towards the lens.
                double runX=aspect*(.606+.042*follow-.238*(1-flight)+.066*lift);
                double depress=.273*(1-G(p,.213,.359))-.093*G(p,.328,.431)*(1-G(p,.431,.673));
                double inclination=rise*(1-depress);
                double delta=-.098*(1-roll)+.026*roll*(1-grip)-.089*attack;
                double rx=runX*(1-delta)-(ax-.5*aspect)*delta;
                double ry=-runX*inclination*(1-delta)-(ay-.5)*delta;
                double rz=delta*Focal,across=Math.Sqrt(rx*rx+ry*ry);
                azimuth=Math.PI+Math.Atan2(ry,rx);
                theta=Math.Atan2(rz,across);
                unit=Math.Sqrt(across*across+rz*rz);
                bank=-1.274+1.366*roll-.462*grip+.871*tilt-.294*lockIn+.881*attack;
                speed=G(p,Enter,.166)*G(p,.327,.257)+G(p,Release,.755)*G(p,.841,.798);
            }else{
                // A single arc pulled up from the pool. X never reverses.
                // The point picks up speed once it has skimmed the surface.
                double u=Win.Limit((p-Launch)/(Skim-Launch),0,1);
                double run=Win.Limit((p-Skim)/(Exit-Skim),0,1);
                double advance=(SourceX-SkimX)*u;
                double delta=(SourceX-SkimX)*(Exit-Skim)/(Skim-Launch);
                double skim=delta*run+(1.132-delta)*run*run;
                double incline=-.41+.856*G(u,.297,.756)-.368*G(u,.737,1.0);
                double az=Math.Atan(Win.Limit(incline/aspect,-.864,1.162));
                ax=(SourceX-advance-skim)*aspect;
                ay=WaterHeight(u,low)-.049*run*run;
                at=0;
                theta=-.089+.119*G(u,.23,.742)-.077*G(u,.811,1)-.075*run;
                unit=aspect*(.355+.138*G(u,.421,.925))/Math.Cos(az);
                azimuth=Math.PI-az;
                bank=-.721+.698*G(u,.165,.72)+.457*G(u,.765,1.0)+.396*run;
                speed=G(u,.147,.31)*.45+.546*G(u,.82,1.0);
                dropY=ay;
            }
            return new LunarDevice.Uniforms{
                aspect=(float)aspect,phase=(float)p,seconds=(float)t,fade=(float)fade,
                mode=dark?1:0,turn=(float)(ax-.5*aspect),angle=(float)azimuth,brush=(float)unit,
                close=(float)bank,drift=(float)speed,cy=(float)(ay-.5),horizon=(float)low,
                radius=(float)theta,lens=(float)at,
                eyeHeight=(float)cropX,cutDepth=(float)cropY,leafX=(float)dx,leafY=(float)dy,
                leafZ=(float)(dark?strikeX:nearCrop),leafSpin=(float)strikeY,leafTilt=(float)dropY,contact=(float)Skim
            };
        }
        // Pinhole projection of a position on the median plane. The light
        // fallback also uses this for the tip, the guard and the pommel.
        internal static Point Project(LunarDevice.Uniforms f,double x,double y){
            double c=Math.Cos(f.angle),s=Math.Sin(f.angle),p=Math.Cos(f.radius),z=Math.Sin(f.radius);
            double b=Math.Cos(f.close),r=Math.Sin(f.close),u=x+f.lens;
            double d=Math.Max(.025,1+f.brush*(u*z+y*p*r)/Focal);
            double a=(u*p-y*r*z)*f.brush,side=y*b*f.brush;
            return new Point(.5*f.aspect+(f.turn+a*c-side*s)/d,.5+(f.cy+a*s+side*c)/d);
        }
        internal static void Screen(DC d,double w,double h,double p,double time,bool dark,double fade,double density=1){
            if(p<=0 || fade>=1 || w<1 || h<1)return;
            var f=Shot(w/h,p,time,fade,dark);
            var frame=Panorama.Sword(w,h,density,f,dark);
            if(frame!=null)d.DrawImage(frame,new Rect(0,0,w,h));
            else SwordWash.Vector(d,w,h,dark,f);
        }
        public static void Draw(DC d,double x,double y,double scale,double p,double t,bool dark,double fade){
            double w=334*scale,h=302*scale;
            if(scale<=0)return;
            d.PushTransform(new TranslateTransform(x-w*.5,y-h*.5));
            d.PushClip(new RectangleGeometry(new Rect(0,0,w,h),16*scale,16*scale));
            Screen(d,w,h,p,t,dark,fade);
            d.Pop();d.Pop();
        }
    }

    // The loong remains immense in its cloud bank. Only the windblown ink
    // from its mane coils about the steel. Each station has a brush width,
    // a depth and a drying time. Row 2 describes the visible forelimb.
    internal static class SwordSpine {
        internal const int Count=129,Rows=11;
        internal struct Hand {
            internal double X,Y,Width,Angle,Yaw,Roll,Grip;
        }
        static double G(double x,double a,double b){return SwordArt.G(x,a,b);}
        internal static Hand Pose(LunarDevice.Uniforms f){
            double p=f.phase,reach=G(p,.239,.395),pull=G(p,.411,.569);
            Point tip=SwordArt.Project(f,0,0),guard=SwordArt.Project(f,-.981,0);
            Vector axis=guard-tip;
            double size=Win.Limit(f.aspect/1.761,.621,1.147);
            axis.Normalize();
            Vector side=new Vector(-axis.Y,axis.X);
            Point centre=guard+size*((.272-.292*reach-.084*pull)*axis+
                (.282-.133*reach+.037*pull)*side);
            return new Hand{
                X=centre.X,Y=centre.Y,
                Width=size*(.512+.176*reach-.136*pull),
                Angle=.185-.403*reach-.238*pull,
                Yaw=.573-.735*reach-.263*pull,Roll=-.415+.375*reach+.706*pull,
                Grip=G(p,.256,.369)*G(p,.578,.457)
            };
        }
        internal static void Evaluate(LunarDevice.Uniforms f,float[] joints){
            DragonStage.Rig(f,joints);
            var hand=Pose(f);
            double p=f.phase,wind=G(p,.279,.689),fuse=G(p,.453,.703);
            double small=Win.Limit(1.87/f.aspect,.626,1);
            double arc=0;
            for(int i=0;i<Count;i++){
                double t=i/(double)(Count-1);
                double take=G(t+1.264*fuse-1,-.042,.183);
                double born=G(t+1.357*G(p,.231,.549)-1,-.092,.236);
                double turn=-3.034+8.168*t+5.341*wind+.354*Math.Sin(6.42*t-3.71*wind);
                double width=small*(.069+.035*t+.016*Math.Sin(8.71*t-.237))*(1-.968*take);
                double z=width*Math.Cos(turn);
                double x=.027+t*1.066;
                double y=width*Math.Sin(turn)/(1-z*f.brush/SwordArt.Focal);
                double pressure=.3+.77*G(t,.047,.454)-.528*G(t,.719,.971)+.18*Math.Cos(12.247*t-.431);
                double brush=small*(.014+.078*pressure)*(.088+.912*Math.Sin(.12+2.893*t))*(1-.87*take);
                int k=4*i;
                if(i>0){
                    double a=x-joints[k-4],b=y-joints[k-3],c=z-joints[k-2];
                    arc+=Math.Sqrt(a*a+b*b+c*c);
                }
                joints[k++]=(float)x;joints[k++]=(float)y;
                joints[k++]=(float)z;joints[k]=(float)brush;
                k=4*(Count+i);
                joints[k++]=(float)arc;joints[k++]=(float)take;
                joints[k++]=(float)born;joints[k]=(float)turn;
            }
            int row=8*Count;
            joints[row++]=(float)hand.X;joints[row++]=(float)hand.Y;
            joints[row++]=(float)hand.Width;joints[row++]=(float)hand.Angle;
            joints[row++]=(float)hand.Yaw;joints[row++]=(float)hand.Roll;
            joints[row++]=(float)hand.Grip;joints[row]=(float)fuse;
        }
    }

    // Articulated head. All dimensions here are in picture-height units.
    // The drawing provides the material of the animal. A sampled surface
    // of joined anatomical volumes, a hinged mandible and a moving globe
    // are intersected separately in the fragment stage.
    internal static class DragonStage {
        internal const int W=640,H=360;
        internal const double A=1672.0/941.0,EyeX=995.0/1672,EyeY=398.0/941,F=2.42;
        const int N=SwordSpine.Count;
        static double G(double x,double a,double b){return SwordArt.G(x,a,b);}
        static double E(double x,double c,double r){double q=(x-c)/r;return Math.Exp(-q*q);}
        static double Blend(double x,double y,double a){return x+(y-x)*a;}
        static double Line(double[] path,double px){
            if(px<=path[0])return path[1];
            for(int i=2;i<path.Length;i+=2)
                if(px<path[i])return Blend(path[i-1],path[i+1],(px-path[i-2])/(path[i]-path[i-2]));
            return path[path.Length-1];
        }
        // Each section describes the lateral boundary of the corresponding
        // bone in its bind pose. The hair outside the solid is handled with
        // a wider, ink-sensitive boundary in the shader.
        static readonly double[] crest={0,755,382,673,398,628,401,586,418,564,453,542,540,500,577,480,627,455,650,417,677,374,670,333,691,296,680,167,733,141,800,74,953,-76,1673,-90};
        static readonly double[] under={0,435,382,580,396,612,411,652,404,689,427,731,493,703,
            533,706,570,695,604,710,646,681,760,662,848,663,952,642,1039,619,1092,617,1171,647,1231,642,1310,579,1431,597,1550,521,1673,411};
        static readonly double[] lip={0,698,413,681,457,692,496,692,545,676,591,660,615,656,655,653,705,637,774,612,887,589,990,570,1700,506};
        static readonly double[] beard={0,661,492,691,515,715,522,782,621,754,690,743,754,692,830,664,945,610,1720,489};
        static readonly double[] hair={0,629,534,637,562,631,591,629,620,628,642,623,665,615,
            681,606,705,597,743,578,773,567,801,558,824,554,847,550,884,548,915,549,943,553,
            974,561,995,569,1022,582,1047,599,1063,612,1083,631,1109,652,1138,668,1172,677,1672,677};
        static double Volume(double x,double y,double cx,double cy,double rx,double ry,double slope){
            double u=x-cx,v=y-cy;
            double a=(u+slope*v)/rx,b=(v-slope*u)/ry;
            double d=Math.Max(0,1-(a*a+b*b)/(1+slope*slope));
            return d*d*(3-2*d);
        }
        // Orthographic bind pose of the brow, cheek, masseter, nasal bridge,
        // nose and antler root. No screenshot data enters this map.
        static double Depth(double x,double y){
            return .058+.096*G(x,1182,1590)
                -.068*Volume(x,y,983,385,427,292,-.39)
                -.089*Volume(x,y,1027,319,248,87,-.58)
                -.058*Volume(x,y,1122,470,329,123,-.38)
                -.053*Volume(x,y,788,397,165,207,-.36)
                -.115*Volume(x,y,789,533,448,126,-.37)
                -.163*Volume(x,y,515,603,232,136,-.427)
                -.046*Volume(x,y,493,579,134,61,-.597)
                +.035*Volume(x,y,509,599,65,25,-.55)
                +.032*Volume(x,y,1008,395,95,57,-.543);
        }
        static byte Quant(double v){return (byte)(255*Win.Limit(v,0,1)+.5);}
        internal static byte[] Sculpt(){
            byte[] tex=new byte[W*H*4];
            double origin=Depth(995,398);
            for(int i=0;i<W;i++){
                double x=(i+.5)*1672/W,top=Line(crest,x),bottom=Line(under,x);
                // The return of the brow / antler is concave.
                top=Blend(top,Math.Min(top,408-1.84*(x-580)),G(x,584,618)*G(x,706,683));
                double upper=Line(lip,x),lower=Line(beard,x),curl=Line(hair,x);
                for(int j=0;j<H;j++){
                    double y=(j+.5)*941/H;
                    double z=Depth(x,y)-origin;
                    double edge=Math.Min(y-top,bottom-y);
                    double beardEdge=Math.Min(y-upper,lower-y);
                    double whisker=G(x,529,545)*G(x,1215,1091)*G(Math.Abs(y-curl),16.4,9.7);
                    int o=4*(j*W+i);
                    tex[o]=Quant(.50+z*1.84);
                    tex[o+1]=Quant(.5+edge/158.0);
                    tex[o+2]=Quant(.5+beardEdge/98.0);
                    tex[o+3]=Quant(whisker);
                }
            }
            return tex;
        }

        internal struct Pose {
            // Lens-space centre of the eye and the head orientation. Yaw
            // swings the muzzle in depth. The jaw rotates on its own axis.
            internal double X,Y,Zoom,Yaw,Nod,Roll,Jaw,Lid,Gaze,Glare,Drift,Lunge,Shake;
            internal Point Local(double x,double y,double depth){
                double c=Math.Cos(Yaw),s=Math.Sin(Yaw);
                double a=Math.Cos(Nod),b=Math.Sin(Nod);
                double d=1+depth/F;
                double h=x*d*c+depth*s,z=depth*c-x*d*s;
                double k=y*d*a-z*b;
                double inv=1/(1+(y*d*b+z*a)/F);
                return new Point(h*inv,k*inv);
            }
            internal Point Project(double x,double y,double depth){
                Point v=Local(x,y,depth);
                double ca=Math.Cos(Roll),sa=Math.Sin(Roll);
                return new Point(X+Zoom*(ca*v.X-sa*v.Y),Y+Zoom*(sa*v.X+ca*v.Y));
            }
        }
        internal static Pose At(double a,double u){
            // A long lens follows the eye as the head breaks through the
            // front cloud. The neck recoils ahead of the body on release.
            double draw=G(u,.163,.373),lift=G(u,.242,.422),aim=G(u,.386,.603);
            double wind=G(u,.608,.768),drive=G(u,.772,.869);
            double gaze=G(u,.176,.268),catchEye=G(u,.397,.461)-1.3*G(u,.482,.61);
            double jaw=G(u,.296,.441)*G(u,.564,.467);
            double second=G(u,.653,.734)*G(u,.794,.728);
            double posture=G(u,.42,.584);
            double w=Win.Limit((a-1.777)*.249,0,.384);
            double scale=Win.Limit(a/.974,.4,1)*(1+w);
            double nx=Blend(.709,EyeX,G(a,.61,1.73))-.029*G(a,1.91,3.23);
            double bias=Win.Limit(a/1.5,.57,1);
            double close=1-draw;
            double sway=G(u,.222,.334)*G(u,.573,.338);
            double fling=G(u,.362,.484)*G(u,.58,.484);
            double x=nx*a+a*((-.056-.115*gaze)*close+.15*sway-.006*fling+.064*wind-.572*drive);
            double y=EyeY+.011*w-.019*close+.103*(1-lift)-.105*lift*(1-aim)+.048*fling-.084*wind+.318*drive;
            double size=(1.093-.090*aim-.023*fling-.074*wind+.732*drive)*scale;
            double zoom=Blend(size,Win.Limit(3.7*scale,1.44,4.1),close*close*(1.54-.54*close));
            var head=new Pose{
                X=x-a*.5,Y=y-.5,Zoom=zoom,
                Roll=bias*(-.138*(1-lift)+.26*lift*(1-aim)-.093*fling+.141*wind-.323*drive),
                Yaw=-.396*(1-aim)+.282*fling+.252*wind-.522*drive,
                Nod=.173*(1-lift)-.132*lift*(1-aim)+.083*fling+.135*wind-.245*drive,
                Jaw=.218*jaw+.023*second,
                Lid=G(u,.159,.24)*(.91+.14*G(u,.249,.355)-.46*fling-.136*wind+.069*drive),
                Gaze=Win.Limit(.711-.465*gaze+.548*catchEye-.201*wind+.199*drive,.065,.911),
                Glare=E(u,.242,.037)+.38*E(u,.443,.046)+.62*E(u,.647,.052)+.96*E(u,.771,.021),
                Drift=sway,Lunge=drive,Shake=jaw
            };
            // Account for the steeper blade on portrait displays. Aim using a
            // fixed binding pose rather than chasing the fast-moving tip.
            double narrow=G(a,1.707,.811),wide=G(a,1.824,2.508);
            double weight=G(u,.289,.51)*G(u,.814,.658)*(narrow+wide);
            if(weight>0){
                var held=SwordArt.Pose(a,SwordArt.Beat(.601),1.5,0,true);
                Point tip=SwordArt.Project(held,0,0),guard=SwordArt.Project(held,-1,0);
                Point fang=head.Project((.365-EyeX)*A,.714-EyeY,Depth(608,667)-Depth(995,398));
                double adjust=.046*narrow*a;
                double by=tip.Y+(guard.Y-tip.Y)*(.5*a+fang.X+adjust-tip.X)/(guard.X-tip.X);
                head.X+=weight*adjust;
                head.Y+=weight*Win.Limit(by-fang.Y-.5,-.205,.201);
            }
            return head;
        }
        static void Put(float[] v,int i,double x,double y,double z,double w){
            int k=4*(2*N+i);
            v[k]=(float)x;v[k+1]=(float)y;v[k+2]=(float)z;v[k+3]=(float)w;
        }
        internal static void Rig(LunarDevice.Uniforms f,float[] v){
            double u=f.contact;
            var head=At(f.aspect,u);
            Put(v,2,head.X,head.Y,head.Zoom,head.Roll);
            Put(v,3,Math.Cos(head.Yaw),Math.Sin(head.Yaw),Math.Cos(head.Nod),Math.Sin(head.Nod));
            Put(v,4,head.Jaw,head.Lid,head.Gaze,head.Glare);
            Put(v,5,head.Drift,head.Lunge,head.Shake,u);
            // The painted guard and the coiling ink can be in front of the
            // cheek at the same time that they pass under teeth and feelers.
            for(int whisker=0;whisker<8;whisker++)Strand(u,head,whisker,v);
        }

        // Bend an inextensible strand in 3-D before projecting the centreline.
        // The distal end sees a delayed turn and settles after the root. All
        // impulses are evaluated in shot time, including after a seek.
        static Point Pivot(int w,double t){
            // Four independent tufts grow from the brow, temple and beard.
            if(w==4)return new Point(1057+1240*t,434-391*t+22*Math.Sin(t*15.8));
            if(w==5)return new Point(1132+1290*t,511-112*t+31*Math.Sin(16.78*t+.5));
            if(w==6)return new Point(1221+1320*t,309-537*t+28*Math.Sin(16.3*t+2.8));
            if(w==7)return new Point(1051+1410*t,170-610*t+34*Math.Sin(15.31*t+2.6));
            if(w==0){
                double x=536+654*t;
                return new Point(x,Line(hair,x));
            }
            if(w==1)return new Point(423-666*t,653+47*Math.Sin(8.677*t+.04)+69*t+29*Math.Pow(t,.65));
            if(w==2)return new Point(458-411*t,521+72*Math.Sin(4.181*t)*t-53*t);
            return new Point(223+206*t,592-65*Math.Pow(t,.472));
        }
        [ThreadStatic] static float[] samples;
        static void Strand(double u,Pose h,int w,float[] v){
            double heading=w==1 || w==2?-1:1;
            int row=(3+w)*N*4;
            if(samples==null)samples=new float[N*4];
            float[] src=samples;
            var prev=Pivot(w,0);
            double x=(prev.X-995)/941,y=(prev.Y-398)/941;
            double z=Depth(prev.X,prev.Y)-Depth(995,398)-(w==0?.015:.003);
            double first=0,last=0,phase=w*1.23;
            for(int i=0;i<N;i++){
                double t=i/(double)(N-1);
                if(i>0){
                    Point p=Pivot(w,t);
                    double dx=heading*(p.X-prev.X),dy=p.Y-prev.Y;
                    double len=Math.Sqrt(dx*dx+dy*dy)/941;
                    double lag=u-t*(w<2?.125:.096);
                    double turn=E(lag,.314,.063)-1.196*E(lag,.437,.058)+.471*E(lag,.526,.052);
                    double rush=E(lag,.764,.036)-1.48*E(lag,.851,.046);
                    double swing=.142*Math.Sin(26*lag-4.825*t+phase)+.079*Math.Sin(36*lag-7.3*t+2*phase);
                    double bend=heading*(turn*.491+rush*.64)+swing+.128*Math.Sin(4.1*t+1.84*phase)*h.Shake;
                    if(w>=4)bend=.543*bend+.112*Math.Sin(18*lag+phase+12*t);
                    double fan=G(t,0,w>=4?.37:.48);
                    double slope=Math.Atan2(dy,dx)+fan*bend;
                    double a=Win.Limit(slope,-1.04,1.04);
                    double b=(.247*Math.Sin(t*5.1-15*lag+phase)+.12*turn)*fan;
                    x+=heading*len*Math.Cos(a)*Math.Cos(b);
                    y+=len*Math.Sin(a)*Math.Cos(b);
                    z+=len*Math.Sin(b);
                    prev=p;
                }
                Point q=h.Local(x,y,z);
                double at=q.X*heading;
                if(i==0)first=at;else at=Math.Max(last+.00004,at);
                last=at;
                int r=4*i;
                src[r]=(float)at;src[r+1]=(float)q.Y;src[r+2]=(float)z;
                src[r+3]=(float)(.00665*(w==0?1:w==1?1.01:.69)*(.78+.223*Math.Cos(12*t+.927))*
                                     (.052+.948*Math.Pow(1-t,.56))*G(t,-.022,.047));
            }
            // Uniform horizontal sampling handles grazing angles without
            // seven dependent texture reads per strand per output pixel.
            int j=0;
            for(int i=0;i<N;i++){
                double xq=Blend(first,last,i/(double)(N-1));
                while(j<N-2 && xq>src[4*(j+1)])j++;
                int k=4*j,r=row+i*4;
                double dx=Math.Max(.00001,src[k+4]-src[k]);
                double pct=Win.Limit((xq-src[k])/dx,0,1);
                double slope=(src[k+5]-src[k+1])/dx;
                v[r]=(float)((j+pct)/(N-1));
                v[r+1]=(float)Blend(src[k+1],src[k+5],pct);
                v[r+2]=(float)Blend(src[k+2],src[k+6],pct);
                v[r+3]=(float)(Blend(src[k+3],src[k+7],pct)*Math.Sqrt(1+slope*slope));
            }
            Put(v,w+6,first,last,heading,0);
        }
    }
}