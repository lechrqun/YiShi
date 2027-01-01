// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace YiShi {
    internal sealed partial class InputLease {
        const string Watch="--watch-call-input";
        static string Journal {get{return Path.Combine(Locations.SettingsRoot,"call-input.restore");}}
        internal static bool Pending {get{return File.Exists(Journal);}}
        static readonly byte[] Entropy=Encoding.ASCII.GetBytes("YiShi.local.input.v1");
        internal readonly AppInputPlan Plan;
        internal readonly string Mic,Label;
        readonly Stopwatch age=Stopwatch.StartNew();
        internal bool Connected;
        internal bool Existing {get{return Plan.Key==null;}}
        bool joined;
        internal static InputLease Join(MicClient client,string mic){
            // Do not change an active input. If Windows has an explicit pin
            // to this cable, queue its return to "follow system" for hangup.
            var p=new AppInputPlan{Client=client.Path,Pid=client.Pid,Birth=client.Birth};
            var lease=new InputLease(p,mic,client.Label);
            if(lease.Check()!=1)throw new InvalidOperationException("通话的麦克风已变化，请重新确认。");
            if(Pending)return lease;
            p.Wire=AppInputPlan.Prefix+mic+AppInputPlan.Suffix;
            try{
                using(var api=new WindowsInput())if(!p.ReadForCall(api))return lease;
            }catch{return lease;} // App-internal selection, not managed by Windows.
            if(!MicClient.Same(client.Pid,client.Birth,client.Path))throw new InvalidOperationException("应用已变化，请刷新。");
            p.Key=Guid.NewGuid().ToString("N");
            lease.joined=true;
            Save(p);
            try{lease.WatchOwner();return lease;}
            catch{lease.End();throw;}
        }
        internal long LastActive=-1;
        Process helper;
        EventWaitHandle finished;
        bool closed;
        InputLease(AppInputPlan plan,string mic,string label){Plan=plan;Mic=mic;Label=label;}
        static string Event(string key,string kind){return @"Local\YiShi.Call."+key+"."+kind;}
        static void Save(AppInputPlan p){
            if(!Locations.Local(Journal))throw new IOException();
            byte[] b=ProtectedData.Protect(Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(p)),Entropy,DataProtectionScope.CurrentUser);
            using(var fs=new FileStream(Journal,FileMode.CreateNew,FileAccess.Write,FileShare.None)){fs.Write(b,0,b.Length);fs.Flush(true);}
        }
        internal static AppInputPlan Load(){
            if(!Pending)return null;
            if(!Locations.Local(Journal)||new FileInfo(Journal).Length>32768)throw new IOException();
            var data=ProtectedData.Unprotect(File.ReadAllBytes(Journal),Entropy,DataProtectionScope.CurrentUser);
            var p=new JavaScriptSerializer().Deserialize<AppInputPlan>(Encoding.UTF8.GetString(data));
            Guid id;
            if(p==null || !p.Good() || !Guid.TryParseExact(p.Key,"N",out id) || String.IsNullOrEmpty(p.Client) ||
               !Path.IsPathRooted(p.Client) || !p.Client.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
            return p;
        }
        static int[] Candidates(AppInputPlan p){
            if(MicClient.Same(p.Pid,p.Birth,p.Client))return new[]{p.Pid};
            var result=new System.Collections.Generic.List<int>();
            foreach(var proc in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(p.Client))){
                using(proc)try{
                    if(proc.SessionId==MicClient.Session && AppInputPlan.Equal(proc.MainModule.FileName,p.Client))result.Add(proc.Id);
                }catch{}
            }
            return result.ToArray();
        }
        // Windows needs a live PID to restore an application-specific input.
        // An exited client must not block troubleshooting unrelated audio.
        internal static string NeedsRelaunch(){
            if(!Pending)return "";
            try{
                var p=Load();
                if(p==null||Candidates(p).Length!=0)return "";
                string app=Path.GetFileNameWithoutExtension(p.Client);
                return MicClient.IsChat(app)?"微信":app;
            }catch{return "";}
        }
        internal static bool Recover(string expected){
            try{
                using(var mutex=new Mutex(false,@"Local\YiShi.RestoreInput.1")){
                    try{if(!mutex.WaitOne(900))return false;}catch(AbandonedMutexException){}
                    try{
                        var p=Load();if(p==null || p.Key!=expected)return true;
                        string mic=p.Wire.Substring(AppInputPlan.Prefix.Length,p.Wire.Length-AppInputPlan.Prefix.Length-AppInputPlan.Suffix.Length);
                        if(CoreSound.MicClients().Uses(mic))return false;
                        // If a headset was unplugged, prefer the current real
                        // system device to a dead application-specific pin.
                        var ports=CoreSound.Ports(true);
                        if(ports.Any(x=>SoundMap.IsReal(x)&&x.Id==CoreSound.DefaultId(true,1))){
                            for(int i=0;i<3;i++)if(p.Before[i]!=""&&!ports.Any(x=>SoundMap.IsReal(x)&&AppPins.IsDevice(p.Before[i],x.Id)))p.Before[i]="";
                        }
                        using(var api=new WindowsInput()){
                            foreach(int pid in Candidates(p)){
                                try{
                                    using(var proc=Process.GetProcessById(pid)){
                                        var start=proc.StartTime.ToUniversalTime().Ticks;
                                        if(!MicClient.Same(pid,start,p.Client))continue;
                                        if(CoreSound.MicClients().Uses(mic))return false;
                                        if(!p.Restore(api,pid))continue;
                                        if(!MicClient.Same(pid,start,p.Client))continue;
                                        File.Delete(Journal);return true;
                                    }
                                }catch{}
                            }
                        }
                        return false;
                    }finally{mutex.ReleaseMutex();}
                }
            }catch{return false;}
        }
        internal static void Resume(){
            if(!Pending)return;
            ThreadPool.QueueUserWorkItem(delegate{
                try{
                    var p=Load();if(p==null)return;
                    // A previous helper may still be waiting for the call to release its input.
                    EventWaitHandle handle;
                    if(EventWaitHandle.TryOpenExisting(Event(p.Key,"ready"),out handle)){handle.Dispose();return;}
                    int attempts=0;
                    while(Pending && !Recover(p.Key))Thread.Sleep(++attempts<20?200:2000);
                }catch{}
            });
        }
        void WatchOwner(){
            using(var current=Process.GetCurrentProcess())
            using(var ready=new EventWaitHandle(false,EventResetMode.ManualReset,Event(Plan.Key,"ready"))){
                finished=new EventWaitHandle(false,EventResetMode.ManualReset,Event(Plan.Key,"done"));
                helper=Process.Start(new ProcessStartInfo(current.MainModule.FileName,Watch+" "+current.Id+" "+Plan.Key){
                    CreateNoWindow=true,UseShellExecute=false,WindowStyle=ProcessWindowStyle.Hidden,WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory
                });
                if(!ready.WaitOne(4500)||helper==null || helper.HasExited)throw new IOException("恢复助手没有就绪，未切换。");
            }
        }
        internal static bool IsGuard(string[] args){return args.Length>0 && args[0]==Watch;}
        internal static int Guard(string[] args){
            // No path, PID to modify, or preferred device is accepted from the command line.
            try{
                int owner;Guid key;
                if(args.Length!=3 || !Int32.TryParse(args[1],out owner) || !Guid.TryParseExact(args[2],"N",out key))return 2;
                var p=Load();if(p==null||p.Key!=args[2])return 3;
                using(var self=Process.GetCurrentProcess())
                using(var main=Process.GetProcessById(owner))
                using(var ready=EventWaitHandle.OpenExisting(Event(p.Key,"ready")))
                using(var signal=EventWaitHandle.OpenExisting(Event(p.Key,"done"))){
                    if(self.Id==owner || self.SessionId!=main.SessionId || !AppInputPlan.Equal(main.MainModule.FileName,self.MainModule.FileName))return 4;
                    ready.Set();
                    while(!signal.WaitOne(180) && !main.HasExited && Pending){}
                    if(!Pending)return 0;
                    int missing=0,checks=0;
                    while(Pending){
                        try{
                            var current=Load();if(current==null || current.Key!=p.Key)return 0;
                            string pin=p.Wire.Substring(AppInputPlan.Prefix.Length,p.Wire.Length-AppInputPlan.Prefix.Length-AppInputPlan.Suffix.Length);
                            // Never switch back to raw audio in a live call.
                            // Once the recording session closes, restore on the first poll.
                            if(CoreSound.MicClients().Uses(pin)){missing=0;checks=0;}
                            else{
                                if(Recover(p.Key))return 0;
                                if(++missing>=24 && main.HasExited)break;
                            }
                        }catch{if(++missing>=24 && main.HasExited)break;}
                        Thread.Sleep(++checks<16?180:1000);
                    }
                }
                return Pending?5:0;
            }catch{return 6;}
        }
        internal bool Switching;
        long firstReal=-1;
        internal static int Transition(int state,bool occupied,long last,long now,ref long start){
            // A client may keep its old stream alive until it reopens the mic.
            if(state==-1 && !occupied && last<0 && start<0)start=now;
            if(start>=0 && last<0 && state!=1 && !occupied)
                return now-start<12000?0:-3;
            return state;
        }
        internal static InputLease Begin(MicClient client,string mic){
            if(Pending)throw new InvalidOperationException("上次通话还在恢复输入，请先挂断并打开原应用。");
            var live=CoreSound.MicClients();
            if(!MicClient.Same(client.Pid,client.Birth,client.Path))throw new InvalidOperationException("应用已重启，请刷新列表。");
            if(live.Uses(mic))throw new InvalidOperationException("虚拟线路已在使用，请点接通译声。");
            if(!client.Active && live.State(client.Path,mic)!=0)throw new InvalidOperationException("通话刚刚接入，请重新确认当前应用。");
            var p=new AppInputPlan{Client=client.Path,Pid=client.Pid,Birth=client.Birth,Wire=AppInputPlan.Prefix+mic+AppInputPlan.Suffix,Key=Guid.NewGuid().ToString("N")};
            var lease=new InputLease(p,mic,client.Label);
            using(var api=new WindowsInput()){
                p.ReadForCall(api);
                var real=CoreSound.Ports(true).Where(x=>!CoreSound.Follows(x.Id)&&!CoreSound.VirtualOutput(x)).Select(x=>AppInputPlan.Prefix+x.Id+AppInputPlan.Suffix);
                if(p.Before.Any(x=>x!=""&&!real.Any(y=>AppInputPlan.Equal(x,y))))throw new InvalidOperationException("原麦克风不是可用的实体输入，请先在音量合成器中检查。");
                Save(p);
                try{
                    lease.WatchOwner();
                    var confirmation=CoreSound.MicClients();
                    if(!MicClient.Same(p.Pid,p.Birth,p.Client) || confirmation.Uses(mic) ||
                       !client.Active && confirmation.State(p.Client,mic)!=0)throw new IOException();
                    if(client.Active){lease.Switching=true;lease.firstReal=lease.age.ElapsedMilliseconds;}
                    p.Switch(api);
                    return lease;
                }catch{lease.End();throw;}
            }
        }
        #if DEV
        internal Func<int> SimulatedInput;
        internal static InputLease Fixture(Func<int> source,bool managed=false){
            return new InputLease(new AppInputPlan{Client="call-fixture",Key=managed?"fixture":null},"simulated","通话样例"){SimulatedInput=source};
        }
