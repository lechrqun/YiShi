// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;
using System.Threading;
using System.Threading.Tasks;
using Box=System.Drawing.Rectangle;
using U=YiShi.StudioUI;

namespace YiShi {
    internal sealed partial class Studio {
        Listening listening;MovieText movie;
        readonly ScrollViewer[] tileScroll=new ScrollViewer[2];
        readonly SpokenLine[] visible=new SpokenLine[2];
        readonly TextBlock[] sourceLines=new TextBlock[2],targetLines=new TextBlock[2];
        readonly Button[] speak=new Button[2],learn=new Button[2],revise=new Button[2];
        readonly Border[] bars=new Border[2];
        readonly int[] power=new int[2];
        SpokenLine latest;
        TextBlock miniLabel;
        Button miniRead;
        int sessionID,echoTicket;
        volatile int captureEpoch;
        FrameworkElement MiniBar(){
            var surface=U.B(null,U.Paper,13,5,U.BorderInk);
            var move=U.Flow(U.Icon("listen",U.Accent),U.Gap(0));
            miniLabel=U.Line(tab==0?"影视字幕":"通话翻译",12.4,U.Main,true);
            miniLabel.Margin=new Thickness(7,0,0,0);move.Children.Add(miniLabel);
            move.Cursor=Cursors.SizeAll;move.Background=Brushes.Transparent;
            move.MouseLeftButtonDown+=delegate{Drag(move);};
            var open=U.Btn("展开",delegate{Compact(false);},"ghost","open",30,12);
            var position=U.Btn(opt.HearAnchor==2?"下移":"上移",delegate{
                opt.HearAnchor=opt.HearAnchor==2?0:2;Save();DrawPage();Redisplay();
            },"",null,30,11.7);
            var stop=U.Btn("停止",delegate{UserStop(true);},"alert",null,30,12);
            if(tab==0 && mode==2){
                miniLabel.Text="预译中";miniLabel.ToolTip=fileState;
                surface.Child=U.Row(new UIElement[]{null,move,open,null,stop},5,0,68,6,59);
                return surface;
            }
            miniRead=null;
            if(tab==1){
                miniRead=U.Btn("读译文",delegate{
                    if(copyMySpeech){StopCopySpeech();return;}
                    if(route!=null){UserStop(false);return;}
                    if(playing!=null){StopSpeech();UpdateMini();return;}
                    var item=visible[1];
                    if(item==null || item.partial || String.IsNullOrWhiteSpace(item.translated))return;
                    if(Wave.Extra(item.To) && opt.VoiceAgreement!=Wave.Policy)Compact(false);
                    Say(item.translated,item.To);UpdateMini();
                },"",null,30,11.8);
                UpdateMini();
            }
            surface.Child=U.Row(new UIElement[]{null,move,open,null,miniRead??position,null,stop},5,0,64,4,tab==1?64:54,5,54);
            return surface;
        }
        void UpdateMini(){
            if(!small || tab!=1 || miniRead==null)return;
            if(copyMySpeech){miniRead.Content="停复制";miniRead.ToolTip=I18n.T("停止自动复制");miniRead.IsEnabled=true;return;}
            if(route!=null){
                miniRead.Content="停发送";miniRead.ToolTip=I18n.T("立即关闭自动发送，继续本机字幕");miniRead.IsEnabled=true;return;
            }
            var self=visible[1];bool running=playing!=null;
            bool ready=self!=null && !self.partial && !String.IsNullOrWhiteSpace(self.translated);
            miniRead.Content=running?"停播":"读译文";
            miniRead.ToolTip=running?"停止朗读":ready?"朗读我的上一句    "+self.translated:"等你说完再点朗读";
            miniRead.IsEnabled=running || ready;
        }
        void UpdateMeters(){
            UpdateMini();
            for(int i=0;i<2;i++){
                if(bars[i]!=null)bars[i].Width=1+.62*power[i];
                power[i]=(int)(power[i]*.71);
            }
            if(small && miniLabel!=null){
                miniLabel.Text=routeWarning!=""?"请先静音":appLease!=null?leaseNote:route!=null?"自动发送":copyMySpeech?"自动复制":playing!=null?"朗读中":tab==1?(currentCall!=null && currentCall.Recording?"● 录音中":"通话翻译"):mode==1?"画面字幕":"听电脑声音";
                bool saving=tab==1 && currentCall!=null && currentCall.Recording;
                if(saving && !miniLabel.Text.Contains("录音"))miniLabel.Text="● 录音中";
                miniLabel.Foreground=Ink.B(routeWarning!="" || saving?U.Warn:power.Max()>4 || route!=null?U.Accent:U.Main);
                miniLabel.ToolTip=routeWarning!=""?routeWarning:status.Text;
            }
        }
        FrameworkElement HistoryButton(){
            var history=U.Btn("本次记录",History,"ghost","history",30,12);history.IsEnabled=recent.Count>0;
            historyAction=history;return history;
        }
        Button historyAction;
        void History(){
            if(tab==1){CallHistory();return;}
            if(recent.Count==0)return;
            HideChoices();
            var rows=new StackPanel();
            foreach(var entry in recent.AsEnumerable().Reverse()){
                var item=entry;
                var title=U.RawLine(I18n.T(item.Side==2?"字幕":item.Side==1?"我":"对方")+"   "+item.heard,13,U.Main,true);
                var pair=U.Stack(title,U.Gap(4),U.RawLine(item.translated,12.5,U.Soft));
                var learnNow=U.Btn("学这句",delegate{HideChoices();StudyLine(item);},"",null,32,12);
                var edit=U.Btn("校对",delegate{Correct(item);},"ghost",null,32,12);
                var row=U.Row(new UIElement[]{pair,edit,null,learnNow},0,56,4,68);
                row.ToolTip=item.heard+"\n"+item.translated;
                rows.Children.Add(U.B(row,U.Card,9,9));rows.Children.Add(U.Gap(6));
            }
            var list=U.Scroll(rows);list.MaxHeight=420;
            var head=U.Row(new UIElement[]{U.Line("本次记录",17,U.Main,true),U.Btn("",HideChoices,"ghost","close",32)},0,32);
            Dialog(U.Stack(head,U.Gap(12),list,U.Gap(8),U.T("关闭面板后清除记录。点“学这句”将停止实时翻译。",12.4,U.Soft)),HideChoices,472);
        }
        void StudyLine(SpokenLine line){
            if(line==null || line.partial || String.IsNullOrWhiteSpace(line.heard))return;
            StopLive(false);StopSpeech();EndPractice(false);
            LoadStudy(line);Switch(2);
        }
        void ShowCaption(SpokenLine line){
            if(!Live)return;
            if(String.IsNullOrWhiteSpace(line.heard)){
                int slot=line.Side==1?1:0;
                if(line.Side==2 || visible[slot]!=null && visible[slot].partial){
                    visible[slot]=null;
                    if(latest!=null && latest.Side==line.Side){latest=null;strip.Clear();}
                    UpdateTile(slot);
                }
                return;
            }
            int n=line.Side==1?1:0;
            var raw=line;
            if(tab==1 && line.Group!=null)line=line.Group;
            visible[n]=latest=line;
            if(!line.partial){
                if(tab!=1 && (recent.Count==0 || recent[recent.Count-1].heard!=line.heard || recent[recent.Count-1].Side!=line.Side))
                    recent.Add(line);
                while(recent.Count>80)recent.RemoveAt(0);
                if(historyAction!=null)historyAction.IsEnabled=true;
            }
            UpdateTile(n);Redisplay();
            Submit(raw);
        }
        void Redisplay(){
            if(!Live || latest==null)return;
            if(tab==0 || small)strip.Set(latest,opt.HearDual,opt.HearSize,opt.HearAnchor,tab==0);
            else strip.Clear();
        }
        Button Option(string title,Action change){
            return U.Btn(title,delegate{change();Save();DrawPage();Redisplay();},"",null,34,12.6);
        }
        FrameworkElement FilmPage(){
            var auto=U.Btn("电脑声音",delegate{PickMode(0);},mode==0?"active":"muted","listen",40,13.6);
            var ocr=U.Btn("画面字幕",delegate{PickMode(1);},mode==1?"active":"muted","area",40,13.6);
            var file=U.Btn("本地预译",delegate{PickMode(2);},mode==2?"active":"muted","film",40,13.6);
            auto.IsEnabled=ocr.IsEnabled=file.IsEnabled=!Live;
            var choice=U.Row(new UIElement[]{auto,null,ocr,null,file,null,FilmHistoryButton()},0,5,0,5,0,4,98);
            if(mode==2)return FilePage(choice);
            var pick=U.Btn(region.IsEmpty?"框选字幕带":"重新框选",Pick,"", "area",32,12);pick.IsEnabled=!Live;
            var bounds=U.Row(new UIElement[]{U.Line(region.IsEmpty?"只圈住一到两行字幕":region.Width+" × "+region.Height+" 像素",12.4,U.Soft),pick},0,141);
            var info=U.T(mode==0?"直播和网页只能边听边译。浅色预览会修正，上一句译文短暂保留。也会听到同一设备的其他应用。":
                "电影已有字幕时，只读框内文字。受保护的画面可能无法读取。",12.6,U.Soft);
            info.LineHeight=19;
            var input=U.B(U.Stack(choice,U.Gap(10),mode==0?Port("声音来源",0):bounds,U.Gap(8),info),U.Card,13,13);
            var format=Option(opt.HearDual?"双语字幕":"只看译文",delegate{opt.FilmFormatChosen=true;opt.HearDual=!opt.HearDual;});
            var anchor=Option("位置 · "+new[]{"下方","偏下","上方"}[opt.HearAnchor],delegate{opt.HearAnchor=(opt.HearAnchor+1)%3;});
            var font=Option("字号 · "+new[]{"小","中","大"}[opt.HearSize],delegate{opt.HearSize=(opt.HearSize+1)%3;});
            var settings=U.Row(new UIElement[]{format,null,anchor,null,font},0,7,0,7,0);
            var start=StartButton();
            var row=U.Row(new UIElement[]{U.Line("字幕预览",12.5,U.Soft),YiShi.Language.Chinese(to) && ResourceStore.Has("voice-zh-plus")?PickReadingVoice():to=="en"?PickEnglishVoice():
                U.Btn(opt.HearVoice==0?"女声":"男声",delegate{StopSpeech();opt.HearVoice=1-opt.HearVoice;Save();DrawPage();},"",null,31,12.5),
                null,SpeedButton(),null,HistoryButton()},0,78,6,90,8,113);
            var tile=Tile(0,true);
            return U.Stack(Pair(),U.Gap(10),input,U.Gap(10),settings,U.Gap(10),start,U.Gap(8),row,U.Gap(4),tile);
        }
        string mediaFile="",fileState="",subtitleLanguage="";
        List<SpokenLine> subtitles;
        TextBlock fileStage;
        internal Action<bool> Theater;
        FilmDeck filmDeck;
        void ReleaseFilm(){
            if(exporting!=null)exporting.Cancel();
            if(filmDeck!=null){filmDeck.Dispose();filmDeck=null;}
            currentHistory=null;
        }
        void PauseFilm(){
            if(filmDeck!=null)filmDeck.Leave();
        }
        void PickMode(int value){
            if(mode==value)return;
            Remember();
            if(mode!=value && mode==2){PauseFilm();if(exporting!=null)exporting.Cancel();}
            mode=value;DrawPage();
        }
        FrameworkElement FilePage(UIElement choice){
            if(exportingText && Live)return ExportProgress();
            if(WaitingTrack!=null){
                var file=U.Line(System.IO.Path.GetFileName(WaitingTrack),14,U.Main,true);file.ToolTip=WaitingTrack;
                var next=U.Btn("选择对应视频",ChooseMedia,"primary","film",40);
                var clear=U.Btn("移除字幕",delegate{WaitingTrack=null;DrawPage();Notice("已取消配对");},"",null,40);
                var pending=U.B(U.Stack(U.Line("已收到字幕",17,U.Main,true),U.Gap(10),file,U.Gap(10),
                    U.T("接着拖入视频或粘贴文件。将优先使用这份字幕，无需重新预译。",13,U.Soft),U.Gap(14),
                    U.Row(new UIElement[]{next,null,clear},0,8,107)),U.Card,14,16);
                BindMedia(pending);
                return U.Stack(choice,U.Gap(12),pending);
            }
            bool selected=mediaFile!="";
            var pick=U.Btn(selected?"更换":"选择文件",ChooseMedia,"",null,33,12.5);
            pick.IsEnabled=!Live;
            var paste=U.Btn(selected?"粘贴":"粘贴文件",PasteFilm,"active",null,33,12.5);
            paste.IsEnabled=pick.IsEnabled=!Live&&exporting==null;
            var caption=U.Line(selected?System.IO.Path.GetFileName(mediaFile):"本机影片或录音",13,U.Main,true);
            caption.ToolTip=mediaFile;
            var run=U.Btn(Live?"取消预译":!selected?"选文件并预译":subtitles==null||subtitles.Count==0?"开始预译":"重新预译",delegate{
                if(Live){StopLive(true);return;}
                if(mediaFile==""){ChooseMedia();if(loadingFailed || subtitles!=null && subtitles.Count>0)return;}
                if(mediaFile!="" && !closed && tab==0 && mode==2)StartLive();
            },Live?"alert":"primary",Live?"stop":"film",selected?33:40,selected?12.8:13.8);
            run.IsEnabled=exporting==null;
            if(!selected){
                var help=U.T("打开原片会自动匹配同名 .yisub、SRT、VTT，也可以先拖字幕再拖视频，或一起拖入。已配好的字幕不需要翻译模型。",12.9,U.Soft);
                help.LineHeight=20;
                var input=U.B(U.Stack(choice,U.Gap(16),U.Row(new UIElement[]{caption,null,paste,null,pick},0,6,88,6,92),U.Gap(10),help),U.Card,13,13);
                BindMedia(input);
                FrameworkElement actions=run;
                if(parkedFilm!=null){
                    var resume=U.Btn("继续上次",ResumeParked,"active",null,40);
                    resume.ToolTip=System.IO.Path.GetFileName(parkedFilm.Path);
                    actions=U.Row(new UIElement[]{run,null,resume},0,10,120);
                }
                return U.Stack(Pair(),U.Gap(9),input,U.Gap(10),actions,U.Gap(14),
                    U.B(U.Stack(U.Line("边译边看",14.4,U.Main,true),U.Gap(7),
                    U.T("没有字幕时，选择原文与译文语言并开始预译。可直接观看、点句跳转、放大全屏，也可分享一式字幕或另存视频。",12.8,U.Soft)),U.Card,12,12));
            }
            if(filmDeck==null){
                filmDeck=new FilmDeck(mediaFile,opt,Save,Notice){Theater=Theater};
                filmDeck.Reset(Live,subtitles);TrackHistory(true);
            }
            var back=U.Btn("返回",GoBack,"ghost",null,33,12.6);back.IsEnabled=!Live;
            var header=U.Row(new UIElement[]{back,caption,FilmHistoryButton(true),null,paste,null,pick,null,run},46,0,68,4,47,4,47,4,103);
            var save=U.Btn(exporting!=null?"取消导出":"导出与分享",delegate{
                if(exporting!=null)exporting.Cancel();else ShareSubtitles();
            },exporting==null?"active":"alert",null,29,12.4);
            save.IsEnabled=subtitles!=null && subtitles.Count>0 && !Live;
            LocalInput.FileTarget(save,ShareSubtitles,s=>Notice(s,true));
            var read=U.Btn("载入字幕",ChooseTrack,"",null,29,12.4);read.IsEnabled=!Live&&exporting==null;
            read.ToolTip=I18n.T("选择一式字幕、SRT 或 VTT。也可拖入或按 Ctrl + V。");
            fileStage=U.Line(fileState==""?"待预译  ·  也可先播放原片":fileState,12.4,U.Soft,true);
            fileStage.ToolTip=subtitleLanguage;
            var locate=U.Btn("定位",RevealFilm,"ghost",null,29,12.4);
            locate.Visibility=savedPath==""?Visibility.Collapsed:Visibility.Visible;
            if(savedPath!="")locate.ToolTip=savedPath;
            var audioHelp=U.Btn("声音排查",InspectSound,"ghost",null,29,12.3);
            audioHelp.ToolTip=I18n.T("暂停视频，检查播放设备");
            var progress=U.Row(new UIElement[]{fileStage,locate,audioHelp,read,null,save},0,savedPath==""?0:46,78,79,6,95);
            var surface=filmDeck.Inline();BindMedia(surface);
            var card=U.Stack(header,U.Gap(6),Pair(),U.Gap(6),progress,U.Gap(6),surface);
            BindMedia(header);BindMedia(read);
            return card;
        }
        void ChooseMedia(){
            if(Live || closed || exporting!=null)return;
            var picker=new Microsoft.Win32.OpenFileDialog{Title=I18n.T("选择影片或录音，也可同时选中字幕"),
                Filter="本地音视频或字幕|*.mp4;*.m4v;*.mov;*.mkv;*.wmv;*.m4a;*.mp3;*.wav;*.wma;*.yisub;*.srt;*.vtt",CheckFileExists=true,Multiselect=true};
            try{
                if(picker.ShowDialog(Inline?(Window)Host:this)!=true || closed)return;
                if(picker.FileNames.Length>1){
                    var obj=new DataObject(DataFormats.FileDrop,picker.FileNames);
                    if(!ReceivePair(obj))Notice("请选择一部影片和一份对应字幕。",true);
                }else UseMedia(picker.FileName);
            }catch{Notice("无法打开此文件，请检查访问权限",true);}
        }
        void PrepareFile(int id){
            exportMs=0;
            if(filmDeck!=null){filmDeck.Pause();filmDeck.Bookmark=null;}
            currentHistory=null;
            string inputMovie=mediaFile,inputFrom=from,inputTo=to;
            if(exportingText&&filmDeck==null)filmDeck=new FilmDeck(mediaFile,opt,Save,Notice){Theater=Theater};
            fileState="正在读取音轨和离线模型…";subtitles=new List<SpokenLine>();
            if(filmDeck!=null)filmDeck.Reset(true,null);
            subtitleLanguage=YiShi.Language.Label(from)+" → "+YiShi.Language.Label(to);
            movie=new MovieText(Box.Empty,from,to){Enhanced=opt.BetterFilm&&FilmHearing.Ready};
            movie.Error=message=>Post(delegate{
                if(id!=sessionID)return;StopLive(true);fileState=message;DrawPage();Notice(message,true);
            });
            movie.BeginFile(mediaFile,(ms,count)=>Post(delegate{
                if(id!=sessionID)return;
                fileState=(movie.Enhanced?"增强 ":"")+movie.ComputeLabel+" · "+FilmFile.Clock(ms).Substring(0,8)+" · "+count+" 条";
                if(fileStage!=null)fileStage.Text=fileState;
                if(filmDeck!=null)filmDeck.Progress(ms);
                if(exportingText)RefreshExportProgress(ms);
                if(small && miniLabel!=null){miniLabel.Text="预译 "+FilmFile.Clock(ms).Substring(0,8);miniLabel.ToolTip=fileState;}
            }),lines=>Post(delegate{
                if(id!=sessionID)return;
                if(filmDeck!=null)filmDeck.Finish(false);
                bool saving=exportingText;exportingText=false;
                EndLive(false,true);subtitles=lines.OrderBy(x=>x.startMs).ToList();
                fileState="预译完成  ·  "+lines.Count+" 条  ·  "+subtitleLanguage;
                bool missed=false;
                if(opt.RememberFilms && subtitles.Count>0){
                    try{
                        currentHistory=FilmHistory.Store(inputMovie,inputFrom,inputTo,subtitles);
                        TrackHistory(false);fileState="已保存至历史 · "+lines.Count+" 条";
                    }catch{missed=true;fileState="未存入历史 · 请导出字幕";}
                }
                if(small)Compact(false);else DrawPage();
                if(lines.Count==0)Notice("没有识别到可翻译的语音",true);
                else if(saving)ExportTranslatedText();
                else if(missed)Notice("本机历史写入失败，请导出字幕并检查存储空间。",true);
                else Notice("点播放直接观看，或点下方字幕跳到对应位置");
            }),line=>Post(delegate{
                if(id!=sessionID || subtitles==null)return;
                subtitles.Add(line);if(filmDeck!=null)filmDeck.Add(line);
            }));
            DrawPage();Notice(exportingText?"只翻译音轨，完成后选择字幕格式":"可边译边看，播放赶上进度时会等待下一句");
        }
        Button StartButton(){
            bool movieTab=tab==0,choose=movieTab && mode==1 && region.IsEmpty;
            string label=Live?"停止翻译":movieTab?choose?"框选并开始":"开始字幕":recordNext?"字幕并录音":"只看双语字幕";
            var start=U.Btn(label,delegate{
                if(Live)UserStop(true);
                else if(choose)SelectRegion(true);
                else StartLive();
            },Live?"alert":movieTab?"primary":"active",Live?"stop":movieTab?"film":null,42,!movieTab?13:14);
            if(!movieTab&&!Live)start.ToolTip=I18n.T("只显示字幕，不向通话应用发送译声。");
            return start;
        }
        FrameworkElement Tile(int index,bool film){
            var meter=U.B(null,index==1?U.Accent:U.Mauve,2,0);meter.Width=1;meter.Height=3;
            meter.HorizontalAlignment=HorizontalAlignment.Left;bars[index]=meter;
            var badge=U.Line(film?"画面":index==1?"我":"对方",12.6,index==1?U.Accent:U.Mauve,true);
            var play=U.Btn("朗读译文",delegate{
                var l=visible[index];if(l!=null && !l.partial)Say(l.translated,l.To);
            },"ghost","play",28,12);
            var studyAction=U.Btn("学这句",delegate{StudyLine(visible[index]);},"",null,28,12);
            speak[index]=play;learn[index]=studyAction;
            var edit=U.Btn("校对",delegate{Correct(visible[index]);},"",null,28,12);
            revise[index]=edit;
            var copy=U.Btn("复制",delegate{
                var l=visible[index];if(l!=null && !l.partial)CopyCall(l.translated);
            },"ghost",null,28,12);
            copyLine[index]=copy;
            var heading=U.Row(new UIElement[]{badge,meter,null,copy,null,edit,null,play,null,studyAction},40,48,0,56,3,56,3,91,4,66);
            sourceLines[index]=U.Raw("",12.8,U.Soft);sourceLines[index].LineHeight=18;
            targetLines[index]=U.Raw("",15.1,U.Main,true);targetLines[index].LineHeight=22;
            var both=U.Scroll(tab==1?U.Stack(targetLines[index],U.Gap(2),sourceLines[index]):U.Stack(sourceLines[index],U.Gap(2),targetLines[index]));
            if(tab==1){
                both.MinHeight=80;
            }else{both.MinHeight=43;both.MaxHeight=film?78:54;}
            tileScroll[index]=both;
            var controls=U.Stack(heading,U.Gap(2),both);
            var tile=U.B(tab==1?(UIElement)StretchStudy.Rows(controls,both):controls,U.Card,12,0);
            tile.Padding=new Thickness(14,film?8:3,10,film?10:4);UpdateTile(index);return tile;
        }
        void UpdateTile(int i){
            UpdateMini();
            if(sourceLines[i]==null)return;
            var text=visible[i];bool empty=text==null || String.IsNullOrWhiteSpace(text.heard);
            bool sample=tab==0 && !Live && empty && from=="en" && to=="zh";
            string waiting=tab==0?"等待下一句字幕":i==0?"等待对方说话":"等待你说话";
            if(tileScroll[i]!=null && text!=null && !text.partial && (string)tileScroll[i].Tag!=text.heard){
                tileScroll[i].Tag=text.heard;tileScroll[i].ScrollToHome();
            }
            sourceLines[i].Text=empty?sample?"Could you tell me how to get to the train station?":I18n.T(waiting):text.heard;
            targetLines[i].Text=empty?sample?"能告诉我怎么去火车站吗？":I18n.T(i==0?"译文会显示在这里":appLease!=null&&!appLease.Connected?"等待通话应用接入":route!=null?"说完后自动发送译文":"核对后，点朗读译文"):String.IsNullOrWhiteSpace(text.translated)?I18n.T(text.uncertainNumber?"数字没听清，请逐位重说":"保留原文"):text.translated;
            targetLines[i].Foreground=Ink.B(empty && !sample?U.Soft:text!=null && text.partial?U.Mauve:U.Main);
            if(copyLine[i]!=null)copyLine[i].IsEnabled=!empty && !text.partial && !String.IsNullOrWhiteSpace(text.translated);
            speak[i].IsEnabled=route==null && !empty && !text.partial && !String.IsNullOrWhiteSpace(text.translated);
            revise[i].IsEnabled=learn[i].IsEnabled=!empty && !text.partial;
            if(route!=null)revise[i].IsEnabled=false;
        }

