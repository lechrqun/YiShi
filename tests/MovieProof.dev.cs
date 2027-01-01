// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading.Tasks;
using System.Windows.Threading;
using Box=System.Drawing.Rectangle;
using Forms=System.Windows.Forms;

namespace YiShi {
    internal sealed class SampleBand:FrameworkElement {
        internal string Text;
        internal int Offset;
        internal static void Paint(DrawingContext d,string sentence,int w,int h,int off){
            d.DrawRectangle(Ink.Fade(.247,"0C1721","253542","36434B","151C2B"),null,new Rect(0,0,w,h));
            for(int i=0;i<5;i++)d.DrawEllipse(Ink.B("17226981"),null,new Point(w*.183*i+off,-28),136,99+i*5.77);
            if(sentence!=""){
                Ink.Center(d,sentence,w*.5,h*.52+2,h*.295,"071117",true,1);
                Ink.Center(d,sentence,w*.5,h*.52,h*.295,off==0?"FFFEFC":"FFF0B0",true,1);
            }
        }
        protected override void OnRender(DrawingContext d){Paint(d,Text,Win.Px(ActualWidth),Win.Px(ActualHeight),Offset);}
        internal static Frame FrameOf(string text,int offset){
            const int w=926,h=108;
            var v=new DrawingVisual();
            using(var d=v.RenderOpen())Paint(d,text,w,h,offset);
            var target=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            target.Render(v);var bytes=new byte[w*h*4];target.CopyPixels(bytes,w*4,0);
            return new Frame(new Box(-1123,77,w,h),bytes);
        }
    }
    internal static class MovieProof {
        static int failures;
        static void Check(bool test,string label){
            if(!test)failures++;Console.WriteLine((test?"PASS ":"FAIL ")+label);
        }
        static void Samples(){
            using(var engine=new LocalEngine()){
                int i=0;
                foreach(string t in new[]{"Could you tell me how to get to the train station?",
                        "Let's meet at the coffee shop tomorrow morning.","Would you mind speaking a little more slowly?",
                        "I will call you back tomorrow.","How are you feeling today?"}){
                    var frame=SampleBand.FrameOf(t,(i++%2)*103);
                    var rows=engine.Read(frame,"en",true);
                    var line=MovieText.Sentence(frame,rows,"en",EditMap.Empty);
                    string normalized=new string(line.ToLowerInvariant().Where(Char.IsLetter).ToArray());
                    string expected=new string(t.ToLowerInvariant().Where(Char.IsLetter).ToArray());
                    Check(normalized==expected && !String.IsNullOrWhiteSpace(engine.Draft(line,"en","zh")),line);
                    var next=new EditMap(new[]{frame.Area},new[]{frame.Area},Box.Empty);
                    Check(MovieText.Sentence(frame,rows,"en",next)=="","Editor re-check before subtitle");
                }
                var blank=SampleBand.FrameOf("",12);
                Check(MovieText.Sentence(blank,engine.Read(blank,"en",true),"en",EditMap.Empty)=="","Silent frame");
            }
        }
        static async Task Wait(Func<bool> ready){
            var watch=Stopwatch.StartNew();
            while(!ready() && watch.ElapsedMilliseconds<5900)await Task.Delay(40);
        }
        static async Task Run(Application app){
            Window fixture=null;MovieText engine=null;Captions subtitles=null;
            try{
                var screen=Forms.Screen.PrimaryScreen.Bounds;
                var keep=Win.GetForegroundWindow();
                var band=new SampleBand{Text="Could you tell me how to get to the train station?"};
                var w=Math.Min(1070,screen.Width-80);var h=Math.Min(119,w/9);
                var box=new Box(screen.Left+(screen.Width-w)/2,screen.Top+(int)(screen.Height*.42),w,h);
                fixture=new Window{Content=band,Topmost=true,ShowInTaskbar=false,ResizeMode=ResizeMode.NoResize,
                    ShowActivated=false,Title="YiShi · Movie test",WindowStyle=WindowStyle.None};
                var hwnd=new WindowInteropHelper(fixture).EnsureHandle();
                Win.Configure(hwnd,false,false);fixture.Show();Win.SetWindowPos(hwnd,Win.TopMost,box.X,box.Y,w,h,Win.NoAct);
                await Task.Delay(130);
                if(Win.WindowFromPoint(Win.Center(box))!=hwnd)throw new InvalidOperationException("Fixture unavailable");
                int count=0;string previous="",error="";
                subtitles=new Captions();subtitles.Begin(screen,box);
                engine=new MovieText(box,"en","zh");
                engine.Text=item=>app.Dispatcher.BeginInvoke(new Action(delegate{
                    count++;previous=item.heard.ToLowerInvariant();Console.WriteLine(previous+" => "+item.translated);
                    if(item.heard=="")subtitles.Clear();else subtitles.Set(item,true,1,0,true);
                }));
                engine.Error=s=>error=s;engine.Status=s=>Console.WriteLine(s);
                engine.Begin();
                await Wait(()=>count>=1 || error!="");
                Check(count==1 && previous.Contains("station") && subtitles.Standing,"Frame -> local OCR -> subtitles "+error);
                Check(subtitles.Excluded && subtitles.IsVisible && !subtitles.Bounds.IntersectsWith(box) &&
                    Win.WindowFromPoint(Win.Center(subtitles.Bounds))!=subtitles.Hwnd && Win.GetForegroundWindow()==keep,
                    "Caption is click-through, independent of video and retains focus");
                await Task.Delay(376);Check(count==1,"Stable subtitles are deduplicated");
                band.Offset=172;band.Text="I will call you back tomorrow.";band.InvalidateVisual();
                await Wait(()=>count==2 || error!="");
                Check(count==2 && previous.Contains("tomorrow"),"Yellow captions update on the next sentence");
                band.Text="";band.InvalidateVisual();
                await Wait(()=>count>=3 || error!="");
                Check(count==3 && !subtitles.Standing,"Blank frame clears old captions");
                engine.Dispose();engine=null;
                band.Text="Before the next film.";band.InvalidateVisual();
                await Task.Delay(424);Check(count==3,"Stop discards later frames");
            }catch(Exception ex){Console.WriteLine(ex);failures++;}
            finally{
                if(engine!=null)engine.Dispose();if(subtitles!=null)subtitles.Close();
                if(fixture!=null)fixture.Close();app.Shutdown(failures);
            }
        }
        [STAThread]static int Main(string[] args){
            Console.OutputEncoding=System.Text.Encoding.UTF8;
            if(!args.Contains("--live")){Samples();return failures;}
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            app.Dispatcher.BeginInvoke(new Action(async delegate{await Run(app);}));
            return app.Run();
        }
    }
}
