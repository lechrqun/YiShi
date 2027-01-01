// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Documents;
using U=YiShi.StudioUI;

namespace YiShi {
    internal sealed partial class Studio {
        readonly LocalEngine tutor=new LocalEngine{ReclaimIdle=true},check=new LocalEngine{ReclaimIdle=true};
        SpokenLine study;
        Reply card;
        int studyTicket,checkTicket,chosen;
        bool reversed,showEntry;
        string focusWord="",feedback="",manual="";
        TextBox editor;
        IDisposable practiceMic;
        MemoryStream take;
        byte[] clip;
        readonly Stopwatch duration=new Stopwatch();
        readonly object recordingGate=new object();
        bool working;
        TextBlock recordingStatus;
        string Sentence {get{return study==null?"":(reversed?study.translated:study.heard)??"";}}
        string Second {get{return study==null?"":(reversed?study.heard:study.translated)??"";}}
        string Prompt {get{return chosen==1 && focusWord!=""?focusWord:chosen==2 && card!=null?card.example:Sentence;}}
        static readonly Regex Tokens=new Regex(@"[A-Za-zÀ-ž\u0400-\u052f]+(?:[’'\-][A-Za-zÀ-ž\u0400-\u052f]+)*|[\u3400-\u9fff\u3040-\u30ff]|[\uac00-\ud7af]+|\d+",RegexOptions.Compiled);
        static readonly string[] targets={"原句","词语","例句"};
        static readonly string[] groups={"look forward to","would you mind","thank you","train station","get to",
            "good morning","how are you","could you","hold on","a little","no problem","call back","break up",
            "breaking up","coffee shop","find out","figure out","take care","see you"};
        void EraseRecording(){
            if(clip!=null){Array.Clear(clip,0,clip.Length);clip=null;}
        }
        void ChooseFirst(){
            SpokenLine l=screenLines.FirstOrDefault(x=>x.heard!=null && x.heard.Length>=14 && x.heard.Length<150);
            l=l??screenLines.FirstOrDefault()??recent.LastOrDefault();
            if(l==null){NativeSample();return;}
            LoadStudy(l);
        }
        void LoadStudy(SpokenLine item){
            if(tab==2 && study!=null && (section!=StudySection.Reader || showEntry || dictionaryMode))Remember();
            StopSpeech();EndPractice(false);StopCoach();EraseRecording();
            ClearReading();
            section=StudySection.Reader;readingLesson=null;readingTrack=null;listeningPart=-1;studySource=studyUse=wordProblem="";dictionaryMode=false;
            study=item;reversed=item.Side!=3 && item.From!=opt.StudyFrom && item.To==opt.StudyFrom && !String.IsNullOrWhiteSpace(item.translated);
            chosen=0;focusWord=feedback="";card=null;studyTicket++;checkTicket++;working=false;
            showEntry=false;
        }
        void ChoosePassage(){
            var options=recent.AsEnumerable().Reverse().Concat(screenLines).ToList();
            if(options.Count==0){Entry(true);return;}
            var labels=options.Select((l,index)=>(index<recent.Count?(l.Side==2?"字幕":l.Side==0?"对方":"我"):"屏幕")+"    "+l.heard).ToList();
            Choose("选择要学习的句子",labels,-1,i=>{LoadStudy(options[i]);DrawPage();Notice("点原文里的词查看用法");});
        }
        void Entry(bool show){
            if(show&&!showEntry)Remember();
            StopSpeech();EndPractice(false);studyTicket++;checkTicket++;working=false;
            if(show && study!=null){
                manual=study.Side==3?"":Sentence;
                draftFrom=A;draftTo=B;
            }
            showEntry=show;
            if(card==null){focusWord=wordProblem="";chosen=0;}
            DrawPage();
            if(show && editor!=null)editor.Focus();
        }
        async void Parse(){
            string raw=manual.Trim();
            if(String.IsNullOrWhiteSpace(raw)){Notice("输入一句要学习的话",true);return;}
            if(!RequirePair(A,B))return;
            int id=++studyTicket;pendingDraft=id;string a=A,b=B;Notice("正在本地翻译…");
            try{
                string translated=await Task.Run(delegate{return tutor.Draft(raw,a,b);});
                if(closed || id!=studyTicket || tab!=2)return;
                LoadStudy(new SpokenLine{From=a,To=b,heard=raw,translated=translated??"",Side=3});
                if(reversed)reversed=false;
                DrawPage();Notice("点词看用法，也可以直接跟读整句");
                if(Tokens.Matches(raw).Count==1)Word(raw);
            }catch{if(!closed && id==studyTicket)Notice("这句暂时无法翻译，请换一句试试",true);}
            finally{if(pendingDraft==id)pendingDraft=-1;}
        }
        FrameworkElement EntryPanel(){
            var input=new TextBox{Text=manual,AcceptsReturn=true,FontSize=15.5,FontFamily=Ink.Cn,Height=126,MaxLength=360,
                VerticalContentAlignment=VerticalAlignment.Top,Padding=new Thickness(4,4,4,2),BorderThickness=new Thickness(0),
                TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Background=Ink.B(U.Card),
                Foreground=Ink.B(U.Main),CaretBrush=Ink.B(U.Main)};
            U.Dress(input);
            input.TextChanged+=delegate{manual=input.Text;studyTicket++;};
            input.PreviewKeyDown+=delegate(object sender,KeyEventArgs e){
                if(e.Key==Key.Enter && (Keyboard.Modifiers&ModifierKeys.Control)!=0){e.Handled=true;Parse();}
            };
            editor=input;
            var actions=U.Row(new UIElement[]{U.Btn("返回",GoBack,"ghost","back"),
                null,U.Btn("翻译并点词",Parse,"primary","study",38)},104,12,0);
            return U.Stack(PracticePair(),U.Gap(18),U.Line("输入或粘贴一句话",15,U.Main,true),U.Gap(10),
                U.B(input,U.Card,12,10,U.BorderInk),U.Gap(13),actions,U.Gap(16),
                U.T("最多 360 个字符。按 Ctrl + Enter 开始。这里只处理你主动输入的内容。",12,U.Soft));
        }
        FrameworkElement Words(){
            var words=U.T("",17.2,U.Main,true);
            words.LineHeight=28;words.LineStackingStrategy=LineStackingStrategy.BlockLineHeight;
            string text=Sentence;int last=0,count=0;
            foreach(Match m in ClickableWords(text)){
                if(++count>340)break;
                if(m.Index>last)words.Inlines.Add(new Run(text.Substring(last,m.Index-last)));
                string value=m.Value;
                var link=new Hyperlink(new Run(value)){Foreground=Ink.B(value==focusWord?U.Accent:U.Main),
                    Background=value==focusWord?Ink.B(U.Quiet):null,Cursor=Cursors.Hand,TextDecorations=null,ToolTip="查看 "+value};
                link.Click+=delegate{if(!Recording)Word(value);};
                link.MouseEnter+=delegate{link.TextDecorations=TextDecorations.Underline;};
                link.MouseLeave+=delegate{link.TextDecorations=null;};
                words.Inlines.Add(link);last=m.Index+m.Length;
            }
            if(last<text.Length)words.Inlines.Add(new Run(text.Substring(last)));
            var group=new WrapPanel();
            if(A=="en" || IsDialogue(readingLesson)){
                IEnumerable<string> phrases=A=="en"?groups:new string[0];
                if(IsDialogue(readingLesson))phrases=new[]{SceneFocus}.Concat(phrases);
                else if(readingLesson!=null && A=="en")phrases=new[]{readingLesson.Answer}.Concat(phrases);
                foreach(string phrase in phrases.Distinct(StringComparer.OrdinalIgnoreCase).Where(s=>s==SceneFocus || Regex.IsMatch(text,@"(?i)\b"+Regex.Escape(s)+@"\b")).Take(3)){
                    string p=phrase;
                    var g=U.Btn(p,delegate{Word(p);},p==focusWord?"active":"",null,25,12.2);
                    g.Padding=new Thickness(10,0,10,0);g.Margin=new Thickness(0,6,6,0);g.IsEnabled=!Recording;group.Children.Add(g);
                }
            }
            var smallPrint=U.T(dictionaryMode && focusWord==Sentence?"":Second,13,U.Soft);smallPrint.LineHeight=19;
            var body=U.Stack(words,U.Gap(3),smallPrint,group);
            return U.B(body,U.Card,13,12);
        }
        async void Word(string token){
            if(Recording || closed)return;
            if(token.Length>160){Notice("词语过长，请选更短的内容",true);return;}
            Reply local=StudyCard(token);
            if(local==null && !RequirePair(A,B))return;
            StopSpeech();EraseRecording();checkTicket++;feedback="";working=false;
            string source=A,output=B;
            if(!dictionaryMode&&focusWord=="")Remember();
            focusWord=token;chosen=1;card=null;wordProblem="";
            string sentence=Sentence;
            if(sentence.Length>640)sentence=sentence.Substring(0,640);
            int id=++studyTicket;pendingWord=id;
            DrawPage();Notice("正在查找用法和例句…");
            try{
                await Task.Delay(66);
                if(closed || id!=studyTicket)return;
                Reply found=local;
                if(local==null || (source=="en" && output=="zh" && HasCore && File.Exists(Wave.ModelPath(@"tts\lexicon-us-en.txt")))){
                    try{
                        Reply model=await Task.Run(delegate{return tutor.Learn(token,sentence,source,output);});
                        if(local!=null)local.pron=model.pron;else found=model;
                    }catch{if(local==null)throw;}
                }
                if(closed || id!=studyTicket || tab!=2)return;
                card=found;
                if(dictionaryMode && !reversed && token==Sentence)study.translated=card.meaning??"";
                DrawPage();
                Notice("选原句、词语或例句，再听读音或开始跟读");
            }catch{if(!closed && id==studyTicket){
                wordProblem="这个词暂时无法查询，可以点词重试或跟读原句。";DrawPage();Notice(wordProblem,true);
            }}finally{if(pendingWord==id)pendingWord=-1;}
        }
        void Target(int index){
            if(Recording || index==chosen)return;
            StopSpeech();EraseRecording();checkTicket++;working=false;feedback="";
            chosen=index;DrawPage();Notice("当前练习"+targets[index]);
        }
        FrameworkElement CardPanel(){
            if(card==null){
                if(wordProblem!="")return U.B(U.T(wordProblem,13,U.Warn),U.Card);
                if(focusWord!="")return U.B(U.T(focusWord+"    ·    正在查词…",14,U.Accent),U.Card);
                if(studyUse!="")return U.B(U.Stack(U.Line("句式与用法",13.5,U.Accent,true),U.Gap(4),U.T(studyUse,13,U.Main)),U.Card,12,11);
                return U.B(U.Stack(U.Line("点原文里的词，查看释义和用法",14,U.Accent,true),U.Gap(6),
                    U.T("可选 "+YiShi.Language.All.Length+" 种语言或书写形式。点词查释义，点「情景对话」听双人示范。",12.5,U.Soft)),U.Card);
            }
            string title=focusWord;
            var top=U.Row(new UIElement[]{U.Line(title,17,U.Accent,true),
                U.Line(String.IsNullOrEmpty(card.pron)?"":"/ "+card.pron+" /",13.7,U.Soft)},0,-1);
            var panel=U.Stack(top,U.Gap(4));
            if(!String.IsNullOrWhiteSpace(card.meaning))panel.Children.Add(U.T(card.meaning,14.1,U.Main,true));
            if(!String.IsNullOrEmpty(card.note))panel.Children.Add(U.T(card.note,12.6,U.Soft));
            if(!String.IsNullOrEmpty(card.definition))panel.Children.Add(U.T(card.definition,12.5,U.Soft));
            if(card.original){
                var block=U.T(card.example,14,U.Main,true);block.LineHeight=19;
                var sub=U.T(card.exampleTo,12.7,U.Soft);sub.LineHeight=18;
                panel.Children.Add(U.Gap(7));panel.Children.Add(block);panel.Children.Add(sub);
            }
            return U.B(panel,"192935",13,12,"2D434F");
        }

