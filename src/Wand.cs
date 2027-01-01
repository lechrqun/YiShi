// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using Pt=System.Drawing.Point;
using Box=System.Drawing.Rectangle;
using P=System.Windows.Point;

namespace YiShi {
    internal sealed class Orb : FrameworkElement {
        public double Reveal=1,OffsetX,OffsetY,Turn;
        public string StyleId=Magic.OriginId;public bool Active,Busy,Writing,Paused;public double Phase,Hover;
        protected override void OnRender(DrawingContext d){
            if(Reveal<=0)return;
            d.PushOpacity(Reveal);
            double cx=ActualWidth*(.5+OffsetX),cy=ActualHeight*(.5+OffsetY);
            Magic.SwitchIcon(d,StyleId,cx,cy,Math.Min(ActualHeight,ActualWidth)/66,Turn,Hover,Phase,Busy?1:0);
            if(Writing){
                double k=ActualWidth/66;
                d.PushTransform(new TranslateTransform(ActualWidth*(.5+OffsetX)-17*k,ActualHeight*(.5+OffsetY)+15*k));
                d.PushTransform(new ScaleTransform(k,k));
                Ink.Dot(d,Ink.B("12151D"),0,0,7.7);
                Ink.Dot(d,Ink.B(Paused?"C7C8CB":"ACEEE0"),0,0,6.6);
                Ink.Shape(d,Paused?"M-1.6,-2.4 L-1.6,2.4 M1.6,-2.4 L1.6,2.4":"M-3,3 L-2.2,.7 1.8,-3.3 3.3,-1.8 -.7,2.2 Z M.7,-2.2 L2.2,-.7",null,Ink.Pen("171F27",1.1));
                d.Pop();d.Pop();
            }
            d.Pop();
        }
    }
    internal sealed class Wand : FloatWindow {
        readonly Orb orb=new Orb();
        readonly Stopwatch clk=Stopwatch.StartNew();
        readonly DispatcherTimer timer=new DispatcherTimer(DispatcherPriority.Render);
        bool hover,pressed,drag;
        double turnFrom,turnAt;
        public bool Transitions=true;
        Pt anchor,center;
        public Action Clicked,RightClick,Pick,DragStart,DragEnd,DisplayChanged,HoverTip,LeaveTip,BringBack,Approaching,OpenSettings;
        public Action<int> KeyCommand;
        internal Func<bool> AllowRightShot;
        internal Action RightShot;
        readonly DispatcherTimer rightDelay=new DispatcherTimer(DispatcherPriority.Input);
        Pt rightPoint;
        long rightAt;
        bool secondRight,rightHeld;
        internal void CancelRight(){rightDelay.Stop();secondRight=false;}
        bool RightGesture(int m,Pt p){
            bool enabled=RightShot!=null && AllowRightShot!=null && AllowRightShot();
            if(!enabled && m!=0x205){
                // Dispatch inside the original press instead of after mouse capture ends.
                CancelRight();rightHeld=false;
                if(RightClick!=null)RightClick();return true;
            }
            int interval=Forms.SystemInformation.DoubleClickTime;
            var size=Forms.SystemInformation.DoubleClickSize;
            bool nearby=2*Math.Abs(p.X-rightPoint.X)<=size.Width && 2*Math.Abs(p.Y-rightPoint.Y)<=size.Height;
            if(m!=0x205){
                rightHeld=true;if(Hwnd!=IntPtr.Zero)Win.SetCapture(Hwnd);
                secondRight=enabled && rightDelay.IsEnabled && nearby && clk.ElapsedMilliseconds-rightAt<=interval;
                if(secondRight)rightDelay.Stop();
                return true;
            }
            if(!rightHeld)return true;
            bool shot=secondRight && enabled && nearby;
            rightHeld=false;if(Hwnd!=IntPtr.Zero && Win.GetCapture()==Hwnd)Win.ReleaseCapture();
            CancelRight();
            if(shot){RightShot();return true;}
            if(!enabled){if(RightClick!=null)RightClick();return true;}
            rightPoint=p;rightAt=clk.ElapsedMilliseconds;
            rightDelay.Interval=TimeSpan.FromMilliseconds(Math.Min(500,interval));
            rightDelay.Start();return true;
        }
        Action skipOpening,skipPress;
        internal void SkipDuring(Action skip){
            // An entrance changes click handling only. Keep the artwork visible.
            skipOpening=skip;
        }
        public void SetWriting(bool on,bool pause){orb.Writing=on;orb.Paused=pause;orb.InvalidateVisual();}
        public void SetStyle(string id){orb.StyleId=id;orb.InvalidateVisual();}
        public bool Held {get{return pressed || rightHeld || rightDelay.IsEnabled;}}
        public bool IsDragging { get{return drag;} }
        internal Func<bool,int> UpdateRequest;
        public static readonly uint Summon=Win.RegisterWindowMessage("YiShi.Show.1A136B30");
        public static readonly uint Settings=Win.RegisterWindowMessage("YiShi.Settings.1A136B30");
        public const string WindowName="一式 · YiShi Wand";
        public Wand():base(false,false) {
            Content=orb;Title=WindowName;
            rightDelay.Tick+=delegate{CancelRight();if(RightClick!=null)RightClick();};
            Closed+=delegate{CancelRight();};
            Cursor=Cursors.Hand;
            timer.Interval=TimeSpan.FromMilliseconds(20);
            timer.Tick+=delegate{
                double target=hover?1:0;
                orb.Hover+=(target-orb.Hover)*.34;
                orb.Phase=clk.Elapsed.TotalSeconds;
                double v=Transitions?Win.Limit((orb.Phase-turnAt)/(orb.Active?.41:.29),0,1):1;
                orb.Turn=turnFrom+((orb.Active?1:0)-turnFrom)*v;
                if(Math.Abs(target-orb.Hover)<.01){orb.Hover=target;if(!orb.Busy && v>=1)timer.Stop();}
                orb.InvalidateVisual();
            };
            MouseEnter+=delegate {
                hover=true;timer.Start();
                if(Approaching!=null)Approaching();
                Win.Later(Dispatcher,580,delegate{if(hover && !Held && !orb.Busy && skipOpening==null && HoverTip!=null)HoverTip();});
            };
            MouseLeave+=delegate{hover=false;timer.Start();if(LeaveTip!=null)LeaveTip();};
        }
        // Process the non-activating button in client coordinates. Unlike an
        // active WPF control it never has to request keyboard or window focus.
        internal bool Pointer(int m,Pt p,bool shift){
            if(m==0x201 || m==0x203){
                CancelRight();pressed=true;drag=false;anchor=p;center=Win.Center(Bounds);skipPress=skipOpening;
                if(Approaching!=null)Approaching();
                if(LeaveTip!=null)LeaveTip();
                Win.SetCapture(Hwnd);return true;
            }
            if(m==0x200 && pressed){
                int dx=p.X-anchor.X,dy=p.Y-anchor.Y;
                if(!drag && Math.Abs(dx)+Math.Abs(dy)>Win.Px(5*Win.Scale(anchor))){
                    drag=true;Cursor=Cursors.SizeAll;if(DragStart!=null)DragStart();
                }
                if(drag)MoveTo(new Pt(center.X+dx,center.Y+dy));
                return true;
            }
            if(m==0x202 && pressed){
                bool moved=drag;
                // If the animation ended between mouse-down and mouse-up the
                // same click must never toggle the freshly translated page.
                var skip=skipPress;skipPress=null;
                pressed=drag=false;Cursor=Cursors.Hand;
                if(Win.GetCapture()==Hwnd)Win.ReleaseCapture();
                if(moved){if(DragEnd!=null)DragEnd();}
                else if(shift){if(Pick!=null)Pick();}
                else if(skip!=null){if(skip==skipOpening)skip();}
                else if(Clicked!=null)Clicked();
                return true;
            }
            if(m==0x215 && rightHeld){rightHeld=false;CancelRight();}
            if(m==0x215 && pressed){
                skipPress=null;pressed=drag=false;Cursor=Cursors.Hand;if(DragEnd!=null)DragEnd();
            }
            if(m>=0x204 && m<=0x206 && !pressed)return RightGesture(m,p);
            return false;
        }
        public static Box Place(Pt c){
            var work=Forms.Screen.FromPoint(c).WorkingArea;int size=Win.Px(66*Win.Scale(c));
            return Win.Inside(new Box(c.X-size/2,c.Y-size/2,size,size),work,-3);
        }
        public void MoveTo(Pt p){Locate(Place(p),true);}
        public void Slide(string side,double value){
            double u=value*value*(3-2*value);
            if(Math.Abs(orb.Reveal-u)<.00001)return;
            double shift=.72*(1-u);orb.Reveal=u;
            orb.OffsetX=side=="left"?-shift:side=="right"?shift:0;
            orb.OffsetY=side=="top"?-shift:side=="bottom"?shift:0;
            orb.InvalidateVisual();
        }
        public void SetState(bool active,bool busy){
            if(orb.Active!=active){turnAt=clk.Elapsed.TotalSeconds;turnFrom=orb.Turn;orb.Active=active;}
            if(!Transitions)orb.Turn=active?1:0;
            orb.Busy=busy;
            if(busy || hover || orb.Hover>.01 || Math.Abs(orb.Turn-(active?1:0))>.001)timer.Start();else timer.Stop();
            orb.InvalidateVisual();
        }
        protected override IntPtr Hook(IntPtr h,int m,IntPtr wp,IntPtr lp,ref bool handled){
            if(m>=0x200 && m<=0x206 || m==0x215){
                var q=Win.Unpack(lp);
                var pos=Bounds;
                if(Pointer(m,new Pt(q.X+pos.Left,q.Y+pos.Top),(wp.ToInt64()&4)!=0)){
                    handled=true;return IntPtr.Zero;
                }
            }
            if(m==Win.HOTKEY){
                handled=true;if(KeyCommand!=null)KeyCommand(wp.ToInt32());return IntPtr.Zero;
            }
            if(m==Win.DISPLAYCHANGE && DisplayChanged!=null)Dispatcher.BeginInvoke(DisplayChanged);
            if(UpdateRequest!=null && m!=0 && ((uint)m==UpdateRelay.Query || (uint)m==UpdateRelay.Finish)){
                handled=true;
                try{
                    if(wp.ToInt64()==System.Diagnostics.Process.GetCurrentProcess().Id)
                        return new IntPtr(UpdateRequest((uint)m==UpdateRelay.Finish));
                }catch{}
                return new IntPtr(UpdateRelay.Busy);
            }
            if((uint)m==Summon && BringBack!=null)Dispatcher.BeginInvoke(BringBack);
            if((uint)m==Settings && OpenSettings!=null)Dispatcher.BeginInvoke(OpenSettings);
            if(m==Win.NCHITTEST && !pressed && !rightHeld){
                // The queried point may be ahead of the physical cursor.
                // Unpack signed screen coordinates, including monitors to the left.
                var r=Bounds;var p=Win.Unpack(lp);
                double dx=p.X-r.Left-r.Width*(.5+orb.OffsetX),dy=p.Y-r.Top-r.Height*(.5+orb.OffsetY);
                bool inside=orb.Turn>=.5?Math.Max(Math.Abs(dx),Math.Abs(dy))<=r.Width*.398:dx*dx+dy*dy<=r.Width*r.Width*.166;
                if(orb.Reveal<.25 || (!inside && (Math.Abs(dx)>r.Width*.49 || Math.Abs(dy)>r.Height*.49))){handled=true;return new IntPtr(-1);}
            }
            return base.Hook(h,m,wp,lp,ref handled);
        }
    }
    internal sealed class ChartFace : FrameworkElement {
        public double Time,Progress,Flash,Alpha=1;
        internal EditMap Shield=EditMap.Empty;
        internal Box Screen;
        internal bool Demo,Slow;
        // Only floating ornaments leave room for a live editor. A full scene is
        // drawn continuously over it. OCR, translation and capture keep their
        // independent EditMap exclusions; no draft pixels enter the artwork.
        EditMap lastShield;
        Box lastScreen;
        double lastWidth,lastHeight;
        Brush feather;
        Geometry mask;
        internal void ClearMask(){
            feather=null;mask=null;lastShield=null;
        }
        Brush SoftEdge(){
            if(lastShield==Shield && lastScreen==Screen && lastWidth==ActualWidth && lastHeight==ActualHeight)return feather;
            lastShield=Shield;lastScreen=Screen;lastWidth=ActualWidth;lastHeight=ActualHeight;
            int step=Math.Max(3,(Math.Max(Screen.Width,Screen.Height)+1199)/1200);
            int w=(Screen.Width+step-1)/step,h=(Screen.Height+step-1)/step;
            double sx=Screen.Width/(double)w,sy=Screen.Height/(double)h;
            var pixels=new byte[w*h*4];
            for(int i=3;i<pixels.Length;i+=4)pixels[i]=255;
            foreach(var box in Shield.Active){
                var r=EditMap.Local(Screen,box);if(r.Width<=0 || r.Height<=0)continue;
                double margin=Win.Limit(.23*r.Height,15,45)+step;
                int left=Math.Max(0,(int)((r.Left-margin-step)/sx)),right=Math.Min(w,1+(int)((r.Right+margin+step)/sx));
                int top=Math.Max(0,(int)((r.Top-margin-step)/sy)),bottom=Math.Min(h,1+(int)((r.Bottom+margin+step)/sy));
                for(int y=top;y<bottom;y++){
                    double py=(y+.5)*sy;
                    // Leave nearby toolbars below the editor out of the fade.
                    double dy=Math.Max(0,Math.Max(1.26*(r.Top-py),1.86*(py-r.Bottom)));
                    for(int x=left;x<right;x++){
                        double px=(x+.5)*sx;
                        double dx=Math.Max(0,Math.Max(r.Left-px,px-r.Right));
                        double u=Win.Limit((Math.Sqrt(dx*dx+dy*dy)-step)/margin,0,1);
                        int n=4*(y*w+x)+3;
                        pixels[n]=(byte)Math.Min(pixels[n],(int)(255*u*u*(3-2*u)+.5));
                    }
                }
            }
            var source=System.Windows.Media.Imaging.BitmapSource.Create(w,h,96,96,PixelFormats.Pbgra32,null,pixels,w*4);
            source.Freeze();
            var fill=new ImageBrush(source){Stretch=Stretch.Fill,ViewportUnits=BrushMappingMode.Absolute,
                Viewport=new Rect(0,0,ActualWidth,ActualHeight)};
            fill.Freeze();feather=fill;return feather;
        }
        Geometry Holes(){
            if(Demo || Magic.FullScreen(StyleId) || Screen.IsEmpty || Shield.Active.Length==0)return null;
            if(mask!=null && lastShield==Shield && lastScreen==Screen &&
                    lastWidth==ActualWidth && lastHeight==ActualHeight)return mask;
            double sx=ActualWidth/Screen.Width,sy=ActualHeight/Screen.Height;
            Geometry clip=null;
            foreach(var box in Shield.Active){
                var r=EditMap.Local(Screen,box);
                if(r.Width<=0 || r.Height<=0)continue;
                if(clip==null)clip=new RectangleGeometry(new Rect(0,0,ActualWidth,ActualHeight));
                var clear=new RectangleGeometry(new Rect(r.X*sx,r.Y*sy,r.Width*sx,r.Height*sy));
                clip=new CombinedGeometry(GeometryCombineMode.Exclude,clip,clear);
            }
            if(clip!=null)clip.Freeze();
            mask=clip;return clip;
        }
        public string StyleId;
        protected override void OnRender(DrawingContext d){
            Geometry clip=Holes();
            if(clip!=null){d.PushClip(clip);d.PushOpacityMask(SoftEdge());}
            else ClearMask();
            RenderChart(d);
            if(clip!=null){d.Pop();d.Pop();}
        }
        void RenderChart(DrawingContext d){
            double k=Math.Min(ActualWidth,ActualHeight)/360.0;
            int actor=Friends.Index(StyleId);
            if(actor>=0){
                double a=Win.Limit(Progress/.074,0,1);
                a=Win.Limit(Alpha,0,1)*a*a*(3-2*a);
                if(a<.00001)return;
                if(a<1)d.PushOpacity(a);
                double dpi=Screen.IsEmpty?1:Screen.Width/Math.Max(1,ActualWidth);
                Friends.WideFrame(d,actor,ActualWidth,ActualHeight,Win.Limit(Progress,0,1),Time,dpi,Demo,Slow);
                if(a<1)d.Pop();
                return;
            }
            if(Magic.FullScene(StyleId)){
                Panorama.Draw(d,StyleId,ActualWidth,ActualHeight,Win.Limit(Progress,0,1),Time,Win.Limit(1-Alpha,0,1),
                    Screen.IsEmpty?1:Screen.Width/Math.Max(1,ActualWidth));
                return;
            }
            if(Magic.BladeTheme(StyleId)){
                SwordArt.PlayFrame(d,ActualWidth,ActualHeight,Win.Limit(Progress,0,1),Time,StyleId==Magic.RiftId,
                    Win.Limit(1-Alpha,0,1),Screen.IsEmpty?1:Screen.Width/Math.Max(1,ActualWidth));
                return;
            }
            if(StyleId==Magic.TaoId || StyleId==Magic.InkId){
                double u=Win.Limit(Progress,0,1),v=Win.Limit(1-Alpha,0,1);
                SumiPainting.Draw(d,ActualWidth/2,ActualHeight/2,k,.68*u+.32*u*u*(3-2*u),StyleId==Magic.InkId,v*v*(3-2*v));
                return;
            }
            d.PushOpacity(Win.Limit(Alpha,0,1));
            Magic.Draw(d,StyleId,ActualWidth/2,ActualHeight/2,k,Time,Progress,Flash);
            d.Pop();
        }
    }
    internal sealed class SpacePair {
        bool held;
        long first=-1;
        IntPtr focus;
        internal void Reset(bool alreadyDown){
            held=alreadyDown;first=-1;focus=IntPtr.Zero;
        }
        internal bool Pressed(bool down){
            bool next=down && !held;held=down;return next;
        }
        internal bool Tap(long now,IntPtr target){
            if(target==IntPtr.Zero){first=-1;focus=IntPtr.Zero;return false;}
            long gap=now-first;
            if(first>=0 && focus==target && gap>=45 && gap<=420){
                first=-1;focus=IntPtr.Zero;return true;
            }
            first=now;focus=target;return false;
        }
    }
    internal sealed class Chart : FloatWindow {
        internal readonly ChartFace Face=new ChartFace();
        bool running,ink,landscape,friend;
        readonly HolidayCue cue=new HolidayCue();
        internal bool Quiet;
        internal void Silence(){cue.Stop();}
        internal bool Playing {get{return running;}}
        TimeSpan frameTime;
        internal int Frames;
        readonly Stopwatch sw=new Stopwatch();
        readonly SpacePair skip=new SpacePair();
        internal Func<bool> SkipBlocked;
        IntPtr startedOn;
        int playback,checking;
        Wand skipHost;
#if DEV
        // Test builds never sample the desktop keyboard for this gesture.
        internal Func<bool> SampleSpace;
        internal Func<IntPtr> SampleTarget;
        internal Func<bool> SamplePlainControl;
#endif
        bool SpaceDown(){
#if DEV
            return SampleSpace!=null && SampleSpace();
#else
            return Win.Down(0x20);
#endif
        }
        IntPtr TapTarget(){
            if(Face.Shield.Active.Length>0 || (SkipBlocked!=null && SkipBlocked()))return IntPtr.Zero;
#if DEV
            return SampleTarget==null?IntPtr.Zero:SampleTarget();
#else
            if(Win.Down(16) || Win.Down(17) || Win.Down(18) || Win.Down(91) || Win.Down(92))return IntPtr.Zero;
            return EditGuard.SpaceFocus(startedOn);
#endif
        }
        // Only registered with CompositionTarget while this chart is on
        // screen. Never installs a keyboard hook or consumes a Space event.
        void CheckSkip(){
            if(!skip.Pressed(SpaceDown()))return;
            IntPtr target=TapTarget();
            long now=sw.ElapsedMilliseconds;
            if(!skip.Tap(now,target) || System.Threading.Interlocked.CompareExchange(ref checking,1,0)!=0)return;
            int token=playback;
            System.Threading.Tasks.Task.Run(delegate{
                bool plain=false;
                try{
#if DEV
                    plain=SamplePlainControl!=null && SamplePlainControl();
#else
                    plain=EditGuard.PlainControl();
#endif
                }finally{System.Threading.Interlocked.Exchange(ref checking,0);}
                if(!plain || Dispatcher.HasShutdownStarted)return;
                Dispatcher.BeginInvoke(DispatcherPriority.Input,new Action(delegate{
                    if(running && token==playback && sw.ElapsedMilliseconds-now<=420 && TapTarget()==target)Stop();
                }));
            });
        }
        double finish=-1,duration,last,fadeTime;
        bool preview;
        public Chart():base(true,false){
            Title=I18n.T("一式 · 星图");Content=Face;
            TextOptions.SetTextFormattingMode(Face,TextFormattingMode.Ideal);
            RenderOptions.SetBitmapScalingMode(Face,BitmapScalingMode.Linear);
        }
        void RenderFrame(object sender,EventArgs e){
            var next=((RenderingEventArgs)e).RenderingTime;
            if(!running || next==frameTime)return;
            frameTime=next;Frames++;CheckSkip();Draw();
        }
        internal static Box Place(Box screen){
            // Work in device pixels, including taskbar space. Never anchor to the
            // button or region, even on a monitor with a negative origin.
            int n=Win.Px(Math.Min(screen.Width,screen.Height)*.64);
            var center=Win.Center(screen);
            return new Box(center.X-n/2,center.Y-n/2,n,n);
        }
        internal void Protect(EditMap map){
            Face.Shield=map;if(running)Face.InvalidateVisual();
        }
        // On first show Windows allocates the transparent presentation layer.
        // Bring up a completely empty, non-activating surface when the pointer
        // arrives, never a previous frame or a preview of the source screen.
        int warmToken,paintLease;
        internal void ReleasePaint(){
            paintLease++;Friends.DropPaint();MotionStrip.Clear();
        }
        void RestPaint(){
            MotionStrip.Clear();
            if(Face.StyleId!=Friends.Styles[Friends.Noel] || Friends.ReadyPlates!=3 || LocalEngine.MemoryTight()){
                ReleasePaint();return;
            }
            // Reuse only the three fixed landscape plates if the user replays
            // immediately. No footage, editor masks or screen pixels are kept.
            int ticket=++paintLease;
            Win.Later(Dispatcher,1950,delegate{if(ticket==paintLease)Friends.DropPaint();});
        }
        bool primed;
        internal void Prime(Box display){
            if(running || primed || IsVisible || display.IsEmpty)return;
            int token=++warmToken;
            Face.Visibility=Visibility.Hidden;
            Face.Progress=Face.Time=0;Face.Alpha=0;Face.ClearMask();
            primed=true;paintLease++;
            Present(display);
            Win.Later(Dispatcher,1600,delegate{
                if(token==warmToken && primed && !running)Stop();
            });
        }
        // Retained for the original animation curve tests.
        internal static double WaitingMoon(double t){
            const double knee=.914,cap=.995;
            return t<=knee?Math.Max(0,t):knee+(cap-knee)*(1-Math.Exp(-(t-knee)/(cap-knee)));
        }
        double deferred;
        double Now(){
            double at=sw.Elapsed.TotalSeconds-deferred;
            if(preview && Face.StyleId==Magic.MoonId && last<duration*.68 && deferred<.18){
                // Present at most 33 ms of new brushwork after a late frame.
                // Only a bounded amount of time may be recovered this way.
                double lost=Math.Min(.18-deferred,Math.Max(0,at-last-1.0/30));
                deferred+=lost;at-=lost;
            }
            return at;
        }
        public void Cast(Wand wand,Options options,bool demo){
            if(primed && !demo && options.Motion!="off"){
                warmToken++;primed=false;
                Face.Visibility=Visibility.Visible;
            }else Stop();
            if(options.Motion=="off" && !demo)return;
            var screen=Forms.Screen.FromPoint(Win.Center(wand.Bounds)).Bounds;
            Face.StyleId=options.Style;
            Face.Progress=Face.Time=Face.Flash=0;Face.Alpha=1;
            preview=demo;Face.Demo=demo;Face.Slow=options.Motion=="slow";
            int actor=Friends.Index(options.Style);
            RenderOptions.SetBitmapScalingMode(Face,Friends.Local(actor)?BitmapScalingMode.HighQuality:BitmapScalingMode.Linear);
            landscape=Magic.FullScreen(options.Style);
            friend=actor>=0;
            if(actor==Friends.Noel)paintLease++;
            if(friend)Friends.WarmMotion(actor,demo,Face.Slow);
            ink=landscape || friend || options.Style==Magic.TaoId || options.Style==Magic.InkId ||
                options.Style==Magic.OriginId || options.Style==Magic.LineId || options.Style==Magic.ChalkId;
            // The configured time is a wall-clock budget including the fade.
            // A slow OCR result cannot stretch the opening over the desktop.
            fadeTime=options.FadeBudget;
            duration=demo?(Magic.BladeTheme(options.Style)?SwordArt.Length(options.Style==Magic.RiftId,true,false):
                friend?Friends.Duration(actor,true,false):landscape?4.1:
                options.Style==Magic.OriginId?3.48:ink?2.62:1.62):options.Entrance-fadeTime;
            finish=duration;last=deferred=0;
            Frames=0;frameTime=TimeSpan.Zero;
            Face.Screen=landscape?screen:Place(screen);
            // Direct shortcuts present the transparent surface first. Hover
            // prepares the GPU independently ahead of a physical click.
            Present(Face.Screen);sw.Restart();Face.InvalidateVisual();Draw();wand.Raise();
            running=true;playback++;startedOn=Win.GetForegroundWindow();
            skipHost=wand;
            int session=playback;
            wand.SkipDuring(delegate{if(running && session==playback)Stop();});
            skip.Reset(SpaceDown());CompositionTarget.Rendering+=RenderFrame;
#if !DEV
            if(HolidayCue.HasCue(actor) && options.HolidayMusic && !Quiet)
                cue.Play(actor,true,duration,sw.Elapsed.TotalSeconds);
#endif
        }
        public void Advance(double p){ /* Playback is independent of inference progress. */ }
        // A full-screen opening has a single hand-off point. UI changes are
        // committed below the opaque scene before its centre clears.
        Action whenCovered;
        internal bool AwaitingCover {
            get {return running && landscape && !preview && Face.Progress<1;}
        }
        public void Finish(Action publish=null){
            if(publish==null)return;
            if(AwaitingCover)whenCovered=publish;else publish();
        }
        void Release(){
            Action publish=whenCovered;
            whenCovered=null;
            if(publish!=null)publish();
        }
        public void Stop(){
            if(running)CompositionTarget.Rendering-=RenderFrame;
            if(skipHost!=null){skipHost.SkipDuring(null);skipHost=null;}
            skip.Reset(false);startedOn=IntPtr.Zero;
            cue.Stop();
            if(primed)ReleasePaint();else if(running && friend)RestPaint();
            // A missed hover should not pin a display-sized render target.
            if(primed || (running && (Face.StyleId==Magic.MoonId || Face.StyleId==Magic.MirrorId || Magic.BladeTheme(Face.StyleId))))Panorama.Release();
            running=false;Face.ClearMask();sw.Stop();if(IsVisible)Hide();
            primed=false;warmToken++;Face.Visibility=Visibility.Visible;Release();
        }
        void Draw(){
            // Do not wait on the graphics driver inside OnRender. With
            // progress at zero the chart is still completely transparent.
            if(preview && last==0 && Face.StyleId==Magic.MoonId && Panorama.PreparingMoon && sw.ElapsedMilliseconds<140)return;
            double t=Now();last=t;
            Face.Time=t;Face.Flash=0;Face.Alpha=1;
            if(t<finish){
                Face.Progress=Win.Limit(t/finish,0,1);
            }else{
                Face.Progress=1;
                Release();
                double hold=ink?(preview?.47:.086):(preview?.64:.075),fade=ink?(preview?.795:.43):(preview?.39:.25);
                if(friend){hold=preview?.52:.135;fade=preview?.43:.31;}
                if(landscape){hold=preview?.86:.114;fade=preview?.72:.365;}
                if(Magic.BladeTheme(Face.StyleId)){
                    bool dark=Face.StyleId==Magic.RiftId;hold=SwordArt.Hold(dark,preview);fade=SwordArt.Fade(dark,preview);
                }
                if(!preview){hold=0;fade=fadeTime;}
                double u=t-finish;
                if(u>=hold+fade){Stop();return;}
                Face.Alpha=1-Win.Limit((u-hold)/fade,0,1);
                Face.Flash=Win.Limit(1-u/.30,0,1);
            }
            Face.InvalidateVisual();
        }
    }

