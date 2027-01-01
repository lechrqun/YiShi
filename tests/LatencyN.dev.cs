// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows;
using System.Windows.Threading;
namespace YiShi {
    internal sealed partial class LocalEngine {
        internal static string TimeMemory(){
            var m=Snapshot();
            return (m.available>>20)+"/"+(m.freePage>>20)+"/"+(CurrentModelLoaded?1:0);
        }
    }
    internal sealed partial class Listening {
        internal string ProofWarm(){
            Meter=(i,x)=>{};Status=msg=>{};
            engine.ReadyForVoice(from,to,true);
            return engine.Compute;
        }
        internal void ProofRun(){ProcessAudio();}
        internal void ProofInput(byte[] samples,Stopwatch clock,CancellationToken stop){
            lock(gate){reset[1]=true;silence[1]=0;aggregate[1].SetLength(0);}
            for(int i=0;i<samples.Length+96000&&!stop.IsCancellationRequested;i+=1024){
                var data=new byte[1024];
                if(i<samples.Length)Buffer.BlockCopy(samples,i,data,0,Math.Min(1024,samples.Length-i));
                int wait=(i+1024)/32-(int)clock.ElapsedMilliseconds;
                if(wait>0)Thread.Sleep(wait);
                Feed(1,data);
            }
        }
    }
    internal sealed partial class Studio {
        internal void TimeRoute(string samples,string target,int[] voices){
            var pair=CablePair.VoiceTestPair();
            RouteProbe=p=>p==pair;
            from=target;to=target=="zh"?"en":"zh";opt.VoiceAgreement=Wave.Policy;tab=1;ProofPage(1);
            listening=new Listening(from,to,true);route=pair;
            var live= listening;live.HoldDevices(true);
            Console.WriteLine("backend "+live.ProofWarm());
            var worker=Task.Run(()=>live.ProofRun());
            senderVoice=new LocalEngine{TalkSender=true};
            foreach(int v in voices.Distinct()){
                int actor=CharacterIndex(target,v);
                senderVoice.PrepareVoice(target,actor<0?v%2:actor,actor>=0,Wave.Policy);
            }
            var list=Directory.GetFiles(samples,to+"-*.raw").OrderBy(x=>x).ToArray();
            if(list.Length==0)throw new Exception("no test clips");
            foreach(var v in voices)foreach(string file in list){
                if(target=="en")opt.CallVoice=v;else if(target=="zh")opt.CallMandarin=v;else opt.CallOther=v;
                var raw=File.ReadAllBytes(file);
                var last=LatencyN.Edge(raw,16000,true);
                var clock=new Stopwatch();long commit=-1,vad=-1,req=-1,synth=-1,render=-1,leading=-1,prepare=-1;
                int sent=sentLines;string result="";
                TimingProbe=stage=>{
                    if(stage=="request")req=clock.ElapsedMilliseconds;
                    if(stage=="synth")synth=clock.ElapsedMilliseconds;
                    if(stage=="stage")prepare=clock.ElapsedMilliseconds;
                };
                PlaybackProbe=(id,clip,cancel)=>{
                    if(id!="fixture-send")throw new Exception("bad route");
                    if(render>=0)return;
                    render=clock.ElapsedMilliseconds;
                    leading=LatencyN.Edge(clip.Pcm,clip.Rate,false);
                };
                live.Text=item=>{
                    Post(delegate{
                        if(!item.partial){
                            if(commit>=0)throw new Exception("unexpected duplicate");
                            commit=clock.ElapsedMilliseconds;vad=item.endMs;
                            result=item.heard+" -> "+item.translated;
                        }
                        ShowCaption(item);
                    });
                };
                string before=LocalEngine.TimeMemory();
                var source=new CancellationTokenSource();
                clock.Start();var feed=Task.Run(()=>live.ProofInput(raw,clock,source.Token));
                LatencyN.Pump(()=>sending==null && (sentLines>sent||clock.ElapsedMilliseconds>raw.Length/32+12000));
                source.Cancel();feed.Wait();source.Dispose();
                if(worker.IsFaulted)throw worker.Exception;
                if(leading<0||render<0||synth<0||commit<0||sentLines!=sent+1||String.IsNullOrWhiteSpace(result))throw new Exception("pipeline "+result+" "+sentLines+" "+commit+" "+req+" "+render);
                Console.WriteLine("clip="+Path.GetFileNameWithoutExtension(file)+" out="+target+" voice="+v+" last="+last+" vad="+vad+" toFinal="+(commit-last)+" stage="+(prepare<0?-1:prepare-last)+" request="+(req-last)+" ready="+(synth-last)+" send="+(render-last)+" lead="+leading+" audible="+(render-last+leading)+" freeCommitCast="+before+"->"+LocalEngine.TimeMemory()+" result="+result);
                TimingProbe=null;
            }
            Disarm(false);StopLive(false);live.Dispose();worker.Wait(3000);
        }
    }
    internal static class LatencyN {
        internal static int Edge(byte[] data,int rate,bool last){
            int step=rate/200,n=data.Length/2/step;
            for(int i=0;i<n;i++){
                int k=last?n-1-i:i;
                double power=0;
                for(int j=k*step;j<(k+1)*step;j++){
                    int x=BitConverter.ToInt16(data,j*2);power+=(double)x*x;
                }
                if(power>=128.0*128*step)return (k+(last?1:0))*step*1000/rate;
            }
            throw new Exception("silence");
        }
        internal static void Pump(Func<bool> done){
            var watch=Stopwatch.StartNew();
            while(!done()){
                if(watch.Elapsed.TotalSeconds>60)throw new TimeoutException();
                var f=new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>f.Continue=false));
                Dispatcher.PushFrame(f);Thread.Sleep(1);
            }
        }
        [STAThread] public static int Main(string[] args){
            try{
                if(!File.Exists("preview.tag")||args.Length<5||!Directory.Exists(args[0]))throw new Exception("isolated preview");
                Locations.PointTo(AppDomain.CurrentDomain.BaseDirectory,args[0]);
                CudaKit.Disabled=args[1]=="cpu";if(!CudaKit.Disabled)CudaKit.Fixture=args[1];
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                if(args[4]=="create"){
                    if(Path.GetFullPath(args[2])!=Path.GetFullPath("samples"))throw new ArgumentException();
                    Directory.CreateDirectory("samples");
                    using(var generator=new LocalEngine()){
                        var cn=new[]{"你好，明天我们在车站见面，请带好车票。","你能听到我的声音吗？","可以帮我把会议改到明天上午吗？","火车还有十分钟就要开了。"};
                        for(int i=1;i<cn.Length;i++)
                            File.WriteAllBytes("samples/zh-"+i+".raw",SoundProof.Resample(generator.Say(cn[i],"zh",i%2,1.0,"",false,true)));
                    }
                    return 0;
                }
                var room=new Studio(new Options{GuideSeen=true,Source="en",Target="zh",ToolsTheme="light",VoiceSpeed=1});
                room.TimeRoute(args[2],args[3],args.Skip(4).Select(s=>Int32.Parse(s)).ToArray());
                room.Close();Console.WriteLine("PASS simulated dispatch, no device opened");
                return 0;
            }catch(Exception e){Console.WriteLine(e);return 1;}
        }
    }
}
