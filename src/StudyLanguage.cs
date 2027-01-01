// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using U=YiShi.StudioUI;

namespace YiShi {
    internal sealed partial class Studio {
        string draftFrom,draftTo;
        int pendingWord=-1,pendingDraft=-1;
        internal bool StudyBusy {get{return tab==2 && (playing!=null || Recording || working || showEntry ||
            section==StudySection.Coach || pendingWord==studyTicket || pendingDraft==studyTicket);}}
        bool PracticeSet {get{return section==StudySection.Dialogues || section==StudySection.Coach;}}
        string A {get{return PracticeSet?opt.StudyFrom:section==StudySection.Exams?"en":
            showEntry?(draftFrom??opt.StudyFrom):study==null?opt.StudyFrom:reversed?study.To:study.From;}}
        string B {get{return PracticeSet?opt.StudyTo:section==StudySection.Exams?"zh":
            showEntry?(draftTo??opt.StudyTo):study==null?opt.StudyTo:reversed?study.From:study.To;}}
        void NativeSample(){
            LoadStudy(new SpokenLine{From=opt.StudyFrom,To=opt.StudyTo,Side=3,heard=StudyPhrases.Prompt(opt.StudyFrom,6),
                translated=StudyPhrases.Prompt(opt.StudyTo,6)});
            studySource="示例";
        }
        static bool IsDialogue(Lesson lesson){return lesson!=null && lesson.SceneIndex>=0;}
        void LanguageForStudy(bool first){
            var all=YiShi.Language.All;
            Choose(first?"选择练习语言":"选择对照语言",
                all.Select(x=>x.Name+(x.Name==x.Local?"":"    "+x.Local)).ToList(),
                Array.FindIndex(all,x=>x.Code==(first?A:B)),delegate(int slot){
                    string language=all[slot].Code;
                    if(first)ChangePracticePair(language,B==language?A:B);
                    else ChangePracticePair(A==language?B:A,language);
                });
        }
        FrameworkElement PracticePair(bool coachOnly=false){
            var one=U.Select("练习    "+YiShi.Language.Label(A),delegate{LanguageForStudy(true);});one.Height=32;
            if(coachOnly)return one;
            var other=U.Select("对照    "+YiShi.Language.Label(B),delegate{LanguageForStudy(false);});other.Height=32;
            var reverse=U.Btn("",delegate{ChangePracticePair(B,A);},"ghost","swap",32);
            reverse.ToolTip=I18n.T("交换学习语言和对照语言");
            var row=U.Row(new UIElement[]{one,reverse,other},0,40,0);
            row.IsEnabled=!Recording && !working;
            return row;
        }
        void ChangePracticePair(string a,string b){
            if(Recording || working || a==b || a==A && b==B)return;
            string oldA=A,oldB=B,oldText=Sentence,oldMeaning=Second;
            StopSpeech();EraseRecording();checkTicket++;studyTicket++;
            if(a!=oldA)dialogueSwap=false;
            opt.StudyFrom=a;opt.StudyTo=b;Save();
            if(PracticeSet){DrawPage();Notice("练习语言已切换为"+YiShi.Language.Label(a));return;}
            if(showEntry){
                draftFrom=a;draftTo=b;DrawPage();
                if(editor!=null){editor.Focus();editor.CaretIndex=editor.Text.Length;}
                Notice("已保留输入，请核对语言后翻译");return;
            }
            if(IsDialogue(readingLesson)){OpenLesson(readingLesson);return;}
            if(a==oldB && b==oldA && !String.IsNullOrWhiteSpace(oldMeaning)){
                bool lookup=dictionaryMode;
                var previousTrack=readingTrack;int previousSide=listeningPart;
                LoadStudy(new SpokenLine{From=a,To=b,Side=3,heard=oldMeaning,translated=oldText});
                readingTrack=previousTrack;listeningPart=previousSide;
                dictionaryMode=lookup;studySource=readingTrack==null?"对照":readingTrack.Title;DrawPage();Notice("已交换练习语言和对照语言");return;
            }
            if(a==oldA && !String.IsNullOrWhiteSpace(oldText) && studySource!="示例"){
                bool lookup=dictionaryMode;
                LoadStudy(new SpokenLine{From=a,To=b,Side=3,heard=oldText,translated=""});
                dictionaryMode=lookup;studySource=lookup?"查词":"手动输入";DrawPage();
                if(lookup)Word(oldText);
                else{draftFrom=a;draftTo=b;manual=oldText;showEntry=true;DrawPage();Parse();}
                return;
            }
            NativeSample();DrawPage();Notice("已切换示例，点「输入一句」可练习自己的句子");
        }
        void ReadDialogue(Lesson item){
            string a=opt.StudyFrom,b=opt.StudyTo;
            LoadStudy(StudyPhrases.Pair(item,a,b));readingLesson=item;studySource=item.Set;
            studyUse=a=="en"?item.Use:"本句重点    "+StudyPhrases.Focus(item,a)+"    ·    "+StudyPhrases.Focus(item,b);
        }
        string SceneFocus {get{return IsDialogue(readingLesson)?StudyPhrases.Focus(readingLesson,A):"";}}
        static string NormalWord(string word){return word.Trim().Replace("’","'").ToLowerInvariant();}
        Reply SceneCard(string token){
            string key=NormalWord(token);
            Lesson row=IsDialogue(readingLesson) && NormalWord(SceneFocus)==key?readingLesson:
                lessons.FirstOrDefault(l=>IsDialogue(l) && NormalWord(StudyPhrases.Focus(l,A))==key);
            if(row==null)return CommonCard(token);
            string sample=StudyPhrases.Sentence(row,A);
            return new Reply{meaning=StudyPhrases.Focus(row,B),note=A=="en"?row.Use:"情景用法    ·    "+row.Set+"    ·    本句中的对应表达",
                example=sample,exampleTo=StudyPhrases.Sentence(row,B),original=sample!=Sentence};
        }
        Reply CommonCard(string token){
            string meaning=StudyWords.Find(A,B,token);
            if(meaning==null)return null;
            // Prefer WordNet when both the English dictionary and the local
            // translation model are available. Nothing to install for a
            // curated basic word when either of them is missing.
            if(A=="en" && B=="zh" && ResourceStore.Pair(A,B).All(ResourceStore.Has))return null;
            var match=lessons.FirstOrDefault(l=>IsDialogue(l) &&
                StudyPhrases.Sentence(l,A).IndexOf(token,StringComparison.OrdinalIgnoreCase)>=0 &&
                StudyPhrases.Sentence(l,B).IndexOf(meaning,StringComparison.OrdinalIgnoreCase)>=0);
            string sample=match==null?"":StudyPhrases.Sentence(match,A);
            return new Reply{meaning=meaning,note="常用词    ·    "+YiShi.Language.Label(A)+" → "+YiShi.Language.Label(B),
                example=sample,exampleTo=match==null?"":StudyPhrases.Sentence(match,B),original=sample!="" && sample!=Sentence};
        }
        // In CJK lessons a focus expression can span characters or particles.
        // Make the whole expression clickable, alongside the word-by-word view.
        IEnumerable<Match> ClickableWords(string text){
            if(A!="ja" && !YiShi.Language.Chinese(A))return Tokens.Matches(text).Cast<Match>();
            var known=lessons.Where(IsDialogue).Select(l=>StudyPhrases.Focus(l,A)).Concat(StudyWords.Terms(A))
                .Where(s=>s.Length>1 && text.Contains(s)).Distinct().OrderByDescending(s=>s.Length).Select(Regex.Escape).ToList();
            if(known.Count==0)return Tokens.Matches(text).Cast<Match>();
            known.Add(Tokens.ToString());
            return Regex.Matches(text,String.Join("|",known)).Cast<Match>();
        }
    }
}
