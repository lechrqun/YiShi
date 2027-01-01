// SPDX-License-Identifier: GPL-3.0-only
// Private fixture only. No interactions, screen reads, overlay, audio or preferences.
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace YiShi {
    internal static class AlbumLiveProof {
        static void Pump(){
            var f=new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate{f.Continue=false;}));
            Dispatcher.PushFrame(f);
        }
        static readonly List<WeakReference> issued=new List<WeakReference>();
        static void RenderOne(MotionStrip clip,int i,RenderTargetBitmap target){
            var frame=clip.Frame(i);
            if(frame==null || frame.PixelWidth!=1440 || !frame.IsFrozen || MotionStrip.Cached>9)
                throw new InvalidDataException("bad frame or cache");
            issued.Add(new WeakReference(frame));
            var dv=new DrawingVisual();
            using(var g=dv.RenderOpen())g.DrawImage(frame,new Rect(0,0,target.PixelWidth,target.PixelHeight));
            target.Clear();target.Render(dv);
        }
        static double P95(List<double> data){return data.OrderBy(v=>v).ElementAt((int)(.95*(data.Count-1)));}
        [STAThread]static int Main(string[] args){
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
            if(!Package.Preview||!File.Exists("album-play.tag")||!File.Exists("preview.origin"))return 8;
            using(var log=new StreamWriter("checks.txt",false,System.Text.Encoding.UTF8){AutoFlush=true}){
                try{
                    var dest=new RenderTargetBitmap(460,460,96,96,PixelFormats.Pbgra32);
                    if(args.Contains("--shown")){
                        // Warm only the existing WPF surface, as the dock would. No user art loaded.
                        var visual=new DrawingVisual();
                        using(var d=visual.RenderOpen()){
                            d.DrawRectangle(Brushes.White,null,new Rect(0,0,460,460));
                            d.DrawEllipse(Brushes.Black,null,new Point(230,230),128,128);
                        }
                        dest.Render(visual);Pump();dest.Clear();Pump();
                        log.WriteLine("Existing WPF surface. No personal frames or MotionStrip preloaded.");
                    }
                    int maxCache=0,late=0;
                    var all=new List<double>();
                    for(int n=20;n<=28;n++){
                        var clip=MotionStrip.Find(n);
                        if(clip==null||clip.Count!=120||clip.Side!=1440)throw new IOException("Missing album "+n);
                        MotionStrip.Clear();
                        clip.Prepare(0);
                        Thread.Sleep(150);
                        var timer=Stopwatch.StartNew();
                        var spans=new List<double>();int over=0;
                        for(int i=0;i<120;i++){
                            double deadline=1000.0*i/24;
                            while(timer.Elapsed.TotalMilliseconds<deadline){Thread.Sleep(1);}
                            double begin=timer.Elapsed.TotalMilliseconds;
                            RenderOne(clip,i,dest);
                            maxCache=Math.Max(maxCache,MotionStrip.Cached);
                            double actual=timer.Elapsed.TotalMilliseconds;
                            spans.Add(actual-begin);
                            if(actual>deadline+1000.0/24){
                                over++;
                                log.WriteLine("Late clip {0}, frame {1}, start {2:F1}, work {3:F1}, deadline {4:F1}",n,i,begin,actual-begin,deadline+1000.0/24);
                            }
                            Pump();
                        }
                        MotionStrip.Clear();
                        all.AddRange(spans);late+=over;
                        log.WriteLine("PASS {0} {1} 120/120 drawn. P95 {2:F2} ms. Missed presentation deadlines {3}.",n,clip.Name,P95(spans),over);
                    }
                    for(int j=0;j<3;j++){
                        Thread.Sleep(160);Pump();GC.Collect();GC.WaitForPendingFinalizers();Pump();
                    }
                    int alive=issued.Count(x=>x.IsAlive);
                    if(MotionStrip.Cached!=0 || alive>16)throw new Exception("expected frame release, alive="+alive);
                    log.WriteLine("PASS {0} frames. Offscreen 460px at 24 fps. P95 {1:F2} ms. Late renders {2}. Peak cached {3}. After stop {4} cache, {5} alive.",all.Count,P95(all),late,maxCache,MotionStrip.Cached,alive);
                    return 0;
                }catch(Exception ex){log.WriteLine("FAIL "+ex);return 1;}
            }
        }
    }
}
