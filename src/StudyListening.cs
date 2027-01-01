// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using U=YiShi.StudioUI;
using IOPath=System.IO.Path;

namespace YiShi {
    internal sealed partial class Studio {
        readonly List<ListeningTrack> listeningShelf=ListeningTrack.Read();
        ListeningTrack selectedTrack;
        int shelf,beatIndex,quizIndex,listeningPart=-1;
        Button LessonRole(bool second,bool pair){
            int actor=ManualVoice.Role(opt,second);
            string side=pair?(second?"B ":"A "):"";
            var b=U.Btn(side+ManualVoice.Names[actor]+" ▾",delegate{
                var choices=CastNames.Select((n,i)=>n+"   ·   "+CastTones[i]+
                    (pair && ManualVoice.Role(opt,!second)==i?"   ·   互换角色":"")).ToArray();
                Choose("中文朗读  ·  "+side+"选择人物",choices,actor,id=>{
                    if(id==actor)return;
                    bool resume=streamPlayer!=null&&!lessonPaused;
                    StopLesson();ClearReading();ManualVoice.SetRole(opt,second,id);
                    Save();DrawPage();
                    if(resume)TogglePlayer();
                });
            },"",null,31,12.2);
            b.Padding=new Thickness(1,0,1,0);
            b.ToolTip=side+CastNames[actor]+" · 点此更换人物，从当前句生效";
            return b;
        }
        bool secondaryVoice,hideText,lessonPaused;
        string importLanguage="";
        LessonStream streamPlayer;
        MediaPlayer localPlayer;
        readonly PersonalAudio lessonSound=new PersonalAudio();
        void RouteLesson(){
            lessonSound.Stop();
            if(localPlayer==null||lessonPaused)return;
            localPlayer.IsMuted=true;
#if !DEV
            try{
                var speaker=CoreSound.Speaker(outputs[voicePort].Id);
                bool custom=speaker.Id!=CoreSound.Resolve("",false)||!localPlayer.HasAudio||CoreSound.Ports(false).Exists(CoreSound.VirtualOutput);
                localPlayer.IsMuted=custom;
                if(custom)lessonSound.Start(selectedTrack.Media,speaker.Id,(int)localPlayer.Position.TotalMilliseconds,opt.VoiceSpeed,
                    delegate{Notice("播放失败，请重选朗读输出",true);});
                Notice("正在播放 · "+speaker.Name);
            }catch{Notice("请重新选择朗读输出",true);}
#endif
        }
        DispatcherTimer mediaClock;
        TextBlock readProgress;
        Slider seekBar;
        bool seeking;
        Button lessonPlay;
        readonly List<Border> beatRows=new List<Border>();
        bool LessonActive {get{return streamPlayer!=null || localPlayer!=null;}}
        void OpenListening(int index){
            if(section!=StudySection.ListeningRoom||shelf!=index)Remember();
            shelf=index;SelectLesson(listeningShelf.FirstOrDefault(t=>t.Set==ListeningTrack.Sections[index]));
            if(section!=StudySection.ListeningRoom)ChangeStudy(StudySection.ListeningRoom,false);
            else DrawPage();
        }
        void SelectLesson(ListeningTrack track){
            StopLesson();selectedTrack=track;beatIndex=quizIndex=0;
            secondaryVoice=false;hideText=track!=null && track.Questions.Count>0;
        }
        void StopLesson(){
            var old=streamPlayer;streamPlayer=null;if(old!=null)old.Dispose();
            if(mediaClock!=null){mediaClock.Stop();mediaClock=null;}
            lessonSound.Stop();var audio=localPlayer;localPlayer=null;
            if(audio!=null)try{audio.Close();}catch{}
            lessonPaused=false;
            RefreshPlayer(false);
        }
        void RefreshPlayer(bool follow){
            if(closed || tab!=2 || section!=StudySection.ListeningRoom || selectedTrack==null || lessonPlay==null)return;
            lessonPlay.Content=LessonActive?(lessonPaused?"继续":"暂停"):"播放";
            if(selectedTrack.Media!="")return;
            if(readProgress!=null)readProgress.Text=(beatIndex+1)+" / "+selectedTrack.Beats.Count;
            if(follow && !hideText && beatRows.Count>0 && selectedTrack.Beats.Count>100 &&
                !beatRows.Any(row=>(int)row.Tag==beatIndex)){
                DrawPage();
            }
            for(int i=0;i<beatRows.Count;i++){
                int current=(int)beatRows[i].Tag;
                beatRows[i].BorderBrush=Ink.B(current==beatIndex?U.Accent:U.BorderInk);
                if(follow && current==beatIndex)beatRows[i].BringIntoView();
            }
        }
        void TogglePlayer(){
            if(selectedTrack==null || closed)return;
            if(LessonActive){
                lessonPaused=!lessonPaused;
                if(streamPlayer!=null)streamPlayer.Paused=lessonPaused;
                if(localPlayer!=null){if(lessonPaused)localPlayer.Pause();else localPlayer.Play();RouteLesson();}
                RefreshPlayer(false);Notice(lessonPaused?"播放已暂停":"正在播放");return;
            }
            if(selectedTrack.Media!=""){StartMedia();return;}
            var code=secondaryVoice?selectedTrack.Other:selectedTrack.Language;
            if(YiShi.Language.Chinese(code)){
                if(!NeedPacks("lang-"+code,"voice-zh-plus"))return;
            }else if(!RequireSpeech(code))return;
            if(code=="en"&&(selectedTrack.Cast==null?ManualVoice.EnglishSelection(opt)>=2:
                selectedTrack.Cast.Pair(opt,true).Any(c=>c>='2'))&&!NeedPacks("voice-zh-plus"))return;
            if(Wave.Extra(code) && opt.VoiceAgreement!=Wave.Policy){ModelTerms(code,null);return;}
            if(beatIndex>=selectedTrack.Beats.Count)beatIndex=0;
            var player=streamPlayer=new LessonStream(selectedTrack,secondaryVoice,beatIndex,outputs[voicePort].Id,opt);
#if DEV
            player.Sink=PlaybackProbe;
#endif
            player.Position=index=>Post(delegate{
                if(streamPlayer!=player)return;
                beatIndex=index;RefreshPlayer(true);
                string who=selectedTrack.Cast==null || hideText?"":selectedTrack.Cast.Role(selectedTrack.Beats[index].Voice!=0)+"  ·  ";
                string voice=player.IsCharacter(index)?StudyCast.Name(player.Speaker(index))+"  ·  ":"";
                Notice("正在播放  ·  "+who+voice+selectedTrack.Title);
            });
            player.Done=fault=>{
                if(streamPlayer!=player || closed)return;
                streamPlayer=null;lessonPaused=false;
                if(fault=="")beatIndex=0;
                RefreshPlayer(false);Notice(fault!=""?fault:selectedTrack.Questions.Count>0?"听完了，可以答题或重播":"已播完，点播放可再听一遍",fault!="");
            };
            RefreshPlayer(false);Notice("正在准备本地朗读…");player.Start();
        }
        void StartMedia(){
            if(!Locations.Local(selectedTrack.Media) || !FilmFile.Local(selectedTrack.Media)){
                Notice("文件已移动或无法读取，请重新导入",true);return;
            }
            var player=localPlayer=new MediaPlayer{IsMuted=true};
#if DEV
            player.IsMuted=true;
#endif
            var clock=mediaClock=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(240)};
            clock.Tick+=delegate{UpdateMedia();};
            player.MediaOpened+=delegate{
                if(localPlayer!=player)return;
                player.SpeedRatio=opt.VoiceSpeed;
                if(!lessonPaused)player.Play();
                clock.Start();UpdateMedia();RouteLesson();
            };
            player.MediaEnded+=delegate{
                if(localPlayer!=player)return;
                StopLesson();if(seekBar!=null)seekBar.Value=0;
                if(readProgress!=null)readProgress.Text="已播完";Notice("文件已播完");
            };
            player.MediaFailed+=delegate{
                if(localPlayer!=player)return;
                StopLesson();Notice("无法播放，请尝试本机可解码的 MP3、WAV 或 M4A",true);
            };
            try{
                player.Open(new Uri(selectedTrack.Media,UriKind.Absolute));
                RefreshPlayer(false);Notice("正在打开本机文件…");
            }catch{StopLesson();Notice("无法打开音频文件",true);}
        }
        void UpdateMedia(){
            var p=localPlayer;if(p==null || seekBar==null || !p.NaturalDuration.HasTimeSpan)return;
            var total=p.NaturalDuration.TimeSpan;
            seekBar.Maximum=Math.Max(1,total.TotalSeconds);
            if(!seeking)seekBar.Value=p.Position.TotalSeconds;
            readProgress.Text=CallJournal.Stamp((long)p.Position.TotalMilliseconds)+" / "+CallJournal.Stamp((long)total.TotalMilliseconds);
        }
        void RateLesson(){
            Choose("播放速度",Rates.Select(r=>RateName(r)).ToArray(),Array.IndexOf(Rates,opt.VoiceSpeed),delegate(int n){
                opt.VoiceSpeed=Rates[n];Save();
                if(localPlayer!=null){localPlayer.SpeedRatio=opt.VoiceSpeed;RouteLesson();}
                if(streamPlayer!=null)streamPlayer.Speed(opt.VoiceSpeed);
                DrawPage();Notice(localPlayer!=null?"已调整播放速度":"新速度将用于接下来合成的句子");
            });
        }
        void GoBeat(int n,bool play){
            StopLesson();beatIndex=Math.Min(selectedTrack.Beats.Count-1,Math.Max(0,n));RefreshPlayer(true);
            if(play)TogglePlayer();
        }
        FrameworkElement ListeningPage(){
            if(importLanguage=="")importLanguage=opt.StudyFrom;
            if(selectedTrack==null && shelf!=3)SelectLesson(listeningShelf.First());
            beatRows.Clear();seekBar=null;readProgress=null;lessonPlay=null;
            var nav=new UIElement[4];
            for(int i=0;i<4;i++){
                int n=i;nav[i]=U.Btn(ListeningTrack.Sections[n],delegate{if(shelf!=n)OpenListening(n);},
                    shelf==i?"active":"ghost",null,30,12.4);
            }
            var body=U.Stack(U.Row(nav),U.Gap(7));FrameworkElement flexible=null;
            if(shelf==3){
                var language=U.Select(YiShi.Language.Label(importLanguage),delegate{
                    var choices=YiShi.Language.All;
                    Choose("导入文字的朗读语言",choices.Select(l=>l.Name).ToArray(),
                        Array.FindIndex(choices,l=>l.Code==importLanguage),delegate(int n){
                            importLanguage=choices[n].Code;
                            if(selectedTrack!=null && selectedTrack.Media==""){
                                StopLesson();selectedTrack.Language=importLanguage;
                                selectedTrack.Other=YiShi.Language.Chinese(importLanguage)?"en":"zh";
                            }
                            DrawPage();
                        });
                });language.Height=31;
                var pick=U.Btn("导入文件",ChooseLessonFile,"",null,31,12.4);
                var paste=U.Btn("粘贴",PasteLesson,"",null,31,12.4);
                var write=U.Btn("输入文字",TypeLesson,"",null,31,12.4);
                body.Children.Add(U.Row(new UIElement[]{language,null,pick,null,paste,null,write},0,6,100,6,72,6,91));
                body.Children.Add(U.Gap(7));
            }
            var track=selectedTrack;
            if(track==null){
                var empty=U.B(U.Stack(U.Gap(12),U.T("把音频、字幕或文本拖到这里",16,U.Main,true),U.Gap(11),
                    U.T("也可以复制本地文件后按 Ctrl + V，或者直接粘贴一段文字。",13,U.Soft),U.Gap(14),
                    U.T("声音    MP3、WAV、M4A、MP4 等",12.8,U.Main),
                    U.T("文字    TXT、SRT、VTT、LRC",12.8,U.Main),U.Gap(14),
                    U.T("文字每行一句。可用 A: 和 B: 分角色，竖线后附对照译文。",12.3,U.Soft),
                    U.Gap(10),U.T("仅在本次打开时保留，原文件留在原处。",12.3,U.Soft),U.Gap(10)),U.Card,13,18,U.BorderInk);
                body.Children.Add(empty);
            }else{
                var pool=listeningShelf.Where(t=>t.Set==track.Set).ToArray();
                int index=Array.IndexOf(pool,track);
                var pick=U.Select((index+1)+" / "+pool.Length+"    "+track.Title,delegate{
                    Choose(track.Set+"    "+pool.Length+" 篇",pool.Select(t=>t.Title).ToArray(),index,n=>{
                        if(n!=index){Remember();SelectLesson(pool[n]);if(pool[n].Imported)importLanguage=pool[n].Language;}
                        DrawPage();
                    });
                });pick.Height=33;pick.ToolTip=track.Title;
                var action=track.Imported?U.Btn("移出",delegate{
                    StopLesson();listeningShelf.Remove(track);OpenListening(3);Notice("已从本次列表移出，原文件仍在原位置");
                },"ghost",null,32,12.4):U.Btn(secondaryVoice?"中文朗读":"英文朗读",delegate{
                    StopLesson();secondaryVoice=!secondaryVoice;DrawPage();
                },"",null,32,12.4);
                action.ToolTip=track.Imported?"只移出列表，不删除原文件":"切换中文和英文朗读";
                var speed=U.Btn(RateName(opt.VoiceSpeed),RateLesson,"",null,32,12.6);
                body.Children.Add(StretchStudy.Strip(new UIElement[]{pick,null,action,null,speed},308,6,86,6,61));
                body.Children.Add(U.Gap(7));
                lessonPlay=U.Btn("播放",TogglePlayer,"primary",null,35,13);
                var stop=U.Btn("停止",delegate{StopLesson();beatIndex=0;RefreshPlayer(false);Notice("播放已停止");},"",null,35,12.6);
                readProgress=U.Line("",12,U.Soft);
                if(track.Media!=""){
                    readProgress.Text="播放后可拖动进度";
                    body.Children.Add(U.Row(new UIElement[]{lessonPlay,null,stop,null,readProgress},112,7,76,12,0));
                    seekBar=new Slider{Minimum=0,Maximum=1,Height=26,IsMoveToPointEnabled=true};
                    seekBar.PreviewMouseLeftButtonDown+=delegate{seeking=true;};
                    seekBar.AddHandler(UIElement.MouseLeftButtonUpEvent,new MouseButtonEventHandler(delegate{
                        if(localPlayer!=null && localPlayer.CanPause)localPlayer.Position=TimeSpan.FromSeconds(seekBar.Value);RouteLesson();
                        seeking=false;
                    }),true);
                    seekBar.LostMouseCapture+=delegate{seeking=false;};
                    seekBar.PreviewKeyUp+=delegate{if(localPlayer!=null)localPlayer.Position=TimeSpan.FromSeconds(seekBar.Value);RouteLesson();};
                    body.Children.Add(U.Gap(15));
                    body.Children.Add(U.B(U.Stack(U.T(IOPath.GetFileName(track.Media),14,U.Main,true),U.Gap(12),seekBar,U.Gap(10),
                        U.T("使用朗读输出。可随时暂停、拖动进度和变速。",12.6,U.Soft)),U.Card,12,14));
                    UpdateMedia();
                }else{
                    var back=U.Btn("上一句",()=>GoBeat(beatIndex-1,LessonActive && !lessonPaused),"",null,35,12.3);
                    var next=U.Btn("下一句",()=>GoBeat(beatIndex+1,LessonActive && !lessonPaused),"",null,35,12.3);
                    var toggle=U.Btn(hideText?"看原文":"盲听",delegate{hideText=!hideText;DrawPage();},"",null,35,12.4);
                    body.Children.Add(StretchStudy.Strip(new UIElement[]{lessonPlay,null,stop,null,back,null,next,null,toggle,null,readProgress},
                        82,5,58,5,66,5,66,5,68,9,96));
                    body.Children.Add(U.Gap(8));
                    if(hideText){
                        var info=U.B(U.Stack(U.Gap(12),U.T(track.Questions.Count>0?"先听录音，再答题":"盲听中",15,U.Main,true),U.Gap(12),
                            U.T("文字已隐藏。听不清时可减慢语速、返回上一句，或打开原文核对。",13,U.Soft)),U.Card,12,15);
                        info.MinHeight=91;info.VerticalAlignment=VerticalAlignment.Stretch;flexible=info;body.Children.Add(info);
                    }else{
                        var list=U.Stack();
                        // Bound the visual tree for large user-supplied transcripts.
                        int start=track.Beats.Count<=100?0:beatIndex/40*40;
                        for(int i=start;i<Math.Min(track.Beats.Count,start+(track.Beats.Count<=100?100:40));i++){
                            int n=i;var beat=track.Beats[i];
                            var hear=U.Btn((n+1).ToString(),()=>GoBeat(n,true),"",null,32,12.3);
                            hear.ToolTip=I18n.T("从这句开始听");
                            var main=U.T(secondaryVoice?beat.Secondary:beat.Primary,13.4,U.Main,true);
                            string other=secondaryVoice?beat.Primary:beat.Secondary;
                            var texts=U.Stack(main,other!=""?U.Gap(2):null,other!=""?U.T(other,12.2,U.Soft):null);
                            texts.Cursor=Cursors.Hand;texts.ToolTip=other!=""?"点本句查词、跟读":"点击从这句播放";
                            texts.MouseLeftButtonUp+=delegate{
                                if(other==""){GoBeat(n,true);return;}
                                beatIndex=n;
                                LoadStudy(new SpokenLine{Side=3,heard=main.Text,translated=other,
                                    From=secondaryVoice?track.Other:track.Language,To=secondaryVoice?track.Language:track.Other});
                                readingTrack=track;listeningPart=beat.Voice;studySource=track.Title;ChangeStudy(StudySection.Reader);
                            };
                            FrameworkElement badge=hear;
                            if(track.Cast!=null && track.Cast.B!=""){
                                string person=track.Cast.Role(beat.Voice!=0);
                                var tag=U.Line(person,11,beat.Voice==0?U.Accent:U.Mauve,true);
                                tag.HorizontalAlignment=HorizontalAlignment.Center;
                                hear.ToolTip=person+" · 从这句开始听";
                                hear.Height=25;
                                badge=U.Stack(hear,U.Gap(2),tag);badge.VerticalAlignment=VerticalAlignment.Center;
                            }
                            var row=U.B(U.Row(new UIElement[]{badge,null,texts},badge==hear?38:43,9,0),U.Card,9,7,U.BorderInk);
                            row.Tag=n;beatRows.Add(row);list.Children.Add(row);list.Children.Add(U.Gap(5));
                        }
                        var scroll=U.Scroll(list);scroll.MinHeight=74;scroll.Name="LessonTranscript";flexible=scroll;body.Children.Add(scroll);
                    }
                    body.Children.Add(U.Gap(6));
                    var footer=track.Questions.Count>0?
                        U.Btn("答题  ·  "+track.Questions.Count(x=>x.Answer>=0)+" / "+track.Questions.Count,()=>LessonQuestion(quizIndex),"active",null,31,12.4):
                        U.Btn(track.Imported?"段落":"选句",JumpLesson,"",null,31,12.4);
                    string code=secondaryVoice?track.Other:track.Language;
                    bool chinese=YiShi.Language.Chinese(code),pair=chinese && track.Beats.Any(b=>b.Voice!=0);
                    var plan=track.Cast;
                    bool scripted=plan!=null&&(chinese||code=="en");
                    if(scripted)pair=plan.B!="";
                    var voice=scripted?ScriptButton(plan,false,!chinese,false):chinese?LessonRole(false,pair):code=="en"?PickEnglishVoice():null;
                    var partner=pair?(scripted?ScriptButton(plan,true,!chinese,false):LessonRole(true,true)):null;
                    body.Children.Add(U.Row(new UIElement[]{Port("朗读输出",2),null,voice,null,partner,null,footer},
                        0,voice==null?-1:6,voice==null?-1:77,pair?5:-1,pair?77:-1,6,92));
                    if(track.Questions.Count>0)body.Children.Add(U.T("原创模拟题，点「答题」查看问题和解析。",11.8,U.Soft));
                    RefreshPlayer(false);
                }
            }
            Panel result=flexible==null?(Panel)body:StretchStudy.Rows(body,flexible);
            result.Background=Brushes.Transparent;
            LocalInput.Bind(result,ImportLesson,problem=>Notice(problem,true));
            return result;
        }
        void JumpLesson(){
            var t=selectedTrack;
            Choose("从选中的句子开始听",t.Beats.Select((x,i)=>(i+1)+"   "+(secondaryVoice?x.Secondary:x.Primary)).ToArray(),beatIndex,n=>GoBeat(n,true));
        }
    }
}
