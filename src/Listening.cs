// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Box=System.Drawing.Rectangle;

namespace YiShi {
    internal sealed class AudioTap : IDisposable {
        readonly object gate=new object();
        ManualResetEvent stop=new ManualResetEvent(false);
        internal AudioTap(string device,bool mic,Action<byte[]> packet,Action ready,Action<string> fail){
            var thread=new Thread(new ThreadStart(delegate{
                try{CoreSound.Listen(device,mic,packet,ready,stop);}
                catch(Exception ex){
                    string name=mic?"麦克风":"播放设备";
                    if(!stop.WaitOne(0)){
                        if(ex is UnauthorizedAccessException || ex.HResult==unchecked((int)0x80070005))
                            fail("请在 Windows 隐私设置中允许桌面应用访问"+name);
                        else fail(name+"不可用，检查权限或更换设备后重试");
                    }
                }finally{lock(gate){stop.Dispose();stop=null;}}
            }));
            thread.IsBackground=true;thread.Name=mic?"YiShi microphone":"YiShi loopback";thread.SetApartmentState(ApartmentState.MTA);
            thread.Start();
        }
        public void Dispose(){lock(gate){if(stop!=null)stop.Set();}}
    }
    internal sealed partial class Listening : IDisposable {
        readonly object gate=new object();
        readonly Queue<Packet> queue=new Queue<Packet>();
        readonly IDisposable[] devices=new IDisposable[2];
        readonly string[] desired=new string[2],bound=new string[2];
        readonly int[] revision=new int[2];
        readonly bool[] started=new bool[2],lost=new bool[2];
        readonly LocalEngine engine=new LocalEngine();
        readonly MemoryStream[] aggregate={new MemoryStream(5120),new MemoryStream(5120)};
        readonly bool[] reset={false,false};
        readonly int[] silence={0,0};
        readonly int[] loud={0,0};
        readonly string from,to;
        readonly bool both;
        volatile bool closed,finishing,finalized;
        readonly Stopwatch elapsed=Stopwatch.StartNew();
        internal Action<int,byte[],long> Samples;
        internal Action Ended;
        internal bool Truncated;
        internal long ClockMs {get{return elapsed.ElapsedMilliseconds;}}
        volatile bool suspended;
        int version;
        internal Action<SpokenLine> Text;
        internal Action<string> Error,Status,Changed;
        internal Action<int,int> Meter;
        internal Listening(string a,string b,bool dual){from=a;to=b;both=dual;}
        internal sealed class Packet {
            internal int channel,version;
            internal bool reset,flush;
            internal long at;
            internal byte[] bytes;
        }
        internal bool Active {get{lock(gate){return !closed && !finishing && started[0] && (!both || started[1]);}}}
        internal bool Uses(string endpoint,string mic){
            lock(gate){return Active && bound[0]==endpoint && bound[1]==mic;}
        }
        internal void Begin(string endpoint,string mic){
            lock(gate){desired[0]=endpoint;desired[1]=mic;}
            Task.Run(delegate{
                try{
                    engine.ReadyForVoice(from,to,both);
                    if(closed)return;
                    ObserveDevices();
                    Work();
                }catch{Fail("本地语音识别异常，请检查安装包或重新开始");}
            });
        }
        // Never replace a pinned endpoint with the system default. On a
        // default-device change keep the other stream and both models warm,
        // but invalidate pending packets and stale callbacks before reuse.
        volatile bool sessionDevices;
        internal void HoldDevices(bool enable){lock(gate){sessionDevices=enable;}}
        internal void Rebind(int side,string endpoint){
            lock(gate){
                if(closed || finishing || desired[side]==endpoint)return;
                desired[side]=endpoint;lost[side]=false;
                Disconnect(side,"正在切换"+DeviceName(side));
            }
        }
        static string DeviceName(int side){return side==0?"播放设备":"麦克风";}
        void Disconnect(int side,string reason){
            revision[side]++;started[side]=false;
            if(devices[side]!=null)devices[side].Dispose();
            devices[side]=null;bound[side]=null;
            Suspend(suspended);
            if(Changed!=null)Changed(reason);
            else Status(reason);
        }
        void Lost(int side,int ticket,string why){
            lock(gate){
                if(closed || finishing || revision[side]!=ticket)return;
                if(!lost[side])Disconnect(side,why+" · 等待重连，也可手动切换");
                else{
                    if(devices[side]!=null)devices[side].Dispose();
                    devices[side]=null;bound[side]=null;
                }
                lost[side]=true;
            }
        }
        void Ready(int side,int ticket){
            lock(gate){
                if(closed || finishing || revision[side]!=ticket)return;
                started[side]=true;lost[side]=false;
                if(Active)Status((both?"双向翻译中":"正在听电脑声音")+" · "+engine.ComputeLabel+(both?" · 可随时切换设备":" · 浅色为预览"));
            }
        }
        internal Func<string,bool,string> ResolveDevice=CoreSound.ResolveLocal;
        internal Func<string,bool,Action<byte[]>,Action,Action<string>,IDisposable> OpenTap=
            (id,mic,packet,ready,failed)=>new AudioTap(id,mic,packet,ready,failed);
        void CheckDevice(int side){
            string request;
            lock(gate){if(closed || finishing)return;request=desired[side];}
            var current=ResolveDevice(request,side==1);
            lock(gate){
                if(closed || finishing || request!=desired[side])return;
                if(String.IsNullOrEmpty(current)){Lost(side,revision[side],DeviceName(side)+"已断开");return;}
                if(bound[side]==current && devices[side]!=null)return;
                // A headset can disappear briefly during call setup. Never open a different
                // microphone while the user has authorized a particular pair of devices.
                if(sessionDevices){
                    if(!lost[side])Lost(side,revision[side],DeviceName(side)+"发生变化，译声已暂停");
                    return;
                }
                if(devices[side]!=null)Disconnect(side,"已跟随系统切换"+DeviceName(side));
                int ticket=++revision[side];bound[side]=current;
                devices[side]=OpenTap(current,side==1,pcm=>{
                    if(ticket==Volatile.Read(ref revision[side]))Feed(side,pcm,ticket);
                },()=>Ready(side,ticket),why=>Lost(side,ticket,why));
            }
        }
        async void ObserveDevices(){
            try{
                while(!closed && !finishing){
                    CheckDevice(0);if(both)CheckDevice(1);
                    await Task.Delay(420).ConfigureAwait(false);
                }
            }catch{Fail("设备不可用，请检查音频权限后重试");}
        }
        void Fail(string message){if(!closed){
            Truncated=true;Dispose();if(Error!=null)Error(message);
        }}
        internal void Suspend(bool value){
            lock(gate){
                if(closed || finishing)return;
                suspended=value;version++;Clear();
                for(int i=0;i<2;i++){
                    Array.Clear(aggregate[i].GetBuffer(),0,(int)aggregate[i].Length);
                    aggregate[i].SetLength(0);reset[i]=true;silence[i]=loud[i]=0;
                }
            }
        }
        void Clear(){
            while(queue.Count>0){
                var pcm=queue.Dequeue().bytes;
                Array.Clear(pcm,0,pcm.Length);
            }
        }
        void Feed(int channel,byte[] samples,int ticket=-1){
            if(closed || finishing || suspended)return;
            int peak=0;
            for(int i=0;i+1<samples.Length;i+=2)
                peak=Math.Max(peak,Math.Abs((int)BitConverter.ToInt16(samples,i)));
            lock(gate){
                if(closed || finishing || suspended || (ticket!=-1 && revision[channel]!=ticket))return;
                if(Samples!=null)Samples(channel,samples,elapsed.ElapsedMilliseconds);
                loud[channel]=Math.Max(loud[channel],peak);
                var b=aggregate[channel];b.Write(samples,0,samples.Length);
                // Keep the same gain window on both sides. A smaller gain window
                // can change the recognized text of quiet words.
                if(b.Length<3072)return;
                peak=loud[channel];loud[channel]=0;
                Meter(channel,Math.Min(100,(int)Math.Round(Math.Sqrt(peak/12000.0)*100)));
                silence[channel]=peak<=9?silence[channel]+1:0;
                if(silence[channel]>15){Array.Clear(b.GetBuffer(),0,(int)b.Length);b.SetLength(0);return;}
                if(queue.Count>=(both?620:72)){
                    // Preserve the latest movie audio even on a heavily
                    // overloaded CPU. Calls deliberately discard stale
                    // utterances instead of sending old translations.
                    version++;
                    if(both){
                        Truncated=true;
                        while(queue.Count>430){
                            var stale=queue.Dequeue().bytes;Array.Clear(stale,0,stale.Length);
                        }
                        var first=new[]{true,true};
                        foreach(var pending in queue){
                            pending.version=version;
                            if(first[pending.channel]){pending.reset=true;first[pending.channel]=false;}
                        }
                        for(int i=0;i<2;i++)if(first[i])reset[i]=true;
                    }
                    else{
                        while(queue.Count>22){
                            var stale=queue.Dequeue().bytes;Array.Clear(stale,0,stale.Length);
                        }
                        foreach(var pending in queue)pending.version=version;
                        queue.Peek().reset=true;
                    }
                    Status("本机处理速度不足，已跳过部分积压声音");
                }
                var chunk=b.ToArray();
                if(channel==1)BoostQuietMic(chunk,peak);
                queue.Enqueue(new Packet{channel=channel,bytes=chunk,at=elapsed.ElapsedMilliseconds,reset=reset[channel],version=version});
                Array.Clear(b.GetBuffer(),0,(int)b.Length);
                b.SetLength(0);reset[channel]=false;
                Monitor.Pulse(gate);
            }
        }
        internal static void BoostQuietMic(byte[] chunk,int peak){
            if(peak<42 || peak>=3000)return;
            double gain=Math.Min(5.0,3000.0/peak);
            for(int i=0;i+1<chunk.Length;i+=2){
                int v=(int)(BitConverter.ToInt16(chunk,i)*gain);
                chunk[i]=(byte)v;chunk[i+1]=(byte)(v>>8);
            }
        }
        // Stop accepting audio immediately. Complete buffered speech on
        // the recognition worker so a click on Stop cannot eat a final word.
        internal void Finish(){
            lock(gate){
                if(closed || finishing)return;
                finishing=true;
                for(int i=0;i<(both?2:1);i++){
                    revision[i]++;
                    if(devices[i]!=null)devices[i].Dispose();
                    devices[i]=null;
                    if(suspended)continue;
                    var tail=aggregate[i].ToArray();
                    if(i==1)BoostQuietMic(tail,loud[i]);
                    queue.Enqueue(new Packet{channel=i,bytes=tail,at=elapsed.ElapsedMilliseconds,
                        version=version,flush=true,reset=reset[i]});
                }
                Monitor.PulseAll(gate);
            }
            var safety=new Thread(new ThreadStart(delegate{
                lock(gate){
                    var wait=Stopwatch.StartNew();
                    while(!finalized && wait.ElapsedMilliseconds<30000)Monitor.Wait(gate,250);
                    if(finalized || closed)return;
                    Truncated=true;
                }
                Dispose();
            }));
            safety.Name="YiShi call finalization";safety.Start();
        }
        void Work(){
            try{ProcessAudio();}finally{if(finishing)Dispose();}
        }
        void ProcessAudio(){
            for(;;){
                Packet next;bool preview;
                lock(gate){
                    while(!closed && !finishing && queue.Count==0)Monitor.Wait(gate);
                    if(closed || queue.Count==0)return;
                    next=queue.Dequeue();preview=!finishing && queue.Count<(both?6:3);
                    if(queue.Count>=2 && (!both || queue.Peek().channel==next.channel)){
                        // Batch backlogged audio, omitting only speculative
                        // previews. The recognizer still receives every frame.
                        var batch=new List<byte[]>{next.bytes};int size=next.bytes.Length;
                        while(batch.Count<8 && queue.Count>0 && queue.Peek().channel==next.channel && !queue.Peek().reset &&
                              queue.Peek().version==next.version && size+queue.Peek().bytes.Length<=32000){
                            var packet=queue.Dequeue();next.at=packet.at;var b=packet.bytes;batch.Add(b);size+=b.Length;
                        }
                        next.bytes=new byte[size];int offset=0;
                        foreach(var part in batch){
                            Buffer.BlockCopy(part,0,next.bytes,offset,part.Length);
                            offset+=part.Length;Array.Clear(part,0,part.Length);
                        }
                        preview=!finishing && queue.Count==0;
                    }
                }
                bool me=next.channel==1;
                Reply reply;
                string previous=engine.Compute;
                try{reply=engine.Listen(next.bytes,next.channel,me?to:from,me?from:to,next.reset,next.flush,!both,preview,false,me && both && sessionDevices);}
                finally{Array.Clear(next.bytes,0,next.bytes.Length);}
                if(previous!=engine.Compute && Active)Status("当前听译 · "+engine.ComputeLabel);
                lock(gate){
                    if(closed || next.version!=version || suspended)continue;
                    foreach(var item in reply.lines){
                        if(finishing && item.partial)continue;
                        item.Until=Math.Max(0,next.at-Math.Max(0,reply.cursorMs-item.endMs));
                        item.At=Math.Max(0,item.Until-Math.Max(0,item.endMs-item.startMs));
                        item.Stale=finishing || elapsed.ElapsedMilliseconds-item.Until>8500;
                        Text(item);
                    }
                }
            }
        }
        public void Dispose(){
            lock(gate){
                if(closed)return;
                closed=true;version++;
                foreach(var item in devices)if(item!=null)item.Dispose();
                Array.Clear(devices,0,devices.Length);Clear();
                foreach(var bytes in aggregate){
                    var data=bytes.GetBuffer();Array.Clear(data,0,data.Length);bytes.Dispose();
                }
                Monitor.PulseAll(gate);
            }
            try{engine.Dispose();}finally{
                try{var done=Interlocked.Exchange(ref Ended,null);if(done!=null)done();}
                finally{lock(gate){finalized=true;Monitor.PulseAll(gate);}}
            }
        }
    }


