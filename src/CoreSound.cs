// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace YiShi {
    // Endpoint enumeration does not start an audio stream. A capture client
    // exists only for the session explicitly started in the listening room.
    internal class AudioPort {
        internal string Name,Id,InterfaceName,Description;
        internal AudioPort(string name,string id,string adapter="",string description=""){
            Name=name;Id=id;InterfaceName=adapter;Description=description;
        }
        public override string ToString(){return Name;}
    }
    internal static partial class CoreSound {
        [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]class Devices {}
        [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Enumeration {
            void List(int flow,int flags,out Endpoints endpoints);
            void Default(int flow,int role,out Endpoint endpoint);
            void Find([MarshalAs(UnmanagedType.LPWStr)]string id,out Endpoint endpoint);
        }
        [ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Endpoints {void Count(out uint n);void Item(uint i,out Endpoint entry);}
        [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Endpoint {
            void Activate(ref Guid iid,uint cls,IntPtr parameters,[MarshalAs(UnmanagedType.IUnknown)]out object client);
            void Props(int mode,out Properties props);
            void Id([MarshalAs(UnmanagedType.LPWStr)]out string id);
        }
        [StructLayout(LayoutKind.Sequential)]struct Key {internal Guid fmt;internal int id;}
        [StructLayout(LayoutKind.Explicit,Size=24)]struct Variant {
            [FieldOffset(0)]internal ushort type;
            [FieldOffset(8)]internal IntPtr text;
        }
        [DllImport("ole32.dll")]static extern int PropVariantClear(ref Variant value);
        [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Properties {
            void Count(out uint n);void At(uint idx,out Key key);void Read(ref Key key,out Variant value);
        }
        [ComImport,Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Client {
            void Initialize(int mode,uint flags,long span,long period,IntPtr fmt,IntPtr session);
            void Size(out uint frames);void Latency(out long latency);void Queued(out uint frames);
            void Supported(int mode,IntPtr fmt,out IntPtr closest);void Mix(out IntPtr fmt);
            void Period(out long def,out long minimum);void Start();void Stop();void Reset();
            void SetEvent(IntPtr e);
            void Service(ref Guid id,[MarshalAs(UnmanagedType.IUnknown)]out object service);
        }
        [ComImport,Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Capture {
            [PreserveSig]int Read(out IntPtr data,out uint frames,out uint flags,IntPtr devicePos,IntPtr counter);
            void Done(uint frames);void Next(out uint frames);
        }
        [ComImport,Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Output {void Write(uint frames,out IntPtr data);void Done(uint frames,uint flags);}
        [StructLayout(LayoutKind.Sequential,Pack=2)]struct Pcm {
            internal ushort tag,channels;internal int rate,bytes;internal ushort stride,bits,extra;
            internal static Pcm Mono(int rate){
                return new Pcm{tag=1,channels=1,rate=rate,bytes=rate*2,stride=2,bits=16};
            }
        }
        static void Drop(object obj){if(obj!=null && Marshal.IsComObject(obj))Marshal.ReleaseComObject(obj);}
        static string Label(Properties store,Guid id,int index){
            var key=new Key{fmt=id,id=index};var value=new Variant();
            try{
                store.Read(ref key,out value);
                if(value.type==31 && value.text!=IntPtr.Zero)return Marshal.PtrToStringUni(value.text);
            }catch(COMException){}finally{PropVariantClear(ref value);}
            return "";
        }
        internal static bool Follows(string id){return String.IsNullOrEmpty(id) || id=="@communications";}
#if DEV
        internal static bool OfflineDemo;
#endif
        internal static string Resolve(string id,bool mic){
#if DEV
            if(OfflineDemo)return Follows(id)?(mic?"demo-in":"demo-out"):id;
#endif
            if(!Follows(id))return id;
            Enumeration items=null;Endpoint point=null;
            try{
                items=(Enumeration)new Devices();items.Default(mic?1:0,id=="@communications"?2:1,out point);
                string concrete;point.Id(out concrete);return concrete;
            }catch(COMException){return null;}finally{Drop(point);Drop(items);}
        }
        internal static List<AudioPort> Ports(bool mic){
            var ports=new List<AudioPort>();
            ports.Add(new AudioPort(mic?"自动跟随 · 默认麦克风":"自动跟随 · 默认播放设备",""));
            ports.Add(new AudioPort(mic?"自动跟随 · 默认通信麦克风":"自动跟随 · 默认通信设备","@communications"));
#if DEV
            if(OfflineDemo){
                ports.Add(new AudioPort(mic?"耳机麦克风":"耳机",mic?"demo-in":"demo-out"));
                if(mic)ports.Add(new AudioPort("电脑麦克风","demo-pc"));
                return ports;
            }
#endif
            Enumeration items=null;Endpoints devices=null;
            try{
                items=(Enumeration)new Devices();items.List(mic?1:0,1,out devices);
                uint n;devices.Count(out n);
                Guid device=new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0");
                Guid iface=new Guid("026E516E-B814-414B-83CD-856D6FEF4822");
                for(uint i=0;i<n;i++){
                    Endpoint point=null;Properties store=null;
                    try{
                        devices.Item(i,out point);
                        string id;point.Id(out id);point.Props(0,out store);
                        string name=Label(store,device,14);
                        if(!String.IsNullOrEmpty(name))ports.Add(new AudioPort(name,id,Label(store,iface,2),Label(store,device,2)));
                    }catch(COMException){}finally{Drop(store);Drop(point);}
                }
            }catch(COMException){}finally{Drop(devices);Drop(items);}
            return ports;
        }
        static Client Open(string id,bool mic){
            Enumeration items=null;Endpoint device=null;object backend=null;
            try{
                items=(Enumeration)new Devices();
                if(id==null)throw new InvalidOperationException("设备已断开");
                if(Follows(id))items.Default(mic?1:0,id=="@communications"?2:1,out device);
                else items.Find(id,out device);
                var iid=typeof(Client).GUID;
                device.Activate(ref iid,23,IntPtr.Zero,out backend);
                return (Client)backend;
            }catch{Drop(backend);throw;}finally{Drop(device);Drop(items);}
        }

        // Shared-mode loopback reads the chosen render endpoint. No global
        // mixer setting, communications default or driver is changed here.
        internal static void Listen(string id,bool mic,Action<byte[]> packet,Action ready,WaitHandle stop){
            Client audio=null;object service=null;IntPtr ptr=IntPtr.Zero;bool running=false;
            try{
                audio=Open(ResolveLocal(id,mic),mic);audio.Mix(out ptr);
                var fmt=(Pcm)Marshal.PtrToStructure(ptr,typeof(Pcm));
                int format=fmt.tag;
                if(format==65534 && fmt.extra>=22)format=Marshal.ReadInt32(ptr,24);
                if(fmt.rate<8000 || fmt.rate>384000 || fmt.channels<1 || fmt.channels>32 ||
                   fmt.stride!=fmt.channels*fmt.bits/8 || !(format==3 && fmt.bits==32 ||
                    format==1 && (fmt.bits==16 || fmt.bits==24 || fmt.bits==32)))
                    throw new NotSupportedException("请将音频设备设为常规 PCM 格式");
                var resample=new MonoStream(fmt.rate,fmt.channels,fmt.bits,format==3,packet,mic);
                audio.Initialize(0,mic?0u:0x20000u,2000000,0,ptr,IntPtr.Zero);
                Guid iid=typeof(Capture).GUID;audio.Service(ref iid,out service);
                var input=(Capture)service;
                if(stop.WaitOne(0))return;
                audio.Start();running=true;ready();
                Stopwatch last=Stopwatch.StartNew();long pad=0;
                while(!stop.WaitOne(8)){
                    uint frames;input.Next(out frames);
                    if(frames==0){
                        // An idle render endpoint may stop returning packets.
                        // Supply enough silence for VAD to finish the last line.
                        long idle=last.ElapsedMilliseconds;
                        if(idle>62 && idle<1520 && pad+32<=idle){
                            resample.Silence();pad+=32;
                        }
                        continue;
                    }
                    while(frames>0 && !stop.WaitOne(0)){
                        IntPtr data;uint flags;
                        int status=input.Read(out data,out frames,out flags,IntPtr.Zero,IntPtr.Zero);
                        if(status<0)Marshal.ThrowExceptionForHR(status);
                        if(frames==0)break;
                        try{
                            if(frames>fmt.rate*3)throw new InvalidDataException();
                            resample.Feed(data,(int)frames,(flags&2)!=0 || data==IntPtr.Zero);
                        }finally{input.Done(frames);}
                        last.Restart();pad=0;input.Next(out frames);
                    }
                }
                resample.Flush();
            }finally{
                if(running)try{audio.Stop();}catch(COMException){}
                if(ptr!=IntPtr.Zero)Marshal.FreeCoTaskMem(ptr);
                Drop(service);Drop(audio);
            }
        }
        // Route a user-selected line to this one endpoint using the Windows
        // shared mixer. The caller controls cancellation and holds echo input.
        internal static void Play(string id,byte[] samples,int rate,CancellationToken cancel){
            PlaySequence(id,samples,rate,cancel,null);
        }
        internal static void PlaySequence(string id,byte[] samples,int rate,CancellationToken cancel,Func<byte[]> next,Func<bool> pause=null,int channels=1,bool continuous=false,Action<long> mediaHead=null,Action onStarted=null){
            int stride=channels*2;
            if(channels<1||channels>2||rate<4000 || rate>192000 || samples==null || samples.Length<stride || samples.Length%stride!=0)
                throw new InvalidDataException();
            Client audio=null;object service=null;
            IntPtr fmt=Marshal.AllocCoTaskMem(Marshal.SizeOf(typeof(Pcm)));bool running=false;
            try{
                var format=Pcm.Mono(rate);format.stride=(ushort)stride;format.channels=(ushort)channels;format.bytes=rate*stride;
                Marshal.StructureToPtr(format,fmt,false);
                audio=Open(id,false);
                audio.Initialize(0,0x88000000u,1250000,0,fmt,IntPtr.Zero);
                uint size;audio.Size(out size);
                var iid=typeof(Output).GUID;audio.Service(ref iid,out service);
                var render=(Output)service;
                if(continuous){
                    long written=0;
                    PumpMovie(samples,rate,stride,next,cancel,checked((int)size),
                        delegate{
                            uint padding;audio.Queued(out padding);
                            if(running && mediaHead!=null)mediaHead(Math.Max(0L,written-padding));
                            return checked((int)padding);
                        },
                        delegate(byte[] block,int frames){
                            IntPtr buffer;render.Write((uint)frames,out buffer);
                            try{Marshal.Copy(block,0,buffer,frames*stride);}
                            finally{render.Done((uint)frames,0);}
                            written+=frames;
                        },
                        delegate{audio.Start();running=true;},System.Threading.Thread.Sleep);
                    return;
                }
                int offset=0;
                var timeout=Stopwatch.StartNew();
                for(;;){
                    cancel.ThrowIfCancellationRequested();
                    if(pause!=null && pause()){
                        timeout.Stop();
                        if(running)audio.Stop();
                        while(pause()){cancel.ThrowIfCancellationRequested();Thread.Sleep(25);}
                        cancel.ThrowIfCancellationRequested();
                        if(running)audio.Start();
                        timeout.Start();
                    }
                    if(timeout.Elapsed.TotalSeconds>samples.Length/(rate*(double)stride)+4.2)throw new TimeoutException();
                    uint pending;audio.Queued(out pending);
                    // For dialogue, feed the next turn while only a few ms of
                    // the previous zero tail are left. Never reopen Bluetooth
                    // output for each speaker. A final buffer still drains fully.
                    if(offset==samples.Length && next!=null && pending<=rate/100){
                        byte[] more=next();
                        if(more==null)next=null;
                        else{
                            if(more.Length<stride || more.Length%stride!=0)throw new InvalidDataException();
                            samples=more;offset=0;timeout.Restart();
                        }
                        continue;
                    }
                    if(pending==0 && offset==samples.Length)break;
                    int count=Math.Min((int)(size-pending),(samples.Length-offset)/stride);
                    if(count>0){
                        cancel.ThrowIfCancellationRequested();
                        IntPtr data;render.Write((uint)count,out data);
                        try{Marshal.Copy(samples,offset,data,count*stride);}finally{render.Done((uint)count,0);}
                        offset+=count*stride;
                        if(!running){cancel.ThrowIfCancellationRequested();audio.Start();running=true;if(onStarted!=null)onStarted();}
                    }
                    Thread.Sleep(7);
                }
            }finally{
                if(running)try{audio.Stop();}catch(COMException){}
                Drop(service);Drop(audio);Marshal.FreeCoTaskMem(fmt);
            }
        }
    }

    // Polyphase low-pass resampling. Keep both fractional phase and filter
    // history across arbitrary WASAPI packet boundaries, including 44.1 kHz.
    internal sealed class MonoStream {
        const int Count=48,Phases=128;
        readonly float[] kernel=new float[Count*Phases],history=new float[Count*2];
        readonly int rate,channels,bits;
        readonly bool floating,microphone;
        readonly double[] level;
        int preferred;
        readonly Action<byte[]> send;
        int phase,index,filled;
        byte[] chunk=new byte[1024];
        internal MonoStream(int hz,int ch,int depth,bool fp,Action<byte[]> packet,bool mic=false){
            microphone=mic;level=new double[ch];
            rate=hz;channels=ch;bits=depth;floating=fp;send=packet;
            double cutoff=Math.Min(1,16000.0/hz)*.914;
            for(int f=0;f<Phases;f++){
                double sum=0;
                for(int i=0;i<Count;i++){
                    double x=i-(Count/2-1)-f/(double)Phases,angle=Math.PI*cutoff*x;
                    double w=.5+.5*Math.Cos(Math.PI*x/(Count*.5));
                    double v=w*(Math.Abs(angle)<1e-7?1:Math.Sin(angle)/angle);
                    kernel[f*Count+i]=(float)v;sum+=v;
                }
                for(int i=0;i<Count;i++)kernel[f*Count+i]/=(float)sum;
            }
        }
        void Emit(float value){
            int sample=Math.Min(32767,Math.Max(-32768,(int)Math.Round(value*32768)));
            chunk[filled++]=(byte)sample;chunk[filled++]=(byte)(sample>>8);
            if(filled==chunk.Length){send(chunk);chunk=new byte[1024];filled=0;}
        }
        internal void Silence(){for(int i=0;i<512;i++)Emit(0);}
        internal void Flush(){if(filled>0){byte[] rest=new byte[filled];Buffer.BlockCopy(chunk,0,rest,0,filled);send(rest);filled=0;}}
        unsafe float ReadSample(byte* c){
            float v=floating?*(float*)c:bits==16?*(short*)c/32768f:bits==24?
                ((c[0]<<8)|(c[1]<<16)|(c[2]<<24))/2147483648f:*(int*)c/2147483648f;
            return v<8 && v>-8?v:0;
        }
        internal unsafe void Feed(IntPtr src,int frames,bool mute){
            byte* c=(byte*)src;
            int bytes=bits/8;
            // Some headsets expose their microphone on just one channel, or
            // duplicate it with opposite polarity. Do not average speech away.
            if(microphone && channels>1 && !mute){
                Array.Clear(level,0,level.Length);
                byte* p=c;
                for(int i=0;i<frames;i++)for(int j=0;j<channels;j++,p+=bytes){
                    var v=ReadSample(p);level[j]+=v*v;
                }
                for(int j=0;j<channels;j++)if(level[j]>level[preferred]*2.5)preferred=j;
            }
            for(int n=0;n<frames;n++){
                float mono=0;
                if(!mute){
                    if(microphone){
                        mono=ReadSample(c+preferred*bytes);
                        c+=channels*bytes;
                    }else{
                        for(int j=0;j<channels;j++,c+=bytes)mono+=ReadSample(c);
                        mono/=channels;
                    }
                }
                index=(index==0?Count:index)-1;
                history[index]=history[index+Count]=mono;
                phase+=16000;
                while(phase>=rate){
                    phase-=rate;
                    int start=phase*Phases/16000*Count;
                    float value=0;
                    for(int i=0;i<Count;i++)value+=history[index+i]*kernel[start+i];
                    Emit(value);
                }
            }
        }
    }
}
