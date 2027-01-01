// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using U=YiShi.StudioUI;

namespace YiShi {
    // One local clock drives the embedded and expanded views and the clickable transcript.
    // No loopback capture, file upload or external player is involved.
    internal sealed partial class FilmDeck:IDisposable {
        readonly MediaPlayer source=new MediaPlayer();
        readonly DispatcherTimer ticks=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(33)};
        readonly Options opt;
        readonly Action save;
        readonly Action<string,bool> notify;
        readonly List<SpokenLine> cues=new List<SpokenLine>();
        readonly string path;
        readonly double[] rates={.5,.75,1,1.25,1.5,2};
        int rate=2,duration,position,decoded,active=-1,revision;
        bool ready,finished,disposed,requested,running,processing,waiting,broken,muted;
        PlayerView inline,expanded;
        Window window;
        WindowState restore;
        bool full,translatedFile;
        readonly PersonalAudio audioTrack=new PersonalAudio();
        string speakerName="";
        int checkOutput;
        readonly SyncGuard sync=new SyncGuard();
        // With an explicit playback endpoint the decoder and WPF do not share a clock.
        // Use frames actually consumed (never bytes queued) and reject single-tick jitter.
        internal sealed class SyncGuard {
            int misses;
            long until;
            internal void Reset(){misses=0;until=0;}
            internal bool Correct(int movie,int played,long now){
                if(played<0 || now<until || Math.Abs((long)movie-played)<135){misses=0;return false;}
                if(++misses<4)return false;
                misses=0;until=now+1600;return true;
            }
        }
        readonly System.Diagnostics.Stopwatch timeline=System.Diagnostics.Stopwatch.StartNew();
        #if !DEV
        string endpoint;
#endif
        void PlaySound(bool refresh=false){
#if DEV
            source.IsMuted=true;
#else
            if(!running||muted||disposed){audioTrack.Stop();source.IsMuted=true;endpoint=null;return;}
            try{
                var speaker=CoreSound.Speaker(opt.QuickOutput);
                if(refresh&&speaker.Id==endpoint&&source.IsMuted==(speaker.Id!=CoreSound.Resolve("",false)||!source.HasAudio||CoreSound.Ports(false).Exists(CoreSound.VirtualOutput)))return;
                endpoint=speaker.Id;speakerName=speaker.Name;
                bool separate=endpoint!=CoreSound.Resolve("",false)||!source.HasAudio||CoreSound.Ports(false).Exists(CoreSound.VirtualOutput);
                source.IsMuted=separate;
                audioTrack.Stop();sync.Reset();
                if(separate)audioTrack.Start(path,endpoint,position,rates[rate],delegate{
                    endpoint=null;
                    if(!disposed)notify("音轨无法播放，请检查朗读输出或重新选择扬声器",true);
                });
            }catch{
                source.IsMuted=true;audioTrack.Stop();endpoint=null;
                if(!refresh)notify("请点「输出」选择耳机或扬声器",true);
            }
#endif
        }
        internal Action<bool> Theater;
        internal Action<int> Bookmark;
        int savedPosition;
        void SaveTime(bool force){
            if(Bookmark==null||!ready||broken)return;
            int at=finished||position>=duration-600?0:position;
            if(!force&&Math.Abs(at-savedPosition)<12000)return;
            savedPosition=at;Bookmark(at);
        }
        internal FilmDeck(string file,Options prefs,Action persist,Action<string,bool> message){
            path=file;opt=prefs;save=persist;notify=message;
#if DEV
            muted=true;
#endif
            source.IsMuted=true;
            source.ScrubbingEnabled=true;source.Volume=.75;
            source.MediaOpened+=Opened;
            source.MediaEnded+=Ended;
            source.MediaFailed+=Failed;
            ticks.Tick+=Tick;
            try{
                if(!FilmFile.Local(file))throw new FileNotFoundException();
                source.Open(new Uri(file,UriKind.Absolute));
            }catch{Error();}
        }
        static string Time(int ms){
            string s=FilmFile.Clock(Math.Max(0,ms));
            return ms<3600000?s.Substring(3,5):s.Substring(0,8);
        }
        void Opened(object sender,EventArgs args){
            if(disposed)return;
            try{
                if(!source.NaturalDuration.HasTimeSpan || source.NaturalDuration.TimeSpan.TotalMilliseconds<1 ||
                    source.NaturalDuration.TimeSpan.TotalMilliseconds>=Int32.MaxValue){Error();return;}
                duration=(int)source.NaturalDuration.TimeSpan.TotalMilliseconds;
                source.Pause();source.SpeedRatio=rates[rate];
                ready=true;broken=false;
                source.Position=TimeSpan.FromMilliseconds(Math.Min(position,duration));
                Reconcile();Paint(true);
            }catch{Error();}
        }
        void Ended(object sender,EventArgs args){
            if(disposed||broken)return;
            audioTrack.Stop();requested=running=waiting=false;finished=true;position=duration;active=-1;ticks.Stop();SaveTime(true);Paint(true);
        }
        void Failed(object sender,ExceptionEventArgs args){if(!disposed)Error();}
        void Error(){
            audioTrack.Stop();ready=requested=running=waiting=false;broken=true;ticks.Stop();
            try{source.Stop();}catch{}
            Paint(true);
            notify("Windows 无法播放此格式。仍可预译并在下方直接阅读字幕。",true);
        }
        internal void Reset(bool reading,IEnumerable<SpokenLine> rows){
            Pause();
            processing=reading;translatedFile=false;decoded=0;active=-1;finished=false;position=0;
            cues.Clear();
            if(rows!=null)cues.AddRange(rows.OrderBy(x=>x.startMs));
            if(ready)try{source.Position=TimeSpan.Zero;}catch{Error();}
            if(inline!=null)inline.Page=0;if(expanded!=null)expanded.Page=0;
            revision++;Paint(true);
        }
        internal void Add(SpokenLine row){
            if(disposed||!processing||row.partial||String.IsNullOrWhiteSpace(row.heard))return;
            if(cues.Count==0||row.startMs>=cues[cues.Count-1].startMs)cues.Add(row);
            else cues.Insert(cues.FindIndex(x=>x.startMs>row.startMs),row);
            revision++;Reconcile();Paint(false);
        }
        internal int MovieLength{get{return duration;}}
        internal void Progress(int ms){
            decoded=Math.Max(decoded,ms);
            if(disposed)return;
            Reconcile();Paint(false);
        }
        internal void Finish(bool cancelled){
            if(disposed)return;
            if(processing)translatedFile=!cancelled;processing=false;
            if(cancelled)Pause();
            else Reconcile();
            revision++;Paint(true);
        }
        internal void Toggle(){
            if(disposed || broken)return;
            if(requested){Pause();return;}
            if(finished || duration>0 && position>=duration-30)Seek(0);
            requested=true;Reconcile();Paint(false);
        }
        internal void Pause(){
            requested=waiting=false;ticks.Stop();
            if(running)try{source.Pause();position=(int)Math.Max(0,Math.Min(duration,source.Position.TotalMilliseconds));}catch{}
            running=false;audioTrack.Stop();sync.Reset();SaveTime(true);Paint(false);
        }
        void Reconcile(){
            if(!ready||disposed||broken)return;
            // The decoder may be many seconds ahead of the last confirmed utterance.
            // Keep a conservative margin through silence, release immediately on completion.
            int safe=Math.Max(decoded-18000,cues.Count>0?cues[cues.Count-1].endMs:-1);
            waiting=requested && processing && position+70>=safe;
            try{
                if(requested&&!waiting&&!running){
                    source.SpeedRatio=rates[rate];source.IsMuted=true;source.Play();running=true;PlaySound();ticks.Start();
                }else if((!requested||waiting)&&running){
                    source.Pause();running=false;audioTrack.Stop();ticks.Stop();
                }
            }catch{Error();}
        }
        void Tick(object sender,EventArgs e){
            if(disposed||!ready||!running)return;
            try{
                position=(int)Math.Max(0,Math.Min(duration,source.Position.TotalMilliseconds));
                int played=audioTrack.PositionMs;
                if(sync.Correct(position,played,timeline.ElapsedMilliseconds)){
                    position=Math.Min(duration,played);
                    source.Position=TimeSpan.FromMilliseconds(position);
                }
                SaveTime(false);
                if(++checkOutput%44==0 && !muted && CoreSound.Follows(opt.QuickOutput))PlaySound(true);
                Reconcile();Paint(false);
            }catch{Error();}
        }
        internal void Seek(int ms){
            if(disposed||broken)return;
            finished=false;
            position=Math.Max(0,Math.Min(duration>0?duration:Int32.MaxValue,ms));
            try{
                if(ready)source.Position=TimeSpan.FromMilliseconds(position);
                if(running)PlaySound();
                Reconcile();Paint(false);
            }catch{Error();}
        }
        void Jump(int index){
            if(index<0||index>=cues.Count)return;
            if(broken){active=index;position=cues[index].startMs;Paint(true);return;}
            requested=true;Seek(cues[index].startMs);
        }
        void Rate(){
            rate=(rate+1)%rates.Length;
            try{if(ready)source.SpeedRatio=rates[rate];}catch{rate=2;}
            if(running)PlaySound();
            Paint(false);
        }
        void Mute(){
            muted=!muted;
#if DEV
            source.IsMuted=true;
#else
            PlaySound();
#endif
            Paint(false);
        }
        void Format(){opt.FilmFormatChosen=true;opt.HearDual=!opt.HearDual;save();revision++;Paint(true);}
        void Font(){opt.HearSize=(opt.HearSize+1)%3;save();Paint(true);}
        void Paint(bool force){
            if(disposed)return;
            int cue=finished?-1:FilmFile.CueAt(cues,position);
            bool changed=active!=cue;active=cue;
            if(!full && inline!=null)inline.Update(force,changed);
            if(expanded!=null)expanded.Update(force,changed);
        }
        internal FrameworkElement Inline(){
            inline=new PlayerView(this,false);Paint(true);
            return inline.Root;
        }
        internal void Leave(){
            Pause();if(window!=null)window.Close();
        }
        void Expand(){
            if(disposed)return;
            if(window!=null){window.Activate();return;}
            var owner=Window.GetWindow(inline.Root);
            var win=window=new Window{Title=Path.GetFileName(path)+"   ·   一式本地预译",Background=Ink.B(U.Paper),
                ShowInTaskbar=true,Topmost=false,WindowStartupLocation=WindowStartupLocation.CenterOwner,
                MinWidth=610,MinHeight=394,Width=Math.Min(1190,SystemParameters.WorkArea.Width-32),
                Height=Math.Min(740,SystemParameters.WorkArea.Height-35)};
            if(owner!=null&&owner.IsVisible)win.Owner=owner;
            expanded=new PlayerView(this,true);
            win.Content=expanded.Root;
            AttachCinema(win);
            win.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.IsRepeat && (e.Key==Key.Space||e.Key==Key.F11||e.Key==Key.F)){e.Handled=true;return;}
                if(e.Key==Key.Tab){Reveal();return;}
                if(e.Key==Key.Space)Toggle();
                else if(e.Key==Key.Left)Seek(position-5000);
                else if(e.Key==Key.Right)Seek(position+5000);
                else if(e.Key==Key.F11||e.Key==Key.F)Full();
                else if(e.Key==Key.Escape){if(full)Full();else win.Close();}
                else return;
                e.Handled=true;
            };
            win.Closed+=delegate{if(window==win){EndCinema();window=null;expanded=null;full=false;Paint(true);}};
            win.StateChanged+=delegate{if(win.WindowState==WindowState.Minimized)Pause();};
            win.Show();Paint(true);
        }
        public void Dispose(){
            if(disposed)return;
            SaveTime(true);Bookmark=null;disposed=true;audioTrack.Dispose();ticks.Stop();ticks.Tick-=Tick;
            if(window!=null)window.Close();expanded=null;inline=null;
            source.MediaOpened-=Opened;source.MediaFailed-=Failed;source.MediaEnded-=Ended;
            try{source.Close();}catch{}
            cues.Clear();
        }
        internal bool IsPlaying{get{return running;}}
#if DEV
        internal int PositionMs{get{return position;}}
        internal int ActiveIndex{get{return active;}}
        internal bool IsReady{get{return ready;}}
        internal bool IsVideo{get{return source.HasVideo;}}
        internal bool IsWaiting{get{return waiting;}}
        internal int Count{get{return cues.Count;}}
        internal Window Expanded{get{return window;}}
        internal string OnScreen{get{return inline==null?"":inline.Caption.Text;}}
        internal bool MutedInTests{get{return source.IsMuted;}}
        internal void TestFull(){Full();}
        internal void TestJump(int i){Jump(i);}
#endif
    }
}
