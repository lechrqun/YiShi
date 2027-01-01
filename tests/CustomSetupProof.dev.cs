// SPDX-License-Identifier: GPL-3.0-only
// Run with a fresh private fixture. Never launches a user app or changes login settings.
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
namespace YiShi {
    internal static class CustomSetupProof {
        static TextWriter log;
        static void Check(bool value,string what) {
            if(!value)throw new InvalidOperationException(what);
            log.WriteLine("PASS "+what); log.Flush();
        }
        static void Fail(Action op,string what) {
            try {op();}catch(ArgumentException){Check(true,what);return;}
            throw new InvalidOperationException(what);
        }
        [STAThread]static int Main(string[] args){
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
            if(!Package.Preview || !File.Exists("setup-check.tag") || !File.Exists("preview.origin"))return 7;
            string root=Path.GetFullPath(@"..\私有安装 "+new DirectoryInfo(Environment.CurrentDirectory).Name);
            if(Directory.Exists(root))return 8;
            using(log=new StreamWriter("checks.txt",false,Encoding.UTF8)){
                try{
                    string app=Path.Combine(root,"应用 目录");
                    string data=Locations.Under(Path.Combine(root,"语言与模型"));
                    Check(File.Exists(Path.Combine(SetupFlow.Origin,"一式.exe")) && Directory.Exists(ResourceStore.PreviewSource),"read-only preview payload and offline ZIP source");
                    Fail(()=>SetupFlow.Validate(app,Locations.Under(app)),"nested path refused");
                    Fail(()=>SetupFlow.Validate(Path.Combine(data,"应用"),data),"overlap refused");
                    SetupFlow.CopyShell(SetupFlow.Origin,app,data);
                    Check(File.Exists(Path.Combine(app,"一式.exe")) && File.Exists(Path.Combine(app,"preview.origin")),"software installed to custom path");
                    Check(!Directory.EnumerateFiles(app,"*.zip",SearchOption.AllDirectories).Any() && !Directory.Exists(Path.Combine(app,"engine")),"no ZIP or inference engine embedded");
                    Fail(()=>SetupFlow.Validate(app,data),"existing software kept");
                    Action<string,double> none=(s,f)=>{throw new InvalidOperationException("unexpected copy: "+s);};
                    SetupFlow.InstallResources(0,data,CancellationToken.None,none);
                    Check(ResourceStore.InstalledCount==0,"no downloads for software only");
                    var cts=new CancellationTokenSource();
                    bool cancelled=false;
                    try{SetupFlow.InstallResources(2,data,cts.Token,(s,f)=>{if(f>0)cts.Cancel();});}catch(OperationCanceledException){cancelled=true;}
                    Check(cancelled,"full installation cancellation");
                    SetupFlow.InstallResources(1,data,CancellationToken.None,(s,f)=>{});
                    Check(ResourceStore.InstalledCount==9 && ResourceStore.Starter.All(ResourceStore.Has),"resume light plan after cancellation");
                    var original=ResourceStore.Starter.ToDictionary(id=>id,id=>File.GetLastWriteTimeUtc(Path.Combine(data,id,".ready")));
                    double prev=-1;
                    SetupFlow.InstallResources(2,data,CancellationToken.None,(s,f)=>{
                        if(f<prev-1e-8 || f>1.000001)throw new InvalidDataException("progress "+prev+" to "+f);prev=f;
                    });
                    Check(prev>=.9999,"progress reaches 100 percent");
                    Check(original.All(kv=>File.GetLastWriteTimeUtc(Path.Combine(data,kv.Key,".ready"))==kv.Value),"reuse all nine installed parts");
                    Check(ResourceStore.InstalledCount==40 && ResourceStore.Packs.All(p=>ResourceStore.Has(p.Id)),"40 verified parts in custom destination");
                    ResourceStore.SelectForSetup(data);
                    Check(ResourceStore.InstalledCount==40,"reopened full installation");
                    SetupFlow.InstallResources(2,data,CancellationToken.None,none);
                    Check(ResourceStore.InstalledCount==40,"repeat full setup is a no-op");
                    return 0;
                }catch(Exception e){log.WriteLine(e);return 2;}
            }
        }
    }
}
