// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Text;
using System.Reflection;
using System.Windows.Threading;

namespace YiShi {
    internal static partial class InPlaceProof {
        static T ReadStudio<T>(string name){
            return (T)typeof(Studio).GetField(name,BindingFlags.NonPublic|BindingFlags.Instance).GetValue(ui.Room);
        }
        static void RenderTrack(string file,int turns){
            using(var memory=new MemoryStream()){
                int count=0,sr=0;
                ui.Room.PlaybackProbe=(id,wav,token)=>{
                    if(Studio.Peak(wav.Pcm)<40)throw new Exception("empty audio");
                    if(sr!=0 && sr!=wav.Rate)throw new Exception("inconsistent rate");
                    sr=wav.Rate;memory.Write(wav.Pcm,0,wav.Pcm.Length);Interlocked.Increment(ref count);
                    Thread.Sleep(109);
                };
                Call("TogglePlayer");
                Until(()=>Volatile.Read(ref count)>=1 || ReadStudio<LessonStream>("streamPlayer")==null,"first line "+file,55000);
                if(ReadStudio<LessonStream>("streamPlayer")!=null){
                    Call("TogglePlayer");Wait(180);int prior=Volatile.Read(ref count);Wait(170);
                    Check(prior==Volatile.Read(ref count),"pause "+file);Call("TogglePlayer");
                }
                Until(()=>ReadStudio<LessonStream>("streamPlayer")==null,"end "+file,119000);
                Check(count==turns && sr>0,"all "+count+" lines rendered · "+file+" · "+(sr>0?memory.Length/sr/2:0)+"s");
                SaveAudio(file,new Wave(memory.ToArray(),sr));
            }
        }
        internal static int ListeningProof(string[] args){
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
            using(log=TextWriter.Synchronized(new StreamWriter("checks.txt",false,Encoding.UTF8){AutoFlush=true})){
                try{
                    if(!File.Exists("preview.tag") || args.Length<1 || !Directory.Exists(args[0]))throw new Exception("isolated model root required");
                    Locations.PointTo(AppDomain.CurrentDomain.BaseDirectory,args[0]);
                    var all=ListeningTrack.Read();
                    Check(all.Count==24 && all.Select(t=>t.Title).Distinct().Count()==all.Count,"24 distinct listening tracks");
                    Check(all.Where(t=>t.Set=="长对话").All(t=>t.Beats.Count>=12 && t.Beats.Select(b=>b.Voice).Distinct().Count()==2),"long dialogues 12 or more turns, two speakers");
                    Check(all.Where(t=>t.Set=="故事").Count()==4 && all.Count(t=>t.Questions.Count==3)==8,"4 stories + 8 exams");
                    Check(all.SelectMany(t=>t.Beats).All(b=>!String.IsNullOrWhiteSpace(b.Primary) && b.Primary.Length<480 &&
                        !String.IsNullOrWhiteSpace(b.Secondary) && b.Secondary.Length<480),"all "+all.Sum(t=>t.Beats.Count)+" bilingual lines playable lengths");
                    Check(all.SelectMany(t=>t.Questions).All(q=>q.Key>=0 && q.Key<3 && q.Why.Length>5 && q.Options.Distinct().Count()==3),"24 valid answer keys and rationales");
                    File.WriteAllText("自选.srt","1\r\n00:00:00,123 --> 00:00:01,803\r\nA: Hello!|你好！\r\n\r\n2\r\n00:00:02,100 --> 00:00:03,290\r\n乙：How are you?|你好吗？");
                    var item=ListeningTrack.FileInput(Path.GetFullPath("自选.srt"),"en");
                    Check(item.Beats.Count==2 && item.Beats[0].Primary=="Hello!" && item.Beats[1].Voice==1 && item.Beats[1].Secondary=="你好吗？","imported SRT with speaker roles and translations");
                    foreach(var code in YiShi.Language.All){
                        var parsed=ListeningTrack.Text("甲：One.\n乙：Two.\nA: Three.\nB: Four.","test",code.Code);
                        if(parsed.Language!=code.Code || !parsed.Beats.Select(b=>b.Voice).SequenceEqual(new[]{0,1,0,1}))throw new Exception(code.Code);
                    }
                    Check(true,"text role parser for all 15 language selections");
                    var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                    SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                    var opt=new Options{GuideSeen=true,Motion="off",HolidayMusic=false,MandarinReading=1};
                    using(ui=new Controller(opt)){
                        ui.Dock.Sample=delegate{return new System.Drawing.Point(-99000,-99000);};
                        Host.KeySample=delegate{return false;};
                        ui.Start(false,false);Wait();ui.GoDesk("learn");Wait(100);
                        Press("情景对话");Shot("shorts");Press("长对话");Shot("long");Wait();
                        RenderTrack("长对话-改签那班早车.wav",14);
                        Press("考试听力");Shot("exam");Press("答题");Shot("question");Press("B    Outside");Shot("answer");
                        Press("下一题");Call("HideChoices");
                        RenderTrack("模拟听力-校车改线.wav",8);
                        Press("故事");Shot("story");RenderTrack("故事-寄往昨天的明信片.wav",14);
                        Press("我的导入");Shot("import");Call("ImportLesson",Path.GetFullPath("自选.srt"));Shot("srt");
                        RenderTrack("导入字幕.wav",2);
                        string source=Path.GetFullPath("导入字幕.wav");
                        Call("ImportLesson",source);Shot("file");
                        Check(ReadStudio<ListeningTrack>("selectedTrack").Media==source,"import audio via application");
                        long n=0;FilmFile.Decode(source,CancellationToken.None,pcm=>n+=pcm.Length);
                        Check(n>32000,"Media Foundation decoded imported WAV");
                        Press("移出");Check(File.Exists(source),"remove keeps source");
                        Call("OpenListening",0);Press("英文朗读");
                        Check(ReadStudio<bool>("secondaryVoice"),"play Chinese side");
                        Call("GoBeat",12,false);RenderTrack("中文-母女改签节选.wav",2);
                        opt.ToolsTheme="dark";StudioUI.Configure("dark");Call("DrawPage");Shot("night");
                    }
                    log.WriteLine("PASS "+total+" assertions");return 0;
                }catch(Exception e){log.WriteLine(e);return 1;}
            }
        }
    }
    internal static class ListenLibraryProof {
        [STAThread]static int Main(string[] args){return InPlaceProof.ListeningProof(args);}
    }
}
