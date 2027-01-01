// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace YiShi {
    // Final turns only. Short consecutive phrases from the same person are
    // grouped for reading, while outbound speech always uses the original line.
    internal sealed class CallJournal {
        readonly object gate=new object();
        readonly List<SpokenLine> turns=new List<SpokenLine>();
        readonly string prefix;
        internal readonly DateTime Started;
        internal readonly string Root;
        internal volatile bool SaveText;
        internal volatile bool Sealed,Incomplete;
        internal string TextFile="",AudioFile="",Issue="";
        internal CallAudio Audio;
        internal long Length;
        internal Action<string> Warning;
        internal static string Home {get{return Path.Combine(Locations.SettingsRoot,"通话记录");}}
        internal CallJournal(bool save,string root=null){
            Started=DateTime.Now;
            Root=root??Home;
            SaveText=save;
            prefix="通话-"+Started.ToString("yyyyMMdd-HHmmss-fff")+"-"+Guid.NewGuid().ToString("N").Substring(0,7);
        }
        internal bool Recording {get{lock(gate){return Audio!=null && Audio.Running;}}}
        internal int Count {get{lock(gate){return turns.Count;}}}
        internal static string Stamp(long ms){
            long sec=Math.Max(0,ms)/1000;
            return String.Format("{0:00}:{1:00}:{2:00}",sec/3600,sec/60%60,sec%60);
        }
        static bool Asian(char c){return c>=0x2e80 && c<=0x9fff || c>=0xac00 && c<=0xd7af || c>=0xff00 && c<=0xffef;}
        static string Join(string l,string r){
            l=(l??"").Trim();r=(r??"").Trim();
            if(l=="" || r=="")return l+r;
            char a=l[l.Length-1],b=r[0];
            return l+((Asian(a) || Asian(b) || ",.!?;:'".Contains(b))?"":" ")+r;
        }
        internal void Add(SpokenLine line){
            if(line==null || line.partial || String.IsNullOrWhiteSpace(line.heard))return;
            lock(gate){
                if(Sealed)return;
                int i=turns.Count;
                while(i>0 && turns[i-1].At>line.At)i--;
                var last=i>0?turns[i-1]:null;
                var group=new SpokenLine{At=line.At,Until=line.Until,Side=line.Side,From=line.From,To=line.To,
                    heard=line.heard.Trim(),translated=(line.translated??"").Trim()};
                if(last!=null && last.Side==line.Side && last.From==line.From && last.To==line.To &&
                    line.At-last.Until<=1650 && last.heard.Length<850 && line.Until-last.At<85000){
                    group.At=last.At;group.Until=Math.Max(last.Until,line.Until);
                    group.heard=Join(last.heard,line.heard);group.translated=Join(last.translated,line.translated);
                    turns[i-1]=group;
                }else turns.Insert(i,group);
                line.Group=group;
                Length=Math.Max(Length,line.Until);
            }
        }
        internal bool Revise(SpokenLine old,SpokenLine corrected){
            lock(gate){
                if(Sealed)return false;
                int n=turns.IndexOf(old);if(n<0)return false;
                corrected.At=old.At;corrected.Until=old.Until;turns[n]=corrected;return true;
            }
        }
        internal SpokenLine[] Snapshot(){lock(gate){return turns.ToArray();}}
        internal static string SideName(int i){return i==0?"对方":"我";}
        static string Brief(SpokenLine l){
            string s=(l.Side==0 && !String.IsNullOrWhiteSpace(l.translated))?l.translated:l.heard;
            return Regex.Replace(s,@"\s+"," ").Trim();
        }
        static readonly Regex task=new Regex(@"约定|决定|确认|安排|明天|下周|今天|之前|截止|记得|需要|发给|请|负责|同意|改到|就定|几点|日期|\d+[:：点时日月号]|\b(?:agreed?|will|must|shall|please|decided?|meet|send|due|deadline|tomorrow|today|by|next|need)\b",RegexOptions.IgnoreCase);
        internal string Summary(){
            var lines=Snapshot();
            if(lines.Length==0)return "还没有识别到完整的发言。";
            var report=new StringBuilder();
            report.AppendLine("共 "+lines.Length+" 段发言，其中对方 "+lines.Count(l=>l.Side==0)+" 段，我 "+lines.Count(l=>l.Side==1)+" 段。");
            var seen=new HashSet<string>();
            var questions=new List<string>();var decisions=new List<string>();var key=new List<string>();
            foreach(var l in lines){
                var s=Brief(l);
                foreach(var sentence in Regex.Split(s,@"(?<=[。！？!?])\s*|(?<=\.)\s+")){
                    if(String.IsNullOrWhiteSpace(sentence) || !seen.Add(sentence))continue;
                    var note=" · "+Stamp(l.At)+" "+SideName(l.Side)+"　"+(sentence.Length<=180?sentence:sentence.Substring(0,179)+"…");
                    if(sentence.EndsWith("?") || sentence.EndsWith("？"))questions.Add(note);
                    else if(task.IsMatch(sentence))decisions.Add(note);
                    else if(sentence.Length>=5)key.Add(note);
                }
            }
            Action<string,List<string>,int> section=(title,items,n)=>{
                if(items.Count==0)return;
                report.AppendLine().AppendLine(title);
                var selected=items.Count<=n?items:items.Take(n/2).Concat(items.Skip(items.Count-(n-n/2))).ToList();
                foreach(var value in selected)report.AppendLine(value);
            };
            section("时间和安排",decisions,6);section("提到的问题",questions,4);
            section("谈话要点",key,decisions.Count+questions.Count>0?3:6);
            return report.ToString().TrimEnd();
        }
        internal string Transcript(){
            var b=new StringBuilder();
            foreach(var l in Snapshot()){
                b.Append("[").Append(Stamp(l.At)).Append("] ").AppendLine(SideName(l.Side));
                b.AppendLine(l.heard);
                if(!String.IsNullOrWhiteSpace(l.translated))b.AppendLine(l.translated);
                b.AppendLine();
            }
            return b.ToString().TrimEnd();
        }
        internal string Document(){
            return "一式 · 通话记录    "+Started.ToString("yyyy-MM-dd HH:mm:ss")+"    "+Stamp(Length)+"\r\n"+
                (Incomplete?"有部分声音未能处理，请核对原始内容。\r\n":"")+
                "\r\n本地摘要（根据识别结果摘录，请核对日期和人名）\r\n"+Summary()+"\r\n\r\n双语全文\r\n"+Transcript()+"\r\n";
        }
        static string[] Past(string path,string pattern){
            try{
                if(!Locations.Local(path)||!Directory.Exists(path))return new string[0];
                return Directory.EnumerateFiles(path,pattern,SearchOption.TopDirectoryOnly)
                    .Where(f=>Locations.Local(f)&&Regex.IsMatch(Path.GetFileName(f),@"^通话-\d{8}-\d{6}-\d{3}-[a-f0-9]{7}(?:-\d+)?\.(?:txt|wav)$"))
                    .OrderByDescending(f=>Path.GetFileName(f),StringComparer.Ordinal).ToArray();
            }catch{return new string[0];}
        }
        internal static string[] Past(string path){return Past(path,"通话-*.txt");}
        internal static string[] Voices(string path){return Past(path,"通话-*.wav");}
        int take;
        internal void StartAudio(long offset){
            lock(gate){
                if(Sealed || Audio!=null)return;
                if(!Locations.Local(Root))throw new IOException();
                Directory.CreateDirectory(Root);
                string file=Path.Combine(Root,prefix+"-"+(++take)+".wav");
                Audio=new CallAudio(file,offset,Warn);
                AudioFile=file;
            }
        }
        void Warn(string s){Issue=s;var w=Warning;if(w!=null)w(s);}
        internal void Samples(int side,byte[] data,long time){
            lock(gate){if(Audio!=null)Audio.Push(side,data,time);}
        }
        internal void StopAudio(){
            CallAudio a;lock(gate){a=Audio;Audio=null;}
            if(a!=null)a.Dispose();
        }
        internal void Seal(long end,bool lost){
            lock(gate){
                if(Sealed)return;
                Length=Math.Max(end,Length);Incomplete=lost;Sealed=true;
            }
            StopAudio();
            if(!SaveText || Count==0)return;
            try{
                if(!Locations.Local(Root))throw new IOException();
                Directory.CreateDirectory(Root);
                string path=Path.Combine(Root,prefix+".txt");
                WriteTo(path,Document());TextFile=path;
            }catch{Warn("记录保存失败，仍可在本次记录中复制全文");}
        }
        internal static void WriteTo(string file,string text){
            if(!Locations.Local(file))throw new IOException("请选择本地文件");
            using(var output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.Read))
            using(var writer=new StreamWriter(output,new UTF8Encoding(true)))writer.Write(text);
        }
    }

    // A single bounded disk worker keeps filesystem latency off the two WASAPI
    // capture threads. Left = remote computer audio, right = chosen microphone.
    internal sealed class CallAudio : IDisposable {
        sealed class Chunk {internal long End;internal int Channel;internal byte[] Data;}
        readonly BlockingCollection<Chunk> input=new BlockingCollection<Chunk>(256);
        readonly long start;
        readonly Action<string> warn;
        readonly Thread worker;
        readonly FileStream output;
        readonly byte[] buffer=new byte[4096*4];
        readonly long[] next=new long[2];
        long first;
        int used;
        int stopped;
        volatile bool failed;
        internal bool Running {get{return !failed && Volatile.Read(ref stopped)==0;}}
        internal CallAudio(string file,long offset,Action<string> error){
            start=offset;warn=error;
            output=new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.Read,32768);
            try{
                Header();worker=new Thread(Write);worker.Name="YiShi local recording";worker.Start();
            }catch{output.Dispose();throw;}
        }
        void Header(){
            long end=output.Position;
            int size=(int)Math.Max(0,end-44);
            output.Position=0;
            using(var w=new BinaryWriter(output,Encoding.ASCII,true)){
                w.Write(Encoding.ASCII.GetBytes("RIFF"));w.Write(size+36);
                w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((short)1);
                w.Write((short)2);w.Write(16000);w.Write(64000);w.Write((short)4);w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data"));w.Write(size);
            }
            output.Position=Math.Max(44,end);
        }
        // LIST/INFO is optional and sits after the PCM payload. Only the RIFF size changes.
        void Stamp(){
            byte[] value=Encoding.ASCII.GetBytes("YiShi 1.0.0\0");
            using(var w=new BinaryWriter(output,Encoding.ASCII,true)){
                w.Write(Encoding.ASCII.GetBytes("LIST"));w.Write(12+value.Length);
                w.Write(Encoding.ASCII.GetBytes("INFOISFT"));w.Write(value.Length);w.Write(value);
                w.Flush();
                int size=checked((int)output.Position-8);
                output.Position=4;w.Write(size);
                output.Position=size+8;
            }
        }
        internal void Push(int side,byte[] data,long ms){
            if(!Running || data.Length<2)return;
            try{
                if(!input.TryAdd(new Chunk{Data=(byte[])data.Clone(),Channel=side,End=ms}) && !failed){
                    failed=true;warn("磁盘繁忙，录音已停止，文字翻译继续");input.CompleteAdding();
                }
            }catch(InvalidOperationException){}
        }
        void Commit(int samples){
            if(output.Position+samples*4L>=Int32.MaxValue-64)throw new IOException();
            output.Write(buffer,0,samples*4);first+=samples;used=Math.Max(0,used-samples);
            if(used>0)Buffer.BlockCopy(buffer,samples*4,buffer,0,used*4);
            Array.Clear(buffer,used*4,buffer.Length-used*4);
            if(first%81920==0)Header();
        }
        void Append(Chunk part){
            int side=part.Channel;
            long pos=Math.Max(0,(part.End-start)*16-part.Data.Length/2);
            if(Math.Abs(next[side]-pos)<1600)pos=next[side];
            pos=Math.Max(first,Math.Max(next[side],pos));
            for(int j=0;j+1<part.Data.Length;j+=2,pos++){
                while(pos>=first+4096)Commit(2048);
                int index=(int)(pos-first);
                int offset=index*4+side*2;
                buffer[offset]=part.Data[j];buffer[offset+1]=part.Data[j+1];
                used=Math.Max(used,index+1);
            }
            next[side]=pos;
        }
        void Write(){
            try{
                foreach(var chunk in input.GetConsumingEnumerable()){
                    try{Append(chunk);}finally{Array.Clear(chunk.Data,0,chunk.Data.Length);}
                }
                if(used>0)Commit(used);
            }catch{failed=true;warn("本地录音写入失败，请检查可用空间");}
            finally{
                try{Header();if(!failed)Stamp();output.Dispose();}catch{try{output.Dispose();}catch{}}
                Array.Clear(buffer,0,buffer.Length);
            }
        }
        public void Dispose(){
            if(Interlocked.Exchange(ref stopped,1)!=0)return;
            input.CompleteAdding();
            if(Thread.CurrentThread!=worker)worker.Join(4000);
        }
    }
}
