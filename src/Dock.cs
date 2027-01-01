// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using Box=System.Drawing.Rectangle;
using Pt=System.Drawing.Point;

namespace YiShi {
    internal sealed class HandleArt:FrameworkElement {
        public string Side="right";
        public static void Paint(DrawingContext d,double w,double h,string side){
            d.PushTransform(new TranslateTransform(w*.5,h*.5));
            d.PushTransform(new RotateTransform(side=="top"?90:side=="bottom"?-90:side=="left"?180:0));
            double scale=Math.Min(w,h)/11;
            d.PushTransform(new ScaleTransform(scale,scale));
            Ink.Rounded(d,new Rect(-5,-26,16,52),6.3,Ink.B("EC161616"),Ink.Pen("F7F7F7",.95));
            Ink.Shape(d,"M1.9,-5 L-1.3,0 1.9,5",null,Ink.Pen("F8F8F8",1.4));
            d.Pop();d.Pop();d.Pop();
        }
        protected override void OnRender(DrawingContext d){
            Paint(d,ActualWidth,ActualHeight,Side);
        }
    }
    internal sealed class EdgeHandle:FloatWindow {
        readonly HandleArt face=new HandleArt();
        public EdgeHandle():base(false,false){Content=face;Title=I18n.T("一式 · 移到此处展开");}
        public void At(Box anchor,Box work,string side){
            var p=Win.Center(anchor);double k=anchor.Width/66.0;
            int a=Win.Px(k*11),b=Win.Px(k*56);
            bool vertical=side=="left" || side=="right";
            var r=vertical?new Box(side=="left"?work.Left:work.Right-a,p.Y-b/2,a,b):
                 new Box(p.X-b/2,side=="top"?work.Top:work.Bottom-a,b,a);
            face.Side=side;face.InvalidateVisual();
            Present(Win.Inside(r,work,0));
        }
    }

