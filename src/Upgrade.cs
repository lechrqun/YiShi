// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Diagnostics;

namespace YiShi {
    internal static partial class ExistingTrial {
        static string FromShortcut(string file){
            try{
                if(!File.Exists(file)||!Locations.Local(file))return null;
                string exe=UserShortcut.Read(file);
                return String.Equals(Path.GetFileName(exe),"一式.exe",StringComparison.OrdinalIgnoreCase)?Path.GetDirectoryName(exe):null;
            }catch{return null;}
        }
        internal static bool Known(string root){
            string data,name;return Match(root,out data,out name);
        }
        internal static string BaseChoice(string input){
            string path=(input??"").Trim().Trim('"').Replace('/','\\');
            if(path.Length==3 && path[1]==':' && path[2]=='\\' && Locations.Local(path))
                return Path.Combine(path,"一式");
            return path.TrimEnd('\\');
        }
        internal static string NormalizeChoice(string input){
            string path=BaseChoice(input);
            if(path.Length==0)return "";
            if(String.Equals(Path.GetFileName(path),"一式.exe",StringComparison.OrdinalIgnoreCase) && File.Exists(path))
                path=Path.GetDirectoryName(path);
            if(!Locations.Local(path))return path;
            path=Path.GetFullPath(path);
            if(!File.Exists(Path.Combine(path,"一式.exe")) && !File.Exists(Path.Combine(path,"preview.tag"))){
                var child=Path.Combine(path,"一式");
                if(Known(child) || (Path.GetFileName(path)=="一式" && Path.GetDirectoryName(path)==Path.GetPathRoot(path)))return child;
            }
            return path;
        }
        internal static string Problem(string app){
            if(!Locations.Local(app))return "请选择本地磁盘上的一式安装目录。";
            if(!File.Exists(Path.Combine(app,"一式.exe")))return "该位置已有其他文件。请选含一式.exe 的安装目录，或另选空目录。";
            if(!File.Exists(Path.Combine(app,"resources.path")))return "未找到原资源位置记录。请选择已安装的一式目录，不要选安装包或解压目录。";
            if(new[]{"bridge.py","preview.tag","preview.origin","files.sha256"}.Any(n=>!File.Exists(Path.Combine(app,n))))
                return "该目录缺少一式安装文件。为保护数据，未执行覆盖。";
            return "无法核对该程序版本或资源位置。原目录未改动，请核对一式.exe 与 resources.path。";
        }
        internal static string SelectFolder(string folder){
            folder=NormalizeChoice(folder);
            if(!Locations.Local(folder))throw new ArgumentException("请选择本地软件目录");
            if(File.Exists(Path.Combine(folder,"一式.exe")) || File.Exists(Path.Combine(folder,"preview.tag")) ||
                File.Exists(Path.Combine(folder,"resources.path")) || !Directory.Exists(folder) || !Directory.EnumerateFileSystemEntries(folder).Any())return folder;
            return Path.Combine(folder,"一式");
        }
        internal static string Target(string folder){
            folder=BaseChoice(folder);
            if(Locations.Local(folder)&&Path.GetFileName(folder.TrimEnd('\\'))==Locations.Release)return Path.GetFullPath(folder.TrimEnd('\\'));
            var existing=Path.Combine(folder,Locations.Release);
            if(Locations.Local(existing)&&Directory.Exists(existing) && ResourceStore.Packs.Any(p=>File.Exists(Path.Combine(existing,p.Id,".ready"))))return existing;
            return Locations.Under(folder);
        }
        internal static bool InUse(string root){
            var exe=Path.Combine(root,"一式.exe");
            foreach(var p in Process.GetProcessesByName("一式")){
                using(p){try{if(Locations.Same(p.MainModule.FileName,exe))return true;}catch{}}
            }
            try{using(var f=File.Open(exe,FileMode.Open,FileAccess.ReadWrite,FileShare.None)){}}
            catch{return true;}
            return false;
        }
        internal static string FindInstall(string desktop,IEnumerable<string> paths){
            foreach(var app in paths)if(!String.IsNullOrEmpty(app)&&Known(app))return app;
            if(Directory.Exists(desktop)){
                try{
                    var links=Directory.GetFiles(desktop,"一式*.lnk").Where(f=>System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(f),@"^一式( \(\d+\))?\.lnk$",System.Text.RegularExpressions.RegexOptions.IgnoreCase));
                    foreach(var f in links.OrderBy(x=>x.Length).Take(40)){
                        var target=FromShortcut(f);
                        if(target!=null&&Known(target))return target;
                    }
                }catch{}
            }
            return null;
        }
        internal static string FindActive(){
#if DEV
            return null;
#else
            var running=new List<string>();
            foreach(var p in Process.GetProcessesByName("一式")){
                using(p){try{running.Add(Path.GetDirectoryName(p.MainModule.FileName));}catch{}}
            }
            running.Add(LastApp());
            string desktop=null;
            try{desktop=UserShortcut.Desktop();}catch{}
            return FindInstall(desktop,running);
#endif
        }
    }
    internal static partial class SetupFlow {
        internal static void CheckIdentity(string app,string data,string expected=null){
            Validate(app,data,true);
            string recorded,version;
            if(!ExistingTrial.Match(app,out recorded,out version)||!Locations.Same(recorded,data))
                throw new ArgumentException("原资源位置已改变，请重新选择已安装的一式。");
            if(expected!=null&&version!=expected)throw new ArgumentException("检测到程序版本已改变，请重新打开安装包。");
        }
        internal static void CheckUpgrade(string app,string data){
            CheckIdentity(app,data);
            if(ExistingTrial.InUse(app))throw new ArgumentException("一式尚未释放安装目录。未替换文件，请稍后重试。");
        }
        internal static string Previous;
        static void MoveEntry(string src,string dst){
            if(Directory.Exists(src))Directory.Move(src,dst);else File.Move(src,dst);
        }
        // Only swap validated installations on the same volume. No user data enters the temporary shell.
        internal static void Swap(string stage,string app,string data,bool keep){
            CheckUpgrade(app,data);
            string parent=Path.GetDirectoryName(app);
            string backup=Path.Combine(parent,"一式-更新前-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,5));
            var shell=new HashSet<string>(Payload,StringComparer.OrdinalIgnoreCase);
            shell.UnionWith(new[]{"preview.tag","preview.origin","preview.runtime","resources.path","files.sha256","notices"});
            if(keep)CudaKit.PreviousOrigin(app,stage);
            var carry=new List<string>();
            if(keep)foreach(string entry in Directory.GetFileSystemEntries(app)){
                string name=Path.GetFileName(entry);
                if(name.Equals("preview.source",StringComparison.OrdinalIgnoreCase)&&File.Exists(Path.Combine(stage,name)))continue;
                if(shell.Contains(name)||!Locations.Local(entry)||(!Directory.Exists(entry)&&Package.UnsafeExtra.Contains(Path.GetExtension(name))))continue;
                if((File.GetAttributes(entry)&FileAttributes.ReparsePoint)!=0)continue;
                carry.Add(name);
            }
            var moved=new Stack<string>();
            Directory.Move(app,backup);
            bool switched=false;
            try{
                Directory.Move(stage,app);switched=true;
                foreach(string name in carry){
                    MoveEntry(Path.Combine(backup,name),Path.Combine(app,name));moved.Push(name);
                }
                Previous=backup;
            }catch{
                while(moved.Count>0){
                    var entry=moved.Pop();
                    MoveEntry(Path.Combine(app,entry),Path.Combine(backup,entry));
                }
                if(switched)Directory.Move(app,stage);
                Directory.Move(backup,app);
                throw;
            }
        }
    }
}
