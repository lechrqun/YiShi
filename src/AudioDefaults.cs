// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
namespace YiShi {
    internal static partial class CoreSound {
        [ComImport, Guid("870AF99C-171D-4F9E-AF0D-E63DF40C2BC9")]
        class WindowsPolicy {}
        // IPolicyConfig on desktop Windows. Never fall back to registry writes.
        [ComImport,Guid("F8679F50-850A-41CF-9C72-430F290290C8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Policy {
            void Mix();void Format();void Reset();void Change();void Period();void SetPeriod();
            void Share();void SetShare();void Property();void SetProperty();
            [PreserveSig]int Default([MarshalAs(UnmanagedType.LPWStr)]string device,int role);
        }
        [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Level {
            void Register();void Unregister();void ChannelCount();void SetDb();void SetMaster(float value,IntPtr context);void GetDb();
            void Scalar(out float value);void SetChannelDb();void SetChannel();void ChannelDb();void Channel();
            void SetMute(int muted,IntPtr context);void Mute(out int muted);
        }
        internal static string DefaultId(bool mic,int role){
            Enumeration list=null;Endpoint point=null;
            try{
                list=(Enumeration)new Devices();
                list.Default(mic?1:0,role,out point);
                string id;point.Id(out id);return id;
            }catch{return "";}finally{Drop(point);Drop(list);}
        }
        internal static int Volume(string id,out bool muted){
            muted=false;
            if(String.IsNullOrEmpty(id)||Follows(id))return -1;
            Enumeration list=null;Endpoint point=null;object volume=null;
            try{
                list=(Enumeration)new Devices();list.Find(id,out point);
                var iid=typeof(Level).GUID;
                point.Activate(ref iid,23,IntPtr.Zero,out volume);
                var v=(Level)volume;int mute;float amount;
                v.Mute(out mute);muted=mute!=0;v.Scalar(out amount);
                return Math.Min(100,Math.Max(0,(int)Math.Round(amount*100)));
            }catch{return -1;}finally{Drop(volume);Drop(point);Drop(list);}
        }
        internal static void RepairLevel(string id,bool mic,bool unmute){
#if DEV
            throw new InvalidOperationException("测试版禁止更改真实音量");
#else
            if(!Ports(mic).Any(x=>x.Id==id&&SoundMap.IsReal(x))||MicClients().Active.Count!=0)
                throw new InvalidOperationException("请先结束通话或录音。");
            Enumeration list=null;Endpoint point=null;object volume=null;
            try{
                list=(Enumeration)new Devices();list.Find(id,out point);
                var iid=typeof(Level).GUID;point.Activate(ref iid,23,IntPtr.Zero,out volume);
                var v=(Level)volume;
                if(unmute){int muted;v.Mute(out muted);if(muted!=0)v.SetMute(0,IntPtr.Zero);}
                else{float amount;v.Scalar(out amount);if(amount<.005f)v.SetMaster(.20f,IntPtr.Zero);}
            }finally{Drop(volume);Drop(point);Drop(list);}
#endif
        }
        internal static bool HasDefaultControl(){
            object p=null;
            try{p=new WindowsPolicy();return p is Policy;}
            catch{return false;}finally{Drop(p);}
        }
        internal static void ChooseReal(string id,bool mic,int role){
            if(role<0 || role>2 || !Ports(mic).Any(x=>x.Id==id&&!Follows(id)&&!VirtualOutput(x)))throw new InvalidOperationException("设备已断开，请刷新。");
            object p=null;
            try{
                p=new WindowsPolicy();
                Marshal.ThrowExceptionForHR(((Policy)p).Default(id,role));
            }finally{Drop(p);}
        }
    }
}
