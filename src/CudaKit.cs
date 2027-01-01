// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using U=YiShi.StudioUI;

namespace YiShi {
    // The redistributable stays private to this user's selected resource root.
    // Neither the DLL loader search path nor any system setting is changed.
    internal static partial class CudaKit {
        internal const string Key="cuda-blas-12";
        internal const string Prefix="libcublas-windows-x86_64-12.8.4.1-archive";
        internal const string Url="https://developer.download.nvidia.com/compute/cuda/redist/libcublas/windows-x86_64/libcublas-windows-x86_64-12.8.4.1-archive.zip";
        const string Digest="57a470112cec7e112c95253dde8b3c7184d795dbd92b0bde77a4cb7f8c94c8aa";
        internal static readonly OnlineMedia.Asset Zip=new OnlineMedia.Asset(new[]{"wheel",Prefix+".zip","563660944",Digest,Url});
        static readonly string[] Rel={"bin/cublas64_12.dll","bin/cublasLt64_12.dll","LICENSE"};
        static readonly long[] Sizes={113716224,674667520,63021};
        static readonly string[] Hashes={"9513540e4ec4c51ee9e7304138c2cc255c29a8c181f9e80c38efa25738becd99","b199d1ff892a81b7fd3d57ba1781549609b41500b36008fef326038393ad46c7","e2c71babfd18a8e69542dd7e9ca018f9caa438094001a58e6bc4d8c999bf0d07"};
        static readonly object gate=new object();
        internal static volatile bool Installing,Disabled;

#if DEV
        internal static string Fixture=null;
#endif
        internal static bool Driver{get{return File.Exists(Path.Combine(Environment.SystemDirectory,"nvcuda.dll"));}}
        internal static string Folder{get{
#if DEV
            if(Fixture!=null)return Fixture;
#endif
            return Linked?linked:Owned;
        }}
        internal static bool Ready{get{return Linked||Present(Folder);}}
        internal static long Size{get{return Sizes.Sum();}}
        internal static long InstalledBytes{get{return Managed?Size:0;}}
        internal static bool Present(string dir){
            try{
                string tag=Path.Combine(dir,".ready");
                if(!Locations.Local(tag)||!File.Exists(tag)||new FileInfo(tag).Length>96||File.ReadAllText(tag)!=Digest)return false;
                for(int i=0;i<Rel.Length;i++){
                    string p=Path.Combine(dir,Path.GetFileName(Rel[i]));
                    if(!Locations.Local(p)||new FileInfo(p).Length!=Sizes[i])return false;
                }
                return true;
            }catch{return false;}
        }
        static void Copy(Stream input,string path,int i,CancellationToken ct,Action<double> report){
            byte[] buffer=new byte[262144];long wrote=0;
            using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
                int n;
                while((n=input.Read(buffer,0,buffer.Length))>0){
                    ct.ThrowIfCancellationRequested();wrote+=n;
                    if(wrote>Sizes[i])throw new InvalidDataException();
                    output.Write(buffer,0,n);report((double)wrote/Sizes[i]);
                }
                output.Position=0;
                if(!DigestMatches(output,Sizes[i],Hashes[i],ct))throw new InvalidDataException();
            }
        }
        internal static void Migrate(string root,CancellationToken ct,Action<string> progress){
            if(!Managed)return;
            if(progress!=null)progress("复制听译显卡运行库");
            string dest=Path.Combine(root,Key);
            if(Directory.Exists(dest)){
                if(!Present(dest))throw new InvalidDataException();
                for(int i=0;i<Rel.Length;i++)
                    using(var f=File.OpenRead(Path.Combine(dest,Path.GetFileName(Rel[i]))))
                        if(!DigestMatches(f,Sizes[i],Hashes[i],ct))throw new InvalidDataException();
                return;
            }
            Stage(root,ct,delegate(string stage){
                for(int i=0;i<Rel.Length;i++){
                    string name=Path.GetFileName(Rel[i]);
                    using(var s=File.OpenRead(Path.Combine(Owned,name)))Copy(s,Path.Combine(stage,name),i,ct,x=>{});
                }
            });
        }
        static void Stage(string root,CancellationToken ct,Action<string> extract){
            if(!Locations.Local(root))throw new IOException();
            Directory.CreateDirectory(root);
            var final=Path.Combine(root,Key);
            var stage=Path.Combine(root,".cuda-"+Guid.NewGuid().ToString("N"));
            if(!Locations.Local(stage)||!Locations.Local(final)||Directory.Exists(stage))throw new IOException();
            Directory.CreateDirectory(stage);
            try{
                extract(stage);ct.ThrowIfCancellationRequested();
                File.WriteAllText(Path.Combine(stage,".ready"),Digest);
                if(!Present(stage))throw new InvalidDataException();
                if(Directory.Exists(final))throw new IOException("原有路径不完整，请更换资源位置");
                Directory.Move(stage,final);
            }finally{if(Directory.Exists(stage)&&Locations.Local(stage))Directory.Delete(stage,true);}
        }
        internal static void Install(string local,CancellationToken ct,Action<double> report){
            lock(gate){
                if(Ready){report(1);return;}
                var root=ResourceStore.Home;
                if(!Locations.Local(root))throw new IOException();
                if(new DriveInfo(Path.GetPathRoot(root)).AvailableFreeSpace<Size+(local==null?Zip.Length:0)+33554432)throw new IOException("磁盘空间不足");
                Action<FileStream> read=file=>{
                    file.Position=0;
                    using(var archive=new ZipArchive(file,ZipArchiveMode.Read,true)){
                        Stage(root,ct,delegate(string stage){
                            for(int i=0;i<Rel.Length;i++){
                                var entry=archive.GetEntry(Prefix+"/"+Rel[i]);
                                if(entry==null||entry.Length!=Sizes[i])throw new InvalidDataException();
                                long before=Sizes.Take(i).Sum();
                                using(var input=entry.Open())Copy(input,Path.Combine(stage,Path.GetFileName(Rel[i])),i,ct,
                                    x=>report(.8+.19*(before+Sizes[i]*x)/Size));
                            }
                        });
                    }
                };
                if(local==null)OnlineMedia.WithVerified(Zip,ct,x=>report(.8*x),read);
                else{
                    if(!Locations.Local(local))throw new IOException();
                    using(var file=File.OpenRead(local)){
                        if(!DigestMatches(file,Zip.Length,Digest,ct))throw new InvalidDataException();
                        read(file);
                    }
                }
                report(1);
            }
        }
    }
    internal sealed partial class Downloads {
        void EnableCuda(bool enabled){
            CudaKit.Disabled=!enabled;
            if(Preferences!=null)Preferences.DisableCuda=!enabled;
            if(Persist!=null)Persist();
            Build();Status(enabled?"已启用 · 下次开始通话或预译时自动检测显卡":"下次开始听译时使用 CPU · 运行库保留");
        }
        FrameworkElement CudaTile(){
            bool have=CudaKit.Ready,off=Preferences==null?CudaKit.Disabled:Preferences.DisableCuda;
            bool busy=CudaKit.Checking;
            string detail=!CudaKit.Driver?"未检测到 NVIDIA 驱动 · 继续使用 CPU":
                busy?(CudaKit.Completed>0?"本地校验与启用 · "+CudaKit.Completed+"%":"正在查找本机运行库"):
                have?(off?"已安装 · 当前使用 CPU":!LocalEngine.CurrentBudget().UseCuda?"已就绪 · 当前内存紧张，优先 CPU":CudaKit.Linked?"自动复用 · 未额外占用资源盘":"已就绪 · 自动加速通话和影片预译"):
                off?"已关闭 · 可重新检测本机":CudaKit.Note!=""?CudaKit.Note:"本机未找到匹配库 · 可选下载";
            return Tile("听译显卡加速",detail,CudaKit.Linked?"本机已有":Caption(have?CudaKit.Size:CudaKit.Zip.Length),
                busy?"检测中":have?(off?"启用":"关闭"):CudaKit.Driver?(off?"启用":"下载安装"):"说明",delegate{
                if(CudaKit.Checking){Status("正在本地校验 "+CudaKit.Completed+"%，完成后自动启用。");return;}
                if(have){EnableCuda(off);return;}
                if(!CudaKit.Driver){Status("需要兼容的 NVIDIA 独显与驱动，当前使用 CPU。人物语音加速可单独设置。");return;}
                if(off){
                    EnableCuda(true);CudaKit.Detect(delegate{Dispatcher.BeginInvoke(new Action(RefreshCuda));});Build();return;
                }
                AskCuda(null);
            },have);
        }
        internal void RefreshCuda(){
            if(exiting||closing||active!=null||micPage!=null||art||!IsVisible)return;
            if(footer!=null && footer.Children.Count==1)return;
            Build();
        }
        void AskCuda(string path){
            if(CudaKit.Ready){EnableCuda(true);return;}
            Ask("安装听译显卡加速？",(path==null?"优先复用本机文件，缺少时从 NVIDIA 官网下载约 538 MiB":"校验本地 NVIDIA 运行库")+"，仅安装到资源目录。使用 cuBLAS 12.8 需接受 NVIDIA CUDA 许可，显存不足自动用 CPU。",path==null?"同意并安装":"同意并导入",()=>FetchCuda(path),true,delegate{
                try{Process.Start(new ProcessStartInfo("https://docs.nvidia.com/cuda/archive/12.8.1/eula/index.html"){UseShellExecute=true});}catch{Status("请在浏览器中打开 NVIDIA CUDA 许可页面");}
            });
        }
        async void FetchCuda(string path){
            if(active!=null||ResourceStore.Relocating||CudaKit.Installing||CudaKit.Checking)return;
            if(CudaKit.Ready){EnableCuda(true);return;}
            var cancel=active=new CancellationTokenSource();var ct=cancel.Token;
            CudaKit.Installing=true;footer.Children.Clear();scroll.IsEnabled=choices.IsEnabled=false;
            note=U.Line("正在校验听译显卡运行库",13,U.Main,true);
            progress=new ProgressBar{Minimum=0,Maximum=1,Height=7,Foreground=Ink.B(U.Accent)};
            footer.Children.Add(U.Row(new UIElement[]{U.Stack(note,U.Gap(6),progress),null,U.Btn("取消",cancel.Cancel,"alert",null,34)},0,12,92));
            string error=null;
            try{
                var watch=Stopwatch.StartNew();
                download=Task.Run(()=>CudaKit.Acquire(path,ct,x=>{
                    if(x<1&&watch.ElapsedMilliseconds<100)return;
                    watch.Restart();Dispatcher.BeginInvoke(new Action(delegate{
                        if(active!=cancel||exiting)return;
                        progress.Value=x;note.Text=(x<.80&&path==null?"下载中":"校验与安装")+" · NVIDIA cuBLAS   "+(int)(100*x)+"%";
                    }));
                }),ct);
                await download;
            }catch(OperationCanceledException){error="已取消，保留下载进度";}
            catch(InvalidDataException){error="显卡运行库校验失败，请使用原始官方 ZIP。";}
            catch(NetworkProblem e){error=e.Message;}
            catch(IOException e){error=e.Message=="磁盘空间不足"?"资源盘空间不足，建议留出 1.5 GiB。":"请检查资源目录和可用空间，当前仍可用 CPU。";}
            catch{error="运行库未安装，仍可使用 CPU。";}
            finally{CudaKit.Installing=false;cancel.Dispose();download=null;active=null;}
            if(exiting)return;
            if(closing){Close();return;}
            if(error!=null){Build();Status(error,true);}else EnableCuda(true);
        }
    }
}
