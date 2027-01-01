// SPDX-License-Identifier: GPL-3.0-only
// VB-CABLE is a separate VB-Audio product. Nothing here runs at application startup.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;

namespace YiShi {
    internal sealed class MicState {
        internal List<CablePair> Pairs;
        internal bool Partial,Conflict,Restart;
        internal string InUse;
        internal CablePair Pair {get{return Pairs.Count==0?null:Pairs[0];}}
        internal bool CanInstall {get{return Pair==null && !Partial && !Restart;}}
        internal static MicState Inspect(List<AudioPort> play,List<AudioPort> record,Func<string,bool,string> resolve,
            bool service,bool restart,string wanted){
            var all=CablePair.Find(play,record);
            string[] defaults={"","@communications"};
            var renders=defaults.Select(r=>resolve(r,false)).ToArray();
            var mics=defaults.Select(r=>resolve(r,true)).ToArray();
            Func<CablePair,bool> shared=x=>renders.Any(id=>x.SharesOutput(play,id))||mics.Contains(x.Receive.Id);
            var state=new MicState{
                Pairs=all.OrderBy(x=>shared(x)).ThenByDescending(x=>x.Receive.Id==wanted)
                    .ThenByDescending(x=>String.Equals(x.Receive.Description,"CABLE Output",StringComparison.OrdinalIgnoreCase)).ToList(),
                Partial=service||play.Concat(record).Any(CablePair.IsCable),Restart=restart
            };
            var pair=state.Pair;
            if(pair!=null){
                state.Conflict=shared(pair) || renders.Any(String.IsNullOrEmpty) || mics.Any(String.IsNullOrEmpty);
                bool output=renders.Any(id=>pair.SharesOutput(play,id)),input=mics.Contains(pair.Receive.Id);
                state.InUse=input&&output?"扬声器和麦克风":input?"麦克风":output?"扬声器":"声音设备";
            }
            return state;
        }
        internal static MicState Detect(string wanted){
            return Inspect(CoreSound.Ports(false),CoreSound.Ports(true),CoreSound.Resolve,VirtualMic.ServicePresent(),
                VirtualMic.RestartPending(),wanted);
        }
        internal string Summary{
            get{
                if(Restart)return "请重启电脑后再检查";
                if(Pair!=null)return Conflict?"需要检查系统声音设置":"一式已匹配虚拟麦克风";
                return Partial?"检测到驱动，线路暂不可用":"尚未安装虚拟麦克风";
            }
        }
    }

