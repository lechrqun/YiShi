// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using Forms=System.Windows.Forms;
namespace YiShi {
    internal static class Pacing {
        static async Task Run(Application app,bool riverOnly,bool moonOnly,bool mirrorOnly){
            int failures=0;
            var w=new Wand();var fx=new Chart();
            w.Opacity=.001;fx.Opacity=.001; // Test timing without covering the user’s foreground window.
            try{
                MoonTide.Snapshot=Xuan.Snapshot=false;MoonTide.Prepare();
                SumiPainting.Snapshot=false;SumiPainting.Prepare();
                var s=Forms.Screen.PrimaryScreen.WorkingArea;
                var p=new System.Drawing.Point(s.Left+s.Width/8,s.Top+s.Height/2);
                w.SetStyle(Magic.TaoId);w.Present(Wand.Place(p));
                await Task.Delay(200);
                foreach(var style in new[]{Magic.RiverId,Magic.MoonId,Magic.MirrorId,Magic.TaoId,Magic.OriginId,Magic.ChalkId,Magic.LineId})
                foreach(bool preview in new[]{false,true}){
                    if(riverOnly && style!=Magic.RiverId || moonOnly && style!=Magic.MoonId || mirrorOnly && style!=Magic.MirrorId)continue;
                    if(!Magic.FullScene(style) && style!=Magic.TaoId && preview)continue;
                    var opt=new Options{Style=style==Magic.TaoId && preview?Magic.InkId:style};
                    if(Magic.FullScene(style))Panorama.Prepare(style);
                    if(style==Magic.OriginId)Xuan.Prepare(Xuan.Kind.Twin);
                    if(style==Magic.LineId||style==Magic.ChalkId)Xuan.Prepare(Xuan.Kind.Line);
                    w.SetStyle(opt.Style);
                    var sw=Stopwatch.StartNew();fx.Cast(w,opt,preview);
                    if(!preview){await Task.Delay(135);fx.Finish();}
                    double progress=0;int stalled=0;
                    while(fx.IsVisible && sw.ElapsedMilliseconds<7800){
                        await Task.Delay(30);
                        if(fx.Face.Progress<progress || (fx.Face.Progress==progress && progress<1))stalled++;
                        progress=fx.Face.Progress;
                    }
                    double elapsed=sw.Elapsed.TotalSeconds,fps=fx.Frames/elapsed;
                    Console.WriteLine(opt.Style+" render callbacks {0}: {1}, {2:F2} s, {3:F1}/s. Stalls {4}. Visible {5}. Progress {6}. Area {7}",preview?"preview":"quick",fx.Frames,elapsed,fps,stalled,fx.IsVisible,progress,fx.Bounds);
                    if(fx.IsVisible || progress<.999 || fx.Frames<15)failures++;
                }
            }catch(Exception e){Console.WriteLine(e);failures++;}
            finally{fx.Stop();fx.Close();w.Close();app.Shutdown(failures==0?0:1);}
        }
        [STAThread]static int Main(string[] args){
            Panorama.ForceSoftware=Array.IndexOf(args,"--warp")>=0;
            Panorama.ForceVector=Array.IndexOf(args,"--vector")>=0;
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            app.Startup+=async delegate{await Run(app,Array.IndexOf(args,"--river")>=0,Array.IndexOf(args,"--moon")>=0,Array.IndexOf(args,"--mirror")>=0);};return app.Run();
        }
    }
}
