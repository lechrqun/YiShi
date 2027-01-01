// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DC=System.Windows.Media.DrawingContext;
using P=System.Windows.Point;

namespace YiShi {
    internal static class Panorama {
        static readonly object gate=new object();
        static LunarDevice device;
        static bool attempted,closed;
        internal static string Issue;
        internal static bool Ready {get{return device!=null;}}
        internal static bool Software {get{return device!=null && device.Software;}}
#if DEV
        internal static bool ForceSoftware,ForceVector;
#endif
#if !SWORD_THEATRE
        static string predicted;
        static long nearest;
        static int warmRequest;
        static Task warming;
        internal static bool PreparingMoon {
            get{return predicted==Magic.MoonId && warming!=null && !warming.IsCompleted;}
        }
        internal static void Approach(string style,int width,int height){
            if(!Magic.BladeTheme(style) && style!=Magic.MoonId && style!=Magic.MirrorId)return;
            if(width<1 || height<1 || closed)return;
            long now=Stopwatch.GetTimestamp();
            if(style==predicted && (now-nearest)/(double)Stopwatch.Frequency<16)return;
            predicted=style;nearest=now;
            int request=System.Threading.Interlocked.Increment(ref warmRequest);
            warming=Task.Run(delegate{
                try{
                    Prepare(style);
                    lock(gate){
                        // The pointer may already have left while textures loaded.
                        if(request!=System.Threading.Volatile.Read(ref warmRequest) || closed || device==null || device.Software)return;
                        bool sword=Magic.BladeTheme(style);
                        double k=Math.Min(1,Math.Min((sword?2880:2560)/(double)Math.Max(width,height),Math.Sqrt(budget/((double)width*height))));
                        int w=Math.Max(1,Win.Px(width*k)),h=Math.Max(1,Win.Px(height*k));
                        device.Prime(w,h,style);
                    }
                }catch(Exception){/* The normal render path handles device loss. */}
            });
        }
#endif
        static int elapsedFrames,slowFrames;
#if DEV
        internal static Action<double> CostProbe;
#endif
        static double budget=2780000;
        static void StartSoftware(){
            try{
                device=new LunarDevice(true);
                budget=Environment.ProcessorCount>=10?360000:Environment.ProcessorCount>=6?207360:116640;
            }catch(Exception ex){Fail(ex);}
        }
        static void WatchCost(double ms){
#if DEV
            if(CostProbe!=null)CostProbe(ms);
#endif
            if(ms>19)slowFrames++;
            if(++elapsedFrames<8)return;
            if(slowFrames>=4)budget=Math.Max(Software?72000:327680,budget*.585);
            elapsedFrames=slowFrames=0;
        }
        internal static void Preload(string id){
#if !SWORD_THEATRE
            if(id==Magic.RiverId){RiverScroll.Preload();return;}
#endif
            Task.Run(delegate{Prepare(id);});
        }
        internal static void Prepare(string id){
#if !SWORD_THEATRE
            if(id==Magic.RiverId){RiverScroll.Prepare();return;}
#endif
            lock(gate){
                if(closed)return;
                if(!attempted){
                    attempted=true;
#if DEV
                    if(ForceVector)return;
                    if(ForceSoftware)StartSoftware();else
#endif
                    try{device=new LunarDevice();}
                    catch(Exception ex){Fail(ex);StartSoftware();}
                }
                if(device==null)return;
                try{
                    if(Magic.BladeTheme(id))device.WarmBlade(id==Magic.RiftId);
#if !SWORD_THEATRE
                    else device.WarmSky(id==Magic.MirrorId);
#endif
                }catch(Exception ex){
                    bool software=device.Software;Fail(ex);
                    if(!software)StartSoftware();
                }
            }
        }
        static void Fail(Exception ex){
            if(device!=null)device.Dispose();device=null;
            Issue=ex.ToString();
#if DEV
            Console.WriteLine("Lunar renderer fallback: "+Issue);
#endif
        }
#if DEV
        internal static bool HasTargets {get{lock(gate){return device!=null && device.HasTargets;}}}
#endif
        internal static void Release(){
#if !SWORD_THEATRE
            System.Threading.Interlocked.Increment(ref warmRequest);
#endif
            lock(gate){if(device!=null)device.ReleaseTargets();}
        }
        internal static void Shutdown(){
            lock(gate){closed=true;if(device!=null)device.Dispose();device=null;}
        }
#if !SWORD_THEATRE
        static double G(double u,double a,double b){
            u=Win.Limit((u-a)/(b-a),0,1);return u*u*(3-2*u);
        }
        internal static BitmapSource Frame(int width,int height,double p,double time,double fade,bool local,double aspect,bool mirror=false){
            Prepare(mirror?Magic.MirrorId:Magic.MoonId);
            lock(gate){
                if(device==null)return null;
                double phase=p/MoonTide.Stage;
                var frame=new LunarDevice.Uniforms{
                    phase=(float)p,seconds=(float)time,fade=(float)fade,turn=(float)(mirror?MirrorStroke.Sweep(phase):MoonTide.Sweep(phase)),
                    angle=(float)phase,mode=local?1:0,brush=(float)G(phase,0,.065),
                    aspect=(float)aspect,close=(float)(MoonTide.End*MoonTide.Stage),
                    drift=(float)G(p,MoonTide.End*MoonTide.Stage,.995)};
                try{return device.Render(width,height,frame,mirror);}
                catch(Exception ex){
                    bool software=device.Software;
                    Fail(ex);
                    // Recover from a driver reset using the same shader with
                    // a smaller target on Windows' software rasterizer.
                    if(!software)StartSoftware();
                    return null;
                }
            }
        }
#endif
        internal static BitmapSource Sword(double w,double h,double density,LunarDevice.Uniforms f,bool dark){
            Prepare(dark?Magic.RiftId:Magic.LightId);
            lock(gate){
                if(device==null)return null;
                try{
                    double k=Math.Min(density,Math.Min(2880/Math.Max(w,h),Math.Sqrt(budget/(w*h))));
                    int width=Math.Max(1,Win.Px(k*w)),height=Math.Max(1,Win.Px(k*h));
                    long begin=Stopwatch.GetTimestamp();
                    var image=device.RenderBlade(width,height,f,dark);
                    WatchCost((Stopwatch.GetTimestamp()-begin)*1000.0/Stopwatch.Frequency);
                    return image;
                }catch(Exception ex){
                    bool software=device.Software;Fail(ex);
                    if(!software)StartSoftware();return null;
                }
            }
        }
#if !SWORD_THEATRE
        internal static void Disc(DC d,double x,double y,double r,double p,double t,double fade){
            double a=G(p,MoonTide.End,.94)*(1-fade);if(a<=0)return;
            d.PushOpacity(a);
            Ink.Dot(d,Ink.Radial(.35,.18,"FFEDFBFF","FFC2E3FF","FFAADBEB","FFF6FFFF"),x,y,r);
            d.Pop();
        }
        // Even without Direct3D the same grove, stroke and horizon are used.
        // The ordinary WPF pass only needs a flat water layer and one disc.
        static void Fallback(DC d,double w,double h,double p,double t,double fade){
            var f=new LunarDevice.Uniforms{aspect=(float)(w/h),phase=(float)p,seconds=(float)t};
            LunarFlight.Pose(ref f);
            double sea=h*f.horizon,x=w*.5,cy=h*f.cy,r=h*f.radius;
            double k=G(p,.129,.433),rise=G(p,.455,.613);
            d.PushClip(new RectangleGeometry(new Rect(0,0,w,h)));
            d.PushOpacity(1-G(fade,.02,.965));
            if(k>0){
                d.PushOpacity(k);
                double span=w/(.69+.31*G(w/h,.53,1.61));
                var sky=new Rect(x-.5*span,0,span,sea/.948);
                d.DrawImage(MoonTide.Grove,sky);
                d.PushTransform(new MatrixTransform(1,0,0,-1,0,2*sea));
                d.DrawImage(MoonTide.Grove,sky);d.Pop();
                d.DrawRectangle(Ink.Fade(Math.PI*.5,"7A2B6B82","C00C263B","E5041224"),null,new Rect(0,sea,w,h-sea));
                d.PushOpacity(.43*(1-rise));
                d.DrawRectangle(Ink.B("B9D2DA"),null,new Rect(0,0,w,h));d.Pop();
                if(rise>0){
                    d.PushOpacity(rise);
                    d.DrawEllipse(Ink.Radial(.5,.5,"E4DEF6FF","6181D8FB","00032654"),null,new P(x,cy),r*1.61,r*1.61);
                    Disc(d,x,cy,r,1,t,0);
                    d.PushOpacity(.29);
                    Disc(d,x,2*sea-cy,r,1,t,0);d.Pop();
                    Waterlight.Horizon(d,w,h,x,sea,r,t,1,fade);
                    Waterlight.Draw(d,w,h,x,sea,r,t,1,fade);
                    d.Pop();
                }
                d.Pop();
            }
            MoonTide.Stroke(d,x,cy,r,p/MoonTide.Stage,t,rise);
            d.Pop();d.Pop();
        }
        internal static void Draw(DC d,string id,double w,double h,double p,double t,double fade,double density=1){
            if(p<=0 || fade>=1 || w<=0 || h<=0)return;
            if(id==Magic.RiverId){RiverScroll.Stage(d,w,h,p,t,fade);return;}
            Prepare(id);
            double scale=Math.Min(density,Math.Min(2560/Math.Max(w,h),Math.Sqrt(budget/(w*h))));
            int width=Math.Max(1,Win.Px(w*scale)),height=Math.Max(1,Win.Px(h*scale));
            long started=Stopwatch.GetTimestamp();
            bool mirror=id==Magic.MirrorId;
            var bitmap=Frame(width,height,p,t,fade,false,w/h,mirror);
            if(bitmap!=null)WatchCost((Stopwatch.GetTimestamp()-started)*1000.0/Stopwatch.Frequency);
            if(bitmap!=null)d.DrawImage(bitmap,new Rect(0,0,w,h));
            else if(mirror)MirrorLake.Fallback(d,w,h,p,t,fade);
            else Fallback(d,w,h,p,t,fade);
        }
#endif
    }
}
