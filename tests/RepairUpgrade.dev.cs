// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Diagnostics;
using System.Windows.Threading;

namespace YiShi {
    internal static partial class InPlaceProof {
        internal static void Pause(){Wait(20);}
        internal static void Image(string name,Window view){
            FrameworkElement root=(FrameworkElement)view.Content;
            var size=new Size(690,700);
            root.Measure(size);root.Arrange(new Rect(size));root.UpdateLayout();
            Shot(name,view);
        }
    }
    internal sealed partial class SetupWindow {
        internal void DryRun(){
            desktop.IsChecked=false;automatic.IsChecked=false;immediate.IsChecked=false;
        }
        internal void AssertFresh(string home){
            DryRun();
            RepairUpgrade.Test(!restoring && appDir.Text==Path.Combine(home,"一式") &&
                assetDir.Text==Path.Combine(home,@"一式资源\1.0.0") && mode==3,"全新安装使用指定盘的独立程序、资源目录");
            InPlaceProof.Image("fresh",this);
        }
        internal void AssertFinished(string title){
            DryRun();
            if(title=="资源已就绪"){
                RepairUpgrade.Test(restoring,"能再次识别新安装");
                updateProgram.IsChecked=false;
                // Zero selected packs exercises the already-installed repair path without network access.
                mode=0;
            }
            int count=RepairUpgrade.Popups;Go();
            var watch=Stopwatch.StartNew();
            while(busy&&watch.ElapsedMilliseconds<20000)InPlaceProof.Pause();
            if(!installed)throw new Exception(note.Text);
            RepairUpgrade.Test(RepairUpgrade.Popups==count+1 && RepairUpgrade.Finished.Title.Contains(title),"向导成功后的独立窗口 "+title);
            RepairUpgrade.Finished.Close();
        }
        internal void AssertMissing(){
            DryRun();
            RepairUpgrade.Test(!restoring && appDir.Text=="" && assetDir.Text=="" && note.Text.Contains("手动"),"没有 D 盘时要求手动选位置");
            Go();
            RepairUpgrade.Test(!busy && !installed && note.Text.Contains("手动"),"空路径不能触发安装或下载");
        }
        internal void AssertChoices(string[] paths){
            DryRun();
            RepairUpgrade.Test(available.Text.Contains("无需下载"),"原位更新明确提示无需下载");
            RepairUpgrade.Test(restoring && updating && choices.Items.Count==paths.Length && choices.Visibility==Visibility.Visible,"多份旧版可选择安装位置");
            foreach(string path in paths.Reverse()){
                choices.SelectedItem=choices.Items.Cast<ComboBoxItem>().First(x=>(string)x.Tag==path);
                RepairUpgrade.Test(appDir.Text==path && assetDir.Text==File.ReadAllText(Path.Combine(path,"resources.path")) &&
                    mode==0 && keepData.IsChecked==true && start.Content.ToString()=="更新一式","切换自动沿用原资源和数据 "+existingVersion);
            }
            ToggleExisting();
            RepairUpgrade.Test(!restoring && mode==3 && !appDir.IsReadOnly,"可以返回新安装");
            SetExisting(paths[0]);InPlaceProof.Image("upgrade",this);
            RunFixture(paths[0]);
        }
        internal void RunFixture(string path){
            DryRun();
            SetupComplete.TestPresentation=delegate(SetupComplete f){RepairUpgrade.Finished=f;RepairUpgrade.Popups++;};
            int before=RepairUpgrade.Popups;
            RepairUpgrade.Test(updating && keepData.IsChecked==true && mode==0 && appDir.Text==path && !desktop.IsChecked.Value,"只更新软件，无需联网");
            Go();
            var time=Stopwatch.StartNew();
            while(busy&&time.ElapsedMilliseconds<20000)InPlaceProof.Pause();
            if(!installed||bar.Value!=100||!note.Text.Contains("已保留"))throw new Exception("installed="+installed+" busy="+busy+" bar="+bar.Value+" note="+note.Text);
            RepairUpgrade.Test(!busy&&bar.Value==100&&note.Text.Contains("已保留"),"向导完成更新并确认保留");
            RepairUpgrade.Test(RepairUpgrade.Popups==before+1 && RepairUpgrade.Finished.Title.Contains("更新完成")&&
                RepairUpgrade.Finished.appPath==path,"成功后仅生成一个更新完成窗");
            RepairUpgrade.Finished.Close();
        }
    }
    internal static class RepairUpgrade {
        internal static SetupComplete Finished;
        internal static int Popups;
        static StreamWriter log; static int checks;
        internal static void Test(bool ok,string label){
            if(!ok)throw new Exception(label);
            log.WriteLine("PASS "+label);checks++;
        }
        static void Block(Action task,string label){
            bool refused=false;try{task();}catch(ArgumentException){refused=true;}Test(refused,label);
        }
        static string Folder(params string[] files){
            string p=Path.GetFullPath(Path.Combine(new[]{SetupFlow.Root,"..","fixture"}.Concat(files).ToArray()));
            if(!p.StartsWith(Path.GetFullPath(Path.Combine(SetupFlow.Root,"..","fixture"))+"\\"))throw new Exception("bad fixture");
            Directory.CreateDirectory(p);return p;
        }
        static string Bin(string path){return Path.Combine(path,"一式.exe");}
        static bool Equal(string a,string b){return File.ReadAllBytes(a).SequenceEqual(File.ReadAllBytes(b));}
        static void Preserved(string app,string data,string name){
            string previous=SetupFlow.Previous;
            Test(Equal(Bin(app),Bin(SetupFlow.Root))&&File.Exists(Bin(previous))&&!Directory.Exists(Path.Combine(app,"一式")),name+" 已替换并保留旧程序");
            Test(File.ReadAllText(Path.Combine(app,"options.json"))=="{}" &&
                File.ReadAllText(Path.Combine(app,"译文截图","test.png"))=="fixture" &&
                File.ReadAllText(Path.Combine(app,"通话记录","test.txt"))=="fixture" &&
                File.ReadAllText(Path.Combine(app,"resources.path")).Trim()==data &&
                File.ReadAllText(Path.Combine(data,"keep"))=="fixture",name+" 设置、截图、通话记录、资源均保留");
            Test(ExistingTrial.Known(app),name+" 替换后可重复识别");
        }
        [STAThread] static int Main(string[] args){
            using(log=new StreamWriter("checks.txt",false,System.Text.Encoding.UTF8)){
                try{
                    var framework=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                    SetupComplete.TestPresentation=delegate(SetupComplete f){Finished=f;Popups++;};
                    System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext(Dispatcher.CurrentDispatcher));
                    Test(Package.Preview&&Package.Bundled,"试用版及清单就绪");
                    Test(SetupFlow.DefaultApp==@"D:\一式\一式"&&SetupFlow.DefaultData==@"D:\一式\一式资源\1.0.0","默认程序与资源均在 D 盘");
                    Test(ExistingTrial.NormalizeChoice(@"D:\")==SetupFlow.DefaultApp && ExistingTrial.Target(@"D:\")==SetupFlow.DefaultData,"选择盘符自动使用默认子目录");
                    foreach(var real in args){
                        string data,title;Test(ExistingTrial.Match(real,out data,out title),"只读识别 "+real.Substring(0,1)+" 盘 "+title);
                    }
                    if(args.Length>0&&Locations.Same(args[0],SetupFlow.DefaultApp)){
                        var count=ResourceStore.ReadState(SetupFlow.DefaultData).Count;
                        log.WriteLine("D drive resource inventory "+count+" / "+ResourceStore.Packs.Length);
                    }
                    string home=Folder("新装");
                    SetupFlow.FixtureBase=home;
                    ExistingTrial.TestCandidates=new string[0];
                    var fresh=new SetupWindow(3);fresh.AssertFresh(home);fresh.Close();
                    SetupFlow.CopyShell(SetupFlow.Root,SetupFlow.DefaultApp,SetupFlow.DefaultData,false,true);
                    Test(ExistingTrial.Known(SetupFlow.DefaultApp)&&Equal(Bin(SetupFlow.DefaultApp),Bin(SetupFlow.Root)),"全新安装可再更新");
                    Test(File.ReadAllText(Path.Combine(SetupFlow.DefaultApp,"resources.path")).Trim()==SetupFlow.DefaultData,"全新安装写入同盘资源位置");
                    string[] versions={"R6f","R6e","R6b","R6c","R6d","R6a","R6"};
                    var paths=versions.Select(x=>Folder(x,"一式")).ToArray();
                    ExistingTrial.TestCandidates=paths;
                    SetupFlow.FixtureBase="";
                    var missing=new SetupWindow(3);missing.AssertMissing();missing.Close();
                    Test(Popups==0,"位置校验失败不会误报完成");
                    SetupFlow.FixtureBase=home;
                    for(int i=0;i<paths.Length;i++){
                        string dir=paths[i],path,title;
                        Test(ExistingTrial.Match(dir,out path,out title)&&title=="六测 "+versions[i],"校验旧程序 "+versions[i]);
                        Test(ExistingTrial.SelectFolder(Path.GetDirectoryName(dir))==dir &&
                            ExistingTrial.NormalizeChoice("\""+Bin(dir)+"\"")==dir && ExistingTrial.SelectFolder(dir)==dir,"父目录、安装目录、程序路径 "+versions[i]);
                    }
                    Directory.CreateDirectory(Path.Combine(paths[0],"影视预译历史"));
                    File.WriteAllText(Path.Combine(paths[0],"影视预译历史","sample.yih"),"demo");
                    var any=paths[0];string origin=File.ReadAllText(Path.Combine(any,"resources.path"));
                    using(File.Open(Bin(any),FileMode.Open,FileAccess.Read,FileShare.Read)){
                        Block(()=>SetupFlow.CheckUpgrade(any,origin),"占用时拒绝覆盖");
                    }
                    Block(()=>SetupFlow.CheckUpgrade(any,Path.Combine(home,"1.0.0")),"资源路径不符时停止");
                    string foreign=Folder("其他文件");
                    File.WriteAllText(Path.Combine(foreign,"keep.txt"),"keep");
                    Block(()=>SetupFlow.Validate(foreign,origin,true),"拒绝覆盖无关文件");
                    Block(()=>SetupFlow.Validate(home,Path.Combine(home,"1.0.0")),"拒绝软件与资源嵌套");
                    var shell=new SetupWindow(3);shell.AssertChoices(paths);shell.Close();
                    Preserved(any,origin,versions[0]);
                    ExistingTrial.TestCandidates=new string[0];
                    Test(ExistingTrial.Detected()==any,"只记住通过校验的安装路径");
                    var again=new SetupWindow(3);again.RunFixture(any);again.Close();
                    Preserved(any,origin,"重复安装");
                    Test(File.ReadAllText(Path.Combine(any,"影视预译历史","sample.yih"))=="demo","保留预译历史目录");
                    for(int i=1;i<paths.Length;i++){
                        var path=paths[i];string data=File.ReadAllText(Path.Combine(path,"resources.path"));
                        SetupFlow.CopyShell(SetupFlow.Root,path,data,true,true);
                        Preserved(path,data,versions[i]);
                    }
                    var fake=Folder("伪造");
                    foreach(string n in new[]{"一式.exe","bridge.py","preview.tag","preview.origin","resources.path","files.sha256"})
                        File.Copy(Path.Combine(any,n),Path.Combine(fake,n));
                    File.AppendAllText(Bin(fake),"bad");
                    Block(()=>SetupFlow.CheckUpgrade(fake,origin),"拒绝清单与标记齐全的未知程序");
                    File.Delete(Path.Combine(fake,"resources.path"));
                    Test(!ExistingTrial.Known(fake)&&ExistingTrial.Problem(fake).Contains("原资源"),"缺少位置文件有具体提示");
                    string last=paths.Last(),baseData=File.ReadAllText(Path.Combine(last,"resources.path"));
                    SetupFlow.CopyShell(SetupFlow.Root,last,baseData,true,false);
                    Test(!File.Exists(Path.Combine(last,"options.json")) && File.Exists(Path.Combine(SetupFlow.Previous,"options.json")) &&
                        File.Exists(Path.Combine(baseData,"keep")),"不沿用时数据保留在备份且不动资源");
                    SetupFlow.FixtureBase=Folder("向导新安装");
                    ExistingTrial.TestCandidates=new string[0];
                    var history=Path.Combine(SetupFlow.Root,"fixture.last-install");
                    if(File.Exists(history))File.Delete(history);
                    var stopped=new SetupWindow(0);stopped.DryRun();int countBefore=Popups;stopped.Close();
                    Test(Popups==countBefore,"取消安装不显示完成");
                    var install=new SetupWindow(0);install.AssertFinished("安装完成");install.Close();
                    var resources=new SetupWindow(0);resources.AssertFinished("资源已就绪");resources.Close();
                    log.WriteLine("PASS total "+checks);Console.WriteLine("PASS total "+checks);return 0;
                }catch(Exception ex){log.WriteLine(ex);Console.WriteLine(ex.ToString());return 1;}
            }
        }
    }
}
