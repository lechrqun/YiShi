// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using U=YiShi.StudioUI;
namespace YiShi {
    internal sealed partial class DeskPanel {
        TextBox original,translated;
        TextBlock dstName,srcName;
        Button webTranslate,translate,read,copyText,sourceRead,voices,englishVoices,tempo;
        StackPanel quickChoices;
        string first="en",second="zh";
        int sample;
        CancellationTokenSource quickTask;
        LocalEngine voiceSession;
        readonly System.Collections.Generic.Dictionary<string,Wave> replay=new System.Collections.Generic.Dictionary<string,Wave>();
        int releaseTicket;
        void IdleVoice(){
            int ticket=++releaseTicket;
            Win.Later(Dispatcher,LocalEngine.IdleMs,delegate{
                if(!left && ticket==releaseTicket && quickTask==null)ReleaseVoice();
            });
        }
        void ReleaseVoice(){
            var engine=voiceSession;voiceSession=null;
            if(engine!=null)engine.Dispose();
        }
        LocalEngine Reader(){
            if(voiceSession==null)voiceSession=new LocalEngine{BriefText=true};
            return voiceSession;
        }
        bool isSpeaking,loadedText;
        internal bool ReadyText{get{return ResourceStore.Has("pair") && ResourceStore.Has("core") && ResourceStore.Has("lang-en") && ResourceStore.Has("lang-zh");}}
        bool Characters{get{return ResourceStore.Has("voice-zh-plus")&&Wave.Supports("zh");}}
        internal static string QuickEndpoint(string id){return id??String.Empty;}
        void OutputList(){
            bool hide=quickChoices.Children.Count>0&&openVoiceMenu==3;
            quickChoices.Children.Clear();openVoiceMenu=3;if(hide)return;
            var list=CoreSound.Ports(false).Where(p=>!CoreSound.VirtualOutput(p)).ToList();
            var stack=U.Stack(U.Gap(5),Info("选择本地影片和朗读的输出，自动模式会避开虚拟线路。"),U.Gap(4));
            foreach(var device in list){
                var port=device;
                string caption=port.Name;
                if(CoreSound.Follows(port.Id))try{caption+="  →  "+CoreSound.Speaker(port.Id).Name;}catch{caption+="  ·  请选择设备";}
                var choose=U.Btn(caption,delegate{
                    StopQuick();opt.QuickOutput=port.Id;ui.PersistDesk();quickChoices.Children.Clear();
                    Note("朗读输出 · "+caption);
                },QuickEndpoint(opt.QuickOutput)==port.Id?"active":"ghost",null,32,12.4);
                choose.ToolTip=port.Name;stack.Children.Add(choose);
            }
            var sc=U.Scroll(stack);sc.MaxHeight=145;quickChoices.Children.Add(sc);
            sc.BringIntoView();
        }
        void Quick(){
            bool full=ReadyText;
            var intro=Pair(full?"中英离线翻译已启用":"中英体验  ·  例句和常用词",
                U.Btn(full?"换一句":"下载中英离线包",delegate{if(full)NextSample();else ui.OpenStarter();},full?"ghost":"active",null,32,12.5));
            var what=Info(full?"可直接输入新句子，使用已安装的本地模型。":"直接试译例句，用电脑自带声音朗读。下载后可翻译更多内容。");
            var sampleBtn=U.Btn("换一句",NextSample,"ghost",null,30,12.5);
            srcName=U.Line("",13.5,U.Soft,true);dstName=U.Line("",13.5,U.Soft,true);
            sourceRead=U.Btn("读原文",delegate{Listen(original.Text,first);},"",null,30,12.3);
            var swap=U.Btn("交换语言",SwapQuick,"",null,30,12.2);
            var inputs=U.Row(new UIElement[]{srcName,full?null:sampleBtn,null,sourceRead,null,swap},0,77,6,75,6,88);
            original=Field("",67,false,15);original.MaxLength=480;
            translate=U.Btn("翻译",TranslateQuick,"primary",null,34,13);
            original.TextChanged+=delegate{
                if(loadedText)return;
                StopQuick();translated.Text="";second=first=="zh"?"en":"zh";
                if(original.Text.Length>0){
                    first=Bilingual.Guess(original.Text,first);
                    second=first=="en"?"zh":"en";
                }
                UpdateQuick();
            };
            original.PreviewKeyDown+=delegate(object o,System.Windows.Input.KeyEventArgs e){
                if(e.Key==System.Windows.Input.Key.Enter && System.Windows.Input.Keyboard.Modifiers!=System.Windows.Input.ModifierKeys.Shift){
                    e.Handled=true;TranslateQuick();
                }
            };
            translated=Field("",76,true,16.5);
            translated.SelectionChanged+=delegate{if(read!=null && !loadedText && !left)UpdateQuick();};
            SizeChanged+=delegate{
                double growth=Math.Max(0,ActualHeight-566)*.5;
                original.Height=67+growth;translated.Height=76+growth;
            };
            copyText=U.Btn("复制译文",delegate{Copy(translated.SelectedText.Length>0?translated.SelectedText:translated.Text);},"",null,32,12.4);
            read=U.Btn("朗读译文",delegate{Listen(translated.SelectedText.Length>0?translated.SelectedText:translated.Text,second);},"primary",null,34,13);
            voices=U.Btn("",delegate{OptionsRow(true);},"",null,32,12.6);
            englishVoices=U.Btn("",delegate{OptionsRow(true,true);},"",null,32,12.4);
            englishVoices.Padding=new Thickness(3,0,3,0);voices.Padding=englishVoices.Padding;
            tempo=U.Btn("",delegate{OptionsRow(false);},"",null,32,12.6);
            quickChoices=U.Stack();
            webTranslate=U.Btn("联网翻译",TranslateOnlineQuick,"",null,33,12.6);
            var resultHead=U.Row(new UIElement[]{dstName,copyText,null,webTranslate,null,translate},0,88,6,90,6,86);
            voices.MaxWidth=350;voices.HorizontalAlignment=HorizontalAlignment.Stretch;
            var tools=U.Row(new UIElement[]{voices,null,englishVoices,null,tempo,null,read},0,5,0,5,90,5,102);
            tempo.Padding=new Thickness(3,0,3,0);
            var extra=U.Btn(Characters?"中文角色已就绪":"下载人物包",delegate{if(Characters)OptionsRow(true);else ui.GetVoice("zh",true);},"ghost",null,29,12.4);
            var outputChoice=U.Btn("朗读输出 ▾",OutputList,"",null,30,12.4);
            var note=U.Row(new UIElement[]{U.Line("中英文可分别选择音色",12.3,U.Soft),extra,null,outputChoice},0,115,6,105);
            Body(U.Stack(Card(intro,U.Gap(3),what),U.Gap(9),Card(inputs,U.Gap(6),original),U.Gap(9),
                Card(resultHead,U.Gap(6),translated,U.Gap(10),tools,quickChoices),U.Gap(4),note));
            SetSample();Note("按 Enter 翻译，也可以选中一段译文再朗读");
        }
        int openVoiceMenu=-1;
        static readonly string[] MandarinChoices=ManualVoice.Names.Concat(new[]{"快速女声","快速男声"}).ToArray();
        int QuickChinese {get{return opt.QuickMandarin==0||opt.QuickMandarin==1?4+opt.QuickMandarin:ManualVoice.Role(opt,false);}}
        void OptionsRow(bool role,bool english=false){
            int menu=english?2:role?1:0;
            bool hide=quickChoices.Children.Count>0&&menu==openVoiceMenu;
            quickChoices.Children.Clear();openVoiceMenu=menu;
            if(hide)return;
            var grid=new WrapPanel{Margin=new Thickness(0,6,0,0)};
            string[] items=english?ManualVoice.EnglishNames:role?MandarinChoices:Studio.Rates.Select(Studio.RateName).ToArray();
            for(int i=0;i<items.Length;i++){
                int id=i;bool on=english?ManualVoice.EnglishSelection(opt)==i:role?QuickChinese==id:opt.VoiceSpeed==Studio.Rates[id];
                var b=U.Btn(items[id],delegate{
                    StopQuick();
                    if(english){
                        if(id>=2&&!ResourceStore.Has("voice-zh-plus")){ui.GetVoice("zh",true);return;}
                        if(id>=2&&!Wave.Supports("en")){ui.GetVoice("en",false);return;}
                        opt.EnglishReading=id;
                    }else if(role){
                        if(id>=4){
                            opt.QuickMandarin=id-4;
                        }else{
                            ManualVoice.SetRole(opt,false,id);opt.QuickMandarin=-1;
                        }
                    }else opt.VoiceSpeed=Studio.Rates[id];
                    ui.PersistDesk();quickChoices.Children.Clear();UpdateQuick();
                },on?"active":"muted",null,30,12.2);
                if(english&&id>=2&&!ResourceStore.Has("voice-zh-plus"))b.ToolTip=I18n.T("下载人物包");
                b.Width=english?105:role?84:44;b.Margin=new Thickness(1);b.Padding=new Thickness(1);grid.Children.Add(b);
            }
            if(english)quickChoices.Children.Add(U.Line(ResourceStore.Has("voice-zh-plus")?"英文朗读音色":"英文音色 · 人物需下载可选语音包",12.3,U.Soft));
            quickChoices.Children.Add(grid);
            grid.Loaded+=delegate{if(!left && quickChoices.Children.Contains(grid))grid.BringIntoView();};
            grid.BringIntoView();
        }
        void UpdateQuick(){
            srcName.Text="原文 · "+YiShi.Language.Label(first);dstName.Text="译文 · "+YiShi.Language.Label(second);
            bool doing=quickTask!=null;
            read.IsEnabled=!String.IsNullOrWhiteSpace(translated.Text)&&(!doing || isSpeaking);
            sourceRead.IsEnabled=!String.IsNullOrWhiteSpace(original.Text)&&(!doing || isSpeaking);
            copyText.IsEnabled=!String.IsNullOrWhiteSpace(translated.Text);
            translate.IsEnabled=!String.IsNullOrWhiteSpace(original.Text);
            if(webTranslate!=null)webTranslate.IsEnabled=!doing && translate.IsEnabled;
            translate.Content=doing&&!isSpeaking?"取消":"翻译";
            read.Content=doing&&isSpeaking?"停止":translated.SelectionLength>0?"朗读选段":"朗读译文";
            sourceRead.Content=doing&&isSpeaking?"停止":"读原文";
            voices.Content=I18n.T("中文")+" · "+I18n.T(MandarinChoices[QuickChinese])+" ▾";
            englishVoices.Content=I18n.T("英文")+" · "+I18n.T(ManualVoice.EnglishNames[ManualVoice.EnglishSelection(opt)])+" ▾";
            tempo.Content="语速 "+Studio.RateName(opt.VoiceSpeed)+" ▾";
            foreach(Button b in new[]{read,sourceRead,translate,voices,englishVoices,tempo})System.Windows.Automation.AutomationProperties.SetName(b,b.Content.ToString());
        }
        void SetSample(){
            StopQuick();loadedText=true;
            if(first!="zh"&&first!="en")first="en";
            second=first=="zh"?"en":"zh";
            original.Text=StarterText.Sample(sample,first=="zh");translated.Text=StarterText.Sample(sample,second=="zh");
            loadedText=false;UpdateQuick();
        }
        void NextSample(){sample=(sample+1)%StarterText.Count;SetSample();Note("已换到第 "+(sample+1)+" 句，共 "+StarterText.Count+" 句");}
        void SwapQuick(){
            StopQuick();loadedText=true;
            if(second!="zh" && second!="en"){first="en";SetSample();return;}
            string old=first;first=second;second=old;
            string value=original.Text;bool result=translated.Text.Length>0;
            original.Text=result?translated.Text:"";translated.Text=result?value:"";
            loadedText=false;UpdateQuick();
        }
        internal void AcceptTranslation(string value,string language){
            StopQuick();loadedText=true;original.Text="";translated.Text=value;
            first=language=="en"?"zh":"en";second=language;loadedText=false;UpdateQuick();
            Listen(value,language);
        }
        void StopQuick(){
            var c=quickTask;quickTask=null;
            if(c!=null){c.Cancel();ReleaseVoice();}
            if(!left && original!=null)UpdateQuick();
        }
        internal bool EscapeDesk(){
            if(quickTask!=null){StopQuick();Note("已停止");return true;}
            if(quickChoices!=null&&quickChoices.Children.Count>0){quickChoices.Children.Clear();return true;}
            if(zoomed){zoomed=false;Gallery();return true;}
            return false;
        }
        void TranslateOnlineQuick(){RunQuick(true);}
        void TranslateQuick(){RunQuick(false);}
        async void RunQuick(bool online){
            if(quickTask!=null){StopQuick();Note("已停止");return;}
            string input=original.Text.Trim();if(input.Length==0)return;
            Diagnostics.Mark(LogKind.申请翻译);string a=first,b=second;
            bool attempted=false;
            if(online && WebText.Allowed(input) && WebText.Available()){
                var send=quickTask=new CancellationTokenSource();
                var stop=send.Token;isSpeaking=false;UpdateQuick();
                try{
                    var list=WebText.Confirm(new[]{input},a,b,stop);
                    if(quickTask!=send || left || stop.IsCancellationRequested)return;
                    if(list.Count==1 && input==original.Text.Trim()){
                        attempted=true;
                        Note(WebText.L("联网翻译中","Online…"));
                        string value;
                        using(var deadline=CancellationTokenSource.CreateLinkedTokenSource(stop)){
                            deadline.CancelAfter(5000);
                            value=await Task.Run(()=>WebText.Once(input,a,b,deadline.Token),deadline.Token);
                        }
                        if(quickTask!=send||left||stop.IsCancellationRequested)return;
                        if(value!=null){
                            translated.Text=value;Note(WebText.L("联网译文 · MyMemory","Online · MyMemory"));
                            Diagnostics.Mark(LogKind.翻译完成);return;
                        }
                    }
                }catch{if(quickTask!=send || left || stop.IsCancellationRequested)return;}
                finally{
                    send.Dispose();
                    if(quickTask==send){quickTask=null;UpdateQuick();}
                }
            }
            string fallback=!online?"":!WebText.Allowed(input)?WebText.L("内容较长或涉及隐私，仅本机处理。","Private or long input. Local only. "):
                attempted||!WebText.Available()?WebText.L("联网不可用。","Online unavailable. "):"";
            if(!ReadyText){
                translated.Text=StarterText.Lookup(input,a=="zh")??"";UpdateQuick();
                Diagnostics.Mark(translated.Text!=""?LogKind.翻译完成:LogKind.翻译未完成);
                Note(fallback+(translated.Text!=""?"已用本地体验词表翻译":"体验词表没有这句话。可换一句，或下载中英离线包继续。"),translated.Text=="");return;
            }
            var job=quickTask=new CancellationTokenSource();var token=job.Token;isSpeaking=false;UpdateQuick();Note("正在本机翻译…");
            try{
                // Avoid cold CUDA setup for isolated short sentences. Reuse a warm
                // worker between requests and release it after the idle period.
                bool brief=input.Length<160;
                if(!brief && voiceSession!=null && voiceSession.BriefText)ReleaseVoice();
                if(voiceSession==null)voiceSession=new LocalEngine{BriefText=brief};
                var engine=voiceSession;
                string answer=await Task.Run(delegate{
                    using(token.Register(engine.Dispose)){
                        token.ThrowIfCancellationRequested();
                        return engine.ManualText(input,a,b);
                    }
                },token);
                if(quickTask!=job||left)return;
                Diagnostics.Mark(LogKind.翻译完成);translated.Text=answer??"";Note(fallback+"译文来自本机离线模型"+(engine.ComputeLabel==""?"":" · "+engine.ComputeLabel));
            }catch{Diagnostics.Mark(LogKind.翻译未完成);if(quickTask==job)Note("翻译未完成，请检查资源是否完整",true);}
            finally{job.Dispose();if(quickTask==job){quickTask=null;UpdateQuick();IdleVoice();}}
        }
#if DEV
        internal Action<Wave> VoiceSink;
#endif
        async void Listen(string text,string lang){
            if(quickTask!=null){StopQuick();Note("已停止");return;}
            if(ui.ManualBlocked){Note("请先暂停听译、跟读或自动发送，再播放译文",true);return;}
            if(String.IsNullOrWhiteSpace(text))return;
            if(text.Length>480){Note("请先选一段较短的译文，最多 480 字",true);return;}
            bool rendering=false;string endpoint=QuickEndpoint(opt.QuickOutput);
            bool chinese=YiShi.Language.Chinese(lang);
            bool model=Wave.Supports(lang),plus=chinese&&QuickChinese<4;
            if(chinese&&!plus&&!model){
                Note("请先下载中文朗读资源",true);ui.GetVoice(lang,false);return;
            }
            if(plus&&(!model||(!Characters&&!ManualVoice.HasTake(text)))){
                Note("中文朗读需人物包，下载后即可使用所选角色",true);
                ui.GetVoice(lang,true);return;
            }
            bool fastSystem=!model || (Wave.Extra(lang)&&opt.VoiceAgreement!=Wave.Policy);
            int en=ManualVoice.EnglishSelection(opt);
            bool english=lang=="en";
            if(english && en>=2 && (!model||!ResourceStore.Has("voice-zh-plus"))){Note("请补全英文朗读和人物包，或选快速声线",true);return;}
            int chosen=english?(en>=2?en-2:en):chinese?(plus?QuickChinese:QuickChinese-4):opt.HearVoice;
            bool actor=english?en>=2:plus;
            string[] parts=fastSystem||Wave.Extra(lang)?new[]{text}:ManualVoice.ReadingParts(text,lang,chosen);
            if(parts==null){Note("没有可朗读的文字",true);return;}
            double rate=opt.VoiceSpeed;
            string policy=opt.VoiceAgreement;
            string label=fastSystem?"系统朗读":english?ManualVoice.EnglishNames[en]:chinese?MandarinChoices[QuickChinese]:(chosen==0?"女声":"男声");
            var job=quickTask=new CancellationTokenSource();var token=job.Token;isSpeaking=true;UpdateQuick();
            Note("正在准备 · "+label+"，按 Esc 停止");
            int started=0;
            try{
                string key=lang+"|"+chosen+"|"+rate+"|"+actor+"|"+fastSystem+"|"+policy+"|"+text;
                Wave wave;SpeechBatch stream=null;
                if(!replay.TryGetValue(key,out wave)){
                    if(fastSystem)wave=ManualVoice.Tail(await Task.Run(()=>DesktopVoice.Read(text,lang,chosen,rate,token),token),160);
                    else{
                        var voice=Reader();
                        stream=new SpeechBatch(parts.Length,i=>{
                            var audio=voice.Say(parts[i],lang,actor?chosen:chosen%2,rate,policy,actor,!actor);
                            return ManualVoice.Tail(audio,i+1==parts.Length?170:85);
                        },token);
                        wave=await stream.First();
                    }
                }
                if(left||quickTask!=job||ui.ManualBlocked){if(stream!=null)StopQuick();return;}
                rendering=true;
                Note("正在播放 · "+label+"   "+Studio.RateName(rate)+(stream!=null&&stream.Count>1?"   1 / "+parts.Length:""));
#if DEV
                if(VoiceSink!=null){
                    if(stream!=null)wave=await Task.Run(()=>stream.Complete(),token);
                    token.ThrowIfCancellationRequested();VoiceSink(wave);
                }else
#endif
                {
                    var device=CoreSound.Speaker(endpoint);
                    started=1;
                    await Task.Run(delegate{
                        // Keep the same device open through all generated parts, including Bluetooth.
                        CoreSound.PlaySequence(device.Id,wave.Pcm,wave.Rate,token,delegate{
                            if(stream==null||started==stream.Count)return null;
                            int index=started;
                            rendering=false;
                            var next=stream.At(index);
                            if(next.Rate!=wave.Rate)throw new InvalidOperationException();
                            rendering=true;started++;
                            Dispatcher.BeginInvoke(new Action(delegate{
                                if(!left && quickTask==job)Note("正在播放 · "+label+"   "+(index+1)+" / "+parts.Length);
                            }));
                            return next.Pcm;
                        });
                        if(stream!=null)wave=stream.Complete();
                    },token);
                }
                token.ThrowIfCancellationRequested();
                if(left || quickTask!=job)return;
                if(replay.Count>=(LocalEngine.Conserve?2:6))replay.Clear();
                if(wave.Pcm.Length<4194304)replay[key]=wave;
                Diagnostics.Mark(LogKind.朗读完成);Note("播放完成 · "+label+(actor&&stream!=null&&LocalEngine.DeviceLabel.StartsWith("GPU")?" · GPU":""));
            }catch(OperationCanceledException){if(quickTask==job)Note("已停止");}
            catch(Exception error){
                Diagnostics.Mark(LogKind.朗读未完成);
                if(quickTask==job){
                    ReleaseVoice();
                    if(error is OutOfMemoryException && actor && (chinese||english)){
                        int menu=english?2:1;
                        if(openVoiceMenu!=menu||quickChoices.Children.Count==0)OptionsRow(true,english);
                        Note("内存不足，已保留所选音色。可改用快速女声或快速男声。",true);
                    }else Note(error is OutOfMemoryException?"可用内存不足，已保留所选音色。请关闭闲置应用后重试。":
                        rendering?"播放设备不可用。点「朗读输出」改选耳机或扬声器。":
                        fastSystem?"未找到系统声音，请在资源管理添加对应语言的朗读。":
                        label+" 第 "+(started+1)+" 段生成失败，请重试或手动切换音色。",true);
                }
            }
            finally{job.Dispose();if(quickTask==job){quickTask=null;UpdateQuick();IdleVoice();}}
        }
    }
}
