// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Text.RegularExpressions;
using U=YiShi.StudioUI;

namespace YiShi {
    internal sealed partial class Studio {
        enum StudySection { Reader, Dialogues, Exams, Favorites, Coach, ListeningRoom }
        StudySection section;
        string studySource="",studyUse="",dialogueSet="",examSet="",libraryQuery="";
        int examIndex,libraryIndex,libraryType;
        Lesson readingLesson;
        readonly List<Lesson> lessons=Lesson.Read();
        readonly Dictionary<Lesson,string> attempts=new Dictionary<Lesson,string>();
        readonly StudyLibrary favorites=new StudyLibrary();
        bool dictionaryMode;
        string wordProblem="";
        Reply StudyCard(string token){
            if(A!="en" || B!="zh")return SceneCard(token);
            string key=token.Replace("’","'").ToLowerInvariant();
            var lesson=readingLesson!=null && readingLesson.Answer.Equals(key,StringComparison.OrdinalIgnoreCase)?
                readingLesson:lessons.FirstOrDefault(x=>x.Answer.ToLowerInvariant()==key && (x.Choices==null || key.Length>4));
            if(lesson!=null)return new Reply{meaning=lesson.Meaning,note=lesson.Use,example=lesson.Full,
                exampleTo=lesson.Translation,original=lesson.Full!=Sentence};
            try{
                string file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"phrases.tsv");
                foreach(string row in File.ReadLines(file,Encoding.UTF8)){
                    var c=row.Split('\t');
                    if(c.Length==5 && c[0].Split('|').Contains(key))
                        return new Reply{meaning=c[1],note=c[2],example=c[3],exampleTo=c[4],original=c[3]!=Sentence};
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}
            return CommonCard(token);
        }
        void ChangeStudy(StudySection dest,bool saveVisit=true){
            if(Recording)return;
            if(saveVisit && (dest!=section||showEntry))Remember();
            StopSpeech();ClearReading();StopCoach();EraseRecording();
            if(card==null)focusWord="";
            if(chosen>0 && card==null)chosen=0;
            studyTicket++;checkTicket++;working=false;feedback="";
            section=dest;showEntry=false;
            if(dest==StudySection.Reader && studySource=="示例" && (A!=opt.StudyFrom || B!=opt.StudyTo))NativeSample();
            DrawPage();
            Notice(dest==StudySection.ListeningRoom?"选择材料后点播放，也可以拖入音频、文本或字幕":dest==StudySection.Coach?"口语陪练默认关闭，配置后仍需逐条确认发送":
                dest==StudySection.Favorites?"只在这台电脑保存你主动收藏的词汇和语录":
                dest==StudySection.Exams?"自编练习 · 先选答案，再看用法和译文":
                dest==StudySection.Dialogues?"点一下句子进入跟读，也可以先听示范":"点原文中的词，或输入想查的词语");
        }
        FrameworkElement StudyPage(){
            var names=new[]{"查词跟读","情景对话","听力馆","考试练习","收藏夹","AI 口语"};
            var order=new[]{StudySection.Reader,StudySection.Dialogues,StudySection.ListeningRoom,StudySection.Exams,StudySection.Favorites,StudySection.Coach};
            var nav=new UIElement[names.Length];
            for(int i=0;i<names.Length;i++){
                StudySection dest=order[i];
                var button=U.Btn(names[i],delegate{if(section!=dest || showEntry)ChangeStudy(dest);},
                    section==dest?"active":"ghost",null,31,12.7);
                button.IsEnabled=!Recording;nav[i]=button;
            }
            FrameworkElement body;
            switch(section){
                case StudySection.ListeningRoom:body=ListeningPage();break;
                case StudySection.Dialogues:body=DialoguesPage();break;
                case StudySection.Exams:body=ExamPage();break;
                case StudySection.Favorites:body=FavoritesPage();break;
                case StudySection.Coach:body=CoachPage();break;
                default:body=ReadingPage();break;
            }
            var group=U.Stack(U.B(U.Row(nav),U.Card,11,3,U.BorderInk),U.Gap(10),body);
            if(body is StretchStudy)return StretchStudy.Rows(group,body);
            return group;
        }
        static TextBox StudyInput(string value,int limit,int height=34){
            var box=new TextBox{Text=value,FontSize=14,FontFamily=Ink.Cn,Height=height,MaxLength=limit,
                Padding=new Thickness(8,4,8,4),BorderThickness=new Thickness(1),BorderBrush=Ink.B(U.BorderInk),
                VerticalContentAlignment=VerticalAlignment.Center,Background=Ink.B(U.Input),Foreground=Ink.B(U.Main),
                CaretBrush=Ink.B(U.Main),TextWrapping=height>42?TextWrapping.Wrap:TextWrapping.NoWrap,
                VerticalScrollBarVisibility=height>42?ScrollBarVisibility.Auto:ScrollBarVisibility.Hidden};
            U.Dress(box);return box;
        }
        void LookupDialog(){
            if(Recording)return;
            StopSpeech();HideChoices();
            if(card==null && focusWord!=""){focusWord=wordProblem="";chosen=0;DrawPage();}
            studyTicket++;
            var input=StudyInput("",80,42);
            string inputLang=A,outputLang=B;
            var help=U.T("输入单词或短语。用下方的交换键切换查询方向。",12.8,U.Soft);
            var direction=U.Line("",13.2,U.Accent,true);
            Action label=delegate{direction.Text=YiShi.Language.Label(inputLang)+"  →  "+YiShi.Language.Label(outputLang);};
            label();
            var swap=U.Btn("交换",delegate{string old=inputLang;inputLang=outputLang;outputLang=old;label();input.Focus();},"ghost","swap",29);
            Action lookup=delegate{
                string value=input.Text.Trim();
                if(value.Length==0 || value.Length>80){help.Text="请输入 1 到 80 个字符。";return;}
                if(inputLang=="en" && YiShi.Language.Chinese(outputLang) && Regex.IsMatch(value,@"[\u3400-\u9fff]")){
                    inputLang=outputLang;outputLang="en";
                }
                var line=new SpokenLine{From=inputLang,To=outputLang,Side=3,heard=value,translated=""};
                HideChoices();if(section==StudySection.Reader&&!showEntry&&!dictionaryMode)Remember();LoadStudy(line);reversed=false;dictionaryMode=true;studySource="查词";DrawPage();
                Word(value);
            };
            input.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){if(e.Key==Key.Enter){e.Handled=true;lookup();}};
            var title=U.Row(new UIElement[]{U.Line("本地查词",17,U.Main,true),U.Btn("",HideChoices,"ghost","close",30)},0,30);
            Dialog(U.Stack(title,U.Gap(7),help,U.Gap(7),U.Row(new UIElement[]{direction,swap},0,82),U.Gap(6),input,U.Gap(12),
                U.Row(new UIElement[]{U.Btn("取消",HideChoices,"ghost"),null,U.Btn("查词",lookup,"primary")},90,7,0)),HideChoices,435);
            if(root.IsVisible)input.Focus();
        }
        void OpenLesson(Lesson entry){
            if(IsDialogue(entry))ReadDialogue(entry);
            else{LoadStudy(entry.Line);readingLesson=entry;studySource=entry.Set;studyUse=entry.Use;}
            DrawPage();Notice("点词查看释义和例句，或听整句后跟读");
        }
        FrameworkElement LessonPicker(List<Lesson> pool,string set,bool quiz){
            var groups=pool.Select(l=>l.Set).Distinct().ToArray();
            var pick=U.Select(set,delegate{
                Choose(quiz?"选择考试方向":"选择对话场景",groups,Array.IndexOf(groups,set),delegate(int i){
                    if(quiz){examSet=groups[i];examIndex=0;}else dialogueSet=groups[i];
                    StopSpeech();DrawPage();
                });
            });
            pick.Height=33;
            return U.Row(new UIElement[]{U.Line(quiz?"选考试":"换场景",13,U.Soft),pick,null,
                U.Line(quiz?groups.Length+" 组  ·  "+pool.Count+" 题":groups.Length+" 组  ·  双语",12.7,U.Mauve,true)},58,0,12,100);
        }
        FrameworkElement DialoguesPage(){
            var pool=lessons.Where(l=>l.Choices==null).ToList();
            if(pool.Count==0)return U.B(U.T("未找到对话材料，请检查 lessons.tsv。",13.5,U.Warn));
            if(dialogueSet=="")dialogueSet=pool[0].Set;
            var longForm=U.Btn("长对话  ·  12 组中英连读",delegate{OpenListening(0);},"active",null,29,12.2);
            var scene=ScenePlayer(pool);return StretchStudy.Rows(U.Stack(longForm,U.Gap(5),scene),scene);
        }
        FrameworkElement ExamPage(){
            var pool=lessons.Where(l=>l.Choices!=null).ToList();
            if(pool.Count==0)return U.B(U.T("未找到练习材料，请检查 lessons.tsv。",13.5,U.Warn));
            if(examSet=="")examSet=pool[0].Set;
            var group=pool.Where(l=>l.Set==examSet).ToArray();
            var item=group[examIndex];
            string answer;
            bool done=attempts.TryGetValue(item,out answer);
            int count=group.Count(attempts.ContainsKey),correct=group.Count(l=>attempts.ContainsKey(l) && attempts[l]==l.Answer);
            var hint=U.Line("自编选词    "+(examIndex+1)+" / "+group.Length+"      已答对 "+correct+" 题",12.8,U.Mauve,true);
            var previous=U.Btn("上一题",delegate{examIndex--;DrawPage();},"ghost",null,28,12.5);
            var next=U.Btn(examIndex+1==group.Length?"回首题":"下一题",delegate{examIndex=(examIndex+1)%group.Length;DrawPage();},"",null,28,12.5);
            previous.IsEnabled=examIndex>0;
            var result=U.Stack(U.Btn("模拟听力  ·  听后答题",delegate{OpenListening(1);},"active",null,29,12.2),U.Gap(5),LessonPicker(pool,examSet,true),U.Gap(8),
                U.Row(new UIElement[]{hint,previous,null,next},0,70,6,70),U.Gap(8),
                U.B(U.T(done?item.Full:item.Text,15.5,U.Main,true),U.Card,10,12),U.Gap(6));
            for(int j=0;j<item.Choices.Length;j++){
                var choice=item.Choices[j];
                bool right=done && choice==item.Answer,wrong=done && !right && choice==answer;
                string label=(char)('A'+j)+"     "+choice+(right?"    ✓  正确答案":wrong?"    ×  你的选择":"");
                var pick=U.Btn(label,delegate{
                    if(attempts.ContainsKey(item))return;
                    attempts[item]=choice;DrawPage();Notice(choice==item.Answer?"答对了，试着朗读完整句子":"再看看搭配和句式说明");
                },right?"active":wrong?"alert":"",null,33,13.2);
                pick.HorizontalContentAlignment=HorizontalAlignment.Left;pick.Padding=new Thickness(14,0,10,0);
                if(done){pick.IsHitTestVisible=false;pick.Focusable=false;}
                result.Children.Add(pick);result.Children.Add(U.Gap(5));
            }
            if(done){
                var save=Bookmark(false,item.Full,item.Translation,item.Use,"en","zh");
                var studyButton=U.Btn("查词与跟读",delegate{OpenLesson(item);},"primary","study",33);
                result.Children.Add(U.B(U.Stack(U.Raw(item.Translation,13,U.Main,true),U.Gap(4),
                    U.Raw(item.Answer+"  ·  "+item.Meaning,13,U.Accent,true),U.Gap(3),U.Raw(item.Use,12.6,U.Soft)),U.Card,10,10));
                result.Children.Add(U.Gap(7));
                result.Children.Add(U.Row(new UIElement[]{studyButton,null,save},0,8,110));
            }
            if(count>0){
                var retry=U.Btn("重练本组",delegate{foreach(var entry in group)attempts.Remove(entry);examIndex=0;DrawPage();},"ghost",null,29,12.3);
                result.Children.Add(U.Row(new UIElement[]{U.Line(count==group.Length?"本组完成  ·  正确 "+correct+" / "+count:"本组已练 "+count+" / "+group.Length,12.5,U.Soft),retry},0,90));
            }
            return result;
        }
        Button Bookmark(bool word,string text,string translation,string note,string a,string b){
            var entry=new SavedReading{Source=a,Target=b,Text=text,Translation=translation??"",Usage=note??"",Word=word};
            bool saved=favorites.Contains(entry);
            var btn=U.Btn(saved?"取消收藏":word?"收藏词汇":"收藏语录",delegate{
                string error=favorites.Toggle(entry);
                if(error!=""){Notice(error,true);return;}
                DrawPage();Notice(saved?"已从本机收藏夹移除":"已收藏在本机，可在收藏夹里复习");
            },saved?"active":"",null,30,12.3);
            btn.ToolTip=saved?"从本机收藏夹移除":"把这条原文、译文和用法保存在本机";
            btn.IsEnabled=!Recording && entry.Valid;return btn;
        }
        void ReopenSaved(SavedReading entry){
            LoadStudy(entry.Line);reversed=false;studySource="收藏夹";studyUse=entry.Usage;
            dictionaryMode=entry.Word;
            if(entry.Word && (HasCore || StudyCard(entry.Text)!=null))Word(entry.Text);
            else if(entry.Word){
                chosen=1;focusWord=entry.Text;
                card=new Reply{meaning=entry.Translation,note=entry.Usage};
                DrawPage();Notice("已从收藏夹读取离线释义");
            }
            else {DrawPage();Notice("从收藏夹继续跟读");}
        }
        FrameworkElement FavoritesPage(){
            if(favorites.ReadFailed)return U.B(U.T("本机收藏夹读取失败，暂不覆盖文件。",13,U.Warn));
            var search=StudyInput(libraryQuery,80);
            search.ToolTip=I18n.T("按原文、译文或用法查找");
            var list=U.Stack();
            var head=U.Row(new UIElement[]{U.Line("在收藏夹内查找",12.7,U.Soft),search},106,0);
            Action refresh=delegate{
                list.Children.Clear();
                var items=favorites.Entries.Where(l=>(libraryType==0 || l.Word==(libraryType==1)) &&
                    (l.Text+" "+l.Translation+" "+l.Usage).IndexOf(libraryQuery.Trim(),StringComparison.OrdinalIgnoreCase)>=0).ToList();
                const int size=8;
                if(libraryIndex>=items.Count)libraryIndex=0;
                if(items.Count==0){
                    list.Children.Add(U.B(U.T(favorites.Entries.Count==0?"这里还没有收藏。点词后选「收藏词汇」，也可把喜欢的原句或例句存为语录。":"没有符合条件的收藏。",13,U.Soft),U.Card,11,15));
                    return;
                }
                var prev=U.Btn("上一页",delegate{libraryIndex-=size;DrawPage();},"ghost",null,28,12.4);
                var next=U.Btn("下一页",delegate{libraryIndex+=size;DrawPage();},"ghost",null,28,12.4);
                prev.IsEnabled=libraryIndex>0;next.IsEnabled=libraryIndex+size<items.Count;
                list.Children.Add(U.Row(new UIElement[]{U.Line("仅存本机    ·    "+items.Count+" 条    ·    第 "+(libraryIndex/size+1)+" 页",12.3,U.Soft),prev,next},0,65,65));
                foreach(var match in items.Skip(libraryIndex).Take(size)){
                    var entry=match;
                    var open=U.Btn("",delegate{ReopenSaved(entry);},"ghost",null,56);
                    open.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                    open.Content=U.Stack(U.RawLine(entry.Text,14.4,U.Main,true),U.Gap(3),U.RawLine(entry.Translation,12.7,U.Soft));
                    open.ToolTip=entry.Text+"\n"+entry.Translation;
                    var remove=U.Btn("移除",delegate{
                        string error=favorites.Toggle(entry);DrawPage();
                        Notice(error==""?"已移除收藏":error,error!="");
                    },"ghost",null,30,12.5);
                    list.Children.Add(U.Gap(5));
                    list.Children.Add(U.B(U.Row(new UIElement[]{U.Line(entry.Word?"词汇":"语录",12.3,U.Mauve,true),open,remove},33,0,47),U.Card,10,7));
                }
            };
            search.TextChanged+=delegate{libraryQuery=search.Text;libraryIndex=0;refresh();};
            refresh();
            var filters=new[]{"全部","词汇","语录"}.Select((s,i)=>(UIElement)U.Btn(s,delegate{libraryType=i;libraryIndex=0;DrawPage();},
                i==libraryType?"active":"ghost",null,29,12.6)).ToArray();
            return U.Stack(head,U.Gap(7),U.Row(filters),U.Gap(6),list);
        }
    }
}
