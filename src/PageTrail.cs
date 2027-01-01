// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Threading;
using System.Windows.Controls;
namespace YiShi {
    internal sealed partial class Studio {
        // Only view state, scoped to this window. Never capture a running
        // microphone, a routing lease, recording, player, API key or timer.
        sealed class Visit {
            internal int Tab,Mode,Shelf,Beat,Quiz,Part,Choice,Exam,History=-1;
            internal StudySection Section;
            internal bool Entry,Other,Hidden,Reverse,Dictionary,Sound;
            internal string Source,Use,Word,Text,From,To,Scene,ExamName,Film,Waiting;
            internal ListeningTrack Track,Reading;
            internal Lesson Lesson;
            internal SpokenLine Line;
            internal Reply Card;
            internal double Scroll;
            internal FilmSeat Seat;
        }
        // A paused film retains its in-memory subtitles. Never store a player,
        // stream, open file, live microphone or a transient recording.
        sealed class FilmSeat {
            internal string Path,State,Language,Saved;
            internal bool Failed;
            internal List<SpokenLine> Rows;
            internal FilmHistory History;
        }
        FilmSeat parkedFilm;
        FilmSeat CaptureFilm(){
            return String.IsNullOrEmpty(mediaFile)?null:new FilmSeat{Path=mediaFile,State=fileState,
                Language=subtitleLanguage,Saved=savedPath,Failed=loadingFailed,Rows=subtitles,History=currentHistory};
        }
        void SeatFilm(FilmSeat value){
            if(value!=null&&value.Path==mediaFile&&ReferenceEquals(value.Rows,subtitles))return;
            if(value==null&&mediaFile!="")parkedFilm=CaptureFilm();
            ReleaseFilm();
            mediaFile=value==null?"":value.Path;fileState=value==null?"":value.State;
            subtitleLanguage=value==null?"":value.Language;savedPath=value==null?"":value.Saved;
            subtitles=value==null?null:value.Rows;loadingFailed=value!=null&&value.Failed;
            currentHistory=value==null?null:value.History;
        }
        void ResumeParked(){
            if(parkedFilm==null||Live||Recording||exporting!=null)return;
            Remember();var saved=parkedFilm;parkedFilm=null;SeatFilm(saved);DrawPage();
        }
        readonly List<Visit> visits=new List<Visit>();
        bool restoringPage,hasPage;
        Action modalBack;
        void Remember(int history=-1){
            if(restoringPage||!hasPage||closed||small)return;
            var v=new Visit{Tab=tab,Mode=mode,Sound=moreSound,Scroll=page==null?0:page.VerticalOffset,History=history};
            if(tab==2){
                v.Section=section;v.Shelf=shelf;v.Track=selectedTrack;v.Beat=beatIndex;v.Quiz=quizIndex;v.Hidden=hideText;v.Other=secondaryVoice;
                v.Exam=examIndex;v.ExamName=examSet;v.Scene=dialogueSet;
                v.Line=study;v.Lesson=readingLesson;v.Reading=readingTrack;v.Part=listeningPart;
                v.Entry=showEntry;v.Reverse=reversed;v.Dictionary=dictionaryMode;
                v.Card=card;v.Word=focusWord;v.Choice=chosen;v.Source=studySource;v.Use=studyUse;
                if(showEntry){v.Text=manual;v.From=draftFrom;v.To=draftTo;}
            }
            if(tab==0){v.Film=mediaFile;v.Waiting=WaitingTrack;if(mode==2)v.Seat=CaptureFilm();}
            if(visits.Count>=32)visits.RemoveAt(0);
            visits.Add(v);
        }
        void GoBack(){
            if(closed)return;
            if(modal.Visibility==Visibility.Visible){var back=modalBack;HideChoices();if(back!=null)back();return;}
            if(small){Compact(false);return;}
            if(Recording){EndPractice(false);return;}
            if(choosingInput||restoringInput||exporting!=null){Notice("请等待当前操作完成，或先取消操作",true);return;}
            if(tab==1&&moreSound){moreSound=false;DrawPage();return;}
            if(Live||route!=null){
                if(tab==1)UserStop(true);else StopLive(true);
                return;
            }
            if(visits.Count==0){
                if(tab==2&&showEntry&&study!=null){Entry(false);return;}
                if(tab==0&&mode==2&&(!String.IsNullOrEmpty(mediaFile)||WaitingTrack!=null)){
                    PauseFilm();if(WaitingTrack!=null)WaitingTrack=null;else SeatFilm(null);DrawPage();return;
                }
                if(Inline && Settings!=null)Settings();else Close();
                return;
            }
            var v=visits[visits.Count-1];visits.RemoveAt(visits.Count-1);
            restoringPage=true;
            try{
                StopSpeech();PauseFilm();StopCoach();ClearReading();EraseRecording();
                studyTicket++;checkTicket++;working=false;feedback=wordProblem="";
                if(v.Tab!=tab){visible[0]=visible[1]=latest=null;tab=v.Tab;}
                if(tab==0){
                    mode=v.Mode;
                    if(mode==2 && v.Film!=mediaFile)SeatFilm(v.Seat);
                    WaitingTrack=v.Waiting;
                }else if(tab==1)moreSound=v.Sound;
                else{
                    section=v.Section;shelf=v.Shelf;
                    if(v.Track==null||listeningShelf.Contains(v.Track)){
                        selectedTrack=v.Track;beatIndex=v.Beat;quizIndex=v.Quiz;hideText=v.Hidden;secondaryVoice=v.Other;
                    }else SelectLesson(null);
                    examIndex=v.Exam;examSet=v.ExamName;dialogueSet=v.Scene;
                    study=v.Line;readingLesson=v.Lesson;readingTrack=v.Reading;listeningPart=v.Part;
                    showEntry=v.Entry;reversed=v.Reverse;dictionaryMode=v.Dictionary;
                    card=v.Card;focusWord=card==null?"":v.Word;chosen=card==null?0:v.Choice;
                    studySource=v.Source;studyUse=v.Use;
                    if(showEntry){manual=v.Text;draftFrom=v.From;draftTo=v.To;}
                    if(study==null&&!showEntry&&section==StudySection.Reader)ChooseFirst();
                }
                DrawPage();
                if(Inline&&Host!=null&&Host.Hosting)RestoreInline();
                var scroll=page;
                if(scroll!=null)Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(delegate{
                    if(!closed&&scroll==page){scroll.ScrollToVerticalOffset(v.Scroll);
                        if(tab==2&&section==StudySection.ListeningRoom)RefreshPlayer(true);}
                }));
                Notice(YiShi.I18n.T("返回上一页"));
                if(v.History>=0)ShowHistory(v.History);
            }finally{restoringPage=false;}
        }
    }
}