#endif
        internal int Check(){
#if DEV
            if(SimulatedInput!=null)return closed?-2:SimulatedInput();
#endif
            if(closed||!MicClient.Same(Plan.Pid,Plan.Birth,Plan.Client))return -2;
            if(Existing)return CoreSound.MicClients().State(Plan.Client,Mic);
            if(helper==null || helper.HasExited || !Pending)return -2;
            if(!joined)using(var api=new WindowsInput())if(!Plan.Selected(api))return -2;
            var inputs=CoreSound.MicClients();
            int state=Transition(inputs.State(Plan.Client,Mic),inputs.Uses(Mic),LastActive,age.ElapsedMilliseconds,ref firstReal);
            Switching=state==0 && firstReal>=0 && LastActive<0;
            return state;
        }
        internal static bool Expired(long milliseconds,long last){
            // Only called when there is NO recording session. A previously
            // connected app has hung up. Never re-arm on its next call.
            return last>=0 || milliseconds>=120000;
        }
        internal bool TimedOut {get{return Expired(age.ElapsedMilliseconds,LastActive);}}
        internal void MarkActive(){LastActive=age.ElapsedMilliseconds;Connected=true;}
        internal bool End(){
            if(closed)return !Pending;
            closed=true;
#if DEV
            if(SimulatedInput!=null)return true;
#endif
            if(Existing)return true;
            bool restored=Recover(Plan.Key);
            bool guardAlive=false;try{guardAlive=helper!=null&&!helper.HasExited;}catch{}
            if(finished!=null){finished.Set();finished.Dispose();}
            if(!restored && !guardAlive)Resume();
            if(helper!=null)helper.Dispose();
            return restored;
        }
    }
}
