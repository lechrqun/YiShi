// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Linq;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Net;
using System.Threading;
using System.Security.Cryptography;
using System.Reflection;

namespace YiShi {
    internal sealed class Module {
        internal readonly string Id,Hash;
        internal readonly long Bytes,Size;
        internal readonly int Count;
        internal Module(string data){
            var fields=data.Split('\t');
            Id=fields[0];Bytes=long.Parse(fields[1]);Size=long.Parse(fields[2]);Count=int.Parse(fields[3]);Hash=fields[4];
        }
        internal string Filename {get{return "YiShi-1.0.0-"+Id+".zip";}}
        internal bool IsArt {get{return Id=="stars" || Id=="classic" || Id.StartsWith("pet");}}
        internal string Name{get{
            switch(Id){
                case "core":return "离线引擎与词典";
                case "pair":return "中英双向翻译";
                case "voice-en":return "英语朗读";case "voice-zh":return "中文朗读";case "voice-zh-plus":return "中文自由朗读 · 可选";
                case "ocr-en":return "英语识屏";case "ocr-cjk":return "中日识屏";
                case "ocr-eslav":return "俄乌识屏";case "ocr-ko":return "韩语识屏";case "ocr-latin":return "拉丁字母识屏";
                case "listen":return "语音识别";
                case "multi":return "多语种翻译";
                case "poly":return "多语种朗读";
                case "stars":return "星图与神祇";
                case "classic":return "经典主题";
                default:if(Id.StartsWith("lang-"))return Language.Label(Id.Substring(5))+"词表";return Friends.Names[Id=="pet9"?Friends.Noel:Id[3]-'0'];
            }
        }}
        internal string Note{get{
            switch(Id){
                case "core":return "运行环境、文本检测和本地词典";
                case "pair":return "英语与简繁中文互译";
                case "voice-en":return "男女声朗读、发音示范与通话播送";
                case "voice-zh":return "简繁共用，含四个场景角色和基础朗读";
                case "voice-zh-plus":return "中文朗读与多语通话人物音色 · 需额外内存";
                case "listen":return "影视听译、通话收音、跟读与口语识别";
                case "multi":return "增加日、韩、法、德等 12 种语言";
                case "poly":return "另外 12 种语音，使用前需同意单独许可";
                case "stars":return "仲夏夜花神、尼克斯、塔罗星盘与神级魂环";
                case "classic":return "水墨、山水、剑与星图等 12 种外观";
                default:if(Id.StartsWith("ocr-"))return "提取图片和屏幕中的文字";if(Id.StartsWith("lang-"))return "常用界面术语与菜单翻译";return Id=="pet9"?"驯鹿立绘、动作与圣诞配乐":"角色立绘、动作与悬浮球图标";
            }
        }}
    }
    internal static partial class ResourceStore {
        static readonly string App=AppDomain.CurrentDomain.BaseDirectory;
#if DEV
        static readonly bool Fixture=File.Exists(Path.Combine(App,@"engine\python.exe")) && !Package.Preview;
#else
        static readonly bool Fixture=false;
#endif
        internal static string Home=Locations.Current;
        static string Folder(string id){return Path.Combine(Home,id);}
        internal static readonly Module[] Packs=Load();
        static Module[] Load(){
            using(var raw=Assembly.GetExecutingAssembly().GetManifestResourceStream("YiShi.resources")){
                if(raw==null)return new Module[0];
                using(var input=new StreamReader(raw))return input.ReadToEnd().Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(row=>new Module(row)).ToArray();
            }
        }
        internal static Module Item(string id){return Packs.First(p=>p.Id==id);}
        internal static string Bytes(long n){return n>0 && n<104858?Math.Max(1,Math.Ceiling(n/1024d))+" KiB":n>=1073741824?(n/1073741824d).ToString("0.00")+" GiB":(n/1048576d).ToString("0.0")+" MiB";}
        static readonly object gate=new object();
        static readonly HashSet<string> ready=ReadState();
        internal static HashSet<string> ReadState(string root=null){
            var set=new HashSet<string>();
            foreach(var p in Packs){
                try{
                    string dir=Path.Combine(root??Home,p.Id),marker=Path.Combine(dir,".ready");
                    if(File.Exists(marker) && !Link(dir) && !Link(marker) && File.ReadAllText(marker)==p.Hash &&
                       Inventory(dir,p))set.Add(p.Id);
                }catch{}
            }
            return set;
        }
        static bool Link(string path){return (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0;}
        static bool Inventory(string dir,Module p){
            int count=0;long size=0;
            var stack=new Stack<string>();stack.Push(dir);
            while(stack.Count>0){
                foreach(var entry in new DirectoryInfo(stack.Pop()).EnumerateFileSystemInfos()){
                    if((entry.Attributes&FileAttributes.ReparsePoint)!=0)return false;
                    if(entry is DirectoryInfo){stack.Push(entry.FullName);continue;}
                    if(entry.Name==".ready")continue;
                    count++;size+=((FileInfo)entry).Length;
                }
            }
            return count==p.Count && size==p.Size;
        }
        internal static int InstalledCount {get{return Packs.Count(p=>Has(p.Id));}}
        internal static bool Has(string id){lock(gate)return Fixture || ready.Contains(id);}
        static void Mark(string id,bool on){lock(gate){if(on)ready.Add(id);else ready.Remove(id);}}
        internal static bool Foreign(string a,string b){return Wave.Extra(a) || Wave.Extra(b);}
        internal static string Script(string lang){
            switch(lang){
                case "zh":case "zt":case "ja":return "ocr-cjk";
                case "ko":return "ocr-ko";
                case "ru":case "uk":return "ocr-eslav";
                case "en":return "ocr-en";
                default:return "ocr-latin";
            }
        }
        internal static string[] Pair(string a,string b){
            var list=new List<string>{"core","lang-"+a,"lang-"+b,Script(a),Script(b)};
            if(Foreign(a,b))list.Add("multi");else if(a=="en" || b=="en")list.Add("pair");
            return list.Distinct().ToArray();
        }
        internal static string[] TextFor(string code){
            return new[]{"core","lang-"+code,Script(code),Wave.Extra(code)?"multi":"pair"};
        }
        internal static string[] SpeechFor(string lang){
            return new[]{"core","lang-"+lang,Wave.Extra(lang)?"poly":lang=="en"?"voice-en":"voice-zh"};
        }
        internal static string[] Lite {get{return TextFor("en").Concat(TextFor("zh")).Concat(TextFor("zt")).Distinct().ToArray();}}
        internal static string[] Starter {get{return Lite.Concat(SpeechFor("zh")).Concat(SpeechFor("en")).Distinct().ToArray();}}
        internal static string[] Standard {get{return Packs.Where(p=>!p.IsArt && p.Id!="voice-zh-plus").Select(p=>p.Id).ToArray();}}
        internal static string[] Complete {get{return Packs.Select(p=>p.Id).ToArray();}}
        internal static string Interpreter {get{return Path.Combine(Fixture?App:Folder("core"),@"engine\python.exe");}}
        internal static string VoiceFile(string relative){
            if(Fixture)return Path.Combine(App,@"models\voice",relative);
            if(relative.StartsWith(@"poly\"))return Path.Combine(Folder("poly"),relative.Substring(5));
            if(relative=="wordnet.zip")return Path.Combine(Folder("core"),@"models\voice",relative);
            return Path.Combine(Folder(relative.StartsWith("tts")?"voice-en":"voice-zh"),relative);
        }
        internal static string MotionDir(int id){return Fixture?Path.Combine(App,"motion"):Folder("pet"+id);}
        internal static Stream Art(string name){
            var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream(name);
            if(stream!=null)return stream;
            string file=name.Substring("YiShi.".Length);
            string pack=file.StartsWith("Portrait.")?"pet"+file[9]:file=="SnowLetter.wav"?"pet9":
                file.EndsWith("Muse.png")?"stars":"classic";
            if(!Has(pack) || !Package.Relative(file))return null;
            return File.OpenRead(Path.Combine(Folder(pack),file));
        }
        internal static string ForStyle(string id){
            if(id==Magic.OriginId)return null;
            int k=Friends.Index(id);
            return k<0?"classic":Friends.Local(k)?null:k==Friends.Noel?"pet9":Friends.Cel(k)?"pet"+k:"stars";
        }
        internal static bool OwnsStyle(string id){
            var need=ForStyle(id);
            return need==null || Has(need);
        }
        internal static IEnumerable<Module> Resolve(IEnumerable<string> ids){
            var need=new HashSet<string>(ids);
            if(need.Contains("voice-zh-plus")){
                need.Add("voice-zh");
                if(!Has("lang-zt") && !need.Contains("lang-zt"))need.Add("lang-zh");
            }
            if(Packs.Any(p=>need.Contains(p.Id) && !p.IsArt))need.Add("core");
            if(need.Any(id=>!Packs.Any(p=>p.Id==id)))throw new ArgumentException("Unknown resource");
            return Packs.Where(m=>need.Contains(m.Id) && !Has(m.Id));
        }
        internal static string Blocker(string id){
            if(id=="voice-zh" && Has("voice-zh-plus"))return "请先移除中文自由朗读组件";
            if(id=="core" && Packs.Any(p=>!p.IsArt && p.Id!="core" && Has(p.Id)))return "请先移除使用引擎的其他语言、语音和词表组件";
            return null;
        }
        static void PrepareHome(){
            Directory.CreateDirectory(Home);
            if(Link(Home) || Link(Directory.GetParent(Home).FullName))throw new IOException("资源目录不可用");
        }
        // Only remove directories with our own exact inventory and install
        // record. The user's source files, settings and album never live here.
        internal static void Remove(Module p){
            if(Relocating)throw new IOException("正在复制资源");
            if(Blocker(p.Id)!=null)throw new InvalidOperationException();
            string dir=Folder(p.Id);
            PrepareHome();
            if(!Has(p.Id) || Link(dir) || !Inventory(dir,p) || File.ReadAllText(Path.Combine(dir,".ready"))!=p.Hash)
                throw new IOException("资源目录已改变");
            string old=Path.Combine(Home,".remove-"+Guid.NewGuid().ToString("N"));
            Directory.Move(dir,old);Mark(p.Id,false);
            try{Directory.Delete(old,true);}
            catch{Directory.Move(old,dir);Mark(p.Id,Inventory(dir,p));throw;}
        }
        internal static string PreviewSource {get{return ResourceShelf.Current;}}
        static void Expand(Module item,Stream archive,string folder,bool thin,CancellationToken cancel,Action<double> progress){
            var buffer=new byte[262144];
            int expected=item.Count-(thin?OnlineMedia.AddedCount:0);
            long targetBytes=item.Size-(thin?OnlineMedia.AddedBytes:0);
            using(var zip=new ZipArchive(archive,ZipArchiveMode.Read,true)){
                if(zip.Entries.Count!=expected)throw new InvalidDataException();
                long done=0;
                foreach(var file in zip.Entries){
                    cancel.ThrowIfCancellationRequested();
                    if(!Package.Relative(file.FullName)||file.Length>targetBytes-done)throw new InvalidDataException();
                    var target=Path.Combine(folder,file.FullName.Replace('/',Path.DirectorySeparatorChar));
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    using(var read=file.Open())
                    using(var write=new FileStream(target,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                        int n;
                        while((n=read.Read(buffer,0,buffer.Length))>0){
                            cancel.ThrowIfCancellationRequested();
                            done+=n;if(done>targetBytes)throw new InvalidDataException();
                            write.Write(buffer,0,n);progress(.67+.33*done/targetBytes);
                        }
                    }
                }
                if(done!=targetBytes)throw new InvalidDataException();
            }
            if(!Inventory(folder,item))throw new InvalidDataException();
        }
        // The executable pins each archive digest, size and entry count. No
        // downloaded manifest can redirect file writes or authorize new code.
        internal static void Install(Module p,string local,CancellationToken cancel,Action<double> progress){
            if(Relocating)throw new IOException("正在复制资源");
            if(Has(p.Id))return;
            PrepareHome();
            var drive=new DriveInfo(Path.GetPathRoot(Home));
            if(drive.AvailableFreeSpace<(local==null?OnlineMedia.Pending(p):p.Bytes)+p.Size+16777216)throw new IOException("磁盘空间不足");
            var temp=Path.Combine(Home,".install-"+Guid.NewGuid().ToString("N"));
            var dest=Folder(p.Id);
            var buffer=new byte[262144];
            Directory.CreateDirectory(temp);
            try{
                cancel.ThrowIfCancellationRequested();
                if(local==null||OnlineMedia.Thin(p,local)){
                    OnlineMedia.Fetch(p,temp,cancel,progress,stream=>Expand(p,stream,temp,p.Id=="core",cancel,progress),local);
                }else using(var archive=new FileStream(temp+".part",FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,65536,FileOptions.DeleteOnClose)){
                    IDisposable owner;
                    var input=ResourceShelf.Open(p,local,out owner);
                    using(owner)
                    using(input)
                    using(var sum=SHA256.Create()){
                        int n;long done=0;
                        while((n=input.Read(buffer,0,buffer.Length))>0){
                            cancel.ThrowIfCancellationRequested();
                            if((done+=n)>p.Bytes)throw new InvalidDataException();
                            sum.TransformBlock(buffer,0,n,buffer,0);
                            archive.Write(buffer,0,n);progress(.67*done/p.Bytes);
                        }
                        sum.TransformFinalBlock(buffer,0,0);
                        if(done!=p.Bytes || !String.Equals(BitConverter.ToString(sum.Hash).Replace("-",""),p.Hash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
                    }
                    archive.Position=0;
                    Expand(p,archive,temp,false,cancel,progress);
                }
                cancel.ThrowIfCancellationRequested();
                File.WriteAllText(Path.Combine(temp,".ready"),p.Hash);
                if(Directory.Exists(dest)){
                    if(Link(dest))throw new IOException();
                    Directory.Move(dest,Path.Combine(Home,".previous-"+p.Id+"-"+Guid.NewGuid().ToString("N")));
                }
                Directory.Move(temp,dest);Mark(p.Id,true);
            }finally{if(Directory.Exists(temp))Directory.Delete(temp,true);}
        }
    }
}
