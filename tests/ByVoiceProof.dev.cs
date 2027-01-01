// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Windows.Threading;

namespace YiShi {
    internal sealed partial class Studio {
        static void SpokenTestUntil(Func<bool> ready){
            var sw=System.Diagnostics.Stopwatch.StartNew();
            while(!ready() && sw.ElapsedMilliseconds<45000){
                var frame=new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{frame.Continue=false;}));
                Dispatcher.PushFrame(frame);Thread.Sleep(9);
            }
            if(!ready())throw new Exception("Timed out waiting for sample");
        }
        internal void CheckOtherPairs(string home){
            foreach(string pair in new[]{"21","03","02","13"}){
                opt.SetCast(0,pair);TestTurns("zh",Path.Combine(home,"搭配"+pair+".wav"));
            }
            opt.SetCast(0,"01");
        }
        internal void TestTurns(string lang,string destination,int sceneIndex=0,bool reverse=false,double speed=1){
            tab=2;NativeSample();DrawPage();
            ChangeStudy(StudySection.Dialogues);
            ChangePracticePair(lang,lang=="en"?"zh":"en");
            dialogueSet=lessons.Where(IsDialogue).Select(l=>l.Set).Distinct().ElementAt(sceneIndex);dialogueSwap=reverse;opt.VoiceSpeed=speed;DrawPage();
            var scene=lessons.Where(l=>IsDialogue(l) && l.Set==dialogueSet).ToArray();
            if(A!=lang || scene.Length!=4 || !Wave.Supports(lang))throw new Exception("scene not ready");
            var waves=new List<Wave>();
            PlaybackProbe=delegate(string output,Wave wave,CancellationToken token){
                token.ThrowIfCancellationRequested();
                lock(waves){
                    if(dialogueRow!=waves.Count || wave.Rate!=24000 || wave.Pcm.Length<=24000 || wave.Pcm.Length%2!=0)
                        throw new Exception("invalid delivery");
                    waves.Add(wave);
                }
            };
            PlayDialogue(scene,0,true);SpokenTestUntil(()=>playing==null);
            if(waves.Count!=4 || dialoguePlaying || dialogueRow!=-1)throw new Exception("incomplete capture: "+status.Text);
            using(var samples=new MemoryStream()){
                for(int i=0;i<scene.Length;i++){
                    string line=StudyPhrases.Sentence(scene[i],lang);
                    int pause=lang!="en" || i==scene.Length-1?0:(line.EndsWith("?")||line.EndsWith("？"))?295:375;
                    byte[] part=waves[i].Pcm;
                    samples.Write(part,0,part.Length);
                    var gap=new byte[2*waves[i].Rate*pause/1000];
                    samples.Write(gap,0,gap.Length);
                    Console.WriteLine("{0} {1} {2} {3:F3}s +{4}ms   {5}",lang,i+1,CastLabel(scene[i],lang,dialogueSwap),part.Length/48000d,pause,line);
                }
                using(var f=new BinaryWriter(new FileStream(destination,FileMode.Create,FileAccess.Write))){
                    f.Write("RIFF".ToCharArray());f.Write((int)samples.Length+36);f.Write("WAVEfmt ".ToCharArray());
                    f.Write(16);f.Write((short)1);f.Write((short)1);f.Write(24000);f.Write(48000);
                    f.Write((short)2);f.Write((short)16);f.Write("data".ToCharArray());f.Write((int)samples.Length);f.Write(samples.ToArray());
                }
                Console.WriteLine("PASS {0} PlayDialogue 4/4 at {2}x, 24kHz 16-bit mono PCM, {1:F3}s",Path.GetFileName(destination),samples.Length/48000d,speed);
            }
        }
    }
    internal static class ByVoiceProof {
        [STAThread]static int Main(){
            Console.OutputEncoding=System.Text.Encoding.UTF8;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            var home=AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
            if(!Package.Preview || Package.Installed || !File.Exists(Path.Combine(home,"voice-fixture.tag")))return 4;
            StudyLibrary.TestFolder=Path.Combine(home,"tests");
            try{
                if(File.Exists("ui-only.tag")){
                    var screen=new Studio(new Options{Source="en",Target="zh",VoiceSpeed=1.0});
                    try{screen.CheckCastUI(false);}finally{screen.Close();}
                    return 0;
                }
                foreach(var pack in ResourceStore.Resolve(ResourceStore.SpeechFor("zh")).ToArray())
                    ResourceStore.Install(pack,Environment.GetEnvironmentVariable("YISHI_TEST_SHELF"),CancellationToken.None,d=>{});
                if(ResourceStore.Has("voice-en") || ResourceStore.Has("voice-zh-plus") || !Wave.Supports("zh") ||
                    ResourceStore.InstalledCount!=3)throw new Exception("Mandarin is not standalone");
                using(var offline=new LocalEngine()){
                    foreach(var script in new[]{"你还好吗？","这个词需要重读。","我明天还给你。","请按 AI 按钮。","明天 09:15 在车站见。"}){
                        var sample=offline.Say(script,"zh",0,1);
                        if(sample.Pcm.Length<15000 || sample.Rate!=24000)throw new Exception("standalone Mandarin sample");
                    }
                }
                Console.WriteLine("PASS independent Chinese install (core, lang-zh, voice-zh), no English or optional models, 5 live text samples");
                var names=ResourceStore.SpeechFor("en").Concat(ResourceStore.SpeechFor("zh")).Concat(ResourceStore.SpeechFor("zt")).Distinct().ToArray();
                foreach(var pack in ResourceStore.Resolve(names))ResourceStore.Install(pack,Environment.GetEnvironmentVariable("YISHI_TEST_SHELF"),CancellationToken.None,d=>{});
                Console.WriteLine("改签车票 · offline production scene, DEV PlaybackProbe captures synthetic PCM before any audio output.");
                var ui=new Studio(new Options{Source="en",Target="zh",VoiceSpeed=1.0});
                try{
                    ui.CheckCastUI(true);
                    ui.TestTurns("zh",Path.Combine(home,"中文.wav"));
                    ui.TestTurns("en",Path.Combine(home,"英语.wav"));
                    ui.TestTurns("zh",Path.Combine(home,"借书.wav"),3);
                    ui.TestTurns("zh",Path.Combine(home,"互换.wav"),0,true);
                    ui.TestTurns("zt",Path.Combine(home,"繁体.wav"));
                    ui.CheckOtherPairs(home);
                    if(File.Exists("times.tag")){
                        var samples=Directory.CreateDirectory(Path.Combine(home,"场景")).FullName;
                        foreach(string lang in new[]{"zh","zt"}){
                            for(int i=0;i<10;i++)
                                ui.TestTurns(lang,Path.Combine(samples,lang+(i+1)+".wav"),i);
                        }
                        foreach(double v in new[]{.65,.8,.9,1.1,1.2,1.35,1.5})
                            ui.TestTurns("zh",Path.Combine(samples,"rate"+v.ToString("0.00",System.Globalization.CultureInfo.InvariantCulture)+".wav"),0,false,v);
                    }
                    if(File.Exists("plus.tag")){
                        var p=ResourceStore.Item("voice-zh-plus");
                        if(!ResourceStore.Has(p.Id))ResourceStore.Install(p,Environment.GetEnvironmentVariable("YISHI_TEST_SHELF"),CancellationToken.None,d=>{});
                        if(ResourceStore.Blocker("voice-zh")==null)throw new Exception("dependency guard");
                        ui.CheckFreeReading();
                    }
                    if(File.Exists("times.tag")){
                        ui.TestTurns("zh",Path.Combine(home,"慢速.wav"),0,false,.75);
                        ui.TestTurns("zh",Path.Combine(home,"加速.wav"),0,false,1.25);
                    }
                }finally{ui.Close();}
                
                return 0;
            }catch(Exception e){Console.WriteLine(e);return 1;}
        }
    }
}
