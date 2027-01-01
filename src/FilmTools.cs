// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace YiShi {
    // Optional standalone build identified by its published archive digest.
    // The normal viewer and the YiShi-only subtitle box work without it.
    internal static class FilmTools {
        internal const string Site="https://www.gyan.dev/ffmpeg/builds/";
        internal const string Url="https://www.gyan.dev/ffmpeg/builds/packages/ffmpeg-9.0.2-essentials_build.zip";
        const string ZipHash="60F467265B1E312373DBCD92200C2618A74850F98D3D078E94296BB3FA2047BA";
        const string BinaryHash="3256173F3F8BFFD7DF12227C68ADF68025EDB1832273A9530688A7BB1ED8EDEC";
        const long Size=114768076,ExeSize=105423872;
        internal const string Name="video-9.0.2";
        static int installing;
        internal static bool Installing{get{return Volatile.Read(ref installing)!=0;}}
        static string ToolDir{get{return Path.Combine(ResourceStore.Home,Name);}}
        static string[] Candidates(){
            return new[]{Path.Combine(ToolDir,"ffmpeg.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),@".local\bin\ffmpeg.exe"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"ffmpeg\bin\ffmpeg.exe")};
        }
        internal static bool HasCandidate{
            get{return Candidates().Any(file=>{
                try{return Locations.Local(file)&&File.Exists(file)&&new FileInfo(file).Length==ExeSize;}
                catch{return false;}
            });}
        }
        static bool Verified(Stream stream,long size,string expected){
            if(stream.Length!=size)return false;
            stream.Position=0;
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","")==expected;
        }
        static void Clean(string folder,string[] names){
            if(!Locations.Local(folder)||!Directory.Exists(folder))return;
            foreach(string name in names)try{File.Delete(Path.Combine(folder,name));}catch{}
            try{Directory.Delete(folder,false);}catch{}
        }
        internal static void Obtain(CancellationToken token,Action<double> report){
            if(ResourceStore.Relocating||Interlocked.CompareExchange(ref installing,1,0)!=0)throw new IOException();
            try{
                string folder=ToolDir;
                if(Directory.Exists(folder)||!Locations.Local(folder))throw new IOException();
                if(new DriveInfo(Path.GetPathRoot(folder)).AvailableFreeSpace<250000000)throw new IOException("空间不足");
                Directory.CreateDirectory(ResourceStore.Home);
                using(var file=new FileStream(Path.Combine(ResourceStore.Home,".media-"+Guid.NewGuid().ToString("N")+".tmp"),
                    FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None,131072,FileOptions.DeleteOnClose)){
                    if((int)ServicePointManager.SecurityProtocol!=0 && (ServicePointManager.SecurityProtocol & SecurityProtocolType.Tls12)==0)
                        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
                    var req=(HttpWebRequest)WebRequest.Create(Url);
                    req.UseDefaultCredentials=false;req.UserAgent="YiShi/1.0.0 media export";
                    req.Timeout=40000;req.ReadWriteTimeout=45000;req.MaximumAutomaticRedirections=4;
                    using(token.Register(req.Abort))using(var response=(HttpWebResponse)req.GetResponse()){
                        if(response.ResponseUri.Scheme!="https"||response.StatusCode!=HttpStatusCode.OK ||
                            response.ContentLength>=0&&response.ContentLength!=Size)throw new InvalidDataException();
                        byte[] b=new byte[262144];int n,last=-1;
                        using(var src=response.GetResponseStream()){
                            while((n=src.Read(b,0,b.Length))>0){
                                token.ThrowIfCancellationRequested();
                                if(file.Length+n>Size)throw new InvalidDataException();
                                file.Write(b,0,n);
                                int pct=(int)(file.Position*94/Size);
                                if(pct!=last){last=pct;report(.01*pct);}
                            }
                        }
                    }
                    InstallChecked(file,folder,token);report(1);
                }
            }finally{Volatile.Write(ref installing,0);}
        }
        internal static void InstallChecked(Stream input,string folder,CancellationToken token){
            if(!Locations.Local(folder)||Directory.Exists(folder))throw new IOException();
            token.ThrowIfCancellationRequested();
            if(!Verified(input,Size,ZipHash))throw new InvalidDataException();
            string stage=folder+".new-"+Guid.NewGuid().ToString("N");
            string[] files={"bin/ffmpeg.exe","LICENSE","README.txt"};
            input.Position=0;
            Directory.CreateDirectory(stage);
            try{
                if(!Locations.Local(stage))throw new IOException();
                using(var z=new ZipArchive(input,ZipArchiveMode.Read,true)){
                    foreach(string name in files){
                        token.ThrowIfCancellationRequested();
                        var item=z.GetEntry("ffmpeg-9.0.2-essentials_build/"+name);
                        if(item==null||item.Length>(name=="bin/ffmpeg.exe"?ExeSize:200000))throw new InvalidDataException();
                        using(var stream=item.Open())
                        using(var output=new FileStream(Path.Combine(stage,Path.GetFileName(name)),FileMode.CreateNew,FileAccess.Write))
                            stream.CopyTo(output);
                    }
                }
                using(var binary=File.OpenRead(Path.Combine(stage,"ffmpeg.exe")))
                    if(!Verified(binary,ExeSize,BinaryHash))throw new InvalidDataException();
                token.ThrowIfCancellationRequested();
                Directory.Move(stage,folder);
            }finally{Clean(stage,files.Select(x=>Path.GetFileName(x)).ToArray());}
        }
        internal static long MigrationSize(string dest){
            return File.Exists(Path.Combine(ToolDir,"ffmpeg.exe"))&&!Directory.Exists(Path.Combine(dest,Name))?ExeSize+400000:0;
        }
        internal static void CopyInstalled(string dest,CancellationToken token,Action<string> progress){
            string src=ToolDir,target=Path.Combine(dest,Name);
            if(!File.Exists(Path.Combine(src,"ffmpeg.exe")))return;
            if(Installing||!Locations.Local(src)||!Locations.Local(target))throw new IOException("视频组件正在使用或位置无效");
            if(progress!=null)progress("通用 MP4 导出组件");
            string[] names={"ffmpeg.exe","LICENSE","README.txt"};
            if(Directory.Exists(target)){
                string binary=Path.Combine(target,names[0]);
                if(Locations.Local(binary)&&File.Exists(binary)){
                    using(var f=File.OpenRead(binary))if(Verified(f,ExeSize,BinaryHash))return;
                }
                throw new IOException("目标已有不同的视频组件，请换一个目录");
            }
            string stage=Path.Combine(dest,".video-copy-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            try{
                foreach(var name in names){
                    token.ThrowIfCancellationRequested();
                    string file=Path.Combine(src,name);
                    if(!Locations.Local(file)||new FileInfo(file).Length>(name==names[0]?ExeSize:200000))throw new InvalidDataException();
                    File.Copy(file,Path.Combine(stage,name),false);
                }
                using(var f=File.OpenRead(Path.Combine(stage,names[0])))if(!Verified(f,ExeSize,BinaryHash))throw new InvalidDataException();
                token.ThrowIfCancellationRequested();Directory.Move(stage,target);
            }finally{Clean(stage,names);}
        }
        static FileStream Pin(){
            foreach(string path in Candidates()){
                FileStream file=null;bool accepted=false;
                try{
                    if(!Locations.Local(path)||!File.Exists(path))continue;
                    file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
                    accepted=Verified(file,ExeSize,BinaryHash);
                    if(accepted)return file;
                }catch(IOException){}catch(UnauthorizedAccessException){}
                finally{if(!accepted&&file!=null)file.Dispose();}
            }
            throw new InvalidDataException("未找到校验通过的导出组件");
        }
        static string Quote(string file){
            if(file==null||file.Contains("\"")||file.EndsWith("\\"))throw new InvalidDataException();
            return "\""+file+"\"";
        }
        static int Run(string exe,string work,string args,long ms,CancellationToken stop,Action<double> report){
            stop.ThrowIfCancellationRequested();
            var info=new ProcessStartInfo(exe,"-hide_banner -nostdin -nostats -v error -progress pipe:1 -n "+args){
                WorkingDirectory=work,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true
            };
            info.EnvironmentVariables.Remove("FFREPORT");
            using(var process=new Process{StartInfo=info}){
                process.ErrorDataReceived+=delegate{};
                process.OutputDataReceived+=delegate(object sender,DataReceivedEventArgs e){
                    long time;
                    if(e.Data!=null&&e.Data.StartsWith("out_time_us=")&&Int64.TryParse(e.Data.Substring(12),out time)){
                        try{report(Math.Max(.01,Math.Min(.96,time/(1000.0*Math.Max(1,ms)))));}catch{}
                    }
                };
                if(!process.Start())throw new IOException();
                process.BeginErrorReadLine();process.BeginOutputReadLine();
                using(stop.Register(delegate{try{if(!process.HasExited)process.Kill();}catch{}})){
                    process.WaitForExit();
                    stop.ThrowIfCancellationRequested();return process.ExitCode;
                }
            }
        }
        internal static void Export(string source,string destination,List<SpokenLine> lines,bool dual,bool burn,
                                    CancellationToken stop,Action<double> report){
            if(!FilmFile.Local(source)||!Locations.Local(destination)||!FilmContainer.MP4(destination)||
                Locations.Same(source,destination)||File.Exists(destination)||lines.Count==0)throw new InvalidDataException();
            string ext=Path.GetExtension(source).ToLowerInvariant();
            string mux=FilmContainer.MP4(source)||ext==".mov"?"mov":ext==".mkv"?"matroska":ext==".wmv"?"asf":null;
            if(mux==null)throw new InvalidDataException();
            var work=Path.Combine(Path.GetDirectoryName(destination),".YiShi-film-"+Guid.NewGuid().ToString("N"));
            var stage=Path.Combine(work,"out.mp4");
            if(!Locations.Local(work))throw new InvalidDataException();
            Directory.CreateDirectory(work);
            try{
                using(var tool=Pin()){
                    string srt=FilmFile.Srt(lines,dual);
                    File.WriteAllText(Path.Combine(work,"text.srt"),srt,new UTF8Encoding(true));
                    string input="-protocol_whitelist file,pipe -f "+mux+" -i "+Quote(Path.GetFullPath(source))+" ";
                    string options=" -map 0:v:0 -map 0:a:0? -map_metadata 0 -map_chapters 0 ";
                    string encode=" -c:v libx264 -preset veryfast -crf 18 -pix_fmt yuv420p -threads 4 -c:a aac -b:a 192k ";
                    string finish=" -metadata "+Quote("comment=Subtitles processed with YiShi 1.0.0 · 一式")+
                        " -movflags +faststart -f mp4 out.mp4";
                    long end=lines[lines.Count-1].endMs;
                    int code;
                    if(burn){
                        string filter="pad=ceil(iw/2)*2:ceil(ih/2)*2,subtitles=filename=text.srt:force_style='FontName=Microsoft YaHei,FontSize=18,Outline=1.25,Shadow=0.5,MarginV=14'";
                        code=Run(tool.Name,work,input+options+" -vf "+Quote(filter)+encode+finish,end,stop,report);
                    }else{
                        input+="-protocol_whitelist file,pipe -f srt -i text.srt ";
                        options+=" -map 1:s:0 -c:s mov_text -disposition:s:0 default -metadata:s:s:0 "+Quote("handler_name=YiShi Subtitles")+" ";
                        code=Run(tool.Name,work,input+options+" -c:v copy -c:a copy "+finish,end,stop,report);
                        if(code!=0){
                            stop.ThrowIfCancellationRequested();if(File.Exists(stage))File.Delete(stage);
                            code=Run(tool.Name,work,input+options+" -vf pad=ceil(iw/2)*2:ceil(ih/2)*2 "+encode+finish,end,stop,report);
                        }
                    }
                    if(code!=0||!File.Exists(stage)||new FileInfo(stage).Length<256)throw new InvalidDataException();
                    stop.ThrowIfCancellationRequested();File.Move(stage,destination);report(1);
                }
            }finally{Clean(work,new[]{"out.mp4","text.srt"});}
        }
    }
}
