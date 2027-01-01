// SPDX-License-Identifier: GPL-3.0-only
// Private generated frames only. No overlay, audio endpoint or input.
using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace YiShi {
    internal static class MotionSoak {
        static void Pump(){
            var f=new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate{f.Continue=false;}));
            Dispatcher.PushFrame(f);
        }
        static readonly List<WeakReference> issued=new List<WeakReference>();
        static void Stamp(string stage,bool collect){
            if(collect){GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();}
            using(var p=Process.GetCurrentProcess()){
                Console.WriteLine("{0}: private={1} MiB working={2} managed={3} peak={4} cache={5} weak={6}/{7}",
                    stage,p.PrivateMemorySize64>>20,p.WorkingSet64>>20,GC.GetTotalMemory(false)>>20,p.PeakWorkingSet64>>20,MotionStrip.Cached,issued.Count(x=>x.IsAlive),issued.Count);
            }
        }
        static void Draw(int k,RenderTargetBitmap target,bool direct){
            var motion=MotionStrip.All[k];if(motion==null)throw new Exception("Missing motion");
            MotionStrip.Clear();
            for(int i=0;i<motion.Count;i++){
                var frame=direct?motion.Decode(i):motion.Frame(i);
                if(frame==null || MotionStrip.Cached>9)throw new InvalidOperationException();
                issued.Add(new WeakReference(frame));
                if(target!=null){
                    var visual=new DrawingVisual();
                    using(var dc=visual.RenderOpen())dc.DrawImage(frame,new Rect(0,0,256,256));
                    target.Clear();target.Render(visual);
                }
                if(!direct)Thread.Sleep(4);
                if((i&7)==0)Pump();
            }
            MotionStrip.Clear();
        }
        [STAThread]static int Main(string[] args){
            bool direct=args.Contains("--direct"),bare=args.Contains("--bare");
            try{
                var target=bare?null:new RenderTargetBitmap(256,256,96,96,PixelFormats.Pbgra32);
                Stamp("Before",false);
                for(int j=0;j<10;j++){
                    Draw(j,target,direct);
                    Pump();Thread.Sleep(40);
                    Stamp("After "+j,false);
                }
                Thread.Sleep(280);Pump();Stamp("Rest",true);Pump();Stamp("Final",true);
                if(MotionStrip.Cached!=0 || issued.Count(x=>x.IsAlive)>16)
                    throw new Exception("Frames still strongly held after stop");
                Console.WriteLine("PASS released "+issued.Count+" frames");return 0;
            }catch(Exception e){Console.WriteLine("FAIL "+e);return 1;}
        }
    }
}