    // All hints live in the same non-activating, click-through window.
    internal sealed class HintFace : FrameworkElement {
        public string Text="";
        protected override void OnRender(DrawingContext d){
            double w=ActualWidth,h=ActualHeight;if(w<14||h<14)return;
            var dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
            Ink.Rounded(d,new Rect(2,3,w-4,h-5),15,Ink.B("3F060818"),null);
            Ink.Rounded(d,new Rect(2,1,w-4,h-5),15,Ink.B("FB1B1D34"),Ink.Pen("7248527B",.9));
            Ink.Star(d,Ink.B("FBD899"),18,h/2-1.5,5.7,5);
            Ink.Txt(d,Text,31,h/2-1.6,12,"F2F2FF",false,dpi);
        }
    }
    internal sealed class Hint : FloatWindow {
        readonly HintFace face=new HintFace();int ticket;bool hovering;
        public Hint():base(true,false){Content=face;}
        public void Clear(){ticket++;hovering=false;if(IsVisible)Hide();}
        public void DismissTooltip(){if(hovering)Clear();}
        public void Tell(Wand wand,string message,int duration) {
            if(!wand.IsVisible || (IsVisible && !hovering && duration==0))return;
            message=I18n.T(message);
            int id=++ticket;hovering=duration==0;
            var r=wand.Bounds;var center=Win.Center(r);double dpi=Win.Scale(center);
            var screen=Forms.Screen.FromPoint(center).WorkingArea;
            double width=Ink.Words(message,12,Brushes.White,false,dpi).Width;
            int w=Win.Px((width+51)*dpi),h=Win.Px(36*dpi);
            int x=r.Left-w>=screen.Left?r.Left-w:r.Right;
            face.Text=message;face.InvalidateVisual();
            Present(Win.Inside(new Box(x,center.Y-h/2,w,h),screen,5));
            if(duration>0)Win.Later(Dispatcher,duration,delegate{if(ticket==id)Clear();});
        }
    }
}
