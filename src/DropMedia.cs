// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using U=YiShi.StudioUI;

namespace YiShi {
    internal sealed class DropMedia {
        internal string File,Track;
        internal static DropMedia Read(IDataObject source) {
            try {
                var files=source.GetData(DataFormats.FileDrop) as string[];
                if(files==null){var path=LocalInput.PathOf(source);if(path==null)return null;files=new[]{path};}
                if(files.Length==0||files.Length>2)return null;
                var result=new DropMedia();
                foreach(var path in files) {
                    if(!Locations.Local(path)||!System.IO.File.Exists(path))return null;
                    if(SubtitleFiles.Supported(path)&&result.Track==null)result.Track=path;
                    else if(FilmFile.Local(path)&&result.File==null)result.File=path;
                    else return null;
                }
                return result;
            }catch{return null;}
        }
        internal static void Listen(UIElement target,Action<DropMedia> open,Action error,bool filesOnly=false){
            target.AllowDrop=true;
            DragEventHandler over=delegate(object s,DragEventArgs e){
                if(e.Handled || (!e.Data.GetDataPresent(DataFormats.FileDrop)&&
                   (filesOnly||!e.Data.GetDataPresent(DataFormats.UnicodeText))))return;
                e.Effects=e.AllowedEffects&DragDropEffects.Copy;e.Handled=true;
            };
            target.DragEnter+=over;target.DragOver+=over;
            target.Drop+=delegate(object s,DragEventArgs e){
                if(e.Handled || (filesOnly&&!e.Data.GetDataPresent(DataFormats.FileDrop)))return;
                var item=Read(e.Data);
                e.Effects=item==null?DragDropEffects.None:e.AllowedEffects&DragDropEffects.Copy;
                e.Handled=true;
                target.Dispatcher.BeginInvoke(DispatcherPriority.Normal,new Action(delegate{
                    if(item==null)error();else open(item);
                }));
            };
        }
    }
    internal sealed partial class Controller {
        void ListenForMedia(){
            Action invalid=()=>Hint.Tell(Wand,"请拖入一段本机音视频，也可同时拖入一份字幕。",2800);
            DropMedia.Listen(Wand,OfferMedia,invalid);
            DropMedia.Listen(Dock.Grip,OfferMedia,invalid,true);
            DropMedia.Listen(Menu,OfferMedia,invalid,true);
        }
        void OfferMedia(DropMedia item){
            if(closed)return;
            if(!Wand.IsVisible)Dock.Wake();
            if(Picker.IsVisible || Menu.Touring || !Menu.IsEnabled || Menu.BusyEditor ||
               (Room!=null && Room.MediaLocked) || ResourceStore.Relocating){
                Hint.Tell(Wand,"请先完成当前任务，再拖入文件。",2800);return;
            }
            if(item.File==null && item.Track==null)return;
            if(Room==null || !Room.Inline || !Menu.Hosting){
                if(!Opt.StudioDetached && Menu.Hosting)LeavePane("film");
            }
            OpenStudio(0);
            if(Room==null)return;
            if(item.File==null){Room.QueueTrack(item.Track);return;}
            if(item.Track==null&&Room.WaitingTrack!=null){Room.ConsumeTrack(item.File);return;}
            Room.AskMedia(item);
        }
    }
    internal sealed partial class Studio {
        bool exportingText;
        internal bool MediaLocked {get{return Live||Recording||StudyBusy||exporting!=null||modal.Visibility==Visibility.Visible||closed;}}
        internal static string FindVideo(string path){try{return PairedVideo(path);}catch{return null;}}
        internal void AskMedia(DropMedia item){
            if(tab!=0 || closed || Live || exporting!=null)return;
            if(filmDeck!=null)filmDeck.Pause();
            if(Inline)Host.BringForward();else BringForward();
            var title=U.Row(new UIElement[]{U.Line("怎么处理这个文件？",17,U.Main,true),U.Btn("",HideChoices,"ghost","close",30)},0,32);
            var name=U.Line(Path.GetFileName(item.File),13,U.Soft);
            name.ToolTip=item.File;name.TextTrimming=TextTrimming.CharacterEllipsis;
            var a=LangBox(from);var b=LangBox(to);
            var swap=U.Btn("⇄",delegate{int x=a.SelectedIndex;a.SelectedIndex=b.SelectedIndex;b.SelectedIndex=x;},"ghost",null,34);
            var sidecar=item.Track!=null?"已带入字幕，播放时直接使用":"优先匹配同名字幕，没有字幕时边译边播";
            var help=U.T(sidecar,12.6,U.Soft);
            Action<int> run=delegate(int task){
                var src=(Language)a.SelectedItem;var dst=(Language)b.SelectedItem;
                if(task!=3 && src==dst){help.Text="请选择两种不同的语言";return;}
                HideChoices();
                if(src!=dst)SetPair(src.Code,dst.Code);
                StartDropped(item,task);
            };
            var prior=opt.RememberFilms&&item.Track==null?FilmHistory.Find(item.File,from,to):null;
            var resume=prior==null?null:U.Btn(prior.Resume>0?"从 "+FilmFile.Clock(prior.Resume).Substring(0,8)+" 继续观看":"播放已预译的版本",
                ()=>OpenHistory(prior),"active","history",37,13.4);
            if(resume!=null){
                resume.Margin=new Thickness(0,0,0,9);
                SelectionChangedEventHandler update=delegate{
                    var first=a.SelectedItem as Language;var second=b.SelectedItem as Language;
                    resume.Visibility=first!=null&&second!=null&&first.Code==prior.From&&second.Code==prior.To?Visibility.Visible:Visibility.Collapsed;
                };
                a.SelectionChanged+=update;b.SelectionChanged+=update;
            }
            var bilingual=new CheckBox{Content=I18n.T("双语字幕"),IsChecked=opt.HearDual,Foreground=Ink.B(U.Main),FontSize=13,FontFamily=Ink.Cn};
            bilingual.Click+=delegate{opt.FilmFormatChosen=true;opt.HearDual=bilingual.IsChecked==true;Save();};
            var card=U.Stack(title,U.Gap(9),name,U.Gap(14),U.Row(new UIElement[]{a,swap,b},0,43,0),U.Gap(10),bilingual,U.Gap(12),resume,
                U.Btn("边看边翻译",()=>run(0),"primary",null,41,14),U.Gap(5),help,U.Gap(15),
                U.Btn("先预译，完成后再看",()=>run(1),"active",null,39,13.6),U.Gap(8),
                U.Btn("只翻译音轨并导出字幕",()=>run(2),"",null,39,13.6),U.Gap(6),
                U.T("只读取音轨，不播放原片。完成后选择 SRT、VTT 或一式字幕。",12.4,U.Soft),U.Gap(12),
                U.Btn("直接打开原片或已有字幕",()=>run(3),"ghost",null,34,13.1));
            Dialog(card,HideChoices,444);
        }
        static ComboBox LangBox(string code){
            var c=new ComboBox{ItemsSource=YiShi.Language.All,DisplayMemberPath="",Height=34,FontFamily=Ink.Cn,FontSize=13.4,
                VerticalContentAlignment=VerticalAlignment.Center,MaxDropDownHeight=285};
            c.SelectedItem=YiShi.Language.Find(code)??YiShi.Language.All[0];return c;
        }
        void StartDropped(DropMedia item,int task){
            if(closed||Live||tab!=0||!FilmFile.Local(item.File)){Notice("文件已移动或不可读",true);return;}
            mode=2;WaitingTrack=null;exportingText=task==2;
            if(task==1 || task==2){
                ReleaseFilm();mediaFile=item.File;subtitles=null;savedPath="";subtitleLanguage="";fileState="";loadingFailed=false;
                if(!exportingText)DrawPage();
            }else{
                LoadFilm(item.File,item.Track);
                if(!Locations.Same(mediaFile==""?SetupFlow.Root:mediaFile,item.File)||loadingFailed)return;
                if(task==3 || subtitles!=null && subtitles.Count>0){
                    if(filmDeck!=null)filmDeck.Toggle();
                    return;
                }
            }
            StartLive();
            if(!Live){exportingText=false;if(!closed&&tab==0)DrawPage();return;}
            if(task==0 && filmDeck!=null)filmDeck.Toggle();
        }
        ProgressBar exportBar;
        int exportMs;
        void RefreshExportProgress(int ms){
            exportMs=ms;
            if(!exportingText||exportBar==null)return;
            int duration=filmDeck==null?0:filmDeck.MovieLength;
            exportBar.IsIndeterminate=ms<=0||duration<=0;
            if(duration>0){
                exportBar.Value=Math.Min(99,100L*ms/duration);
                if(fileStage!=null)fileStage.Text=exportBar.Value+"%    "+fileState;
            }
        }
        FrameworkElement ExportProgress(){
            fileStage=U.T(fileState,13,U.Soft);
            exportBar=new ProgressBar{Height=9,Foreground=Ink.B(U.Accent),Maximum=100};RefreshExportProgress(exportMs);
            return U.Stack(U.Gap(12),U.B(U.Stack(U.Line("正在翻译音轨",16,U.Main,true),U.Gap(10),
                U.Line(Path.GetFileName(mediaFile),13,U.Main),U.Gap(10),fileStage,U.Gap(8),exportBar,U.Gap(14),
                U.T("完成后选择字幕格式和保存位置，原文件不会改变。",13,U.Soft),
                U.Gap(12),U.Btn("取消预译",()=>StopLive(true),"alert",null,37)),U.Card,14,17));
        }
        void ExportTranslatedText(){
            var body=U.Stack(U.Line("保存翻译好的字幕",17,U.Main,true),U.Gap(10),
                U.T(Path.GetFileName(mediaFile)+"   ·   "+subtitles.Count+" "+I18n.T("条字幕"),13,U.Soft),U.Gap(14),
                U.Btn("标准 SRT",()=>SaveFilmAs(FilmCopy.Srt,null),"primary",null,38),U.Gap(8),
                U.Btn("WebVTT",()=>SaveFilmAs(FilmCopy.Vtt,null),"",null,38),U.Gap(8),
                U.Btn("一式字幕",()=>SaveFilmAs(FilmCopy.YiSub,null),"",null,38),U.Gap(8),
                U.Btn("稍后保存",HideChoices,"ghost",null,32));
            Dialog(body,HideChoices,420);
        }
    }
}
