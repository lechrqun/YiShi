// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
namespace YiShi {
    internal sealed partial class Studio {
        internal CallJournal WireFixture(out Listening input){
            if(!opt.CallRemember || !opt.CallSave || !opt.CallAudio || !archiveNext || !recordNext)
                throw new Exception("remember flag not applied");
            listening=input=new Listening("en","zh",true);
            int stamp=++sessionID;
            listening.Status=s=>{};listening.Error=s=>{};listening.Meter=(i,n)=>power[i]=n;
            BeginJournal(listening,line=>Post(delegate{if(sessionID==stamp)ShowCaption(line);}));
            clock.Start();DrawPage();return currentCall;
        }
    }
    internal static partial class InPlaceProof {
        static unsafe byte[] QuietBluetooth(Wave native){
            byte[] mono=SoundProof.Resample(native);
            var pairs=new float[mono.Length*3];
            double scale=370.0/Math.Max(1,Studio.Peak(mono))/32768;
            for(int i=0;i<mono.Length/2;i++){
                float v=(float)(BitConverter.ToInt16(mono,2*i)*scale);
                for(int j=0;j<6;j+=2){pairs[6*i+j]=v;pairs[6*i+j+1]=-v;}
            }
            using(var raw=new MemoryStream()){
                var receiver=new MonoStream(48000,2,32,true,pcm=>raw.Write(pcm,0,pcm.Length),true);
                fixed(float* p=pairs){
                    for(int i=0;i<pairs.Length/2;i+=480)
                        receiver.Feed((IntPtr)(p+2*i),Math.Min(480,pairs.Length/2-i),false);
                }
                receiver.Flush();return raw.ToArray();
            }
        }
        internal static int Duplex(string[] args){
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
            using(log=TextWriter.Synchronized(new StreamWriter("checks.txt",false,Encoding.UTF8){AutoFlush=true})){
                try{
                    if(!File.Exists("preview.tag") || args.Length<1 || !Directory.Exists(args[0]))throw new Exception("isolated model root required");
                    Locations.PointTo(AppDomain.CurrentDomain.BaseDirectory,args[0]);
                    var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                    SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                    byte[] remote,mine,again;
                    using(var engine=new LocalEngine()){
                        remote=SoundProof.Resample(engine.Say("Hello, I would like to change my train ticket. I need to travel to London tomorrow morning. Is there an earlier train that leaves before nine?","en",1,1.0));
                        mine=QuietBluetooth(engine.Say("你好，请问你明天上午几点出发？","zh",0,1.0));
                        again=SoundProof.Resample(engine.Say("I can be at the station by seven o'clock.","en",1,1.0));
                    }
                    int peak=Studio.Peak(mine);Check(peak>300 && peak<550,"48kHz, 2 channels of opposite polarity, quiet headset peak "+peak);
                    var opt=new Options{GuideSeen=true,Motion="off",HolidayMusic=false,CallSave=true,CallAudio=true,CallRemember=true};
                    Check(opt.Save(),"store user choices in isolated settings");opt=Options.Load();
                    using(ui=new Controller(opt)){
                        ui.Dock.Sample=delegate{return new System.Drawing.Point(-99000,-99000);};
                        Host.KeySample=delegate{return false;};
                        ui.Start(false,false);Wait();ui.GoDesk("call");Wait(100);
                        Listening input;var diary=ui.Room.WireFixture(out input);
                        var worker=input.SyntheticMovie();
                        Check(diary.Recording && diary.SaveText && diary.Count==0,"opt-in restored and archive armed, no real taps opened");
                        Shot("armed");
                        int overhead=1024*14,gap=1024*33;
                        int first=overhead,second=first+remote.Length+gap,third=second+mine.Length+gap;
                        int duration=third+again.Length;var source=new[]{new byte[duration],new byte[duration]};
                        Buffer.BlockCopy(remote,0,source[0],first,remote.Length);
                        Buffer.BlockCopy(mine,0,source[1],second,mine.Length);
                        Buffer.BlockCopy(again,0,source[0],third,again.Length);
                        var timer=Stopwatch.StartNew();
                        bool captured=false;
                        for(int n=0;n<duration;n+=1024){
                            int delay=n/32-(int)timer.ElapsedMilliseconds;
                            if(delay>0)Wait(delay);
                            int size=Math.Min(duration-n,1024);
                            for(int side=0;side<2;side++){
                                byte[] chunk=new byte[size];Buffer.BlockCopy(source[side],n,chunk,0,size);
                                input.PacketIn(side,chunk);
                            }
                            if(!captured && n>=third){Shot("during");captured=true;}
                        }
                        ui.Room.StopLive(true);Wait(90);
                        Check(!diary.Recording && !ui.Room.Live,"stop closes recording immediately");
                        Until(()=>worker.IsCompleted && diary.Sealed && diary.TextFile!="","drain and save",45000);
                        foreach(var line in diary.Snapshot())log.WriteLine(CallJournal.Stamp(line.At)+" "+line.Side+" "+line.heard+" / "+line.translated);
                        Check(diary.Count==3 && diary.Snapshot().Select(l=>l.Side).SequenceEqual(new[]{0,1,0}),"remote / quiet near / remote order");
                        Check(diary.Snapshot().All(l=>l.translated.Length>1),"nonempty translations both directions");
                        var heard=diary.Snapshot()[1].heard;
                        Check(heard.Contains("明天") && heard.Contains("几点") && heard.Contains("出发"),"quiet Mandarin question contents preserved");
                        Check(diary.Snapshot()[0].heard.Contains("London") && (diary.Snapshot()[0].heard.Contains("nine") || diary.Snapshot()[0].heard.Contains("9")) && diary.Snapshot()[0].translated.Contains("点"),"remote long turn intact");
                        Check(!diary.Incomplete && new FileInfo(diary.AudioFile).Length>duration*1.9,"stereo WAV duration retained");
                        Press("通话记录");Shot("review");Press("本地摘要");Shot("review-summary");Call("HideChoices");
                        string path=diary.TextFile;ui.Room.Close();Wait(80);ui.GoDesk("call");Wait(90);Call("ShowCall",null,path);Shot("reopened");
                        Check(Tree<TextBox>(Host).Any(t=>t.Text.Contains("London")),"reopen archived transcript");
                    }
                    log.WriteLine("PASS "+total+" assertions");return 0;
                }catch(Exception e){log.WriteLine(e);return 1;}
            }
        }
    }
    internal static class DuplexProof {
        [STAThread]static int Main(string[] args){return InPlaceProof.Duplex(args);}
    }
}
