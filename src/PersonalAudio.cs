// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace YiShi {
    internal static partial class CoreSound {
        // Dialogue waits for the next utterance. Movie decoders instead supply many
        // tiny consecutive packets. Fill a device period across packet boundaries,
        // prime the entire endpoint before Start, then replenish while it is playing.
        internal static void PumpMovie(byte[] packet,int rate,int stride,Func<byte[]> next,CancellationToken stop,
                int capacity,Func<int> queued,Action<byte[],int> send,Action begin,Action<int> sleep){
            if(rate<4000 || rate>192000 || (stride!=2&&stride!=4) || capacity<1 || capacity>rate*4)
                throw new InvalidDataException();
            var block=new byte[capacity*stride];
            int offset=0;
            bool running=false;
            var idle=System.Diagnostics.Stopwatch.StartNew();
            for(;;){
                stop.ThrowIfCancellationRequested();
                int pending=queued();
                if(pending<0||pending>capacity)throw new InvalidDataException();
                if(packet==null && pending==0)return;
                if(idle.Elapsed.TotalSeconds>5)throw new TimeoutException();
                int target=(capacity-pending)*stride,filled=0;
                while(packet!=null && filled<target){
                    stop.ThrowIfCancellationRequested();
                    if(packet.Length<stride || packet.Length%stride!=0)throw new InvalidDataException();
                    int bytes=Math.Min(packet.Length-offset,target-filled);
                    if(bytes>0){
                        Buffer.BlockCopy(packet,offset,block,filled,bytes);
                        filled+=bytes;offset+=bytes;
                    }
                    // Never block for another decoded packet when this period is already full.
                    if(offset==packet.Length && filled<target){
                        packet=next==null?null:next();offset=0;
                    }
                }
                if(filled>0){
                    stop.ThrowIfCancellationRequested();
                    send(block,filled/stride);
                    idle.Restart();
                    if(!running){stop.ThrowIfCancellationRequested();begin();running=true;}
                }
                if(packet==null && pending==0 && filled==0)return;
                sleep(Math.Max(1,Math.Min(7,capacity*250/rate)));
            }
        }
        internal static bool VirtualOutput(AudioPort p){
            return CablePair.IsCable(p) || (p!=null && System.Text.RegularExpressions.Regex.IsMatch(
                p.Name+" "+p.InterfaceName,@"\bVB-Audio\b|\bCABLE (?:Input|In \d+ch)\b|Voicemeeter|Virtual Audio Cable",System.Text.RegularExpressions.RegexOptions.IgnoreCase));
        }
        internal static AudioPort LocalPort(List<AudioPort> ports,string requested,string main,string comm){
            var real=ports.Where(p=>!Follows(p.Id)&&!VirtualOutput(p)).ToList();
            if(!Follows(requested))return real.FirstOrDefault(p=>p.Id==requested);
            return real.FirstOrDefault(p=>p.Id==(requested=="@communications"?comm:main))
                ??real.FirstOrDefault(p=>p.Id==(requested=="@communications"?main:comm))
                ??(real.Count==1?real[0]:null);
        }
        internal static string ResolveLocal(string id,bool mic){
            if(!Follows(id))return id;
            var actual=LocalPort(Ports(mic),id,Resolve("",mic),Resolve("@communications",mic));
            return actual==null?null:actual.Id;
        }
        internal static string LabelLocal(string id){
            try{return (Follows(id)?"自动 · ":"")+Speaker(id).Name;}catch{return "请选择耳机或扬声器";}
        }
        internal static AudioPort Speaker(string id){
            var port=LocalPort(Ports(false),id,Resolve("",false),Resolve("@communications",false));
            if(port==null)throw new IOException("请选择耳机或扬声器");
            return port;
        }
    }
    // The WPF player routes to Windows' default output, which may be the
    // dedicated translation cable. In that case only its video renderer runs.
    internal sealed class PersonalAudio:IDisposable {
        CancellationTokenSource job;
        // One cursor per operation. A delayed callback from a cancelled seek cannot move a new track.
        internal sealed class Cursor {
            readonly int origin;
            readonly double speed;
            internal int Position=-1;
            internal Cursor(int start,double ratio){origin=start;speed=ratio;}
            internal void Played(long frames,int rate){
                int value=(int)Math.Min(Int32.MaxValue,origin+Math.Round(frames*1000.0*speed/rate));
                Volatile.Write(ref Position,value);
            }
        }
        Cursor cursor;
        internal int PositionMs{get{return job==null||cursor==null?-1:Volatile.Read(ref cursor.Position);}}
        internal void Stop(){
            var old=job;job=null;if(old!=null)old.Cancel();
        }
        public void Dispose(){Stop();}
        internal async void Start(string path,string endpoint,int start,double speed,Action failed){
            Stop();
            var c=job=new CancellationTokenSource();
            var head=cursor=new Cursor(start,speed);
            try{
                await Task.Run(()=>Render(path,start,speed,c.Token,(rate,channels,first,next)=>CoreSound.PlaySequence(endpoint,first,rate,c.Token,next,null,channels,true,n=>head.Played(n,rate))));
            }catch(OperationCanceledException){}
            catch{if(job==c)failed();}
            finally{if(job==c)job=null;c.Dispose();}
        }
        internal static void Render(string path,int start,double speed,CancellationToken external,Action<int,int,byte[],Func<byte[]>> play){
            using(var pipe=new BlockingCollection<byte[]>(16))
            using(var c=CancellationTokenSource.CreateLinkedTokenSource(external)){
                var token=c.Token;int hz=16000,count=1;
                var producer=Task.Run(delegate{
                    try{FilmFile.Decode(path,token,b=>{if(b.Length>0)pipe.Add(b,token);},start,(rate,channels)=>{hz=rate;count=channels;});}
                    finally{pipe.CompleteAdding();}
                });
                try{
                    Func<byte[]> next=delegate{
                        byte[] value;
                        return pipe.TryTake(out value,Timeout.Infinite,token)?value:null;
                    };
                    var first=next();
                    if(first!=null)play((int)Math.Round(hz*speed),count,first,next);
                    producer.GetAwaiter().GetResult();
                }finally{
                    c.Cancel();try{producer.GetAwaiter().GetResult();}catch(OperationCanceledException){}
                }
            }
        }
    }
}