    // The exposed grip accepts media drops and right clicks. Only the small section
    // next to the parked button responds. The pointer is never moved.
    internal sealed class EdgeDock:IDisposable {
        readonly Wand wand;
        readonly Options settings;
        readonly Func<bool> pinned;
        internal readonly EdgeHandle Grip=new EdgeHandle();
        readonly DispatcherTimer timer=new DispatcherTimer(DispatcherPriority.Input);
        readonly Stopwatch clock=Stopwatch.StartNew();
        Box area,screen,anchor,original;
        double visible=1;
        long last,keepUntil;
        bool manual,closing;
        string parked="";
        internal bool Sleeping {get{return parked!="" && visible<=0;}}
        internal bool Collapsed {get{return manual;}}
        internal string Side {get{return parked;}}
#if DEV
        internal Func<Pt?> Sample {get;set;}
#endif
        public EdgeDock(Wand button,Options options,Func<bool> keep){
            wand=button;settings=options;pinned=keep;
            timer.Tick+=delegate{Tick();};
        }
        static string Nearest(Box b,Box work,bool force){
            var gaps=new[]{b.Left-work.Left,work.Right-b.Right,b.Top-work.Top,work.Bottom-b.Bottom};
            int best=0;
            for(int i=1;i<4;i++)if(gaps[i]<gaps[best])best=i;
            return force || gaps[best]<=Win.Px(b.Width*.16)?new[]{"left","right","top","bottom"}[best]:"";
        }
        public static string Closest(Box box,Box work){return Nearest(box,work,false);}
        public static Box Snap(Box box,Box work,string edge){
            int pad=-Math.Max(2,Win.Px(box.Width*.055));
            if(edge=="left")box.X=work.Left+pad;
            else if(edge=="right")box.X=work.Right-box.Width-pad;
            else if(edge=="top")box.Y=work.Top+pad;
            else if(edge=="bottom")box.Y=work.Bottom-box.Height-pad;
            return Win.Inside(box,work,pad);
        }
        public static bool AtEdge(Pt point,Box anchor,Box work,Box full,string edge){
            // Respond at the usable edge, and at the physical edge if there
            // is a taskbar. Never monitor a whole side of the desktop.
            var p=Win.Center(anchor);
            int band=Math.Max(4,Win.Px(anchor.Width*.181)),half=Win.Px(anchor.Width*.55);
            if(!full.Contains(point))return false;
            if(edge=="left" || edge=="right"){
                if(Math.Abs(point.Y-p.Y)>half)return false;
                return edge=="left" ? point.X-full.Left<band || Math.Abs(point.X-work.Left)<band
                    : full.Right-point.X<=band || Math.Abs(work.Right-1-point.X)<band;
            }
            if(Math.Abs(point.X-p.X)>half)return false;
            return edge=="top"?point.Y-full.Top<band || Math.Abs(point.Y-work.Top)<band
                : edge=="bottom" && (full.Bottom-point.Y<=band || Math.Abs(work.Bottom-1-point.Y)<band);
        }
        internal bool Watching {get;private set;}
        bool restoreGrip,restoreWand,restoreTimer;
        internal void Cinema(bool active,bool inTray){
            if(Watching==active)return;
            Watching=active;
            if(active){
                restoreGrip=Grip.IsVisible;restoreWand=wand.IsVisible;restoreTimer=timer.IsEnabled;
                Suspend();if(wand.IsVisible)wand.Hide();
            }else if(!inTray){
                last=clock.ElapsedMilliseconds;
                if(restoreWand&&!wand.IsVisible)wand.Present(wand.Bounds);
                if(restoreGrip&&!Grip.IsVisible)Grip.At(anchor,area,parked);
                if(restoreTimer)timer.Start();
            }
        }
        internal void Suspend(){timer.Stop();if(Grip.IsVisible)Grip.Hide();}
        internal void Resume(){Wake();if(!wand.IsVisible)wand.Present(parked==""?wand.Bounds:anchor);}
        public void Detach(){
            timer.Stop();parked=settings.Edge="";visible=1;manual=closing=false;
            if(Grip.IsVisible)Grip.Hide();
            wand.Slide("",1);
        }
        void Position(string edge,Box b){
            var display=Forms.Screen.FromPoint(Win.Center(b));
            area=display.WorkingArea;screen=display.Bounds;
            parked=edge;anchor=Snap(b,area,edge);
            wand.Locate(anchor,true);last=clock.ElapsedMilliseconds;
        }
        public void Attach(bool detect){
            string edge=settings.Edge;
            Detach();
            var b=wand.Bounds;
            if(!wand.IsVisible)wand.Present(b);
            if(!settings.AutoHide)return;
            if(detect)edge=Closest(b,Forms.Screen.FromPoint(Win.Center(b)).WorkingArea);
            if(String.IsNullOrEmpty(edge))return;
            settings.Edge=edge;Position(edge,b);
            keepUntil=last+(detect?1250:2400);Run(64);
        }
        public void Start(bool restored){
            // A new profile parks on the right. A previously detached wand
            // that was explicitly placed on the desktop stays where it was.
            if(settings.AutoHide && !restored)settings.Edge="right";
            Attach(false);Rest();
        }
        public void ApplySwitch(){
            if(settings.AutoHide){
                var b=wand.Bounds;
                settings.Edge=Nearest(b,Forms.Screen.FromPoint(Win.Center(b)).WorkingArea,true);
            }
            Attach(false);
        }
        public void Rest(){
            if(!settings.AutoHide || parked=="" || manual || wand.Held || pinned())return;
            visible=0;keepUntil=0;closing=false;last=clock.ElapsedMilliseconds;
            wand.Slide(parked,0);
            if(wand.IsVisible)wand.Hide();
            Grip.At(anchor,area,parked);Run(40);
        }
        public void Collapse(){
            if(manual){Wake();return;}
            original=wand.Bounds;
            var work=Forms.Screen.FromPoint(Win.Center(original)).WorkingArea;
            manual=closing=true;
            Position(Nearest(original,work,true),original);keepUntil=0;Run(16);
        }
        public void Wake(){
            timer.Stop();
            if(Grip.IsVisible)Grip.Hide();
            if(manual){
                var old=original;
                manual=closing=false;wand.Slide("",1);
                wand.Present(Wand.Place(Win.Center(old)));
                Attach(false);
            }
            last=clock.ElapsedMilliseconds;keepUntil=last+2800;visible=1;
            var b=parked!=""?anchor:Wand.Place(Win.Center(wand.Bounds));
            wand.Slide("",1);wand.Present(b);
            if(parked!="")Run(64);
        }
        void Run(int ms){
            if(timer.Interval.TotalMilliseconds!=ms)timer.Interval=TimeSpan.FromMilliseconds(ms);
            if(!timer.IsEnabled)timer.Start();
        }
        void Tick(){
            if(Watching)return;
            Pt p;bool ok=Win.GetCursorPos(out p);
#if DEV
            if(Sample!=null){var sampled=Sample();ok=sampled.HasValue;p=sampled.GetValueOrDefault();}
#endif
            long now=clock.ElapsedMilliseconds;
            long delta=Math.Min(45,Math.Max(1,now-last));last=now;
            var margin=anchor;int gap=Win.Px(anchor.Width*.24);margin.Inflate(gap,gap);
            bool locked=wand.Held || pinned();
            bool trigger=ok && AtEdge(p,anchor,area,screen,parked);
            bool near=ok && margin.Contains(p);
            if(visible<=0){
                if(!trigger || Win.Down(2))return;
                if(Win.Down(1)){Wake();return;}
                wand.Slide(parked,0);wand.Present(anchor);keepUntil=now+960;
                // Use the 135 ms reveal to warm an empty, click-through
                // surface. A pointer arriving from the edge may skip Enter.
                if(wand.Approaching!=null)wand.Approaching();
            }
            if(!closing && (locked || !ok || near || trigger))keepUntil=Math.Max(keepUntil,now+665);
            if(wand.Held)visible=1;
            else visible=Win.Limit(visible+(now<=keepUntil?delta/135.0:-delta/195.0),0,1);
            wand.Slide(parked,visible);
            if(visible>=.65 && Grip.IsVisible)Grip.Hide();
            else if(visible<.65 && !Grip.IsVisible)Grip.At(anchor,area,parked);
            if(visible<=0){
                closing=false;
                if(wand.IsVisible)wand.Hide();
                if(!Grip.IsVisible)Grip.At(anchor,area,parked);
                Run(40);
            }else Run(visible>=1?76:15);
        }
        public void Raise(){Grip.Raise();}
        public void Dispose(){timer.Stop();Grip.Close();}
    }
}
