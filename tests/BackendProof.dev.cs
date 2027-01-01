// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
namespace YiShi {
    internal static class BackendProof {
        static int count;
        static void Verify(bool ok,string label){
            if(!ok)throw new Exception(label+" / "+LocalEngine.DeviceLabel);
            count++;Console.WriteLine("ok "+label);
        }
        static string Hash(Wave w){
            using(var hash=System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(hash.ComputeHash(w.Pcm)).Replace("-","").ToLowerInvariant();
        }
        static void Memory(string kind){
            using(var p=Process.GetProcessById(LocalEngine.SharedProbe))
                Console.WriteLine(kind+" working "+(p.WorkingSet64>>20)+" peak "+(p.PeakWorkingSet64>>20)+" private "+(p.PrivateMemorySize64>>20)+" MiB");
        }
        static Wave Speak(LocalEngine e,string text){return e.Say(text,"zh",1,1,"",true);}
        [STAThread] public static int Main(string[] args){
            try{
                if(!File.Exists("preview.tag")||args.Length!=1||!Directory.Exists(args[0]))throw new Exception("isolated resources required");
                Locations.PointTo(AppDomain.CurrentDomain.BaseDirectory,args[0]);
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                Verify(ResourceStore.Has("voice-zh-plus"),"resources recognized");
                Verify(LocalEngine.SelectMode(false,4096,4096)=="auto","normal");
                Verify(LocalEngine.SelectMode(false,2400,4096)=="gpu-only","limited memory");
                Verify(LocalEngine.SelectMode(true,4096,4096)=="cpu","cpu override");
                Verify(LocalEngine.SelectMode(true,2250,4096)=="demo","protect low RAM");
                Verify(LocalEngine.SelectMode(false,9000,2048)=="demo","protect commit");
                Verify(LocalEngine.SelectMode(false,2100,2600)=="gpu-only"&&LocalEngine.SelectMode(true,2100,2600)=="demo","tight commit only accepts a dedicated GPU");
                Verify(LocalEngine.SelectMode(false,1200,8192)=="demo","protect physical memory");
                Directory.CreateDirectory("tests");
                using(var a=new LocalEngine())using(var b=new LocalEngine()){
                    const string sample="我能换辆更早的火车吗？";
                    var x=Speak(a,sample);
                    int pid=LocalEngine.SharedProbe;
                    Verify(pid>0 && x.Pcm.Length>12000,"first model "+LocalEngine.DeviceLabel);
                    var second=Speak(b,sample);
                    Verify(pid==LocalEngine.SharedProbe && Hash(x)==Hash(second),"one model across readers");
                    a.Dispose();
                    Verify(pid==LocalEngine.SharedProbe,"unrelated disposal safe");
                    Memory("auto");
                    var opt=new Options{GuideSeen=true,Motion="off",HolidayMusic=false,MandarinReading=1,ToolsTheme="light"};
                    using(var ui=new Controller(opt)){
                        var set=new DeskPanel(ui,"general");
                        StudioProof.Save("speed",set,552,696);
                    }
                    LocalEngine.ReleaseCharacters();
                    Verify(LocalEngine.SharedProbe==0,"manual release");
                    LocalEngine.SetProcessor(true);
                    var y=Speak(b,sample);
                    Verify(LocalEngine.DeviceLabel=="CPU","forced CPU");
                    Verify(Hash(y).StartsWith("7f1287e9"),"original CPU waveform");
                    Memory("cpu");
                    LocalEngine.SetProcessor(false);
                    Verify(LocalEngine.SharedProbe==0,"processor change releases idle model");
                    string p=Path.GetFullPath("yishi-vulkan.dll");
                    if(File.Exists(p)){
                        string off=p+".off";
                        if(File.Exists(off))throw new Exception("incomplete test");
                        File.Move(p,off);
                        try{
                            var z=Speak(b,sample);
                            Verify(LocalEngine.DeviceLabel=="CPU" && Hash(y)==Hash(z),"no Vulkan file falls back to same CPU model");
                        }finally{LocalEngine.ReleaseCharacters();File.Move(off,p);}
                    }
                    var final=Speak(b,sample);
                    Verify(LocalEngine.SharedProbe>0 && final.Pcm.Length>12000,"warm after release");
                    var t=Stopwatch.StartNew();
                    while(LocalEngine.SharedProbe!=0 && t.Elapsed.TotalSeconds<54)Thread.Sleep(200);
                    Verify(LocalEngine.SharedProbe==0,"idle worker closed after "+t.ElapsedMilliseconds+" ms");
                }
                Console.WriteLine("PASS "+count);return 0;
            }catch(Exception ex){Console.WriteLine(ex);return 1;}
            finally{LocalEngine.ReleaseCharacters();}
        }
    }
}
