// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using U=YiShi.StudioUI;
namespace YiShi {
    internal static class ClientRelease {
        internal const string Number="1.0.0";
        internal const string Key="<RSAKeyValue><Modulus>ngeeicMDODX8JMYFsj/VIF8LvKBvS+zcFLEfgBDz+5xvjy8ASjOPhXmuxIDyPSsxwRQhYjSgqJtk9sYEIY4epeUYQZbo3LWLf7ZZtnnPwr5ZS3fha4zV4NSAs+6znQUUDSLXNBd0eFaWEWVMu4AB83cAKzMxaXZMjjvO8vqNAHpCLVLKcLHnubBekQZuh+JNhe2UDvKvCuLujbzLWObrYWOQd59P6fO0kJjA7KztGgWBH916eXbPGuekRjD63FUjWNDpPXYQue0IMysNcbqQPx9hLeexRKDIgCXzu2K4WJSFpIMl+3iduzo9kP6apOJG2vc6Q+G/dwWlF3jVvISWZxoPsm2CnJMyeQ9UANcqwWpdmeRYaMod7Zml7cPnHNTmpvyiD/A39Cs42EcsNR7QL8fOaAGgJ16dOXdmhu/8dnwXZyOMYQN/tp0mSBbXjbrNmVH1LI+jyExF+a3ToTPeZb++p2pzfo13zZT+7TXMpXLi9DgNX0qgrWC9WN9psiWV</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";
        internal const string Asset="YiShi-Windows-x64.update.zip";
        internal const string Repository="lechrqun/YiShi";
        internal static readonly Version Current=new Version(Number);
        internal static bool VersionTag(string tag,out Version v){
            v=null;return tag!=null&&Regex.IsMatch(tag,@"^v?\d{1,5}\.\d{1,5}\.\d{1,5}\z",RegexOptions.IgnoreCase)&&Version.TryParse(tag.TrimStart('v','V'),out v);
        }
        internal static string Parse(string json){
            var obj=new JavaScriptSerializer{MaxJsonLength=1024*1024}.Deserialize<Dictionary<string,object>>(json);
            object draft,pre,name; Version v;
            if(obj==null||!obj.TryGetValue("draft",out draft)||!false.Equals(draft)||
              !obj.TryGetValue("prerelease",out pre)||!false.Equals(pre)||!obj.TryGetValue("tag_name",out name)
              ||!VersionTag(name as string,out v)||v<=Current)return null;
            return (string)name;
        }
        internal static byte[] Read(string url,int max,Action<long,long> progress,CancellationToken cancel){
            for(int i=0;i<5;i++){
                var uri=new Uri(url);
                if(uri.Scheme!="https"||!uri.IsDefaultPort||uri.UserInfo!=""||
                   !(uri.Host=="api.github.com"||uri.Host=="github.com"||uri.Host=="release-assets.githubusercontent.com"||uri.Host=="objects.githubusercontent.com"))throw new InvalidDataException();
                var req=(HttpWebRequest)WebRequest.Create(uri);
                req.UserAgent="YiShi/"+Number;req.Timeout=14000;req.ReadWriteTimeout=20000;
                req.AllowAutoRedirect=false;req.UseDefaultCredentials=false;
                cancel.ThrowIfCancellationRequested();
                using(cancel.Register(req.Abort))
                using(var res=(HttpWebResponse)req.GetResponse()){
                    if((int)res.StatusCode>=300 && (int)res.StatusCode<=399){
                        url=new Uri(uri,res.Headers["Location"]).AbsoluteUri;continue;
                    }
                    if(res.StatusCode!=HttpStatusCode.OK||res.ContentLength>max)throw new InvalidDataException();
                    using(var input=res.GetResponseStream())using(var data=new MemoryStream()){
                        byte[] block=new byte[65536];int n;
                        while((n=input.Read(block,0,block.Length))>0){
                            cancel.ThrowIfCancellationRequested();
                            if(data.Length+n>max)throw new InvalidDataException();
                            data.Write(block,0,n);if(progress!=null)progress(data.Length,res.ContentLength);
                        }
                        if(res.ContentLength>=0 && data.Length!=res.ContentLength)throw new InvalidDataException();
                        return data.ToArray();
                    }
                }
            }
            throw new IOException();
        }
        internal static string Latest(){
            return Encoding.UTF8.GetString(Read("https://api.github.com/repos/"+Repository+"/releases/latest",1048576,null,CancellationToken.None));
        }
        internal static string Prefix(string tag){
            Version v;if(!VersionTag(tag,out v)||v<=Current)throw new InvalidDataException();
            return "https://github.com/"+Repository+"/releases/download/"+tag+"/"+Asset;
        }
        internal static string Hash(byte[] b){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(b)).Replace("-","").ToLowerInvariant();}
        internal static void Verify(string tag,byte[] zip,byte[] signature){
            Prefix(tag);
            if(zip.Length<1||zip.Length>67108864||signature.Length!=384)throw new InvalidDataException();
            using(var rsa=new RSACryptoServiceProvider()){
                rsa.PersistKeyInCsp=false;
                rsa.FromXmlString(Key);
                if(!rsa.VerifyData(Encoding.UTF8.GetBytes("YiShi/Windows-x64\n"+tag+"\n"+Hash(zip)),"SHA256",signature))
                    throw new InvalidDataException();
            }
        }
        internal static void Unpack(string tag,byte[] zip,byte[] sig,string stage){
            Verify(tag,zip,sig);
            if(!Locations.Local(stage)||Directory.Exists(stage))throw new IOException();
            Directory.CreateDirectory(stage);
            long total=0;var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using(var stream=new MemoryStream(zip))using(var z=new ZipArchive(stream,ZipArchiveMode.Read)){
                if(z.Entries.Count>1024)throw new InvalidDataException();
                foreach(var e in z.Entries){
                    string name=e.FullName;
                    if(!Package.Relative(name)||name.IndexOf('\\')>=0||!names.Add(name)||
                        name.Contains("/")&&!name.StartsWith("notices/")||e.Length>67108864||(total+=e.Length)>134217728)
                        throw new InvalidDataException();
                    string path=Path.GetFullPath(Path.Combine(stage,name));
                    if(!path.StartsWith(stage+"\\",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    using(var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))using(var input=e.Open()){
                        input.CopyTo(f);if(f.Length!=e.Length)throw new InvalidDataException();
                    }
                }
            }
            var exe=Path.Combine(stage,"一式.exe");
            if(!names.Contains("preview.tag")||!names.Contains("files.sha256")||names.Contains("options.json")||
                names.Contains("resources.path")||AssemblyName.GetAssemblyName(exe).Version.ToString(3)!=tag.TrimStart('v','V'))throw new InvalidDataException();
            CheckShell(stage);
        }
        static void CheckShell(string stage){
            using(var p=Process.Start(new ProcessStartInfo(Path.Combine(stage,"一式.exe"),"--verify"){UseShellExecute=false,WorkingDirectory=stage,CreateNoWindow=true})){
                if(!p.WaitForExit(25000)||p.ExitCode!=0)throw new InvalidDataException();
            }
        }
        internal static string Prepare(string tag,byte[] zip,byte[] sig){
            Verify(tag,zip,sig);
            string root=Path.Combine(new DirectoryInfo(SetupFlow.Root).Parent.FullName,"YiShi-update-"+Guid.NewGuid().ToString("N"));
            if(!Locations.Local(root)||Directory.Exists(root))throw new IOException();
            Directory.CreateDirectory(root);
            try{
                File.WriteAllBytes(Path.Combine(root,Asset),zip);
                File.WriteAllBytes(Path.Combine(root,Asset+".sig"),sig);
                File.Copy(Assembly.GetExecutingAssembly().Location,Path.Combine(root,"一式.exe"));
                return root;
            }catch{Discard(root);throw;}
        }
        internal static void Discard(string folder){
            try{
                if(!Locations.Local(folder)||!Locations.Same(new DirectoryInfo(folder).Parent.FullName,new DirectoryInfo(SetupFlow.Root).Parent.FullName)||!Regex.IsMatch(new DirectoryInfo(folder).Name,@"^YiShi-update-[a-f0-9]{32}$"))return;
                foreach(var name in new[]{Asset,Asset+".sig","一式.exe"}){
                    string file=Path.Combine(folder,name);
                    if(Locations.Local(file)&&File.Exists(file))try{File.Delete(file);}catch{}
                }
                Directory.Delete(folder,false);
            }catch{}
        }
        internal static void Launch(string folder,string tag){
            var root=SetupFlow.Root.TrimEnd('\\');
            Process.Start(new ProcessStartInfo(Path.Combine(folder,"一式.exe"),"--apply-update "+Process.GetCurrentProcess().Id+" "+tag+" \""+root+"\""){UseShellExecute=false,WorkingDirectory=folder}).Dispose();
        }
        #if DEV
        internal static Action<string> TestRestart;
#endif
        static void Restart(string app){
#if DEV
            if(TestRestart!=null){TestRestart(app);return;}
#endif
            Process.Start(new ProcessStartInfo(Path.Combine(app,"一式.exe"),"--settings"){WorkingDirectory=app,UseShellExecute=false}).Dispose();
        }
        internal static int Apply(string[] args){
            string app=null,stage=null;bool stopped=false;
            try{
                if(args.Length!=4 || !Regex.IsMatch(new DirectoryInfo(SetupFlow.Root).Name,@"^YiShi-update-[a-f0-9]{32}$"))return 13;
                app=args[3];string data,version;
                if(!ExistingTrial.Match(app,out data,out version) || !Locations.Same(app,Path.GetFullPath(app)) ||
                   !File.ReadAllBytes(Assembly.GetExecutingAssembly().Location).SequenceEqual(File.ReadAllBytes(Path.Combine(app,"一式.exe"))))return 14;
                string input=Path.Combine(SetupFlow.Root,Asset);
                if(new FileInfo(input).Length>67108864 || new FileInfo(input+".sig").Length!=384)throw new InvalidDataException();
                var zip=File.ReadAllBytes(input);var sig=File.ReadAllBytes(input+".sig");
                Verify(args[2],zip,sig);
                try{
                    using(var old=Process.GetProcessById(int.Parse(args[1]))){
                        if(!old.HasExited&&!old.WaitForExit(60000))throw new IOException();
                    }
                }catch(ArgumentException){}
                stopped=true;
                SetupFlow.CheckUpgrade(app,data);
                stage=Path.Combine(Path.GetDirectoryName(app),".yishi-next-"+Guid.NewGuid().ToString("N"));
                Unpack(args[2],zip,sig,stage);
                Locations.PointTo(stage,data);
                File.Copy(Path.Combine(app,"preview.origin"),Path.Combine(stage,"preview.origin"));
                SetupFlow.Swap(stage,app,data,true);
                Restart(app);
                return 0;
            }catch(Exception error){
#if DEV
                Console.WriteLine(error);
#else
                System.Diagnostics.Debug.WriteLine(error.GetType().Name);
                MessageBox.Show("更新未完成。请检查网络和安装目录，稍后重试。旧数据已保留。","一式");
#endif
                if(stopped&&app!=null&&File.Exists(Path.Combine(app,"一式.exe")))try{Restart(app);}catch{}
                return 15;
            }
#if !DEV
            finally{Discard(SetupFlow.Root);}
#endif
        }
    }

