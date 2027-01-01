// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using U=YiShi.StudioUI;
namespace YiShi {
    internal static class FilmHearing {
        const string Source="https://huggingface.co/Systran/faster-whisper-small/resolve/536b0662742c02347bc0e980a01041f333bce120/";
        static OnlineMedia.Asset Asset(string name,string length,string sha){
            return new OnlineMedia.Asset(new[]{"wheel",name,length,sha,Source+name+"?download=true"});
        }
        static readonly OnlineMedia.Asset[] Files={
            Asset("config.json","2370","b55496ac7940a7ae47d2c01eab40edfd8701feec1229d9cce3b40014383fb828"),
            Asset("vocabulary.txt","459861","34ce3fe1c5041027b3f8d42912270993f986dbc4bb34cf27f951e34a1e453913"),
            Asset("model.bin","483546902","3e305921506d8872816023e4c273e75d2419fb89b24da97b4fe7bce14170d671")
        };
        internal static string Folder {get{return Path.Combine(ResourceStore.Home,"hearing-small");}}
        internal static bool Ready {get{
            try{return Files.All(a=>{string p=Path.Combine(Folder,a.Name);return Locations.Local(p)&&new FileInfo(p).Length==a.Length;}) && File.ReadAllText(Path.Combine(Folder,".ready"))==Files[2].Hash;}catch{return false;}
        }}
        internal static long InstalledBytes{get{return Ready?Files.Sum(f=>f.Length):0;}}
        internal static volatile bool Installing;
        internal static long Size(string next){
            return Ready&&!Directory.Exists(Path.Combine(next,"hearing-small"))?Files.Sum(f=>f.Length):0;
        }
        internal static void Migrate(string next,CancellationToken token,Action<string> progress){
            if(!Ready)return;
            var dest=Path.Combine(next,"hearing-small");
            if(Directory.Exists(dest)){
                foreach(var item in Files){
                    var path=Path.Combine(dest,item.Name);
                    if(!Locations.Local(path))throw new IOException();
                    using(var file=File.OpenRead(path))if(!OnlineMedia.Check(file,item.Length,item.Hash,token))throw new IOException();
                }
                if(File.ReadAllText(Path.Combine(dest,".ready"))!=Files[2].Hash)throw new IOException();
                return;
            }
            if(progress!=null)progress("影视增强识别");
            Install(Folder,token,x=>{},dest);
        }
        internal static string Nearby(){
            try{
                string root=Path.GetDirectoryName(SetupFlow.Origin.TrimEnd('\\'));
                foreach(string dir in new[]{root,Path.GetDirectoryName(root)}){
                    string path=Path.Combine(dir,"增强听译");
                    if(LocalSource(path))return path;
                    string previous=Path.Combine(dir,"R5","增强听译");
                    if(LocalSource(previous))return previous;
                    foreach(var zip in new[]{Path.Combine(dir,ArchiveName),Path.Combine(dir,"Resources",ArchiveName)})
                        if(LocalSource(zip))return zip;
                }
            }catch{}
            return null;
        }
        internal const string ArchiveName="YiShi-1.0.0-hearing-small.zip";
        internal static readonly OnlineMedia.Asset Bundle=new OnlineMedia.Asset(new[]{"hearing",ArchiveName,"508977163","b1ea9c0029fbd2171a9be717f22b29100fca270dcdfbae3a80222d1ce5d3a291","970950955"});
        static void Unpack(Stream source,string stage,CancellationToken token,Action<double> report){
            using(var z=new System.IO.Compression.ZipArchive(source,System.IO.Compression.ZipArchiveMode.Read,true)){
                long done=0;double total=Files.Sum(f=>f.Length);
                foreach(var item in Files){
                    var entry=z.GetEntry(item.Name);
                    if(entry==null||entry.Length!=item.Length)throw new InvalidDataException();
                    using(var input=entry.Open())
                    using(var output=new FileStream(Path.Combine(stage,item.Name),FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
                        byte[] buf=new byte[262144];int n;
                        while((n=input.Read(buf,0,buf.Length))>0){
                            token.ThrowIfCancellationRequested();
                            if(output.Length+n>item.Length)throw new InvalidDataException();
                            output.Write(buf,0,n);done+=n;report(.8+.19*done/total);
                        }
                        if(!OnlineMedia.Check(output,item.Length,item.Hash,token))throw new InvalidDataException();
                    }
                }
            }
        }
        internal static bool LocalSource(string path){
            return Locations.Local(path)&&(File.Exists(path)&&Path.GetFileName(path).Equals(ArchiveName,StringComparison.OrdinalIgnoreCase)
                ||Directory.Exists(path)&&Files.All(a=>File.Exists(Path.Combine(path,a.Name))));
        }
        internal static void Install(string local,CancellationToken token,Action<double> report,string target=null){
            if(target==null&&Ready)return;
            string final=target??Folder;
            if(!Locations.Local(final))throw new IOException();
            if(Directory.Exists(final)){
                // Repair an interrupted marker write without requesting another copy.
                foreach(var a in Files){
                    string existing=Path.Combine(final,a.Name);
                    if(!Locations.Local(existing))throw new IOException();
                    using(var f=File.OpenRead(existing))if(!OnlineMedia.Check(f,a.Length,a.Hash,token))throw new InvalidDataException();
                }
                var marker=Path.Combine(final,".ready");
                if(!Locations.Local(marker)||File.Exists(marker))throw new IOException();
                using(var w=new StreamWriter(new FileStream(marker,FileMode.CreateNew,FileAccess.Write,FileShare.None)))w.Write(Files[2].Hash);
                return;
            }
            string stage=final+"-"+Guid.NewGuid().ToString("N");
            Directory.CreateDirectory(stage);
            try{
                if(local==null)OnlineMedia.WithVerified(Bundle,token,x=>report(.8*x),f=>Unpack(f,stage,token,report));
                else if(File.Exists(local)&&Locations.Local(local)){
                    using(var stream=File.OpenRead(local)){
                        if(!OnlineMedia.Check(stream,Bundle.Length,Bundle.Hash,token))throw new InvalidDataException();
                        Unpack(stream,stage,token,report);
                    }
                }else{
                double total=Files.Sum(f=>f.Length);long done=0;
                foreach(var a in Files){
                    token.ThrowIfCancellationRequested();
                    Action<FileStream> save=f=>{
                        using(var dest=new FileStream(Path.Combine(stage,a.Name),FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                            var bytes=new byte[262144];int count;
                            while((count=f.Read(bytes,0,bytes.Length))>0){
                                token.ThrowIfCancellationRequested();dest.Write(bytes,0,count);
                            }
                        }
                    };
                    {
                        string path=Path.Combine(local,a.Name);
                        if(!Locations.Local(path))throw new IOException();
                        using(var f=File.OpenRead(path)){
                            if(!OnlineMedia.Check(f,a.Length,a.Hash,token))throw new InvalidDataException();
                            save(f);
                        }
                    }
                    done+=a.Length;report(done/total);
                }
                }
                File.WriteAllText(Path.Combine(stage,".ready"),Files[2].Hash);
                token.ThrowIfCancellationRequested();Directory.Move(stage,final);
            }finally{
                if(Directory.Exists(stage)&&Locations.Local(stage)){
                    foreach(string name in Files.Select(a=>a.Name).Concat(new[]{".ready"})){
                        string tmp=Path.Combine(stage,name);if(File.Exists(tmp)&&Locations.Local(tmp))File.Delete(tmp);
                    }
                    Directory.Delete(stage,false);
                }
            }
        }
    }
    internal sealed partial class DeskPanel {
        FrameworkElement HearingCard(){
            bool ready=FilmHearing.Ready;
            var local=FilmHearing.Nearby();
            var install=U.Btn(ready?(opt.BetterFilm?"已开启":"已关闭"):local==null?"下载并启用":"本地启用",delegate{
                if(ready){opt.BetterFilm=!opt.BetterFilm;ui.PersistDesk();General();return;}
                if(local!=null){GetHearing(local);return;}
                Body(Card(U.Line("影视增强识别",16,U.Main,true),U.Gap(8),
                    Info("从 GitHub 下载 Whisper small 约 485 MiB，用于本地影片预译和边译边看。不会上传影片或声音。需要额外内存和处理时间。"),
                    U.Gap(12),U.Row(new UIElement[]{U.Btn("返回",General),null,U.Btn("下载并启用",()=>GetHearing(null),"primary")},0,8,0)));
            },"active",null,33);
            LocalInput.Bind(install,p=>{var dir=FilmHearing.LocalSource(p)?p:Path.GetDirectoryName(p);GetHearing(dir);},s=>Note(s,true));
            return Card(Pair("影视增强识别",install,126),U.Gap(4),Info(ready?"本地文件可使用更大的识别模型。实时字幕仍用标准模式。":local!=null?"已找到本机模型，校验后直接使用。":"约 485 MiB，适合嘈杂或多人对话。可拖入模型文件夹。"));
        }
        async void GetHearing(string path){
            if(left||copying!=null||FilmHearing.Installing||ResourceStore.Relocating)return;
            FilmHearing.Installing=true;
            var op=copying=new CancellationTokenSource();
            Body(Card(U.Line("正在准备影视增强识别",15,U.Main,true),U.Gap(10),U.Btn("取消",op.Cancel)));
            string result;bool bad=false;
            try{
                await Task.Run(()=>FilmHearing.Install(path,op.Token,x=>Dispatcher.BeginInvoke(new Action(delegate{if(!left&&copying==op)Note("Whisper small   "+(int)(100*x)+"%");}))));
                opt.BetterFilm=true;ui.PersistDesk();result="影视增强识别已启用";
            }catch(OperationCanceledException){result="已取消";}
            catch{result="准备失败，请检查网络、模型文件或磁盘空间。";bad=true;}
            finally{copying=null;op.Dispose();FilmHearing.Installing=false;}
            if(!left){General();Note(result,bad);}
        }
    }
}