    // The frame path has a separate region, cache and editor guard. It never
    // reuses or changes the user's normal screen selection.
    internal sealed partial class MovieText : IDisposable {
        internal Action<SpokenLine> Text;
        internal Action<string> Error,Status;
        readonly CancellationTokenSource quit=new CancellationTokenSource();
        readonly LocalEngine engine=new LocalEngine();
        readonly EditGuard guard=new EditGuard();
        readonly Box area;
        readonly string from,to;
        bool closed;
        internal MovieText(Box bounds,string a,string b){area=bounds;from=a;to=b;}
        internal void Begin(){
            guard.Begin(area);
            var token=quit.Token;
            Task.Run(delegate{
                try{
                    guard.FirstFrame(token);
                    engine.Warm(from,to,true);
                    if(token.IsCancellationRequested)return;
                    Status("正在读取画面字幕");
                    using(var grab=new Grabber()){
                        string previous="";Frame frame=null;int gaps=0;
                        var since=Stopwatch.StartNew();var ticket=Stopwatch.StartNew();
                        while(!token.IsCancellationRequested){
                            ticket.Restart();grab.Grab(area,guard);
                            if(frame==null || gaps==1 || grab.Changed(false)>.00033 || since.ElapsedMilliseconds>900){
                                grab.Changed(true);since.Restart();
                                frame=grab.Copy(area,frame);
                                var rows=engine.Read(frame,from,true);
                                string current=Sentence(frame,rows,from,guard.Current);
                                if(token.IsCancellationRequested)return;
                                if(current.Length==0 && previous.Length>0 && ++gaps>=2){
                                    previous="";gaps=0;Text(new SpokenLine{Side=2,heard="",translated="",From=from,To=to});
                                }else if(current.Length>0){
                                    gaps=0;
                                    if(previous!=current){
                                        var value=engine.Run(new[]{current},from,to,false)[0];
                                        if(String.IsNullOrWhiteSpace(value))value=engine.Draft(current,from,to);
                                        if(token.IsCancellationRequested)return;
                                        if(guard.Current.Same(frame.Shield) || current==Sentence(frame,rows,from,guard.Current)){
                                            previous=current;
                                            Text(new SpokenLine{Side=2,heard=current,translated=value??"",From=from,To=to});
                                        }
                                    }
                                }
                            }
                            token.WaitHandle.WaitOne(Math.Max(16,112-(int)ticket.ElapsedMilliseconds));
                        }
                    }
                }catch{
                    if(!token.IsCancellationRequested)Error("无法读取字幕区域，试试重新框选或改用电脑声音");
                }finally{quit.Dispose();}
            });
        }
        internal static string Sentence(Frame frame,List<Row> rows,string lang,EditMap current){
            if(rows==null || rows.Count==0)return "";
            bool han=Language.Chinese(lang);
            string pattern=han?@"[\u3400-\u9fff]":lang=="ja"?@"[\u3040-\u30ff\u3400-\u9fff]":
                lang=="ko"?@"[\uac00-\ud7af]":lang=="ru"||lang=="uk"?@"[\u0400-\u052f]":@"[a-zA-ZÀ-ž]";
            var usable=rows.Where(r=>r.text!=null && r.h>4 && r.w>3 && Regex.IsMatch(r.text,pattern) &&
                !(lang=="en" && Regex.IsMatch(r.text,@"[\u3040-\u30ff\u3400-\u9fff\uac00-\ud7af]")) &&
                !frame.Shield.Blocks(frame.Area,r.Rect) && !current.Blocks(frame.Area,r.Rect)).ToList();
            if(usable.Count==0)return "";
            double mid=usable.Select(r=>r.h).OrderBy(x=>x).ElementAt(usable.Count/2);
            var kept=usable.Where(r=>r.h>=.51*mid).OrderBy(r=>r.y+r.h/2).ToList();
            var output=new List<string>();
            while(kept.Count>0 && output.Count<3){
                var first=kept[0];
                var line=kept.Where(r=>Math.Abs((r.y+r.h*.5)-(first.y+first.h*.5))<Math.Max(4,.66*mid)).OrderBy(r=>r.x).ToList();
                foreach(var row in line)kept.Remove(row);
                output.Add(String.Join(han||lang=="ja"?"":" ",line.Select(r=>r.text.Trim())));
            }
            string result=String.Join(han||lang=="ja"?"":" ",output).Trim();
            return result.Length>360?result.Substring(0,360):result;
        }
        public void Dispose(){
            if(closed)return;closed=true;
            try{quit.Cancel();}catch(ObjectDisposedException){}
            guard.Dispose();engine.Dispose();
        }
    }
}
