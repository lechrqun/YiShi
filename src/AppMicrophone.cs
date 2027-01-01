// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.IO;
namespace YiShi {
    // Normal calls can only assign the capture preference of the selected application.
    internal interface InputPolicy {
        string Get(int process,int role);
        void Set(int process,int role,string id);
    }
    internal sealed class WindowsInput : InputPolicy,IDisposable {
        [DllImport("combase.dll")] static extern int RoInitialize(int type);
        [DllImport("combase.dll")] static extern void RoUninitialize();
        [DllImport("combase.dll",CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int WindowsCreateString(string value,uint length,out IntPtr h);
        [DllImport("combase.dll")] static extern int WindowsDeleteString(IntPtr h);
        [DllImport("combase.dll")] static extern IntPtr WindowsGetStringRawBuffer(IntPtr h,out uint n);
        [DllImport("combase.dll")] static extern int RoGetActivationFactory(IntPtr key,ref Guid iid,out IntPtr factory);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Read(IntPtr self,uint pid,int flow,int role,out IntPtr value);
        [UnmanagedFunctionPointer(CallingConvention.StdCall)] delegate int Write(IntPtr self,uint pid,int flow,int role,IntPtr value);
        IntPtr api;
        bool uninit;
        Read get;Write set;
        static IntPtr H(string value){
            if(String.IsNullOrEmpty(value))return IntPtr.Zero;
            IntPtr h;Marshal.ThrowExceptionForHR(WindowsCreateString(value,(uint)value.Length,out h));return h;
        }
        internal WindowsInput(){
            int hr=RoInitialize(1);uninit=hr>=0;
            if(hr<0 && hr!=unchecked((int)0x80010106))Marshal.ThrowExceptionForHR(hr);
            IntPtr key=IntPtr.Zero;
            try{
                key=H("Windows.Media.Internal.AudioPolicyConfig");
                // The 21H2+ interface is not universal. Require its precise IID and read-back.
                Guid iid=new Guid("ab3d4648-e242-459f-b02f-541c70306324");
                Marshal.ThrowExceptionForHR(RoGetActivationFactory(key,ref iid,out api));
                var slots=Marshal.ReadIntPtr(api);
                get=(Read)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(slots,26*IntPtr.Size),typeof(Read));
                set=(Write)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(slots,25*IntPtr.Size),typeof(Write));
            }catch{Dispose();throw;}finally{if(key!=IntPtr.Zero)WindowsDeleteString(key);}
        }
        public void Dispose(){if(api!=IntPtr.Zero){Marshal.Release(api);api=IntPtr.Zero;}if(uninit){uninit=false;RoUninitialize();}}
        public string Get(int pid,int role){return Preference(pid,1,role);}
        internal string Preference(int pid,int flow,int role){
            IntPtr result=IntPtr.Zero;
            try{
                Marshal.ThrowExceptionForHR(get(api,(uint)pid,flow,role,out result));
                if(result==IntPtr.Zero)return "";
                uint length;var text=WindowsGetStringRawBuffer(result,out length);
                return length==0?"":Marshal.PtrToStringUni(text,checked((int)length));
            }finally{if(result!=IntPtr.Zero)WindowsDeleteString(result);}
        }
        // Explicit troubleshooting only. Remove a specific stale virtual pin.
        // There is no setter for arbitrary application playback devices.
        internal bool ClearCable(int pid,int flow,int role,string expected){
            if(pid<=0||flow<0||flow>1||role<0||role>2||String.IsNullOrEmpty(expected))return false;
            if(!CoreSound.Ports(flow==1).Any(p=>CablePair.IsCable(p)&&AppPins.IsDevice(expected,p.Id)))return false;
            if(Preference(pid,flow,role)!=expected||CoreSound.MicClients().Active.Count!=0||InputLease.Pending)return false;
#if DEV
            return false;
#else
            Marshal.ThrowExceptionForHR(set(api,(uint)pid,flow,role,IntPtr.Zero));
            return String.IsNullOrEmpty(Preference(pid,flow,role));
#endif
        }
        public void Set(int pid,int role,string value){
            if(pid<=0 || role<0 || role>2 || !AppInputPlan.Valid(value))throw new ArgumentException();
            var text=H(value);
            try{Marshal.ThrowExceptionForHR(set(api,(uint)pid,1,role,text));}
            finally{if(text!=IntPtr.Zero)WindowsDeleteString(text);}
        }
    }
    internal sealed class AppInputPlan {
        internal const string Prefix=@"\\?\SWD#MMDEVAPI#",Suffix="#{2eef81be-33fa-4800-9670-1cd474972c3f}";
        public string Client,Wire,Key;
        public int Pid;
        public long Birth;
        public string[] Before;
        // The in-memory comparison retains the exact values read before the
        // call. A pre-pinned cable should return to "follow system" on hangup.
        string[] initial;
        internal bool ReadForCall(InputPolicy api){
            initial=Enumerable.Range(0,3).Select(i=>api.Get(Pid,i)).ToArray();
            Before=initial.Select(x=>Equal(x,Wire)?"":x).ToArray();
            if(!Good())throw new InvalidOperationException("无法安全记录原麦克风，请先点声音排查。");
            return initial.Any(x=>Equal(x,Wire));
        }
        internal static bool Equal(string x,string y){return String.Equals(x,y,StringComparison.OrdinalIgnoreCase);}
        internal static bool Valid(string value){
            if(value=="")return true;
            if(value==null || !value.StartsWith(Prefix+"{0.0.1.00000000}.",StringComparison.OrdinalIgnoreCase) || !value.EndsWith(Suffix,StringComparison.OrdinalIgnoreCase))return false;
            string id=value.Substring(Prefix.Length,value.Length-Prefix.Length-Suffix.Length);
            Guid g;return Guid.TryParseExact(id.Substring(id.IndexOf("}.",StringComparison.Ordinal)+2),"B",out g);
        }
        internal bool Good(){
            return !String.IsNullOrEmpty(Wire) && Valid(Wire) && Before!=null && Before.Length==3 && Before.All(x=>Valid(x)&&!Equal(x,Wire));
        }
        internal void Read(InputPolicy api){
            Before=Enumerable.Range(0,3).Select(i=>api.Get(Pid,i)).ToArray();
            if(!Good())throw new InvalidOperationException("该应用已固定虚拟麦克风，或旧输入无法安全还原。请先在音量合成器中改回默认。");
        }
        internal bool Selected(InputPolicy api){
            return Enumerable.Range(0,3).All(i=>Equal(api.Get(Pid,i),Wire));
        }
        internal void Switch(InputPolicy api){
            if(!Good()||!Enumerable.Range(0,3).All(i=>Equal(api.Get(Pid,i),(initial??Before)[i])))throw new InvalidOperationException("应用输入已变化，请重新选择。");
            for(int i=0;i<3;i++){
                string old=api.Get(Pid,i);
                if(Equal(old,Wire))continue; // Some Windows versions alias roles.
                if(!Equal(old,Before[i]))throw new InvalidOperationException("应用输入已被修改。");
                api.Set(Pid,i,Wire);
            }
            if(!Selected(api))throw new InvalidOperationException("Windows 未应用切换。");
        }
        internal bool Restore(InputPolicy api,int id){
            if(!Good())return false;
            for(int i=2;i>=0;i--){
                // Preserve a manual change, even if another role has not changed.
                if(Equal(api.Get(id,i),Wire))api.Set(id,i,Before[i]);
            }
            return Enumerable.Range(0,3).All(i=>!Equal(api.Get(id,i),Wire));
        }
    }
    internal sealed class MicClient {
        internal int Pid;
        internal long Birth;
        internal string Path,Label;
        internal bool Recent,Active;
        internal static bool Allowed(string name){
            return !new[]{"chrome","msedge","firefox","opera","brave","msedgewebview2","svchost","explorer","audiodg","runtimebroker","systemsettings","一式","yishi.dev","yishi","shellexperiencehost"}.Contains(name.ToLowerInvariant());
        }
        internal static bool IsChat(string name){
            return name.Equals("Weixin",StringComparison.OrdinalIgnoreCase)||name.Equals("WeChat",StringComparison.OrdinalIgnoreCase);
        }
        internal static readonly int Session=Process.GetCurrentProcess().SessionId;
        internal static MicClient Inspect(int pid){
            try{
                using(var p=Process.GetProcessById(pid)){
                    if(p.SessionId!=Session || !Allowed(p.ProcessName))return null;
                    string file=p.MainModule.FileName;
                    string label=IsChat(p.ProcessName)?"微信":p.ProcessName;
                    if(!IsChat(p.ProcessName)){
                        string title=FileVersionInfo.GetVersionInfo(file).ProductName;
                        if(!String.IsNullOrWhiteSpace(title)&&title.Length<25&&!title.Any(Char.IsControl))label=title;
                    }
                    if(label.Length>24)label=label.Substring(0,23)+"…";
                    return new MicClient{Pid=p.Id,Birth=p.StartTime.ToUniversalTime().Ticks,Path=file,Label=label};
                }
            }catch{return null;}
        }
        internal static bool Same(int id,long birth,string path){
            try{using(var p=Process.GetProcessById(id))return p.StartTime.ToUniversalTime().Ticks==birth && AppInputPlan.Equal(path,p.MainModule.FileName);}
            catch{return false;}
        }
        internal static List<MicClient> Clients(MicSessions live){
            var ids=new HashSet<int>(live.Seen);
            foreach(var name in new[]{"Weixin","WeChat"})foreach(var p in Process.GetProcessesByName(name))using(p){ids.Add(p.Id);}
            var all=new List<MicClient>();
            foreach(int id in ids){
                var x=Inspect(id);if(x==null)continue;
                x.Recent=live.Seen.Contains(id);x.Active=live.Active.ContainsKey(id);all.Add(x);
            }
            return all.OrderByDescending(c=>c.Active).ThenByDescending(c=>c.Recent)
                .GroupBy(c=>c.Path,StringComparer.OrdinalIgnoreCase).Select(g=>g.First())
                .OrderByDescending(c=>c.Label=="微信").ThenByDescending(c=>c.Recent).ThenBy(c=>c.Label).ToList();
        }
    }
    internal sealed class MicSessions {
        internal readonly HashSet<int> Seen=new HashSet<int>();
        internal readonly Dictionary<int,HashSet<string>> Active=new Dictionary<int,HashSet<string>>();
        internal void Add(int pid,string endpoint,bool active){
            if(pid>0)Seen.Add(pid);
            if(!active)return;
            HashSet<string> list;if(!Active.TryGetValue(pid,out list))Active[pid]=list=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            list.Add(endpoint);
        }
        internal bool OtherPlayback(int self,Func<string,bool> isCable){
            return Active.Any(x=>x.Key!=self && x.Value.Any(isCable));
        }
        internal bool Uses(string id){return Active.Values.Any(a=>a.Contains(id));}
        internal bool Target(int pid,string path){
            if(pid<=0)return false;
            try{using(var p=Process.GetProcessById(pid))return AppInputPlan.Equal(p.MainModule.FileName,path);}
            catch{return false;}
        }
        internal int State(string path,string mic){
            return Check(mic,pid=>Target(pid,path));
        }
        // 0 waiting, 1 the selected app alone uses this line, -1 conflict.
        internal int Check(string mic,Func<int,bool> chosen){
            bool yes=false;
            foreach(var row in Active){
                bool owner=chosen(row.Key),onWire=row.Value.Contains(mic);
                if(onWire&&!owner || owner&&(!onWire||row.Value.Count!=1))return -1;
                if(onWire&&owner)yes=true;
            }
            return yes?1:0;
        }
    }
    internal static partial class CoreSound {
        internal static MicSessions MicClients(){return SessionClients(1);}
        internal static MicSessions SessionClients(int flow){
            var result=new MicSessions();Enumeration items=null;Endpoints ends=null;
            try{
                items=(Enumeration)new Devices();items.List(flow,1,out ends);
                uint n;ends.Count(out n);
                for(uint i=0;i<n;i++){
                    Endpoint device=null;object manager=null;SessionList sessions=null;
                    try{
                        ends.Item(i,out device);string id;device.Id(out id);
                        var iid=typeof(SessionManager).GUID;device.Activate(ref iid,23,IntPtr.Zero,out manager);
                        ((SessionManager)manager).Sessions(out sessions);
                        int count;sessions.Count(out count);
                        for(int k=0;k<count;k++){
                            object obj=null;
                            try{
                                sessions.Get(k,out obj);var session=(SessionInfo)obj;int state;session.State(out state);
                                uint pid;int status=session.ProcessId(out pid);
                                result.Add(status==0?(int)pid:0,id,state==1);
                            }finally{Drop(obj);}
                        }
                    }finally{Drop(sessions);Drop(manager);Drop(device);}
                }
                return result;
            }finally{Drop(ends);Drop(items);}
        }
    }
}
