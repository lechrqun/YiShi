// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
namespace YiShi {
    internal sealed partial class Studio{
        sealed class TrialTap:IDisposable {
            internal volatile bool Done;
            public void Dispose(){Done=true;}
        }
        static IEnumerable<T> WalkPreview<T>(DependencyObject node) where T:DependencyObject{
            if(node is T)yield return (T)node;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
                foreach(var item in WalkPreview<T>(VisualTreeHelper.GetChild(node,i)))yield return item;
        }
        static void ProveU(bool test,string item){
            if(!test)throw new Exception(item);
            Console.WriteLine("PASS "+item);
        }
        static void PumpPreview(Func<bool> ready,int timeout=3000){
            var clock=System.Diagnostics.Stopwatch.StartNew();
            while(!ready()&&clock.ElapsedMilliseconds<timeout){
                DispatcherFrame frame=new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>frame.Continue=false));
                Dispatcher.PushFrame(frame);Thread.Sleep(5);
            }
            ProveU(ready(),"task completed");
        }
        internal void PreviewProof(string theme){
            int play=0,tests=0,voices=0,applied=0,recorded=0,pick=-1;
            byte[] lastPcm=null,lastOutput=null;
            Action<byte[]> push=null;
            TrialTap t=null;
            FakeInput=(packet,fail)=>{recorded++;push=packet;return t=new TrialTap();};
            FakeListen=(data,mine,theirs)=>{
                tests++;lastPcm=data;
                return new[]{new SpokenLine{heard="1234",translated="one two three four",From=mine,To=theirs,Side=1}};
            };
            FakeVoice=(s,language,id,speed)=>{
                if(language!="en" || speed!=opt.VoiceSpeed || String.IsNullOrWhiteSpace(s))throw new Exception("different synth config");
                pick=id;voices++;return new Wave(Enumerable.Repeat((byte)15,16000).ToArray(),16000);
            };
            FakeOutput=(w,cancel)=>{lastOutput=w.Pcm;Interlocked.Increment(ref play);};
            SaveOptions=()=>applied++;
            ProofPage(1);StudioProof.Layout(Proof,528,672);
            Func<string,Button> find=label=>{
                StudioProof.Layout(Proof,528,672);
                return WalkPreview<Button>(HasDialog?modal:Proof).First(btn=>
                    (btn.Content as string)==label || AutomationProperties.GetName(btn)==label);};
            Action<string> press=label=>{
                Button b=find(label);
                if(!b.IsEnabled)throw new Exception(label+" disabled");
                b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));};
            Func<string,bool> visible=piece=>WalkPreview<TextBlock>(modal).Any(b=>b.Text.Contains(piece));
            press("模拟通话");StudioProof.Layout(Proof,528,672);
            ProveU(play==0&&recorded==0 && visible("能听清") && visible("hear my voice clearly") && !find("用这个音色").IsEnabled,"no automatic recording or playback");
            ProveU(VoiceList("en").All(id=>find(VoiceName("en",id)).ActualWidth>65),"all eight voices visible");
            StudioProof.Save("rehearsal-"+theme,Proof,528,566);
            press("试听示例");PumpPreview(()=>find("用这个音色").IsEnabled);
            ProveU(pick==0&&recorded==0&&play==1&&lastOutput.All(b=>b==0),"quick voice locally, no mic, PCM cleared");
            press(VoiceName("en",3));press("试说一句");
            ProveU(recorded==1&&play==1,"only explicit microphone action starts the tap");
            push(Enumerable.Repeat((byte)15,32000).ToArray());
            press("说完了");PumpPreview(()=>find("用这个音色").IsEnabled);
            ProveU(t.Done&&tests==1&&play==2&&voices==2&&pick==3&&lastPcm.All(b=>b==0)&&lastOutput.All(b=>b==0),"actor voice, tap stopped, input and output cleared");
            ProveU(visible("1234")&&visible("one two three four")&&opt.CallVoice==0,"digits and English words before committing");
            StudioProof.Save("rehearsal-"+theme+"-digits",Proof,528,672);
            press("用这个音色");
            ProveU(!HasDialog&&opt.CallVoice==3&&applied==1&&route==null&&!Live&&calls.Count==0&&appLease==null,"accept only stores the voice");
            press("模拟通话");press("试说一句");push(new byte[5000]);press("说完了");
            ProveU(t.Done&&tests==1&&play==2&&visible("静音"),"silent mic feedback, no send");
            FakeListen=(data,a,b)=>new[]{new SpokenLine{heard="1234",translated="1234",From=a,To=b,Side=1}};
            press("试说一句");push(Enumerable.Repeat((byte)1,9000).ToArray());press("说完了");
            PumpPreview(()=>visible("保留原文"));
            ProveU(play==2 && !find("用这个音色").IsEnabled,"echo rejected by send gate");
            press("换回示例");FakeVoice=(s,l,v,r)=>{throw new OutOfMemoryException();};press("试听示例");
            PumpPreview(()=>visible("显存不足"));ProveU(play==2,"synthesis failure does not play a substitute");
            press("试说一句");EscapeStudio();push(new byte[3600]);
            ProveU(t.Done&&!HasDialog&&rehearsal==null,"escape stops recording and rejects late packets");
            press("模拟通话");press("试说一句");PauseForResources();
            ProveU(t.Done&&!HasDialog&&rehearsal==null,"changing page stops recording");
            if(theme=="light"){
                press("模拟通话");press("试说一句");
                var packet=Enumerable.Repeat((byte)12,1024).ToArray();push(packet);
                ProveU(packet.All(b=>b==0),"raw packet erased after copy");
                var watch=System.Diagnostics.Stopwatch.StartNew();
                while(!t.Done && watch.ElapsedMilliseconds<9350)Thread.Sleep(25);
                ProveU(t.Done && watch.ElapsedMilliseconds>=7500,"8s recorder stop while UI blocked ("+watch.ElapsedMilliseconds+" ms)");
                var late=Enumerable.Repeat((byte)17,1024).ToArray();push(late);
                ProveU(late.All(b=>b==0),"late packets erased and ignored");
                EscapeStudio();
            }
            FakeVoice=(s,l,v,r)=>new Wave(Enumerable.Repeat((byte)15,8000).ToArray(),16000);
            var started=new ManualResetEventSlim(false);var cancelled=new ManualResetEventSlim(false);
            FakeOutput=(w,token)=>{started.Set();if(token.WaitHandle.WaitOne(2000))cancelled.Set();};
            press("模拟通话");press("试听示例");PumpPreview(()=>started.IsSet);EscapeStudio();PumpPreview(()=>cancelled.IsSet);
            ProveU(!HasDialog&&rehearsal==null&&!Live&&calls.Count==0&&appLease==null&&route==null,"cancel during local output, no call state changed");
        }
    }
    internal static class CallPreviewU {
        [STAThread]static int Main(string[] args){
            try{
                if(args.Length!=1||!File.Exists("preview.tag"))throw new Exception("isolated run only");
                Locations.PointTo(AppDomain.CurrentDomain.BaseDirectory,args[0]);
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                Directory.CreateDirectory("tests");
                foreach(string theme in new[]{"light","dark"}){
                    var room=new Studio(new Options{Source="en",Target="zh",CallVoice=0,ToolsTheme=theme});
                    room.PreviewProof(theme);room.Close();
                }
                return 0;
            }catch(Exception e){Console.WriteLine(e);return 1;}
        }
    }
}
