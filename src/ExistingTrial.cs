// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
namespace YiShi {
    internal static partial class ExistingTrial {
        const string Five="1CD391DA10DD512F5B688FC75F964441C0E3F17133C4CC255AC801304F77D65E";
        const string Four="DD325B1E2B7F0771F918BE5478D30232B986AD843C0C86E7EE234358F2044618";
        // Historical identities are compiled into the installer, never loaded from the target directory.
        static readonly Dictionary<string,string> releases=ReleaseIds();
        static Dictionary<string,string> ReleaseIds(){
            var result=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
            using(var stream=typeof(ExistingTrial).Assembly.GetManifestResourceStream("YiShi.trials"))
            using(var reader=new StreamReader(stream,Encoding.UTF8)){
                string line;
                while((line=reader.ReadLine())!=null){
                    if(String.IsNullOrWhiteSpace(line))continue;
                    var parts=line.Split('\t');
                    if(parts.Length!=2||parts[0].Length!=64||!parts[0].All(Uri.IsHexDigit)||parts[1].Length==0)
                        throw new InvalidDataException("旧版本识别清单无效");
                    result[parts[0]]=parts[1]=="1.0.0"||parts[1]=="R6W" ? "一式 1.0.0" : "六测 "+parts[1];
                }
            }
            return result;
        }
        internal static string Local {get{return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);}}
        internal static string KnownFour {get{return Path.Combine(Local,@"YiShiTrial\四测自定\一式");}}
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr security,uint mode,uint flags,IntPtr template);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)]
        static extern uint GetFinalPathNameByHandle(SafeFileHandle file,StringBuilder text,uint length,uint flags);
        // The handoff may have been opened through a local directory junction.
        // Persist its final fixed-drive parent, never a UNC or DOS device path.
        internal static string Canonical(string file){
            if(String.IsNullOrWhiteSpace(file)||file.Length>900||file.Length<3||file[1]!=':'||
                !Char.IsLetter(file[0])||file[2]!='\\'||file.Substring(2).Contains(":"))return null;
            try{
                if(new DriveInfo(file.Substring(0,3)).DriveType==DriveType.Network)return null;
                var parent=Path.GetDirectoryName(file.TrimEnd('\\'));
                if(parent==null||!Directory.Exists(parent))return Locations.Local(file)?Path.GetFullPath(file):null;
                using(var h=CreateFile(parent,0,7,IntPtr.Zero,3,0x02000000,IntPtr.Zero)){
                    if(!h.IsInvalid){
                        var buffer=new StringBuilder(1024);
                        uint count=GetFinalPathNameByHandle(h,buffer,(uint)buffer.Capacity,0);
                        if(count>0 && count<buffer.Capacity){
                            string resolved=buffer.ToString();
                            if(resolved.StartsWith(@"\\?\",StringComparison.Ordinal))resolved=resolved.Substring(4);
                            string real=Path.Combine(resolved,Path.GetFileName(file.TrimEnd('\\')));
                            if(Locations.Local(real))return real;
                        }
                    }
                }
                return Locations.Local(file)?Path.GetFullPath(file):null;
            }catch{return null;}
        }
        internal static string Digest(string path){
            using(var f=File.OpenRead(path))using(var h=SHA256.Create())
                return BitConverter.ToString(h.ComputeHash(f)).Replace("-","");
        }
        internal static bool Match(string app,out string data,out string version){
            data=null;version=null;
            try{
                if(!Locations.Local(app)||!Directory.Exists(app))return false;
                string exe=Path.Combine(app,"一式.exe");
                if(!new[]{"一式.exe","bridge.py","preview.tag","preview.origin","resources.path","files.sha256"}.All(n=>{
                    string f=Path.Combine(app,n);return File.Exists(f)&&(File.GetAttributes(f)&FileAttributes.ReparsePoint)==0;}))return false;
                if(new FileInfo(exe).Length>10000000)return false;
                string id=Digest(exe);
                if(id==Four)version="四测";
                else if(id==Five)version="五测";
                else if(id=="EEA914951FE3F6B32D5F3235299D791A15E22EA39726C3E88F90EB5F065BF0F5")version="六测 R5";
                else if(id=="77BE13653196AD94671D7063DB9FA52EFD3AFF7B525EE1DA18A197EE21AE2180")version="六测 R4";
                else if(id=="88ABBDE02FD4C290CB01AEB4EBB44D403D91BEA9F46E9EE51CE641E4F3DC2E83")version="六测 R3";
                else if(releases.TryGetValue(id,out version)){}
                else if(File.Exists(Path.Combine(SetupFlow.Root,"一式.exe")) && id==Digest(Path.Combine(SetupFlow.Root,"一式.exe")))version="一式 "+ClientRelease.Number;
                else return false;
                string reference=Path.Combine(app,"resources.path");
                if(new FileInfo(reference).Length>1536)return false;
                string path=File.ReadAllText(reference).Trim();
                if(!Locations.Local(path)||Path.GetFileName(path)!=Locations.Release||File.Exists(path))return false;
                path=Path.GetFullPath(path);
                if((path+"\\").StartsWith(Path.GetFullPath(app).TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase)||
                   (Path.GetFullPath(app).TrimEnd('\\')+"\\").StartsWith(path+"\\",StringComparison.OrdinalIgnoreCase))return false;
                data=path;return true;
            }catch{return false;}
        }
        internal static bool PreferredInstall(string path){
            string data,title;
            return SetupFlow.Preferred(path) && Match(path,out data,out title) && SetupFlow.Preferred(data);
        }
        internal static string Detected(){return Candidates().FirstOrDefault();}
        internal static string[] Candidates(){
            var paths=new List<string>();
#if DEV
            if(TestCandidates!=null)paths.AddRange(TestCandidates);
#else
            paths.Add(FindActive());
#endif
            paths.Add(LastApp());
#if !DEV
            paths.Add(SetupFlow.DefaultApp);
            paths.Add(Path.Combine(Local,@"Programs\YiShi-Trial6"));
            paths.Add(Path.Combine(Local,@"Programs\YiShi-Trial5"));
            paths.Add(KnownFour);
#endif
            return paths.Where(p=>!String.IsNullOrEmpty(p)).Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(p=>!Locations.Same(p,SetupFlow.Root)&&Known(p))
                .OrderByDescending(PreferredInstall).ToArray();
        }
#if DEV
        internal static string[] TestCandidates;
        static string HistoryFile{get{return Path.Combine(SetupFlow.Root,"fixture.last-install");}}
#else
        static string HistoryFile{get{return SetupFlow.PreferredBase.Length==0?"":Path.Combine(SetupFlow.PreferredBase,"last-install.txt");}}
#endif
        static string LastApp(){
            try{
                string file=HistoryFile;
                if(Locations.Local(file)&&File.Exists(file)&&new FileInfo(file).Length<=1024){
                    var app=File.ReadAllText(file).Trim();
                    if(Locations.Local(app))return Path.GetFullPath(app);
                }
            }catch{}
            return null;
        }
        internal static void Remember(string app){
            // Optional location hint. The next setup revalidates the actual executable and resource path.
            string temp=null;
            try{
                if(!Package.Preview||!Known(app))return;
                string file=HistoryFile;
                if(!Locations.Local(file))return;
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                temp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
                File.WriteAllText(temp,Path.GetFullPath(app),new UTF8Encoding(false));
                if(File.Exists(file))File.Replace(temp,file,null);else File.Move(temp,file);
            }catch{}finally{if(temp!=null)try{File.Delete(temp);}catch{}}
        }
    }
}
