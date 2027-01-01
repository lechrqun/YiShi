// SPDX-License-Identifier: GPL-3.0-only
// Synthetic input only. Does not start a screen session, call OCR, or bind hotkeys.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
using Box=System.Drawing.Rectangle;
namespace YiShi {
    internal sealed partial class Controller {
        internal Task ProofScan(Box area) {
            On=true;Busy=true;usePolling=true;foreground=ReadForeground();
            int id=revision;
            var source=active=new CancellationTokenSource();
            return Task.Run(delegate{
                try{Scan(area,"en","zh",false,true,id,source.Token,Stopwatch.StartNew(),false);}
                catch(OperationCanceledException){}
            });
        }
        internal void ProofWatch(){Watch();}
    }
    internal static class FollowProof {
        static readonly Box area=new Box(160,120,400,200);
        static readonly Box[] rows={new Box(32,32,240,38),new Box(32,104,240,38)};
        static volatile byte[] screen;
        static volatile int window=551321;
        static TextWriter log;
        static int invocations,passes;
        static int delay;
        static bool intermediate,flashed;
        static Controller ui;
        static void Check(bool ok,string test){
            if(!ok)throw new Exception(test);passes++;log.WriteLine("PASS "+test);
        }
        static void Pump(int ms){
            var watch=Stopwatch.StartNew();
            do{
                var frame=new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate{frame.Continue=false;}));
                Dispatcher.PushFrame(frame);
                var page=ui.Layer.Face.Data;
                if(page!=null && page.Labels.Any(x=>x.Value=="partial" || x.Value=="obsolete"))intermediate=true;
                if(ui.Pages>0 && ui.On && !ui.Layer.IsVisible)flashed=true;
                Thread.Sleep(3);
            }while(watch.ElapsedMilliseconds<ms);
        }
        static void Until(Func<bool> test,int ms=2800){
            var watch=Stopwatch.StartNew();
            while(!test() && watch.ElapsedMilliseconds<ms)Pump(10);
            if(!test())throw new Exception("Timeout, calls "+invocations+" pages "+ui.Pages);
        }
        static byte[] Make(int state){
            var data=Enumerable.Repeat((byte)255,area.Width*area.Height*4).ToArray();
            foreach(var r in rows)for(int y=r.Top;y<r.Bottom;y++)for(int x=r.Left;x<r.Right;x++){
                bool ink=r==rows[0]?x%13<4:(x+state*4)%19<7;
                if(ink){int pos=4*(y*area.Width+x);data[pos]=data[pos+1]=data[pos+2]=0;}
            }
            data[0]=(byte)state;
            return data;
        }
        static Label RowAt(Box r,string value){
            return new Label(new Row(r,"synthetic"){Fit=new LineFit{Slot=r,Cy=r.Top+r.Height/2,Anchor=r.Left,Em=20,Paper=Colors.White,Color=Colors.Black}},value);
        }
        static Result Translate(Frame frame,Action<double,Result> progress){
            Interlocked.Increment(ref invocations);
            int state=frame.Data[0];
            var page=new Result{Area=area,Target="zh"};
            var pending=new Result{Area=area,Target="zh",Pending=30};pending.Labels.Add(RowAt(rows[0],"partial"));
            progress(.5,pending);Thread.Sleep(delay);
            page.Labels.Add(RowAt(rows[0],"不变"));
            page.Labels.Add(RowAt(rows[1],state==4?"obsolete":"第"+state+"页"));
            return page;
        }
        static bool Has(string text){
            var data=ui.Layer.Face.Data;return data!=null && data.Labels.Any(l=>l.Value==text);
        }
        static void Test(){
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            using(ui=new Controller(new Options{Motion="off",HolidayMusic=false,Follow=true})){
                ui.SyntheticSource=delegate{return screen;};
                ui.SyntheticForeground=delegate{return new IntPtr(window);};
                ui.SyntheticTranslate=Translate;
                int resumes=0;ui.SyntheticResume=delegate{resumes++;};
                delay=180;screen=Make(0);
                var scan=ui.ProofScan(area);
                Until(()=>!ui.Busy && Has("第0页"));
                var handle=ui.Layer.Hwnd;var initial=ui.Layer.Presented;
                Check(!intermediate && handle!=IntPtr.Zero && ui.Layer.IsVisible,"only a complete page was shown");
                Pump(550);Check(invocations==1 && initial==ui.Layer.Presented,"idle view needs no new translation or redraw");
                screen=Make(1);Until(()=>!Has("第0页"));
                Check(Has("不变") && ui.Layer.IsVisible,"scroll removes only changed text");
                screen=Make(2);Pump(55);screen=Make(3);Until(()=>Has("第3页"));
                Check(!intermediate && ui.Layer.Hwnd==handle && invocations==2,"consecutive scroll events merged and window retained");
                int n=invocations;delay=360;screen=Make(4);Until(()=>invocations>n);
                screen=Make(5);Until(()=>Has("第5页"));
                Check(!intermediate && !flashed && Has("不变"),"changed page during inference cannot restore outdated labels");
                ui.Layer.Stale(initial,initial.Page.Labels);Check(Has("第5页"),"stale read cannot invalidate a newer frame");
                int prior=invocations;screen=Make(6);Until(()=>invocations>prior);
                window++;ui.ProofWatch();Pump(28);
                Check(ui.Layer.Face.Data==null && ui.Layer.IsVisible && ui.Last==null,"switch clears content without hiding overlay");
                window++;ui.ProofWatch();Pump(32);window++;ui.ProofWatch();Pump(86);
                Check(resumes==0,"foreground burst defers recognition");
                Pump(420);Check(resumes==1 && ui.Layer.Face.Data==null && scan.IsCompleted && !scan.IsFaulted,"one restart, obsolete callback discarded");
                delay=160;screen=Make(0);int calls=invocations;
                var slow=ui.ProofScan(area);Until(()=>invocations>calls);window++;Pump(245);
                Check(ui.Layer.Face.Data==null && slow.IsCompleted && !slow.IsFaulted,"foreground change noticed before first paint");
                ui.Stop();Pump(170);
                Check(resumes==1 && !ui.Layer.IsVisible && !ui.On,"stop dismisses window, cancels pending restart");
                if(!Package.Preview)throw new Exception("Create preview.tag in the isolated test directory");
                screen=Make(2);delay=100;
                var a=ui.ProofScan(area);Until(()=>!ui.Busy && Has("第2页"));
                ui.UseTranslation(true);
                Until(()=>Directory.Exists("译文截图") && Directory.GetFiles("译文截图","*.png").Length==1);
                Pump(130);
                Check(new FileInfo(Directory.GetFiles("译文截图","*.png")[0]).Length>50,"command saves PNG in local preview folder");
                ui.UseTranslation(false);
                Until(()=>Application.Current.Windows.OfType<TextPick>().Any(w=>w.IsVisible));
                var picker=Application.Current.Windows.OfType<TextPick>().Single();
                Check(a.IsCompleted && !a.IsFaulted && picker.IsVisible,"frozen selection cancels only the live scan");
                window++;picker.Close();Pump(78);
                Check(ui.Layer.Face.Data==null && resumes==1,"leaving selection for another app clears previous page");
                Pump(220);Check(resumes==2,"single delayed refresh after leaving picker");
                ui.Stop();
                log.WriteLine("PASS "+passes+" checks, synthetic frames, no desktop read");
            }
        }
        [STAThread] static int Main(){
            using(log=new StreamWriter("checks.txt",false,System.Text.Encoding.UTF8){AutoFlush=true}){
                try{Test();return 0;}catch(Exception e){log.WriteLine(e);return 1;}
            }
        }
    }
}
