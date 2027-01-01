// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace YiShi {
    internal sealed class StudyBeat {
        internal string Primary,Secondary;
        internal int Voice;
    }
    internal sealed class ListeningQuiz {
        internal string Question,Why;
        internal string[] Options;
        internal int Key,Answer=-1;
    }
    internal sealed class ListeningTrack {
        internal string Set,Title,Language="en",Other="zh",Media="";
        internal StudyCast Cast;
        internal readonly List<StudyBeat> Beats=new List<StudyBeat>();
        internal readonly List<ListeningQuiz> Questions=new List<ListeningQuiz>();
        internal static readonly string[] Sections={"长对话","考试听力","故事","我的导入"};
        internal bool Imported {get{return Set==Sections[3];}}
        internal static List<ListeningTrack> Read(){
            var all=new List<ListeningTrack>();ListeningTrack track=null;
            using(var resource=Assembly.GetExecutingAssembly().GetManifestResourceStream("YiShi.ListeningRoom"))
            using(var reader=new StreamReader(resource,Encoding.UTF8,true)){
                string line;
                while((line=reader.ReadLine())!=null){
                    if(String.IsNullOrWhiteSpace(line))continue;
                    char kind=line[0];
                    var parts=line.Substring(1).Trim().Split('|');
                    if(kind=='@'){
                        if(parts.Length!=2 || !Sections.Contains(parts[0]))throw new InvalidDataException();
                        track=new ListeningTrack{Set=parts[0],Title=parts[1],Cast=StudyCast.BuiltIn(parts[1])};all.Add(track);
                    }else if(kind=='?'){
                        if(track==null || parts.Length!=6)throw new InvalidDataException();
                        track.Questions.Add(new ListeningQuiz{Question=parts[0],Options=parts.Skip(1).Take(3).ToArray(),Key=Int32.Parse(parts[4]),Why=parts[5]});
                    }else{
                        if(track==null || (kind!='A' && kind!='B') || parts.Length!=3)throw new InvalidDataException();
                        track.Beats.Add(new StudyBeat{Primary=parts[1],Secondary=parts[2],Voice=kind=='A'?0:1});
                    }
                }
            }
            return all;
        }
        static IEnumerable<string> Shorten(string raw){
            var text=raw.Trim();
            while(text.Length>210){
                int n=text.LastIndexOfAny(new[]{'.','!','?',',','，','。','！','？','；',' ','、'},199);
                if(n<45)n=199;
                if(Char.IsHighSurrogate(text[n]))n--;
                yield return text.Substring(0,n+1).Trim();
                text=text.Substring(n+1).TrimStart();
            }
            if(text.Length>0)yield return text;
        }
        internal static ListeningTrack Text(string input,string title,string language,bool subtitle=false){
            if(String.IsNullOrWhiteSpace(input) || input.Length>150000 || input.Contains("\0"))
                throw new InvalidDataException("请使用非空的纯文字，最多十五万字。");
            if(YiShi.Language.Find(language)==null)throw new InvalidDataException("请先选择朗读语言。");
            var track=new ListeningTrack{Set=Sections[3],Language=language,Other=YiShi.Language.Chinese(language)?"en":"zh",Title=title};
            bool captions=subtitle || input.Contains("-->");
            int voice=0;
            foreach(var raw in input.Replace("\r","").Split('\n')){
                string text=raw.Trim();
                if(captions){
                    if(text.Contains("-->") || Regex.IsMatch(text,@"^(\d+|WEBVTT.*|NOTE(?:\s.*)?)$"))continue;
                    text=Regex.Replace(text,@"<[^>]{1,160}>","").Trim();
                }
                text=Regex.Replace(text,@"^\[\d{1,3}:\d\d(?:[.,]\d+)?\]\s*","").Trim();
                if(text=="")continue;
                var role=Regex.Match(text,@"^(A|B|甲|乙|男|女)\s*[:：]\s*",RegexOptions.IgnoreCase);
                if(role.Success){
                    voice="B乙男".Contains(role.Groups[1].Value.ToUpperInvariant())?1:0;
                    text=text.Substring(role.Length);
                }
                int sep=text.IndexOfAny(new[]{'|','\t'});
                string translated=sep>0?text.Substring(sep+1).Trim():"";
                if(sep>0)text=text.Substring(0,sep).Trim();
                foreach(var phrase in Shorten(text)){
                    if(!phrase.Any(Char.IsLetterOrDigit))continue;
                    if(track.Beats.Count>=2000)throw new InvalidDataException("材料超过两千段，请分章节导入。");
                    track.Beats.Add(new StudyBeat{Primary=phrase,Secondary=translated,Voice=voice});translated="";
                }
            }
            if(track.Beats.Count==0)throw new InvalidDataException("没有读到可朗读的文字。");
            return track;
        }
        internal static ListeningTrack FileInput(string file,string lang){
            if(!Locations.Local(file) || !File.Exists(file))throw new InvalidDataException("请选择本机现存的文件。");
            string name=Path.GetFileNameWithoutExtension(file),ext=Path.GetExtension(file).ToLowerInvariant();
            if(FilmFile.Local(file))return new ListeningTrack{Set=Sections[3],Title=name,Media=file};
            if(!new[]{".txt",".srt",".vtt",".lrc"}.Contains(ext))
                throw new InvalidDataException("支持文字、字幕，以及 MP3、WAV、M4A 和常用视频。");
            if(new FileInfo(file).Length>640000)throw new InvalidDataException("文字文件太大，请按章节分开。");
            string text;
            try{text=File.ReadAllText(file,new UTF8Encoding(false,true));}
            catch(DecoderFallbackException){text=File.ReadAllText(file,Encoding.GetEncoding(936));}
            return Text(text,name,lang,ext==".srt" || ext==".vtt");
        }
    }

    // Synthesis runs ahead by at most two sentences, independently of device
    // playback. No imported text, generated samples or filenames are persisted.
    internal sealed class LessonStream : IDisposable {
        readonly CancellationTokenSource stop=new CancellationTokenSource();
        readonly System.Collections.Concurrent.BlockingCollection<Wave> ready=new System.Collections.Concurrent.BlockingCollection<Wave>(2);
        readonly ListeningTrack track;
        readonly string output,language,agreement;
        readonly bool secondary,cast,partnerCast;
        readonly int first,actor,partner;
        int speed;
        internal volatile bool Paused;
        internal Action<int> Position;
        internal Action<string> Done;
        internal Action<string,Wave,CancellationToken> Sink=null;
        internal LessonStream(ListeningTrack item,bool other,int start,string endpoint,Options opt){
            track=item;secondary=other;first=start;output=endpoint??"";
            language=other?item.Other:item.Language;agreement=opt.VoiceAgreement;int english=ManualVoice.EnglishSelection(opt);
            if(item.Cast!=null){
                bool en=language=="en";
                string voices=item.Cast.Pair(opt,en);
                int a=voices[0]-'0',b=voices[voices.Length-1]-'0';
                cast=en?a>=2:YiShi.Language.Chinese(language);
                partnerCast=en?b>=2:YiShi.Language.Chinese(language);
                actor=en&&cast?a-2:a;
                partner=en&&partnerCast?b-2:b;
            }else{
                actor=language=="en"?(english>=2?english-2:english):ManualVoice.Role(opt,false);
                partner=language=="en"?actor^1:ManualVoice.Role(opt,true);
                partnerCast=cast=language=="en"?english>=2:YiShi.Language.Chinese(language);
            }
            Speed(opt.VoiceSpeed);
        }
        internal void Speed(double value){Interlocked.Exchange(ref speed,(int)Math.Round(value*100));}
        internal int Speaker(int i){
            if(YiShi.Language.Chinese(language)||language=="en")return track.Beats[i].Voice==0?actor:partner;
            return track.Beats[i].Voice;
        }
        internal bool IsCharacter(int i){return track.Beats[i].Voice==0?cast:partnerCast;}
        internal Wave Render(LocalEngine engine,int i,CancellationToken token){
            var beat=track.Beats[i];
            int voice=Speaker(i);
            string text=secondary?beat.Secondary:beat.Primary;
            double rate=Volatile.Read(ref speed)/100.0;
            // Never catch a character failure and replace that turn with a
            // different speaker. The model pool can retry the same actor on CPU.
            Wave sample=IsCharacter(i)?ManualVoice.Generate(engine,text,language,voice,rate,token,track.Cast!=null):
                engine.Say(text,language,voice%2,rate,agreement,false,language=="en");
            int gap=track.Set=="长对话" || track.Imported?170:280;
            int extra=(int)(sample.Rate*(gap/1000.0)/Math.Max(.65,rate))*2;
            Array.Resize(ref sample.Pcm,sample.Pcm.Length+extra);
            return sample;
        }
        void Hold(CancellationToken token){
            while(Paused){token.ThrowIfCancellationRequested();Thread.Sleep(30);}
            token.ThrowIfCancellationRequested();
        }
        internal async void Start(){
            var token=stop.Token;
            string fault="";
            var producer=Task.Run(delegate{
                try{
                    using(var engine=new LocalEngine())
                    using(token.Register(engine.Dispose)){
                        for(int i=first;i<track.Beats.Count;i++){
                            Hold(token);
                            ready.Add(Render(engine,i,token),token);
                        }
                    }
                }finally{ready.CompleteAdding();}
            });
            bool started=false;
            try{
                await Task.Run(delegate{
                    using(var it=ready.GetConsumingEnumerable(token).GetEnumerator()){
                        int n=first;
                        if(!it.MoveNext())return;
                        int rate=it.Current.Rate;
                        Func<Wave> next=delegate{
                            Hold(token);var sample=it.Current;
                            if(rate!=sample.Rate)sample=Resample(sample,rate);
                            if(Position!=null)Position(n);n++;
                            return sample;
                        };
                        started=true;
                        if(Sink!=null){
                            do{var frame=next();Sink(output,frame,token);}while(it.MoveNext());
                        }else CoreSound.PlaySequence(CoreSound.Speaker(output).Id,next().Pcm,rate,token,()=>it.MoveNext()?next().Pcm:null,()=>Paused);
                    }
                });
                await producer;
            }catch(OperationCanceledException){}
            catch{if(!token.IsCancellationRequested)fault=producer.IsFaulted || !started?
                (cast?"人物朗读未完成，请检查人物包与可用内存。可以从当前句重试。":"此段未能合成，请核对朗读语言与语音包"):
                "朗读输出不可用，请重选播放设备";}
            {
                bool cancelled=token.IsCancellationRequested;
                Dispose();
                try{await producer;}catch{}
                ready.Dispose();
                if(!cancelled && Done!=null)Done(fault);
            }
        }
        static Wave Resample(Wave wave,int target){
            int n=wave.Pcm.Length/2;
            var outBytes=new byte[(int)Math.Round(n*(double)target/wave.Rate)*2];
            for(int i=0;i<outBytes.Length/2;i++){
                double p=i*(double)wave.Rate/target;int a=Math.Min(n-1,(int)p),b=Math.Min(n-1,a+1);
                double t=p-a;
                int val=(int)(BitConverter.ToInt16(wave.Pcm,a*2)*(1-t)+BitConverter.ToInt16(wave.Pcm,b*2)*t);
                outBytes[i*2]=(byte)val;outBytes[i*2+1]=(byte)(val>>8);
            }
            return new Wave(outBytes,target);
        }
        public void Dispose(){if(!stop.IsCancellationRequested)stop.Cancel();}
    }
}
