// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace YiShi {
    internal sealed partial class Listening {
        internal Task SyntheticMovie(){
            engine.ReadyForVoice(from,to,both);
            return Task.Run(new Action(Work));
        }
    }
    internal sealed partial class Studio {
        internal void TestAutomatic(CablePair cable){
            tab=1;from="en";to="zh";DrawPage();
            StudioProof.Save("auto-before",Proof,W,H);
            AudioGuide();StudioProof.Save("auto-guide",Proof,W,H);HideChoices();
            listening=new Listening(from,to,true);
            bool available=true;
            RouteProbe=p=>available && p==cable;
            var issued=new List<string>();int canceled=0;
            PlaybackProbe=delegate(string id,Wave spoken,CancellationToken token){
                lock(issued)issued.Add(id);
                if(token.WaitHandle.WaitOne(3500)){Interlocked.Increment(ref canceled);token.ThrowIfCancellationRequested();}
            };
            var line=new SpokenLine{heard="我们明天见。",translated="See you tomorrow.",From=to,To=from,Side=1};
            string copied=null;CallCopySink=t=>copied=t;
            Submit(line);if(sending!=null || copied!=null)throw new Exception("sent before opt-in");
            copyMySpeech=true;
            line.partial=true;Submit(line);line.partial=false;
            line.Side=0;Submit(line);line.Side=1;
            line.Stale=true;Submit(line);line.Stale=false;
            if(copied!=null || sending!=null)throw new Exception("unsafe clipboard");
            Submit(line);if(copied!=line.translated || sending!=null)throw new Exception("missing text");
            Disarm(false);if(copyMySpeech)throw new Exception("clipboard still armed");
            Console.WriteLine("PASS local clipboard mode only for final, recent microphone translations after opt in");
            Arm(cable);
            if(route==null)throw new Exception("failed to arm test cable");
            StudioProof.Save("auto-on",Proof,W,H);
            line.partial=true;Submit(line);line.partial=false;
            line.Side=0;Submit(line);line.Side=1;
            line.translated=line.heard;Submit(line);
            line.translated="See 明天";Submit(line);
            if(sending!=null || outgoing.Count!=0)throw new Exception("accepted a partial, remote or source-language line");
            line.translated="See you tomorrow.";Submit(line);
            if(sending==null)throw new Exception("did not synthesize the approved translation");
            SpinUntil(()=>{lock(issued)return issued.Count>0;});
            if(issued[0]!=cable.Send.Id || listening.PausedForPlayback)throw new Exception("route/gate mismatch");
            Submit(line);available=false;
            SpinUntil(()=>route==null && canceled>0);
            if(issued.Count!=1 || outgoing.Count>0 || sending!=null)throw new Exception("leaked playback");
            StudioProof.Save("auto-stop",Proof,W,H);
            available=true;Submit(line);
            if(sending!=null)throw new Exception("unexpected auto-rearm");
            Close();
            Console.WriteLine("PASS explicit confirmation, source/partial/remote rejected, dedicated route, cancel in flight, clear queue, no fallback or rearm");
        }
    }
    internal static class RouteProof {
        sealed class Tap : IDisposable {
            internal int Count;
            public void Dispose(){Interlocked.Increment(ref Count);}
        }
        static volatile string microphone="headset";
        static volatile string speakers="speaker";
        static void WaitFor(Func<bool> done){
            var sw=Stopwatch.StartNew();while(!done() && sw.ElapsedMilliseconds<14000)Thread.Sleep(10);
            if(!done())throw new Exception("device transition timeout");
        }
        static void Devices(){
            var taps=new List<Tap>();
            using(var s=new Listening("en","zh",true)){
                s.ResolveDevice=(id,mic)=>id==""?(mic?microphone:speakers):id;
                s.OpenTap=delegate(string id,bool mic,Action<byte[]> packet,Action ready,Action<string> fail){
                    var tap=new Tap();taps.Add(tap);ready();return tap;
                };
                s.Status=message=>{};s.Changed=message=>{};s.Error=message=>Console.WriteLine(message);
                s.Begin("","");WaitFor(()=>s.Uses("speaker","headset"));
                microphone="usb";WaitFor(()=>s.Uses("speaker","usb"));
                if(taps[0].Count!=0 || taps[1].Count!=1)throw new Exception("wrong hardware reopened");
                speakers=null;WaitFor(()=>!s.Active);
                speakers="bt";WaitFor(()=>s.Uses("bt","usb"));
                s.Rebind(1,"fixed");WaitFor(()=>s.Uses("bt","fixed"));
                microphone="new";Thread.Sleep(680);
                if(!s.Uses("bt","fixed"))throw new Exception("pinned mic changed");
            }
            if(taps.Any(x=>x.Count!=1))throw new Exception("tap not disposed exactly once");
            Console.WriteLine("PASS hot-plug, default tracking, disconnect/recovery and fixed endpoint isolation using fake endpoints");
        }
        static CablePair Pair(){
            string adapter="VB-Audio Virtual Cable";
            var output=new AudioPort("CABLE Input","render",adapter,"CABLE Input");
            var input=new AudioPort("CABLE Output","capture",adapter,"CABLE Output");
            var listen=new List<AudioPort>{new AudioPort("Earphone","headset"),output};
            var mics=new List<AudioPort>{new AudioPort("USB","mic"),input};
            var pair=CablePair.Find(listen,mics).Single();
            Func<string,bool,string> defaults=(id,mic)=>mic?"mic":"headset";
            if(!pair.Available(listen,mics,"headset","mic",defaults) ||
               pair.Available(listen,mics,"render","mic",defaults) ||
               pair.Available(listen,mics,"headset","capture",defaults) ||
               pair.Available(listen,mics,"headset","mic",(id,mic)=>mic?"capture":"headset"))
                throw new Exception("default or shared output not rejected");
            mics.Add(new AudioPort("duplicate","extra",adapter,"CABLE Output"));
            if(CablePair.Find(listen,mics).Count>0)throw new Exception("ambiguous pair");
            mics.RemoveAt(2);mics.RemoveAt(1);
            if(pair.Available(listen,mics,"headset","mic",defaults))throw new Exception("missing record peer");
            mics.Add(new AudioPort("CABLE Output","fake"));
            if(CablePair.Find(listen,mics).Count>0)throw new Exception("matched by friendly name");
            Console.WriteLine("PASS unique adapter plus pins, display-name spoof and unsafe routes rejected");
            return pair;
        }
        static void Movie(){
            byte[] clip;
            using(var engine=new LocalEngine())clip=SoundProof.Resample(engine.Say("Could you tell me how to get to the train station?","en",0,1));
            using(var s=new Listening("en","zh",false)){
                var watch=new Stopwatch();long interim=-1,final=-1;
                s.Status=msg=>Console.WriteLine(msg);s.Error=msg=>Console.WriteLine(msg);s.Meter=(i,j)=>{};
                s.Text=delegate(SpokenLine line){
                    if(line.partial && line.translated!="" && interim<0)Interlocked.Exchange(ref interim,watch.ElapsedMilliseconds);
                    if(!line.partial && line.heard.ToLowerInvariant().Contains("station") && line.translated!="")Interlocked.Exchange(ref final,watch.ElapsedMilliseconds);
                };
                var worker=s.SyntheticMovie();watch.Start();
                for(int i=0;i<clip.Length+24000;i+=1024){
                    var data=new byte[1024];if(i<clip.Length)Buffer.BlockCopy(clip,i,data,0,Math.Min(1024,clip.Length-i));
                    int delay=(i+1024)/32-(int)watch.ElapsedMilliseconds;if(delay>0)Thread.Sleep(delay);
                    s.PacketIn(0,data);
                }
                WaitFor(()=>Interlocked.Read(ref final)>0);s.Dispose();worker.Wait(2000);
                if(interim<0 || interim>=clip.Length/32)throw new Exception("preview arrived too late");
                Console.WriteLine("PASS first bilingual preview {0} ms / audio length {1} ms / final {2} ms",interim,clip.Length/32,final);
            }
        }
        [STAThread]static int Main(){
            Console.OutputEncoding=Encoding.UTF8;
            System.IO.Directory.CreateDirectory("tests");
            Console.SetOut(new System.IO.StreamWriter(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"checks.txt"),false,Encoding.UTF8){AutoFlush=true});
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            try{
                var cable=Pair();Devices();Movie();
                new Studio(new Options{Source="en",Target="zh"}).TestAutomatic(cable);return 0;
            }catch(Exception ex){Console.WriteLine("FAIL "+ex);return 1;}
        }
    }
}
