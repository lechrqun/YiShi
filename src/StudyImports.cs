// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using U=YiShi.StudioUI;

namespace YiShi {
    internal sealed partial class Studio {
        void ChooseLessonFile(){
            var pick=new Microsoft.Win32.OpenFileDialog{Title=I18n.T("选择本地文字、字幕或音频"),CheckFileExists=true,Multiselect=false,
                Filter="支持的材料|*.txt;*.srt;*.vtt;*.lrc;*.wav;*.mp3;*.m4a;*.wma;*.mp4;*.m4v;*.wmv;*.mov;*.mkv|文字与字幕|*.txt;*.srt;*.vtt;*.lrc|声音和视频|*.mp3;*.wav;*.m4a;*.wma;*.mp4;*.mov;*.mkv;*.m4v;*.wmv"};
            try{if(pick.ShowDialog(Inline?(Window)Host:this)==true)ImportLesson(pick.FileName);}
            catch{Notice("打开文件失败，可改用拖入或粘贴文件",true);}
        }
        void AddToShelf(ListeningTrack added){
            HideChoices();
            shelf=3;listeningShelf.Add(added);SelectLesson(added);DrawPage();
            Notice("已导入 · "+added.Title+"。仅在本次打开时可用");
        }
        void ImportLesson(string path){
            if(closed || Live || Recording)return;
            try{AddToShelf(ListeningTrack.FileInput(path,importLanguage));}
            catch(InvalidDataException error){Notice(error.Message,true);}
            catch{Notice("文件无法读取，请确认它位于本机且可访问",true);}
        }
        void PasteLesson(){
            try{
                var data=Clipboard.GetDataObject();
                string p=LocalInput.PathOf(data);
                if(!String.IsNullOrEmpty(p)){ImportLesson(p);return;}
                if(data!=null && data.GetDataPresent(DataFormats.UnicodeText)){
                    string content=data.GetData(DataFormats.UnicodeText) as string;
                    if(!String.IsNullOrWhiteSpace(content) && content.Length<=150000 &&
                       !content.TrimStart().StartsWith(@"\\") && !System.Text.RegularExpressions.Regex.IsMatch(content.Trim(),@"^[""']?[A-Za-z]:[\\/]")){
                        EditLesson(content);return;
                    }
                }
            }catch{}
            Notice("请先复制一个本地文件，或一段不超过十五万字的文字",true);
        }
        void TypeLesson(){EditLesson("");}
        void EditLesson(string draft){
            HideChoices();
            var box=StudyInput(draft,150000,235);box.AcceptsReturn=true;box.VerticalContentAlignment=VerticalAlignment.Top;
            var title=StudyInput("自选材料 "+(listeningShelf.Count(t=>t.Imported)+1),80,33);
            var note=U.T("每行一句，A: 和 B: 区分角色。对照译文写在竖线后。",12.4,U.Soft);
            var save=U.Btn("加入听力馆",delegate{
                try{AddToShelf(ListeningTrack.Text(box.Text,String.IsNullOrWhiteSpace(title.Text)?"自选材料":title.Text.Trim(),importLanguage));}
                catch(InvalidDataException ex){note.Text=ex.Message;note.Foreground=Ink.B(U.Warn);}
            },"primary",null,37);
            LocalInput.Bind(box,ImportLesson,s=>note.Text=s,true);
            Dialog(U.Stack(U.Line("导入文字  ·  "+YiShi.Language.Label(importLanguage),16.4,U.Main,true),U.Gap(13),title,U.Gap(8),
                box,U.Gap(9),note,U.Gap(15),U.Row(new UIElement[]{U.Btn("取消",HideChoices,"",null,37),null,save},120,9,0)),HideChoices);
            box.Focus();
        }
        void LessonQuestion(int index){
            var track=selectedTrack;if(track==null || index>=track.Questions.Count)return;
            quizIndex=index;HideChoices();
            var q=track.Questions[index];
            bool answered=q.Answer>=0;
            Action finish=delegate{HideChoices();DrawPage();};
            string heading="模拟听力   "+(index+1)+" / "+track.Questions.Count+"       已答对 "+track.Questions.Count(x=>x.Key==x.Answer)+" 题";
            var title=U.Row(new UIElement[]{U.Line(heading,15.3,U.Main,true),U.Btn("",finish,"ghost","close",32)},0,32);
            var group=U.Stack(title,U.Gap(14),U.T(q.Question,14.6,U.Main,true),U.Gap(16));
            for(int i=0;i<q.Options.Length;i++){
                int choice=i;bool correct=q.Key==i && answered,missed=q.Answer==i && !correct;
                string name=(char)('A'+i)+"    "+q.Options[i]+(correct?"    ✓":missed?"    ×":"");
                var pick=U.Btn(name,delegate{if(!answered){q.Answer=choice;LessonQuestion(index);}},correct?"active":missed?"alert":"",null,39,12.7);
                pick.HorizontalContentAlignment=HorizontalAlignment.Left;pick.Padding=new Thickness(9,0,5,0);
                if(answered){pick.Focusable=false;pick.IsHitTestVisible=false;}
                group.Children.Add(pick);group.Children.Add(U.Gap(7));
            }
            group.Children.Add(U.B(U.T(!answered?"先选一个答案，再对照解析。":(q.Answer==q.Key?"答对了。":"正确答案是 "+(char)('A'+q.Key)+"。")+q.Why,13,U.Main),U.Card,10,13));
            var back=U.Btn("上一题",()=>LessonQuestion(index-1),"",null,34,12.6);back.IsEnabled=index>0;
            var next=U.Btn(index+1<track.Questions.Count?"下一题":"完成",delegate{
                if(index+1<track.Questions.Count)LessonQuestion(index+1);
                else{quizIndex=0;finish();Notice("本套答对 "+track.Questions.Count(x=>x.Answer==x.Key)+" / "+track.Questions.Count+" 题，可再听原文核对");}
            },"primary",null,34,12.6);
            var retry=U.Btn("再答本题",delegate{q.Answer=-1;LessonQuestion(index);},"ghost",null,34,12.2);
            retry.IsEnabled=answered;
            group.Children.Add(U.Gap(14));group.Children.Add(U.Row(new UIElement[]{back,null,retry,null,next},0,8,0,8,0));
            Dialog(group,finish,480);
        }
    }
}
