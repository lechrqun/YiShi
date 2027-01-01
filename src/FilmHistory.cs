// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using U=YiShi.StudioUI;
namespace YiShi {
    // One local item per completed translation. The portable YiSub bytes contain no source path.
    internal sealed class FilmHistory {
        public string Source,From,To;
        public long Modified,Length,Created;
        public int Count;
        internal string FilePath;
        internal string ResumeFile{get{return FilePath+".pos";}}
        internal static string Home{get{return Path.Combine(Locations.SettingsRoot,"影视预译历史");}}
        static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=12288,RecursionLimit=4};}
        static void Write(string file,byte[] bytes,bool replace){
            if(!Locations.Local(file))throw new IOException();
            var tmp=Path.Combine(Home,Guid.NewGuid().ToString("N")+".tmp");
            try{
                using(var stream=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    stream.Write(bytes,0,bytes.Length);
                if(replace && File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
            }finally{try{if(File.Exists(tmp))File.Delete(tmp);}catch{}}
        }
        internal static FilmHistory Store(string source,string from,string to,List<SpokenLine> lines){
            if(!Locations.Local(Home)||!FilmFile.Local(source))throw new IOException();
            var f=new FileInfo(source);
            var entry=new FilmHistory{Source=f.FullName,From=from,To=to,Length=f.Length,
                Modified=f.LastWriteTimeUtc.Ticks,Created=DateTime.UtcNow.Ticks,Count=lines.Count,
                FilePath=Path.Combine(Home,Guid.NewGuid().ToString("N")+".yih")};
            var meta=Encoding.UTF8.GetBytes(Json().Serialize(entry));
            if(meta.Length>12288)throw new InvalidDataException();
            byte[] track=YiSub.Encode(lines,true);
            Directory.CreateDirectory(Home);
            using(var memory=new MemoryStream()){
                using(var w=new BinaryWriter(memory,Encoding.UTF8,true)){
                    w.Write(meta.Length);w.Write(meta);w.Write(track);
                }
                Write(entry.FilePath,memory.ToArray(),false);
            }
            return entry;
        }
        static BinaryReader Reader(string file,out int n){
            var f=new FileInfo(file);
            if(!Locations.Local(file)||!f.Exists||f.Length>SubtitleFiles.Limit+12292)throw new InvalidDataException();
            var r=new BinaryReader(File.OpenRead(file));
            try{n=r.ReadInt32();if(n<1||n>12288||n+4>=f.Length)throw new InvalidDataException();return r;}
            catch{r.Dispose();throw;}
        }
        internal List<SpokenLine> Read(){
            int length;
            using(var input=Reader(FilePath,out length)){
                input.BaseStream.Position=4+length;
                var rows=YiSub.Decode(input.ReadBytes((int)(input.BaseStream.Length-input.BaseStream.Position)));
                if(rows.Count!=Count)throw new InvalidDataException();
                return rows;
            }
        }
        internal static List<FilmHistory> List(){
            var list=new List<FilmHistory>();
            if(!Locations.Local(Home)||!Directory.Exists(Home))return list;
            foreach(var file in Directory.EnumerateFiles(Home,"*.yih")){
                try{
                    Guid id;
                    if(!Guid.TryParseExact(Path.GetFileNameWithoutExtension(file),"N",out id))continue;
                    int n;
                    using(var r=Reader(file,out n)){
                        var x=Json().Deserialize<FilmHistory>(Encoding.UTF8.GetString(r.ReadBytes(n)));
                        if(x==null||String.IsNullOrEmpty(x.Source)||x.Source.Length>1000||x.Source.Length<3||x.Source[1]!=':'||
                           x.Source[2]!='\\'||x.Source.IndexOfAny(Path.GetInvalidPathChars())>=0 ||
                           x.Count<1||x.Count>SubtitleFiles.MaxRows||x.Created<=0||x.Created>DateTime.MaxValue.Ticks||
                           Language.Find(x.From)==null||Language.Find(x.To)==null)continue;
                        x.FilePath=file;list.Add(x);
                    }
                }catch{}
            }
            return list.OrderByDescending(x=>x.Created).ToList();
        }
        internal bool Matches(string movie){
            try{
                if(!String.Equals(Source,Path.GetFullPath(movie),StringComparison.OrdinalIgnoreCase)||!FilmFile.Local(movie))return false;
                var info=new FileInfo(movie);return info.Length==Length && info.LastWriteTimeUtc.Ticks==Modified;
            }catch{return false;}
        }
        internal static FilmHistory Find(string file,string from,string to){
            try{return List().FirstOrDefault(h=>h.From==from&&h.To==to&&h.Matches(file));}catch{return null;}
        }
        internal int Resume{
            get{
                try{
                    if(!Locations.Local(ResumeFile)||new FileInfo(ResumeFile).Length!=4)return 0;
                    return Math.Max(0,BitConverter.ToInt32(File.ReadAllBytes(ResumeFile),0));
                }catch{return 0;}
            }
        }
        internal void Mark(int ms){
            try{
                if(!File.Exists(FilePath)||Resume==ms)return;
                Write(ResumeFile,BitConverter.GetBytes(ms),true);
            }catch{}
        }
        internal void Remove(){
            if(!Locations.Local(FilePath)||!Locations.Local(ResumeFile))throw new IOException();
            if(File.Exists(ResumeFile))File.Delete(ResumeFile);
            File.Delete(FilePath);
        }
        internal string Label{get{return Language.Label(From)+" → "+Language.Label(To);}}
    }

    internal sealed partial class Studio {
        FilmHistory currentHistory;
        void TrackHistory(bool resume){
            if(filmDeck==null)return;
            filmDeck.Bookmark=null;
            if(currentHistory==null)return;
            var item=currentHistory;
            int at=item.Resume;
            if(resume && at>0)filmDeck.Seek(at);
            if(opt.RememberFilms)filmDeck.Bookmark=item.Mark;
        }
        Button FilmHistoryButton(bool narrow=false){
            var b=U.Btn(narrow?"历史":"预译历史",()=>ShowHistory(0),"ghost","history",31,12.5);
            b.ToolTip="查看本机预译历史，继续观看或导出字幕";
            b.IsEnabled=!Live&&exporting==null;
            return b;
        }
        void ShowHistory(int pageNumber){
            if(closed||Live||exporting!=null)return;
            HideChoices();
            if(filmDeck!=null)filmDeck.Pause();
            List<FilmHistory> items;
            try{items=FilmHistory.List();}catch{Notice("无法读取本机预译历史。",true);return;}
            int pages=Math.Max(1,(items.Count+3)/4);
            int pageIndex=Math.Max(0,Math.Min(pageNumber,pages-1));
            var back=U.Btn("上页",()=>ShowHistory(pageIndex-1),"ghost",null,28,12);
            var next=U.Btn("下页",()=>ShowHistory(pageIndex+1),"ghost",null,28,12);
            back.IsEnabled=pageIndex>0;next.IsEnabled=pageIndex+1<pages;
            var head=U.Row(new UIElement[]{U.Line("预译历史",17,U.Main,true),U.Line((pageIndex+1)+" / "+pages,12,U.Soft),back,next,U.Btn("",HideChoices,"ghost","close",29)},0,47,51,51,32);
            var save=new CheckBox{Content="自动保存预译结果和观看进度",FontFamily=Ink.Cn,FontSize=13,Foreground=Ink.B(U.Main),IsChecked=opt.RememberFilms};
            save.Click+=delegate{
                opt.RememberFilms=save.IsChecked==true;Save();
                if(filmDeck!=null)filmDeck.Bookmark=opt.RememberFilms&&currentHistory!=null?(Action<int>)currentHistory.Mark:null;
            };
            var body=U.Stack(head,U.Gap(11),save,U.Gap(6),U.T("仅在本机保存字幕和原片位置。删除记录不会删除原片。",12,U.Soft),U.Gap(9));
            if(items.Count==0)body.Children.Add(U.B(U.T("暂无记录。预译完成后，可以在这里继续观看。",13,U.Soft),U.Input,10,17));
            foreach(var item in items.Skip(pageIndex*4).Take(4)){
                var record=item;
                var title=U.Line(Path.GetFileName(record.Source),13.6,U.Main,true);title.ToolTip=record.Source;
                int at=record.Resume;
                string stamp=new DateTime(record.Created,DateTimeKind.Utc).ToLocalTime().ToString("yyyy/MM/dd HH:mm");
                var sub=U.Line(stamp+"  ·  "+record.Label+"  ·  "+record.Count+" 条",11.9,U.Soft);sub.ToolTip=record.Label;
                var open=U.Btn(at>0?"继续观看":"打开",()=>OpenHistory(record,pageIndex),"active",null,31,12.6);
                var export=U.Btn("导出字幕",()=>ExportHistory(record),"",null,31,12.6);
                var del=U.Btn("删除",()=>ConfirmForget(record,pageIndex),"ghost",null,31,12.5);
                var controls=U.Row(new UIElement[]{U.Line(at>0?"上次 "+FilmFile.Clock(at).Substring(0,8):"",12,U.Soft),open,null,export,null,del},0,86,5,83,4,49);
                body.Children.Add(U.B(U.Stack(title,U.Gap(3),sub,U.Gap(7),controls),U.Card,10,11,U.BorderInk));
                body.Children.Add(U.Gap(7));
            }
            var list=U.Scroll(body);list.MaxHeight=472;Dialog(list,HideChoices,466);
        }
        void ConfirmForget(FilmHistory record,int pageIndex){
            HideChoices();
            var ask=U.Stack(U.Line("删除这条预译记录？",16,U.Main,true),U.Gap(10),
                U.Line(Path.GetFileName(record.Source),13,U.Soft),U.Gap(8),
                U.T("将移除本机保存的字幕和观看进度。原视频和已经导出的文件会保留。",13,U.Soft),U.Gap(15),
                U.Row(new UIElement[]{U.Btn("取消",()=>ShowHistory(pageIndex)),null,U.Btn("删除记录",delegate{
                    try{
                        record.Remove();
                        if(currentHistory!=null && record.FilePath==currentHistory.FilePath){
                            currentHistory=null;if(filmDeck!=null)filmDeck.Bookmark=null;
                        }
                        ShowHistory(pageIndex);
                    }catch{Notice("无法删除记录，请检查目录权限。",true);}
                },"alert")},0,9,0));
            Dialog(ask,HideChoices,405);modalBack=()=>ShowHistory(pageIndex);
        }
        void OpenHistory(FilmHistory item,int sourcePage=-1){
            if(closed||Live||exporting!=null)return;
            if(!item.Matches(item.Source)){
                HideChoices();
                var panel=U.Stack(U.Line("原片已移动或已更改",16,U.Main,true),U.Gap(10),
                    U.T("字幕和观看记录还在。可以导出字幕，再和正确的影片一起打开。",13,U.Soft),U.Gap(12),
                    U.Row(new UIElement[]{U.Btn("返回历史",()=>ShowHistory(Math.Max(0,sourcePage))),null,U.Btn("导出字幕",()=>ExportHistory(item),"primary")},0,8,0));
                Dialog(panel,HideChoices,403);return;
            }
            try{
                var rows=item.Read();Remember(sourcePage);HideChoices();ReleaseFilm();WaitingTrack=null;mode=2;
                mediaFile=item.Source;subtitles=rows;savedPath="";loadingFailed=false;
                currentHistory=item;subtitleLanguage=item.Label;
                fileState="预译历史 · "+rows.Count+" 条";
                DrawPage();
                if(filmDeck!=null)filmDeck.Toggle();
            }catch{Notice("无法打开这份预译记录。",true);}
        }
        void ExportHistory(FilmHistory item){
            try{
                var save=new Microsoft.Win32.SaveFileDialog{Title="另存双语字幕",DefaultExt=".srt",AddExtension=true,
                    FileName=Path.GetFileNameWithoutExtension(item.Source)+".双语.srt",Filter="双语字幕|*.srt"};
                if(save.ShowDialog(Inline?(Window)Host:this)!=true)return;
                if(!Locations.Local(save.FileName)||!save.FileName.EndsWith(".srt",StringComparison.OrdinalIgnoreCase)||File.Exists(save.FileName)){
                    Notice("请选择新的本地 SRT 文件名，已有文件不会被覆盖。",true);return;
                }
                string text=FilmFile.Srt(item.Read(),true);
                using(var stream=new FileStream(save.FileName,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                using(var writer=new StreamWriter(stream,new UTF8Encoding(true)))writer.Write(text);
                HideChoices();Notice("双语字幕已导出。");
            }catch{Notice("无法导出这份字幕，请检查目录或记录。",true);}
        }
    }
}
