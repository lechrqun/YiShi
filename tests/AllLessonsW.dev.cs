// SPDX-License-Identifier: GPL-3.0-only
#if DEV
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;
namespace YiShi {
 internal static class CheckAllLessons {
   [STAThread] public static int Main(string[] a){
    if(!File.Exists("isolated.flag")||!File.Exists("preview.tag")||!Locations.Same(Environment.CurrentDirectory,AppDomain.CurrentDomain.BaseDirectory)||a.Length!=2)return 2;
    try{
     if(a[1]!="en"&&a[1]!="zh"&&a[1]!="imports")return 2;
     CoreSound.OfflineDemo=true;
     Locations.PointTo(AppDomain.CurrentDomain.BaseDirectory,a[0]);
     if(!Locations.Same(Locations.SettingsRoot,Environment.CurrentDirectory))return 3;
     var app=new Application {ShutdownMode=ShutdownMode.OnExplicitShutdown};
     SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
     var o=new Options{EnglishReading=0,Motion="off",HolidayMusic=false,ToolsTheme="light",GuideSeen=true,StudyFrom="en",StudyTo="zh",VoiceSpeed=1};
     I18n.Start(o.InterfaceLanguage);StudioUI.Configure("light");
     var w=new Studio(o);w.AllBeats(a[1]);w.Close();return 0;
    }catch(Exception e){Console.WriteLine("FAIL "+e.GetBaseException().Message+" "+e.GetBaseException().StackTrace);return 1;}
   }
 }
 internal sealed partial class Studio{
  static void UiPoll(Func<bool> check,int deadline){
    var sw=Stopwatch.StartNew();
    while(!check()){
      if(sw.ElapsedMilliseconds>deadline)throw new TimeoutException();
      var fr=new DispatcherFrame();Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>fr.Continue=false));
      Dispatcher.PushFrame(fr);Thread.Sleep(8);
    }
  }
  static void UiHold(int time){var sw=Stopwatch.StartNew();UiPoll(()=>sw.ElapsedMilliseconds>=time,time+3000);}
  internal void AllBeats(string lang){
   Action<bool,string> check=ReviewW.Check;
   tab=2;ChooseFirst();DrawPage();PressW("听力馆");
   var tracks=listeningShelf.Where(x=>!x.Imported).ToArray();
   check(tracks.Length==24 && tracks.Select(t=>t.Title).Distinct().Count()==24,"24 distinct tracks");
   check(tracks.Where(t=>t.Set=="长对话").All(t=>t.Beats.Count>=12 && t.Beats.Select(b=>b.Voice).Distinct().Count()==2),"long dialogues with both roles");
   check(tracks.Count(t=>t.Set=="故事")==4 && tracks.Count(t=>t.Questions.Count==3)==8,"4 stories and 8 exams");
   check(tracks.SelectMany(t=>t.Questions).All(q=>q.Key>=0&&q.Key<3&&q.Why.Length>5&&q.Options.Distinct().Count()==3),"24 unique answer sets with explanations");
   check(tracks.SelectMany(t=>t.Beats).All(b=>b.Primary.Length>0&&b.Primary.Length<480&&b.Secondary.Length>0&&b.Secondary.Length<480),"all bilingual rows have both sides");
   foreach(var code in YiShi.Language.All){
    var parsed=ListeningTrack.Text("甲：One.\n乙：Two.\nA: Three.\nB: Four.","test",code.Code);
    if(parsed.Language!=code.Code||!parsed.Beats.Select(b=>b.Voice).SequenceEqual(new[]{0,1,0,1}))throw new Exception(code.Code);
   }
   check(true,"text role import for all 15 language selections");
   int count=0;double seconds=0;int errors=0,total=0;
   PlaybackProbe=(id,wav,token)=>{
    if(Studio.Peak(wav.Pcm)<40||wav.Rate<15000||wav.Pcm.Length<wav.Rate/6)throw new Exception("bad PCM");
    seconds+=wav.Pcm.Length/(double)wav.Rate*.5;Interlocked.Increment(ref count);Thread.Sleep(65);
   };
   Action<string,bool> render=(title,pause)=>{
    int expected=selectedTrack.Beats.Count;count=0;seconds=0;var sw=Stopwatch.StartNew();
    if(PlaybackProbe==null||!CoreSound.OfflineDemo)throw new Exception("private sink required");
    PressW("播放");
    UiPoll(()=>Volatile.Read(ref count)>0||streamPlayer==null,120000);
    if(pause&&streamPlayer!=null){
     TogglePlayer();UiHold(245);int before=Volatile.Read(ref count);UiHold(235);
     check(before==Volatile.Read(ref count)&&lessonPaused,"pause holds position");TogglePlayer();
    }
    UiPoll(()=>streamPlayer==null,240000);
    int actual=Volatile.Read(ref count);
    bool ok=actual==expected;
    if(!ok)errors++;
    total+=actual;
    Console.WriteLine("{0} {1} lines={2}/{3} audio_seconds={4:F2} elapsed_ms={5}",ok?"PASS":"FAIL",title,actual,expected,seconds,sw.ElapsedMilliseconds);
    Console.Out.Flush();
   };
   if(lang=="imports"){
    OpenListening(3);importLanguage="en";
    string f=Path.GetFullPath("test-"+Guid.NewGuid().ToString("N")+".srt");
    File.WriteAllText(f,"1\r\n00:00:00,123 --> 00:00:01,803\r\nA: Hello!|你好！\r\n\r\n2\r\n00:00:02,100 --> 00:00:03,290\r\n乙：How are you?|你好吗？");
    ImportLesson(f);check(selectedTrack.Beats.Count==2&&selectedTrack.Beats[1].Voice==1&&selectedTrack.Beats[1].Secondary=="你好吗？","two SRT roles and translations");
    render("imported SRT",false);PressW("移出");check(File.Exists(f)&&listeningShelf.Count==24,"remove SRT preserves source");
    string file=Path.GetFullPath("import.wav");
    if(!File.Exists(file))throw new Exception("need WAV");
    ImportLesson(file);check(selectedTrack.Media==file,"audio imported");
    PressW("播放");var player=localPlayer;
    check(player!=null&&player.IsMuted,"isolated media player muted");
    UiPoll(()=>player.NaturalDuration.HasTimeSpan&&player.Position.TotalMilliseconds>350,15000);
    TogglePlayer();UiHold(320);var at=player.Position;UiHold(405);
    check((player.Position-at).Duration().TotalMilliseconds<65,"audio pause preserves position");
    player.Position=TimeSpan.FromSeconds(3);TogglePlayer();UiHold(570);
    check(player.Position.TotalSeconds>3&&player.IsMuted,"seek and continue muted");
    foreach(double r in (new double[]{1.5}).Concat(Rates)){
     RateLesson();ReviewW.Layout(root,W,700);
     var b=ReviewW.Children<System.Windows.Controls.Button>(modal).FirstOrDefault(x=>x.IsEnabled&&Convert.ToString(x.ToolTip)==RateName(r));
     if(b==null)throw new Exception("choice not available "+r);
     b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));UiHold(98);
     check(localPlayer==player&&Math.Abs(player.SpeedRatio-r)<.012&&player.IsMuted,"playback speed "+r+" actual="+player.SpeedRatio+" position_ms="+(int)player.Position.TotalMilliseconds);
    }
    PressW("停止");check(localPlayer==null,"file player closed");
    PressW("移出");check(File.Exists(file)&&listeningShelf.Count==24,"removed imported audio keeps original");
   }else{
    int k=0;foreach(var item in tracks){
     int i=Array.IndexOf(ListeningTrack.Sections,item.Set);
     if(i==1)hideText=false;
     OpenListening(i);SelectLesson(item);DrawPage();
     if(lang=="zh")PressW("英文朗读");
     if((lang=="zh")!=secondaryVoice)throw new Exception("wrong language");
     render(lang+" "+(++k).ToString("D2")+" "+item.Title,k==1);
    }
    check(total==tracks.Sum(x=>x.Beats.Count),"all "+total+" sentences "+lang+" rendered by lesson playback");
   }
   StopLesson();PlaybackProbe=null;check(errors==0,"audio does not use system output; all sections completed");
  }
 }
}
#endif