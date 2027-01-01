// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using U=YiShi.StudioUI;

namespace YiShi {
    internal sealed partial class Studio {
        readonly List<Border> sceneCards=new List<Border>();
        int dialogueRow=-1;
        bool dialoguePlaying,dialogueSwap;
        Button dialogueStart,swapParts;
        static readonly string[] CastNames={"小禾","阿川","晴晴","林叔"};
        static readonly string[] CastTones={"女声  ·  轻柔","男声  ·  清爽","女声  ·  明快","男声  ·  沉稳"};
        int SceneVoice(Lesson line,string language,bool swap){
            int part=(line.SceneIndex&1)^(swap?1:0);
            if(YiShi.Language.Chinese(language))return opt.CastAt(line.SceneIndex)[part]-'0';
            var plan=StudyCast.Scene(line.SceneIndex);
            return language=="en"?plan.Voice(opt,part!=0,true):StudyCast.Gender(plan.Voices[part]-'0');
        }
        string CastLabel(Lesson line,string language,bool swap){
            int which=SceneVoice(line,language,swap);
            return YiShi.Language.Chinese(language)?StudyCast.Name(which):language=="en"?StudyCast.Display(true,which):(which==0?"女声":"男声");
        }
        void SetPart(Lesson line,int value){
            if(!StudyCast.ValidActor(value) || !IsDialogue(line))return;
            int part=(line.SceneIndex&1)^(dialogueSwap?1:0);
            var pair=opt.CastAt(line.SceneIndex).ToCharArray();
            if(pair[part]==(char)('0'+value))return;
            StopSpeech();
            if(pair[1-part]==(char)('0'+value))pair[1-part]=pair[part];
            pair[part]=(char)('0'+value);
            opt.SetCast(line.SceneIndex,new string(pair));Save();DrawPage();
        }
        Button PickCast(Lesson line){
            int current=SceneVoice(line,"zh",dialogueSwap);
            var plan=StudyCast.Scene(line.SceneIndex);
            string who=plan.Role((line.SceneIndex&1)!=0);
            var pick=U.Btn(StudyCast.Name(current)+" ▾",delegate{
                if(dialoguePlaying || Recording)return;
                var ids=StudyCast.MandarinIds;
                string[] options=ids.Select(i=>StudyCast.Name(i)+"      "+StudyCast.CharacterTones[i]+
                    (i!=current && opt.CastAt(line.SceneIndex).IndexOf((char)('0'+i))>=0?"    ·    互换角色":""))
                    .Concat(new[]{"恢复本场推荐配音"}).ToArray();
                Choose("为本场的“"+who+"”换声音",options,Array.IndexOf(ids,current),delegate(int next){
                    if(next==ids.Length){StopSpeech();opt.SetCast(line.SceneIndex,null);Save();DrawPage();return;}
                    if(ids[next]==StudyCast.Mature&&!ResourceStore.Has("voice-zh-plus")){NeedPacks("voice-zh-plus");return;}
                    SetPart(line,ids[next]);
                });
            },"",null,29,12.4);
            pick.Padding=new Thickness(1,0,1,0);
            pick.ToolTip=who+" · "+StudyCast.Name(current)+" · "+StudyCast.CharacterTones[current];
            pick.Foreground=Ink.B((line.SceneIndex&1)==0?U.Mauve:U.Accent);
            System.Windows.Automation.AutomationProperties.SetName(pick,(string)pick.ToolTip);
            pick.IsEnabled=!dialoguePlaying;
            return pick;
        }
        readonly List<Button> sceneCastButtons=new List<Button>();
        FrameworkElement ScenePlayer(List<Lesson> pool){
            var scene=pool.Where(l=>l.Set==dialogueSet).ToArray();
            var choose=U.Select(dialogueSet,delegate{
                string[] sets=pool.Select(l=>l.Set).Distinct().ToArray();
                Choose("选择对话场景  ·  "+sets.Length+" 组",sets,Array.IndexOf(sets,dialogueSet),delegate(int i){
                    if(sets[i]==dialogueSet)return;
                    StopSpeech();dialogueSet=sets[i];dialogueSwap=false;DrawPage();
                });
            });
            choose.Height=32;
            dialogueStart=U.Btn("",delegate{
                if(dialoguePlaying)StopSpeech();else PlayDialogue(scene,0,true);
            },"primary",null,32,12.8);
            bool chinese=YiShi.Language.Chinese(A);
            swapParts=U.Btn(chinese||A=="en"?"互换角色":"互换男女",delegate{
                if(dialoguePlaying)return;
                if(chinese && scene.Length>1){SetPart(scene[0],SceneVoice(scene[1],A,dialogueSwap));return;}
                if(A=="en"&&scene.Length>1){
                    var plan=StudyCast.Scene(scene[0].SceneIndex);
                    plan.Select(opt,false,true,plan.Voice(opt,true,true));Save();DrawPage();return;
                }
                dialogueSwap=!dialogueSwap;DrawPage();
            },"",null,32,12.3);
            swapParts.ToolTip=I18n.T("互换两位说话者的声音");
            var player=StretchStudy.Strip(new UIElement[]{choose,null,dialogueStart,null,SpeedButton(),null,swapParts},177,6,105,6,98,6,74);
            bool compactRows=chinese && Inline;
            var rows=new Grid();sceneCards.Clear();sceneCastButtons.Clear();
            for(int i=0;i<scene.Length;i++){
                int n=i;var item=scene[n];string role=CastLabel(item,A,dialogueSwap);
                var open=U.Btn("",delegate{OpenLesson(item);},"ghost",null,32);
                open.HorizontalContentAlignment=HorizontalAlignment.Stretch;open.Height=Double.NaN;
                open.Padding=compactRows?new Thickness(6,2,6,2):new Thickness(6,4,6,4);
                open.Content=U.Stack(U.Raw(StudyPhrases.Sentence(item,A),14,U.Main,true),U.Gap(2),U.Raw(StudyPhrases.Sentence(item,B),12.5,U.Soft));
                open.ToolTip=I18n.T("点词查义、跟读或收藏");
                var play=U.Btn("",delegate{PlayDialogue(scene,n,false);},"","play",30);
                play.ToolTip="只听这一句 · "+role;
                System.Windows.Automation.AutomationProperties.SetName(play,"听第 "+(n+1)+" 句");
                FrameworkElement actor;
                var script=StudyCast.Scene(item.SceneIndex);
                bool reply=(item.SceneIndex&1)!=0;
                var tag=U.Line(script.Role(reply),11.5,reply?U.Accent:U.Mauve,true);
                tag.HorizontalAlignment=HorizontalAlignment.Center;
                if(chinese||A=="en"){
                    var button=chinese?PickCast(item):ScriptButton(script,reply,true,false);
                    actor=U.Stack(tag,U.Gap(1),button);actor.VerticalAlignment=VerticalAlignment.Center;
                    sceneCastButtons.Add(button);
                }else{
                    actor=U.Stack(tag,U.Line(role,10.6,U.Soft));actor.VerticalAlignment=VerticalAlignment.Center;
                }
                var row=U.B(U.Row(new UIElement[]{actor,open,null,play},A=="en"?73:chinese?53:44,0,4,32),
                    U.Card,10,compactRows?4:6,"00000000");
                rows.RowDefinitions.Add(new RowDefinition{Height=new GridLength(1,GridUnitType.Star)});
                if(n+1<scene.Length)row.Margin=new Thickness(0,0,0,compactRows?5:7);
                Grid.SetRow(row,n);sceneCards.Add(row);rows.Children.Add(row);
            }
            RefreshDialogue(false);
            var lines=U.Scroll(rows);lines.MinHeight=76;lines.Name="SceneTranscript";
            rows.SetBinding(FrameworkElement.MinHeightProperty,new System.Windows.Data.Binding("ViewportHeight"){Source=lines});
            return StretchStudy.Rows(U.Stack(PracticePair(),U.Gap(6),player,U.Gap(8),lines,U.Gap(2),
                Port("朗读输出",2),U.Gap(4),U.T(chinese||A=="en"?"点名字换角色，点句子跟读，点喇叭单听。":"点句子跟读，点喇叭单听。语速从下一句生效。",12.2,U.Soft)),lines);
        }
        void RefreshDialogue(bool reveal){
            if(section!=StudySection.Dialogues || closed || tab!=2 || dialogueStart==null)return;
            dialogueStart.Content=dialoguePlaying?"停止播放":"整段播放";
            System.Windows.Automation.AutomationProperties.SetName(dialogueStart,(string)dialogueStart.Content);
            swapParts.IsEnabled=!dialoguePlaying;
            foreach(var button in sceneCastButtons)button.IsEnabled=!dialoguePlaying;
            for(int i=0;i<sceneCards.Count;i++){
                var tile=sceneCards[i];bool selected=dialoguePlaying && i==dialogueRow;
                tile.BorderBrush=selected?Ink.B(U.Accent):Brushes.Transparent;
                tile.Background=Ink.B(selected?U.Quiet:U.Card);
                if(selected && reveal && root.IsVisible)tile.BringIntoView();
            }
        }
        // StopSpeech() owns cancellation and increments playTicket. Keep this
        // hook UI-only so reparenting a live Studio never interrupts audio.
        void StopDialogue(){
            if(!dialoguePlaying)return;
            dialoguePlaying=false;dialogueRow=-1;RefreshDialogue(false);
        }
        Task<Wave> PrepareLine(string text,string language,int speaker,double speed,string agreement,CancellationToken cancel){
            var job=Task.Run(delegate{
                cancel.ThrowIfCancellationRequested();
                bool actorEnglish=language=="en"&&speaker>=2;
                var wave=narrator.Say(text,language,actorEnglish?speaker-2:speaker,speed,agreement,actorEnglish||YiShi.Language.Chinese(language));
                cancel.ThrowIfCancellationRequested();return wave;
            },cancel);
            // A pending prefetch may become obsolete after stopping or changing speed.
            job.ContinueWith(t=>{GC.KeepAlive(t.Exception);},TaskContinuationOptions.OnlyOnFaulted);
            return job;
        }
        // Use a single device session for Mandarin dialogue. Each response has
        // its own lead time. The synthesizer already leaves ~60 ms of head and
        // tail, so do not add a whole second pause on top of that.
        internal static int ReplyGap(string previous,string next,double speed){
            previous=previous.TrimEnd();
            next=next.TrimStart();
            bool quick=new[]{"不用","好的","好呀","好啊","当然","當然","行，","对，","對，","可以，","是的","有的","没问题","沒問題"}
                .Any(prefix=>next.StartsWith(prefix,StringComparison.Ordinal));
            bool question=previous.EndsWith("？") || previous.EndsWith("?");
            int interval=quick?172:question?238:next.Length<10?253:295;
            return Math.Max(60,(int)Math.Round(interval/Math.Sqrt(speed))-61);
        }
        internal static Wave WithPause(Wave voice,int ms){
            if(ms<=0)return voice;
            int frames=(int)Math.Round(voice.Rate*ms/1000.0);
            var bytes=new byte[checked(voice.Pcm.Length+2*frames)];
            Buffer.BlockCopy(voice.Pcm,0,bytes,0,voice.Pcm.Length);
            return new Wave(bytes,voice.Rate);
        }
        Task MandarinScene(Lesson[] scene,string lang,int first,int last,string output,bool swap,int id,
            Func<int,double,Task<Wave>> prepare,CancellationToken cancel){
            // Load the next line in parallel with playback. A speed change
            // discards the old prefetch, never the line already playing.
            double rate=opt.VoiceSpeed;
            int cursor=first;
            var next=prepare(first,rate);
            return Task.Run(delegate{
                Func<Wave> read=delegate{
                    cancel.ThrowIfCancellationRequested();
                    if(cursor>=last)return null;
                    int index=cursor++;
                    Wave voice;
                    while(true){
                        next.Wait(cancel);
                        voice=next.GetAwaiter().GetResult();
                        cancel.ThrowIfCancellationRequested();
                        double wanted=Volatile.Read(ref opt.VoiceSpeed);
                        if(Math.Abs(rate-wanted)<.0001)break;
                        rate=wanted;next=prepare(index,rate);
                    }
                    if(index+1<last){
                        next=prepare(index+1,rate);
                        voice=WithPause(voice,ReplyGap(StudyPhrases.Sentence(scene[index],lang),
                            StudyPhrases.Sentence(scene[index+1],lang),rate));
                    }
                    if(voice.Rate!=24000)throw new InvalidOperationException("Mandarin sample rate");
                    Dispatcher.Invoke(new Action(delegate{
                        if(closed||id!=playTicket||cancel.IsCancellationRequested)return;
                        dialogueRow=index;RefreshDialogue(true);
                        Notice(CastLabel(scene[index],lang,swap)+"    "+(index+1)+" / "+scene.Length+"    ·    "+RateName(rate)+"    ·    Esc 停止");
                    }));
                    cancel.ThrowIfCancellationRequested();
                    return voice;
                };
                Wave line=read();
#if DEV
                if(PlaybackProbe!=null){
                    while(line!=null){
                        PlaybackProbe(output,line,cancel);
                        line=read();
                    }
                    return;
                }
#endif
                CoreSound.PlaySequence(CoreSound.Speaker(output).Id,line.Pcm,line.Rate,cancel,delegate{
                    var following=read();
                    return following==null?null:following.Pcm;
                });
            },cancel);
        }
        async void PlayDialogue(Lesson[] scene,int first,bool all){
            if(closed || Recording || Live || tab!=2 || section!=StudySection.Dialogues || first>=scene.Length)return;
            string lang=A;
            if(!RequireSpeech(lang))return;
            if((lang=="en" || YiShi.Language.Chinese(lang)) && scene.Skip(first).Take(all?scene.Length:1).Any(x=>
                SceneVoice(x,lang,dialogueSwap)>=(lang=="en"?2:StudyCast.Mature))&&!NeedPacks("voice-zh-plus"))return;
            if(!Wave.Supports(lang)){Notice("请在资源管理中补全所选语言的朗读资源",true);return;}
            if(Wave.Extra(lang) && opt.VoiceAgreement!=Wave.Policy){ModelTerms(lang,null);return;}
            StopSpeech();
            var request=new CancellationTokenSource();playing=request;var cancel=request.Token;
            int id=++playTicket;
            string output=outputs[voicePort].Id,agreement=opt.VoiceAgreement;
            int last=all?scene.Length:first+1;
            bool swap=dialogueSwap;
            int[] actors=scene.Select(l=>SceneVoice(l,lang,swap)).ToArray();
            Func<int,double,Task<Wave>> prepare=(index,speed)=>PrepareLine(StudyPhrases.Sentence(scene[index],lang),
                lang,actors[index],speed,agreement,cancel);
            dialoguePlaying=true;dialogueRow=-1;RefreshDialogue(false);
            if(speechStop!=null)speechStop.Visibility=Visibility.Visible;
            Notice("正在本机准备"+YiShi.Language.Label(lang)+"对话…");
            try{
                if(all && YiShi.Language.Chinese(lang)){
                    await MandarinScene(scene,lang,first,last,output,swap,id,prepare,cancel);
                    if(!closed && id==playTicket)Notice("整段播放完成 · 点任一句继续跟读");
                    return;
                }
                double rate=opt.VoiceSpeed;
                var next=prepare(first,rate);
                for(int i=first;i<last;i++){
                    Wave current;
                    while(true){
                        current=await next;
                        if(closed || id!=playTicket || cancel.IsCancellationRequested)return;
                        if(Math.Abs(opt.VoiceSpeed-rate)<.0001)break;
                        rate=opt.VoiceSpeed;next=prepare(i,rate);
                    }
                    dialogueRow=i;RefreshDialogue(true);
                    Notice(CastLabel(scene[i],lang,swap)+"    "+(i+1)+" / "+scene.Length+"    ·    "+RateName(rate)+"    ·    Esc 停止");
                    if(i+1<last)next=prepare(i+1,rate);
                    await Task.Run(delegate{
#if DEV
                        if(PlaybackProbe!=null){PlaybackProbe(output,current,cancel);return;}
#endif
                        CoreSound.Play(CoreSound.Speaker(output).Id,current.Pcm,current.Rate,cancel);
                    },cancel);
                    if(i+1<last){
                        string line=StudyPhrases.Sentence(scene[i],lang);
                        int pause=(line.EndsWith("?") || line.EndsWith("？"))?295:375;
                        await Task.Delay((int)(pause/Math.Sqrt(rate)),cancel);
                    }
                }
                if(!closed && id==playTicket)Notice(all?"整段播放完成 · 点任一句继续跟读":"播放完成");
            }catch(OperationCanceledException){}
            catch{if(!closed && id==playTicket)Notice("对话暂时无法播放，请检查朗读资源和输出设备",true);}
            finally{
                if(id==playTicket){
                    StopDialogue();playing=null;
                    if(speechStop!=null)speechStop.Visibility=Visibility.Collapsed;
                }
                request.Cancel();request.Dispose();
            }
        }
    }
}
