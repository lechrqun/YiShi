// SPDX-License-Identifier: GPL-3.0-only
#if DEV
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
namespace YiShi {
    internal static partial class InPlaceProof {
        internal static int VerifyTransfer(string[] a){
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
            using(log=TextWriter.Synchronized(new StreamWriter("checks.txt",false,System.Text.Encoding.UTF8){AutoFlush=true})){
                try{
                    var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                    SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                    StudioUI.Configure("light");
                    Check(Package.Preview&&a.Length==2,"isolated preview");
                    Check(SetupFlow.Parts(3).Length==10&&SetupFlow.Parts(1).Length==9&&SetupFlow.Parts(2).Length==49,"10 / 9 / 49 pack inventories");
                    string root=Path.GetFullPath("friend");
                    Check(!Directory.Exists(root),"fresh working area");
                    string exe=Path.Combine(root,"一式"),data=Path.Combine(root,"一式资源","1.0.0");
                    Directory.CreateDirectory(exe);
                    foreach(var n in new[]{"一式.exe","bridge.py","preview.tag"})File.Copy(Path.Combine(a[0],n),Path.Combine(exe,n));
                    File.WriteAllText(Path.Combine(exe,"files.sha256"),"fixture");
                    File.WriteAllText(Path.Combine(exe,"preview.origin"),Path.Combine(root,"no-source","四测"));
                    File.WriteAllText(Path.Combine(exe,"resources.path"),data);
                    File.WriteAllText(Path.Combine(exe,"options.json"),"{\"GuideSeen\":true}");
                    var original=Directory.GetFiles(exe).ToDictionary(n=>n,n=>File.ReadAllBytes(n));
                    string here,v;
                    Check(ExistingTrial.Match(exe,out here,out v)&&v=="四测"&&here==data,"recognized genuine fourth trial shell with separate personal data");
                    bool missing=false;
                    try{ResourceShelf.Require(SetupFlow.Parts(3),Path.Combine(root,"missing"));}catch(Exception ex){missing=ResourceShelf.Explain(ex).Contains("资源")&&!ResourceShelf.Explain(ex).Contains("无法读写");}
                    Check(missing,"missing source distinguished from permission errors");
                    string bad=Directory.CreateDirectory(Path.Combine(root,"bad")).FullName;
                    var part=ResourceStore.Packs.Single(p=>p.Id=="lang-en");
                    File.WriteAllBytes(Path.Combine(bad,"YiShi-1.0.0-lang-en.zip"),new byte[(int)part.Bytes]);
                    ResourceStore.SelectForSetup(data);
                    bool invalid=false;
                    try{ResourceStore.Install(part,bad,CancellationToken.None,x=>{});}catch(InvalidDataException er){invalid=ResourceShelf.Explain(er).Contains("不完整");}
                    Check(invalid&&!ResourceStore.Has(part.Id)&&!Directory.EnumerateFileSystemEntries(data).Any(),"same-size damaged archive leaves no installed component");
                    ResourceShelf.Select(a[1],false);
                    Check(ResourceShelf.Contents(ResourceShelf.Current).Count==10,"complete call share ZIP selected without extraction");
                    var wizard=new SetupWindow(3);wizard.Show();Wait(150);
                    wizard.SetExisting(exe);Wait(100);
                    var choices=Tree<CheckBox>(wizard).ToList();
                    Check(choices.Count==3 && choices.Any(b=>b.IsChecked==true&&(string)b.Content=="创建桌面快捷方式"),"shortcut offered by default");
                    foreach(var b in choices)b.IsChecked=false;
                    Check(choices.All(b=>b.IsChecked==false),"no desktop or startup writes in tests");
                    Check(Tree<TextBox>(wizard).Any(b=>b.Text==exe&&b.IsReadOnly)&&Tree<TextBox>(wizard).Any(b=>b.Text==data&&b.IsReadOnly),"test target locked to isolated fourth trial");
                    Shot("补装四测",wizard);
                    Press("补装资源",wizard);
                    var clock=Stopwatch.StartNew();
                    while(clock.ElapsedMilliseconds<150000&&!Tree<Button>(wizard).Any(b=>b.IsEnabled&&(string)(b.Content as string)=="完成")){
                        Wait(60);
                        if(Tree<Button>(wizard).Any(b=>b.IsEnabled&&(b.Content as string)=="补装资源"))break;
                    }
                    Shot("补装结果",wizard);
                    Check(Tree<Button>(wizard).Any(b=>b.IsEnabled&&(b.Content as string)=="完成"),"resource-only setup complete");
                    Check(SetupFlow.Parts(3).All(p=>ResourceStore.Has(p.Id)&&File.ReadAllText(Path.Combine(data,p.Id,".ready"))==p.Hash),"ten verified modules persisted");
                    Check(original.All(p=>File.ReadAllBytes(p.Key).SequenceEqual(p.Value)),"original program and preferences unchanged");
                    var times=SetupFlow.Parts(3).ToDictionary(p=>p.Id,p=>File.GetLastWriteTimeUtc(Path.Combine(data,p.Id,".ready")));
                    SetupFlow.InstallResources(3,data,CancellationToken.None,(s,d)=>{throw new Exception("unexpected rewrite "+s);});
                    Check(times.All(p=>p.Value==File.GetLastWriteTimeUtc(Path.Combine(data,p.Key,".ready"))),"restart and repeat skips ten complete modules");
                    Press("完成",wizard);
                    log.WriteLine("PASS "+total+" assertions. Fixture only. No autostart or desktop link created.");return 0;
                }catch(Exception ex){log.WriteLine("FAIL "+ex);return 1;}
            }
        }
    }
    internal static class TransferProof {
        [STAThread]static int Main(string[] a){return InPlaceProof.VerifyTransfer(a);}
    }
}
#endif
