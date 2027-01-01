// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace YiShi {
    internal static partial class InPlaceProof {
        static void SampleAlbum(Options opt){
            opt.ShotLocation=Path.GetFullPath("本地相册");
            var image=BitmapSource.Create(32,18,96,96,PixelFormats.Bgra32,null,
                Enumerable.Repeat(new byte[]{51,101,231,255},32*18).SelectMany(x=>x).ToArray(),128);
            string file=Controller.SavePNG(image,opt.ShotLocation);
            DataObject mock=null;ui.ShotClipboardSink=data=>mock=data;
            Check(opt.AutoCopyShots && ui.PublishShot(file,0,0) && mock!=null,"screenshot copies automatically to isolated sink");
            Check(mock.ContainsImage() && mock.GetImage().PixelWidth==32 && mock.GetDataPresent("PNG") &&
                mock.GetDataPresent("ExcludeClipboardContentFromMonitorProcessing") && File.Exists(file),"clipboard bitmap and lossless PNG, original retained");
            opt.AutoCopyShots=false;Check(!ui.PublishShot(file,0,0),"opt-out respected");opt.AutoCopyShots=true;
            Check(!ui.PublishShot(file,1,0),"stale screenshot suppressed");
            for(int i=0;i<26;i++)File.Copy(file,Path.Combine(opt.ShotLocation,"一式-20261001-114800-"+i.ToString("000")+".png"));
            Check(ShotStore.List(opt.ShotLocation).Length==27,"history persisted");
            var bin=ShotStore.Change(opt.ShotLocation,file,false);
            Check(!File.Exists(file) && File.Exists(bin) && ShotStore.List(opt.ShotLocation).Length==26,"reversible deletion");
            Check(ShotStore.Change(opt.ShotLocation,bin,true)==file && File.Exists(file),"restore retains path");
            var toss=ShotStore.Change(opt.ShotLocation,ShotStore.List(opt.ShotLocation).Last(),false);
            ShotStore.Change(opt.ShotLocation,toss,true,true);Check(!File.Exists(toss),"permanent only from recently deleted");
            bool denied=false;string other=Path.GetFullPath("无关文件.png");File.Copy(file,other);
            try{ShotStore.Change(opt.ShotLocation,other,false);}catch(IOException){denied=true;}
            Check(denied && File.Exists(other),"unrelated file protected");
            ui.GoDesk("gallery");Wait(120);Shot("album");Press("历史");Shot("history");
            var drop=new DataObject();drop.SetData(DataFormats.FileDrop,new[]{file});
            Check(LocalInput.PathOf(drop)==file,"drop a file");
            var text=new DataObject();text.SetText("\""+file+"\"");
            Check(LocalInput.PathOf(text)==file,"paste quoted file path");
            Check(!Locations.Local(@"\\mock\share\path"),"reject share path");
            string dst=Path.GetFullPath("快捷方式测试");Directory.CreateDirectory(dst);
            string target=System.Reflection.Assembly.GetExecutingAssembly().Location;
            string l1=UserShortcut.CreateIn(dst,target),l2=UserShortcut.CreateIn(dst,target);
            Check(File.Exists(l1) && l1==l2 && File.Exists(l2) && File.ReadAllBytes(l1)[0]==76,"optional shell shortcut with idempotent retry, fixture only");
        }
        static unsafe byte[] PhaseSignal(bool mic){
            float[] dual=new float[32000];
            for(int i=0;i<16000;i++){dual[2*i]=(float)(Math.Sin(i*.16)*.45);dual[2*i+1]=-dual[2*i];}
            using(var stream=new MemoryStream()){
                var m=new MonoStream(16000,2,32,true,part=>stream.Write(part,0,part.Length),mic);
                fixed(float* p=dual)m.Feed((IntPtr)p,16000,false);
                m.Flush();return stream.ToArray();
            }
        }
        static void SignalTests(){
            Check(Studio.Peak(PhaseSignal(false))==0 && Studio.Peak(PhaseSignal(true))>10000,"opposite polarity headset channels no longer cancel");
            byte[] low=BitConverter.GetBytes((short)-171);Listening.BoostQuietMic(low,171);
            Check(Studio.Peak(low)==855,"quiet mic bounded gain");
            var edge=new CallEdge();Check(!edge.ShouldShow("微信") && edge.ShouldShow("微信") && !edge.ShouldShow("微信"),"usage notification one per call");
            for(int i=0;i<3;i++)edge.ShouldShow(null);
            Check(!edge.ShouldShow("微信")&&edge.ShouldShow("微信"),"rearm after idle gap");
            Check(CallUse.Name("WeChat",true,false)=="微信" && CallUse.Name("WeChat",false,false)=="" &&
                CallUse.Name("msedge",false,false)=="" && CallUse.Name("chrome",false,true)=="浏览器","specific apps opt in, browser separate");
            Check(Studio.MicResult(0,false)!=Studio.MicResult(0,true) && Studio.MicResult(333,true)!=Studio.MicResult(4200,true),"levels distinguish no data, silence, low and active");
            var ports=new List<AudioPort>{new AudioPort("default",""),new AudioPort("本机","abc")};
            Check(Studio.RestorePort(ports,"abc")==1 && Studio.RestorePort(ports,"{missing}")==2 && ports[2].Id=="{missing}","never substitute missing pinned device");
        }
        static SpokenLine Line(int n,string a,string b,long start,long end){
            return new SpokenLine{Side=n,From=n==0?"en":"zh",To=n==0?"zh":"en",heard=a,translated=b,At=start,Until=end};
        }
        static void JournalTests(){
            string folder=Path.GetFullPath("空记录");
            var transient=new CallJournal(false,folder);
            transient.Add(Line(0,"ok","好",130,650));transient.Seal(700,false);
            Check(!Directory.Exists(folder),"no text or audio by default");
            var j=new CallJournal(true);
            j.StartAudio(0);
            for(int i=0;i<100;i++){
                j.Samples(0,Enumerable.Repeat((byte)18,1024).ToArray(),32*(i+1));
                j.Samples(1,Enumerable.Repeat((byte)27,1024).ToArray(),32*(i+1));
            }
            j.StopAudio();
            var audio=File.ReadAllBytes(j.AudioFile);
            Check(audio.Length==44+204800+32 && BitConverter.ToInt32(audio,4)==audio.Length-8 && System.Text.Encoding.ASCII.GetString(audio,audio.Length-32,32).Contains("ISFT") && audio[22]==2 && audio[44]==18 && audio[46]==27 && BitConverter.ToInt32(audio,40)==204800,"stereo WAV finalized, distinct channels and exact duration");
            var ignore=Line(0,"Draft","草稿",20,40);ignore.partial=true;j.Add(ignore);
            j.Add(Line(0,"Please keep your ticket.","请保留车票。",400,8500));
            j.Add(Line(0,"Can you come tomorrow?","你明天能过来吗？",8800,17500));
            Check(j.Count==1 && j.Transcript().Contains("ticket. Can") && j.Transcript().Contains("车票。你") && !j.Transcript().Contains("草稿"),"long turn merged without partial entries");
            j.Add(Line(1,"我会在明天上午十点过来。","I will arrive at ten tomorrow.",18900,21500));
            Check(j.Summary().Contains("明天上午十点") && j.Summary().Contains("你明天能过来吗？"),"summary with attributable questions and plans");
            for(int i=0;i<92;i++)j.Add(Line(i%2,"sample "+i,"测试 "+i,23000+i*3500,26000+i*3500));
            j.Seal(350000,false);
            Check(j.Count==94 && File.ReadAllText(j.TextFile).Contains("sample 91") && CallJournal.Past(CallJournal.Home).Contains(j.TextFile),"94 turn archive has no 80-line cutoff");
            ui.GoDesk("call");Wait(120);Shot("devices");
            Check(!Host.Topmost && !Host.Excluded && !ui.Room.Topmost && !ui.Room.Excluded,"normal main and study windows can be covered and captured");
            Press("记录与录音");Shot("storage");
            Check(Tree<CheckBox>(Host).Where(x=>x.IsVisible).All(x=>x.IsChecked==false),"consent off by default");
            Call("HideChoices");Call("CheckEndpoints",new object[]{null});Shot("manual-devices");Call("HideChoices");
            Press("通话记录");Shot("past");Call("HideChoices");
            Call("ShowCall",j,null);Shot("transcript");
            string copy=null;ui.Room.CallCopySink=s=>copy=s;Press("复制当前页");Check(copy!=null && copy.Contains("sample 91"),"copy whole transcript to mock clipboard");
            Press("本地摘要");Shot("summary");Press("复制当前页");Check(copy.Contains("明天上午十点"),"copy summary");
            Call("HideChoices");
        }
        static void RealQuick(Options opt){
            Check(ResourceStore.Has("voice-zh-plus") && ResourceStore.Has("voice-en") && ResourceStore.Has("listen"),"independent speech models ready");
            Check(DeskPanel.QuickEndpoint(null)=="" && DeskPanel.QuickEndpoint("")=="" && DeskPanel.QuickEndpoint("headset")=="headset","default output normalized");
            ui.GoDesk("quick");Wait(120);
            var desk=ui.desk;
            var field=Tree<TextBox>(desk).First(v=>!v.IsReadOnly);field.Text="Could I switch to an earlier train?";
            Press("翻译");Until(()=>desk.Status.Contains("本机离线模型"),"train translated",75000);Shot("train");
            Wave sound=null;desk.VoiceSink=w=>sound=w;
            Press("读原文");Until(()=>sound!=null,"English read aloud",65000);Wait(180);
            Check(sound.Pcm.Length>7000 && Studio.Peak(sound.Pcm)>50,"non-silent spoken English");SaveAudio("原文.wav",sound);
            sound=null;Press("朗读译文");Until(()=>sound!=null,"Chinese translation spoken",90000);Wait(180);
            Check(sound.Pcm.Length>7000 && Studio.Peak(sound.Pcm)>50,"non-silent translated Chinese / "+desk.Status);
            SaveAudio("译文.wav",sound);Shot("translated");
        }
        static void SyntheticCall(){
            byte[] longLine;
            using(var speaker=new LocalEngine()){
                var clip=speaker.Say("Please keep your ticket until the end of the journey. Our train leaves at seven tomorrow morning. We are meeting at the station near the information desk. Please call me before you leave home.","en",0,1.0,"");
                longLine=SoundProof.Resample(clip);SaveAudio("连续发言.wav",clip);
            }
            var buffer=new List<SpokenLine>();
            var done=new ManualResetEventSlim();
            var journal=new CallJournal(false);
            using(var stream=new Listening("en","zh",true)){
                stream.Text=r=>{journal.Add(r);if(!r.partial)buffer.Add(r);};
                stream.Meter=(i,n)=>{};stream.Status=s=>log.WriteLine("STATUS "+s);
                stream.Ended=()=>done.Set();
                var task=stream.Synthetic();
                for(int j=0;j<longLine.Length;j+=1024){
                    int n=Math.Min(1024,longLine.Length-j);
                    var input=new byte[n];Buffer.BlockCopy(longLine,j,input,0,n);stream.PacketIn(0,input);
                }
                stream.Finish();
                Check(done.Wait(42000) && task.Wait(12000),"stop completes pending audio instead of dropping last words");
                foreach(var f in buffer)log.WriteLine("CALL "+f.startMs+"-"+f.endMs+" "+f.heard+" / "+f.translated);
                Check(buffer.Count>0 && buffer.Any(f=>f.heard.Length>45 && f.translated.Length>4),"actual ASR and bilingual text on continuous speech");
                Check(buffer.Any(f=>f.endMs-f.startMs>6500),"no forced six-second cut");
                Check(journal.Transcript().Contains("home")||journal.Transcript().Contains("leave"),"last phrase survived immediate stop");
            }
        }
        internal static int Fourth(string[] args){
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
            using(log=TextWriter.Synchronized(new StreamWriter("checks.txt",false,Encoding.UTF8){AutoFlush=true})){
                try{
                    if(!File.Exists("preview.tag") || args.Length<1 || !Directory.Exists(args[0]))throw new Exception("isolated model root required");
                    Locations.PointTo(AppDomain.CurrentDomain.BaseDirectory,args[0]);
                    var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                    SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                    var opt=new Options{GuideSeen=true,Motion="off",HolidayMusic=false,MandarinReading=1};
                    using(ui=new Controller(opt)){
                        ui.Dock.Sample=delegate{return new System.Drawing.Point(-99000,-99000);};
                        Host.KeySample=delegate{return false;};
                        ui.Start(false,false);Wait();
                        if(!args.Contains("speech-only")){
                            SampleAlbum(opt);SignalTests();JournalTests();
                        }
                        RealQuick(opt);SyntheticCall();
                    }
                    log.WriteLine("PASS "+total+" assertions");return 0;
                }catch(Exception e){log.WriteLine(e);return 1;}
            }
        }
    }
    internal static class FourProof {
        [STAThread]static int Main(string[] args){return InPlaceProof.Fourth(args);}
    }
}
