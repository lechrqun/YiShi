// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Threading;

namespace YiShi {
    // Only the selected installation participates. The tray icon, main view and
    // compact tools all share the same persistent Wand HWND, even when hidden.
    internal sealed class UpdateRelay {
        internal static readonly uint Query=Win.RegisterWindowMessage("YiShi.Setup.Ready.1A136B30");
        internal static readonly uint Finish=Win.RegisterWindowMessage("YiShi.Setup.Finish.1A136B30");
        internal const int Ready=0x595101,Tray=0x595102,Busy=0x595103,SaveFailed=0x595104,Call=0x595105,Download=0x595106;
        delegate bool Visit(IntPtr hwnd,IntPtr data);
        [DllImport("user32.dll")]static extern bool EnumWindows(Visit visitor,IntPtr data);
        [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetWindowText(IntPtr hwnd,StringBuilder title,int size);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr hwnd,StringBuilder name,int size);
        [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll",EntryPoint="SendMessageTimeoutW",SetLastError=true)]
        static extern IntPtr SendMessageTimeout(IntPtr hwnd,uint msg,IntPtr wp,IntPtr lp,uint flags,int timeout,out IntPtr answer);
        readonly string folder,data,exe,original,version;
        readonly CancellationToken cancel;
        readonly Action<string,bool> show;
        internal bool Reopen {get;private set;}
        internal bool Minimized {get;private set;}
#if DEV
        internal static bool LegacyFixture;
        internal static Action<string> BeforeSwap;
#endif
        internal UpdateRelay(string app,string resources,string expected,CancellationToken token,Action<string,bool> progress){
            folder=app;data=resources;exe=Path.Combine(app,"一式.exe");
            cancel=token;show=progress;version=expected;
            SetupFlow.CheckIdentity(app,resources,expected);
            original=ExistingTrial.Digest(exe);
        }
        static bool Owns(IntPtr h,int id){
            uint pid;return h!=IntPtr.Zero&&GetWindowThreadProcessId(h,out pid)!=0&&pid==id;
        }
        static IntPtr Find(int pid,out bool dialog){
            IntPtr target=IntPtr.Zero;bool modal=false;
            EnumWindows(delegate(IntPtr h,IntPtr unused){
                if(!Owns(h,pid))return true;
                var s=new StringBuilder(420);
                GetWindowText(h,s,s.Capacity);
                if(s.ToString()==Wand.WindowName)target=h;
                else if(IsWindowVisible(h)){
                    if(s.ToString().EndsWith("一式本地预译",StringComparison.Ordinal))modal=true;
                    GetClassName(h,s,s.Capacity);
                    if(s.ToString()=="#32770")modal=true;
                }
                return true;
            },IntPtr.Zero);
            dialog=modal;return target;
        }
        static int Send(IntPtr h,uint command,int pid){
            IntPtr status;
            if(command==0||!Owns(h,pid)||SendMessageTimeout(h,command,new IntPtr(pid),IntPtr.Zero,3,3000,out status)==IntPtr.Zero)
                throw new ArgumentException("一式暂未响应。请等正在处理的任务完成后再试。");
            return unchecked((int)status.ToInt64());
        }
        static bool SameProcess(Process p,string exe){
            try{return !p.HasExited&&p.SessionId==Process.GetCurrentProcess().SessionId&&Locations.Same(p.MainModule.FileName,exe);}
            catch{return false;}
        }
        Process Target(){
            Process target=null;
            foreach(var p in Process.GetProcessesByName("一式")){
                if(target==null&&SameProcess(p,exe)){
                    bool dialog;if(Find(p.Id,out dialog)!=IntPtr.Zero){target=p;continue;}
                }
                p.Dispose();
            }
            return target;
        }
        bool Legacy(){
#if DEV
            return LegacyFixture;
#else
            return version=="四测"||version=="五测"||System.Text.RegularExpressions.Regex.IsMatch(
                version,@"^六测 R(?:[345]|6[a-kLMNP]?)$");
#endif
        }
        static bool OldAudio(int pid){
#if DEV
            return false;
#else
            try{return CoreSound.MicClients().Active.ContainsKey(pid)||CoreSound.SessionClients(0).Active.ContainsKey(pid);}
            catch{throw new ArgumentException("暂时无法核对旧版的声音状态，请稍后再试。");}
#endif
        }
        static string Explain(int result){
            if(result==Call)return "正在通话、录音或预译。任务结束后会自动更新。";
            if(result==Download)return "一式正在处理资源，完成后会自动更新。";
            return "一式还有任务或对话框。完成任务或关闭对话框后会自动更新。";
        }
        static bool LockedResource(string path){
            try{
                if(!Directory.Exists(path))return false;
                foreach(var file in Directory.EnumerateFiles(path,".install-*.part")){
                    try{using(File.Open(file,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){}}
                    catch(IOException){return true;}
                }
            }catch{}
            return false;
        }
        void Pause(string tip){
            show(tip,false);
            if(cancel.WaitHandle.WaitOne(850))cancel.ThrowIfCancellationRequested();
        }
        void Commit(){
            cancel.ThrowIfCancellationRequested();
            show("正在保存并替换程序，请稍候…",true);
        }
        void LeaveOld(){
            int pending=0;
            for(;;){
                cancel.ThrowIfCancellationRequested();
                using(var p=Target()){
                    if(p==null){
                        if(!ExistingTrial.InUse(folder)){Commit();return;}
                        if(++pending>5)throw new ArgumentException("安装目录仍被占用。请检查是否有其他更新或通话恢复任务，再试一次。");
                        Pause("正在等待旧版释放文件…");continue;
                    }
                    if(!SameProcess(p,exe))continue;
                    bool dialog;IntPtr h=Find(p.Id,out dialog);
                    if(h==IntPtr.Zero)continue;
                    if(File.Exists(Path.Combine(folder,"call-input.restore"))){
                        Pause("请结束通话，等待麦克风恢复。若通话应用已退出，请重新打开它。");continue;
                    }
                    if(LockedResource(data)){Pause(Explain(Download));continue;}
                    int state=Send(h,Query,p.Id);
                    bool legacy=state==0&&Legacy();
                    if(dialog){Pause("请先关闭一式的文件对话框或本地播放器，更新将自动继续。");continue;}
                    if(legacy){
                        if(OldAudio(p.Id)){Pause(Explain(Call));continue;}
                    }else if(state!=Ready&&state!=Tray){
                        if(state!=Call&&state!=Busy&&state!=Download)throw new ArgumentException("未能核对旧版的更新状态，请稍后重试。");
                        Pause(Explain(state));continue;
                    }
                    SetupFlow.CheckIdentity(folder,data,version);
                    if(!SameProcess(p,exe)||!Owns(h,p.Id))continue;
                    Commit();
                    if(legacy){
                        // Historical builds already route WM_CLOSE on the Wand to
                        // Controller.Exit. Never send it to the settings window.
                        if(!Win.PostMessage(h,0x10,IntPtr.Zero,IntPtr.Zero))throw new ArgumentException("旧版未接受更新，请稍后重试。");
                    }else{
                        state=Send(h,Finish,p.Id);
                        if(state==SaveFailed)throw new ArgumentException("旧版未能保存设置，请检查安装目录空间后重试。");
                        if(state!=Ready&&state!=Tray)throw new ArgumentException("一式刚刚开始了新任务，请在结束后重试。");
                    }
                    if(!p.WaitForExit(20000))throw new ArgumentException("旧版仍在收尾，暂未替换。请稍后重试。");
                    Reopen=true;Minimized=state==Tray;
                    for(int i=0;i<45 && ExistingTrial.InUse(folder);i++)Thread.Sleep(100);
                    return;
                }
            }
        }
        internal void Replace(string stage,bool keep){
            cancel.ThrowIfCancellationRequested();
            var seen=new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if(!Package.Inspect(stage,seen)||!seen.Contains("一式.exe")||
                !File.ReadAllBytes(Path.Combine(stage,"files.sha256")).SequenceEqual(File.ReadAllBytes(Path.Combine(SetupFlow.Root,"files.sha256"))))
                throw new ArgumentException("新文件校验未通过，原程序未改动。");
            SetupFlow.CheckIdentity(folder,data,version);
            try{
                LeaveOld();
                SetupFlow.CheckIdentity(folder,data,version);
                if(ExistingTrial.Digest(exe)!=original)throw new ArgumentException("原版本已更改，请重新打开安装包。");
#if DEV
                if(BeforeSwap!=null)BeforeSwap(stage);
#endif
                SetupFlow.Swap(stage,folder,data,keep);
            }catch{
                if(Reopen)try{
                    if(!ExistingTrial.InUse(folder)&&ExistingTrial.Digest(exe)==original)SetupComplete.Reopen(folder,Minimized);
                }catch{}
                throw;
            }
        }
    }
    internal sealed partial class DeskPanel {
        internal bool UpdatingBlocked {get{return quickTask!=null;}}
    }
    internal sealed partial class Studio {
        internal bool UpdateInUse {get{return AudioInUse||MediaLocked||playing!=null||choosingInput||pendingTurn!=null||
            (filmDeck!=null&&filmDeck.IsPlaying);}}
    }
    internal sealed partial class Controller {
        bool leavingForSetup;
        int SetupRequest(bool finish){
            if(leavingForSetup||closed||closing)return UpdateRelay.Busy;
            if(InputLease.Pending||(Room!=null&&Room.UpdateInUse))return UpdateRelay.Call;
            if(ResourceStore.Relocating||VirtualMic.Busy||CudaKit.Installing||FilmHearing.Installing||FilmTools.Installing||
                (downloads!=null&&downloads.Busy))return UpdateRelay.Download;
            if(!CanUpdateNow()||updateView!=null||Menu.BusyEditor||editing!=null||
                (desk!=null&&desk.UpdatingBlocked))return UpdateRelay.Busy;
            int state=InTray?UpdateRelay.Tray:UpdateRelay.Ready;
            if(finish){
                if(!Opt.Save())return UpdateRelay.SaveFailed;
                leavingForSetup=true;
                dispatcher.BeginInvoke(DispatcherPriority.Send,new Action(Exit));
            }
            return state;
        }
    }
}
