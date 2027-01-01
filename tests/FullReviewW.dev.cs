// SPDX-License-Identifier: GPL-3.0-only
#if DEV
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Diagnostics;
using System.Text.RegularExpressions;
namespace YiShi{
    internal sealed partial class Controller {
        // No Start(), native shortcuts, edit hooks, timers or clipboard access.
        internal Controller(Options o,bool offscreen){
            if(!offscreen||!CoreSound.OfflineDemo)throw new Exception("test mode required");
            Opt=o;dispatcher=Dispatcher.CurrentDispatcher;Wand=new Wand();Menu=new Palette(Wand,Opt);
            // Unarmed instances required for Sync when testing an actual choice.
            Dock=new EdgeDock(Wand,Opt,()=>true);Writer=new WriteMode(After);
        }
    }
    internal sealed partial class DeskPanel {
        void WaitQ(){
            var sw=Stopwatch.StartNew();
            while(quickTask!=null&&sw.ElapsedMilliseconds<90000){
                var frame=new DispatcherFrame();
                Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{frame.Continue=false;}));
                Dispatcher.PushFrame(frame);Thread.Sleep(4);
            }
            if(quickTask!=null)throw new Exception("timeout");
        }
        internal void QuickW(){
            var check=(Action<bool,string>)ReviewW.Check;
            check(ReadyText&&Characters,"quick translator and speech installed");
            original.Text="The train leaves in ten minutes.";
            ReviewW.Shot("paste",this,618,605);
            translate.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));WaitQ();
            string answer=translated.Text;
            check(first=="en"&&answer.Contains("分钟")&&!answer.Contains("到站")&&Regex.IsMatch(answer,"出发|发车|开出|开车"),"quick translation "+answer);
            ReviewW.Shot("quick",this,618,605);
            int count=0;
            VoiceSink=w=>{check(w!=null&&w.Rate>=16000&&w.Pcm.Length>w.Rate/2&&w.Pcm.Any(p=>p!=0),"quick WAV rate "+w.Rate+" bytes "+w.Pcm.Length);count++;};
            sourceRead.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));WaitQ();
            read.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));WaitQ();
            read.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));WaitQ();
            check(count==3,"original, translation and cached replay");
            SwapQuick();check(first=="zh"&&original.Text==answer,"reverse original and translated text");
            original.Text="元旦快乐！";translate.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));WaitQ();
            Console.WriteLine("quick reply="+translated.Text);
            check(translated.Text.ToLowerInvariant().Contains("happy new year"),"quick Chinese to English");
            ReviewW.Shot("newyear",this,618,605);
            OptionsRow(true,true);ReviewW.Shot("voices",this,618,690);
            NextSample();check(!String.IsNullOrWhiteSpace(original.Text)&&translated.Text!="","next sample");Leave();
        }
    }
    internal sealed partial class Studio {
        internal void ChoicesW(){
            var devices=new[]{new AudioPort("默认",""),new AudioPort("通信","@communications"),
                new AudioPort("麦克风阵列 (电脑)","pc"),new AudioPort("耳机 (蓝牙)","ear")};
            var mic=new CallMicChoice(devices.ToList(),"ear","pc","pc");
            var prompt=Studio.CallMicPath(mic,"简体中文","通话应用","英语","CABLE Output","耳机");
            ReviewW.Shot("devices",StudioUI.B(prompt,StudioUI.Paper,16,16),462,270);
            ProofPage(1);OriginalDialog("通话应用",devices.Skip(2).ToArray(),delegate{});
            ShotW("returnvoice");HideChoices();Close();
        }
    }
    internal static class FullReviewW {
        [STAThread]public static int Main(string[] args){
            if(!File.Exists("isolated.flag")||!File.Exists("views/ticket-fast.png"))return 2;
            var a=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            var o=new Options{GuideSeen=true,ToolsTheme="light",HearFrom="en",HearTo="zh",ShotLocation=Path.GetFullPath("demo-gallery")};
            StudioUI.Configure("light");I18n.Start(o.InterfaceLanguage);
            int error=0;
            Action<string,Action> test=(id,action)=>{
                try{action();Console.WriteLine("PASS "+id);}
                catch(Exception x){Console.WriteLine("FAIL "+id+" "+x.GetBaseException().Message+" "+x.GetBaseException().StackTrace);error++;}
            };
            var owner=new Controller(o,true);
            test("quick and read",()=>new DeskPanel(owner,"quick").QuickW());
            test("gallery and restore",()=>{
                string root=ShotStore.Folder(o);Directory.CreateDirectory(root);
                if(!Locations.Same(root,Path.GetFullPath("demo-gallery")))throw new Exception("unscoped gallery");
                string file=Path.Combine(root,"一式-20270101-181500-005.png");
                if(!File.Exists(file))File.Copy("views/ticket-fast.png",file);
                var panel=new DeskPanel(owner,"gallery");
                ReviewW.Shot("gallery",panel,626,592);panel.Leave();
                var into=ShotStore.Change(root,file,false);
                ReviewW.Check(!File.Exists(file)&&File.Exists(into),"test image in recently deleted");
                var restored=ShotStore.Change(root,into,true);
                ReviewW.Check(File.Exists(restored)&&ExistingTrial.Digest(restored)==ExistingTrial.Digest("views/ticket-fast.png"),"restore image unchanged");
            });
            test("keyboard and help",()=>{
                var p=new DeskPanel(owner,"general","help");ReviewW.Shot("keys",p,620,612);p.Leave();
            });
            test("resource picker",()=>{
                var dl=new Downloads{Preferences=o};dl.Build();ReviewW.Shot("resources",dl,635,651);
                dl.Open(new System.Drawing.Rectangle(0,0,900,800),new[]{"ocr-en","lang-en"},null);
                ReviewW.Shot("packs",dl,635,651);
            });
            test("mic choices and restore dialog",()=>new Studio(o).ChoicesW());
            test("media roundtrip",()=>{
                var source=Path.GetFullPath("sample.mp4");var digest=ExistingTrial.Digest(source);
                var lines=SubtitleFiles.Read(Path.GetFullPath("demo.srt"));
                string dir=Path.GetFullPath("copies-"+Guid.NewGuid().ToString("N").Substring(0,6));Directory.CreateDirectory(dir);
                foreach(var kind in new[]{FilmCopy.YiSub,FilmCopy.Srt,FilmCopy.Vtt,FilmCopy.Movie}){
                    var file=Path.Combine(dir,"sample."+(kind==FilmCopy.Movie?"mp4":kind.ToString().ToLowerInvariant()));
                    Studio.RenderCopy(kind,source,file,lines,true,CancellationToken.None,x=>{});
                    var found=kind==FilmCopy.Movie?FilmContainer.Track(file):SubtitleFiles.Read(file);
                    ReviewW.Check(found.Count==lines.Count&&found[0].heard==lines[0].heard&&found[0].translated==lines[0].translated&&found[1].startMs==2800,kind+" bilingual timing");
                    bool refused=false;
                    try{Studio.RenderCopy(kind,source,file,lines,true,CancellationToken.None,x=>{});}catch(IOException){refused=true;}
                    ReviewW.Check(refused,kind+" refuses overwrite");
                }
                ReviewW.Check(digest==ExistingTrial.Digest(source),"original video unchanged");
            });
            Console.WriteLine("failures="+error);return error==0?0:1;
        }
    }
}
#endif
