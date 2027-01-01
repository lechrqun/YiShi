// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using Box=System.Drawing.Rectangle;
using Pt=System.Drawing.Point;
using Forms=System.Windows.Forms;
namespace YiShi {
    internal sealed class InputTest {
        static int failed;
        static void Check(string msg,bool ok){
            Console.WriteLine((ok?"PASS  ":"FAIL  ")+msg);if(!ok)failed++;
        }
        static async Task Until(Func<bool> done,int ms=3000){
            var sw=Stopwatch.StartNew();
            while(!done() && sw.ElapsedMilliseconds<ms)await Task.Delay(40);
        }
        static async Task Press(Palette m,string id){
            var r=m.Face.Target(id);if(r.IsEmpty)throw new InvalidOperationException(id);
            await Tap(m,Win.Px(r.Left+r.Width/2),Win.Px(r.Top+r.Height/2),false);
        }
        static async Task Tap(FloatWindow w,int x,int y,bool right){
            double k=Win.GetDpiForWindow(w.Hwnd)/96.0;
            var native=w.Bounds;
            var point=new Pt(native.X+Win.Px(x*k),native.Y+Win.Px(y*k));
            await Until(()=>Win.WindowFromPoint(point)==w.Hwnd,700);
            if(Win.WindowFromPoint(point)!=w.Hwnd){
                w.Raise();await Until(()=>Win.WindowFromPoint(point)==w.Hwnd,550);
                if(Win.WindowFromPoint(point)!=w.Hwnd)throw new Exception("Target is obscured: "+w.GetType().Name+" ("+w.IsVisible+", "+native+", "+point+")");
            }
            if(w is Wand){
                var wand=(Wand)w;
                wand.Pointer(right?0x204:0x201,point,false);
                wand.Pointer(right?0x205:0x202,point,false);
            }else{
                var panel=(Palette)w;
                panel.Face.Press(new Point(x,y),false);panel.Face.Press(new Point(x,y),true);
            }
            await Task.Delay(110);
        }
        static async Task Run(Application app,bool systemKeys){
            Controller c=null;Window win=null;
            try{
                var s=Forms.Screen.PrimaryScreen.WorkingArea;
                var p=Win.Center(s);double k=Win.Scale(p);
                var zone=new Box(s.Right-Win.Px(690*k),s.Top+Win.Px(68*k),Win.Px(DemoScene.W*k),Win.Px(DemoScene.H*k));
                var opt=new Options{Pos=true,X=zone.X+Win.Px(614*k),Y=zone.Y+Win.Px(134*k)};
                c=new Controller(opt);
                win=new Window{ShowInTaskbar=false,WindowStyle=WindowStyle.None,Topmost=true,ShowActivated=false,
                        Width=664,Height=436,Left=zone.X/k,Top=zone.Y/k,Content=new DemoScene(),ResizeMode=ResizeMode.NoResize};
                IntPtr fixture=new WindowInteropHelper(win).EnsureHandle();
                Win.Configure(fixture,false,false);win.Show();
                Win.SetWindowPos(fixture,Win.TopMost,zone.X,zone.Y,zone.Width,zone.Height,Win.NoAct);
                c.Guard.OnlyWindow=fixture;
                if(!s.Contains(zone) || !Win.WindowBox(fixture).Contains(zone))throw new Exception("Fixture out of bounds");
                c.Fx.Opacity=c.Hint.Opacity=.004;
                c.Picker.Opacity=.004;c.Picker.ShowActivated=false;
                c.Region=zone;c.Start(systemKeys,true);
                await Task.Delay(720);
                var w=c.Wand;var m=c.Menu;
                Console.WriteLine("Hotkey IDs registered "+String.Join(",",m.Face.Keys));
                if(systemKeys)Check("Hotkeys reserved",m.Face.Keys.Count==6 && m.Face.Keys.Contains(7));
                else Check("Isolated UI leaves system shortcuts unregistered",m.Face.Keys.Count==0);
                var target=new DraftTest.FakeWindow{Text="我马上就到。"};
                c.Writer.Start(target,new Options{WriteDelay=850});
                await Task.Delay(220);
                Check("No undo chord on an untranslated message",!m.Face.Keys.Contains(6));
                await Until(()=>c.Writer.CanUndo,10000);
                Check("Undo available on a translated draft",c.Writer.CanUndo && m.Face.Keys.Contains(6)==systemKeys);
                target.Focus=false;
                await Until(()=>c.Writer.Paused && !m.Face.Keys.Contains(6));
                Check("Release the chord on a different window",c.Writer.Paused && !m.Face.Keys.Contains(6));
                target.Box="search";target.Focus=true;
                await Task.Delay(540);
                Check("Do not intercept undo while searching",!m.Face.Keys.Contains(6));
                target.Box="message";
                await Until(()=>!c.Writer.Paused && c.Writer.CanUndo && m.Face.Keys.Contains(6)==systemKeys);
                c.Shortcut(6);
                await Until(()=>!c.Writer.CanUndo && !m.Face.Keys.Contains(6));
                Check("Undo and release the chord",target.Text=="我马上就到。" && !m.Face.Keys.Contains(6));
                c.Action("writingToggle");
                await Tap(w,33,33,true);
                Check("Wand right button handler opens panel",m.IsVisible);
                await Press(m,"writing");Check("Input translation menu",m.Face.Page=="writing");
                await Press(m,"wdst");Check("Writing target language menu",m.Face.Page=="wdst");
                await Press(m,"lang.ja");
                Check("Separate writing languages",m.Face.Page=="writing" && opt.WriteTo=="ja" && opt.Target=="zh");
                await Press(m,"wdst");await Press(m,"lang.en");await Press(m,"delay.850");
                Check("Input timing and language persisted",Options.Load().WriteDelay==850 && Options.Load().WriteTo=="en");
                await Press(m,"delay.1350");await Press(m,"screen");
                Check("Return from input mode",m.Face.Page=="");
                await Press(m,"general");c.Action("about");
                Check("About and source page",m.Face.Pane=="general" && c.desk.Section=="about");
                await Press(m,"screen");await Press(m,"dst");
                Check("Target button",m.Face.Page=="dst");
                await Press(m,"lang.fr");
                Check("Selected French",m.Face.Page==""&&opt.Target=="fr");
                if(opt.Target!="fr")c.Action("dst.fr");
                await Press(m,"swap");
                Check("Swap from menu",opt.Source=="fr" && opt.Target=="en");
                if(opt.Source=="fr")c.Action("swap");
                c.Action("dst.zh");
                await Press(m,"dark");Check("Dark background switch",opt.Dark);
                await Press(m,"dark");await Press(m,"follow");
                Check("Follow disabled",!opt.Follow);
                var reload=Options.Load();
                Check("Settings round trip",reload.Target=="zh" && !reload.Follow && !reload.Dark && reload.X==opt.X);
                c.Menu.Dismiss();
                await Tap(w,33,33,false);await Until(()=>c.Pages>0);
                Check("Wand left button starts translation",c.On&&c.Layer.IsVisible);
                int n=c.Pages;
                c.Action("dst.de");
                await Until(()=>c.Pages>n,5000);
                Check("Switch language while translated",c.On && c.Last!=null && c.Last.Target=="de" && c.Last.Labels.Any(l=>l.Value=="Abbrechen"));
                await Tap(w,33,33,false);
                Check("Wand left button stops translation",!c.On&&!c.Layer.IsVisible);
                if(c.On)c.Stop();
                c.Dock.Sample=delegate{return new Pt?(Win.Center(s));};
                c.Shortcut(3);await Task.Delay(400);
                Check("Collapse shortcut leaves a handle",!w.IsVisible && c.Dock.Grip.IsVisible);
                c.Shortcut(3);await Task.Delay(90);
                Check("Summon shortcut",w.IsVisible);
                c.Shortcut(4);await Task.Delay(120);
                Check("Language menu shortcut",m.IsVisible);
                c.Menu.Dismiss();
                c.Action("dst.zh");
                c.Shortcut(2);
                await Task.Delay(100);
                Check("Region picker opens",c.Picker.IsVisible);
                if(c.Picker.IsVisible){
                    c.Picker.Complete(Box.FromLTRB(zone.X+10,zone.Y+5,zone.Right-20,zone.Bottom-9));
                    await Task.Delay(140);
                    await Until(()=>c.Last!=null && c.Layer.IsVisible,2000);
                    Check("Picker result matches fixture",!c.Picker.IsVisible&&c.Region.X==zone.X+10&&Math.Abs(c.Region.Right-zone.Right+20)<=1&&c.Layer.IsVisible);
                    Console.WriteLine("Selected "+c.Region);
                    if(c.Picker.IsVisible)c.Picker.Complete(Box.Empty);
                }
            }catch(Exception ex){Console.WriteLine(ex);failed++;}
            finally{
                if(c!=null)c.Dispose();if(win!=null)win.Close();app.Shutdown(failed==0?0:1);
            }
        }
        [STAThread]static int Main(string[] args){
            Console.OutputEncoding=new UTF8Encoding(false);var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            app.Startup+=async delegate{await Run(app,args.Contains("--system-keys"));};return app.Run();
        }
    }
}
