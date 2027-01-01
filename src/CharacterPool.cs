// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Threading;
using System.IO;
namespace YiShi {
    // Only the large character model is shared. Recognition, translation and
    // low latency voices keep their own queues and never wait on this lock.
    internal sealed partial class LocalEngine {
        string actorMode;
        static readonly object turn=new object(), gateCast=new object();
        static LocalEngine model,usingModel;
        static string backend="";
        static bool onlyCpu;
        static long gpuRetryAt;
        static bool gpuBlocked{get{return System.Diagnostics.Stopwatch.GetTimestamp()<Interlocked.Read(ref gpuRetryAt);}}
        sealed class CastGpuFailure:IOException{
            internal CastGpuFailure():base("人物音色显卡暂不可用"){}
        }
        sealed class CastUtteranceFailure:IOException{
            internal CastUtteranceFailure():base("未生成完整的角色语音，请尝试换一种说法"){}
        }
#if DEV
        static Func<Capacity> actorMemoryProbe;
        static Func<string,string,string> actorReplyProbe;
#endif
        static int poolTicket;
        static Timer idleModel;
        static WeakReference activeSender;
        static void ForgetTimer(){
            poolTicket++;
            if(idleModel!=null){idleModel.Dispose();idleModel=null;}
        }
        static void DropModel(){
            ForgetTimer();
            var old=model;model=null;backend="";activeSender=null;
            if(old!=null){old.disposed=true;old.Stop();}
        }
        static void CheckIdle(int ticket,DateTime since){
            lock(gateCast){
                if(ticket!=poolTicket || model==null || usingModel!=null)return;
                var m=Snapshot();
                long available=(long)(m.available>>20),commit=(long)(m.freePage>>20);
                bool tight=available<768 || commit<1024;
                int seconds=Plan(Environment.ProcessorCount,m.total>>20,m.available>>20,m.freePage>>20).QuietSeconds;
                // Real turns have a gap for listening. Keep a loaded voice across
                // that gap only while its sender is armed and there is headroom.
                var owner=activeSender==null?null:activeSender.Target as LocalEngine;
                if(owner!=null && !owner.disposed && available>=1280 && commit>=1536){
                    // A pause to listen is not the end of a call. Avoid reloading
                    // a 1.4 GB model on each turn. The tighter floor still wins.
                    bool gpu=backend.Length>0 && backend!="CPU";
                    int horizon=gpu && available>=1856 && commit>=3328 ? 150 :
                        available>=2304 && commit>=3328 ? 75 : 30;
                    seconds=Math.Max(seconds,horizon);
                }
                if(tight || (DateTime.UtcNow-since).TotalSeconds>=seconds)DropModel();
            }
        }
        static Capacity Snapshot(){
#if DEV
            if(actorMemoryProbe!=null)return actorMemoryProbe();
#endif
            var m=new Capacity{bytes=(uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(Capacity))};
            if(!GlobalMemoryStatusEx(ref m))return new Capacity();
            return m;
        }
        internal static string SelectMode(bool cpu,ulong ram,ulong commit){
            // A device-only load must pass the adapter memory check as well.
            // Do not attempt a CPU load under the tighter GPU budget.
            if(!cpu && commit>=2520 && commit<2816 && ram>=1856)return "gpu-only";
            if(commit<2816 || ram<1792 || (cpu && ram<2450))return "demo";
            return cpu?"cpu":ram<2450?"gpu-only":"auto";
        }
        internal static string SelectCastMode(bool sender,bool cpu,ulong total,ulong ram,ulong commit){
            var mode=SelectMode(cpu,ram,commit);
            // A live recognizer may already be holding both translation directions.
            // Only a verified discrete GPU may admit a call below the usual RAM tier.
            if(sender && !cpu && mode=="demo" && total>=8192 && ram>=1280 && commit>=4096)
                return "gpu-call";
            return mode;
        }
        static bool CurrentModelLoaded{get{lock(gateCast)return model!=null && model.castLoaded;}}
        internal static string DeviceLabel{get{
            lock(gateCast){
                if(backend.Length>0)return backend=="CPU"?"CPU":"GPU · "+backend;
                if(onlyCpu)return "CPU";
                return gpuBlocked?"CPU · 显卡稍后重试":"按需检测独立显卡";
            }
        }}
        internal static void SetProcessor(bool cpu){
            lock(gateCast){
                if(cpu==onlyCpu)return;
                onlyCpu=cpu;Interlocked.Exchange(ref gpuRetryAt,0);
                if(usingModel==null)DropModel();
            }
        }
        internal static void ReleaseCharacters(){
            lock(gateCast){if(usingModel==null)DropModel();}
        }
        void CancelModel(){
            lock(gateCast){
                // Never stop another consumer when a previous page closes.
                if(usingModel==this)DropModel();
            }
        }
        Reply Character(string text,string lang,int actor,double speed,bool warm,bool lesson=false){
            lock(turn){
                // The sender owns a dedicated lightweight voice worker. A PCM
                // already being sent has no dependency on its synthesis process.
                if(TalkSender && child!=null)Unload();
                for(int attempt=0;attempt<2;attempt++){
                    LocalEngine childVoice;bool cpu;
                    lock(gateCast){
                        if(disposed)throw new OperationCanceledException();
                        cpu=onlyCpu||gpuBlocked;
                        var m=Snapshot();
                        string mode=SelectCastMode(TalkSender,cpu,m.total>>20,m.available>>20,m.freePage>>20);
                        // A temporary CPU worker must not pin a whole call to the CPU.
                        // Keep a hot model under pressure until a new load is safe.
                        if(model!=null && model.actorMode!=mode &&
                            (!model.castLoaded || (model.actorMode=="cpu" && !cpu && mode!="demo")))DropModel();
                        if(model==null)model=new LocalEngine{actorMode=mode};
                        if(!model.castLoaded && mode=="demo" && (warm || TalkSender)){
                            DropModel();
                            throw new OutOfMemoryException();
                        }
                        ForgetTimer();usingModel=this;childVoice=model;
                    }
                    try{
                        bool mayLoad=childVoice.actorMode!="demo";
                        Reply reply=warm?childVoice.Call(new{cmd="say_ready",src=lang,speaker=actor,practiceVoice=true},null,60000):
                            childVoice.Call(new{cmd="say",src=lang,text=text,speaker=actor,speed=speed,practiceVoice=true,mayLoad=mayLoad,lesson=lesson,callVoice=TalkSender},null,90000);
                        lock(gateCast){
                            if(disposed || model!=childVoice)throw new OperationCanceledException();
                            childVoice.castLoaded=reply.castLoaded;backend=reply.castDevice??"";
                            activeSender=TalkSender?new WeakReference(this):null;
                        }
                        if(!reply.ok)throw new CastUtteranceFailure();
                        return reply;
                    }catch(CastUtteranceFailure){
                        // Full response, healthy worker. Its same-actor retry is already exhausted.
                        throw;
                    }catch(Exception error){
                        lock(gateCast){
                            if(disposed || model!=childVoice)throw new OperationCanceledException();
                            bool retryGpu=error is CastGpuFailure && !cpu && !onlyCpu &&
                                backend!="CPU" && childVoice.actorMode!="demo";
                            DropModel();
                            if(!retryGpu || attempt!=0)throw;
                            // Retry on CPU once if there is enough headroom. Re-evaluate
                            // the adapter on the next safe turn after a bounded cooldown.
                            Interlocked.Exchange(ref gpuRetryAt,System.Diagnostics.Stopwatch.GetTimestamp()+
                                30L*System.Diagnostics.Stopwatch.Frequency);
                            if(childVoice.actorMode!="auto")throw;
                        }
                    }finally{
                        lock(gateCast){
                            usingModel=null;
                            if(onlyCpu && !cpu)DropModel();
                            if(model!=null){
                                ForgetTimer();int ticket=poolTicket;DateTime released=DateTime.UtcNow;
                                idleModel=new Timer(_=>CheckIdle(ticket,released),null,3000,3000);
                            }
                        }
                    }
                }
                throw new IOException("角色引擎未完成请求");
            }
        }
#if DEV
        internal static int SharedProbe{get{lock(gateCast)return model==null?0:model.ProbeId;}}
#endif
    }
}