    internal static class VirtualMic {
        internal const string Site="https://vb-audio.com/Cable/";
        internal const string License="https://vb-audio.com/Services/licensing.htm";
        internal const string Donate="https://shop.vb-audio.com/en/win-apps/11-vb-cable.html";
        internal const string Source="https://download.vb-audio.com/Download_CABLE/VBCABLE_Driver_Pack46.zip";
        internal const string Digest="BC44E8974191A5A2427D6C979E2DAB08DBB09925F3F435DFA2F0BA3E45B6EB90";
        const string SetupDigest="734C35DFA6D98F48782A451633CEB471166EC70D60482FD89A1123D0EE3C4F41";
        const string CatalogDigest="5D24C17858B49AD83BB856C66C24C5C2AECDB89CBAAE2F8179C15D351124FA9F";
        const int Size=1324680;
        const string Program="VBCABLE_Setup_x64.exe";
        static int gate;
        internal static bool Busy {get{return Volatile.Read(ref gate)!=0;}}
        [DllImport("kernel32.dll")]static extern ulong GetTickCount64();
        static string Marker {get{return Path.Combine(Locations.SettingsRoot,"vb46.restart");}}
        internal static bool SameBoot(long stamp,long now,ulong uptime){
            // Clock changes must not cause a permanent lockout.
            return stamp>0 && stamp<=now && (ulong)(now-stamp)<=uptime;
        }
        internal static bool RestartPending(){
            try{
                long stamp;
                return File.Exists(Marker)&&new FileInfo(Marker).Length<32 &&
                    long.TryParse(File.ReadAllText(Marker),out stamp) &&
                    SameBoot(stamp,DateTime.UtcNow.Ticks/10000,GetTickCount64());
            }catch{return false;}
        }
        internal static bool ServicePresent(){
            try{
                using(var key=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\VBAudioVACMME",false))return key!=null;
            }catch{return false;}
        }
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct FileSubject {
            public uint Size;
            public IntPtr Path,Handle,Subject;
        }
        [StructLayout(LayoutKind.Sequential)]
        struct TrustData {
            public uint Size;
            public IntPtr Policy,Sip;
            public uint Ui,Revocation,Choice;
            public IntPtr File;
            public uint Action;
            public IntPtr State,Url;
            public uint Flags,Context;
            public IntPtr Settings;
        }
        [DllImport("wintrust.dll",ExactSpelling=true)]
        static extern int WinVerifyTrust(IntPtr owner,ref Guid action,ref TrustData data);
        internal static bool Trusted(string path){
            var action=new Guid("00AAC56B-CD44-11D0-8CC2-00C04FC295EE");
            var subject=new FileSubject{Size=(uint)Marshal.SizeOf(typeof(FileSubject)),Path=Marshal.StringToCoTaskMemUni(path)};
            IntPtr ptr=IntPtr.Zero;
            try{
                ptr=Marshal.AllocHGlobal((int)subject.Size);
                Marshal.StructureToPtr(subject,ptr,false);
                // No trust dialog, including on failure. Use the local signature cache.
                var data=new TrustData{Size=(uint)Marshal.SizeOf(typeof(TrustData)),Ui=2,Choice=1,File=ptr,Flags=0x1000};
                return WinVerifyTrust(new IntPtr(-1),ref action,ref data)==0;
            }finally{
                Marshal.FreeCoTaskMem(subject.Path);if(ptr!=IntPtr.Zero)Marshal.FreeHGlobal(ptr);
            }
        }
        internal static byte[] ReadArchive(Stream src,CancellationToken stop,Action<int> show){
            var bytes=new byte[Size];int pos=0;
            while(pos<Size){
                stop.ThrowIfCancellationRequested();
                int count=src.Read(bytes,pos,Math.Min(65536,Size-pos));
                if(count==0)throw new InvalidDataException();
                pos+=count;show(pos*88/Size);
            }
            if(src.ReadByte()!=-1)throw new InvalidDataException();
            stop.ThrowIfCancellationRequested();
            using(var sha=SHA256.Create()){
                if(BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","")!=Digest)throw new InvalidDataException();
            }
            return bytes;
        }
        static byte[] Acquire(string local,CancellationToken stop,Action<int> show){
            stop.ThrowIfCancellationRequested();
            if(local!=null){
                if(!Locations.Local(local)||!File.Exists(local)||new FileInfo(local).Length!=Size)throw new InvalidDataException();
                using(var f=File.OpenRead(local))return ReadArchive(f,stop,show);
            }
            // Older csc applications can otherwise default to TLS 1.0 on current Windows.
            if((int)ServicePointManager.SecurityProtocol!=0 && (ServicePointManager.SecurityProtocol & SecurityProtocolType.Tls12)==0)
                ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            var req=(HttpWebRequest)WebRequest.Create(Source);
            req.Method="GET";req.UserAgent="YiShi/1.0.0 (Windows; VB-CABLE opt-in)";
            req.AllowAutoRedirect=false;req.Timeout=30000;req.ReadWriteTimeout=30000;
            req.UseDefaultCredentials=false;req.CookieContainer=null;
            using(stop.Register(req.Abort))
            using(var response=(HttpWebResponse)req.GetResponse()){
                if(response.ResponseUri.AbsoluteUri!=Source || response.StatusCode!=HttpStatusCode.OK ||
                    (response.ContentLength>=0 && response.ContentLength!=Size))throw new InvalidDataException();
                using(var stream=response.GetResponseStream())return ReadArchive(stream,stop,show);
            }
        }
        static void Signed(string file,string digest){
            using(var stream=File.OpenRead(file))using(var sha=SHA256.Create()){
                if(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","")!=digest||!Trusted(file))
                    throw new InvalidDataException();
            }
        }
        static int Launch(ProcessStartInfo info){
            var receipt=DriverDefaults.Before();bool launched=false;
            try{
                using(var p=Process.Start(info)){
                    if(p==null)throw new IOException("无法打开 VB-Audio 安装程序");
                    launched=true;p.WaitForExit();return p.ExitCode;
                }
            }finally{
                if(launched)DriverDefaults.Resume(false);
                else DriverDefaults.Cancel(receipt);
            }
        }
        // Do not expose a launch path or arbitrary arguments in the public app.
        static int Prepare(string local,string parent,bool manual,CancellationToken stop,Action<int> show,
                           Func<ProcessStartInfo,int> run,Func<bool> mayInstall){
            byte[] bytes=Acquire(local,stop,show);
            if(!Locations.Local(parent))throw new IOException("本地临时目录不可用");
            string stage=Path.Combine(parent,"YiShi-Mic-"+Guid.NewGuid().ToString("N"));
            if(Directory.Exists(stage)||File.Exists(stage))throw new IOException();
            var files=new List<string>();var locks=new List<FileStream>();
            Directory.CreateDirectory(stage);
            try{
                if(!Locations.Local(stage))throw new IOException();
                using(var zip=new ZipArchive(new MemoryStream(bytes,false),ZipArchiveMode.Read)){
                    if(zip.Entries.Count!=31 || zip.Entries.Sum(e=>e.Length)!=3475230)throw new InvalidDataException();
                    foreach(var e in zip.Entries){
                        stop.ThrowIfCancellationRequested();
                        if(!Package.Relative(e.FullName)||e.FullName!=e.Name)throw new InvalidDataException();
                        string to=Path.Combine(stage,e.Name);
                        using(var f=new FileStream(to,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                            files.Add(to);
                            using(var z=e.Open())z.CopyTo(f);
                            if(f.Length!=e.Length)throw new InvalidDataException();
                        }
                        locks.Add(File.Open(to,FileMode.Open,FileAccess.Read,FileShare.Read));
                    }
                }
                show(91);stop.ThrowIfCancellationRequested();
                string exe=Path.Combine(stage,Program);
                Signed(exe,SetupDigest);
                Signed(Path.Combine(stage,"vbaudio_cable64_win10.cat"),CatalogDigest);
                if(!Trusted(Path.Combine(stage,"vbaudio_cable64_win10.sys")))throw new InvalidDataException();
                if(!Locations.Local(stage)||Directory.GetFileSystemEntries(stage).Length!=files.Count)throw new InvalidDataException();
                if(!mayInstall())throw new InvalidOperationException("设备或通话状态发生变化，请重新检查。");
                stop.ThrowIfCancellationRequested();
                show(96);
                var start=new ProcessStartInfo{FileName=exe,WorkingDirectory=stage,UseShellExecute=true,Verb="runas",
                    Arguments=manual?"":"-i -h",ErrorDialog=false};
                stop.ThrowIfCancellationRequested();
                return run(start);
            }finally{
                foreach(var f in locks)f.Dispose();
                // Only clean our own fixed set. Never follow directory links or walk unknown files.
                if(Locations.Local(stage)){
                    foreach(string file in files)try{File.Delete(file);}catch{}
                    try{Directory.Delete(stage,false);}catch{}
                }
            }
        }
        internal static int Install(string local,bool manual,CancellationToken stop,Action<int> show,Func<bool> idle){
            if(Interlocked.CompareExchange(ref gate,1,0)!=0)throw new InvalidOperationException("虚拟麦克风正在安装。");
            try{
                if(!Environment.Is64BitOperatingSystem || !Environment.Is64BitProcess)throw new PlatformNotSupportedException();
                using(var mutex=new Mutex(false,@"Local\YiShi_VBCable46_Setup")){
                    try{if(!mutex.WaitOne(0))throw new InvalidOperationException("已有安装程序正在运行。");}
                    catch(AbandonedMutexException){}
                    try{
                        Func<bool> safe=()=>idle()&&MicState.Detect(null).CanInstall;
                        if(!safe())throw new InvalidOperationException("请停止通话翻译后重新检测设备。");
                        int code=Prepare(local,ResourceStore.Home,
                            manual,stop,show,Launch,safe);
                        if(ServicePresent() || MicState.Detect(null).Pair!=null){
                            try{File.WriteAllText(Marker,(DateTime.UtcNow.Ticks/10000).ToString());}catch{}
                            show(100);
                        }
                        return code;
                    }finally{mutex.ReleaseMutex();}
                }
            }finally{Volatile.Write(ref gate,0);}
        }
#if DEV
        internal static int VerifyOnly(string path,string parent,bool manual,CancellationToken token,Action<int> status,
                                      Func<ProcessStartInfo,int> simulate,Func<bool> idle){
            return Prepare(path,parent,manual,token,status,simulate,idle);
        }
#endif
    }
}
