// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
// Measure a real WPF chart while a fixture uses the bundled OCR/translation
// worker. No grabber, actual draft, capture, global shortcuts or microphone.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
namespace YiShi {
    internal static class ResumeProbe {
        static int lead=155;
        static async Task Tap(Controller session,string label){
            var wand=session.Wand;
            var chart=session.Fx;
            var engine=session.ProbeEngine;
            var pipe=new Pipeline(engine);
            var sample=Proof.FrameFromPng(Preview.Paint(DemoScene.W,DemoScene.H,2,d=>DemoScene.Draw(d,false,2)));
            if(lead>=0 && (label=="resume" || label=="first")){
                if(wand.Approaching!=null)wand.Approaching();
                await Task.Delay(lead);
                if(lead<1450 && (Magic.BladeTheme(session.Opt.Style) || Magic.FullScene(session.Opt.Style))){
                    if(!chart.IsVisible || chart.Playing || chart.Face.IsVisible || !chart.Excluded ||
                        Win.WindowFromPoint(Win.Center(chart.Bounds))==chart.Hwnd)
                        throw new InvalidOperationException("Unsafe presentation surface during hover");
                }
            }
            var timer=Stopwatch.StartNew();
            double rendering=0,when=0,renderAt=0,firstPaint=-1;
            int gc=GC.CollectionCount(2);
            bool trace=Environment.GetEnvironmentVariable("YISHI_PROBE_TRACE")=="1";
            var timings=new System.Text.StringBuilder();
            double cost=0;
            Panorama.CostProbe=delegate(double ms){
                cost=ms;
                if(firstPaint<0)firstPaint=timer.Elapsed.TotalMilliseconds;
                if(ms>rendering){rendering=ms;renderAt=timer.Elapsed.TotalMilliseconds;}
            };
            var gaps=new List<double>();
            double first=-1,last=0,stall=0,unmoved=0,high=0,old=-1,cover=0;
            int calls=0;
            double previous=-1,firstInk=-1,closedAt=-1,strokePause=0,penStep=0,stepWorst=0;
            bool moon=session.Opt.Style==Magic.MoonId;
            TimeSpan before=TimeSpan.Zero;
            EventHandler hook=delegate(object o,EventArgs a){
                var stamp=((RenderingEventArgs)a).RenderingTime;
                if(stamp==before || !chart.IsVisible)return;
                before=stamp;
                double now=timer.Elapsed.TotalMilliseconds;
                double p=chart.Face.Progress;
                if(first<0)first=now;
                if(moon){
                    double sweep=MoonTide.Sweep(p/MoonTide.Stage);
                    if(sweep>0 && firstInk<0)firstInk=now;
                    if(sweep>=1 && closedAt<0)closedAt=now;
                    if(previous>=0 && sweep>.001 && previous<.999){
                        if(sweep+1e-8<previous)throw new Exception("Stroke rewound");
                        if(sweep-previous<.00045){penStep+=now-last;strokePause=Math.Max(strokePause,penStep);}
                        else penStep=0;
                        stepWorst=Math.Max(stepWorst,sweep-previous);
                    }
                    previous=sweep;
                }
                if(last>0){
                    gaps.Add(now-last);if(now-last>high){high=now-last;when=now;}
                    if(p>.001 && p<.997 && Math.Abs(old-p)<.00045){
                        unmoved+=now-last;stall=Math.Max(stall,unmoved);
                    }else unmoved=0;
                }
                if(trace && (now<250 || now-last>32))timings.AppendFormat(" [{0:F1} +{1:F1} draw {2:F1} GC {3}]",now,now-last,cost,GC.CollectionCount(2)-gc);
                old=p;last=now;cost=0;
            };
            int worker=engine.ProbeId;
            chart.Cast(wand,session.Opt,false);
            double open=timer.Elapsed.TotalMilliseconds;
            CompositionTarget.Rendering+=hook;
            var ui=wand.Dispatcher;
            try{
                var result=await Task.Run(delegate{
                    return pipe.Translate(sample,"en","zh",true,CancellationToken.None,delegate(double progress,Result partial){
                        ui.BeginInvoke(new Action(delegate{chart.Advance(progress);}));
                    });
                });
                double ready=timer.Elapsed.TotalMilliseconds;
                chart.Finish(delegate{cover=timer.Elapsed.TotalMilliseconds;calls++;});
                while(chart.IsVisible && timer.Elapsed.TotalSeconds<14)await Task.Delay(16);
                gaps.Sort();
                double pct=gaps.Count>0?gaps[(int)Math.Floor(.95*(gaps.Count-1))]:0;
                Console.WriteLine("{0} {1} worker {2}->{3} open={4:0.0}ms firstTick={5:0.0} model={6:0}ms readyCover={7:0}ms p95={8:0.0} maxGap={9:0.0} stalled={10:0}ms frameCount={11} rows={12}",label,session.Opt.Style,worker,engine.ProbeId,open,first,ready,cover,pct,high,stall,chart.Frames,result.Labels.Count);
                Console.WriteLine("slowest tick at {0:F0}ms, largest drawing cost {1:F1}ms at {2:F0}ms, first image {3:F1}ms",when,rendering,renderAt,firstPaint);
                if(moon){
                    Console.WriteLine("Stroke begins {0:F1}ms, closes {1:F1}ms, longest pause {2:F1}ms, max step {3:F2}%",firstInk,closedAt,strokePause,100*stepWorst);
                    if(firstInk<0 || closedAt<=firstInk || closedAt> (session.Opt.Motion=="slow"?1650:950) || strokePause>80)
                        throw new Exception("Stalled or delayed moon stroke");
                }
                if(trace)Console.WriteLine(timings.ToString());
                if(calls!=1 || chart.IsVisible || result.Labels.Count<7 || chart.Frames<10)throw new Exception("Handoff or fixture failed");
            }finally{
                Panorama.CostProbe=null;
                CompositionTarget.Rendering-=hook;
                chart.Stop();
                session.Stop();
            }
        }
        static async Task Run(Application app,string[] args){
            int status=1;
            var opts=new Options{Motion="slow",HolidayMusic=false,Precision=true,Follow=false,AutoHide=false,Style=Magic.MoonId};
            if(args.Length>1)opts.Style=args[1];
            if(args.Length>2)opts.Motion=args[2];
            if(args.Length>3)lead=int.Parse(args[3]);
            var ui=new Controller(opts);
            try{
                int idle=args.Length==0?185:int.Parse(args[0]);
                ui.Wand.Opacity=ui.Layer.Opacity=ui.Hint.Opacity=0;ui.Fx.Opacity=.001;
                MoonTide.Snapshot=SwordWash.Snapshot=Xuan.Snapshot=SumiPainting.Snapshot=false;
                ui.Start(false,true);
                await Task.Run(delegate{ui.ProbeEngine.Warm("en","zh",true);});
                await Task.Delay(340);
                await Tap(ui,"first");
                await Task.Delay(350);
                await Tap(ui,"repeat");
                Console.WriteLine("Idle start {0:o} for {1} seconds, worker={2}",DateTime.UtcNow,idle,ui.ProbeEngine.ProbeId);
                if(idle>0)await Task.Delay(TimeSpan.FromSeconds(idle));
                else if(idle<0){await Task.Run(new Action(ui.ProbeEngine.Unload));await Task.Delay(370);}
                Console.WriteLine("Idle end {0:o} worker={1}",DateTime.UtcNow,ui.ProbeEngine.ProbeId);
                await Tap(ui,"resume");
                await Task.Delay(420);
                await Tap(ui,"repeat");
                if(Magic.BladeTheme(opts.Style) || opts.Style==Magic.MoonId || opts.Style==Magic.MirrorId){
                    if(Panorama.HasTargets)throw new Exception("Frame targets remained after stop");
                    // Prime without a click. Wait for the same timer as the real orb.
                    int worker=ui.ProbeEngine.ProbeId;
                    ui.Wand.Approaching();
                    await Task.Delay(130);
                    if(!ui.Fx.IsVisible || ui.Fx.Playing || ui.Fx.Face.IsVisible ||
                       Win.WindowFromPoint(Win.Center(ui.Fx.Bounds))==ui.Fx.Hwnd)
                        throw new Exception("Hover became interactive");
                    bool allocated=Panorama.HasTargets;
                    await Task.Delay(1740);
                    if(ui.Fx.IsVisible || ui.Fx.Playing || Panorama.HasTargets || ui.ProbeEngine.ProbeId!=worker)
                        throw new Exception("Hover did not clear");
                    Console.WriteLine("PASS hover expired, no target remained, no extra worker. Primed GPU="+allocated);
                }
                if(Friends.Index(opts.Style)>=0){
                    if(MotionStrip.Cached!=0)throw new Exception("Motion frames survived end of animation");
                    if(opts.Style==Friends.Styles[Friends.Noel])await Task.Delay(2270);
                    if(Friends.ReadyPlates!=0 || MotionStrip.Cached!=0)throw new Exception("Paint remained after lease");
                    int worker=ui.ProbeEngine.ProbeId;
                    ui.Wand.Approaching();await Task.Delay(130);
                    if(!ui.Fx.IsVisible || ui.Fx.Playing || ui.Fx.Face.IsVisible ||
                       Win.WindowFromPoint(Win.Center(ui.Fx.Bounds))==ui.Fx.Hwnd)
                        throw new Exception("Character hover stole input or drew early");
                    await Task.Delay(1850);
                    if(ui.Fx.IsVisible || ui.Fx.Playing || Friends.ReadyPlates!=0 || MotionStrip.Cached!=0 || ui.ProbeEngine.ProbeId!=worker)
                        throw new Exception("Character hover did not expire");
                    Console.WriteLine("PASS no movie or background after lease and hover. Worker unchanged.");
                }
                status=0;
            }catch(Exception e){Console.WriteLine(e);}
            finally{ui.Dispose();app.Shutdown(status);}
        }
        [STAThread]static int Main(string[] args){
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            app.Startup+=async delegate{await Run(app,args);};
            return app.Run();
        }
    }
}
