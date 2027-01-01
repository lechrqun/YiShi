// SPDX-License-Identifier: GPL-3.0-only
// Resource-only downloads. Sizes, SHA-256 and file destinations are compiled
// into this client. No executable or service configuration from a manifest.
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Threading;
using System.Globalization;
using System.Reflection;
using System.IO.Compression;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace YiShi {
    internal sealed class NetworkProblem : IOException {
        internal NetworkProblem(string text):base(text){}
    }
    internal sealed class ResourceChoice {
        internal static bool NetworkOnly;
        internal readonly string Local;
        internal readonly HashSet<string> Files;
        internal readonly bool Problem;
        internal ResourceChoice(string path=null){
            Local=path??(Package.Preview&&!NetworkOnly?ResourceShelf.Current:null);
            try{Files=ResourceShelf.Contents(Local);}
            catch{Files=new HashSet<string>();Problem=true;}
        }
        internal string For(Module p){return Files.Contains(p.Id)?Local:null;}
        internal long Required(IEnumerable<Module> items){return items.Sum(p=>OnlineMedia.Required(p,For(p)));}
        internal long Needed(Module p){string local=For(p);return local==null?OnlineMedia.Pending(p):p.Bytes;}
        internal string Description(IEnumerable<Module> items){
            var list=items.ToArray();
            int local=list.Count(p=>For(p)!=null);
            long total=Required(list);
            if(total==0)return "本地安装 · 无需联网";
            return (local==0?"联网下载 ":"本地复用 "+local+" 组 · 再下载 ")+ResourceStore.Bytes(total);
        }
    }
    internal static partial class OnlineMedia {
        internal const string Root="https://github.com/lechrqun/YiShi-Resources/releases/download/resources-1.0.0/";
        internal const string Terms="https://github.com/lechrqun/YiShi-Resources/blob/main/notices/Supertonic-3-OpenRAIL.txt";
        internal static void ReadTerms(){
            string license=Path.Combine(SetupFlow.Root,@"notices\Supertonic-3-OpenRAIL.txt");
            try{
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(File.Exists(license)?license:Terms){UseShellExecute=true});
            }catch{System.Windows.MessageBox.Show("请查看随附的 notices 文件夹中的 Supertonic-3-OpenRAIL.txt。","一式 · 多语朗读许可");}
        }
        internal sealed class Asset {
            internal string Name,Hash,Url,Alternate;
            internal long Length;
            internal Asset(string[] columns){
                Name=columns[1];Length=long.Parse(columns[2],CultureInfo.InvariantCulture);Hash=columns[3];
                if(Length<1||Hash.Length!=64||Hash.Any(ch=>!Uri.IsHexDigit(ch))||Path.GetFileName(Name)!=Name)
                    throw new InvalidDataException();
                Url=columns[0]=="wheel"?columns[4]:Root+Name;
                if(!Allowed(new Uri(Url)))throw new InvalidDataException();
                if(columns[0]!="wheel"&&columns.Length>4){
                    long id;
                    if(!long.TryParse(columns[4],NumberStyles.None,CultureInfo.InvariantCulture,out id)||id<1)throw new InvalidDataException();
                    Alternate="https://api.github.com/repos/lechrqun/YiShi-Resources/releases/assets/"+columns[4];
                }
            }
        }
        static readonly Dictionary<string,Asset> assets=new Dictionary<string,Asset>();
        static readonly List<Asset> wheels=new List<Asset>();
        static readonly List<string[]> extras=new List<string[]>();
        static OnlineMedia(){
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("YiShi.online"))
            using(var text=new StreamReader(stream)){
                string line;
                while((line=text.ReadLine())!=null){
                    if(line=="")continue;
                    var f=line.Split('\t');
                    if(f[0]=="file"){extras.Add(f);continue;}
                    var item=new Asset(f);
                    if(f[0]=="wheel")wheels.Add(item);else assets.Add(f[0],item);
                }
            }
            if(assets.Count!=40 || wheels.Count!=2 || extras.Count!=7)throw new InvalidDataException();
            foreach(string[] part in extras)
                if(!Package.Relative(part[1])||!part[1].StartsWith("engine/")||!part[1].EndsWith(".dll")||
                  !wheels.Any(w=>w.Hash==part[4])||part[3].Length!=64)throw new InvalidDataException();
        }
        internal static Asset Archive(Module p){
            var a=assets[p.Id];
            if(p.Id!="core"&&(p.Hash!=a.Hash||p.Bytes!=a.Length||p.Filename!=a.Name))throw new InvalidDataException();
            return a;
        }
        internal static long Bytes(Module m){return Archive(m).Length+(m.Id=="core"?wheels.Sum(w=>w.Length):0);}
        internal static string Status(Module item,string source,double share,bool compact){
            string name=item.Id=="voice-zh-plus"?"中文自由朗读":item.Name;
            if(share>=.67)return "校验与安装 "+name;
            bool online=source==null||Thin(item,source);
            long bytes=online?Bytes(item):item.Bytes;
            long position=(long)Math.Round(share*bytes/.67);
            string amount=bytes<1048576?ResourceStore.Bytes(position):
                (position/1048576d).ToString("0.0",CultureInfo.InvariantCulture)+" / "+(bytes/1048576d).ToString("0.0",CultureInfo.InvariantCulture)+" MiB";
            return (online?(compact?"下载 ":"联网下载 "):"读取 ")+name+"  "+amount;
        }
        internal static string CoreFile {get{return assets["core"].Name;}}
        internal static bool Thin(Module p,string source){
            return p.Id=="core"&&source!=null&&Directory.Exists(source)&&!File.Exists(Path.Combine(source,p.Filename))
                &&File.Exists(Path.Combine(source,CoreFile));
        }
        internal static long Required(Module p,string source){
            if(source==null)return Bytes(p);
            if(!Thin(p,source))return 0;
            return wheels.Where(w=>!File.Exists(Path.Combine(source,w.Name))).Sum(w=>w.Length);
        }
        internal static long Pending(Module p){
            long used=0;
            foreach(var a in new[]{Archive(p)}.Concat(wheels.Where(w=>p.Id=="core"))){
                try{
                    var f=new FileInfo(Path.Combine(ResourceStore.Home,".resume",a.Hash.Substring(0,24)+".part"));
                    if(f.Exists && f.Length<=a.Length && (f.Attributes&FileAttributes.ReparsePoint)==0)used+=f.Length;
                }catch{}
            }
            return Bytes(p)-used;
        }
        internal static long AddedBytes {get{return extras.Sum(e=>long.Parse(e[2],CultureInfo.InvariantCulture));}}
        internal static int AddedCount {get{return extras.Count;}}
        internal static bool Allowed(Uri uri){
            if(uri==null||!uri.IsAbsoluteUri||uri.Scheme!="https"||!uri.IsDefaultPort||uri.UserInfo!="")return false;
            string host=uri.DnsSafeHost.ToLowerInvariant();
            if(host=="developer.download.nvidia.com")return uri.AbsoluteUri==CudaKit.Url;
            return HuggingFace(host)||host=="github.com"||host=="release-assets.githubusercontent.com"||
                host=="objects.githubusercontent.com"||host=="files.pythonhosted.org"||host=="api.github.com";
        }
        [StructLayout(LayoutKind.Sequential)]
        struct FileStats {
            internal uint attr,createLow,createHigh,accessLow,accessHigh,writeLow,writeHigh,serial,sizeHigh,sizeLow,links,indexHigh,indexLow;
        }
        [DllImport("kernel32.dll",SetLastError=true)] static extern bool GetFileInformationByHandle(SafeFileHandle handle,out FileStats info);
        static string PathFor(Asset a){
            var dir=Path.Combine(ResourceStore.Home,".resume");
            if(!Locations.Local(dir))throw new IOException("资源目录不可用");
            Directory.CreateDirectory(dir);
            if(!Locations.Local(dir))throw new IOException("资源目录不可用");
            return Path.Combine(dir,a.Hash.Substring(0,24)+".part");
        }
        internal static bool Check(Stream f,long length,string hash,CancellationToken ct){
            if(f.Length!=length)return false;
            f.Position=0;var b=new byte[262144];
            using(var h=SHA256.Create()){
                int n;
                while((n=f.Read(b,0,b.Length))>0){
                    ct.ThrowIfCancellationRequested();h.TransformBlock(b,0,n,b,0);
                }
                h.TransformFinalBlock(b,0,0);f.Position=0;
                return String.Equals(BitConverter.ToString(h.Hash).Replace("-",""),hash,StringComparison.OrdinalIgnoreCase);
            }
        }
        static void RetryPause(int attempt,CancellationToken token){
            if(token.WaitHandle.WaitOne(Math.Min(attempt,3)*800))token.ThrowIfCancellationRequested();
        }
        static bool HuggingFace(string host){return host=="huggingface.co"||host.EndsWith(".huggingface.co",StringComparison.Ordinal)||host.EndsWith(".hf.co",StringComparison.Ordinal);}
        static bool Route(string host,Uri next){
            if(!Allowed(next))return false;
            if(host=="developer.download.nvidia.com"||next.Host=="developer.download.nvidia.com")return host==next.Host;
            if(HuggingFace(host)||HuggingFace(next.Host))return HuggingFace(host)&&HuggingFace(next.Host);
            if(host=="files.pythonhosted.org")return next.Host=="files.pythonhosted.org";
            return next.Host!="files.pythonhosted.org";
        }
