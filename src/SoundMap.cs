// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Text;
using System.Security.Cryptography;
using System.Web.Script.Serialization;
namespace YiShi {
    internal interface SoundPolicy {
        List<AudioPort> Ports(bool mic);
        string Read(bool mic,int role);
        void Select(bool mic,int role,string id);
        bool Recording();
        int Level(string id,out bool mute);
    }
    internal sealed class WindowsSoundPolicy:SoundPolicy {
        public List<AudioPort> Ports(bool mic){return CoreSound.Ports(mic);}
        public string Read(bool mic,int role){return CoreSound.DefaultId(mic,role);}
        public bool Recording(){return CoreSound.MicClients().Active.Count!=0;}
        public int Level(string id,out bool mute){return CoreSound.Volume(id,out mute);}
        public void Select(bool mic,int role,string id){
#if DEV
            throw new InvalidOperationException("测试版禁止更改真实设备");
#else
            CoreSound.ChooseReal(id,mic,role);
#endif
        }
    }
    // Roles 0..2 are console, multimedia and communications. Inputs follow outputs.
    // No call path writes a system default. Only the user's repair action and
    // recovery of a known pre-installation selection can change these values.
    internal sealed class SoundMap {
        internal readonly SoundPolicy Api;
        internal readonly string[] Defaults;
        internal readonly List<AudioPort> Outputs,Inputs;
        static readonly object change=new object();
        internal SoundMap(SoundPolicy api){
            Api=api;Outputs=api.Ports(false);Inputs=api.Ports(true);
            Defaults=Enumerable.Range(0,6).Select(i=>api.Read(i>=3,i%3)??"").ToArray();
        }
        internal static bool IsReal(AudioPort p){return p!=null&&!CoreSound.Follows(p.Id)&&!CoreSound.VirtualOutput(p);}
        internal AudioPort Get(int index,string id){return (index<3?Outputs:Inputs).FirstOrDefault(x=>!CoreSound.Follows(x.Id)&&x.Id==id);}
        internal AudioPort Current(int index){return Get(index,Defaults[index]);}
        internal bool Problem(int index){return !IsReal(Current(index));}
        internal bool Problems(bool mic){return Enumerable.Range(mic?3:0,3).Any(Problem);}
        internal AudioPort Suggest(bool mic){
            int b=mic?3:0;
            foreach(int i in new[]{b+1,b})if(!Problem(i))return Current(i);
            return (mic?Inputs:Outputs).Where(IsReal).OrderByDescending(p=>Rank(p,mic)).FirstOrDefault();
        }
        static int Rank(AudioPort p,bool mic){
            var label=p.Name.ToLowerInvariant();
            int score=label.Contains("realtek")?3:0;
            if(mic?(label.Contains("阵列")||label.Contains("array")):(label.Contains("扬声器")||label.Contains("speakers")))score+=5;
            if(label.Contains("耳机")||label.Contains("headset")||label.Contains("headphone"))score+=2;
            return score;
        }
        internal string[] SaveHardware(){
            return Enumerable.Range(0,6).Select(i=>Problem(i)?"":Defaults[i]).ToArray();
        }
        internal string[] RestoreTargets(string[] before){
            var to=new string[6];
            if(before==null || before.Length!=6)return to;
            for(int i=0;i<6;i++){
                var current=Current(i);
                if(current==null||!CablePair.IsCable(current))continue;
                if(IsReal(Get(i,before[i])))to[i]=before[i];
            }
            return to;
        }
        internal string[] RepairTargets(string output,string input,bool useOutput,bool useInput){
            var to=new string[6];
            for(int i=0;i<6;i++){
                var selected=i<3?output:input;
                if(String.IsNullOrEmpty(selected))continue;
                if(!IsReal(Get(i,selected)))throw new InvalidOperationException("只能选择已连接的真实设备。");
                if((i<3?useOutput:useInput)||Problem(i))to[i]=selected;
            }
            return to;
        }
        internal bool Apply(string[] target){
            if(target==null||target.Length!=6)throw new ArgumentException();
            lock(change){
                var now=new SoundMap(Api);
                var steps=Enumerable.Range(0,6).Where(i=>!String.IsNullOrEmpty(target[i])&&target[i]!=Defaults[i]).ToList();
                if(steps.Count==0)return false;
                if(!now.Defaults.SequenceEqual(Defaults))throw new InvalidOperationException("设备刚刚变化，请重新检测。");
                if(Api.Recording())throw new InvalidOperationException("有应用在使用麦克风。请先结束通话或录音，再修复。");
                foreach(int i in steps)if(!IsReal(now.Get(i,target[i])))throw new InvalidOperationException("所选设备已断开，请重新检测。");
                // Some drivers mirror role writes. Check the whole selection afterwards,
                // preserve intentional physical changes and never put a cable back.
                var prior=now.Defaults;
                try{
                    foreach(int i in steps){
                        if(Api.Read(i>=3,i%3)==target[i])continue;
                        if((Api.Read(i>=3,i%3)??"")!=prior[i]||Api.Recording())throw new InvalidOperationException("设备正在使用或已变化，请重新检测。");
                        Api.Select(i>=3,i%3,target[i]);
                    }
                    var check=new SoundMap(Api);
                    if(steps.Any(i=>check.Defaults[i]!=target[i]))throw new IOException("设备变更未生效");
                    return true;
                }catch{
                    foreach(int i in steps.AsEnumerable().Reverse()){
                        try{
                            if(IsReal(now.Current(i)) && !Api.Recording() && Api.Read(i>=3,i%3)==target[i])
                                Api.Select(i>=3,i%3,prior[i]);
                        }catch{}
                    }
                    throw;
                }
            }
        }
    }

