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
namespace YiShi {
    internal static class SetupReviewW {
        [STAThread]public static int Main(string[] args){
            if(!File.Exists("isolated.flag")||!File.Exists("preview.tag")||!File.Exists("files.sha256")||args.Length<1)return 2;
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            StudioUI.Configure("light");Directory.CreateDirectory("views");
            ExistingTrial.TestCandidates=new string[0];
            CoreSound.OfflineDemo=true;
            string home=Path.GetFullPath(Path.Combine(SetupFlow.Root,"..","lab-"+new DirectoryInfo(SetupFlow.Root).Name));
            if(!Locations.Local(home)||Directory.Exists(home))throw new Exception("fresh lab required");
            Directory.CreateDirectory(home);
            ResourceChoice.NetworkOnly=false;
            ResourceShelf.Select(args[0],false);
            OnlineMedia.Simulate=delegate{throw new Exception("Unexpected internet access");};
            SetupComplete.TestOpen=delegate{throw new Exception("Unexpected launch");};
            SetupFlow.FixtureBase="";
            SetupWindow.UserFolderForTest=Path.Combine(home,"LocalAppData");
            var empty=new SetupWindow(3);empty.EmptyW();empty.Close();
            SetupFlow.FixtureBase=home;
            if(args.Length>1&&args[1]=="Lite"){
                var light=new SetupWindow(1);light.RunW(1,home,true,false);light.Close();
                FastMandarinW.InFreshLab(Path.Combine(SetupFlow.DefaultApp,"options.json"));
                Console.WriteLine("PASS end-to-end lightweight Chinese");return 0;
            }
            var wizard=new SetupWindow(3);
            wizard.RunW(3,home,true,false);wizard.Close();
            string settings=Path.Combine(SetupFlow.DefaultApp,"options.json");
            ReviewW.Check(File.Exists(settings)&&File.ReadAllText(settings).Contains("ShowOnStart")&&File.ReadAllText(settings).Contains("\"QuickMandarin\":0"),"first run offers quick translator");
            File.WriteAllText(settings,"{\"GuideSeen\":true}");
            ExistingTrial.TestCandidates=new[]{SetupFlow.DefaultApp};
            var next=new SetupWindow(3);next.RunW(2,home,false,false);next.Close();
            ReviewW.Check(ResourceStore.InstalledCount==ResourceStore.Packs.Length,"all 40 modules are ready");
            ReviewW.Check(File.ReadAllText(settings)=="{\"GuideSeen\":true}","repair keeps existing preference");
            var done=new SetupWindow(3);done.RunW(2,home,false,true);done.Close();
            ReviewW.Check(!Directory.EnumerateDirectories(SetupFlow.DefaultData,".install-*").Any(),"no loose installation stages");
            var sentinel=Path.Combine(home,"busy");Directory.CreateDirectory(sentinel);
            File.WriteAllText(Path.Combine(sentinel,"my-file"),"untouched");
            bool blocked=false;
            try{SetupFlow.Validate(sentinel,SetupFlow.DefaultData);}catch(ArgumentException){blocked=true;}
            ReviewW.Check(blocked&&File.ReadAllText(Path.Combine(sentinel,"my-file"))=="untouched","nonempty destination refused");
            SetupFlow.FixtureBase=Path.Combine(home,"minimal");
            SetupFlow.CopyShell(SetupFlow.Root,SetupFlow.DefaultApp,SetupFlow.DefaultData);
            ReviewW.Check(File.Exists(Path.Combine(SetupFlow.DefaultApp,"一式.exe"))&&!Directory.Exists(SetupFlow.DefaultData),"app only needs no models");
            Console.WriteLine("PASS all fixture checks");return 0;
        }
    }
    internal sealed partial class SetupWindow {
        internal void EmptyW(){
            ReviewW.Check(!restoring&&appDir.Text==""&&assetDir.Text=="","no drive -> no silent fallback");
            Go();ReviewW.Check(!busy&&!installed,"empty path blocked");
            ChooseUserFolders();ReviewW.Check(appDir.Text.StartsWith(UserFolderForTest+"\\")&&assetDir.Text.StartsWith(UserFolderForTest+"\\")&&assetDir.Text.EndsWith("1.0.0"),"one click user path");
        }
        internal void RunW(int preset,string home,bool fresh,bool ready){
            ReviewW.Check(restoring!=fresh,"setup recognizes fresh vs installed");
            if(restoring){updateProgram.IsChecked=false;UpdateMode();}
            ReviewW.Check(!updating&&appDir.Text==SetupFlow.DefaultApp&&assetDir.Text==SetupFlow.DefaultData,"only isolated destinations");
            foreach(int k in new[]{0,1,3,2}){
                var pp=SetupFlow.Parts(k);
                Console.WriteLine("preset="+k+" components="+pp.Length+" installed="+pp.Sum(x=>x.Size)+" net="+new ResourceChoice().Required(pp));
            }
            var button=levels.Children.OfType<Button>().Single(b=>(int)b.Tag==preset);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            ReviewW.Check(mode==preset&&route.Required(SetupFlow.Parts(preset))==0,"local package and wheel selection");
            ReviewW.Check(desktop.IsChecked==false&&automatic.IsChecked==false,"no shortcut or startup");
            if(ready)ReviewW.Check(SetupFlow.Parts(preset).All(s=>ResourceStore.Has(s.Id)),"reinstall skips all ready packs");
            string key=ready?"ready":fresh?"install":"add";
            ReviewW.Shot(key,(FrameworkElement)Content,706,742);
            int count=0;
            SetupComplete.TestPresentation=delegate(SetupComplete w){
                count++;ReviewW.Shot(key+"-finish",(FrameworkElement)w.Content,570,670);
                w.Close();
            };
            if(fresh){
                start.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));operation.Cancel();WaitW();
                ReviewW.Check(!installed&&!Directory.Exists(appDir.Text),"cancel leaves no partial app");
            }
            var sw=Stopwatch.StartNew();
            start.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));WaitW();
            if(!installed||busy)throw new Exception(note.Text);
            ReviewW.Check(count==1 && bar.Value==100 && SetupFlow.Parts(preset).All(p=>ResourceStore.Has(p.Id)),"wizard "+key+" "+sw.ElapsedMilliseconds+"ms count="+ResourceStore.InstalledCount);
            ReviewW.Check(File.ReadAllText(Path.Combine(appDir.Text,"resources.path")).Trim()==assetDir.Text,"app points to isolated resources");
        }
        void WaitW(){
            var sw=Stopwatch.StartNew();
            while(busy&&sw.Elapsed.TotalMinutes<12){
                var frame=new DispatcherFrame();
                Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{frame.Continue=false;}));
                Dispatcher.PushFrame(frame);Thread.Sleep(6);
            }
        }
    }
}
#endif
