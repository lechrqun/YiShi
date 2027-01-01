// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Text;
using Pt=System.Drawing.Point;
using Box=System.Drawing.Rectangle;
using Forms=System.Windows.Forms;
namespace YiShi {
    internal static class EffectsTest {
        static int errors;
        static void Check(bool ok,string text){
            Console.WriteLine((ok?"PASS ":"FAIL ")+text);if(!ok)errors++;
        }
        static void MathChecks(){
            foreach(var screen in new[]{new Box(0,0,2560,1600),new Box(-1920,-210,1920,1080),new Box(2560,-300,1199,2751)}){
                var center=Win.Center(screen);var r=Chart.Place(screen);
                Check(Win.Center(r)==center && r.Width==r.Height && screen.Contains(r),"Centered in "+screen);
                var work=Box.FromLTRB(screen.Left+42,screen.Top,screen.Right,screen.Bottom-66);
                foreach(string side in new[]{"left","right","top","bottom"}){
                    var v=EdgeDock.Snap(new Box(center.X-40,center.Y-40,80,80),work,side);
                    var p=Win.Center(v);
                    if(side=="left")p.X=screen.Left;
                    if(side=="right")p.X=screen.Right-1;
                    if(side=="top")p.Y=screen.Top;
                    if(side=="bottom")p.Y=screen.Bottom-1;
                    Check(EdgeDock.Closest(v,work)==side && EdgeDock.AtEdge(p,v,work,screen,side) &&
                        !EdgeDock.AtEdge(center,v,work,screen,side) && !EdgeDock.AtEdge(new Pt(p.X+200,p.Y+200),v,work,screen,side),side+" isolated edge hot zone");
                }
            }
            var oldOptions=Options.FileName;
            Directory.CreateDirectory(Path.GetDirectoryName(oldOptions));
            File.WriteAllText(oldOptions,"{\"Source\":\"fr\",\"Target\":\"de\",\"Follow\":false,\"Pos\":true,\"X\":123,\"Y\":234}");
            var o=Options.Load();
            Check(o.Source=="fr" && o.Target=="de" && !o.Follow && o.X==123 && o.AutoHide && o.Style==Magic.TaoId && o.Motion=="normal","Upgrade legacy preferences");
        }
        static async Task Click(PaletteFace face,string id){
            var r=face.Target(id);
            if(r.IsEmpty)throw new Exception("Missing button "+id);
            var pt=new Point(r.Left+r.Width/2,r.Top+r.Height/2);face.Press(pt,false);face.Press(pt,true);await Task.Delay(125);
        }
        static void Drag(Wand w,Pt to){
            w.Pointer(0x201,Win.Center(w.Bounds),false);
            w.Pointer(0x200,to,false);w.Pointer(0x202,to,false);
        }
        static async Task Run(Application app){
            Controller c=null;
            try{
                MathChecks();MoonTide.Snapshot=Xuan.Snapshot=false;
                var screen=Forms.Screen.PrimaryScreen.Bounds;var center=Win.Center(screen);
                var work=Forms.Screen.PrimaryScreen.WorkingArea;
                var home=new Pt(work.Left+Win.Px(81*Win.Scale(center)),work.Bottom-Win.Px(86*Win.Scale(center)));
                var o=new Options{Pos=true,X=home.X,Y=home.Y,HolidayMusic=false};
                var fg=Win.GetForegroundWindow();
                c=new Controller(o);Pt? simulated=home;
                // Exercise native bounds and hit tests without flashing full-size themes.
                // The two open-centre ornaments use a 1/255 alpha hit surface. Its window must keep native opacity.
                c.Menu.Opacity=.001;c.Dock.Grip.Opacity=.03;c.Hint.Opacity=.001;
                c.Wand.Clicked=c.Wand.RightClick=c.Wand.Pick=null;
                c.Fx.Opacity=.001;
                c.Dock.Sample=delegate{return simulated;};
                c.Menu.KeySample=delegate{return false;};
                c.Start(false,false);await Task.Delay(200);
                Pt actual;
                Console.WriteLine("Native cursor readable "+Win.GetCursorPos(out actual));
                foreach(string theme in Magic.Styles){
                    c.Wand.SetStyle(theme);c.Wand.SetState(true,false);await Task.Delay(472);
                    var middle=Win.Center(c.Wand.Bounds);
                    Check(Win.WindowFromPoint(middle)==c.Wand.Hwnd,"Clickable after graphic "+theme);
                    c.Wand.SetState(false,false);await Task.Delay(330);
                    Check(Win.WindowFromPoint(middle)==c.Wand.Hwnd,"Clickable original graphic "+theme);
                }
                c.Wand.Opacity=.03;c.Wand.SetStyle(o.Style);
                var menu=c.Menu.Face;
                c.OpenMenu();await Task.Delay(160);await Click(menu,"look");
                Check(menu.Page=="look","Open appearance panel through menu");
                await Click(menu,"motion.slow");
                Check(o.Motion=="slow","Slow motion");
                await Click(menu,"edge");
                Check(!o.AutoHide,"Disable auto-hide");
                await Click(menu,"edge");
                Check(o.AutoHide,"Enable auto-hide");
                await Click(menu,"motion.normal");
                await Click(menu,"faces");Check(menu.Page=="faces","Completion symbol options");
                await Click(menu,"previous");Check(menu.Page=="look","Return to theme grid");
                await Click(menu,"theme.mansions");
                Check(!c.Menu.IsVisible && c.Fx.IsVisible && !c.On && o.Style==Magic.SkyId && c.Fx.Face.StyleId==o.Style,"Select and preview without capturing");
                var fx=c.Fx;double prior=fx.Face.Progress;
                var under=Win.WindowFromPoint(center);
                await Task.Delay(335);
                Check(Win.Center(fx.Bounds)==center && fx.Bounds==Chart.Place(screen),"Native chart centered "+fx.Bounds);
                Check(prior>0 && prior<fx.Face.Progress && fx.Face.Progress<.71,"Intermediate stroke "+prior.ToString("F3")+" -> "+fx.Face.Progress.ToString("F3"));
                Check(fx.Excluded && Win.WindowFromPoint(center)!=fx.Hwnd && under!=fx.Hwnd && Win.GetForegroundWindow()==fg,"Transparent chart keeps focus and passes clicks");
                var restored=Options.Load();
                Check(restored.Style==Magic.SkyId && restored.AutoHide && restored.Motion=="normal","Appearance persisted");
                await Task.Delay(1330);
                Check(fx.IsVisible && fx.Face.Progress==1,"Preview draws to completion");
                await Task.Delay(960);
                Check(!fx.IsVisible,"Preview dismisses itself");
                foreach(var style in Magic.Styles){
                    int actor=Friends.Index(style);
                    bool wide=Friends.Wide(actor),pet=Friends.Cel(actor),album=Friends.Local(actor);
                    c.OpenMenu();await Task.Delay(190);await Click(menu,"look");
                    if(wide!=menu.Meadow || pet!=menu.Cartoon || album!=menu.Album)await Click(menu,album?"tab.album":wide?"tab.meadow":pet?"tab.cartoon":"tab.traditional");
                    await Click(menu,"theme."+style);
                    Check(o.Style==style && !c.Menu.IsVisible && fx.IsVisible && fx.Face.StyleId==style,"Select appearance "+style);
                    await Task.Delay(380);
                    Check(fx.Bounds==(Friends.Full(actor) || Magic.FullScene(style) || Magic.BladeTheme(style)?screen:Chart.Place(screen)) && Win.Center(fx.Bounds)==center && Win.WindowFromPoint(center)!=fx.Hwnd &&
                          fx.Face.Progress>0 && fx.Face.Progress<.8 && fx.Frames>=3,"Ink paths in progress and input passes through "+style);
                    fx.Stop();
                    c.OpenMenu();await Task.Delay(175);await Click(menu,"look");await Click(menu,"faces");
                    if(wide!=menu.Meadow || pet!=menu.Cartoon || album!=menu.Album)await Click(menu,album?"tab.album":wide?"tab.meadow":pet?"tab.cartoon":"tab.traditional");
                    await Click(menu,"theme."+style);
                    Check(o.Style==style && !c.Menu.IsVisible && fx.IsVisible,"Select via comparison "+style);
                    fx.Stop();
                }
                o.Style=Magic.MoonId;c.Wand.SetStyle(o.Style);
                fx.Cast(c.Wand,o,false);fx.Advance(.96);
                await Task.Delay(1010);
                Check(fx.Face.StyleId==Magic.MoonId && fx.Face.Progress>.55 && fx.Face.Progress<1 && MoonTide.Sweep(fx.Face.Progress/MoonTide.Stage)==1 && fx.Frames>4,"Moon closes on time, keeps layer covered while waiting");
                fx.Finish();await Task.Delay(532);
                Check(fx.Face.Progress==1 && fx.Frames>9,"Moon closes when the result arrives at frame "+fx.Frames);
                fx.Stop();
                c.Action("motion.off");fx.Cast(c.Wand,o,false);Check(!fx.IsVisible,"Animation off");
                c.Action("theme.bagua");Check(fx.IsVisible && o.Style==Magic.TaoId,"Manual preview while automatic motion is off");
                fx.Stop();c.Action("motion.normal");
                var w=c.Wand;var edge=new Pt(work.Left,work.Top+work.Height/2);
                Drag(w,edge);simulated=center;
                Check(c.Dock.Side=="left" && Options.Load().Edge=="left","Drag to edge and save");
                for(int i=0;i<75 && !c.Dock.Sleeping;i++)await Task.Delay(50);
                var pad=Win.Center(w.Bounds);
                Check(c.Dock.Sleeping && c.Dock.Grip.IsVisible && !w.IsVisible && Win.WindowFromPoint(pad)!=w.Hwnd && Win.WindowFromPoint(Win.Center(c.Dock.Grip.Bounds))!=c.Dock.Grip.Hwnd,"Fully hidden, no input intercepted");
                simulated=new Pt(work.Left,work.Top+30);await Task.Delay(235);
                Check(c.Dock.Sleeping,"Unrelated section of edge ignored");
                simulated=edge;await Task.Delay(315);
                Check(w.IsVisible && !c.Dock.Sleeping && Win.WindowFromPoint(pad)==w.Hwnd,"Hover reveals a clickable button");
                simulated=center;c.OpenMenu();await Task.Delay(1375);
                Check(c.Menu.IsVisible && w.IsVisible,"Menu pins button");
                c.OpenMenu();await Task.Delay(1220);
                Check(c.Dock.Sleeping,"Hide again after closing menu");
                c.Shortcut(3);await Task.Delay(145);
                Check(w.IsVisible,"Hotkey recovers hidden dock");
                c.Shortcut(3);simulated=center;await Task.Delay(400);
                Check(!w.IsVisible && c.Dock.Grip.IsVisible,"Manual collapse leaves a visible handle");
                c.Shortcut(3);await Task.Delay(195);
                Drag(w,home);simulated=center;await Task.Delay(1400);
                Check(w.IsVisible && c.Dock.Side=="" && Options.Load().Edge=="","Dragging away permanently detaches");
            }catch(Exception ex){errors++;Console.WriteLine(ex);}
            finally{if(c!=null)c.Dispose();app.Shutdown(errors==0?0:1);}
        }
        [STAThread]static int Main(){
            Console.OutputEncoding=new UTF8Encoding(false);
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            app.Startup+=async delegate{await Run(app);};return app.Run();
        }
    }
}
