// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using Microsoft.Win32;
namespace YiShi {
    internal static class Locations {
        internal const string Release="1.0.0";
        internal static bool Local(string path){
            try{
                if(String.IsNullOrWhiteSpace(path)||path.Length>200 || !System.Text.RegularExpressions.Regex.IsMatch(path,@"^[A-Za-z]:[\\/]"))return false;
                string p=Path.GetFullPath(path);
                if(p.IndexOfAny(Path.GetInvalidPathChars())>=0 || p.Substring(2).Contains(":"))return false;
                if(new DriveInfo(Path.GetPathRoot(p)).DriveType==DriveType.Network)return false;
                if(File.Exists(p) && (File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)return false;
                for(var d=new DirectoryInfo(p);d!=null;d=d.Parent)if(d.Exists && (d.Attributes&FileAttributes.ReparsePoint)!=0)return false;
                return true;
            }catch{return false;}
        }
        internal static string SettingsRoot{get{
            return Package.Installed && !Package.Preview?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"YiShi"):
                AppDomain.CurrentDomain.BaseDirectory;
        }}
        internal static string DefaultHome{get{return Path.GetFullPath(Path.Combine(SettingsRoot,Package.Installed&&!Package.Preview?"Resources":"资源",Release));}}
        internal static string Current{
            get{
                try{
                    string file=Path.Combine(SettingsRoot,"resources.path");
                    if(File.Exists(file) && new FileInfo(file).Length<=1536){
                        string full=File.ReadAllText(file).Trim();
                        if(Local(full)&&Path.GetFileName(full)==Release)return Path.GetFullPath(full);
                    }
                }catch{}
                return DefaultHome;
            }
        }
        internal static string Under(string selected){
            if(!Local(selected))throw new IOException("请选择本地磁盘上的文件夹");
            string path=Path.GetFullPath(selected).TrimEnd('\\');
            if(Path.GetFileName(path)==Release)path=Path.GetDirectoryName(path);
            if(Path.GetFileName(path)!="一式资源")path+=@"\一式资源";
            path=Path.Combine(path,Release);
            if(path.Length>138 || !Local(path))throw new IOException("请选择路径较短的本地目录");
            return path;
        }
        internal static void PointTo(string root,string path){
            if(!Local(path)||Path.GetFileName(path)!=Release)throw new IOException("资源位置不可用");
            Directory.CreateDirectory(root);string file=Path.Combine(root,"resources.path");
            var temp=Path.Combine(root,Guid.NewGuid().ToString("N")+".path.tmp");
            try{
                File.WriteAllText(temp,path,new UTF8Encoding(false));
                if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
        internal static bool Same(string a,string b){return String.Equals(Path.GetFullPath(a).TrimEnd('\\'),Path.GetFullPath(b).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase);}
    }
    internal static partial class ResourceStore {
        internal static volatile bool Relocating;
        static void Replicate(string src,string target,CancellationToken stop){
            Directory.CreateDirectory(target);
            foreach(var file in Directory.EnumerateFiles(src)){
                stop.ThrowIfCancellationRequested();
                if(Link(file))throw new IOException("不复制链接");
                string dest=Path.Combine(target,Path.GetFileName(file));
                using(var input=File.OpenRead(file))
                using(var output=new FileStream(dest,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    var buffer=new byte[1024*1024];int n;
                    while((n=input.Read(buffer,0,buffer.Length))!=0){stop.ThrowIfCancellationRequested();output.Write(buffer,0,n);}
                }
            }
            foreach(var dir in Directory.EnumerateDirectories(src)){
                if(Link(dir))throw new IOException("不复制链接");
                Replicate(dir,Path.Combine(target,Path.GetFileName(dir)),stop);
            }
        }
        internal static void StageCopy(string next,CancellationToken stop,Action<string> progress){
            if(!Locations.Local(next)||Path.GetFileName(next)!=Locations.Release)throw new IOException("请选择本地目录");
            if(Locations.Same(Home,next))return;
            if((next+"\\").StartsWith(Home+"\\",StringComparison.OrdinalIgnoreCase) ||
                (Home+"\\").StartsWith(next+"\\",StringComparison.OrdinalIgnoreCase))throw new IOException("请选择资源目录之外的位置");
            Directory.CreateDirectory(next);
            string test=Path.Combine(next,".write-"+Guid.NewGuid().ToString("N"));
            using(var f=new FileStream(test,FileMode.CreateNew,FileAccess.Write,FileShare.None,4096,FileOptions.DeleteOnClose))f.WriteByte(0);
            var list=Packs.Where(p=>Has(p.Id)).ToArray();
            long need=list.Where(p=>!Directory.Exists(Path.Combine(next,p.Id))).Sum(p=>p.Size)+FilmTools.MigrationSize(next)+FilmHearing.Size(next)+(Directory.Exists(Path.Combine(next,CudaKit.Key))?0:CudaKit.InstalledBytes);
            if(new DriveInfo(Path.GetPathRoot(next)).AvailableFreeSpace<need+1024*1024)throw new IOException("磁盘空间不足");
            foreach(var part in list){
                stop.ThrowIfCancellationRequested();
                string src=Folder(part.Id),dest=Path.Combine(next,part.Id);
                if(progress!=null)progress(part.Name);
                if(Directory.Exists(dest)){
                    if(Link(dest)||!Inventory(dest,part)||File.ReadAllText(Path.Combine(dest,".ready"))!=part.Hash)
                        throw new IOException("目标已有不匹配的资源，请换一个目录");
                    continue;
                }
                if(!Directory.Exists(src)||Link(src)||!Inventory(src,part))throw new IOException("原资源不完整");
                string stage=Path.Combine(next,".copy-"+Guid.NewGuid().ToString("N"));
                try{
                    Replicate(src,stage,stop);
                    if(!Inventory(stage,part)||File.ReadAllText(Path.Combine(stage,".ready"))!=part.Hash)throw new IOException("复制校验失败");
                    Directory.Move(stage,dest);
                }finally{
                    if(Directory.Exists(stage)&&!Link(stage)&&Locations.Same(Path.GetDirectoryName(stage),next)
                        &&Path.GetFileName(stage).StartsWith(".copy-"))Directory.Delete(stage,true);
                }
            }
            FilmTools.CopyInstalled(next,stop,progress);
            FilmHearing.Migrate(next,stop,progress);
            CudaKit.Migrate(next,stop,progress);
        }
        internal static void SwitchHome(string next){
            lock(gate){
                Locations.PointTo(Locations.SettingsRoot,next);
                Home=next;
                var state=ReadState();ready.Clear();ready.UnionWith(state);
            }
        }
    }
    internal static class SignInLaunch {
        const string PathKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
        static string KeyName{get{return Package.Preview?"YiShi.Trial":"YiShi";}}
        static string Command{get{return "\""+System.Reflection.Assembly.GetExecutingAssembly().Location+"\" --startup";}}
#if DEV
        internal static bool FakeEnabled;
        internal static void EnableAt(string exe){FakeEnabled=true;}
        internal static bool Active{get{return FakeEnabled;}}
        internal static void Set(bool on){FakeEnabled=on;}
#else
        internal static void EnableAt(string exe){
            if(!File.Exists(exe)||!Locations.Local(exe))throw new IOException();
            using(var key=Registry.CurrentUser.CreateSubKey(PathKey))key.SetValue(KeyName,"\""+Path.GetFullPath(exe)+"\" --startup",RegistryValueKind.String);
        }
        internal static bool Active{get{
            try{using(var key=Registry.CurrentUser.OpenSubKey(PathKey))return key!=null && String.Equals(key.GetValue(KeyName) as string,Command,StringComparison.OrdinalIgnoreCase);}catch{return false;}
        }}
        internal static void Set(bool on){
            using(var key=Registry.CurrentUser.CreateSubKey(PathKey)){
                if(on)key.SetValue(KeyName,Command,RegistryValueKind.String);
                else if(String.Equals(key.GetValue(KeyName) as string,Command,StringComparison.OrdinalIgnoreCase))key.DeleteValue(KeyName,false);
            }
            if(Active!=on)throw new IOException("未能更新自启选项");
        }
#endif
    }
}
