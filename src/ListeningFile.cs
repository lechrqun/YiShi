// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace YiShi {
    // Windows Media Foundation reads the selected local file's first audio
    // stream only. No playback, microphone, remote URLs or video extraction.
    internal static class FilmFile {
        const uint All=0xfffffffe,Audio=0xfffffffd;
        [DllImport("mfplat.dll",PreserveSig=false)]static extern void MFStartup(uint version,uint flags);
        [DllImport("mfplat.dll")]static extern int MFShutdown();
        [DllImport("mfplat.dll",PreserveSig=false,CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern void MFCreateFile(int access,int mode,int flags,string path,out IntPtr stream);
        [DllImport("mfreadwrite.dll",PreserveSig=false)]static extern void MFCreateSourceReaderFromByteStream(IntPtr stream,IntPtr options,out Reader reader);
        [DllImport("mfplat.dll",PreserveSig=false)]static extern void MFCreateMediaType(out MediaType mediaType);
        [DllImport("mfplat.dll",PreserveSig=false)]static extern void MFCreateWaveFormatExFromMFMediaType(MediaType format,out IntPtr wave,out uint length,uint flags);
        [ComImport,Guid("70AE66F2-C809-4E4F-8915-BDCB406B7993"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Reader {
            void GetSelection();
            void Select(uint stream,bool value);
            void NativeType();
            void CurrentType(uint stream,out MediaType type);
            void SetType(uint stream,IntPtr reserved,MediaType type);
            void Position(ref Guid format,ref SeekValue value);
            void Read(uint stream,uint flags,out uint actual,out uint result,out long timestamp,out Sample sample);
        }
        // The uncalled slots preserve the native IMFAttributes vtable order.
        [ComImport,Guid("44AE0FA8-EA31-4109-8D2E-4CAE4997C555"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface MediaType {
            void A01();void A02();void A03();void A04();void A05();void A06();void A07();void A08();void A09();void A10();
            void A11();void A12();void A13();void A14();void A15();void A16();void A17();void A18();void A19();void A20();
            void A21();void SetGuid(ref Guid key,ref Guid value);
        }
        [ComImport,Guid("C40A00F2-B93A-4D80-AE8C-5A1C634F58E4"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Sample {
            void A01();void A02();void A03();void A04();void A05();void A06();void A07();void A08();void A09();void A10();
            void A11();void A12();void A13();void A14();void A15();void A16();void A17();void A18();void A19();void A20();
            void A21();void A22();void A23();void A24();void A25();void A26();void A27();void A28();void A29();void A30();
            void Flags();void SetFlags();void Time();void SetTime();void Span();void SetSpan();void Count();void Get();
            void Contiguous(out MediaBuffer buffer);
        }
        [ComImport,Guid("045FA593-8799-42B8-BC8D-8968C6453507"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface MediaBuffer {
            void Lock(out IntPtr data,out uint max,out uint length);
            void Unlock();
        }
        static void Release(object value){if(value!=null)Marshal.ReleaseComObject(value);}
        internal static bool Local(string path){
            if(String.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path) || path.StartsWith(@"\\") ||
               path.IndexOf(':',2)>=0 || !File.Exists(path))return false;
            var drive=new DriveInfo(Path.GetPathRoot(path));
            if(drive.DriveType==DriveType.Network)return false;
            switch(Path.GetExtension(path).ToLowerInvariant()){
                case ".mp4":case ".m4v":case ".mov":case ".mkv":case ".wmv":
                case ".m4a":case ".mp3":case ".wav":case ".wma":return true;
                default:return false;
            }
        }
        [StructLayout(LayoutKind.Explicit,Size=24)]
        struct SeekValue {[FieldOffset(0)]public short Type;[FieldOffset(8)]public long Value;}
        internal static void Decode(string path,CancellationToken token,Action<byte[]> send,int startMs=0,Action<int,int> playback=null){
            token.ThrowIfCancellationRequested();
            if(!Local(path))throw new InvalidDataException("请选择本机媒体文件");
            IntPtr input=IntPtr.Zero,wave=IntPtr.Zero;Reader reader=null;MediaType desired=null,current=null;
            MFStartup(0x20070,0);
            try{
                MFCreateFile(1,0,0,path,out input);
                MFCreateSourceReaderFromByteStream(input,IntPtr.Zero,out reader);
                reader.Select(All,false);reader.Select(Audio,true);
                MFCreateMediaType(out desired);
                var major=new Guid("48eba18e-f8c9-4687-bf11-0a74c9f96a8f");
                var audio=new Guid("73647561-0000-0010-8000-00aa00389b71");
                var sub=new Guid("f7e34c9a-42e8-4714-b74b-cb29d72c35e5");
                var pcm=new Guid("00000001-0000-0010-8000-00aa00389b71");
                desired.SetGuid(ref major,ref audio);desired.SetGuid(ref sub,ref pcm);
                reader.SetType(Audio,IntPtr.Zero,desired);
                // An AAC decoder can negotiate its actual PCM layout on the
                // first sample. Wait for that sample before opening a sink.
                int channels=0,rate=0,stride=0,bits=0;
                bool direct=false,formatKnown=false;
                MonoStream filter=null;
                Action<IntPtr,int,bool> push=delegate(IntPtr ptr,int frames,bool silence){
                    if(!direct){filter.Feed(ptr,frames,silence);return;}
                    var raw=new byte[frames*stride];
                    if(!silence)Marshal.Copy(ptr,raw,0,raw.Length);
                    send(raw);
                };
                long total=0;int empty=0;
                if(startMs>0){
                    Guid format=Guid.Empty;var pos=new SeekValue{Type=20,Value=(long)startMs*10000};
                    try{reader.Position(ref format,ref pos);}catch(COMException){}
                }
                for(;;){
                    token.ThrowIfCancellationRequested();
                    Sample sample=null;MediaBuffer buffer=null;
                    try{
                        uint flags,actual;long timestamp;
                        reader.Read(Audio,0,out actual,out flags,out timestamp,out sample);
                        if((flags&1)!=0)throw new InvalidDataException("Media reader error");
                        // MF_SOURCE_READERF_CURRENTMEDIATYPECHANGED (0x20)
                        // is a notification, including on otherwise valid streams.
                        if((flags&0x20)!=0 || (!formatKnown&&sample!=null)){
                            if(wave!=IntPtr.Zero){Marshal.FreeCoTaskMem(wave);wave=IntPtr.Zero;}
                            if(current!=null){Release(current);current=null;}
                            reader.CurrentType(Audio,out current);
                            uint bytes;MFCreateWaveFormatExFromMFMediaType(current,out wave,out bytes,0);
                            if(bytes<16)throw new InvalidDataException("Truncated media format");
                            int tag=(ushort)Marshal.ReadInt16(wave,0);
                            if(tag!=1 && !(tag==65534 && bytes>=40 && Marshal.ReadInt16(wave,16)>=22 &&
                                (Guid)Marshal.PtrToStructure(IntPtr.Add(wave,24),typeof(Guid))==pcm))
                                throw new NotSupportedException("Expected PCM audio");
                            int ch=Marshal.ReadInt16(wave,2),hz=Marshal.ReadInt32(wave,4);
                            int step=Marshal.ReadInt16(wave,12),depth=Marshal.ReadInt16(wave,14);
                            if(ch<1||ch>32||hz<8000||hz>384000||step!=ch*depth/8||
                                (depth!=16&&depth!=24&&depth!=32))throw new NotSupportedException("Unsupported PCM layout");
                            if(formatKnown && (ch!=channels||hz!=rate||step!=stride||depth!=bits))
                                throw new NotSupportedException("The audio format changed during playback");
                            if(!formatKnown&&sample!=null){
                                channels=ch;rate=hz;stride=step;bits=depth;total=(long)startMs*rate/1000;
                                direct=playback!=null && channels<=2 && bits==16 && rate<=96000;
                                if(playback!=null)playback(direct?rate:16000,direct?channels:1);
                                filter=direct?null:new MonoStream(rate,channels,bits,false,send);
                                formatKnown=true;
                            }
                        }
                        if(sample!=null){
                            sample.Contiguous(out buffer);IntPtr data;uint capacity,length;
                            buffer.Lock(out data,out capacity,out length);
                            try{
                                if(length>capacity || length%stride!=0 || (long)length>stride*rate*8L)
                                    throw new InvalidDataException("Size "+length+" capacity "+capacity+" stride "+stride);
                                // Retain a delayed soundtrack or a missing
                                // audio segment on the movie's time axis.
                                long at=(long)Math.Round(timestamp*(rate/10000000.0));
                                // Honor the file's timestamp on both decode paths. Ignore sub-frame
                                // container rounding, preserve real gaps, trim seek preroll and overlaps.
                                long tolerance=Math.Max(1,rate/500);
                                if(at>total+tolerance){
                                    if(at-total>rate*900L)throw new InvalidDataException("Implausible gap at "+at);
                                    while(total<at){
                                        token.ThrowIfCancellationRequested();
                                        int gap=(int)Math.Min(rate,at-total);
                                        push(IntPtr.Zero,gap,true);total+=gap;
                                    }
                                }
                                int frames=(int)length/stride;
                                int trim=at<total-tolerance?(int)Math.Min(frames,total-at):0;
                                if(frames>trim)push(IntPtr.Add(data,trim*stride),frames-trim,false);
                                total+=frames-trim;empty=0;
                            }finally{buffer.Unlock();}
                        }else if(++empty>1000)throw new InvalidDataException("Too many empty timestamps");
                        if((flags&2)!=0)break;
                    }finally{Release(buffer);Release(sample);}
                }
                if(filter!=null)filter.Flush();if(total==0)throw new InvalidDataException("No audio samples");
            }finally{
                if(wave!=IntPtr.Zero)Marshal.FreeCoTaskMem(wave);
                Release(current);Release(desired);Release(reader);
                if(input!=IntPtr.Zero)Marshal.Release(input);
                MFShutdown();
            }
        }
        internal static string Clock(int ms){
            return String.Format(CultureInfo.InvariantCulture,"{0:D2}:{1:D2}:{2:D2},{3:D3}",
                ms/3600000,ms/60000%60,ms/1000%60,ms%1000);
        }
        static string Clean(string value){
            return value.Replace('\r',' ').Replace('\n',' ').Replace("-->","→").Replace("<","＜").Replace(">","＞").Trim();
        }
        // Preview and export share exact caption boundaries, including gaps.
        internal static int CueEnd(IList<SpokenLine> lines,int i){
            var line=lines[i];int start=Math.Max(0,line.startMs);
            int end=line.ExactTime?line.endMs:Math.Max(start+790,line.endMs+170);
            if(i+1<lines.Count)end=Math.Min(end,lines[i+1].startMs-1);
            return Math.Max(start+1,end);
        }
        internal static int CueAt(IList<SpokenLine> lines,int ms){
            int lo=0,hi=lines.Count;
            while(lo<hi){
                int mid=lo+(hi-lo)/2;
                if(lines[mid].startMs<=ms)lo=mid+1;else hi=mid;
            }
            return lo>0 && ms<CueEnd(lines,lo-1)?lo-1:-1;
        }
        internal static string Subtitle(SpokenLine line,bool dual){
            string heard=(line.heard??"").Trim(),text=(line.translated??"").Trim();
            if(text.Length==0||text==heard)return heard;
            return dual && heard.Length!=0?heard+"\n"+text:text;
        }
        internal static string Srt(IList<SpokenLine> lines,bool dual){
            var s=new StringBuilder();
            for(int i=0;i<lines.Count;i++){
                var line=lines[i];int start=Math.Max(0,line.startMs);
                int end=CueEnd(lines,i);
                s.AppendLine((i+1).ToString(CultureInfo.InvariantCulture));
                s.AppendLine(Clock(start)+" --> "+Clock(Math.Max(start+1,end)));
                bool translated=!String.IsNullOrWhiteSpace(line.translated) && line.heard!=line.translated;
                if(dual || !translated)s.AppendLine(Clean(line.heard));
                if(translated)s.AppendLine(Clean(line.translated));
                s.AppendLine();
            }
            return s.ToString();
        }
    }

    internal sealed partial class MovieText {
        internal string ComputeLabel{get{return engine.ComputeLabel;}}
        internal bool Enhanced;
        internal void BeginFile(string path,Action<int,int> progress,Action<List<SpokenLine>> completed,Action<SpokenLine> ready=null){
            var token=quit.Token;
            Task.Run(delegate{
                var lines=new List<SpokenLine>();
                using(var buffer=new MemoryStream(32768)){
                    try{
                        Enhanced=engine.ReadyForVoice(from,to,false,Enhanced);
                        var elapsed=Stopwatch.StartNew();long bytes=0;int confirmed=0;
                        Action<bool> flush=last=>{
                            token.ThrowIfCancellationRequested();
                            var data=buffer.ToArray();
                            bytes+=data.Length;
                            Array.Clear(buffer.GetBuffer(),0,data.Length);buffer.SetLength(0);
                            try{
                                var response=engine.Listen(data,0,from,to,false,last,true,false,true);
                                confirmed=response.cursorMs;
                                foreach(var line in response.lines){
                                    if(line.partial || String.IsNullOrWhiteSpace(line.heard))continue;
                                    line.Side=2;line.From=from;line.To=to;
                                    lines.Add(line);
                                    if(ready!=null)ready(line);
                                }
                            }finally{Array.Clear(data,0,data.Length);}
                            if(elapsed.ElapsedMilliseconds>330 || last){
                                progress(last?(int)(bytes/32):confirmed,lines.Count);elapsed.Restart();
                            }
                        };
                        FilmFile.Decode(path,token,part=>{
                            token.ThrowIfCancellationRequested();
                            buffer.Write(part,0,part.Length);
                            if(buffer.Length>=30720)flush(false);
                        });
                        flush(true);
                        token.ThrowIfCancellationRequested();
                        if(lines.Count==0)Error("没有识别到对白，请检查音轨或原文语言");
                        else completed(lines);
                    }catch(OperationCanceledException){}
                    catch{
                        if(!token.IsCancellationRequested)Error("预译失败。请检查本地语音资源及 Windows 解码支持，或改用电脑声音。");}
                    finally{Array.Clear(buffer.GetBuffer(),0,(int)buffer.Length);quit.Dispose();}
                }
            });
        }
    }
}
