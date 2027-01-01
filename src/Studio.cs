// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.Threading;
using System.Threading.Tasks;
using Forms=System.Windows.Forms;
using Box=System.Drawing.Rectangle;
using U=YiShi.StudioUI;

namespace YiShi {
    internal sealed partial class Studio:FloatWindow {
        internal const int W=528,H=672;
        const int MiniW=308,MiniH=48;
        readonly Options opt;
        readonly Grid root=new Grid();
        readonly Grid modal=new Grid();
        readonly TextBlock status=U.Line("",12,U.Soft);
        // The viewport owns the whole client area. Only scale down to fit a narrow window.
        readonly Grid view=new Grid{ClipToBounds=true};
        readonly List<AudioPort> outputs=CoreSound.Ports(false),inputs=CoreSound.Ports(true);
        readonly Captions strip=new Captions();
        readonly List<SpokenLine> recent=new List<SpokenLine>();
        readonly List<SpokenLine> screenLines=new List<SpokenLine>();
        readonly LocalEngine narrator=new LocalEngine{ReclaimIdle=true};
        readonly DispatcherTimer clock=new DispatcherTimer();
        Box screen,fullBounds,region,lastFull,lastMini;
        string from,to;
        int tab,mode,sourcePort,micPort;
        readonly int[] narrationOutputs=new int[3];
        int voicePort {get{return narrationOutputs[tab];}set{narrationOutputs[tab]=value;}}
        bool closed,small,hasWarning;
        readonly string[] tabNames={"影视字幕","通话翻译","点词跟读"};
        internal Action SaveOptions;
        internal Action Opening;
        Picker picker;
        ScrollViewer page;
        int playTicket;
        CancellationTokenSource playing;
        internal bool Live {get{return listening!=null || movie!=null;}}
        internal bool Recording {get{return practiceMic!=null;}}
        internal Studio(Options options):base(false,true,true,false){
            opt=options;Background=Ink.B("01000000");ConfigureFrame(opt.ToolFrame??(opt.ToolFrame=new SavedWindow()),Save);U.Configure(opt.ToolsTheme);
            archiveNext=opt.CallRemember && opt.CallSave;
            recordNext=opt.CallRemember && opt.CallAudio;
            micPort=RestorePort(inputs,opt.CallMicrophone);
            sourcePort=RestorePort(outputs,opt.CallPlayback);
            // Older builds allowed a cable to be selected for our own microphone.
            if(CoreSound.VirtualOutput(inputs[micPort]))micPort=0;
            if(CoreSound.VirtualOutput(outputs[sourcePort]))sourcePort=0;
            Title=I18n.T("一式 · 语言工具");
            status.Foreground=Ink.B(U.Soft);
            from=YiShi.Language.Find(opt.HearFrom)!=null?opt.HearFrom:opt.Source;
            to=YiShi.Language.Find(opt.HearTo)!=null?opt.HearTo:opt.Target;
            if(from==to)to=from=="zh"?"en":"zh";
            view.SizeChanged+=delegate{FitRoot();};
            view.IsVisibleChanged+=delegate{
                if(!view.IsVisible && rehearsal!=null)HideChoices();
            };
            view.Children.Add(root);Content=view;FontFamily=Ink.Cn;
            view.PreviewKeyDown+=delegate(object o,KeyEventArgs e){
                if(tab==2 && section==StudySection.ListeningRoom && modal.Visibility!=Visibility.Visible &&
                    e.Key==Key.V && Keyboard.Modifiers==ModifierKeys.Control && !(Keyboard.FocusedElement is TextBox)){
                    e.Handled=true;PasteLesson();return;
                }
                if(tab==0 && mode==2 && !Live && modal.Visibility!=Visibility.Visible && e.Key==Key.V &&
                    Keyboard.Modifiers==ModifierKeys.Control && !(Keyboard.FocusedElement is TextBox)){
                    e.Handled=true;PasteFilm();return;
                }
                if(e.Key==Key.Escape){e.Handled=true;EscapeStudio();}
            };
            clock.Interval=TimeSpan.FromMilliseconds(150);
            clock.Tick+=delegate{Tick();};
            Closed+=delegate{
                closed=true;visits.Clear();modalBack=null;EndCallPreview();if(clinic!=null)clinic.Detach();EndProbe();clock.Stop();StopCoach();
                if(Inline && Host!=null && PaletteFace.Tool(Host.Face.Pane))Host.Unmount();
                if(picker!=null){picker.Finished=null;picker.Close();picker=null;}
                StopLive(false);EndPractice(false);StopSpeech();
                ClearReading();strip.Close();narrator.Dispose();tutor.Dispose();check.Dispose();
                recent.Clear();screenLines.Clear();EraseRecording();
            };
        }
        void Post(Action a){
            if(!closed && !Dispatcher.HasShutdownStarted)Dispatcher.BeginInvoke(new Action(delegate{if(!closed)a();}));
        }
        internal void Open(int pageNumber,Box display,IEnumerable<SpokenLine> entries,Box wand){
            bool moved=screen!=display;
            if(moved && Live)StopLive(false);
            screen=display;
            var work=Forms.Screen.FromRectangle(display).WorkingArea;
            double scale=Math.Min(Win.Scale(Win.Center(work)),Math.Min((work.Width-8.0)/W,(work.Height-8.0)/H));
            int w=Win.Px(W*scale),h=StretchStudy.InitialHeight(Win.Px(H*scale),work.Height,scale);
            int x=wand.Left-w-9>work.Left?wand.Left-w-9:wand.Right+9;
            fullBounds=Win.Inside(new Box(x,Win.Center(wand).Y-h/2,w,h),work,4);
            if(moved){lastFull=lastMini=Box.Empty;region=Box.Empty;}
            if(!moved && tab==pageNumber && Showing &&
               (Recording || StudyBusy || modal.Visibility==Visibility.Visible || (tab==2 && showEntry))){
                if(Inline)Host.Activate();else Activate();return;
            }
            if(entries!=null && !StudyBusy){
                var pulled=entries.Take(130).ToList();
                if(pulled.Count>0){
                    screenLines.Clear();screenLines.AddRange(pulled);
                    if(!showEntry && !Recording){study=null;card=null;studyTicket++;}
                }
            }
            if(tab!=pageNumber || !Showing || (pageNumber==2 && study==null))Switch(pageNumber);
            else Compact(false);
            if(Inline)Host.Activate();else Activate();
        }
        void Save(){if(SaveOptions!=null)SaveOptions();}
        void Switch(int n){
            if(tab!=n){
                Remember();
                if(exporting!=null)exporting.Cancel();
                PauseFilm();StopCoach();StopLive(false);StopSpeech();ClearReading();EndPractice(false);
                visible[0]=visible[1]=latest=null;
                EraseRecording();feedback="";studyTicket++;checkTicket++;working=false;
            }
            tab=n;small=false;
            if(n==2 && study==null)ChooseFirst();
            Compact(false);
            Notice(n==0?"仅在开始后读取选定的声音或字幕区域":n==1?"请先取得通话双方同意，再开启麦克风":"点词查看用法，点跟读才会打开麦克风");
        }
        void Place(){
#if DEV
            if(CoreSound.OfflineDemo)return;
#endif
            if(Inline){RestoreInline();return;}
            if(Host!=null && PaletteFace.Tool(Host.Face.Pane)){Host.Unmount();Host.Face.Page="";}
            view.Margin=new Thickness(0);view.Width=view.Height=Double.NaN;
            if(Content==null)Content=view;
            var work=Forms.Screen.FromRectangle(screen).WorkingArea;
            double k=Win.Scale(Win.Center(work));
            Box target;
            if(small){
                int w=Win.Px(MiniW*k),h=Win.Px(MiniH*k);
                target=!lastMini.IsEmpty?lastMini:new Box(work.Right-w-24,work.Top+24,w,h);
            }else target=lastFull.IsEmpty?fullBounds:lastFull;
            ShowFrame(Win.Inside(target,work,3),small);
        }
        void Compact(bool compact){
            if(compact){RememberFrame();PauseFilm();}
            small=compact;DrawPage();Place();if(Live)Redisplay();
        }
        void Drag(UIElement handle){
            if(FullFrame || Inline || Mouse.LeftButton!=MouseButtonState.Pressed)return;
            try{
                DragMove();
                var work=Forms.Screen.FromRectangle(screen).WorkingArea;
                var b=Win.Inside(Bounds,work,1);Locate(b,true);
                if(small)lastMini=b;else{lastFull=b;RememberFrame();}
            }catch(InvalidOperationException){}
        }
        void Notice(string s,bool problem=false){
            hasWarning=problem;status.Text=s;status.ToolTip=s;status.Foreground=Ink.B(problem?U.Warn:U.Soft);
        }
        void HideChoices(){
            modalBack=null;
            EndCallPreview();
            if(clinic!=null){clinic.Detach();clinic=null;}
            if(micPage!=null){micPage.Detach();micPage=null;}
            EndProbe();callHistoryRefresh=null;
            dialogTicket++;modal.Children.Clear();modal.Visibility=Visibility.Collapsed;
            if(root.Children.Count>1)root.Children[0].IsEnabled=true;
        }
        void Choose(string title,IList<string> choices,int selected,Action<int> set){
            HideChoices();
            var items=new StackPanel();
            for(int i=0;i<choices.Count;i++){
                int index=i;
                var b=U.Btn("",delegate{HideChoices();set(index);},i==selected?"active":"ghost",null,40);
                b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
                var label=U.Line(choices[i],13.2,i==selected?U.Accent:U.Main,i==selected);
                label.Margin=new Thickness(8,0,3,0);
                b.Content=U.Row(new UIElement[]{label,i==selected?U.Icon("check",U.Accent):null},0,27);
                b.ToolTip=choices[i];b.Margin=new Thickness(0,1,3,1);items.Children.Add(b);
            }
            var top=U.Row(new UIElement[]{U.Line(title,16,U.Main,true),U.Btn("",HideChoices,"ghost","close",32)},0,32);
            var scroll=U.Scroll(items);scroll.MaxHeight=414;
            Dialog(U.Stack(top,U.Gap(12),scroll),HideChoices,448);
            scroll.ScrollToVerticalOffset(Math.Max(0,selected-4)*42);
        }
        void LanguageList(bool first){
            var values=YiShi.Language.All.Select(l=>l.Name+(l.Name==l.Local?"":"    "+l.Local)).ToList();
            Choose(first?(tab==1?"对方使用的语言":"原文语言"):(tab==1?"我使用的语言":"译文语言"),
                values,Array.FindIndex(YiShi.Language.All,l=>l.Code==(first?from:to)),delegate(int i){
                    string a=YiShi.Language.All[i].Code;
                    if(first)SetPair(a,to==a?from:to);else SetPair(from==a?to:from,a);
                });
        }
        void SetPair(string a,string b){
            if(a==from && b==to)return;
            if(tab==0 && mode==2){
                PauseFilm();
                if(subtitles!=null && subtitles.Count>0)fileState="当前字幕 "+subtitleLanguage+" · 修改语言后请重新预译";
            }
            StopSpeech();from=a;to=b;
            opt.HearFrom=a;opt.HearTo=b;Save();
            visible[0]=visible[1]=null;latest=null;
            if(tab==2){card=null;studyTicket++;feedback="";}
            DrawPage();Notice("已切换为 "+YiShi.Language.Label(a)+" → "+YiShi.Language.Label(b));
        }
        FrameworkElement Pair(){
            string a=tab==1?"对方说":"原文",b=tab==1?"我说":"译文";
            var first=U.Select(a+"    "+YiShi.Language.Label(from),delegate{LanguageList(true);});
            var last=U.Select(b+"    "+YiShi.Language.Label(to),delegate{LanguageList(false);});
            var flip=U.Btn("",delegate{SetPair(to,from);},"ghost","swap",36);flip.ToolTip=I18n.T("交换语言");
            var row=U.Row(new UIElement[]{first,flip,last},0,43,0);
            row.IsEnabled=!Live && !Recording;
            return U.B(row,U.Card,12,6);
        }
        void Devices(int which){
            if(choosingInput && which<2){Notice("正在接入通话，请稍后再更换设备。");return;}
            var list=which==1?inputs:outputs;
            // Refresh without changing any active endpoint. If a device
            // vanishes, keep its binding unavailable until manually replaced.
            var available=CoreSound.Ports(which==1);
            foreach(var port in available){
                int i=list.FindIndex(x=>x.Id==port.Id);if(i<0)list.Add(port);else list[i]=port;
            }
            string[] titles={"播放影片或通话声音的设备","我的麦克风","朗读输出设备"};
            int selected=which==0?sourcePort:which==1?micPort:voicePort;
            Choose(titles[which],list.Select(x=>x.Name+(available.Any(p=>p.Id==x.Id)?"":"  ·  已断开")).ToList(),selected,delegate(int idx){
                if(!available.Any(p=>p.Id==list[idx].Id)){Notice("该设备已断开，请选择其他设备",true);return;}
                if(which<2&&CoreSound.VirtualOutput(list[idx])){
                    Notice(which==1?"这里选真实麦克风。要把译声送给对方，请点「实时通话翻译」。":"这里选你听对方的耳机或扬声器。",true);return;
                }
                if(which==2&&CoreSound.VirtualOutput(list[idx])){Notice("本地朗读请选择耳机或扬声器",true);return;}
                if(which==0)sourcePort=idx;else if(which==1){previousCallMic=-1;micPort=idx;}else{StopSpeech();voicePort=idx;}
                if(which<2){
                    if(which==0)opt.CallPlayback=list[idx].Id;else opt.CallMicrophone=list[idx].Id;
                    Save();
                }
                if(which<2 && listening!=null && selected!=idx){
                    Disarm(false);StopSpeech();listening.Rebind(which,list[idx].Id);
                }
                DrawPage();
                Notice(which==2?"只改变此页的手动朗读输出，系统默认设备不变":listening!=null?"正在使用所选设备":"开始后使用所选设备");
            });
        }
        FrameworkElement Port(string name,int which){
            string value=PortLabel(which);
            var b=U.Select(value,delegate{Devices(which);});b.Height=32;b.IsEnabled=which==2 || !Recording;
            if(which<2)deviceMenus[which]=b;
            return U.Row(new UIElement[]{U.Line(name,12.6,U.Soft),b},91,0);
        }
        FrameworkElement SpeakOptions(bool rate=true){
            var option=U.Btn(opt.HearVoice==0?"女声":"男声",delegate{StopSpeech();if(tab==1){if(opt.CallVoice<0)opt.CallVoice=opt.HearVoice;if(opt.CallOther<0)opt.CallOther=opt.HearVoice;}opt.HearVoice=1-opt.HearVoice;Save();DrawPage();},"",null,32,12.7);
            bool chinese=YiShi.Language.Chinese(tab==2?A:to);
            if(!rate && tab==2 && section==StudySection.Reader && IsDialogue(readingLesson)){
                if(chinese)option=PickCast(readingLesson);
                else if(A=="en")option=ScriptButton(StudyCast.Scene(readingLesson.SceneIndex),(readingLesson.SceneIndex&1)!=0,true,true);
                else option=U.Btn(CastLabel(readingLesson,A,dialogueSwap),delegate{StopSpeech();dialogueSwap=!dialogueSwap;DrawPage();},"",null,32);
            }
            else if(chinese)option=PickReadingVoice();
            else if((tab==2?A:to)=="en")option=PickEnglishVoice();
            var speed=rate?SpeedButton():null;
            var port=U.Select(route!=null?"专线 · "+route.Send.Name:CoreSound.LabelLocal(outputs[voicePort].Id),delegate{Devices(2);});port.Height=32;
            port.IsEnabled=route==null;
            var terms=U.Btn("语音包",delegate{
                if(ResourceStore.Has("poly"))ModelTerms(null,null);
                else if(ResourcesNeeded!=null)ResourcesNeeded(null);
            },"ghost",null,32,12.1);
            terms.ToolTip=I18n.T("下载或管理本机 AI 语音，查看额外语音许可");
            terms.IsEnabled=route==null;
            if(!rate)return U.Row(new UIElement[]{terms,option,null,port},66,73,9,0);
            return U.Row(new UIElement[]{terms,option,null,speed,null,port},66,73,6,95,7,0);
        }
        void FitRoot(){
            double w=view.ActualWidth;
            double k=w>0 ? Math.Min(1.0,w/(small?MiniW:W)) : 1.0;
            var scale=root.LayoutTransform as ScaleTransform;
            if(k==1){if(scale!=null)root.LayoutTransform=Transform.Identity;}
            else if(scale==null || Math.Abs(scale.ScaleX-k)>.00001)
                root.LayoutTransform=new ScaleTransform(k,k);
        }
        UIElement Head(){
            var emblem=new StudioMark{Width=25,Height=25};
            var left=U.Row(new UIElement[]{emblem,U.Line(Inline?"语言工具":"一式",Inline?16:19,U.Main,true)},32,0);
            left.Cursor=Cursors.SizeAll;left.Background=Brushes.Transparent;left.MouseLeftButtonDown+=delegate{Drag(left);};
            var mini=U.Btn("",delegate{Compact(true);},"ghost","mini",32);mini.ToolTip=I18n.T("收成控制条");mini.Visibility=Live?Visibility.Visible:Visibility.Hidden;
            var close=U.Btn("",Close,"ghost","close",32);close.ToolTip=I18n.T("关闭并停止");
            bool canBack=Inline||visits.Count>0||tab==1&&moreSound||tab==2&&showEntry;
            var settings=U.Btn(canBack?"返回":"设置",delegate{if(canBack)GoBack();else if(Settings!=null)Settings();},"ghost","back",32,12.5);
            settings.ToolTip=canBack?I18n.T("返回上一页"):"打开一式设置，保留当前浮窗";
            var detach=U.Btn(Inline?"浮窗":"嵌回",ChangeHost,"",null,32,12.8);
            detach.ToolTip=Inline?"在独立浮窗继续使用，记住此选择":"回到一式主窗口，记住此选择";
            return U.Row(new UIElement[]{left,settings,null,detach,null,mini,FrameButtons(),close},0,63,6,56,6,30,64,31);
        }
        internal Action Settings,ThemeChanged;
        static readonly string[] ThemeNames={"明亮","深色","跟随系统"};
        static readonly string[] ThemeValues={"light","dark","system"};
        int ThemeIndex(){return Math.Max(0,Array.IndexOf(ThemeValues,opt.ToolsTheme));}
        internal void RefreshTheme(){
            if(closed)return;
            U.Configure(opt.ToolsTheme);
            bool bad=hasWarning;
            double old=page==null?0:page.VerticalOffset;
            DrawPage();Notice(status.Text,bad);if(page!=null)page.ScrollToVerticalOffset(old);
        }
        internal sealed class StudioMark:FrameworkElement{
            protected override void OnRender(DrawingContext d){Emblem.Draw(d,12.5,12.5,24);}
        }
        UIElement Tabs(){
            var group=new List<UIElement>();
            for(int i=0;i<3;i++){
                int n=i;
                var bt=U.Btn(tabNames[i],delegate{if(n!=tab)Switch(n);},tab==i?"active":"ghost",new[]{"film","call","study"}[i],39,13.5);
                group.Add(bt);
            }
            return U.B(U.Row(group.ToArray()),"0C111C",12,4);
        }
        void DrawPage(){
            if(closed)return;
            HideChoices();root.Children.Clear();
            FitRoot();
            if(small){root.Children.Add(MiniBar());return;}
            var shell=new Grid();
            shell.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            shell.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
            shell.RowDefinitions.Add(new RowDefinition{Height=GridLength.Auto});
            shell.Children.Add(U.Stack(Head(),U.Gap(14),Tabs(),U.Gap(15)));
            var content=tab==0?FilmPage():tab==1?CallPage():StudyPage();
            page=U.Scroll(content);
            var fit=content as StretchStudy;
            if(fit!=null)fit.Attach(page,tab==1?fit.CallMinimum(W-62):section==StudySection.ListeningRoom?(shelf==3?385:348):335);
            Grid.SetRow(page,1);shell.Children.Add(page);
            if(status.Parent is Panel)((Panel)status.Parent).Children.Remove(status);
            var dot=U.B(null,Live||Recording?U.Accent:"6B83A1",4,0);dot.Width=dot.Height=7;
            var stop=U.Btn("停止朗读",StopSpeech,"ghost",null,30,11.8);stop.Visibility=playing!=null?Visibility.Visible:Visibility.Collapsed;
            speechStop=stop;
            var bottom=U.Row(new UIElement[]{dot,null,status,stop},9,7,0,-1);
            bottom.Margin=new Thickness(2,10,0,0);bottom.MinHeight=28;Grid.SetRow(bottom,2);
            shell.Children.Add(bottom);
            var frame=U.B(shell,U.Paper,20,0,U.BorderInk);
            frame.Padding=new Thickness(20,Inline?9:15,20,10);root.Children.Add(frame);
            root.Children.Add(modal);hasPage=true;
        }
        Button speechStop;
        void Tick(){UpdateMeters();PracticeTick();CallTick();}
#if DEV
        internal FrameworkElement Proof {get{return root;}}
        internal void ProofCaption(SpokenLine item){
            tab=1;visible[item.Side]=item;recent.Add(item);DrawPage();
        }
        internal void ProofPage(int n){tab=n;DrawPage();}
#endif
    }
}
