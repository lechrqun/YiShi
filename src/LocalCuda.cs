// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using U=YiShi.StudioUI;

namespace YiShi {
    internal static partial class CudaKit {
        static volatile string linked;
        internal static volatile string Note="";
        internal static volatile int Completed;
        static readonly object discovery=new object();
        static CancellationTokenSource lookup;
        static Task worker;
        internal static bool Checking{get{lock(discovery)return lookup!=null;}}
        internal static bool Linked{get{return linked!=null && Libraries(linked);}}
        internal static string Owned{get{return Path.Combine(ResourceStore.Home,Key);}}
        internal static bool Managed{get{return Present(Owned);}}
        internal static bool Libraries(string path){
            try{
                if(String.IsNullOrEmpty(path))return false;
                for(int i=0;i<2;i++){
                    var file=Path.Combine(path,Path.GetFileName(Rel[i]));
                    if(!File.Exists(file)||!Locations.Local(file)||new FileInfo(file).Length!=Sizes[i])return false;
                }
                return true;
            }catch{return false;}
        }
        static bool DigestMatches(Stream file,long expected,string hash,CancellationToken ct){
            if(file.Length!=expected)return false;
            file.Position=0;
            var buf=new byte[262144];
            using(var sha=new SHA256Cng()){
                int count;
                while((count=file.Read(buf,0,buf.Length))!=0){
                    ct.ThrowIfCancellationRequested();
                    sha.TransformBlock(buf,0,count,buf,0);
                }
                sha.TransformFinalBlock(buf,0,0);file.Position=0;
                return String.Equals(hash,BitConverter.ToString(sha.Hash).Replace("-",""),StringComparison.OrdinalIgnoreCase);
            }
        }
        static bool VerifiedDirectory(string dir,CancellationToken ct){
            if(!Libraries(dir))return false;
            try{
                for(int i=0;i<2;i++)
                    using(var f=File.OpenRead(Path.Combine(dir,Path.GetFileName(Rel[i]))))
                        if(!DigestMatches(f,Sizes[i],Hashes[i],ct))return false;
                return true;
            }catch(OperationCanceledException){throw;}catch{return false;}
        }
        static void Add(List<string> dirs,string path,params string[] child){
            if(String.IsNullOrWhiteSpace(path))return;
            try{
                foreach(string sub in child)path=Path.Combine(path,sub);
                if(path.Length<4||path[1]!=':'||path.IndexOf(':',2)>=0)return;
                path=Path.GetFullPath(path).TrimEnd('\\');
                if(path.Length<=3 || dirs.Exists(s=>String.Equals(s,path,StringComparison.OrdinalIgnoreCase)))return;
                if(Locations.Local(path)&&Directory.Exists(path))dirs.Add(path);
            }catch{}
        }
        // Fixed locations only. No recursive scan and never add a discovered path to PATH.
        static void Near(List<string> dirs,string root){
            if(String.IsNullOrEmpty(root))return;
            Add(dirs,root);
            foreach(string rel in new[]{"可选运行库","Resources",Key,Prefix+@"\bin",@"Resources\"+Key,@"Resources\1.0.0\"+Key,@"一式资源\1.0.0\"+Key,@"资源\1.0.0\"+Key})
                Add(dirs,root,rel);
        }
        static void OtherBuilds(List<string> dirs,string parent){
            try{
                if(String.IsNullOrEmpty(parent)||parent.Length<4||!Locations.Local(parent))return;
                int n=0;
                foreach(var entry in Directory.EnumerateDirectories(parent,"R?*")){
                    if(++n>64)break;
                    string shortName=Path.GetFileName(entry);
                    if(shortName.Length<2 || !Char.IsDigit(shortName[1]))continue;
                    Add(dirs,entry,"可选运行库");
                    Add(dirs,entry,"Resources",Key);
                }
            }catch{}
        }
        internal static List<string> Candidates(string origin,string app,string home,string shelf,bool system){
            var dirs=new List<string>();
            Near(dirs,home);Near(dirs,app);
            try{
                Near(dirs,Path.GetDirectoryName(home));
                Near(dirs,Path.GetDirectoryName(app.TrimEnd('\\')));
                string here=Path.GetDirectoryName(origin.TrimEnd('\\'));
                Near(dirs,here);
                if(!String.IsNullOrEmpty(here)){
                    var up=Path.GetDirectoryName(here);
                    Near(dirs,up);OtherBuilds(dirs,up);
                    if(!String.IsNullOrEmpty(up) && Path.GetFileName(here).StartsWith("YiShi-Setup",StringComparison.OrdinalIgnoreCase))
                        OtherBuilds(dirs,Path.GetDirectoryName(up));
                }
                if(!String.IsNullOrWhiteSpace(shelf)){
                    Near(dirs,shelf);
                    Near(dirs,Path.GetDirectoryName(shelf));
                }
            }catch{}
            if(system){
                Add(dirs,Locations.DefaultHome,Key);
                Add(dirs,Environment.SystemDirectory);
                Add(dirs,Environment.GetEnvironmentVariable("CUDA_PATH"),"bin");
                Add(dirs,Environment.GetEnvironmentVariable("CUDA_PATH_V12_8"),"bin");
                Add(dirs,Environment.GetEnvironmentVariable("CUDA_HOME"),"bin");
                Add(dirs,Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"NVIDIA GPU Computing Toolkit\CUDA\v12.8\bin");
                Add(dirs,home,@"core\engine\Lib\site-packages\nvidia\cublas\bin");
                foreach(string raw in (Environment.GetEnvironmentVariable("PATH")??"").Split(';')){
                    string x=raw.Trim().Trim('"');
                    if(x.EndsWith(@"\nvidia\cublas\bin",StringComparison.OrdinalIgnoreCase)||
                       x.EndsWith(@"\torch\lib",StringComparison.OrdinalIgnoreCase)||
                       x.EndsWith(@"\CUDA\v12.8\bin",StringComparison.OrdinalIgnoreCase))Add(dirs,x);
                }
            }
            return dirs;
        }
        internal static bool Discover(List<string> dirs,CancellationToken ct,Action<double> progress){
            lock(gate){
                if(Ready)return true;
                linked=null;
                foreach(var path in dirs){
                    ct.ThrowIfCancellationRequested();
                    if(!VerifiedDirectory(path,ct))continue;
                    linked=path;Note="已复用本机运行库，无需下载";return true;
                }
                foreach(var path in dirs){
                    ct.ThrowIfCancellationRequested();
                    string file=Path.Combine(path,Prefix+".zip");
                    if(!File.Exists(file)||!Locations.Local(file))continue;
                    try{
                        if(new FileInfo(file).Length!=Zip.Length){Note="已跳过不完整的本地包";continue;}
                        Note="本地校验与启用";
                        Install(file,ct,progress);Note="已从本机启用，无需下载";return true;
                    }catch(InvalidDataException){Note="本地版本或校验不符，未加载";}
                    catch(IOException){Note="发现本地包，请检查资源位置和空间";}
                    catch(UnauthorizedAccessException){Note="发现本地包，请检查资源目录权限";}
                }
                return false;
            }
        }
        // If a replacement installer was launched from another folder, keep
        // only the last locally verified search origin, never a DLL or ZIP.
        internal static void PreviousOrigin(string app,string stage){
            try{
                string previous=Path.Combine(app,"preview.origin");
                if(!Locations.Local(previous)||!File.Exists(previous)||new FileInfo(previous).Length>1500)return;
                string origin=File.ReadAllText(previous).Trim();
                if(!Locations.Local(origin)||!Directory.Exists(Path.GetDirectoryName(origin)))return;
                string dest=Path.Combine(stage,"preview.runtime");
                if(Locations.Local(dest)&&!File.Exists(dest))File.WriteAllText(dest,origin);
            }catch{}
        }
        static bool Search(CancellationToken ct,Action<double> progress){
            var dirs=Candidates(SetupFlow.Origin,SetupFlow.Root,ResourceStore.Home,ResourceShelf.Current,true);
            try{
                string prev=Path.Combine(SetupFlow.Root,"preview.runtime");
                if(Locations.Local(prev)&&File.Exists(prev)&&new FileInfo(prev).Length<1500){
                    string origin=File.ReadAllText(prev).Trim();
                    if(Locations.Local(origin)){
                        var parent=Path.GetDirectoryName(origin);
                        Near(dirs,parent);
                        OtherBuilds(dirs,Path.GetDirectoryName(parent));
                    }
                }
            }catch{}
            return Discover(dirs,ct,progress);
        }
        internal static void Detect(Action refresh){
            lock(discovery){
                if(Disabled||!Driver||Checking||Installing||ResourceStore.Relocating||Ready)return;
                Completed=0;Note="";
                var source=lookup=new CancellationTokenSource();
                worker=Task.Run(delegate{
                    try{Search(source.Token,x=>Completed=(int)(x*100));}
                    catch(OperationCanceledException){}
                    catch{Note="本机检测未完成，暂用 CPU";}
                    finally{
                        lock(discovery){lookup=null;source.Dispose();}
                        if(refresh!=null)try{refresh();}catch{}
                    }
                });
            }
        }
        internal static void AwaitLocal(){
            Task pending;
            lock(discovery){if(lookup==null)return;pending=worker;}
            // A first call during a local installation must not block behind
            // a slow disk indefinitely. CPU remains available meanwhile.
            try{pending.Wait(900);}catch{}
        }
        internal static void StopDetection(){
            Task pending;
            lock(discovery){if(lookup==null)return;lookup.Cancel();pending=worker;}
            try{pending.Wait(1800);}catch{}
        }
        internal static void Acquire(string file,CancellationToken ct,Action<double> progress){
            if(file==null && Search(ct,progress))return;
            Install(file,ct,progress);
        }
    }
}