        FrameworkElement ReadingPage(){
            if(showEntry || study==null)return EntryPanel();
            var passages=U.Btn("选句",ChoosePassage,"",null,30,12.4);
            var manualEntry=U.Btn("输入一句",delegate{Entry(true);},"",null,30,12.5);
            var lookup=U.Btn("查词",LookupDialog,"active",null,30,12.6);
            lookup.IsEnabled=!Recording;
            passages.IsEnabled=!Recording && recent.Count+screenLines.Count>0;manualEntry.IsEnabled=!Recording;
            string source=study.Side==3?study.heard=="Would you mind speaking a little more slowly?"?"示例":"手动输入":
                screenLines.Contains(study)?"屏幕":"本次记录";
            var title=U.Line(studySource!=""?studySource:source,12.7,U.Mauve,true);
            var bar=U.Row(new UIElement[]{title,passages,null,manualEntry,null,lookup},0,59,6,82,6,66);
            var practice=new List<UIElement>();
            for(int i=0;i<3;i++){
                int target=i;
                var choose=U.Btn(targets[i],delegate{Target(target);},i==chosen?"active":"ghost",null,30,12.5);
                choose.IsEnabled=!Recording && (i==0 || i==1 && focusWord!="" || i==2 && card!=null && card.original);
                practice.Add(choose);
            }
            var which=U.B(U.Row(practice.ToArray()),"0B111A",10,3);
            string translation=chosen==1 && card!=null?card.meaning:chosen==2 && card!=null?card.exampleTo:Second;
            var mark=Bookmark(chosen==1,Prompt,translation,card!=null && chosen!=0?card.note:studyUse,A,B);
            if(chosen>0 && card==null)mark.IsEnabled=false;
            var row=U.Row(new UIElement[]{which,null,mark},0,8,89);
            var say=U.Btn("听"+targets[chosen],delegate{Say(Prompt,A);},"","play",38);
            var start=U.Btn(Recording?"结束跟读":"跟读"+targets[chosen],delegate{
                if(Recording)EndPractice(true);else BeginPractice();
            },Recording?"alert":"primary",Recording?"stop":"mic",38);
            var mine=U.Btn("听自己",delegate{
                var pcm=clip;
                if(pcm!=null)ListenBack(delegate{return new Wave(pcm,16000);},"回放本次跟读…");
            },"",null,38,12.6);
            say.IsEnabled=!Recording && Prompt.Length<=480;mine.IsEnabled=!Recording && clip!=null;
            var speed=SpeedButton();speed.Height=38;speed.IsEnabled=!Recording;
            var actions=U.Row(new UIElement[]{say,null,speed,null,start,null,mine},0,6,95,6,0,6,86);
            bool singleWord=dictionaryMode && focusWord==Sentence && card!=null && Tokens.Matches(Sentence).Count==1;
            var controls=U.Stack(PracticePair(),U.Gap(6),bar,U.Gap(8),singleWord?null:Words(),singleWord?null:U.Gap(9),
                CardPanel(),U.Gap(9),row,U.Gap(8),actions);
            if(Recording){
                recordingStatus=U.Line("正在跟读 · 0 秒",13,U.Accent,true);
                controls.Children.Add(U.Gap(9));controls.Children.Add(U.B(recordingStatus,"26353D",9,9));
            }else if(working || feedback!=""){
                controls.Children.Add(U.Gap(9));
                controls.Children.Add(U.B(U.T(working?"正在识别这次跟读…":feedback,12.8,U.Main),"243046",10,11));
            }
            controls.Children.Add(U.Gap(10));
            var options=U.B(U.Stack(SpeakOptions(false),U.Gap(6),Port("跟读麦克风",1)),U.Card,12,9);
            options.IsEnabled=!Recording;
            controls.Children.Add(options);
            controls.Children.Add(U.Gap(5));return controls;
        }
        void BeginPractice(){
            bool coaching=section==StudySection.Coach;
            if(Recording || closed || (!coaching && String.IsNullOrWhiteSpace(Prompt)))return;
            if(!coaching && Prompt.Length>180){Notice("句子较长，建议选词或输入一小段跟读",true);return;}
            if(!RequirePractice(A))return;
            StopSpeech();EraseRecording();feedback="";working=false;int id=++checkTicket;
            lock(recordingGate){take=new MemoryStream();}
            duration.Restart();
            practiceMic=new AudioTap(inputs[micPort].Id,true,delegate(byte[] b){
                lock(recordingGate){
                    if(take!=null && id==checkTicket && take.Length+b.Length<=16000*2*13)
                        take.Write(b,0,b.Length);
                }
            },delegate{Post(delegate{if(id==checkTicket && Recording)Notice(coaching?"麦克风已开启 · 说完点结束录音":"麦克风已开启 · 说完点结束跟读");});},
            message=>Post(delegate{if(id==checkTicket){EndPractice(false);Notice(message,true);}}));
            clock.Start();DrawPage();Notice("正在开启麦克风…");
        }
        void PracticeTick(){
            if(!Recording)return;
            double sec=duration.Elapsed.TotalSeconds;
            if(sec>=12){EndPractice(true);return;}
            if(recordingStatus!=null)recordingStatus.Text=(section==StudySection.Coach?"本地录音   ":"正在跟读   ")+sec.ToString("F1")+" / 12 秒    ·    Esc 取消";
        }
        async void EndPractice(bool evaluate){
            if(!Recording)return;
            var mic=practiceMic;practiceMic=null;mic.Dispose();duration.Stop();
            if(!Live)clock.Stop();
            int id=++checkTicket;
            lock(recordingGate){
                if(evaluate && take.Length>5700)clip=take.ToArray();
                var bytes=take.GetBuffer();Array.Clear(bytes,0,bytes.Length);
                take.Dispose();take=null;
            }
            if(closed)return;
            if(!evaluate || clip==null){
                Notice(evaluate?"录音太短，请再试一次":"已取消跟读",evaluate);
                DrawPage();return;
            }
            bool coaching=section==StudySection.Coach;
            byte[] submitted=clip;string phrase=coaching?"":Prompt,lang=A;
            working=true;DrawPage();Notice("麦克风已关闭 · 正在本地对照");
            try{
                var result=await Task.Run(delegate{return check.Practice(phrase,submitted,lang);});
                if(closed || id!=checkTicket || tab!=2)return;
                working=false;
                if(coaching){EraseRecording();CoachTranscript(result.heard);return;}
                if(String.IsNullOrWhiteSpace(result.heard))feedback="这次没听清，靠近麦克风再试一次。";
                else{
                    feedback="识别到  “"+result.heard+"”\n匹配 "+result.matched+" / "+result.count;
                    if(result.missed.Length>0)feedback+="    再练  "+String.Join(" · ",result.missed);
                    if(result.extra.Length>0)feedback+="    多读  "+String.Join(" · ",result.extra);
                }
                DrawPage();page.ScrollToEnd();Notice("结果基于识别到的文字，可回放对照发音");
            }catch{
                if(closed || id!=checkTicket)return;
                working=false;
                if(coaching){EraseRecording();DrawPage();Notice("本地识别失败，可直接输入英文练习内容",true);return;}
                DrawPage();Notice("这次跟读未能识别，录音可以回听",true);
            }
        }
    }
}
