// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using System.Collections.Generic;
namespace YiShi {
    internal sealed partial class Downloads {
        internal void ProofCuda(){
            Build();
            StudioProof.Save("accelerator",this,544,566);
            AskCuda(null);StudioProof.Save("license",this,544,566);
        }
    }
    internal static class ComputeProof {
        static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);Console.WriteLine("OK "+msg);}
        static void Library(string path,bool network){
            string root=ResourceStore.Home;
            try{
                ResourceStore.Home=Path.GetFullPath("库测试\\1.0.0");
                Directory.CreateDirectory(ResourceStore.Home);
                CudaKit.Fixture=null;
                var choices=new Downloads{Preferences=new Options()};
                choices.ProofCuda();
                Check(!OnlineMedia.Allowed(new Uri(CudaKit.Url+"?bad=1"))&&OnlineMedia.Allowed(new Uri(CudaKit.Url)),"pinned URL");
                if(!CudaKit.Ready){
                    try{CudaKit.Install(Path.GetFullPath("preview.tag"),CancellationToken.None,t=>{});throw new Exception("accepted bad zip");}
                    catch(InvalidDataException){Check(!CudaKit.Ready,"bad archive rejected");}
                    if(network){
                        string folder=Path.Combine(ResourceStore.Home,".resume");
                        Directory.CreateDirectory(folder);
                        string temp=Path.Combine(folder,CudaKit.Zip.Hash.Substring(0,24)+".part");
                        File.Copy(path,temp,true);
                        using(var f=File.OpenWrite(temp))f.SetLength(CudaKit.Zip.Length-131072);
                    }
                    CudaKit.Install(network?null:path,CancellationToken.None,x=>{});
                    Check(CudaKit.Ready,(network?"official network resume":"import")+" and verified install");
                }
                CudaKit.Install("nonexistent.zip",CancellationToken.None,x=>{});
                Check(CudaKit.Ready,"no repeat download");
                choices.Build();StudioProof.Save("enabled",choices,544,566);
                CudaKit.Fixture=CudaKit.Folder;
            }finally{ResourceStore.Home=root;}
        }
        static void Bench(bool gpu){
            CudaKit.Disabled=!gpu;
            string name=gpu?"GPU":"CPU";
            Wave en,zh;
            using(var sp=new LocalEngine()){
                en=sp.Say("Please keep your ticket until the end of the journey. Our train leaves at seven tomorrow morning.","en",0,1,"");
                zh=sp.Say("你好，明天我们在车站见面，请带好车票。","zh",0,1,"");
                VoiceProofJ.Write("train",en);
            }
            var input=new[]{SoundProof.Resample(en),SoundProof.Resample(zh)};
            File.WriteAllBytes("en-test.raw",input[0]);File.WriteAllBytes("zh-test.raw",input[1]);
            using(var live=new LocalEngine()){
                var watch=Stopwatch.StartNew();
                live.ReadyForVoice("en","zh",true);
                Check(live.Compute==name+"/"+name,name+" dual warm "+watch.ElapsedMilliseconds+" ms "+live.Compute);
                for(int i=0;i<4;i++){
                    int j=i%2;
                    watch.Restart();
                    var r=live.Listen(input[j],j,j==0?"en":"zh",j==0?"zh":"en",true,true,false,false,false);
                    if(i==3)using(var p=Process.GetProcessById(live.ProbeId))
                        Console.WriteLine("worker MiB resident="+(p.WorkingSet64>>20)+" peak="+(p.PeakWorkingSet64>>20)+" private="+(p.PrivateMemorySize64>>20));
                    var lines=r.lines.Where(q=>!q.partial&&!String.IsNullOrWhiteSpace(q.translated)).ToArray();
                    Check(lines.Length>0&&live.Compute==name+"/"+name,name+" call "+j+" "+watch.ElapsedMilliseconds+" ms "+String.Join(" | ",lines.Select(q=>q.heard+" / "+q.translated)));
                }
            }
            using(var film=new MovieText(System.Drawing.Rectangle.Empty,"en","zh"){Enhanced=true})
            using(var done=new ManualResetEvent(false)){
                var watch=Stopwatch.StartNew();
                int count=0,progress=0;
                string error="";
                film.Error=s=>{error=s;done.Set();};
                film.BeginFile(Path.GetFullPath("train.wav"),(ms,n)=>progress=ms,lines=>{
                    count=lines.Count(l=>!String.IsNullOrWhiteSpace(l.translated));
                    Console.WriteLine(String.Join(" | ",lines.Select(q=>q.startMs+"-"+q.endMs+" "+q.heard+" / "+q.translated)));
                    done.Set();
                });
                Check(done.WaitOne(100000)&&count>0&&progress>0&&film.ComputeLabel==name,name+" enhanced film "+watch.ElapsedMilliseconds+" ms, "+count+" rows "+film.ComputeLabel+" "+error);
            }
        }
        [STAThread] public static int Main(string[] args){
            try{
                if(!File.Exists("preview.tag")||args.Length<2||!Directory.Exists(args[0]))throw new Exception("isolated preview required");
                Directory.CreateDirectory("tests");
                Locations.PointTo(AppDomain.CurrentDomain.BaseDirectory,args[0]);
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                Check(ResourceStore.Has("pair")&&ResourceStore.Has("listen")&&FilmHearing.Ready,"model set");
                if(args[1]=="cpu"){Bench(false);return 0;}
                if(args[1]=="compare"){
                    CudaKit.Fixture=args[2];Check(CudaKit.Ready,"GPU fixture");
                    Bench(false);Bench(true);
                    CudaKit.Fixture=Path.GetFullPath("missing");
                    using(var engine=new LocalEngine()){
                        engine.ReadyForVoice("en","zh",true);
                        Check(engine.Compute=="CPU/CPU","no library automatically uses CPU");
                    }
                    return 0;
                }
                if(args[1]=="view"){new Downloads{Preferences=new Options()}.ProofCuda();return 0;}
                if(args[1]=="gpu")CudaKit.Fixture=args[2];else Library(args[2],args[1]=="network");
                if(args[1]!="install")Bench(true);
                app.Shutdown();return 0;
            }catch(Exception e){Console.WriteLine(e);return 1;}
        }
    }
}
