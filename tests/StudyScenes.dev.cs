// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
// Synthetic speech only. The DEV probe intercepts each wave before playback.
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Threading;

namespace YiShi {
    internal sealed partial class Studio {
        internal void TestScenes(){
            tab=2;NativeSample();DrawPage();
            StudioProof.Save("scene-entry",Proof,W,H);
            var pool=lessons.Where(IsDialogue).ToArray();
            var languages=YiShi.Language.All.Select(l=>l.Code).ToArray();
            var count=0;
            foreach(var first in languages){
                for(int n=0;n<=6;n++){
                    var intro=StudyPhrases.Prompt(first,n);
                    if(String.IsNullOrWhiteSpace(intro) || intro.Length>StudyCoach.TextLimit)throw new Exception("intro "+first);
                }
                foreach(var second in languages){
                    if(first==second)continue;
                    foreach(var item in pool){
                        var line=StudyPhrases.Pair(item,first,second);
                        string term=StudyPhrases.Focus(item,first);
                        if(line.From!=first || line.To!=second || line.heard.Length>180 || line.translated.Length>180 ||
                            !line.heard.ToLowerInvariant().Contains(term.ToLowerInvariant()) ||
                            line.heard.IndexOfAny(new[]{'[',']'})!=-1)throw new Exception("pair "+first+" "+term);
                        count++;
                    }
                }
            }
            if(count!=8400)throw new Exception("missing pair");
            Console.WriteLine("PASS "+count+" localized scene rows across 210 ordered pairs and 105 prompts");
            ChangeStudy(StudySection.Dialogues);
            foreach(var code in languages){
                ChangePracticePair(code,code=="zh"?"en":"zh");
                if(A!=code)throw new Exception("dropdown");
                OpenLesson(pool[2]);
                var word=SceneFocus;
                Word(word);
                SpinUntil(()=>card!=null);
                if(String.IsNullOrWhiteSpace(card.meaning) || A!=code)throw new Exception("word "+code);
                if(code=="ja")StudioProof.Save("scene-word",Proof,W,H);
                ChangeStudy(StudySection.Dialogues);
            }
            ChangePracticePair("ja","fr");StudioProof.Save("scene-pair",Proof,W,H);
            ChangeStudy(StudySection.Coach);
            if(A!="ja" || coach!=null)throw new Exception("coach");
            StudioProof.Save("scene-coach",Proof,W,H);
            using(var pass=new System.Security.SecureString())
            using(var session=new StudyCoach("http://127.0.0.1:10715/v1/chat/completions","local",pass,1)){
                var body=System.Text.Encoding.UTF8.GetString(session.Body(StudyPhrases.Prompt("ja",0),"テスト","ja"));
                if(!body.Contains("only in ja") || body.Contains("English"))throw new Exception("wrong prompt language");
            }
            ChangeStudy(StudySection.Dialogues);
            Console.WriteLine("PASS per-language dictionary cards, study language persistence, local coach selection");
            if(!ResourceStore.Has("voice-en"))return;
            ChangePracticePair("en","zh");
            var scene=pool.Where(l=>l.Set==dialogueSet).ToArray();
            var waves=new List<int>();int played=0;
            using(var release=new ManualResetEventSlim(false)){
                PlaybackProbe=delegate(string output,Wave wave,CancellationToken token){
                    lock(waves)waves.Add(wave.Pcm.Length);
                    if(Interlocked.Increment(ref played)==1)release.Wait(token);
                };
                PlayDialogue(scene,0,true);
                SpinUntil(()=>Volatile.Read(ref played)==1);
                if(!dialoguePlaying || dialogueRow!=0 || !StudyBusy)throw new Exception("no active row");
                opt.VoiceSpeed=1.35;
                Host=new Palette(null,opt);
                opt.StudioDetached=false;DrawPage();StudioProof.Save("scene-inline",Proof,W,566);
                if(!Inline || !dialoguePlaying || dialogueRow!=0 || playing==null)throw new Exception("inline interrupted playback");
                opt.StudioDetached=true;Host.Close();Host=null;
                DrawPage();StudioProof.Save("scene-playing",Proof,W,H);
                if(!dialoguePlaying || dialogueRow!=0 || playing==null)throw new Exception("redraw interrupted playback");
                release.Set();
                SpinUntil(()=>playing==null);
                if(played!=4 || waves.Any(x=>x<24000) || dialogueRow!=-1 || dialoguePlaying)throw new Exception("play count "+played+" "+status.Text);
                Console.WriteLine("PASS synthetic EN sequence, speed change during playback, output probe lengths "+String.Join("/",waves));
                played=0;release.Reset();
                ChangePracticePair("zh","en");
                PlayDialogue(scene,0,true);SpinUntil(()=>Volatile.Read(ref played)==1);
                StopSpeech();SpinUntil(()=>playing==null);
                if(dialoguePlaying || dialogueRow!=-1)throw new Exception("stop");
                release.Set();
                dialogueSwap=true;PlayDialogue(scene,1,false);
                SpinUntil(()=>playing==null);
                if(played!=2 || SceneVoice(scene[1],A,dialogueSwap)!=SceneVoice(scene[0],A,false))throw new Exception("stale queue");
                Console.WriteLine("PASS synthetic ZH interruption, speaker swap and single line without stale playback");
            }
            if(ResourceStore.Has("multi")){
                var info=tutor.Learn("bibliothèque","Je vais à la bibliothèque.","fr","zh");
                if(String.IsNullOrWhiteSpace(info.meaning))throw new Exception("missing meaning");
                Console.WriteLine("PASS local French lookup "+info.meaning+" / "+info.exampleTo);
            }
        }
    }
    internal static class StudyScenes {
        [STAThread]static int Main(string[] args){
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            Directory.CreateDirectory("tests");
            StudyLibrary.TestFolder=Path.GetFullPath(Path.Combine("tests","probe-"+Guid.NewGuid().ToString("N")));
            try{
                if(args.Length>0){
                    if(!Package.Preview || !File.Exists("study-test.tag") || Package.Installed)throw new Exception("isolated preview required");
                    var names=ResourceStore.SpeechFor("en").Concat(ResourceStore.SpeechFor("zh")).Concat(ResourceStore.Pair("fr","zh"))
                        .Concat(ResourceStore.Pair("en","zh")).Distinct().ToArray();
                    foreach(var pack in ResourceStore.Resolve(names))ResourceStore.Install(pack,args[0],CancellationToken.None,d=>{});
                }
                var ui=new Studio(new Options{Source="en",Target="zh"});
                try{ui.TestScenes();}finally{ui.Close();}
                return 0;
            }catch(Exception e){Console.WriteLine(e);return 1;}
        }
    }
}