    internal sealed partial class Controller {
        Window updateView;
        bool CanUpdateNow(){
            return !InputLease.Pending&&!leavingForSetup&&(Room==null||!Room.UpdateInUse)&&(desk==null||!desk.UpdatingBlocked)&&!On&&!Busy&&!Picker.IsVisible&&!Menu.Touring&&!ResourceStore.Relocating&&!FilmHearing.Installing&&!CudaKit.Installing&&!CudaKit.Checking&&!FilmTools.Installing&&!VirtualMic.Busy
                &&(downloads==null||!downloads.Busy)&&Pad==null&&!Writer.Active&&(Room==null||!Room.MediaLocked)&&!closed;
        }
        internal void CheckClient(bool automatic){
            if(updateView!=null){updateView.Activate();return;}
            if(Menu.Face.Checking||closed)return;
            Menu.Face.Checking=true;Menu.Face.CanVisit=false;
            Menu.Face.UpdateStatus=I18n.T("正在连接 GitHub 查询正式版…");Sync();
            Task.Run(delegate{
                string text,tag=null;bool visit=false;
                try{
                    string json=ClientRelease.Latest();tag=ClientRelease.Parse(json);
                    text=ReleaseInfo.Interpret(json,out visit);
                }catch(WebException e){
                    using(var r=e.Response as HttpWebResponse)text=r!=null&&r.StatusCode==HttpStatusCode.NotFound?"软件暂无公开正式版。":"无法连接 GitHub，请稍后再试。";
                }catch{text="无法读取版本信息，请稍后再试。";}
                After(delegate{
                    Menu.Face.Checking=false;Menu.Face.CanVisit=visit;Menu.Face.UpdateStatus=text;Sync();
                    if(tag!=null)OfferClient(tag,automatic);
                });
            });
        }
        void OfferClient(string tag,bool automatic){
            if(closed||updateView!=null)return;
            if(automatic&&!CanUpdateNow()){
                Win.Later(dispatcher,6000,delegate{OfferClient(tag,true);});return;
            }
            var w=new Window{Title="一式 · "+I18n.T("发现新版本"),Width=434,SizeToContent=SizeToContent.Height,
                WindowStartupLocation=WindowStartupLocation.CenterScreen,ResizeMode=ResizeMode.NoResize,Background=Ink.B(U.Paper)};
            updateView=w;
            string root=SetupFlow.Root.TrimEnd('\\');
            bool eligible=Package.Preview && Package.Bundled && ExistingTrial.Known(root);
            var note=U.T(eligible?"更新后会自动重启。保留设置、截图、记录和已装资源。":"请先用安装包安装一式，之后可在这里更新。",13,U.Soft);
            var state=U.T("",12.6,U.Soft);
            var bar=new ProgressBar{Height=5,Maximum=1,Visibility=Visibility.Collapsed};
            var cts=new CancellationTokenSource();
            var later=U.Btn("稍后再说",w.Close,"",null,37);
            var link=U.Btn("版本说明",delegate{try{ReleaseInfo.Open();}catch{state.Text=I18n.T("无法打开浏览器。");}},"ghost",null,37);
            var now=U.Btn("一键更新",null,"primary",null,37,14);
            now.IsEnabled=eligible;
            now.Click+=async delegate{
                if(!CanUpdateNow()){state.Text=I18n.T("请先结束当前翻译、通话或下载，再更新。");return;}
                now.IsEnabled=false;link.IsEnabled=false;bar.Visibility=Visibility.Visible;later.Content=I18n.T("取消");
                state.Text=I18n.T("正在下载并校验更新…");
                try{
                    var token=cts.Token;
                    string folder=await Task.Run(delegate{
                        string prefix=ClientRelease.Prefix(tag);
                        byte[] sign=ClientRelease.Read(prefix+".sig",512,null,token);
                        byte[] bytes=ClientRelease.Read(prefix,67108864,(n,max)=>After(delegate{if(max>0)bar.Value=(double)n/max;}),token);
                        token.ThrowIfCancellationRequested();
                        return ClientRelease.Prepare(tag,bytes,sign);
                    });
                    if(cts.IsCancellationRequested||closed||updateView!=w){ClientRelease.Discard(folder);return;}
                    if(!CanUpdateNow()){ClientRelease.Discard(folder);state.Text=I18n.T("请先结束当前翻译、通话或下载，再更新。");return;}
                    if(!Opt.Save()){ClientRelease.Discard(folder);throw new IOException();}
                    ClientRelease.Launch(folder,tag);
                    w.Close();Exit();
                }catch{if(!cts.IsCancellationRequested)state.Text=I18n.T("更新包未就绪或校验失败。旧版仍可正常使用。");}
                finally{now.IsEnabled=link.IsEnabled=true;later.Content=I18n.T("稍后再说");bar.Visibility=Visibility.Collapsed;}
            };
            var body=U.Stack(U.Line("YiShi   "+ClientRelease.Number+"   →   "+tag,20,U.Main,true),U.Gap(13),note,U.Gap(10),bar,U.Gap(5),state,U.Gap(14),
                U.Row(new UIElement[]{link,later,null,now},0,107,8,134));
            body.Margin=new Thickness(22);w.Content=body;
            w.Closed+=delegate{cts.Cancel();updateView=null;};
            w.Show();w.Activate();
        }
    }
}