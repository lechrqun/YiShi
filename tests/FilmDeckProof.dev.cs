// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Collections.Generic;
using P=System.Drawing.Point;

namespace YiShi {
    internal static partial class InPlaceProof {
        static T FilmField<T>(string name){
            return (T)typeof(Studio).GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(ui.Room);
        }
        static void PlayWait(Func<bool> f,int seconds,string label){
            var sw=Stopwatch.StartNew();
            while(!f()&&sw.Elapsed.TotalSeconds<seconds)Wait(45);
            Check(f(),label);
        }
        static void TimeCodeChecks(){
            var rows=new List<SpokenLine>{
                new SpokenLine{startMs=1530,endMs=2040,heard="A",translated="甲"},
                new SpokenLine{startMs=2130,endMs=4100,heard="B",translated="B"},
                new SpokenLine{startMs=6500,endMs=7000,heard="C",translated=""}
            };
            Check(FilmFile.CueAt(rows,1529)<0 && FilmFile.CueAt(rows,1530)==0,"blank intro and first frame");
            Check(FilmFile.CueAt(rows,2128)==0&&FilmFile.CueAt(rows,2130)==1,"adjacent captions");
            Check(FilmFile.CueAt(rows,6000)<0 &&FilmFile.CueAt(rows,6501)==2,"silence clears stale caption");
            Check(FilmFile.Subtitle(rows[1],true)=="B"&&FilmFile.Subtitle(rows[2],false)=="C","original retained only when needed");
            string s=FilmFile.Srt(rows,true);
            Check(s.Contains("00:00:01,530 --> 00:00:02,129"),"same boundaries in SRT");
        }
        internal static int VerifyDeck(string[] args){
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
            using(log=TextWriter.Synchronized(new StreamWriter("movie.log",false,System.Text.Encoding.UTF8){AutoFlush=true})){
                try{
                    var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                    SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                    TimeCodeChecks();
                    string video=Path.GetFullPath(args[0]),audio=Path.GetFullPath(args[1]);
                    var opt=new Options{Motion="off",GuideSeen=true,HolidayMusic=false,ToolsTheme="light",HearFrom="en",HearTo="zh",HearDual=true};
                    var data=Path.GetFullPath(Path.Combine("..","预译资源","1.0.0"));
                    SetupFlow.InstallResources(3,data,CancellationToken.None,(s,p)=>{});
                    Check(ResourceStore.InstalledCount==10,"10-component offline pack");
                    using(ui=new Controller(opt)){
                        ui.Dock.Sample=delegate{return new P(-99000,-99000);};
                        Host.KeySample=delegate{return false;};
                        ui.Start(false,false);Wait(90);ui.GoDesk("film");Wait(150);Press("本地预译");Shot("预译入口");
                        Call("UseMedia",video);
                        var deck=FilmField<FilmDeck>("filmDeck");
                        PlayWait(()=>deck!=null&&deck.IsReady,15,"local MP4 opened");
                        Check(deck.IsVideo&&deck.MutedInTests&&!deck.IsPlaying,"video stream present, isolated mute, no autoplay");
                        Shot("本地影片");Press("开始预译");
                        Check(ui.Room.Live,"native pretranslation running");
                        Press("播放");Wait(120);Check(deck.IsWaiting||deck.Count>0,"no race through untranslated speech");
                        bool progressive=false;var sw=Stopwatch.StartNew();
                        while(ui.Room.Live&&sw.Elapsed.TotalSeconds<145){
                            if(deck.Count>0&&!progressive){progressive=true;Shot("边译边看");}
                            Wait(35);
                        }
                        var lines=FilmField<List<SpokenLine>>("subtitles");
                        log.WriteLine("state="+FilmField<string>("fileState")+" processed in "+sw.Elapsed.TotalSeconds);
                        Check(!ui.Room.Live&&lines!=null&&lines.Count>=5&&deck.Count==lines.Count,"complete timeline without SRT roundtrip");
                        Check(progressive,"utterances visible before completion");
                        Check(deck.IsPlaying,"playback resumes when translated");
                        deck.Pause();Wait(140);
                        deck.Seek(0);Wait(140);
                        Check(deck.ActiveIndex<0&&String.IsNullOrEmpty(deck.OnScreen),"real file silent intro clear");
                        log.WriteLine("first "+lines[0].startMs+" "+lines[0].heard+" / "+lines[0].translated);
                        int chosen=lines.FindIndex(x=>!String.IsNullOrWhiteSpace(x.translated)&&x.heard!=x.translated);
                        Check(chosen>=0,"offline translation produced translated text");
                        var line=lines[chosen];
                        deck.Seek(line.startMs+80);Wait(280);
                        Check(deck.ActiveIndex==chosen&&deck.OnScreen.Contains(line.translated)&&deck.OnScreen.Contains(line.heard),"seek shows bilingual caption");
                        Shot("影片双语");Press("双语字幕");
                        Check(deck.OnScreen==line.translated,"translated only on screen");
                        Press("只看译文");
                        Press("放大观看");PlayWait(()=>deck.Expanded!=null,3,"expanded viewer");
                        Wait(380);Shot("放大观看",deck.Expanded);
                        Press("全屏",deck.Expanded);Wait(250);
                        Check(deck.Expanded.WindowStyle==WindowStyle.None&&!deck.Expanded.Topmost,"normal full-screen without topmost");
                        Shot("全屏观看",deck.Expanded);
                        deck.TestFull();deck.Expanded.Close();Wait(220);
                        Check(deck.Expanded==null && deck.ActiveIndex==chosen,"return to embedded player without reset");
                        Press("跳转 ");Wait(180);Check(deck.IsPlaying&&Math.Abs(deck.PositionMs-lines[0].startMs)<1500,"click transcript to play from line");
                        Press("暂停");int before=deck.PositionMs;Wait(240);
                        Check(!deck.IsPlaying&&Math.Abs(deck.PositionMs-before)<60,"pause freezes timeline");
                        Press("1×");Press("播放");Wait(500);deck.Pause();
                        Check(deck.PositionMs>before+200,"native playback rate and advancing clock");
                        File.WriteAllText("核对双语.srt",FilmFile.Srt(lines,true));
                        Press("重新预译");Wait(220);Press("取消预译");Wait(220);
                        Check(!ui.Room.Live&&!deck.IsPlaying&&!deck.IsWaiting,"cancel releases buffering and decoding");
                        Call("UseMedia",audio);var voice=FilmField<FilmDeck>("filmDeck");
                        PlayWait(()=>voice.IsReady,10,"audio file opened");
                        Check(!voice.IsVideo&&voice.MutedInTests&&voice.Count==0,"file replacement resets captions");
                        Press("播放");Wait(550);Check(voice.PositionMs>170,"audio-only clock");
                        Shot("音频预览");ui.GoDesk("call");Wait(180);
                        Check(!voice.IsPlaying,"switching tools stops hidden audio");
                    }
                    log.WriteLine("PASS "+total+" checks. Only generated files, no screen capture, no microphone, muted player.");return 0;
                }catch(Exception ex){log.WriteLine(ex.ToString());return 1;}
            }
        }
    }
    internal static class FilmDeckProof {
        [STAThread]static int Main(string[] args){return InPlaceProof.VerifyDeck(args);}
    }
}
