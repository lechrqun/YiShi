// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace YiShi {
    // A single producer per utterance. Only the first part is required to start playback.
    // A failure is a failed utterance; do not return a shortened "successful" recording.
    internal sealed class SpeechBatch {
        readonly TaskCompletionSource<Wave>[] parts;
        readonly CancellationToken token;
        Exception fault;
        internal int Count{get{return parts.Length;}}
        internal SpeechBatch(int count,Func<int,Wave> render,CancellationToken cancel){
            if(count<=0 || count>480)throw new ArgumentException("没有可朗读的内容");
            token=cancel;
            parts=Enumerable.Range(0,count).Select(i=>new TaskCompletionSource<Wave>()).ToArray();
            Task.Run(delegate{
                int i=0;
                try{
                    for(;i<count;i++){
                        token.ThrowIfCancellationRequested();
                        Wave audio=render(i);
                        token.ThrowIfCancellationRequested();
                        if(audio==null || audio.Pcm==null || audio.Pcm.Length<2 || audio.Pcm.Length%2!=0)throw new InvalidOperationException();
                        parts[i].SetResult(audio);
                    }
                }catch(Exception e){
                    fault=e;
                    for(;i<count;i++)parts[i].TrySetResult(null);
                }
            });
        }
        internal async Task<Wave> First(){
            var w=await parts[0].Task.ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            if(w==null)throw fault;
            return w;
        }
        internal Wave At(int i){
            token.ThrowIfCancellationRequested();
            parts[i].Task.Wait(token);
            var w=parts[i].Task.Result;
            if(w==null)throw fault;
            return w;
        }
        internal Wave Complete(){
            var first=At(0);
            if(Count==1)return first;
            using(var output=new System.IO.MemoryStream()){
                for(int i=0;i<Count;i++){
                    Wave w=At(i);
                    if(w.Rate!=first.Rate)throw new InvalidOperationException();
                    output.Write(w.Pcm,0,w.Pcm.Length);
                }
                return new Wave(output.ToArray(),first.Rate);
            }
        }
    }
}