#if DEV
        internal static Action<Asset,FileStream,CancellationToken,Action<double>> Simulate;
        internal static long ResumeBytes(Module m){var file=PathFor(Archive(m));return File.Exists(file)?new FileInfo(file).Length:0;}
#endif
        static void Append(Asset item,FileStream file,CancellationToken token,Action<double> progress,int attempt){
#if DEV
            if(Simulate!=null){Simulate(item,file,token,progress);return;}
#endif
            if(ServicePointManager.SecurityProtocol!=0)
                ServicePointManager.SecurityProtocol|=SecurityProtocolType.Tls12;
            if(attempt==0 && item.Length-file.Length>=16L*1024*1024 && item.Url.StartsWith(Root,StringComparison.Ordinal)){
                try{ReadAhead(item,file,token,progress);return;}
                catch(WebException){token.ThrowIfCancellationRequested();}
            }
            var address=new Uri(attempt%2==1&&item.Alternate!=null?item.Alternate:item.Url);byte[] buffer=new byte[131072];
            for(int hop=0;hop<6;hop++){
                token.ThrowIfCancellationRequested();
                long from=file.Length;
                var req=(HttpWebRequest)WebRequest.Create(address);
                req.UserAgent="YiShi/1.0.0 (resource download)";
                req.Accept="application/octet-stream";req.AutomaticDecompression=DecompressionMethods.None;
                req.Timeout=30000;req.ReadWriteTimeout=45000;req.AllowAutoRedirect=false;
                req.UseDefaultCredentials=false;req.PreAuthenticate=false;
                req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.BypassCache);
                if(from>0)req.AddRange(from);
                using(var cancel=token.Register(req.Abort)){
                    try{
                        using(var response=(HttpWebResponse)req.GetResponse()){
                            int status=(int)response.StatusCode;
                            if(status==301||status==302||status==303||status==307||status==308){
                                Uri next;
                                if(!Uri.TryCreate(address,response.Headers["Location"],out next)||!Route(address.Host,next))throw new InvalidDataException();
                                address=next;continue;
                            }
                            if(status==200 && from!=0){file.SetLength(0);from=0;}
                            if(status==206){
                                var expected="bytes "+from.ToString(CultureInfo.InvariantCulture)+"-"+
                                    (item.Length-1).ToString(CultureInfo.InvariantCulture)+"/"+item.Length.ToString(CultureInfo.InvariantCulture);
                                if(response.Headers["Content-Range"]!=expected){file.SetLength(0);throw new WebException("Invalid range");}
                            }else if(status!=200)throw new WebException();
                            if(response.ContentLength>=0&&response.ContentLength!=item.Length-from)throw new WebException("Incomplete response");
                            file.Position=from;
                            using(var stream=response.GetResponseStream()){
                                while(file.Position<item.Length){
                                    token.ThrowIfCancellationRequested();int n;
                                    try{n=stream.Read(buffer,0,buffer.Length);}
                                    catch(IOException e){throw new WebException("Interrupted response",e);}
                                    if(n<=0)throw new WebException("Incomplete download");
                                    if(n>item.Length-file.Position)throw new InvalidDataException();
                                    file.Write(buffer,0,n);progress((double)file.Position/item.Length);
                                }
                            }
                            token.ThrowIfCancellationRequested();return;
                        }
                    }catch(WebException ex){
                        var http=ex.Response as HttpWebResponse;
                        if(http!=null&&(int)http.StatusCode==416)file.SetLength(0);
                        if(ex.Response!=null)ex.Response.Dispose();
                        token.ThrowIfCancellationRequested();throw;
                    }
                }
            }
            throw new WebException("Redirect limit");
        }
        // Only use a pinned digest to name this temporary file, verify its
        // identity and exclusive handle before appending or resetting it.
        internal static void WithVerified(Asset item,CancellationToken token,Action<double> progress,Action<FileStream> read){
            string cache=PathFor(item);bool remove=false;
            if(!Locations.Local(cache))throw new IOException("资源缓存不可用");
            try{
                using(var f=new FileStream(cache,FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None,131072,FileOptions.SequentialScan)){
                    FileStats info;
                    if(!GetFileInformationByHandle(f.SafeFileHandle,out info)||info.links!=1||(info.attr&0x400)!=0)
                        throw new IOException("资源缓存不可用");
                    if(f.Length>item.Length)f.SetLength(0);
                    for(int verify=0;verify<2;verify++){
                        token.ThrowIfCancellationRequested();
                        progress((double)f.Length/item.Length);
                        int attempts=0;
                        while(f.Length<item.Length){
                            token.ThrowIfCancellationRequested();
                            try{Append(item,f,token,progress,attempts+verify);if(f.Length!=item.Length)throw new WebException();}
                            catch(WebException){
                                token.ThrowIfCancellationRequested();
                                if(++attempts>=4){
                                    string service=item.Url==CudaKit.Url?"NVIDIA":HuggingFace(new Uri(item.Url).Host)?"Hugging Face":item.Url.StartsWith(Root)?"GitHub 资源库":"PyPI 运行库";
                                    throw new NetworkProblem(service+"连接失败。已保留进度，可重试或选择本地资源包。");
                                }
                                RetryPause(attempts,token);
                            }
                        }
                        f.Flush();token.ThrowIfCancellationRequested();
                        if(Check(f,item.Length,item.Hash,token)){
                            token.ThrowIfCancellationRequested();read(f);remove=true;return;
                        }
                        f.SetLength(0);
                    }
                    remove=true;throw new InvalidDataException();
                }
            }finally{
                if(remove)try{
                    File.Delete(cache);
                    string dir=Path.GetDirectoryName(cache);
                    if(Locations.Local(dir))Directory.Delete(dir,false);
                }catch{}
            }
        }
        static void UseAsset(Asset a,string source,CancellationToken ct,Action<double> progress,Action<FileStream> read){
            string file=source==null?null:Path.Combine(source,a.Name);
            if(file==null||!File.Exists(file)){WithVerified(a,ct,progress,read);return;}
            if(!Locations.Local(file)||(File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
            using(var local=File.OpenRead(file)){
                if(!Check(local,a.Length,a.Hash,ct))throw new InvalidDataException();
                progress(1);read(local);
            }
        }
        internal static void Fetch(Module p,string dest,CancellationToken ct,Action<double> progress,Action<Stream> read,string source=null){
            var main=Archive(p);
            long total=Bytes(p);
            double ratio=(double)main.Length/total;
            UseAsset(main,source,ct,x=>progress(x*ratio*.67),delegate(FileStream stream){
                long offset=main.Length;
                if(p.Id=="core")foreach(var wheel in wheels){
                    ct.ThrowIfCancellationRequested();
                    UseAsset(wheel,source,ct,x=>progress(.67*(offset+x*wheel.Length)/total),delegate(FileStream bundle){
                        using(var z=new ZipArchive(bundle,ZipArchiveMode.Read,true)){
                            foreach(var part in extras.Where(e=>e[4]==wheel.Hash)){
                                ct.ThrowIfCancellationRequested();
                                var entry=z.GetEntry(part[5]);long n=long.Parse(part[2],CultureInfo.InvariantCulture);
                                if(entry==null||entry.Length!=n||n>3000000)throw new InvalidDataException();
                                string path=Path.Combine(dest,part[1].Replace('/','\\'));
                                Directory.CreateDirectory(Path.GetDirectoryName(path));
                                using(var output=new FileStream(path,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
                                    using(var input=entry.Open())input.CopyTo(output);
                                    if(!Check(output,n,part[3],ct))throw new InvalidDataException();
                                }
                            }
                        }
                    });
                    offset+=wheel.Length;
                }
                ct.ThrowIfCancellationRequested();read(stream);
            });
        }
    }
}
