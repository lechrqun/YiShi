// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Diagnostics;
namespace YiShi {
    internal sealed partial class SetupWindow {
        internal void UpdateFixture(string home,string kind){
            SetExisting(home);DryRun();
            if(!updating||mode!=0||!keepData.IsChecked.Value)throw new Exception("default choices");
            if(kind=="ready")StudioProof.Save("update",Content as FrameworkElement,690,700);
            Go();var t=Stopwatch.StartNew();bool paused=false;
            while(busy&&t.ElapsedMilliseconds<40000){
                InPlaceProof.Pause();
                if((kind=="busy"||kind=="cancel")&&!paused&&note.Text.Contains("完成任务")){
                    paused=true;
                    if(kind=="cancel")operation.Cancel();
                    else File.WriteAllText(Path.Combine(home,"resume.fixture"),"idle");
                }
            }
            if(kind=="cancel"){
                if(!paused||busy||installed)throw new Exception("cancel");
                Close();return;
            }
            if(kind=="rollback"){
                if(installed||busy)throw new Exception("rollback status");
                Close();return;
            }
            if(!installed||busy||kind=="busy"&&!paused)throw new Exception("setup state "+note.Text);
        }
    }
    internal static class UpgradeQ {
        static void Assert(bool pass,string label){if(!pass)throw new Exception(label);Console.WriteLine("PASS "+label);}
        static readonly string Root=SetupFlow.Root;
        static int Child(string mode,Application app){
            if(!File.Exists(Path.Combine(Root,"sentinel.fixture")))return 9;
            using(var ui=new Controller(new Options{GuideSeen=true,Motion="off",HolidayMusic=false})){
                if(mode=="legacy")ui.Wand.UpdateRequest=null;
                if(mode=="tray")ui.InTray=true;
                ui.Busy=mode=="busy"||mode=="cancel";
                var handle=new WindowInteropHelper(ui.Wand).EnsureHandle();
                var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(70)};
                var life=Stopwatch.StartNew();
                timer.Tick+=delegate{
                    if(File.Exists("resume.fixture"))ui.Busy=false;
                    if(File.Exists("end.fixture")||life.ElapsedMilliseconds>46000)ui.Exit();
                };
                timer.Start();
                File.WriteAllText("ready.fixture",handle.ToString());app.Run();timer.Stop();
            }
            return 0;
        }
        static void TestOne(string mode){
            string area=Path.Combine(Root.TrimEnd((char)92)+"-mock","fixture-"+mode),home=Path.Combine(area,"app"),data=Path.Combine(area,"packs","1.0.0");
            Directory.CreateDirectory(data);Directory.CreateDirectory(home);
            foreach(string file in new[]{"一式.exe","bridge.py","preview.tag","files.sha256"})File.Copy(Path.Combine(Root,file),Path.Combine(home,file));
            File.WriteAllText(Path.Combine(home,"resources.path"),data);
            File.WriteAllText(Path.Combine(home,"preview.origin"),Path.Combine(area,"older.exe"));
            File.WriteAllText(Path.Combine(home,"sentinel.fixture"),"unchanged");
            File.WriteAllText(Path.Combine(data,"assets.fixture"),"installed");
            var exe=Path.Combine(home,"一式.exe");
            string old=ExistingTrial.Digest(exe);
            int launches=0;
            UpdateRelay.LegacyFixture=mode=="legacy";
            UpdateRelay.BeforeSwap=delegate(string stage){
                if(mode=="rollback")throw new IOException("fixture before swap");
                File.WriteAllText(Path.Combine(stage,"new.fixture"),"yes");
            };
            SetupComplete.TestOpen=delegate(string folder){
                if(!Locations.Same(folder,home)||ExistingTrial.InUse(folder)||!File.Exists(exe))throw new Exception("premature reopen");
                launches++;
            };
            ExistingTrial.TestCandidates=new[]{home};
            using(var p=Process.Start(new ProcessStartInfo(exe,"--fixture "+mode){UseShellExecute=false,WorkingDirectory=home,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden})){
                try{
                    for(int n=0;n<300&&!p.HasExited&&!File.Exists(Path.Combine(home,"ready.fixture"));n++)Thread.Sleep(50);
                    Assert(!p.HasExited&&ExistingTrial.InUse(home)&&File.Exists(Path.Combine(home,"ready.fixture")),mode+" running hidden");
                    var win=new SetupWindow(3);
                    InPlaceProof.Pause();Assert(!p.HasExited,mode+" opening installer leaves old app alone");
                    win.UpdateFixture(home,mode);
                    if(mode=="cancel"){
                        Assert(!p.HasExited&&launches==0&&!File.Exists(Path.Combine(home,"new.fixture")),"cancel leaves app running");
                        return;
                    }
                    Assert(p.WaitForExit(1000)&&p.ExitCode==0,mode+" normal exit");
                    Assert(launches==1&&ExistingTrial.Digest(exe)==old&&File.Exists(Path.Combine(home,"new.fixture"))==(mode!="rollback"),mode+" resume correct version once");
                    Assert(File.ReadAllText(Path.Combine(home,"resources.path"))==data&&File.ReadAllText(Path.Combine(home,"sentinel.fixture"))=="unchanged"&&
                        File.ReadAllText(Path.Combine(data,"assets.fixture"))=="installed",mode+" data and resources retained");
                    if(mode!="legacy")Assert(File.Exists(Path.Combine(area,"tests","state","options.json")),mode+" flushed preferences");
                }finally{
                    if(!p.HasExited){File.WriteAllText(Path.Combine(home,"end.fixture"),"finish");p.WaitForExit(4500);}
                    SetupComplete.TestOpen=null;ExistingTrial.TestCandidates=null;UpdateRelay.BeforeSwap=null;
                }
            }
        }
        [STAThread]public static int Main(string[] args){
            try{
                if(!File.Exists("preview.tag"))throw new Exception("isolated fixture only");
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                if(args.Length==2&&args[0]=="--fixture")return Child(args[1],app);
                if(!File.Exists("update.fixture"))throw new Exception("missing sandbox");
                SetupFlow.FixtureBase=Root;Directory.CreateDirectory("tests");
                foreach(string mode in new[]{"ready","legacy","tray","busy","cancel","rollback"})TestOne(mode);
                return 0;
            }catch(Exception ex){Console.WriteLine(ex);return 1;}
        }
    }
}
