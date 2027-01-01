// SPDX-License-Identifier: GPL-3.0-only
// Only synthetic texts, a private desktop, sink-only audio, no keys registered.
using System;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Text;
namespace YiShi {
    internal static partial class InPlaceProof {
        internal static void Trial(string origin){
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
            if(!File.Exists("third-test.tag")||!Package.Preview)throw new IOException();
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            log=new StreamWriter("checks.txt",false,Encoding.UTF8){AutoFlush=true};
            try{
                string data=Path.GetFullPath(@"..\fixture\一式资源\1.0.0"),newRoot=Locations.Under(Path.GetFullPath(@"..\relocated"));
                string initial=ResourceStore.Home;
                Check(ResourceStore.Packs.Length==40 && SetupFlow.Parts(0).Length==0 && SetupFlow.Parts(1).Length==9 && SetupFlow.Parts(2).Length==40,"installer 0 / 9 / 40");
                var w=new SetupWindow(1);w.Show();Wait();Shot("setup-lite",w);
                var b=Tree<Button>(w).Single(x=>x.Tag is int&&(int)x.Tag==2);
                b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));Wait();Shot("setup-all",w);w.Close();
                var dest=Path.GetFullPath(@"..\fixture\software");
                try{SetupFlow.Validate(Environment.CurrentDirectory,data);throw new Exception("nonempty allowed");}catch(ArgumentException){}
                if(!Directory.Exists(dest))SetupFlow.CopyShell(origin,dest,data);
                Check(!File.Exists(Path.Combine(dest,"options.json")) && !Directory.Exists(Path.Combine(dest,"资源")) &&
                    File.ReadAllText(Path.Combine(dest,"resources.path"))==data && File.Exists(Path.Combine(dest,"一式.exe")),"clean custom application copy");
                SetupFlow.InstallResources(1,data,CancellationToken.None,(name,f)=>{});
                Check(!ResourceStore.Has("voice-zh-plus") && ResourceStore.Starter.All(ResourceStore.Has) && Wave.Supports("zh")&&Wave.Supports("en"),"actual light + both voices");
                if(!Directory.Exists(newRoot)){
                    var stop=new CancellationTokenSource();stop.Cancel();
                    try{ResourceStore.StageCopy(newRoot,stop.Token,null);throw new Exception("cancel ignored");}catch(OperationCanceledException){}
                    Check(ResourceStore.Home==data,"cancel keeps source");
                }
                ResourceStore.StageCopy(newRoot,CancellationToken.None,null);
                ResourceStore.SwitchHome(newRoot);
                Check(File.Exists(Path.Combine(data,@"core\engine\python.exe")) && ResourceStore.Starter.All(ResourceStore.Has) &&
                    Locations.Current==newRoot && ResourceStore.Interpreter.StartsWith(newRoot),"relocate and persist without deleting original");
                var opt=new Options{Motion="off",HolidayMusic=false};
                using(ui=new Controller(opt)){
                    ui.Dock.Sample=delegate{return new System.Drawing.Point(-99000,-99000);};
                    Host.KeySample=delegate{return false;};
                    ui.Start(false,false);Wait();ui.GoDesk("quick");Wait(90);Shot("lite");
                    var desk=ui.desk;var input=Tree<TextBox>(desk).First(v=>!v.IsReadOnly);
                    Check(desk.ReadyText,"automatic installed pair");
                    input.Text="The blue umbrella is on the wooden table.";Press("翻译");
                    Until(()=>desk.Status.Contains("本机离线模型"),"translated via relocated model");
                    string value="";desk.TextSink=t=>value=t;Press("复制译文");
                    Check(value.Contains("伞") && value.Contains("桌"),"free text actual: "+value);Shot("actual-mt");
                    Wave sound=null;desk.VoiceSink=s=>sound=s;Press("朗读译文");
                    Until(()=>sound!=null,"automatic voice");Check(sound.Rate==24000,"neural not OS");
                    SaveAudio("short-zh.wav",sound);
                    ui.GoDesk("screen");
                    foreach(var part in ResourceStore.Resolve(new[]{"voice-zh-plus"}).ToArray()){
                        ResourceStore.Install(part,ResourceStore.PreviewSource,CancellationToken.None,v=>{});
                    }
                    Check(ManualVoice.CanGenerate("下一班列车什么时候出发？","zh"),"Chinese cast for translated text");
                    Check(ManualVoice.Chunks("这张车票可以改签吗？如果可以的话，我希望能早一点出发。请问周五下午还有去上海的火车吗？").Length>1,"segmentation");
                    Check(ManualVoice.Chunks("好的。")!=null,"short character sentence");
                    const string sample="下一班列车什么时候出发？";
                    ui.GoDesk("quick");Wait();desk=ui.desk;Shot("cast");
                    Press("中文角色");Shot("cast-picker");Press("晴晴");
                    Check(opt.MandarinReading==2 && Options.Load().MandarinReading==2,"persist cast");
                    sound=null;desk.VoiceSink=v=>sound=v;desk.AcceptTranslation(sample,"zh");
                    Until(()=>sound!=null && desk.Status.Contains("晴晴")&&!desk.Status.Contains("准备"),"screen result voice",62000);
                    SaveAudio("result-role2.wav",sound);Wait(100);
                    ui.GoDesk("film");Wait();Shot("subtitle");
                    Wave movie=null;ui.Room.PlaybackProbe=(port,wav,token)=>movie=wav;StudioSay(sample);
                    Until(()=>movie!=null,"film voice",62000);Wait(120);
                    Check(movie.Pcm.SequenceEqual(sound.Pcm),"same text role & PCM across film and quick");
                    ui.GoDesk("call");Wait();Shot("call");
                    Wave call=null;ui.Room.PlaybackProbe=(port,wav,token)=>call=wav;StudioSay(sample);
                    Until(()=>call!=null,"call voice",62000);Wait(130);
                    Check(call.Pcm.SequenceEqual(sound.Pcm),"same role for manual call");
                    ui.GoDesk("learn");Wait();ui.GoDesk("quick");Wait();
                    var quick=ui.desk;quick.VoiceSink=v=>sound=v;
                    Press("中文角色");Press("小禾");sound=null;quick.AcceptTranslation("改签需要收费吗？","zh");
                    Until(()=>sound!=null && quick.Status.Contains("小禾"),"A cast approved phrase",60000);SaveAudio("小禾改签.wav",sound);
                    ui.GoDesk("resources");Wait();Shot("installed");
                    Check(Directory.Exists(data)&&Locations.Current==newRoot,"original and copied resource roots present");
                }
                log.WriteLine("PASS "+total+" assertions");
            }catch(Exception e){log.WriteLine(e);throw;}finally{log.Dispose();}
        }
        static void StudioSay(string text){typeof(Studio).GetMethod("Say",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance).Invoke(ui.Room,new object[]{text,"zh"});}
        static void SaveAudio(string path,Wave sound){
            using(var wav=new BinaryWriter(File.Create(path))){
                wav.Write(Encoding.ASCII.GetBytes("RIFF"));wav.Write(sound.Pcm.Length+36);wav.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                wav.Write(16);wav.Write((short)1);wav.Write((short)1);wav.Write(sound.Rate);wav.Write(sound.Rate*2);
                wav.Write((short)2);wav.Write((short)16);wav.Write(Encoding.ASCII.GetBytes("data"));wav.Write(sound.Pcm.Length);wav.Write(sound.Pcm);
            }
        }
    }
    internal static class ThreeProof {
        [STAThread]static int Main(string[] args){try{InPlaceProof.Trial(args[0]);return 0;}catch{return 3;}}
    }
}
