// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using Microsoft.Win32;

namespace YiShi {
    internal sealed class MissingPack:IOException {
        internal readonly string Id;
        internal MissingPack(Module item):base("缺少「"+item.Name+"」，请选择含此项的资源 ZIP 或 Resources 文件夹。"){Id=item.Id;}
    }

    // Preview builds are movable. Only an indexed, hash-pinned inner resource is ever
    // opened. We never execute, unpack, or trust a setup file contained in an imported ZIP.
    internal static class ResourceShelf {
        static string choice;
        static readonly string[] subdirs={"Resources","六测资源","五测资源","四测资源"};
        internal static readonly string[] prefix={"Resources/","六测资源/","五测资源/","四测资源/",""};
        internal static string Default {
            get{
                var normal=Path.GetFullPath(Path.Combine(SetupFlow.Origin,@"..\Resources"));
                if(PackFolder(normal))return normal;
                var basePath=Path.GetDirectoryName(SetupFlow.Origin.TrimEnd('\\'));
                if(!String.IsNullOrEmpty(basePath))foreach(string rel in new[]{@"本机离线备用\Resources",@"..\本机离线备用\Resources",@"..\..\本机离线备用\Resources"}){
                    string nearby=Path.GetFullPath(Path.Combine(basePath,rel));
                    if(Locations.Local(nearby)&&PackFolder(nearby))return nearby;
                }
                return normal;
            }
        }
        internal static string Current {
            get{
                if(!String.IsNullOrEmpty(choice))return choice;
                try{
                    string p=Path.Combine(SetupFlow.Root,"preview.source");
                    if(File.Exists(p)&&new FileInfo(p).Length<=1500){
                        string path=File.ReadAllText(p).Trim();
                        if(Locations.Local(path) && (Directory.Exists(path)||File.Exists(path)))return path;
                    }
                }catch{}
                return Default;
            }
        }
        static bool Archive(string path){
            return !String.IsNullOrEmpty(path)&&path.EndsWith(".zip",StringComparison.OrdinalIgnoreCase)&&File.Exists(path);
        }
        static bool PackFolder(string path){
            return Directory.Exists(path)&&(File.Exists(Path.Combine(path,OnlineMedia.CoreFile))||ResourceStore.Packs.Any(p=>File.Exists(Path.Combine(path,p.Filename))));
        }
        static string Normalize(string path){
            if(String.IsNullOrEmpty(path))throw new DirectoryNotFoundException();
            path=Path.GetFullPath(path);
            if(!Locations.Local(path))throw new ArgumentException("请选择本机目录或未改名的资源 ZIP。");
            if(Archive(path)){
                if(String.Equals(Path.GetFileName(path),OnlineMedia.CoreFile,StringComparison.OrdinalIgnoreCase)||ResourceStore.Packs.Any(p=>String.Equals(p.Filename,Path.GetFileName(path),StringComparison.OrdinalIgnoreCase)))
                    return Path.GetDirectoryName(path);
                return path;
            }
            if(!Directory.Exists(path))throw new DirectoryNotFoundException();
            if(PackFolder(path))return path;
            foreach(var dir in subdirs){
                string child=Path.Combine(path,dir);
                if(Locations.Local(child)&&PackFolder(child))return child;
            }
            throw new DirectoryNotFoundException();
        }
        internal static string Select(string path,bool persist){
            string normalized=Normalize(path);
            var available=Contents(normalized);
            if(available.Count==0)throw new InvalidDataException("没有找到本版本支持的资源。");
            if(persist)Remember(SetupFlow.Root,normalized);
            choice=normalized;ResourceChoice.NetworkOnly=false;
            return normalized;
        }
        internal static void Remember(string app,string selected){
            if(String.IsNullOrEmpty(selected)||!Locations.Local(selected))return;
            string path=Path.Combine(app,"preview.source");
            string temp=Path.Combine(app,".origin-"+Guid.NewGuid().ToString("N")+".tmp");
            try{
                File.WriteAllText(temp,selected,new UTF8Encoding(false));
                if(File.Exists(path)){
                    if(!Locations.Local(path))throw new IOException();
                    File.Replace(temp,path,null);
                }else File.Move(temp,path);
            }finally{if(File.Exists(temp))File.Delete(temp);}
        }
        static ZipArchiveEntry Entry(ZipArchive zip,Module item){
            if(zip.Entries.Count>256)throw new InvalidDataException();
            foreach(string pre in prefix){
                var e=zip.GetEntry(pre+item.Filename);
                if(e!=null)return e;
            }
            return null;
        }
        internal static HashSet<string> Contents(string source){
            var ids=new HashSet<string>();
            if(String.IsNullOrEmpty(source)||!Locations.Local(source))return ids;
            if(Archive(source)){
                using(var z=ZipFile.OpenRead(source)){
                    foreach(var p in ResourceStore.Packs){
                        var e=Entry(z,p);
                        if(e!=null){
                            if(e.Length!=p.Bytes)throw new InvalidDataException();
                            ids.Add(p.Id);
                        }
                    }
                }
            }else if(Directory.Exists(source)){
                foreach(var p in ResourceStore.Packs){
                    string f=Path.Combine(source,p.Filename);
                    long size=p.Bytes;
                    if(OnlineMedia.Thin(p,source)){f=Path.Combine(source,OnlineMedia.CoreFile);size=OnlineMedia.Archive(p).Length;}
                    if(!File.Exists(f))continue;
                    if((File.GetAttributes(f)&FileAttributes.ReparsePoint)!=0 || new FileInfo(f).Length!=size)
                        throw new InvalidDataException();
                    ids.Add(p.Id);
                }
            }
            return ids;
        }
        internal static void Require(IEnumerable<Module> list,string source){
            if(source==null)return;
            var have=Contents(source);
            foreach(var p in list)if(!have.Contains(p.Id))throw new MissingPack(p);
        }
        internal static Stream Open(Module item,string source,out IDisposable owner){
            owner=null;
            if(!Locations.Local(source))throw new MissingPack(item);
            if(Archive(source)){
                var zip=ZipFile.OpenRead(source);
                try{
                    var e=Entry(zip,item);
                    if(e==null)throw new MissingPack(item);
                    if(e.Length!=item.Bytes)throw new InvalidDataException();
                    var stream=e.Open();owner=zip;return stream;
                }catch{zip.Dispose();throw;}
            }
            string file=Path.Combine(source,item.Filename);
            if(!File.Exists(file))throw new MissingPack(item);
            if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
            return File.OpenRead(file);
        }
        internal static void Pick(Window owner,Action<string> use,Action<string> fail){
            try{
                var dialog=new OpenFileDialog{Title=I18n.T("选择一式分享 ZIP，或打开 Resources 选择其中任一组件"),Filter="一式分享包或资源 ZIP|*.zip",CheckFileExists=true};
                if((owner==null?dialog.ShowDialog():dialog.ShowDialog(owner))==true)use(dialog.FileName);
            }catch{fail("无法打开文件选择框，也可直接拖入资源目录或 ZIP。");}
        }
        internal static string Explain(Exception ex){
            if(ex is NetworkProblem || ex is MissingPack)return ex.Message;
            if(ex is DirectoryNotFoundException || ex is FileNotFoundException)return "未找到资源。请选含资源的分享 ZIP 或 Resources 文件夹。";
            if(ex is InvalidDataException)return "文件不完整或校验失败，已停止安装。可选「仅用网络」重试或更换资源包。";
            if(ex is UnauthorizedAccessException)return "没有读写权限。请将资源和安装位置改到当前账户可用的目录。";
            if(ex is PathTooLongException)return "路径过长，请选择更短的本地目录。";
            if(ex is IOException){
                int code=ex.HResult&0xffff;
                if(code==112||code==39||ex.Message.Contains("空间不足"))return "磁盘空间不足，请释放空间或更换位置。";
                if(code==32||code==33)return "文件被占用。请关闭正在使用它的应用后再试。";
                if(ex.Message.StartsWith("目标已有")||ex.Message.StartsWith("软件目录"))return ex.Message;
            }
            if(ex is ArgumentException)return "请选择本机上的分享 ZIP 或 Resources 文件夹。";
            return "无法读写资源，请检查位置、权限和文件占用。";
        }
    }
}
