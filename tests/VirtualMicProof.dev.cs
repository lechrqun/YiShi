// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Diagnostics;
namespace YiShi {
    internal static class VirtualMicProof {
        static int tests;
        static void Check(bool ok,string m){
            if(!ok)throw new InvalidOperationException(m);
            Console.WriteLine("PASS "+m);tests++;
        }
        static void Reject<T>(Action work,string m) where T:Exception{
            try{work();}catch(T){Check(true,m);return;}throw new InvalidOperationException(m);
        }
        static AudioPort Device(string id,string code,string name){
            return new AudioPort("renamed device",id,"VB-Audio "+(code==""?"Virtual Cable":"Cable "+code),name);
        }
        [STAThread] static int Main(string[] a){
            try{
                string file=Path.GetFullPath(a[0]);
                string dir=Path.GetFullPath(Path.Combine(".","stage"));
                Directory.CreateDirectory(dir);
                byte[] zip=File.ReadAllBytes(file);
                Check(Directory.GetFileSystemEntries(dir).Length==0,"clean fixture");
                int calls=0;Func<ProcessStartInfo,int> fake=info=>{
                    Check(info.Verb=="runas"&&info.UseShellExecute,"only official setup elevated by Windows");
                    Check(Path.GetFileName(info.FileName)=="VBCABLE_Setup_x64.exe" &&
                          info.FileName==Path.Combine(info.WorkingDirectory,"VBCABLE_Setup_x64.exe")&&Path.GetDirectoryName(info.WorkingDirectory)==dir,"fixed amd64 setup");
                    Check(Directory.GetFiles(info.WorkingDirectory).Length==31 && File.Exists(Path.Combine(info.WorkingDirectory,"readme.txt")),"all 31 official files present");
                    Check(info.Arguments==(calls==1?"":"-i -h"),"exact arguments for requested mode");
                    Reject<IOException>(()=>{using(File.OpenWrite(info.FileName)){};},"locked file");
                    calls++;return 0;
                };
                Func<bool> good=()=>true;
                Action<int> status=x=>{};
                var stop=new CancellationTokenSource();
                foreach(bool manual in new[]{false,true}){
                    Check(VirtualMic.VerifyOnly(file,dir,manual,stop.Token,status,fake,good)==0,"verified ZIP + Windows Authenticode, launch intercepted");
                    Check(!Directory.EnumerateFileSystemEntries(dir).Any(),"no leftovers");
                }
                Reject<InvalidOperationException>(()=>VirtualMic.VerifyOnly(file,dir,false,stop.Token,status,fake,()=>false),"active call cancels launch");
                Reject<System.ComponentModel.Win32Exception>(()=>VirtualMic.VerifyOnly(file,dir,false,stop.Token,status,
                    info=>{throw new System.ComponentModel.Win32Exception(1223);},good),"UAC cancellation");
                Reject<OperationCanceledException>(()=>VirtualMic.VerifyOnly(file,dir,false,stop.Token,x=>{if(x>=91)stop.Cancel();},fake,good),"cancel before trust");
                Reject<OperationCanceledException>(()=>VirtualMic.VerifyOnly(file,dir,false,stop.Token,status,fake,good),"cancel before fetch");
                Check(!VirtualMic.Trusted(file),"unsigned content rejected");
                Reject<InvalidDataException>(()=>VirtualMic.ReadArchive(new MemoryStream(zip,0,zip.Length-1),CancellationToken.None,status),"short read rejected");
                Reject<InvalidDataException>(()=>VirtualMic.ReadArchive(new MemoryStream(zip.Concat(new byte[]{1}).ToArray()),CancellationToken.None,status),"oversize rejected");
                zip[97]^=1;
                var corrupt=Path.Combine(Path.GetDirectoryName(dir),"bad.zip");File.WriteAllBytes(corrupt,zip);
                try{Reject<InvalidDataException>(()=>VirtualMic.VerifyOnly(corrupt,dir,false,CancellationToken.None,status,fake,good),"tamper rejected");}
                finally{File.Delete(corrupt);}
                Check(calls==2 && !Directory.EnumerateFileSystemEntries(dir).Any(),"only simulated launches and full cleanup");
                Check(VirtualMic.SameBoot(701,1000,305)&&!VirtualMic.SameBoot(400,1000,100)&&!VirtualMic.SameBoot(1100,1000,500),"restart state cleared after reboot");
                var mic=new AudioPort("蓝牙耳机","bt-m");var ear=new AudioPort("蓝牙听筒","bt-p");
                var play=new List<AudioPort>{ear};var capture=new List<AudioPort>{mic};
                Func<string,bool,string> defaults=(s,b)=>b?"bt-m":"bt-p";
                Func<MicState> detect=()=>MicState.Inspect(play,capture,defaults,false,false,null);
                Check(detect().CanInstall,"missing endpoints");
                Check(!MicState.Inspect(play,capture,defaults,true,false,null).CanInstall,"existing service prevents duplicate install");
                Check(!MicState.Inspect(play,capture,defaults,false,true,null).CanInstall,"reboot pending blocks duplicate install");
                play.Add(Device("r","","CABLE Input"));
                Check(!detect().CanInstall && detect().Pair==null,"partial endpoints cannot be used");
                play.Add(Device("16","","CABLE In 16 Ch"));
                capture.Add(Device("m","","CABLE Output"));
                Check(detect().Pair.Send.Id=="r"&&detect().Pair.Receive.Id=="m"&&!detect().Conflict,"match real VB 46 names and skip 16-channel endpoint");
                Check(!detect().Pair.Available(play,capture,"16","bt-m",defaults),"do not treat 16-channel virtual endpoint as real");
                defaults=(s,b)=>b?"bt-m":"16";
                Check(detect().Conflict && !detect().Pair.Available(play,capture,"bt-p","bt-m",defaults),"block second output on shared adapter");
                defaults=(s,b)=>b?"m":"bt-p";
                Check(detect().Conflict && !detect().Pair.Available(play,capture,"bt-p","bt-m",defaults),"block cable as default mic");
                defaults=(s,b)=>b?"bt-m":s==""?"bt-p":"r";
                Check(detect().Conflict,"block communications playback default");
                play.Add(Device("a","A","CABLE-A Input"));capture.Add(Device("b","A","CABLE-A Output"));
                Check(detect().Pair.Receive.Id=="b" && !detect().Conflict,"prefer an independent pair");
                defaults=(s,b)=>b?"bt-m":"bt-p";
                Check(MicState.Inspect(play,capture,defaults,false,false,"b").Pair.Send.Id=="a","match selected app cable when available");
                capture.Add(Device("dup","","CABLE Output"));
                Check(detect().Pairs.Count==1&&detect().Pair.Send.Id=="a","ambiguity rejected");
                if(a.Contains("--network")){
                    Check(VirtualMic.VerifyOnly(null,dir,false,CancellationToken.None,status,fake,good)==0,"HTTPS download from VB-Audio and validate only");
                }
                Console.WriteLine("PASS "+tests+" checks, no actual process launch, no device writes or capture");return 0;
            }catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        }
    }
}
