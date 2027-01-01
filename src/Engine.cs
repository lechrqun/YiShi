// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Box=System.Drawing.Rectangle;
namespace YiShi {
    internal partial class Reply {
        public bool ok {get;set;}
        public string gpuState {get;set;}
        public string error {get;set;}
        public List<Row> rows {get;set;}
        public string[] values {get;set;}
    }
    internal sealed partial class LocalEngine : IDisposable {
        readonly object serial=new object();
        internal volatile string Compute="";
        internal bool BriefText=false;
        // Only stateless manual readers opt in. Never recycle live microphones,
        // captions, selected recipients, or in-progress speech synthesis.
        internal bool ReclaimIdle=false;
        System.Threading.Timer idleTask;
        void ClearIdle(){
            var old=Interlocked.Exchange(ref idleTask,null);
            if(old!=null)old.Dispose();
        }
        void RestAfterReply(){
            if(!ReclaimIdle||disposed)return;
            System.Threading.Timer own=null;
            own=new System.Threading.Timer(delegate{
                lock(serial){
                    if(Interlocked.CompareExchange(ref idleTask,null,own)!=own)return;
                    own.Dispose();
                    if(!disposed)Stop();
                }
            },null,LocalEngine.IdleMs,Timeout.Infinite);
            idleTask=own;
            if(disposed)ClearIdle();
        }
        internal string ComputeLabel{
            get{
                string state=Compute;
                if(state=="GPU/GPU")return "GPU";
                if(state=="CPU/CPU")return "CPU";
                if(state=="GPU/CPU")return "GPU 识别 · CPU 翻译";
                if(state=="CPU/GPU")return "CPU 识别 · GPU 翻译";
                return state.Replace("-","").Trim('/');
            }
        }
        readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=16*1024*1024};
        Process child;
#if DEV
        internal int ProbeId {
            get{var current=child;try{return current==null||current.HasExited?0:current.Id;}catch{return 0;}}
        }
#endif
        volatile bool disposed;
        static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
        static string Interpreter(){
            string portable=ResourceStore.Interpreter;
            if(!ResourceStore.Has("core") || !File.Exists(portable))throw new FileNotFoundException("请在资源管理下载中英离线包");
            return portable;
        }
        void Start(bool prefetch){
            if(disposed)throw new ObjectDisposedException("LocalEngine");
            if(child!=null && !child.HasExited)return;
            if(child!=null) child.Dispose();
            var args=new ProcessStartInfo{
                FileName=Interpreter(),
                Arguments="-I -B -X utf8 -u bridge.py",
                WorkingDirectory=Root,
                RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
                StandardOutputEncoding=Encoding.UTF8,UseShellExecute=false,CreateNoWindow=true,
                WindowStyle=ProcessWindowStyle.Hidden
            };
            args.EnvironmentVariables["HF_HUB_OFFLINE"]="1";
            args.EnvironmentVariables["TRANSFORMERS_OFFLINE"]="1";
            args.EnvironmentVariables["HF_HUB_DISABLE_TELEMETRY"]="1";
            args.EnvironmentVariables["YISHI_CAST"]=actorMode??"cpu";
            if(prefetch && CudaKit.Checking)CudaKit.AwaitLocal();
            SetCompute(args);
            args.EnvironmentVariables["YISHI_CUDA_PREFETCH"]=prefetch?"1":"0";
            Compute="";
            var p=new Process{StartInfo=args};
            try{p.Start();}catch{p.Dispose();throw;}
            child=p;
            p.ErrorDataReceived+=delegate(object sender,DataReceivedEventArgs e){
#if DEV
                if(!String.IsNullOrEmpty(e.Data))Debug.WriteLine(e.Data);
#endif
            };
            p.BeginErrorReadLine();
            if(disposed)Stop();
        }
        void Stop(){
            ClearIdle();castLoaded=false;
            Process p=Interlocked.Exchange(ref child,null);
            if(p!=null){
                try{if(!p.HasExited){p.Kill();p.WaitForExit(1000);}}catch{}
                try{p.Dispose();}catch{}
            }
        }
        public void Dispose(){disposed=true;Stop();CancelModel();}
        public void Unload(){lock(serial){Stop();}}
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct Capacity {
            internal uint bytes,percent;
            internal ulong total,available,page,freePage,space,freeSpace,extended;
        }
        [System.Runtime.InteropServices.DllImport("kernel32.dll",ExactSpelling=true)]
        static extern bool GlobalMemoryStatusEx(ref Capacity memory);
        internal static bool MemoryTight(){
            var m=new Capacity{bytes=(uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(Capacity))};
            if(!GlobalMemoryStatusEx(ref m))return true;
            // Reserve headroom on lower-memory machines. Checking needs no
            // timer of its own and performs no captures, inference or I/O.
            return m.freePage<(2304UL<<20) || m.available<Math.Max(1024UL<<20,Math.Min(1536UL<<20,m.total/10));
        }
        public void Standby(bool release,Func<bool> stillIdle){
            lock(serial){
                if(disposed || child==null || child.HasExited || !stillIdle())return;
                if(release)Stop();
                else Call(new{cmd="clear"},null);
            }
        }
        const int HeaderLimit=2*1024*1024,ResponseLimit=16*1024*1024;
        static async Task<string> Exchange(Process p,byte[] header,byte[] buffer){
            // Count pipe writes and flushes against the same deadline as the
            // reply. A stalled child must not block the next screen request.
            Stream writer=p.StandardInput.BaseStream;
            try{
                await writer.WriteAsync(header,0,header.Length).ConfigureAwait(false);
                if(buffer!=null)await writer.WriteAsync(buffer,0,buffer.Length).ConfigureAwait(false);
                await writer.FlushAsync().ConfigureAwait(false);
            }finally{Array.Clear(header,0,header.Length);}
            var batch=new char[8192];
            var result=new StringBuilder(1024);
            try{
                while(true){
                    int n=await p.StandardOutput.ReadAsync(batch,0,batch.Length).ConfigureAwait(false);
                    if(n==0)throw new EndOfStreamException("本地引擎已退出");
                    int end=Array.IndexOf(batch,'\n',0,n);
                    if(end!=-1 && end!=n-1)throw new InvalidDataException("本地引擎返回异常");
                    if(n>ResponseLimit-result.Length)throw new InvalidDataException("本地引擎返回过长");
                    if(end!=-1){result.Append(batch,0,end);return result.ToString();}
                    result.Append(batch,0,n);
                }
            }finally{Array.Clear(batch,0,batch.Length);result.Clear();}
        }
        Reply Call(object command,byte[] buffer,int timeoutMs=30000,bool prefetch=false){
            lock(serial){
                try{
                    byte[] header=Encoding.UTF8.GetBytes(json.Serialize(command)+"\n");
                    if(header.Length>HeaderLimit)throw new InvalidDataException("本地请求过长");
#if DEV
                    if(actorMode!=null && actorReplyProbe!=null)
                        return ReadEngineReply(actorReplyProbe(actorMode,Encoding.UTF8.GetString(header)));
#endif
                    ClearIdle();Start(prefetch);
                    var process=child;
                    if(process==null || disposed)throw new ObjectDisposedException("LocalEngine");
                    var pending=Exchange(process,header,buffer);
                    if(!pending.Wait(timeoutMs)){
                        Diagnostics.Mark(LogKind.本地引擎超时);
                        // Observe asynchronous cleanup after the timeout.
                        pending.ContinueWith(t=>{GC.KeepAlive(t.Exception);},TaskContinuationOptions.OnlyOnFaulted);
                        throw new TimeoutException("本地模型响应超时");
                    }
                    string response=pending.Result;
                    return ReadEngineReply(response);
                }catch{Stop();throw;}
            }
        }
        Reply ReadEngineReply(string response){
            if(String.IsNullOrEmpty(response))throw new IOException("本地引擎意外退出");
            var data=json.Deserialize<Reply>(response);
            if(data!=null && !data.ok){
                if(data.error=="MemoryError")throw new OutOfMemoryException();
                if(actorMode!=null && data.error=="CastGpuError")throw new CastGpuFailure();
                if(actorMode!=null && data.error=="CastUtteranceError")return data;
            }
            if(data==null || !data.ok)throw new IOException("本地引擎未完成请求");
            if(!String.IsNullOrEmpty(data.gpuState)&&data.gpuState!="-/-")Compute=data.gpuState;
            RestAfterReply();return data;
        }
        public void Warm(string a,string b,bool precise){
            Call(new{cmd="warm",src=a,dst=b,precise=precise},null,30000,true);
        }
        public void Clear(){
            lock(serial){if(child!=null && !child.HasExited)Call(new{cmd="clear"},null);}
        }
        public List<Row> Read(Frame f,string a,bool precise){
            if(!precise && (a=="en" || a=="zh")) {
                try{
                    var result=SystemReader.Read(f,a);
                    if(result!=null)return result;
                }catch(Exception){/* The packaged reader is also available on Windows editions without OCR. */}
            }
            return Call(new{cmd="ocr",src=a,w=f.Width,h=f.Height,precise=precise},f.Data).rows;
        }
        public string Draft(string text,string a,string b){
            var reply=Call(new{cmd="draft",texts=new[]{text},src=a,dst=b},null);
            return reply.values==null || reply.values.Length!=1?null:reply.values[0];
        }
        public string ManualText(string text,string a,string b){
            var reply=Call(new{cmd="run",texts=new[]{text},src=a,dst=b,review=true},null);
            if(reply.values==null||reply.values.Length!=1)throw new InvalidDataException("模型未能返回完整译文");
            return reply.values[0];
        }
        public string[] Run(string[] input,string a,string b,bool lookup,bool screen=false,int[][] screenRows=null){
            var reply=Call(new{cmd=lookup?"lookup":"run",texts=input,src=a,dst=b,screen=screen,screenRows=screenRows},null);
            if(reply.values==null || reply.values.Length!=input.Length) throw new InvalidDataException("模型未能返回完整译文");
            return reply.values;
        }
    }

    internal sealed class Block {
        public string Input,Output,Target;
        public int Count=1;
        public Box Rect;
        readonly List<Row> lines=new List<Row>();
        public Block(Row r){Input=r.text.Trim();Rect=r.Rect;lines.Add(r);}
        internal IEnumerable<Label> Labels(Frame frame=null,List<Box> obstacles=null){
            if(!ScreenWords.CanPaint(Input,Output,Target))yield break;
            var title=lines[0].Fit.Desktop;
            if(lines.Count==1 && Language.Chinese(Target)&&Regex.IsMatch(Input,@"(?i)^(?:(?:resets?|renews?|refreshes?)\s+in\s+|(?:daily|monthly|weekly|\d+\s*h)\s+limit\.?$|\d+(?:[.,]\d+)?%\s*(?:left|used|remaining)\b)")){
                var row=lines[0];row.Fit.Em=Math.Min(row.Fit.Em,Math.Max(12,row.h*1.21));
                Output=Output.TrimEnd('。');
            }
            if(title!=null){
                if(String.IsNullOrWhiteSpace(Output) || Output.Equals(Input,StringComparison.OrdinalIgnoreCase))yield break;
                yield return new Label(lines[0],Output.TrimEnd('。','.')+title.Suffix){Lines=title.Lines};
                yield break;
            }
            string[] translated=LineBreaks.Flow(Output,lines.Select(r=>r.Fit.Ink.Width).ToArray(),Language.Chinese(Target)?lines.Max(r=>r.Fit.Em)*.92:0);
            if(frame!=null && Target=="en" && Input.Any(c=>c>=0x3400 && c<=0x9fff)){
                for(int i=0;i<lines.Count;i++)lines[i].Fit.FitLatin(frame,obstacles,translated[i]);
            }
            // Never draw one unreadable sliver or erase part of a paragraph.
            for(int i=0;i<lines.Count;i++){
                var fit=lines[i].Fit;
                double room=fit.Align==1?fit.Slot.Width:fit.Align==2?fit.Anchor-fit.Slot.Left:fit.Slot.Right-fit.Anchor;
                if(!LineBreaks.Legible(translated[i],room,fit.Em,Target))yield break;
            }
            var phrase=new SpokenLine{heard=Input,translated=Output,Side=2};
            for(int i=0;i<lines.Count;i++)yield return new Label(lines[i],translated[i]){Passage=phrase};
        }
        public static List<Block> Layout(List<Row> rows,string lang){
            // Join only adjacent wrapped text. Keep columns and separate UI controls apart.
            bool cjk=Language.Chinese(lang)||lang=="ja";
            var parts=rows.Where(r=>r.w>=4 && r.h>=5 && !String.IsNullOrWhiteSpace(r.text))
                          .OrderBy(r=>r.y).ThenBy(r=>r.x).ToList();
            var result=new List<Block>();
            var used=ScreenWords.Metadata(parts,lang);
            for(int i=0;i<parts.Count;i++){
                Row r=parts[i];
                if(used.Contains(r)||!ScreenWords.CanRead(r,lang))continue;
                var b=new Block(r);result.Add(b);
                if(r.Fit!=null && r.Fit.Desktop!=null)continue;
                Row prev=r;
                for(int j=i+1;j<parts.Count && b.Count<(lang=="en"?6:4);j++){
                    Row next=parts[j];if(next.Fit!=null && next.Fit.Desktop!=null)continue;
                    int dy=next.y-prev.y-prev.h;
                    if(dy>prev.h*.98+4)break;
                    if(dy<-prev.h*.15 || Math.Abs(next.x-r.x)>Math.Max(6,r.h*.67))continue;
                    if(used.Contains(next))break;
                    if(next.h>r.h*1.44 || next.h<r.h*.67 || next.w>r.w*1.33)continue;
                    if(!ScreenWords.CanRead(next,lang))break;
                    string s=prev.text.Trim(),cont=next.text.Trim();
                    bool closeWrap=lang=="en" && Math.Abs(next.x-r.x)<=Math.Max(4,r.h*.26) && dy<=prev.h*.98+3 &&
                        next.h>=r.h*.74 && prev.w>=prev.h*9 && cont.Length>2 && char.IsLower(cont[0]);
                    if(s.Length<(cjk?12:closeWrap?22:35) || (s.Length+cont.Length)<(cjk?15:40) || b.Input.Length+cont.Length>(cjk?100:lang=="en"?420:270))break;
                    // A wrapped English sentence can continue with a product name or acronym.
                    bool follows=lang=="en" && Math.Abs(next.x-r.x)<=Math.Max(4,r.h*.35) &&
                        (Regex.IsMatch(s,@"(?i)\b(?:my|the|your|their|our|an?|its|for|with|to|at|of|by|from|in|and|or|using|about|on|via)$") ||
                        Regex.IsMatch(cont,@"^(?:[A-Z][A-Z0-9]{1,7}|Al)\b") && prev.w>=prev.h*20);
                    if(!cjk && (!Regex.IsMatch(s,@"\p{L}.*\s+.*\p{L}") || !char.IsLower(cont[0]) && !s.EndsWith(",") && !follows)) break;
                    if(Regex.IsMatch(s,@"[.!?。！？：:;；]$") || !char.IsLetterOrDigit(cont[0]))break;
                    if(!cjk && s.EndsWith("-")) b.Input=b.Input.TrimEnd('-')+cont;
                    else b.Input+=(cjk?"":" ")+cont;
                    b.Rect=Box.Union(b.Rect,next.Rect); b.Count++;b.lines.Add(next);prev=next;used.Add(next);
                }
            }
            return result;
        }
    }
    internal sealed class Result {
        public List<Label> Labels=new List<Label>();
        public List<Box> Obstacles=new List<Box>();
        public Box Area;
        public string Target;
        public int N,Pending;
        public long Recognition,Translation;
    }
    internal sealed class Pipeline {
        readonly LocalEngine engine;
        public Pipeline(LocalEngine worker){engine=worker;}
        public Result Translate(Frame f,string a,string b,bool precise,CancellationToken cancel,Action<double,Result> update,bool autoPair=false){
            var sw=Stopwatch.StartNew();
            cancel.ThrowIfCancellationRequested();
            var rows=engine.Read(f,a,precise);
            if(autoPair && Bilingual.Pair(a,b)){
                cancel.ThrowIfCancellationRequested();
                var alternate=Bilingual.Alternate(engine,f,rows,a,b,precise,cancel);
                if(alternate!=null){string tmp=a;a=b;b=tmp;rows=alternate;}
            }
            cancel.ThrowIfCancellationRequested();
            f.Tiles.Filter(f,rows);
            ScreenContext.Stitch(rows,a);
            if(!precise)ScreenContext.ReadMeters(f,rows,a,b,engine);
            LineFit.Prepare(f,rows);
            f.Tiles.Add(f,rows,a);
            ScreenContext.Mark(f,rows,a);
            ScreenContext.Verify(f,rows,a,b,engine);
            SourceRun.Store(f,rows);
            long ocr=sw.ElapsedMilliseconds;
            var parts=Block.Layout(rows,a);
            foreach(var part in parts)part.Target=b;
            var res=new Result{Area=f.Area,Recognition=ocr,Target=b,N=parts.Count,Obstacles=rows.Select(v=>v.Fit.Slot).ToList()};
            if(parts.Count==0)return res;
            // Only lookup still has the original reading order and columns.
            // Never infer neighbours from the length-sorted model batches below.
            var locations=a=="en" && Language.Chinese(b) && parts.Count>1 ?
                parts.Select(p=>new[]{Math.Max(0,p.Rect.Left),Math.Max(0,p.Rect.Top),Math.Max(1,p.Rect.Height/p.Count)}).ToArray():null;
            string[] vals=engine.Run(parts.Select(p=>p.Input).ToArray(),a,b,true,true,locations);
            var pending=new Dictionary<string,List<Block>>(StringComparer.Ordinal);
            for(int i=0;i<parts.Count;i++){
                Block piece=parts[i];
                if(vals[i]==null){
                    List<Block> same;
                    if(!pending.TryGetValue(piece.Input,out same)){same=new List<Block>();pending[piece.Input]=same;}
                    same.Add(piece);
                } else if(!String.IsNullOrWhiteSpace(vals[i])) {
                    piece.Output=vals[i];res.Labels.AddRange(piece.Labels(f,res.Obstacles));
                }
            }
            var texts=pending.Keys.OrderBy(t=>t.Length).ToArray();res.Pending=texts.Length;
            var step=Stopwatch.StartNew();
            if(update!=null)update(.32,Snapshot(res));
            int start=0;
            bool small=(Language.Chinese(a) && b=="en" || Language.Chinese(b) && a=="en");
            while(start<texts.Length){
                cancel.ThrowIfCancellationRequested();
                int limit=small?28:16, size=0,end=start;
                int budget=small?1680:780;
                while(end<texts.Length && end-start<limit && (size+texts[end].Length<=budget || end==start)){
                    size+=texts[end++].Length;
                }
                string[] batch=texts.Skip(start).Take(end-start).ToArray();
                string[] results=engine.Run(batch,a,b,false,true);
                cancel.ThrowIfCancellationRequested();
                for(int k=0;k<batch.Length;k++){
                    if(String.IsNullOrWhiteSpace(results[k]))continue;
                    foreach(Block piece in pending[batch[k]]){
                        piece.Output=results[k];
                        res.Labels.AddRange(piece.Labels(f,res.Obstacles));
                    }
                }
                start=end;
                if(update!=null && start<texts.Length && step.ElapsedMilliseconds>=165){
                    update(.32+.64*end/Math.Max(1,texts.Length),Snapshot(res));step.Restart();
                }
            }
            res.Translation=sw.ElapsedMilliseconds-ocr;
            return res;
        }
        static Result Snapshot(Result r){
            return new Result{Area=r.Area,Labels=new List<Label>(r.Labels),Target=r.Target,N=r.N,Pending=r.Pending,Recognition=r.Recognition,Obstacles=r.Obstacles};
        }
    }
}
