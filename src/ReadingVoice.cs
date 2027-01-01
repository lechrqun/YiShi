// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Controls;
using U=YiShi.StudioUI;

namespace YiShi {
    internal static class ManualVoice {
        internal static readonly string[] Names={"小禾","阿川","晴晴","林叔"};
        // Migrate former 4/5 basic settings to the corresponding natural lead.
        internal static int Lead(int value){return value>=0&&value<4?value:value==5?1:0;}
        internal static int Role(Options opt,bool second){
            int first=Lead(opt.MandarinReading);
            return !second?first:opt.MandarinPartner<0||opt.MandarinPartner>3||opt.MandarinPartner==first?first^1:opt.MandarinPartner;
        }
        internal static void SetRole(Options opt,bool second,int value){
            if(value<0||value>=4)return;
            int first=Role(opt,false),other=Role(opt,true);
            if(second){
                if(value==first)opt.MandarinReading=other;
                opt.MandarinPartner=value;
            }else{
                if(value==other && opt.MandarinPartner>=0)opt.MandarinPartner=first;
                opt.MandarinReading=value;
            }
        }
        internal static readonly string[] Actors={"小禾","阿川","晴晴","林叔","瑞安","艾登","知秋"};
        internal static readonly string[] EnglishNames={"快速女声","快速男声","小禾","阿川","晴晴","林叔","瑞安","艾登"};
        internal static int EnglishSelection(Options opt){
            return opt.EnglishReading<0?opt.HearVoice:opt.EnglishReading;
        }
        internal static bool CharacterLanguage(string lang){
            return Language.Chinese(lang) || Array.IndexOf(new[]{"en","ja","ko","es","fr","de","pt","it","ru"},lang)>=0;
        }
        // The base pack contains fixed takes for the original dialogue scenes.
        // A matching take uses the same cast, without loading the large model.
        internal static bool HasTake(string text){
            if(String.IsNullOrWhiteSpace(text)||!ResourceStore.Has("voice-zh"))return false;
            try{
                var file=System.IO.Path.Combine(ResourceStore.Home,"voice-zh","mandarin","dialogue","lines.json");
                if(!System.IO.File.Exists(file)||new System.IO.FileInfo(file).Length>524288)return false;
                var index=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<System.Collections.Generic.Dictionary<string,object[]>>(System.IO.File.ReadAllText(file));
                object[] takes;
                return index.TryGetValue(text.Trim().Normalize(System.Text.NormalizationForm.FormKC),out takes)&&takes!=null&&takes.Length>=4;
            }catch{return false;}
        }
        internal static bool CanGenerate(string text,string lang){
            return Language.Chinese(lang) && ResourceStore.Has("voice-zh-plus") && Chunks(text)!=null;
        }
        internal static string[] Chunks(string input){
            if(input==null||!Regex.IsMatch(input,@"[\u3400-\u9fff0-9]"))return null;
            return Parts(input,"zh",false);
        }
        static bool Boundary(string s,int end,bool soft){
            char prev=s[end-1];
            if(end<s.Length && end>1 && Char.IsDigit(s[end-2]) && Char.IsDigit(s[end]) && ".,:".IndexOf(prev)>=0)return false;
            return (soft?"，,、：:— ":"。？！；?!;.…").IndexOf(prev)>=0;
        }
        // Split only between spoken units. Keep a short final clause with its predecessor.
        internal static string[] Parts(string input,string lang,bool live){
            return Split(input,lang,live,false);
        }
        // Keep short sentences in a single take for the softer and mature voices.
        // Never join across speakers, explicit lines or live call boundaries.
        internal static string[] ReadingParts(string input,string lang,int actor){
            bool together=(actor==0||actor==StudyCast.Mature)&&Language.Chinese(lang)&&input!=null&&input.IndexOfAny(new[]{'\r','\n'})<0;
            return Split(input,lang,false,together);
        }
        static string[] Split(string input,string lang,bool live,bool together){
            if(String.IsNullOrWhiteSpace(input)||input.Length>480)return null;
            bool cn=Language.Chinese(lang),east=cn||lang=="ko"||lang=="ja";
            string s=Regex.Replace(input,@"[\r\n]+",east?"。":". ");
            s=Regex.Replace(s,@"[「」『』“”【】（）()《》""]"," ");
            s=Regex.Replace(s,@"\s+"," ").Trim();
            s=Regex.Replace(s,@"([。？！.!?])\s*[。]+","$1");
            if(!s.Any(Char.IsLetterOrDigit))return null;
            var parts=new System.Collections.Generic.List<string>();
            while(s.Length>0){
                int limit=east?(live?18:30):(live?60:96);
                int stop=Math.Min(limit,s.Length),at=0;
                int min=east?4:12;
                for(int i=min;i<=stop;i++){
                    if(!Boundary(s,i,false))continue;
                    int end=i;
                    while(end<s.Length && "。？！?!….".IndexOf(s[end])>=0)end++;
                    if(end<=limit+2 && (s.Length-end>=min || end==s.Length)){
                        at=end;
                        if(!together)break;
                    }
                }
                if(together&&s.Length<=limit)at=s.Length;
                if(at==0 && s.Length>stop){
                    for(int i=stop;i>=min;i--)if(Boundary(s,i,true)){at=i;break;}
                    if(at==0){
                        at=stop;
                        if(s.Length-at<min)at-=min-(s.Length-at);
                        // Don't split English words, times or a surrogate pair.
                        int pos=at;
                        while(pos>min && Char.IsLetterOrDigit(s[pos]) && Char.IsLetterOrDigit(s[pos-1]) &&
                            (!east || (s[pos]<256 && s[pos-1]<256)))pos--;
                        if(pos>min)at=pos;
                        if(Char.IsLowSurrogate(s[at]))at--;
                    }
                }
                if(at==0)at=s.Length;
                string item=s.Substring(0,at).Trim();
                if(item.Any(Char.IsLetterOrDigit))parts.Add(item);
                s=s.Substring(at).Trim();
            }
            return parts.Count==0?null:parts.ToArray();
        }
        internal static Wave Tail(Wave wave,int ms){
            if(wave==null || wave.Rate<4000 || wave.Pcm==null || wave.Pcm.Length==0 || wave.Pcm.Length%2!=0)
                throw new InvalidOperationException("朗读音频不完整");
            var buffer=new byte[wave.Pcm.Length+(wave.Rate*ms/1000)*2];
            Buffer.BlockCopy(wave.Pcm,0,buffer,0,wave.Pcm.Length);
            return new Wave(buffer,wave.Rate);
        }
        internal static Wave Generate(LocalEngine engine,string input,string language,int actor,double speed,CancellationToken token,bool lesson=false){
            // Catalog turns are already bounded by speaker and curated text.
            // Keep a complete sentence sequence instead of re-voicing each clause.
            bool single=lesson && Language.Chinese(language) && !String.IsNullOrWhiteSpace(input)
                && input.Length<=54 && input.IndexOfAny(new[]{'\n','\r'})<0;
            var parts=single?new[]{input}:ReadingParts(input,language,actor);
            if(parts==null)throw new ArgumentException("没有可朗读的文字");
            using(var pcm=new System.IO.MemoryStream()){
                for(int i=0;i<parts.Length;i++){
                    token.ThrowIfCancellationRequested();
                    var wave=Tail(engine.Say(parts[i],language,actor,speed,"",true,false,lesson),i+1==parts.Length?150:92);
                    if(wave.Rate!=24000)throw new InvalidOperationException();
                    pcm.Write(wave.Pcm,0,wave.Pcm.Length);
                }
                return new Wave(pcm.ToArray(),24000);
            }
        }
    }
    internal sealed partial class Studio {
        // Retain only the current demonstration in memory. A repeat avoids
        // model startup and is bit-for-bit the same as the first playback.
        sealed class ReadingSample {
            public string Text,Language;
            public int Actor;
            public double Speed;
            public Wave Audio;
        }
        volatile ReadingSample readingSample;
        void ClearReading(){readingSample=null;}
        bool UsesSceneCast(string text,string language){
            if(tab!=2 || section!=StudySection.Reader || !IsDialogue(readingLesson) || !YiShi.Language.Chinese(language))return false;
            return text==StudyPhrases.Sentence(readingLesson,language) ||
                (chosen==1 && text==StudyPhrases.Focus(readingLesson,language));
        }
        bool CanReadFreely(string text,string language){
            return ManualVoice.CanGenerate(text,language);
        }
        Button PickReadingVoice(){
            if(ReadingCast!=null)return ScriptButton(ReadingCast,listeningPart==1,false,true);
            bool second=tab==2&&section==StudySection.Reader&&listeningPart==1;
            int current=ManualVoice.Role(opt,second);
            var button=U.Btn(CastNames[current]+" ▾",delegate{
                var list=CastNames.Select((n,i)=>n+"    "+CastTones[i]+"    ·    本地生成").ToArray();
                Choose("中文译文朗读  ·  本机生成需要几秒",list,current,delegate(int choice){
                    if(choice==current)return;
                    StopSpeech();ClearReading();ManualVoice.SetRole(opt,second,choice);Save();DrawPage();
                });
            },"",null,32,12.5);
            button.Padding=new System.Windows.Thickness(2,0,2,0);
            button.ToolTip=I18n.T("中文译文、影视、通话和练习共用。发给对方的声音请在通话页点「译声」选择。");
            return button;
        }
        Button PickEnglishVoice(){
            if(ReadingCast!=null)return ScriptButton(ReadingCast,listeningPart==1,true,true);
            int chosen=ManualVoice.EnglishSelection(opt);
            string label=chosen<2?(chosen==0?"女声":"男声"):ManualVoice.EnglishNames[chosen];
            var button=U.Btn(I18n.T(label)+" ▾",delegate{
                bool pack=ResourceStore.Has("voice-zh-plus");
                var voices=ManualVoice.EnglishNames.Select((name,i)=>I18n.T(name)+(i<2?"":"    ·    "+I18n.T(pack?"人物音色":"下载人物包"))).ToArray();
                Choose("英文朗读音色",voices,chosen,i=>{
                    if(i>1&&!pack){if(Live){Notice("请先停止听译，再下载人物包",true);return;}NeedPacks("voice-zh-plus");return;}
                    if(LessonActive)StopLesson();
                    StopSpeech();ClearReading();opt.EnglishReading=i;Save();DrawPage();
                });
            },"",null,32,12.5);
            button.Padding=new System.Windows.Thickness(2,0,2,0);
            button.ToolTip=I18n.T("英文朗读音色");
            return button;
        }
        void ReadFreely(string text,string lang,int actor,double speed){
            bool lesson=ReadingCast!=null;
            var cached=readingSample;
            bool reuse=cached!=null && cached.Text==text && cached.Language==lang &&
                cached.Speed==speed && cached.Actor==actor;
            ListenBackCore(delegate(CancellationToken cancel){
                cancel.ThrowIfCancellationRequested();
                if(reuse)return cached.Audio;
                {
                    Wave sound;
                    // This helper belongs exclusively to one manual playback.
                    // Stopping it never interrupts live ASR or routed speech.
                    using(var engine=new LocalEngine())
                    using(cancel.Register(engine.Dispose)){
                        cancel.ThrowIfCancellationRequested();
                        sound=ManualVoice.Generate(engine,text,lang,actor,speed,cancel,lesson);
                    }
                    cancel.ThrowIfCancellationRequested();
                    var fresh=new ReadingSample{Text=text,Language=lang,Actor=actor,Speed=speed,Audio=sound};
                    readingSample=fresh;
                    if(cancel.IsCancellationRequested){
                        if(ReferenceEquals(readingSample,fresh))readingSample=null;
                        cancel.ThrowIfCancellationRequested();
                    }
                    return sound;
                }
            },reuse?"重播 · "+ManualVoice.Actors[actor]:"正在本机生成 · "+ManualVoice.Actors[actor]+"    Esc 停止",
                ()=>"播放完成 · "+ManualVoice.Actors[actor]);
        }
    }
    internal sealed partial class LocalEngine {
        public static bool NaturalHeadroom(){
            var m=new Capacity{bytes=(uint)System.Runtime.InteropServices.Marshal.SizeOf(typeof(Capacity))};
            return GlobalMemoryStatusEx(ref m) && (CurrentModelLoaded || SelectMode(onlyCpu||gpuBlocked,m.available>>20,m.freePage>>20)!="demo");
        }
    }
}
