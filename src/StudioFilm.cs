// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using U=YiShi.StudioUI;

namespace YiShi {
    internal enum FilmCopy { YiSub,Movie,Srt,Vtt,Soft,Burn }
    internal sealed partial class Studio {
        CancellationTokenSource exporting;
        string savedPath="";
        bool loadingFailed;
        static readonly string[] mediaSuffixes={".mp4",".m4v",".mkv",".mov",".wmv",".mp3",".wav",".m4a",".wma"};
        static string PairedVideo(string subtitle){
            string stem=Path.Combine(Path.GetDirectoryName(subtitle),Path.GetFileNameWithoutExtension(subtitle));
            foreach(string suffix in new[]{".一式",".zh-CN",".en",".zh"}){
                if(stem.EndsWith(suffix,StringComparison.OrdinalIgnoreCase)){stem=stem.Substring(0,stem.Length-suffix.Length);break;}
            }
            var list=mediaSuffixes.Select(ext=>stem+ext).Where(p=>File.Exists(p)&&Locations.Local(p)).Take(2).ToArray();
            return list.Length==1?list[0]:null;
        }
        bool ReceivePair(IDataObject obj){
            if(obj==null || !obj.GetDataPresent(DataFormats.FileDrop))return false;
            string[] files=obj.GetData(DataFormats.FileDrop) as string[];
            if(files==null||files.Length!=2||!files.All(Locations.Local))return false;
            string track=files.FirstOrDefault(SubtitleFiles.Supported);
            string video=files.FirstOrDefault(FilmFile.Local);
            if(track==null||video==null)return false;
            LoadFilm(video,track);return true;
        }
        void PasteFilm(){
            if(Live||closed||exporting!=null)return;
            try{if(ReceivePair(Clipboard.GetDataObject()))return;}catch{}
            LocalInput.Paste(UseMedia,s=>Notice(s,true));
        }
        void BindMedia(FrameworkElement area){
            area.PreviewDrop+=delegate(object sender,DragEventArgs e){
                try{if(!Live&&!closed&&exporting==null&&ReceivePair(e.Data)){e.Effects=DragDropEffects.Copy;e.Handled=true;}}
                catch{e.Handled=true;Notice("文件不可读，请分别选择影片和字幕。",true);}
            };
            LocalInput.Bind(area,UseMedia,s=>Notice(s,true));
        }
        void ChooseTrack(){
            if(mediaFile==""||Live||exporting!=null)return;
            var picker=new OpenFileDialog{Title=I18n.T("选择字幕，直接与当前影片同步"),Filter="一式字幕及通用字幕|*.yisub;*.srt;*.vtt",CheckFileExists=true};
            try{
                picker.InitialDirectory=Path.GetDirectoryName(mediaFile);
                if(picker.ShowDialog(Inline?(Window)Host:this)==true)UseMedia(picker.FileName);
            }catch{Notice("无法打开字幕选择框，可把字幕直接拖入。",true);}
        }
        internal string WaitingTrack;
        internal void QueueTrack(string file){
            try{
                if(!Locations.Local(file)||!SubtitleFiles.Supported(file)||SubtitleFiles.Read(file).Count==0)throw new InvalidDataException();
            }catch{Notice("字幕格式或内容无效，请重新选择。",true);return;}
            if(filmDeck!=null)filmDeck.Pause();
            Remember();WaitingTrack=file;mode=2;DrawPage();
            Notice("已接收字幕，接着拖入视频或选择文件。");
            if(Inline)Host.BringForward();else BringForward();
        }
        internal void ConsumeTrack(string video){
            if(WaitingTrack==null||!FilmFile.Local(video)){Notice("请拖入对应的视频或音频。",true);return;}
            mode=2;LoadFilm(video,WaitingTrack);
        }
        void UseMedia(string path){
            if(Live||closed||mode!=2||tab!=0||exporting!=null)return;
            try{
                if(SubtitleFiles.Supported(path)){
                    if(mediaFile==""||WaitingTrack!=null){QueueTrack(path);return;}
                    LoadFilm(mediaFile,path);
                }else if(WaitingTrack!=null)ConsumeTrack(path);else LoadFilm(path,null);
            }catch{Notice("无法打开，请检查文件与本地读取权限。",true);}
        }
        void LoadFilm(string path,string manual){
            if(Live||closed||mode!=2||tab!=0||exporting!=null)return;
            if(!FilmFile.Local(path)){Notice("请选择本机音视频或字幕文件。",true);return;}
            bool same=mediaFile!="" && Locations.Same(path,mediaFile);
            string track=manual??SubtitleFiles.Companion(path);
            List<SpokenLine> loaded=null;
            string kind="";FilmHistory previous=null;
            bool priorFailed=loadingFailed;loadingFailed=false;
            try{
                if(track!=null){
                    loaded=SubtitleFiles.Read(track);kind=Path.GetFileName(track);
                }else if(FilmContainer.MP4(path)){
                    try{loaded=FilmContainer.Track(path);if(loaded!=null)kind="片内字幕";}
                    catch(InvalidDataException ex){
                        if(ex.Message.Contains("一式字幕"))throw;
                        // Non-ISO or damaged media is handled by the system player.
                    }
                }
            }catch{
                if(same||manual!=null){Notice("字幕无效或校验未通过，原片和原字幕均已保留。",true);return;}
                loadingFailed=true;
            }
            if(!same && track==null && loaded==null && !loadingFailed && opt.RememberFilms){
                try{
                    previous=FilmHistory.Find(path,from,to);
                    if(previous!=null){loaded=previous.Read();kind="预译历史 · "+previous.Label;}
                }catch{previous=null;loaded=null;}
            }
            if(same&&loaded==null&&subtitles!=null&&subtitles.Count>0){
                Notice("正在查看此文件，已保留现有字幕。");return;
            }
            if(!same||WaitingTrack!=null){bool failed=loadingFailed;loadingFailed=priorFailed;Remember();loadingFailed=failed;}
            if(!same)parkedFilm=null;
            WaitingTrack=null;
            if(!same)ReleaseFilm();
            else if(filmDeck!=null){filmDeck.Pause();filmDeck.Bookmark=null;}
            currentHistory=previous;
            mediaFile=path;subtitles=loaded;savedPath="";
            subtitleLanguage=kind;
            fileState=loaded==null?(loadingFailed?"字幕不可读  ·  可重选":""):("已载入 "+loaded.Count+" 条 · "+kind);
            if(filmDeck!=null)filmDeck.Reset(false,loaded);
            DrawPage();
            Notice(loaded!=null?"已配对，不必重新预译。点播放或点一句字幕。":loadingFailed?"同名字幕无效，原片仍可播放。请尝试「载入字幕」。":"可试播原片、载入字幕或开始预译。",loadingFailed);
        }
        void ShareSubtitles(){ShareSubtitles(null);}
        void ShareSubtitles(string folder){
            if(closed || subtitles==null||subtitles.Count==0||Live||exporting!=null)return;
            if(filmDeck!=null)filmDeck.Pause();HideChoices();
            bool native=FilmContainer.MP4(mediaFile);
            bool video=native || new[]{".mov",".mkv",".wmv"}.Contains(Path.GetExtension(mediaFile).ToLowerInvariant());
            var title=U.Row(new UIElement[]{U.Line("导出与分享",17.3,U.Main,true),U.Btn("",HideChoices,"ghost","close",30)},0,32);
            var head=U.T((opt.HearDual?"双语":"单语")+"  ·  "+subtitles.Count+" 条  ·  输出到新文件，原片保持不变。",12.6,U.Soft);
            var share=U.Btn("保存一式字幕  ·  推荐",()=>SaveFilmAs(FilmCopy.YiSub,folder),"primary",null,37,13.1);
            var compact=U.T("朋友已有原片时，只发 .yisub 即可。与原片同名并放在一起，用一式打开原片就会自动加载。无需翻译模型。",12.9,U.Soft);
            compact.LineHeight=19;
            var nativeFilm=U.Btn("另存含一式字幕的 MP4",()=>SaveFilmAs(FilmCopy.Movie,folder),"active",null,35,12.8);
            var notes=U.T("发送这一个文件即可。一式显示双语和逐句跳转，其他播放器可播原片。请用原文件传输，转码可能丢失字幕。",12.6,U.Soft);
            notes.LineHeight=19;
            var main=U.Stack(share,U.Gap(7),compact);
            if(native){main.Children.Add(U.Gap(12));main.Children.Add(nativeFilm);main.Children.Add(U.Gap(7));main.Children.Add(notes);}
            var standard=U.Stack(U.Line("通用格式",13.6,U.Main,true),U.Gap(7),
                U.Row(new UIElement[]{U.Btn("标准 SRT",()=>SaveFilmAs(FilmCopy.Srt,folder),"",null,34,12.6),null,
                    U.Btn("WebVTT",()=>SaveFilmAs(FilmCopy.Vtt,folder),"",null,34,12.6)},0,7,0));
            if(video){
                standard.Children.Add(U.Gap(8));
                standard.Children.Add(U.Row(new UIElement[]{U.Btn("可开关字幕 MP4",()=>SaveFilmAs(FilmCopy.Soft,folder),"",null,34,12.4),null,
                    U.Btn("压入画面 MP4",()=>SaveFilmAs(FilmCopy.Burn,folder),"",null,34,12.4)},0,7,0));
                standard.Children.Add(U.Gap(7));
                var tip=U.T("通用视频使用 FFmpeg。第一种需播放器支持字幕轨，第二种重新编码，字幕始终可见。",12.2,U.Soft);tip.LineHeight=18;
                standard.Children.Add(tip);
            }
            var body=U.Stack(title,U.Gap(6),head,U.Gap(13),U.B(main,U.Quiet,12,12),U.Gap(10),
                U.B(standard,U.Card,11,12,U.BorderInk),U.Gap(7),U.T("只分享有权传播的内容。格式标记用于说明处理工具。",12.2,U.Soft));
            var list=U.Scroll(body);list.MaxHeight=601;Dialog(list,HideChoices,480);
        }
        void SaveFilmAs(FilmCopy type,string folder){
            if(closed||exporting!=null||Live||subtitles==null||subtitles.Count==0)return;
            bool transcode=type==FilmCopy.Soft||type==FilmCopy.Burn;
            if(transcode&&!FilmTools.HasCandidate){OfferTools(type,folder);return;}
            string ext=type==FilmCopy.YiSub?".yisub":type==FilmCopy.Srt?".srt":type==FilmCopy.Vtt?".vtt":".mp4";
            string stem=Path.GetFileNameWithoutExtension(mediaFile);
            string suffix=type==FilmCopy.Movie?".一式":type==FilmCopy.Soft?".字幕轨":type==FilmCopy.Burn?".内嵌":"";
            var save=new SaveFileDialog{Title=I18n.T("另存新副本"),Filter="导出 "+ext+"|*"+ext,DefaultExt=ext,AddExtension=true,
                FileName=stem+suffix+ext,OverwritePrompt=false,InitialDirectory=folder??Path.GetDirectoryName(mediaFile)};
            try{
                if(save.ShowDialog(Inline?(Window)Host:this)!=true||closed)return;
                if(!save.FileName.EndsWith(ext,StringComparison.OrdinalIgnoreCase)||!Locations.Local(save.FileName)||
                    Locations.Same(save.FileName,mediaFile)||File.Exists(save.FileName)){
                    Notice("请使用新的 "+ext+" 文件名，已有文件不会被覆盖。",true);return;
                }
                HideChoices();WriteCopy(type,save.FileName);
            }catch{Notice("无法创建导出文件，请检查文件名和文件夹权限。",true);}
        }
        void OfferTools(FilmCopy type,string folder){
            HideChoices();
            var text=U.T("一式字幕和一式 MP4 不需要额外组件。向普通播放器导出视频时，需从 FFmpeg 官网列出的 Gyan 获取 Windows 版工具（约 110 MiB）。校验后存到资源目录，不需要管理员权限。",13,U.Soft);
            text.LineHeight=20;
            var card=U.Stack(U.Line("通用 MP4 导出组件",17,U.Main,true),U.Gap(12),text,U.Gap(10),
                U.T("FFmpeg 9.0.2 Essentials · GPL 许可。影片留在本机。",12.5,U.Soft),U.Gap(15),
                U.Row(new UIElement[]{U.Btn("返回",()=>ShareSubtitles(folder)),null,U.Btn("下载并继续",()=>PrepareTools(type,folder),"primary")},110,8,0));
            Dialog(card,HideChoices);
        }
        async void PrepareTools(FilmCopy type,string folder){
            if(closed||exporting!=null)return;
            HideChoices();
            var key=exporting=new CancellationTokenSource();string before=fileState;
            string file=mediaFile;fileState="准备 FFmpeg…";DrawPage();
            bool success=false;
            try{
                await Task.Run(()=>FilmTools.Obtain(key.Token,x=>ReportCopy(key,"下载组件",x)));
                success=true;
            }catch(OperationCanceledException){}
            catch{if(!key.IsCancellationRequested)Notice("导出组件下载或校验失败，可先用一式字幕或 SRT。",true);}
            finally{
                if(exporting==key){exporting=null;fileState=before;}
                key.Dispose();
            }
            if(!closed && tab==0 && mode==2 && mediaFile==file){
                DrawPage();
                if(success && Showing)SaveFilmAs(type,folder);
            }
        }
        void ReportCopy(CancellationTokenSource key,string action,double value){
            Post(delegate{
                if(exporting!=key||key.IsCancellationRequested)return;
                fileState=action+"  "+(int)(Math.Min(1,value)*100)+"%";
                if(fileStage!=null)fileStage.Text=fileState;
            });
        }
        internal static void RenderCopy(FilmCopy type,string media,string dest,List<SpokenLine> lines,bool dual,
            CancellationToken stop,Action<double> report){
            if(!Locations.Local(dest)||Locations.Same(media,dest)||File.Exists(dest)||lines==null||lines.Count<1)
                throw new IOException("请选择新的本机文件名。");
            string ext=type==FilmCopy.YiSub?".yisub":type==FilmCopy.Srt?".srt":type==FilmCopy.Vtt?".vtt":".mp4";
            if(!dest.EndsWith(ext,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
            stop.ThrowIfCancellationRequested();
            if(type==FilmCopy.Movie){FilmContainer.Export(media,dest,YiSub.Encode(lines,dual),stop,report);return;}
            if(type==FilmCopy.Burn||type==FilmCopy.Soft){
                FilmTools.Export(media,dest,lines,dual,type==FilmCopy.Burn,stop,report);return;
            }
            string tmp=Path.Combine(Path.GetDirectoryName(dest),".YiShi-"+Guid.NewGuid().ToString("N")+ext);
            bool owns=false;
            try{
                using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    owns=true;
                    if(type==FilmCopy.YiSub){
                        byte[] bytes=YiSub.Encode(lines,dual);stream.Write(bytes,0,bytes.Length);
                    }else{
                        string text=type==FilmCopy.Srt?FilmFile.Srt(lines,dual):SubtitleFiles.Vtt(lines,dual);
                        using(var w=new StreamWriter(stream,new UTF8Encoding(type==FilmCopy.Srt)))w.Write(text);
                    }
                }
                if(SubtitleFiles.Read(tmp).Count!=lines.Count)throw new InvalidDataException();
                stop.ThrowIfCancellationRequested();
                File.Move(tmp,dest);owns=false;report(1);
            }finally{if(owns&&File.Exists(tmp))try{File.Delete(tmp);}catch{}}
        }
        async void WriteCopy(FilmCopy type,string destination){
            if(closed||exporting!=null||Live||subtitles==null||subtitles.Count==0)return;
            string film=mediaFile,before=fileState;
            var rows=subtitles.ToList();bool bilingual=opt.HearDual;
            var key=exporting=new CancellationTokenSource();
            string outcome="";bool ok=false;
            fileState="正在导出…";DrawPage();
            try{
                await Task.Run(()=>RenderCopy(type,film,destination,rows,bilingual,key.Token,x=>ReportCopy(key,"正在导出",x)));
                outcome="已另存  ·  "+Path.GetFileName(destination);ok=true;
            }catch(OperationCanceledException){outcome="导出已取消，原文件保留。";}
            catch(InvalidDataException){outcome="此文件不支持该导出方式，请改用一式字幕或 SRT。";}
            catch(UnauthorizedAccessException){outcome="没有目标目录的写入权限。";}
            catch(IOException ex){outcome=ex.Message.Contains("空间不足")?ex.Message:"文件被占用或名称已存在，请另选新文件名。";}
            catch(Exception){outcome="导出未成功，请检查格式或组件。原文件未改动。";}
            finally{if(exporting==key){exporting=null;fileState=before;}key.Dispose();}
            if(!closed && mediaFile==film && mode==2 && tab==0){
                if(ok)savedPath=destination;
                DrawPage();Notice(outcome,!ok);
            }
        }
        void RevealFilm(){
            if(!File.Exists(savedPath)){Notice("已导出文件可能已移动。",true);return;}
            try{
                var info=new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),
                    "/select,\""+savedPath+"\""){UseShellExecute=false};
                using(var p=System.Diagnostics.Process.Start(info)){}
            }catch{Notice("请到目标文件夹查看导出文件。",true);}
        }
    }
}
