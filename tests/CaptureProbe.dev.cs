// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Interop;
using System.Diagnostics;
using Box=System.Drawing.Rectangle;
using Forms=System.Windows.Forms;
namespace YiShi {
    internal static class CaptureProbe {
        internal static Window Scene(Box area){
            var win=new Window{Title="一式 · 自测色块",Background=Ink.B("243963"),
                WindowStyle=WindowStyle.None,ShowActivated=false,ShowInTaskbar=false,Topmost=true,ResizeMode=ResizeMode.NoResize,
                Width=100,Height=30};
            IntPtr h=new WindowInteropHelper(win).EnsureHandle();
            Win.Configure(h,true,false);
            Win.SetWindowPos(h,Win.TopMost,area.X,area.Y,area.Width,area.Height,Win.NoAct);
            win.Show();Win.SetWindowPos(h,Win.TopMost,area.X,area.Y,area.Width,area.Height,Win.NoAct);
            return win;
        }
        internal static Result Fixture(Box area){
            var row=new Row(new Box(0,0,area.Width,area.Height),"Test");
            row.Fit=new LineFit{Slot=row.Rect,Ink=row.Rect,Em=14,Cy=area.Height/2,Align=1,Paper=Ink.C("9D4B23"),Color=Colors.White};
            var data=new Result{Area=area,Target="zh"};
            data.Labels.Add(new Label(row,"译文"));return data;
        }
        static int R(Frame frame){int off=(frame.Width*frame.Height/2+4)*4;return frame.Data[off+2];}
        static async Task Run(Application app){
            Overlay layer=null;Window scene=null;
            int failures=0;
            try{
                var desk=Forms.Screen.PrimaryScreen.WorkingArea;
                Box area=new Box(desk.Right-178,desk.Bottom-48,142,36);
                scene=Scene(area);await Task.Delay(85);
                var fixture=Fixture(area);
                using(var original=new Grabber()){
                    original.Grab(area);var lab=fixture.Labels[0];
                    lab.Fit.Original=new SourceRun(original.Copy(area,null),lab.Rect);
                }
                layer=new Overlay();layer.Update(fixture,false);await Task.Delay(100);
                if(layer.Excluded)throw new Exception("The translation was not available to external capture.");
                using(var own=new Grabber(layer))
                using(var outside=new Grabber()){
                    outside.Grab(area);var f=outside.Copy(area,null);
                    if(Math.Abs(R(f)-157)>4)throw new Exception("Missing translation in default screenshot.");
                    var timer=Stopwatch.StartNew();
                    await Task.Run(delegate{
                        for(int i=0;i<48;i++){
                            own.Grab(area);own.Copy(area,f);if(R(f)!=36)failures++;
                            outside.Grab(area);outside.Copy(area,f);if(Math.Abs(R(f)-157)>4)failures++;
                        }
                    });
                    Console.WriteLine("96 reads, {0} failures. Pair {1:F2} ms",failures,timer.Elapsed.TotalMilliseconds/48);
                    if(!CapturePause.Snipper("SnippingTool") || !CapturePause.Snipper("ScreenClippingHost") ||
                        !CapturePause.Snipper("PixPin") || CapturePause.Snipper("Explorer"))failures++;
                    scene.Background=Ink.B("E2DFB2");
                    await Task.Delay(89);
                    await Task.Run(delegate{own.Grab(area);own.Copy(area,f);});
                    if(R(f)!=226 || layer.IsVisible)throw new Exception("Changed source behind an identical rectangle");
                    Console.WriteLine("PASS Source change detected inside a fully covered rectangle");
                    scene.Background=Ink.B("243963");layer.Clear();await Task.Delay(64);
                    outside.Grab(area);outside.Copy(area,f);
                    if(R(f)!=36)throw new Exception("Unexpected stale overlay");
                    Console.WriteLine("PASS Overlay cleared");
                }
            }catch(Exception e){Console.WriteLine(e);failures++;}
            finally{if(layer!=null)layer.Close();if(scene!=null)scene.Close();app.Shutdown(failures);}
        }
        [STAThread]static int Main(){
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            app.Startup+=async delegate{await Run(app);};return app.Run();
        }
    }
}