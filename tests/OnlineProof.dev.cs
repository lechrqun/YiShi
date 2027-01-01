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
using System.Collections.Generic;
using System.IO.Compression;
using System.Security.Cryptography;
namespace YiShi {
    internal static partial class InPlaceProof {
        static void WaitResourceStage(Window window,bool art){
            var time=Stopwatch.StartNew();int last=-1,events=0;bool snap=false;
            do{
                Wait(300);
                if(!Tree<Button>(window).Any(b=>b.IsVisible&&Caption(b)=="取消下载"))break;
                int count=ResourceStore.Packs.Count(p=>ResourceStore.Has(p.Id));
                if(count!=last||time.Elapsed.TotalSeconds>events*30){
                    last=count;events=(int)(time.Elapsed.TotalSeconds/30)+1;
                    string desc=Tree<TextBlock>(window).Select(b=>b.Text).LastOrDefault(t=>t.Contains("%"));
                    log.WriteLine(DateTime.UtcNow.ToString("HH:mm:ss")+" UTC "+count+" checked. "+desc);
                    if(!snap&&desc!=null){Shot(art?"外观下载中":"共享下载中",window);snap=true;}
                }
            }while(time.Elapsed.TotalHours<3);
            Shot(art?"外观完成":"共享完成",window);
            var unmet=ResourceStore.Packs.Where(p=>p.IsArt==art&&!ResourceStore.Has(p.Id)).Select(p=>p.Id).ToArray();
            if(unmet.Length!=0)throw new Exception("unmet: "+String.Join(",",unmet)+" UI: "+
                String.Join(" / ",Tree<TextBlock>(window).Select(b=>b.Text).Reverse().Take(6)));
            Check(true,art?"all public visual packs installed":"all common resources installed");
        }
        static void NetCheckFiles(string original,string data){
            int files=0;long bytes=0;
            using(var hash=SHA256.Create()){
                foreach(var p in ResourceStore.Packs){
                    int seen=0;long decoded=0;
                    using(var z=ZipFile.OpenRead(Path.Combine(original,p.Filename))){
                        foreach(var e in z.Entries){
                            if(e.FullName.EndsWith("/"))continue;
                            if(!Package.Relative(e.FullName))throw new InvalidDataException();
                            string local=Path.Combine(data,p.Id,e.FullName.Replace('/','\\'));
                            using(var a=e.Open())
                            using(var b=File.OpenRead(local))
                                if(e.Length!=b.Length||!hash.ComputeHash(a).SequenceEqual(hash.ComputeHash(b)))throw new InvalidDataException(p.Filename+" "+e.FullName);
                            seen++;decoded+=e.Length;
                        }
                    }
                    Check(seen==p.Count&&decoded==p.Size&&File.ReadAllText(Path.Combine(data,p.Id,".ready"))==p.Hash,"all content matches original "+p.Id+" ("+seen+")");
                    bytes+=decoded;files+=seen;
                }
            }
            log.WriteLine("Compared "+files+" installed files, "+bytes+" bytes.");
        }
        internal static int VerifyOnline(string[] a){
            using(log=TextWriter.Synchronized(new StreamWriter("checks.txt",false,System.Text.Encoding.UTF8){AutoFlush=true})){
                try{
                    var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                    SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                    StudioUI.Configure("light");
                    Check(Package.Preview&&a.Length==4,"isolated preview");
                    bool live=a[0]=="live",verify=a[0]=="verify",smoke=a[0]=="smoke",capture=a[0]=="ui";
                    bool initial=a[0]=="mock",mix=a[0]=="mix",badnet=a[0]=="badnet",api=a[0]=="api",wheels=a[0]=="wheels",retry=a[0]=="retry",reuse=a[0]=="reuse";
                    string raw=a[1],upstream=a[2],original=a[3];
                    string data=Path.GetFullPath(Path.Combine("Resources","1.0.0"));
                    Check((live||verify||initial||smoke||capture||mix||badnet||api||wheels||retry||reuse)&&!File.Exists(Path.Combine(SetupFlow.Root,@"engine\python.exe")),"standalone trial");
                    Check(verify||!Directory.Exists(data)||reuse,"isolated resource target");
                    if(reuse)live=true;
                    ResourceStore.SelectForSetup(data);
                    if(verify){NetCheckFiles(original,data);return 0;}
                    if(reuse){
                        Check(SetupFlow.Parts(3).All(p=>ResourceStore.Has(p.Id))&&ResourceStore.InstalledCount==10,
                            "ten packs loaded from genuine isolated installer");
                    }
                    ResourceChoice choice=new ResourceChoice();
                    Check(!choice.Problem&&choice.Files.Count==0&&ResourceStore.Packs.All(p=>choice.For(p)==null),"no attached local resource pack");
                    foreach(int tier in new[]{0,1,3,2}){
                        var items=SetupFlow.Parts(tier);
                        Check(choice.Required(items)==items.Sum(m=>OnlineMedia.Bytes(m)),SetupFlow.Titles[tier]+" "+items.Length+" downloads, "+choice.Required(items)+" bytes");
                    }
                    Check(ResourceStore.Packs.All(p=>OnlineMedia.Archive(p).Url.StartsWith(OnlineMedia.Root)),"40 HTTPS endpoints pinned");
                    if(initial||capture){
                        var wizard=new SetupWindow(3);wizard.Show();Wait(180);
                        var fields=Tree<TextBox>(wizard).ToArray();
                        fields[0].Text=@"D:\一式应用";fields[1].Text=@"D:\一式资源\1.0.0";
                        Check(SetupFlow.Titles.All(t=>Tree<Button>(wizard).Any(b=>b.IsEnabled&&Caption(b)==t)),"all four choices selectable in standalone setup");
                        Shot("联网安装",wizard);Press("全部下载",wizard);Wait(60);Shot("全部下载",wizard);
                        Check(Tree<TextBlock>(wizard).Any(t=>t.Text.Contains("附件 A")),"license notice enabled for all resources");
                        Press("只装软件",wizard);Check(Tree<TextBlock>(wizard).Any(t=>t.Text.Contains("随时联网")),"software-only selection");
                        wizard.Close();
                    }
                    Module small=ResourceStore.Packs.Single(p=>p.Id=="lang-en");
                    var token=CancellationToken.None;
                    int calls=0;long resume=-1;
                    Action<OnlineMedia.Asset,FileStream,CancellationToken,Action<double>> copy=delegate(OnlineMedia.Asset asset,FileStream dest,CancellationToken cancel,Action<double> progress){
                        Interlocked.Increment(ref calls);
                        string path=Path.Combine(asset.Name.EndsWith(".whl")?upstream:raw,asset.Name);
                        using(var input=File.OpenRead(path)){
                            int n;byte[] chunk=new byte[131072];resume=dest.Length;dest.Position=input.Position=resume;
                            while((n=input.Read(chunk,0,chunk.Length))>0){
                                cancel.ThrowIfCancellationRequested();
                                dest.Write(chunk,0,n);progress((double)dest.Position/input.Length);
                            }
                        }
                    };
                    if(wheels){
                        string dir=Directory.CreateDirectory(Path.GetFullPath("github")).FullName;
                        var core=ResourceStore.Packs.Single(p=>p.Id=="core");
                        File.Copy(Path.Combine(raw,OnlineMedia.CoreFile),Path.Combine(dir,OnlineMedia.CoreFile));
                        ResourceStore.Install(core,dir,token,x=>{});
                        Check(ResourceStore.Has("core")&&File.Exists(ResourceStore.Interpreter),"restored all seven runtime files from verified live PyPI wheels");
                        using(var py=Process.Start(new ProcessStartInfo(ResourceStore.Interpreter,
                            "-I -X utf8 -B -c \"import numpy,sentencepiece,ctranslate2,onnxruntime;print('runtime ready')\""){
                                UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true,WorkingDirectory=data})){
                            if(!py.WaitForExit(90000))throw new Exception("runtime test timeout");
                            log.WriteLine(py.StandardOutput.ReadToEnd().Trim());
                            if(py.ExitCode!=0)throw new Exception(py.StandardError.ReadToEnd());
                        }
                        Check(true,"Python runtime and native imports operational");
                        return 0;
                    }
                    if(mix){
                        string dir=Directory.CreateDirectory(Path.GetFullPath("inbox")).FullName;
                        var core=ResourceStore.Packs.Single(p=>p.Id=="core");
                        File.Copy(Path.Combine(raw,OnlineMedia.CoreFile),Path.Combine(dir,OnlineMedia.CoreFile));
                        File.Copy(Path.Combine(original,small.Filename),Path.Combine(dir,small.Filename));
                        string selected=ResourceShelf.Select(Path.Combine(dir,OnlineMedia.CoreFile),false);
                        var route=new ResourceChoice();
                        Check(route.Files.Count==2&&OnlineMedia.Thin(core,route.For(core)),"manually obtained GitHub core recognized");
                        long wheelBytes=Directory.GetFiles(upstream,"*.whl").Sum(f=>new FileInfo(f).Length);
                        Check(route.Required(new[]{core,small})==wheelBytes,"only missing upstream dependencies requested");
                        Check(route.Required(SetupFlow.Parts(1))==choice.Required(SetupFlow.Parts(1))-OnlineMedia.Archive(core).Length-small.Bytes,"mixed package price");
                        OnlineMedia.Simulate=copy;
                        SetupFlow.InstallResources(1,data,token,(x,d)=>{});
                        Check(SetupFlow.Parts(1).All(p=>ResourceStore.Has(p.Id))&&calls==9,"mixed source recovered all nine starter modules");
                        foreach(var file in Directory.GetFiles(upstream,"*.whl"))File.Copy(file,Path.Combine(dir,Path.GetFileName(file)));
                        ResourceStore.SelectForSetup(Path.GetFullPath(Path.Combine("offline","1.0.0")));
                        Check(route.Required(new[]{core,small})==0,"manual full core works offline when wheels present");
                        OnlineMedia.Simulate=delegate{throw new Exception("offline accessed network");};
                        ResourceStore.Install(core,dir,token,x=>{});
                        Check(ResourceStore.Has("core"),"core validated offline with seven DLLs restored");
                        ResourceChoice.NetworkOnly=true;
                        Check(new ResourceChoice().Files.Count==0,"explicit network preference ignores local packages");
                        ResourceChoice.NetworkOnly=false;
                        Check(new ResourceChoice().Files.Count==2,"local priority restored");
                        Check(!OnlineMedia.Allowed(new Uri("http://github.com/x"))&&!OnlineMedia.Allowed(new Uri("https://github.com.example.org/x"))&&
                            !OnlineMedia.Allowed(new Uri("https://github.com:8080/y"))&&!OnlineMedia.Allowed(new Uri("https://user@github.com/y")),
                            "unexpected transport, domain, port and credentials rejected");
                        log.WriteLine("PASS "+total+" mixed source assertions.");return 0;
                    }
                    if(badnet){
                        OnlineMedia.Simulate=delegate{calls++;throw new System.Net.WebException("network down");};
                        bool expected=false;
                        try{ResourceStore.Install(small,null,token,x=>{});}catch(NetworkProblem ex){
                            string msg=ResourceShelf.Explain(ex);
                            log.WriteLine(msg);expected=msg.Contains("GitHub")&&!msg.Contains("无法读写");
                        }
                        Check(calls==4&&expected&&!ResourceStore.Has(small.Id),"four bounded attempts; precise network error with local fallback");
                        var c=ResourceStore.Packs[0];
                        OnlineMedia.Simulate=delegate(OnlineMedia.Asset asset,FileStream dest,CancellationToken cancel,Action<double> progress){
                            if(asset.Name.EndsWith(".whl"))throw new System.Net.WebException("upstream down");
                            copy(asset,dest,cancel,progress);
                        };
                        expected=false;
                        try{ResourceStore.Install(c,null,token,x=>{});}catch(NetworkProblem ex){
                            log.WriteLine(ResourceShelf.Explain(ex));expected=ex.Message.Contains("运行库");
                        }
                        Check(expected&&!ResourceStore.Has("core")&&OnlineMedia.ResumeBytes(c)==OnlineMedia.Archive(c).Length,"upstream failure retains completed core without publishing incomplete module");
                        OnlineMedia.Simulate=copy;int before=calls;
                        ResourceStore.Install(c,null,token,x=>{});
                        Check(calls-before==2&&ResourceStore.Has("core"),"retry obtains dependencies only");
                        log.WriteLine("PASS "+total+" network failure checks.");return 0;
                    }
                    if(api){
                        var asset=OnlineMedia.Archive(small);
                        Check(asset.Alternate!=null,"asset API fallback pinned");
                        asset.Url=asset.Alternate;
                        ResourceStore.Install(small,null,token,x=>{});
                        Check(ResourceStore.Has(small.Id),"unauthenticated API fallback verified");return 0;
                    }
                    if(initial){
                        bool canceled=false,wrong=false;
                        using(var cts=new CancellationTokenSource()){
                            OnlineMedia.Simulate=delegate(OnlineMedia.Asset asset,FileStream f,CancellationToken ct,Action<double> report){
                                f.Write(File.ReadAllBytes(Path.Combine(raw,asset.Name)),0,127);
                                cts.Cancel();ct.ThrowIfCancellationRequested();
                            };
                            try{ResourceStore.Install(small,null,cts.Token,x=>{});}catch(OperationCanceledException){canceled=true;}
                        }
                        Check(canceled&&OnlineMedia.ResumeBytes(small)==127&&!ResourceStore.Has(small.Id)&&!Directory.Exists(Path.Combine(data,small.Id)),"cancel retains partial, no ready marker");
                        OnlineMedia.Simulate=copy;
                        ResourceStore.Install(small,null,token,x=>{});
                        Check(resume==127&&ResourceStore.Has(small.Id),"continues at saved offset and verifies before install");
                        var other=ResourceStore.Packs.Single(p=>p.Id=="lang-ja");
                        OnlineMedia.Simulate=delegate(OnlineMedia.Asset asset,FileStream f,CancellationToken ct,Action<double> report){
                            f.SetLength(asset.Length);
                        };
                        try{ResourceStore.Install(other,null,token,x=>{});}catch(InvalidDataException){wrong=true;}
                        Check(wrong&&!ResourceStore.Has(other.Id)&&OnlineMedia.ResumeBytes(other)==0,"wrong digest rejected, bad partial removed");
                        int interrupted=0;
                        OnlineMedia.Simulate=delegate(OnlineMedia.Asset asset,FileStream f,CancellationToken ct,Action<double> report){
                            if(++interrupted==1){f.Write(File.ReadAllBytes(Path.Combine(raw,asset.Name)),0,65);throw new System.Net.WebException("interrupted");}
                            copy(asset,f,ct,report);
                        };
                        ResourceStore.Install(other,null,token,x=>{});
                        Check(interrupted==2&&resume==65&&ResourceStore.Has(other.Id),"retry after connection loss resumes in place");
                        OnlineMedia.Simulate=copy;
                        int before=calls;
                        SetupFlow.InstallResources(0,data,token,(x,d)=>{throw new Exception("unexpected transfer");});
                        Check(before==calls,"software-only mode downloads nothing");
                        SetupFlow.InstallResources(3,data,token,(x,d)=>{});
                        Check(SetupFlow.Parts(3).All(p=>ResourceStore.Has(p.Id))&&calls-before==11,"setup call mode skips completed resource and checks two upstream archives");
                    }
                    if(smoke){
                        using(var cts=new CancellationTokenSource()){
                            OnlineMedia.Simulate=delegate(OnlineMedia.Asset asset,FileStream f,CancellationToken ct,Action<double> report){
                                f.Write(File.ReadAllBytes(Path.Combine(raw,asset.Name)),0,113);
                                cts.Cancel();ct.ThrowIfCancellationRequested();
                            };
                            try{ResourceStore.Install(small,null,cts.Token,x=>{});}catch(OperationCanceledException){}
                        }
                        Check(OnlineMedia.ResumeBytes(small)==113,"partial 113 bytes retained before live HTTP request");
                        OnlineMedia.Simulate=null;
                        ResourceStore.Install(small,null,token,x=>{});
                        Check(ResourceStore.Has(small.Id),"anonymous public read of GitHub release and hash match");
                        return 0;
                    }
                    if(retry){
                        int shots=0;
                        OnlineMedia.Simulate=delegate(OnlineMedia.Asset asset,FileStream f,CancellationToken ct,Action<double> report){
                            if(shots++>0){copy(asset,f,ct,report);return;}
                            byte[] bytes=new byte[524288];
                            using(var src=File.OpenRead(Path.Combine(raw,asset.Name))){
                                int n=src.Read(bytes,0,bytes.Length);f.Write(bytes,0,n);report((double)n/asset.Length);
                                ct.WaitHandle.WaitOne(400);ct.ThrowIfCancellationRequested();
                                n=src.Read(bytes,0,bytes.Length);f.Write(bytes,0,n);report((double)n*2/asset.Length);
                                ct.WaitHandle.WaitOne(13000);ct.ThrowIfCancellationRequested();
                            }
                        };
                        var one=new Downloads();
                        one.Open(new System.Drawing.Rectangle(0,0,1,1),new[]{"core"},null);
                        var ww=new Window{Content=one,SizeToContent=SizeToContent.WidthAndHeight,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize};
                        ww.Show();Wait(170);
                        Press("开始下载",ww);Wait(850);
                        Check(Tree<TextBlock>(ww).Any(x=>x.Text.Contains("下载")&&x.Text.Contains("1.0 /")&&x.Text.Contains("MiB")),"visible byte progress below one percent");
                        Shot("下载进度",ww);Press("取消下载",ww);Wait(600);
                        Check(!one.Busy&&!ResourceStore.Has("core"),"cancel stops unverified installation");
                        Shot("取消续传",ww);
                        Press("继续下载",ww);Press("开始下载",ww);
                        var timer=Stopwatch.StartNew();
                        while(one.Busy&&timer.Elapsed.TotalSeconds<120)Wait(80);
                        log.WriteLine("transferred "+calls+" assets after retry");Check(!one.Busy&&ResourceStore.Has("core")&&calls==3,"resume from UI installed one verified core and two dependencies");
                        ww.Close();log.WriteLine("PASS "+total+" UI retry assertions");return 0;
                    }
                    var panel=new Downloads();
                    panel.Open(new System.Drawing.Rectangle(0,0,1,1),null,null);
                    var w=new Window{Title="一式设置",Content=panel,SizeToContent=SizeToContent.WidthAndHeight,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize};
                    w.Show();Wait(200);Shot("资源首页",w);
                    Press("共享组件",w);Wait();Shot("资源管理",w);
                    Press("一键下载共享组件",w);Wait();Shot("下载确认",w);
                    Check(Tree<TextBlock>(w).Any(b=>b.Text.Contains("附件 A"))&&Find("查看许可",w)!=null,"multi-voice license available before downloading");
                    if(capture){
                        Press("取消",w);Press("外观与动作",w);Wait(150);Shot("全部外观",w);
                        Check(!Tree<Button>(w).Any(x=>Caption(x)=="拟人动作")&&ResourceStore.Packs.Length==40&&ResourceStore.Packs.Count(m=>m.IsArt)==12,"no actor downloads in R3");
                        Press("可爱卡通",w);Check(Find("一键下载卡通",w)!=null,"cartoon filtering");
                        Press("主题与节日",w);Check(Find("一键下载主题",w)!=null,"other looks filtering");
                        Press("全部外观",w);Check(Find("一键下载全部外观",w)!=null,"restore all");
                        w.Close();return 0;
                    }
                    Press("开始下载",w);
                    WaitResourceStage(w,false);
                    Press("外观与动作",w);Wait();Shot("外观管理",w);
                    Press("一键下载全部外观",w);
                    WaitResourceStage(w,true);
                    w.Close();
                    Check(!Directory.EnumerateFiles(data,"*.part",SearchOption.AllDirectories).Any(),"no unverified partials after success");
                    ResourceStore.SelectForSetup(data);
                    Check(ResourceStore.Complete.All(id=>ResourceStore.Has(id)),"restart recognizes all 40 packs");
                    OnlineMedia.Simulate=delegate{throw new Exception("unexpected transfer");};
                    SetupFlow.InstallResources(2,data,token,(x,d)=>{throw new Exception("unexpected transfer");});
                    Check(true,"repeat full setup skips existing assets");
                    NetCheckFiles(original,data);
                    log.WriteLine("PASS total "+total+" | "+a[0]+" | GUI isolated, no device or desktop changes.");
                    return 0;
                }catch(Exception ex){log.WriteLine("FAIL "+ex);return 1;}
            }
        }
    }
    internal static class OnlineProof {
        [STAThread]static int Main(string[] a){return InPlaceProof.VerifyOnline(a);}
    }
}
#endif
