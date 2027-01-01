// SPDX-License-Identifier: GPL-3.0-only
// Synthetic pointer and Space states. No keystrokes are generated, no
// keyboard hooks, capture session, sound output or translation are started.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Box=System.Drawing.Rectangle;
using Pt=System.Drawing.Point;

namespace YiShi {
    internal static class EntranceProof {
        static int checks;
        static void Check(bool ok,string name){
            if(!ok)throw new Exception(name);checks++;
        }
        static void Pump(int ms){
            var sw=Stopwatch.StartNew();
            do{
                var frame=new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{frame.Continue=false;}));
                Dispatcher.PushFrame(frame);Thread.Sleep(3);
            }while(sw.ElapsedMilliseconds<ms);
        }
        static void Profile(){
            var o=new Options();
            Check(o.AutoHide && o.Motion=="normal" && Math.Abs(o.Entrance-.8)<.001,"origin defaults");
            Check(Magic.Styles.Count(Magic.FullScreen)==6,"six full-screen effects");
            Check(Magic.ClassicStyles.Select(Magic.StyleName).Distinct().Count()==13,"distinct names");
            foreach(string style in Magic.Styles){
                o.Style=style;o.Motion="fast";double fast=o.Entrance;
                o.Motion="normal";double normal=o.Entrance;
                o.Motion="slow";double slow=o.Entrance;
                Check(fast>=.3 && fast<normal && normal<slow && slow<=10,"preset order "+style);
                if(Magic.FullScreen(style))Check(normal>=1.7,"landscape pacing "+style);
                o.Motion="custom";
                foreach(int n in new[]{-2,3,17,100,112}){
                    o.MotionTenths=n;Check(Math.Abs(o.Entrance-Win.Clamp(n,3,100)*.1)<.001,"custom "+style);
                }
                o.Motion="off";Check(o.Entrance==0,"off");
            }
            var key=new SpacePair();var a=new IntPtr(9);var b=new IntPtr(12);
            key.Reset(true);Check(!key.Pressed(true),"held before playback");
            Check(!key.Pressed(false) && key.Pressed(true) && !key.Pressed(true),"no autorepeat");
            Check(!key.Tap(50,a) && !key.Tap(200,b),"focus switch");
            Check(!key.Tap(650,b) && !key.Tap(670,b),"timeout and bounce");
            Check(!key.Tap(710,IntPtr.Zero) && !key.Tap(800,b),"editing invalidates");
            Check(key.Tap(905,b),"double tap");
            Console.WriteLine("PASS 5 modes, "+Magic.Styles.Length+" styles; six full-screen effects and synthetic Space transitions");
        }
        static void Panels(string folder,Options o){
            var panel=new PaletteFace(o);
            foreach(string theme in new[]{"light","dark"}){
                o.ToolsTheme=theme;StudioUI.Configure(theme);
                foreach(string mode in new[]{"normal","custom","off","faces","meadow","meadowIcons"}){
                    o.Motion=Options.ValidMotion(mode)?mode:"normal";o.MotionTenths=22;
                    panel.Reset();panel.Page=mode=="faces" || mode=="meadowIcons"?"faces":"look";
                    panel.Meadow=mode.StartsWith("meadow");
                    File.WriteAllBytes(Path.Combine(folder,theme+"-"+mode+".png"),Preview.Paint(766,590,1,d=>panel.Paint(d,766,590,1)));
                    if(panel.Page=="look"){
                        foreach(string pace in new[]{"fast","normal","slow","custom","off"})
                            Check(!panel.Target("motion."+pace).IsEmpty,"preset tile "+pace);
                        Check(panel.Target("time.bar").IsEmpty==(o.Motion!="custom"),"custom slider");
                    }
                    var all=panel.Labels.Keys.Select(k=>panel.Target(k)).ToArray();
                    for(int j=0;j<all.Length;j++){
                        Check(panel.Hit(new Point(all[j].X+all[j].Width/2,all[j].Y+all[j].Height/2))!="","hit target");
                        for(int h=0;h<j;h++){
                            Rect cross=Rect.Intersect(all[j],all[h]);
                            Check(cross.Width<=.01 || cross.Height<=.01,"overlap "+all[j]+" "+all[h]);
                        }
                    }
                }
            }
            foreach(string name in new[]{"白底水墨","阴阳鱼","玄星罗盘","双龙白描","全屏特效","空格"}){
                panel.Find(name);
                Check(panel.Found.Any(x=>x.StartsWith("look|")),"search "+name);
            }
            Console.WriteLine("PASS light/dark theme panels, hit targets, search and custom-only slider");
        }
        static void Exercise(){
            var o=new Options{HolidayMusic=false};
            using(var c=new Controller(o)){
                var fx=c.Fx;var dock=c.Dock;
                c.Wand.Opacity=c.Menu.Opacity=dock.Grip.Opacity=c.Hint.Opacity=fx.Opacity=.0001;
                c.Menu.KeySample=delegate{return false;};dock.Sample=delegate{return new Pt(-99999,-99999);};
                c.Start(false,false);Pump(80);
                Check(dock.Sleeping && dock.Grip.IsVisible && !c.Wand.IsVisible && dock.Side=="right","default edge");
                var tip=Win.Center(dock.Grip.Bounds);dock.Sample=delegate{return tip;};
                Pump(220);Check(!dock.Sleeping && c.Wand.IsVisible,"edge reveal");
                dock.Sample=delegate{return new Pt(-99999,-99999);};
                c.Hint.Clear();dock.Rest();
                Check(dock.Sleeping && !c.Wand.IsVisible,"return to handle");
                dock.Wake();c.Action("edge");Check(!o.AutoHide && dock.Side=="","disable edge");
                c.Action("edge");Check(o.AutoHide && dock.Side!="","enable edge");
                dock.Detach();dock.Start(true);Check(dock.Side=="" && c.Wand.IsVisible,"explicit desktop placement preserved");
                Console.WriteLine("PASS right edge on first start, hover, return, switch and preserved manual placement");
                var orb=(Orb)typeof(Wand).GetField("orb",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).GetValue(c.Wand);
                orb.Hover=1;orb.InvalidateVisual();
                Func<byte[]> drawOrb=delegate{
                    var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap(110,110,96,96,System.Windows.Media.PixelFormats.Pbgra32);
                    bmp.Render(orb);
                    var raw=new byte[110*110*4];bmp.CopyPixels(raw,440,0);return raw;
                };
                var orbBefore=drawOrb();c.Wand.SkipDuring(delegate{});orb.InvalidateVisual();var after=drawOrb();
                Check(System.Linq.Enumerable.SequenceEqual(orbBefore,after) && System.Linq.Enumerable.Any(after,x=>x!=0),"orb hover unchanged while skip active");
                c.Wand.SkipDuring(null);orb.Hover=0;
                Console.WriteLine("PASS no skip badge on hover");
                bool down=false,editable=false;int samples=0;
                fx.SampleSpace=delegate{samples++;return down;};
                fx.SampleTarget=delegate{return new IntPtr(347);};
                fx.SamplePlainControl=delegate{return !editable;};
                Action tap=delegate{down=true;Pump(78);down=false;Pump(65);};
                c.Action("motion.off");fx.Cast(c.Wand,o,false);Pump(75);
                Check(!fx.Playing && samples==0,"no input sampling when off");
                c.Action("motion.custom");o.MotionTenths=35;
                fx.Cast(c.Wand,o,false);Pump(160);
                editable=true;tap();tap();Pump(100);
                Check(fx.Playing && samples>1,"editing blocks skip");
                editable=false;
                fx.Protect(new EditMap(new Box[0],new[]{new Box(0,0,50,25)},Box.Empty));
                tap();tap();Pump(60);Check(fx.Playing,"edit mask blocks skip");
                fx.Protect(EditMap.Empty);tap();Check(fx.Playing,"one tap");
                tap();Pump(60);Check(!fx.Playing,"two taps");
                int before=samples;Pump(160);Check(samples==before,"no input sampling when idle");
                c.Action("motion.off");fx.Cast(c.Wand,o,true);Pump(130);
                tap();tap();Pump(60);Check(!fx.Playing,"full manual preview skip");
                Console.WriteLine("PASS tap filtering, editor shield, disabled mode, automatic and manual playback cancellation");
                // The synthetic full-screen handoff uses the local dial's
                // artwork, keeping the fixture independent of optional packs.
                o.Motion="custom";o.MotionTenths=35;
                fx.Cast(c.Wand,o,false);
                var mode=typeof(Chart).GetField("landscape",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance);
                mode.SetValue(fx,true);
                int published=0;fx.Finish(delegate{published++;});
                Check(fx.AwaitingCover && published==0,"translation deferred beneath opening");
                tap();tap();Pump(95);
                Check(!fx.Playing && !fx.AwaitingCover && published==1,"one handoff on skip");
                fx.Stop();Check(published==1,"no second publish");
                Console.WriteLine("PASS deferred translation delivered exactly once on skip");
                var original=c.Wand.Clicked;
                int toggles=0;c.Wand.Clicked=delegate{toggles++;};
                var p=Win.Center(c.Wand.Bounds);
                fx.Cast(c.Wand,o,false);Pump(55);c.Wand.Pointer(0x201,p,false);c.Wand.Pointer(0x202,p,false);
                Check(!fx.Playing && toggles==0,"wand skips, never toggles");
                fx.Cast(c.Wand,o,true);Pump(55);c.Wand.Pointer(0x201,p,false);fx.Stop();c.Wand.Pointer(0x202,p,false);
                Check(toggles==0,"click spanning final animation frame does not toggle");
                c.Wand.Pointer(0x201,p,false);c.Wand.Pointer(0x202,p,false);
                Check(toggles==1,"ordinary click restored");
                c.Wand.Clicked=original;
                Console.WriteLine("PASS clickable skip, no toggle on last frame, normal click restored");
                foreach(string key in new[]{"fast","normal","slow","custom"}){
                    o.MotionTenths=4;c.Action("motion."+key);
                    Check(Options.Load().Motion==key,"saved "+key);
                    fx.Cast(c.Wand,o,false);
                    var sw=Stopwatch.StartNew();
                    while(fx.Playing && sw.ElapsedMilliseconds<4000)Pump(4);
                    long ms=sw.ElapsedMilliseconds;
                    Check(!fx.Playing && Math.Abs(ms-o.Entrance*1000)<175,"elapsed "+ms);
                    Console.WriteLine("PASS "+key+" expected "+o.Entrance.ToString("0.0")+"s, observed "+ms+"ms");
                }
            }
        }
        [STAThread] static int Main(){
            if(!Package.Preview || !File.Exists("second-look.tag"))return 64;
            try{
                Console.SetOut(new StreamWriter("checks.txt",false,System.Text.Encoding.UTF8){AutoFlush=true});
                Directory.CreateDirectory("proof");
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                Profile();Panels("proof",new Options());Exercise();
                Console.WriteLine("PASS "+checks+" conditions");return 0;
            }catch(Exception e){Console.WriteLine("FAIL "+e);return 1;}
        }
    }
}
