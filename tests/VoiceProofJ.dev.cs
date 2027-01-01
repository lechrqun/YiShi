// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
namespace YiShi {
    internal sealed partial class DeskPanel {
        internal void VerifyCharacters(){
            Wave output=null;
            VoiceSink=w=>{VoiceProofJ.Ensure(output==null,"only one final preview");output=w;};
            opt.MandarinReading=1;
            loadedText=true;original.Text="Could I switch to an earlier train?";first="en";second="zh";loadedText=false;
            TranslateQuick();VoiceProofJ.Pump(()=>quickTask==null);
            VoiceProofJ.Ensure(translated.Text.Length>2 && Status.Contains("本机离线模型"),"translated train sentence");
            Console.WriteLine("translation "+translated.Text);
            read.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,read));VoiceProofJ.Pump(()=>quickTask==null);
            VoiceProofJ.Ensure(output!=null&&Status.Contains("阿川"),"play train actor "+Status);
            VoiceProofJ.Write("train",output);
            var previous=output;output=null;
            read.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,read));VoiceProofJ.Pump(()=>quickTask==null);
            VoiceProofJ.Ensure(output==previous,"exact cached actor replay");
            output=null;opt.MandarinReading=2;
            string text="你好！\n今天的会议改到下午，请带上昨天的资料。我们在车站门口见面。最后，请记得带好钥匙。";
            translated.Text=text;
            translated.Select(0,2);UpdateQuick();
            VoiceProofJ.Ensure(read.Content.ToString()=="朗读选段","visible partial selection");
            read.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,read));VoiceProofJ.Pump(()=>quickTask==null);
            VoiceProofJ.Ensure(output!=null&&Status.Contains("晴晴"),"short selection "+Status);
            VoiceProofJ.Write("short",output);output=null;
            translated.Select(0,0);UpdateQuick();
            read.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,read));VoiceProofJ.Pump(()=>quickTask==null);
            VoiceProofJ.Ensure(output!=null&&Status.Contains("晴晴"),"paragraph retained actor "+Status);
            VoiceProofJ.Write("paragraph",output);
            VoiceProofJ.Ensure(output.Pcm.Length>24000*2*4&&output.Pcm.Skip(output.Pcm.Length-7000).All(x=>x==0),"long speech and final guard");
            output=null;
            int count=replay.Count;
            Listen("这是一段取消测试，不能在取消之后再播放。","zh");StopQuick();
            VoiceProofJ.Ensure(quickTask==null&&replay.Count==count && output==null,"no cancelled replay");
            var longText=String.Concat(Enumerable.Repeat("你好，明天上午见。带上资料和门票。",24))+"记得带好钥匙。";
            var parts=ManualVoice.Chunks(longText);
            VoiceProofJ.Ensure(parts!=null&&String.Concat(parts)==longText&&parts.Max(p=>p.Length)<=32,"all characters > 200 retained");
            var batch=new SpeechBatch(3,i=>{if(i==2)throw new InvalidOperationException("cut");return new Wave(new byte[4],24000);},CancellationToken.None);
            bool failed=false;try{batch.Complete();}catch(InvalidOperationException e){failed=e.Message=="cut";}
            VoiceProofJ.Ensure(failed,"partial generation never counts as a success");
            VoiceProofJ.Ensure(ManualVoice.Parts("你好！明天10:30再见。","zh",false).Length>0,"short and mixed");
            Directory.CreateDirectory("tests");
            loadedText=true;translated.Text="我能改乘早一点的车吗？";loadedText=false;
            Note("按 Enter 翻译，也可以选中一段译文再朗读");UpdateQuick();
            StudioProof.Save("quick-start",this,542,566);
            englishVoices.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,englishVoices));
            var choices=quickChoices.Children.OfType<WrapPanel>().Single();
            VoiceProofJ.Ensure(choices.Children.Count==8,"english manual menu has eight voice options");
            UpdateLayout();
            var viewport=surface.Children.OfType<ScrollViewer>().FirstOrDefault();
            if(viewport!=null)viewport.ScrollToBottom();
            StudioProof.Save("manual-en",this,542,566);
            var pick=(Button)choices.Children[6];
            pick.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,pick));
            VoiceProofJ.Ensure(opt.EnglishReading==6 && opt.MandarinReading==2,"English choice independent of Mandarin");
            sourceRead.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,sourceRead));
            VoiceProofJ.Pump(()=>quickTask==null);
            VoiceProofJ.Ensure(output!=null&&Status.Contains("瑞安"),"read English original "+Status);
            VoiceProofJ.Write("actor-en",output);output=null;
            first="zh";second="en";opt.EnglishReading=1;
            translated.Text="We will be at the ticket office at seven.";translated.Select(0,0);UpdateQuick();
            read.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,read));VoiceProofJ.Pump(()=>quickTask==null);
            VoiceProofJ.Ensure(output!=null&&Status.Contains("快速男声"),"read English translation "+Status);
            VoiceProofJ.Write("fast-en",output);
            var track=new ListeningTrack{Set="故事",Title="A train"};
            track.Beats.Add(new StudyBeat{Primary="Can you hear my voice now?",Voice=0});
            track.Beats.Add(new StudyBeat{Primary="I can hear you.",Voice=1});
            opt.EnglishReading=6;
            using(var lesson=new LessonStream(track,false,0,"",opt))
            using(var engine=new LocalEngine()){
                VoiceProofJ.Ensure(lesson.Speaker(0)==4 && lesson.Speaker(1)==5,"English story pair and narration");
                VoiceProofJ.Write("story",lesson.Render(engine,0,CancellationToken.None));
            }
            ReleaseVoice();
        }
    }
    internal sealed partial class Studio {
        internal void SimulateVoiceRoute(){
            Directory.CreateDirectory("tests");
            var pair=CablePair.VoiceTestPair();
            int n=0;
            var lengths=new System.Collections.Generic.List<int>();
            PlaybackProbe=(id,clip,cancel)=>{
                if(id!="fixture-send")throw new InvalidOperationException();
                lengths.Add(clip.Pcm.Length);Interlocked.Increment(ref n);
            };
            RouteProbe=p=>p==pair;
            from="en";to="zh";tab=1;
            ProofPage(1);
            opt.CallVoice=2;
            DrawPage();ChooseOutgoing();StudioProof.Save("english",Proof,W,H);HideChoices();
            from="zh";to="en";DrawPage();ChooseOutgoing();StudioProof.Save("mandarin",Proof,W,H);HideChoices();
            from="en";to="zh";opt.CallVoice=0;
            listening=new Listening(from,to,true);
            route=pair;
            var line=new SpokenLine{From=to,To=from,Side=1,heard="你现在听得到我的声音吗？",translated="Can you hear my voice now?"};
            Submit(line);SetOutgoing("en",3);Submit(line);
            VoiceProofJ.Pump(()=>sending==null);
            VoiceProofJ.Ensure(n==2&&sentLines==2&&lengths[0]!=lengths[1]&&route==pair,"live voice change between utterances");
            line.translated="This second test is deliberately cancelled.";
            Submit(line);Disarm(false);
            VoiceProofJ.Ensure(n==2&&outgoing.Count==0&&senderVoice==null,"no output after disconnect");
            StopLive(false);
        }
    }
    internal static class VoiceProofJ {
        static int count;
        internal static void Ensure(bool good,string label){if(!good)throw new Exception(label);count++;Console.WriteLine("ok "+label);}
        internal static void Pump(Func<bool> done){
            var sw=Stopwatch.StartNew();
            while(!done()){
                if(sw.Elapsed.TotalSeconds>180)throw new TimeoutException();
                var f=new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>f.Continue=false));
                Dispatcher.PushFrame(f);Thread.Sleep(8);
            }
        }
        internal static void Write(string name,Wave wave){
            if(wave.Pcm.Length<4000||Studio.Peak(wave.Pcm)<40)throw new Exception("empty "+name);
            using(var b=new BinaryWriter(File.Create(name+".wav"))){
                b.Write(Encoding.ASCII.GetBytes("RIFF"));b.Write(36+wave.Pcm.Length);
                b.Write(Encoding.ASCII.GetBytes("WAVEfmt "));b.Write(16);b.Write((short)1);b.Write((short)1);
                b.Write(wave.Rate);b.Write(wave.Rate*2);b.Write((short)2);b.Write((short)16);
                b.Write(Encoding.ASCII.GetBytes("data"));b.Write(wave.Pcm.Length);b.Write(wave.Pcm);
            }
        }
        [STAThread] public static int Main(string[] args){
            try{
                if(!File.Exists("preview.tag")||args.Length<1||!Directory.Exists(args[0]))throw new Exception("requires isolated preview");
                Locations.PointTo(AppDomain.CurrentDomain.BaseDirectory,args[0]);
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                Ensure(ResourceStore.Has("voice-zh-plus") && Wave.Supports("zh") && Wave.Supports("en"),"local models");
                if(!args.Contains("calls")){
                    using(var ui=new Controller(new Options{GuideSeen=true,Motion="off",HolidayMusic=false,MandarinReading=1})){
                        var desk=new DeskPanel(ui,"quick");desk.VerifyCharacters();
                    }
                }
                Ensure(Studio.VoiceList("zh").Length==6 && Studio.VoiceList("en").Length==8 && Studio.VoiceList("uk").Length==2,"voice menus");
                var hashes=new System.Collections.Generic.HashSet<string>();
                using(var engine=new LocalEngine()){
                    foreach(int id in Studio.VoiceList("en")){
                        var timer=Stopwatch.StartNew();
                        int index=Studio.CharacterIndex("en",id);
                        if(id==0||id==2)engine.PrepareVoice("en",index<0?0:index,index>=0);
                        long warm=timer.ElapsedMilliseconds;
                        var part=Studio.OutgoingBatch(engine,"Can you hear my voice now?","en",id,1,"",CancellationToken.None);
                        var clip=part.Complete();Write("call"+id,clip);
                        Ensure(hashes.Add(Convert.ToBase64String(System.Security.Cryptography.SHA256.Create().ComputeHash(clip.Pcm))),"en "+id+" prep "+warm+" synth "+(timer.ElapsedMilliseconds-warm)+" ms");
                    }
                    var clock=Stopwatch.StartNew();
                    var next=Studio.OutgoingBatch(engine,"I will meet you at the station. Please remember to bring your keys.","en",2,1,"",CancellationToken.None);
                    next.At(0);long first=clock.ElapsedMilliseconds;
                    var full=next.Complete();
                    Ensure(next.Count>=2&&full.Pcm.Length>next.At(0).Pcm.Length,"first chunk "+first+" ms total "+clock.ElapsedMilliseconds);
                    Write("split",full);
                }
                var room=new Studio(new Options{GuideSeen=true,Source="en",Target="zh",ToolsTheme="light"});
                room.SimulateVoiceRoute();room.Close();
                Console.WriteLine("PASS "+count);return 0;
            }catch(Exception e){Console.WriteLine(e);return 1;}
        }
    }
}
