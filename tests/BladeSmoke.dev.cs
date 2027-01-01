// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using Box=System.Drawing.Rectangle;
using Forms=System.Windows.Forms;
namespace YiShi {
    internal static class BladeSmoke {
        static async Task Run(Application app){
            Wand wand=null;Chart chart=null;int status=1;
            try{
                var bounds=Forms.Screen.PrimaryScreen.Bounds;
                var center=Win.Center(bounds);
                // Only geometry, timestamps and click-through behaviour are used.
                // No screen capture or translation engine is involved here.
                wand=new Wand{Opacity=0,Title="YiShi blank test wand"};
                wand.Locate(Wand.Place(center),false);
                chart=new Chart{Opacity=.001};
                var keep=new Box(center.X-100,center.Y+85,200,28);
                chart.Protect(new EditMap(new[]{keep},new[]{keep},Box.Empty));
                foreach(string id in new[]{Magic.LightId,Magic.RiftId}){
                    var options=new Options{Style=id,Motion="normal"};
                    Panorama.Prepare(id);
                    chart.Cast(wand,options,false);
                    chart.Advance(.97);
                    double length=SwordArt.Length(id==Magic.RiftId,false);
                    await Task.Delay(TimeSpan.FromSeconds(.34*length));
                    if(chart.Bounds!=bounds || !chart.AwaitingCover || !chart.Excluded ||
                        chart.Face.Shield.Active.Length==0 || Win.WindowFromPoint(center)==chart.Hwnd ||
                        chart.Frames<2 || chart.Face.Progress<.29 || chart.Face.Progress>=.97)
                        throw new Exception("Unsafe or premature opening "+id+" at "+chart.Face.Progress);
                    double prior=chart.Face.Progress;
                    await Task.Delay(126);
                    if(chart.Face.Progress<=prior || chart.Face.Progress>=1)throw new Exception("Stopped in mid-flight");
                    int published=0;bool covered=false;
                    chart.Finish(delegate{covered=chart.Face.Progress==1 && chart.Face.Alpha>.999;published++;});
                    if(published!=0)throw new Exception("Published before full coverage");
                    var stop=Stopwatch.StartNew();
                    while(chart.IsVisible && stop.Elapsed.TotalSeconds<length+1.6)await Task.Delay(20);
                    if(chart.IsVisible || published!=1 || !covered)throw new Exception("Handoff failed "+id);
                    Console.WriteLine("PASS {0} @ {1}x{2} frames {3}, one covered publication, clear exit",id,bounds.Width,bounds.Height,chart.Frames);
                    options.Motion="off";chart.Cast(wand,options,false);
                    int immediate=0;chart.Finish(delegate{immediate++;});
                    if(chart.IsVisible || immediate!=1)throw new Exception("Disabled effect delayed text");
                }
                status=0;
            }catch(Exception e){Console.WriteLine("FAIL "+e);}
            finally{
                if(chart!=null){chart.Stop();chart.Close();}
                if(wand!=null)wand.Close();
                Panorama.Shutdown();app.Shutdown(status);
            }
        }
        [STAThread]static int Main(){
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            app.Startup+=async delegate{await Run(app);};return app.Run();
        }
    }
}
