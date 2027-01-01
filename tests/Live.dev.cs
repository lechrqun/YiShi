// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Box=System.Drawing.Rectangle;
using Pt=System.Drawing.Point;
using P=System.Windows.Point;
using Forms=System.Windows.Forms;

namespace YiShi {
    internal sealed class DemoScene:FrameworkElement{
        public bool Changed;
        public const int W=664,H=436;
        public static void Text(DrawingContext d,string name,double x,double y,double size,string color,bool bold,double k){
            var ft=Ink.Words(name,size,Ink.B(color),bold,k,Ink.Face);
            d.DrawText(ft,new P(x,y-ft.Height/2));
        }
        public static void Draw(DrawingContext d,bool change,double k){
            d.DrawRectangle(Ink.B("F8F9FC"),null,new Rect(0,0,W,H));
            d.DrawRectangle(Ink.B("232439"),null,new Rect(0,0,W,52));
            Ink.Rounded(d,new Rect(22,17,22,15),3,null,Ink.Pen("CBCFFF",1.7));
            Ink.Line(d,Ink.Pen("CBCFFF",1.5),28,36,38,36);Ink.Line(d,Ink.Pen("CBCFFF",1.5),33,33,33,36);
            Text(d,"Preferences",58,25,16,"FFFFFF",true,k);
            Ink.Line(d,Ink.Pen("CCCDDA",1.3),630,20,642,32);Ink.Line(d,Ink.Pen("CCCDDA",1.3),642,20,630,32);
            Text(d,change?"Sound settings":"Display settings",33,94,24,"1E2334",true,k);
            Text(d,change?"Adjust the sound of your computer.":"You can change these settings at any time.",34,129,15,"5A667C",false,k);
            Ink.Rounded(d,new Rect(32,162,600,185),14,Ink.B("FFFFFF"),Ink.Pen("E3E6EE",1));
            Ink.Line(d,Ink.Pen("E8EAF0",1),57,222,607,222);
            Ink.Line(d,Ink.Pen("E8EAF0",1),57,284,607,284);
            Text(d,change?"Volume":"Brightness",59,192,15,"22293B",true,k);
            Ink.Rounded(d,new Rect(319,191,213,5),2.5,Ink.B("E1E4F0"),null);
            Ink.Rounded(d,new Rect(319,191,149,5),2.5,Ink.B("6764C6"),null);
            Ink.Dot(d,Ink.B("6764C6"),468,193,7);
            Text(d,"70%",554,192,14,"3C4359",false,k);
            Text(d,change?"Audio quality":"Screen resolution",59,252,15,"22293B",true,k);
            Ink.Rounded(d,new Rect(408,234,186,37),8,Ink.B("F7F8FB"),Ink.Pen("DFE2EA",.9));
            Text(d,change?"High":"2560 × 1600",426,252,14,"30364D",false,k);
            Ink.Line(d,Ink.Pen("454B60",1.5),566,250,570,254);
            Ink.Line(d,Ink.Pen("454B60",1.5),570,254,574,250);
            Text(d,change?"Microphone":"Dark mode",59,314,15,"22293B",true,k);
            Ink.Rounded(d,new Rect(550,303,43,23),12,Ink.B("CDD2E1"),null);
            Ink.Dot(d,Brushes.White,562,314.5,8);
            Ink.Rounded(d,new Rect(366,372,101,41),9,Ink.B("FFFFFF"),Ink.Pen("DADFE9",.8));
            Text(d,"Cancel",396,392,14,"303449",true,k);
            Ink.Rounded(d,new Rect(479,372,153,41),9,Ink.B("534CC4"),null);
            Text(d,"Save changes",511,392,14,"FFFFFF",true,k);
        }
        protected override void OnRender(DrawingContext d){
            double k=VisualTreeHelper.GetDpi(this).PixelsPerDip;
            d.PushTransform(new ScaleTransform(ActualWidth/W,ActualHeight/H));
            Draw(d,Changed,k);d.Pop();
        }
    }
    internal class LiveTest {
        static int failed=0;
        static readonly Dispatcher ui=Dispatcher.CurrentDispatcher;
        static void Check(string label,bool good){
            Console.WriteLine("{0}  {1}",good?"PASS":"FAIL",label);if(!good)failed++;
        }
        static async Task Await(Func<bool> condition,int max=5000){
            var elapsed=Stopwatch.StartNew();while(!condition() && elapsed.ElapsedMilliseconds<max)await Task.Delay(30);
        }
        static async Task Run(Application app){
            Controller c=null; Window win=null;
            try{
                var desk=Forms.Screen.PrimaryScreen.WorkingArea;
                var keep=Win.GetForegroundWindow();
                double k=Win.Scale(Win.Center(desk));
                int w=Win.Px(DemoScene.W*k),h=Win.Px(DemoScene.H*k);
                Box area=new Box(desk.Right-w-Win.Px(10*k),desk.Top+Win.Px(36*k),w,h);
                MoonTide.Snapshot=false;
                var options=new Options{Style=Magic.MoonId,Pos=true,X=area.Right-Win.Px(50*k),Y=area.Y+Win.Px(105*k)};
                c=new Controller(options);
                var scene=new DemoScene();
                win=new Window{ShowInTaskbar=false,WindowStyle=WindowStyle.None,AllowsTransparency=false,Topmost=true,
                    Left=area.X/k,Top=area.Y/k,Width=DemoScene.W,Height=DemoScene.H,
                    ShowActivated=false,ResizeMode=ResizeMode.NoResize,Content=scene,Title="YiShi · Test fixture"};
                IntPtr hwnd=new WindowInteropHelper(win).EnsureHandle();
                Win.Configure(hwnd,false,false);
                c.Guard.OnlyWindow=hwnd;
                win.Show();
                Win.SetWindowPos(hwnd,Win.TopMost,area.Left,area.Top,area.Width,area.Height,Win.NoAct);
                await Task.Delay(150);
                Console.WriteLine("Fixture "+Win.WindowBox(hwnd)+" scale "+k);
                if(!desk.Contains(area) || !Win.WindowBox(hwnd).Contains(area))throw new Exception("Fixture out of bounds");
                c.Fx.Opacity=c.Wand.Opacity=c.Menu.Opacity=c.Hint.Opacity=.004;
                c.Start(false,true);c.Region=area;
                await Task.Delay(740);
                Check("Normal captures include the translated text and exclude controls",!c.Layer.Excluded&&c.Wand.Excluded&&c.Fx.Excluded&&c.Menu.Excluded);
                Console.WriteLine("Wand at "+c.Wand.Bounds+" (expected "+Wand.Place(new Pt(options.X,options.Y))+")");
                Check("Wand is staying at requested pixel location",c.Wand.Bounds==Wand.Place(new Pt(options.X,options.Y)));
                c.Toggle();
                await Await(()=>c.Pages>0);
                Check("A ready page waits for the full-screen moon without flashing through",c.Fx.AwaitingCover && !c.Layer.IsVisible);
                await Await(()=>c.Layer.IsVisible,3300);
                Check("Release translations only under the completed panorama",c.Fx.Face.Progress==1 && !c.Fx.AwaitingCover && c.Layer.IsVisible);
                await Task.Delay(155);
                Check("First click produces output",c.Last!=null && c.Last.Labels.Count>=6);
                if(c.Last!=null){
                    Console.WriteLine("Time {0} ms, OCR {1}, MT {2}, {3}/{4} labels",c.LastMs,c.Last.Recognition,c.Last.Translation,c.Last.Labels.Count,c.Last.N);
                    foreach(var label in c.Last.Labels)Console.WriteLine("  "+label.Rect+" "+label.Value);
                    Check("Correct real-pixel placement",c.Layer.Bounds==area && c.Layer.Face.Drawn>5);
                    var ctr=new Pt(area.X+Win.Px(545*k),area.Y+Win.Px(391*k));
                    Check("Mouse hit testing passes through overlay to original HWND",Win.WindowFromPoint(ctr)==hwnd);
                    Check("Focus stays on original window",keep==Win.GetForegroundWindow());
                }
                await Await(()=>!c.Fx.IsVisible,2300);await Task.Delay(320);
                Check("Chart closes and overlay does not recapture itself",c.Pages==1 && !c.Fx.IsVisible&&c.Layer.IsVisible);
                c.OpenMenu();await Task.Delay(150);
                Check("Another language can be selected without activating the menu",c.Menu.IsVisible&&Win.GetForegroundWindow()==keep);
                Console.WriteLine("Panel "+c.Menu.Bounds);
                c.OpenMenu();
                scene.Changed=true;scene.InvalidateVisual();
                await Await(()=>c.Last!=null && c.Last.Labels.Any(v=>v.Value=="麦克风"),2500);
                Check("Live changes replace text",c.Last!=null && c.Last.Labels.Any(v=>v.Value=="麦克风"));
                int p=c.Pages;
                c.Toggle();await Task.Delay(100);
                Check("Second click removes all translation windows",!c.Layer.IsVisible&&!c.Fx.IsVisible&&!c.Menu.IsVisible&&!c.On);
                scene.Changed=false;scene.InvalidateVisual();await Task.Delay(500);
                Check("No new reads after toggle off",c.Pages==p);
                c.Toggle();await Task.Delay(20);c.Toggle();await Task.Delay(300);
                Check("A cancelled job cannot leave a late overlay",!c.Layer.IsVisible&&!c.Fx.IsVisible&&!c.On);
                int before=c.Pages;
                options.Style=Magic.RiverId;c.Toggle();
                await Await(()=>c.Pages>before && c.Fx.AwaitingCover);
                Check("Ink scroll also holds the first page",c.Last!=null && !c.Layer.IsVisible && c.Fx.AwaitingCover);
                c.Toggle();await Task.Delay(690);
                Check("Cancelling a queued page cannot restore its layer",!c.Layer.IsVisible && !c.On && !c.Fx.IsVisible && c.Last==null);
                before=c.Pages;
                c.Toggle();await Await(()=>c.Pages>before && c.Fx.AwaitingCover);
                c.Action("motion.off");await Task.Delay(75);
                Check("Disabling a drawing immediately releases the waiting page",c.On && c.Layer.IsVisible && !c.Fx.IsVisible && !c.Busy);
                c.Toggle();
            }catch(Exception e){Console.WriteLine(e);failed++;}
            finally{
                if(c!=null)c.Dispose();if(win!=null)win.Close();app.Shutdown(failed==0?0:1);
            }
        }
        [STAThread]static int Main(){
            Console.OutputEncoding=new UTF8Encoding(false);
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            app.Startup+=async delegate{await Run(app);};
            return app.Run();
        }
    }
}