    // Installing a virtual device can make Windows select it, including
    // after restart. Only the driver install flow can create this receipt.
    internal static class DriverDefaults {
        static readonly byte[] Salt=Encoding.UTF8.GetBytes("YiShi.before.cable.1");
        static string FileName{get{return Path.Combine(Locations.SettingsRoot,"audio-before-driver.restore");}}
        const long Limit=7*TimeSpan.TicksPerDay;
        static readonly object gate=new object();
        internal static byte[] Before(){
            lock(gate)try{
                var map=new SoundMap(new WindowsSoundPolicy());
                if(map.Api.Recording())throw new InvalidOperationException("请先结束通话或录音再安装。");
                var data=map.SaveHardware();
                if(!data.Any(x=>x.Length>0))return null;
                var payload=Encoding.UTF8.GetBytes(DateTime.UtcNow.Ticks+"\n"+new JavaScriptSerializer().Serialize(data));
                if(!Locations.Local(FileName))throw new IOException();
                var sealedData=ProtectedData.Protect(payload,Salt,DataProtectionScope.CurrentUser);
                File.WriteAllBytes(FileName,sealedData);
                return sealedData;
            }catch(InvalidOperationException){throw;}catch{throw new InvalidOperationException("无法记录安装前的设备，请检查一式数据目录。");}
        }
        internal static void Cancel(byte[] receipt){
            if(receipt==null)return;
            lock(gate)try{
                if(Locations.Local(FileName)&&new FileInfo(FileName).Length==receipt.Length&&
                   File.ReadAllBytes(FileName).SequenceEqual(receipt))File.Delete(FileName);
            }catch{}
        }
        static bool RecoverOnce(bool startup){
            lock(gate)try{
                if(!File.Exists(FileName)||!Locations.Local(FileName)||new FileInfo(FileName).Length>32768)return true;
                var lines=Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(FileName),Salt,DataProtectionScope.CurrentUser)).Split('\n');
                long at;long now=DateTime.UtcNow.Ticks;
                if(lines.Length!=2||!Int64.TryParse(lines[0],out at)||now<at||now-at>Limit){File.Delete(FileName);return true;}
                var before=new JavaScriptSerializer().Deserialize<string[]>(lines[1]);
                var map=new SoundMap(new WindowsSoundPolicy());
                if(map.Api.Recording())return false;
                if(!map.Outputs.Concat(map.Inputs).Any(CablePair.IsCable))return false;
                var targets=map.RestoreTargets(before);
                map.Apply(targets);
                var after=new SoundMap(map.Api);
                if(Enumerable.Range(0,6).Any(i=>!String.IsNullOrEmpty(before[i]) && CablePair.IsCable(after.Current(i))))return false;
                if(startup&&!VirtualMic.RestartPending())File.Delete(FileName);
                return true;
            }catch{return false;}
        }
        internal static void Resume(bool startup){
#if !DEV
            if(!File.Exists(FileName))return;
            ThreadPool.QueueUserWorkItem(delegate{
                for(int i=0;i<15;i++){if(RecoverOnce(startup))return;Thread.Sleep(1000);}
            });
#endif
        }
    }
}
