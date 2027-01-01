// SPDX-License-Identifier: GPL-3.0-only
// Off-screen, synthetic-only exercise of the production WPF controls.
using System;
using System.Linq;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Windows.Media;
namespace YiShi {
    internal sealed partial class Studio {
        static void VerifyCast(bool ok,string label){if(!ok)throw new Exception("Cast check: "+label);}
        static IEnumerable<Button> VoiceButtons(DependencyObject n){
            if(n==null)yield break;
            if(n is Button)yield return (Button)n;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(n);i++)
                foreach(var b in VoiceButtons(VisualTreeHelper.GetChild(n,i)))yield return b;
        }
        static void ClickVoice(Button b){
            if(!b.IsEnabled)throw new Exception("Disabled cast button");
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        void OpenMandarin(int sceneId=0){
            tab=2;NativeSample();DrawPage();ChangeStudy(StudySection.Dialogues);
            ChangePracticePair("zh","en");dialogueSwap=false;
            dialogueSet=lessons.Where(IsDialogue).Select(l=>l.Set).Distinct().ElementAt(sceneId);
            DrawPage();StudioProof.Layout(Proof,W,H);
        }
        internal void CheckCastUI(bool playback){
            Directory.CreateDirectory("tests");
            OpenMandarin();
            VerifyCast(sceneCastButtons.Count==4,"four switches");
            var scene=lessons.Where(l=>IsDialogue(l) && l.Set==dialogueSet).ToArray();
            opt.SetCast(0,"01");DrawPage();
            StudioProof.Save("cast",Proof,W,H);
            for(int i=0;i<4;i++){
                var b=sceneCastButtons[i];
                var p=b.TranslatePoint(new Point(b.ActualWidth/2,b.ActualHeight/2),Proof);
                VerifyCast(b.ActualWidth>=46 && b.ActualHeight>=27 && VisualTreeHelper.HitTest(Proof,p)!=null,"hit "+i);
            }
            ClickVoice(sceneCastButtons[0]);StudioProof.Save("chooser",Proof,W,H);
            var buttons=VoiceButtons(Proof).Where(b=>b.ToolTip!=null && b.ToolTip.ToString().StartsWith("晴晴")).ToArray();
            VerifyCast(buttons.Length==1,"chooser menu");ClickVoice(buttons[0]);
            VerifyCast(opt.CastAt(0)=="21" && opt.CastAt(4)=="01","per scene");
            ClickVoice(swapParts);VerifyCast(opt.CastAt(0)=="12","swap");
            SetPart(scene[0],0);VerifyCast(opt.CastAt(0)=="02","two women");
            StudioProof.Save("two-women",Proof,W,H);
            SetPart(scene[0],2);VerifyCast(opt.CastAt(0)=="20","occupied swap");
            SetPart(scene[0],1);SetPart(scene[1],3);
            VerifyCast(opt.CastAt(0)=="13" && opt.Save() && Options.Load().CastAt(0)=="13","persist two men");
            for(int i=0;i<4;i++)for(int j=0;j<4;j++)if(i!=j){
                opt.SetCast(0,""+i+j);
                for(int k=0;k<scene.Length;k++){
                    VerifyCast(SceneVoice(scene[k],"zh",false)==(k%2==0?i:j),"zh actor");
                    VerifyCast(SceneVoice(scene[k],"zt",true)==(k%2==0?j:i),"zt actor");
                    VerifyCast(SceneVoice(scene[k],"en",false)==k%2,"unaffected English");
                }
            }
            opt.SetCast(0,"46");VerifyCast(opt.CastAt(0)=="01","corrupt");
            opt.SetCast(0,"22");VerifyCast(opt.CastAt(0)=="01","duplicate");
            opt.SetCast(0,"01");DrawPage();
            Console.WriteLine("PASS WPF actor selector, switched/duplicate cast, 12 pairings, per-scene preferences, restart, non-Mandarin isolation");
            if(!playback)return;
            Wave captured=null;int deliveries=0;
            PlaybackProbe=delegate(string target,Wave data,CancellationToken token){token.ThrowIfCancellationRequested();captured=data;Interlocked.Increment(ref deliveries);};
            opt.SetCast(0,"23");DrawPage();PlayDialogue(scene,0,false);
            SpokenTestUntil(()=>playing==null);
            VerifyCast(deliveries==1 && captured!=null,"single row");
            byte[] original=captured.Pcm;OpenLesson(scene[0]);
            StudioProof.Save("cast-reader",Proof,W,H);
            VerifyCast(UsesSceneCast(Prompt,A),"reader keeps role");
            Say(Prompt,A);SpokenTestUntil(()=>playing==null);
            VerifyCast(deliveries==2 && original.SequenceEqual(captured.Pcm),"same in reader");
            Word(SceneFocus);SpokenTestUntil(()=>pendingWord!=studyTicket);
            VerifyCast(UsesSceneCast(Prompt,A),"focus keeps role");
            Say(Prompt,A);SpokenTestUntil(()=>playing==null);
            VerifyCast(deliveries==3 && captured.Pcm.SequenceEqual(narrator.Say(Prompt,A,2,1).Pcm),"focus voice");
            Console.WriteLine("PASS line replay + reader PCM identical, focus word matches selected role");
            OpenMandarin();opt.SetCast(0,"01");deliveries=0;
            var flag=new ManualResetEventSlim(false);
            PlaybackProbe=delegate(string target,Wave data,CancellationToken t){
                if(Interlocked.Increment(ref deliveries)==1){flag.Set();t.WaitHandle.WaitOne(4000);t.ThrowIfCancellationRequested();}
            };
            PlayDialogue(scene,0,true);SpokenTestUntil(()=>flag.IsSet);
            VerifyCast(dialoguePlaying && !swapParts.IsEnabled && sceneCastButtons.All(b=>!b.IsEnabled),"locked during playback");
            StopSpeech();VerifyCast(!dialoguePlaying && sceneCastButtons.All(b=>b.IsEnabled),"unlocked");
            var sizes=new List<int>();
            PlaybackProbe=delegate(string target,Wave data,CancellationToken t){
                t.ThrowIfCancellationRequested();lock(sizes){sizes.Add(data.Pcm.Length);if(sizes.Count==1)Volatile.Write(ref opt.VoiceSpeed,1.35);}
            };
            opt.VoiceSpeed=1;PlayDialogue(scene,0,true);SpokenTestUntil(()=>playing==null);
            var goal=narrator.Say(StudyPhrases.Sentence(scene[1],"zh"),"zh",1,1.35);
            VerifyCast(sizes.Count==4 && deliveries==1 && sizes[1]==goal.Pcm.Length+48*ReplyGap(StudyPhrases.Sentence(scene[1],"zh"),StudyPhrases.Sentence(scene[2],"zh"),1.35),"prefetch and stop");
            opt.VoiceSpeed=1;Console.WriteLine("PASS stop, immediate replay, next-line 1.35x while playing, no stale delivery");
        }
        internal void CheckFreeReading(){
            tab=2;opt.StudyFrom="zh";opt.StudyTo="en";opt.MandarinReading=0;
            LoadStudy(new SpokenLine{From="zh",To="en",Side=3,heard="明天早上一起去图书馆吗？",translated="Shall we go to the library tomorrow?"});
            DrawPage();StudioProof.Save("free",Proof,W,H);
            VerifyCast(CanReadFreely(Prompt,A) && !CanReadFreely("Hello","en") && !CanReadFreely("9:30 出发","zh") && !CanReadFreely(new string('读',41),"zh"),"routing");
            int count=0;Wave last=null;
            PlaybackProbe=delegate(string target,Wave data,CancellationToken t){last=data;Interlocked.Increment(ref count);};
            Say(Prompt,A);SpokenTestUntil(()=>playing==null);
            VerifyCast(count==1 && readingSample!=null && ReferenceEquals(last,readingSample.Audio),"optional engine "+status.Text);
            var first=last;Say(Prompt,A);SpokenTestUntil(()=>playing==null);
            VerifyCast(count==2 && ReferenceEquals(first,last),"reuse");
            ClearReading();Say(Prompt,A);Thread.Sleep(225);StopSpeech();
            VerifyCast(playing==null && count==2,"cancel own helper");
            Console.WriteLine("PASS optional Mandarin short sentence, in-memory repeat, cancellation, scope checks");
        }
    }
}
