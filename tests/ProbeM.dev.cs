// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace YiShi {
    internal static class ProbeM {
        static void Require(bool ok,string what){if(!ok)throw new Exception(what);Console.WriteLine("ok "+what);}
        static void MainCheck(string[] a){
            string test=AppDomain.CurrentDomain.BaseDirectory;
            if(!File.Exists(Path.Combine(test,"preview.tag")))throw new Exception("requires isolated trial");
            Locations.PointTo(test,a[0]);
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            Directory.CreateDirectory("tests");
            string folder=Path.GetFullPath("模拟用户\\一式资源\\1.0.0");
            Directory.CreateDirectory(folder);ResourceStore.Home=folder;
            string home=Path.GetFullPath("模拟用户\\一式");
            Directory.CreateDirectory(home);
            var tiny=LocalEngine.Plan(2,4096,940,1540);
            var mobile=LocalEngine.Plan(4,8192,2500,5300);
            var big=LocalEngine.Plan(16,16384,5670,8420);
            Require(tiny.Lean&&tiny.Threads==1&&!tiny.UseCuda&&tiny.QuietSeconds==4,"2 threads 4 GB low memory");
            Require(mobile.Lean&&mobile.Threads==2&&mobile.QuietSeconds==12,"4 threads 8 GB");
            Require(!big.Lean && big.Threads==5 && big.UseCuda,"16 threads 16 GB");
            Require(!LocalEngine.Plan(16,32768,7200,1800).UseCuda,"commit pressure");
            Require(!CudaKit.Discover(new List<string>{home},CancellationToken.None,x=>{}),"missing -> no download");
            string fake=Path.Combine(home,CudaKit.Prefix+".zip");File.WriteAllText(fake,"invalid");
            Require(!CudaKit.Discover(new List<string>{home},CancellationToken.None,x=>{}),"bad package rejected");
            string origin=Path.Combine(a[1],"YiShi");
            var paths=CudaKit.Candidates(origin,home,folder,"",false);
            Require(paths.Any(d=>File.Exists(Path.Combine(d,CudaKit.Prefix+".zip"))&&d!=home),"sibling release library found");
            CudaKit.Disabled=true;CudaKit.Detect(null);Require(!CudaKit.Checking&&!CudaKit.Ready,"explicit off honored");
            CudaKit.Disabled=false;
            if(a[3]=="external"){
                paths.Insert(0,a[2]);
                Require(CudaKit.Discover(paths,CancellationToken.None,x=>{}),"external library");
                Require(CudaKit.Linked && CudaKit.Folder==a[2]&&CudaKit.InstalledBytes==0&&!Directory.Exists(CudaKit.Owned),"valid DLLs used in place");
            }else{
                if(a[3]=="prior"){
                    File.WriteAllText(Path.Combine(home,"preview.origin"),origin);
                    File.WriteAllText("preview.origin",Path.Combine(home,"YiShi"));
                    CudaKit.PreviousOrigin(home,test);
                    Require(File.ReadAllText("preview.runtime")==origin,"upgrade retains previous library origin");
                }else File.WriteAllText("preview.origin",origin);
                var signal=new ManualResetEventSlim();
                CudaKit.Detect(signal.Set);
                Require(signal.Wait(90000),"auto detection completed");
                Require(CudaKit.Ready && CudaKit.Managed && !CudaKit.Linked,"local ZIP automatically enabled");
                var file=Path.Combine(CudaKit.Owned,"cublas64_12.dll");
                var ts=File.GetLastWriteTimeUtc(file);
                Require(CudaKit.Discover(new List<string>(),CancellationToken.None,x=>{})&&File.GetLastWriteTimeUtc(file)==ts,"repeat open skips extraction");
            }
            Require(!Directory.Exists(Path.Combine(folder,".resume")),"zero downloads");
            var page=new Downloads{Preferences=new Options()};
            page.Build();StudioProof.Save("detect",page,544,566);
            app.Shutdown();
        }
        [STAThread]public static int Main(string[] args){
            try{MainCheck(args);return 0;}catch(Exception e){Console.WriteLine(e);return 1;}
        }
    }
}
