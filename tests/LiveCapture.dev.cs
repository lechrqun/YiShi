// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using Box=System.Drawing.Rectangle;
using Forms=System.Windows.Forms;
namespace YiShi {
    internal sealed class SnipSurface:FrameworkElement {
        internal string Word="Documents";
        protected override void OnRender(DrawingContext d){
            d.DrawRectangle(Ink.B("EFF3F7"),null,new Rect(0,0,ActualWidth,ActualHeight));
            Ink.Txt(d,Word,13,ActualHeight/2,17,"1A2432",false,VisualTreeHelper.GetDpi(this).PixelsPerDip);
        }
    }
    // Only sample a small test-owned, unfocused window. Verify that the
    // externally visible screenshot keeps the live translation, the OCR
    // buffer has no Chinese text, and a change behind it triggers a refresh.
    internal static class LiveCapture {
        static async Task Until(Func<bool> ready,int timeout){
            var watch=Stopwatch.StartNew();
            while(!ready() && watch.ElapsedMilliseconds<timeout)await Task.Delay(25);
            if(!ready())throw new Exception("Fixture timed out.");
        }
        static int Difference(byte[] p,byte[] q){
            int n=0;
            for(int i=0;i<p.Length;i+=4)
                if(Math.Abs(p[i]-q[i])+Math.Abs(p[i+1]-q[i+1])+Math.Abs(p[i+2]-q[i+2])>60)n++;
            return n;
        }
        static async Task Run(Application app,bool precise){
            Window background=null;Controller c=null;int result=0;
            try{
                var work=Forms.Screen.PrimaryScreen.WorkingArea;
                double dpi=Win.Scale(Win.Center(work));
                int w=Win.Px(225*dpi),h=Win.Px(48*dpi);
                Box area=new Box(work.Right-w-19,work.Bottom-h-32,w,h);
                var start=Win.GetForegroundWindow();
                background=CaptureProbe.Scene(area);
                var face=new SnipSurface();background.Content=face;
                var own=new WindowInteropHelper(background).Handle;
                var options=new Options{Source="en",Target="zh",Precision=precise,Motion="off",Follow=true,Pos=true,
                    X=area.Right-47,Y=area.Top+35,AutoHide=false};
                c=new Controller(options);c.Guard.OnlyWindow=own;
                c.Wand.Opacity=0;c.Hint.Opacity=0;c.Region=area;
                c.Start(false,false);
                await Task.Delay(112);
                if(Win.WindowBox(own)!=area || c.Layer.Excluded)throw new Exception("Cannot verify fixture geometry.");
                using(var g=new Grabber()){
                    g.Grab(area);var before=g.Copy(area,null);
                    c.Begin(false);
                    await Until(()=>c.Pages>0 && c.Layer.IsVisible && !c.Busy,6500);
                    await Task.Delay(194);
                    if(!c.Last.Labels.Any(l=>l.Value=="文档"))throw new Exception("First page missing Documents");
                    int pages=c.Pages;
                    int tested=0,missed=0;
                    for(int step=0;step<45;step++){
                        g.Grab(area);var outside=g.Copy(area,null);
                        tested++;if(Difference(outside.Data,before.Data)<50)missed++;
                        await Task.Delay(14+step%7);
                    }
                    Console.WriteLine("External views including overlay {0}/{1}; scans {2}",tested-missed,tested,c.Pages);
                    if(missed!=0 || c.Pages>pages+1)throw new Exception("Capture collision or OCR feedback loop");
                    face.Word="Downloads";face.InvalidateVisual();
                    await Until(()=>c.Last!=null && c.Last.Labels.Any(l=>l.Value=="下载"),5000);
                    Console.WriteLine("PASS Follow found a new caption under the translated surface");
                    c.Stop();await Task.Delay(56);g.Grab(area);
                    var changed=g.Copy(area,null);
                    if(Difference(changed.Data,before.Data)<55 || c.Layer.IsVisible)throw new Exception("Clear failed.");
                    if(Win.GetForegroundWindow()!=start)Console.WriteLine("External foreground changed during the test.");
                }
            }catch(Exception ex){Console.WriteLine(ex);result=1;}
            finally{if(c!=null)c.Dispose();if(background!=null)background.Close();app.Shutdown(result);}
        }
        [STAThread]static int Main(string[] args){
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            app.Startup+=async delegate{await Run(app,args.Length>0);};return app.Run();
        }
    }
}