        void Pick(){SelectRegion(false);}
        void SelectRegion(bool launch){
            if(Live || picker!=null)return;
            if(Opening!=null)Opening();
            StopSpeech();HideForPicker();
            picker=new Picker();
            picker.Finished=delegate(Box result){
                var finished=picker;picker=null;
                if(closed)return;
                if(!result.IsEmpty)region=result;
                Compact(false);
                Win.Later(Dispatcher,79,delegate{
                    if(finished!=null)finished.Close();
                    if(!closed && launch && !result.IsEmpty && tab==0 && mode==1 && !Live)StartLive();
                });
            };
            picker.Begin(screen);
        }
        void StartLive(){
            if(rehearsal!=null)HideChoices();
            if(VirtualMic.Busy){Notice("请等待虚拟麦克风安装结束。",true);return;}
            if(closed || Live)return;
            if(Opening!=null)Opening();
            StopSpeech();EndPractice(false);
            bool captured=tab==0 && mode==1;
            if(captured?!RequireCore():!RequireVoice(true,tab==1))return;
            if(captured && (region.IsEmpty || !screen.Contains(region))){region=Box.Empty;SelectRegion(true);return;}
            int id=++sessionID;routeWarning="";
            if(tab==0 && mode==2){PrepareFile(id);return;}
            visible[0]=visible[1]=latest=null;
            strip.Begin(screen,captured?region:Box.Empty);
            Action<string> error=message=>Post(delegate{if(id==sessionID){StopLive(true);Notice(message,true);}});
            Action<string> state=s=>Post(delegate{if(id==sessionID){RefreshDeviceMenus();if(routeWarning=="")Notice(s);}});
            Action<SpokenLine> heard=line=>{
                int epoch=captureEpoch;
                Post(delegate{if(id==sessionID && epoch==captureEpoch)ShowCaption(line);});
            };
            Notice("正在载入本地模型…");
            if(captured){
                capturePanel=Inline?(FloatWindow)Host:this;
                if(!strip.Excluded || !capturePanel.SnipShield(true)){capturePanel=null;strip.End();Notice("系统无法排除自身字幕层，请改用电脑声音",true);return;}
                movie=new MovieText(region,from,to){Text=heard,Error=error,Status=state};
                movie.Begin();
            }else{
                listening=new Listening(from,to,tab==1){Text=heard,Error=error,Status=state,
                    Changed=message=>{Post(delegate{if(id==sessionID){captureEpoch++;CaptureChanged(message);}});},
                    Meter=(index,level)=>{if(id==sessionID)power[index]=level;}};
                if(tab==1)BeginJournal(listening,heard);
                listening.Begin(outputs[sourcePort].Id,inputs[micPort].Id);
            }
            clock.Start();
            if(tab==0 && !Inline)Compact(true);else DrawPage();
        }
        FloatWindow capturePanel;
        internal void StopLive(bool repaint){EndLive(repaint,false);}
        void EndLive(bool repaint,bool completeFile){
            if(capturePanel!=null){if(capturePanel.Hwnd!=IntPtr.Zero)capturePanel.SnipShield(false);capturePanel=null;}
            bool preflight=movie!=null && tab==0 && mode==2;
            if(preflight&&!completeFile){
                exportingText=false;
                if(filmDeck!=null)filmDeck.Finish(true);
                int kept=subtitles==null?0:subtitles.Count;
                fileState=kept==0?"预译已取消":"已停止  ·  保留 "+kept+" 条可预览字幕";
            }
            if(closed){ReleaseFilm();subtitles=null;parkedFilm=null;mediaFile=fileState="";}
            Disarm(false,true);RestoreCallMic();routeWarning="";
            sessionID++;echoTicket++;captureEpoch++;
            var a=listening;var f=movie;listening=null;movie=null;
            bool wasCall=a!=null && currentCall!=null && a.Ended!=null;
            if(a!=null){
                if(wasCall){
                    var journal=currentCall;
                    journal.StopAudio();a.Finish();
                    if(!opt.CallRemember)archiveNext=recordNext=false;
                }else a.Dispose();
            }
            if(f!=null)f.Dispose();
            strip.End();if(!Recording)clock.Stop();StopSpeech();
            power[0]=power[1]=0;
            for(int i=0;i<2;i++)if(visible[i]!=null && visible[i].partial)visible[i]=null;
            if(repaint && !closed){
                if(small)Compact(false);else DrawPage();
                Notice(wasCall?"已停止收音，正在整理最后的发言":preflight?"已停止本地预译":"翻译已停止 · 关闭面板清除本次记录");
            }
        }
        void SilenceDuringReading(){
            DropHead();
            if(listening==null)return;
            echoTicket++;captureEpoch++;
            listening.Suspend(true);
            for(int i=0;i<2;i++)if(visible[i]!=null && visible[i].partial){
                visible[i]=null;UpdateTile(i);
            }
            if(latest!=null && latest.partial){latest=null;strip.Clear();}
        }
        void RestoreListening(){
            var session=listening;
            if(session==null)return;
            int ticket=++echoTicket;
            Win.Later(Dispatcher,340,delegate{
                if(closed || session!=listening || ticket!=echoTicket)return;
                session.Suspend(false);
                if(playing==null && !status.Text.StartsWith("无法"))Notice("已恢复识别 · 点朗读才会播音");
            });
        }
        void StopSpeech(){
            StopLesson();StopDialogue();
            var source=playing;
            if(source==null)return;
            playTicket++;
            playing=null;source.Cancel();
            if(speechStop!=null)speechStop.Visibility=Visibility.Collapsed;
            if(echoBlocked){echoBlocked=false;RestoreListening();}
            if(!closed)Notice("朗读已停止");
        }
        void Say(string text,string lang){
            if(route!=null){Notice("自动发送中，需先关闭才能手动朗读",true);return;}
            if(Recording){Notice("先完成跟读，再播放示范",true);return;}
            if(String.IsNullOrWhiteSpace(text))return;
            if(YiShi.Language.Chinese(lang)&&!UsesSceneCast(text,lang)&&!ManualVoice.HasTake(text)){
                if(!NeedPacks("lang-"+lang,"voice-zh-plus"))return;
            }else if(!RequireSpeech(lang))return;
            if(!Wave.Supports(lang)){Notice("此语言的语音文件不完整，请在资源管理中补全",true);return;}
            if(Wave.Extra(lang) && opt.VoiceAgreement!=Wave.Policy){ModelTerms(lang,null);return;}
            if(text.Length>480){Notice("请选一句较短的话朗读",true);return;}
            double speed=opt.VoiceSpeed;
            int speaker=opt.HearVoice;string agreement=opt.VoiceAgreement;
            bool scene=UsesSceneCast(text,lang);
            var scripted=ReadingCast;
            bool shortLine=tab==2&&section==StudySection.Reader&&IsDialogue(readingLesson);
            if(YiShi.Language.Chinese(lang)){
                speaker=shortLine?SceneVoice(readingLesson,lang,dialogueSwap):
                    scripted!=null?scripted.Voice(opt,listeningPart==1,false):
                    ManualVoice.Role(opt,tab==2&&section==StudySection.Reader&&listeningPart==1);
                if(speaker==StudyCast.Mature&&!NeedPacks("voice-zh-plus"))return;
                ReadFreely(text,lang,speaker,speed);return;
            }
            else if(lang=="en"){
                speaker=shortLine?SceneVoice(readingLesson,lang,dialogueSwap):
                    scripted!=null?scripted.Voice(opt,listeningPart==1,true):ManualVoice.EnglishSelection(opt);
                if(speaker>=2){
                    if(!NeedPacks("voice-zh-plus"))return;
                    ReadFreely(text,lang,speaker-2,speed);return;
                }
            }
            else if(shortLine)speaker=SceneVoice(readingLesson,lang,dialogueSwap);
            ListenBack(delegate{return narrator.Say(text,lang,speaker,speed,agreement,false,!scene);},"本地 AI 合成中 · "+YiShi.Language.Label(lang));
        }
#if DEV
        internal Action<string,Wave,CancellationToken> PlaybackProbe;
#endif
        bool echoBlocked;
        void ListenBack(Func<Wave> get,string notice){
            ListenBackCore(token=>get(),notice,null);
        }
        async void ListenBackCore(Func<CancellationToken,Wave> get,string notice,Func<string> outcome){
            if(Recording || closed)return;
            StopSpeech();
            var request=new CancellationTokenSource();playing=request;var cancel=request.Token;
            int id=++playTicket;
            string target=outputs[voicePort].Id;
            if(speechStop!=null)speechStop.Visibility=Visibility.Visible;
            Notice(notice);
            try{
                var sound=await Task.Run(()=>get(cancel),cancel);
                if(closed || id!=playTicket)return;
                if(listening!=null){SilenceDuringReading();echoBlocked=true;}
                var heardOn=CoreSound.Speaker(target);
                Notice(listening==null?"正在播放 · "+heardOn.Name:"正在播放 · 已暂停识别以免回声");
                await Task.Run(delegate{
#if DEV
                    if(PlaybackProbe!=null){PlaybackProbe(target,sound,cancel);return;}
#endif
                    CoreSound.Play(heardOn.Id,sound.Pcm,sound.Rate,cancel);
                },cancel);
                if(!closed && playTicket==id)Notice(outcome==null?"播放完成":outcome());
            }catch(OperationCanceledException){}
            catch(OutOfMemoryException){
                if(!closed && playTicket==id)Notice("人物音色暂时缺少内存。已保留所选角色，请关闭闲置应用后重试。",true);
            }
            catch(Exception){
                if(!closed && playTicket==id)Notice("无法播放，请检查音频设备或换用较短句子",true);
            }finally{
                if(!closed && id==playTicket){
                    if(echoBlocked){echoBlocked=false;RestoreListening();}
                    playing=null;if(speechStop!=null)speechStop.Visibility=Visibility.Collapsed;
                }
                request.Dispose();
            }
        }
    }
}
