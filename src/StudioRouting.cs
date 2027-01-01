// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using U=YiShi.StudioUI;

namespace YiShi {
    internal sealed partial class Studio {
        readonly Button[] deviceMenus=new Button[2];
        CablePair route;
        string routeWarning="";
        int routeEpoch;
        CancellationTokenSource sending;
        sealed class PendingSpeech {
            internal string Text;
            internal int Start;
            internal long Until;
            internal DateTime At=DateTime.UtcNow;
        }
        readonly Queue<PendingSpeech> outgoing=new Queue<PendingSpeech>();

        string PortLabel(int which){
            if(which==2)return CoreSound.LabelLocal(outputs[voicePort].Id);
            bool mic=which==1;var selected=mic?inputs[micPort]:outputs[sourcePort];
            var active=mic && tab==1 && listening!=null?listening.ActualMic:null;
            var id=active??CoreSound.ResolveLocal(selected.Id,mic);
            var actual=CoreSound.Ports(mic).FirstOrDefault(p=>p.Id==id);
            if(active!=null && actual!=null)PortIndex(inputs,actual);
            if(actual==null)return selected.Name+" · 已断开";
            return CoreSound.Follows(selected.Id)?(selected.Id==""?"自动 · ":"自动通信 · ")+actual.Name:actual.Name;
        }
        void RefreshDeviceMenus(){
            if(small || listening==null)return;
            for(int i=0;i<(tab==1?2:1);i++){
                var b=deviceMenus[i];if(b==null)continue;
                var grid=b.Content as Grid;
                if(grid==null || grid.Children.Count==0)continue;
                var line=grid.Children[0] as TextBlock;if(line==null)continue;
                string value=PortLabel(i);
                line.Text=value;b.ToolTip=value;
                System.Windows.Automation.AutomationProperties.SetName(b,value);
            }
        }
        void CaptureChanged(string reason){
            power[0]=power[1]=0;
            for(int i=0;i<2;i++)if(visible[i]!=null && visible[i].partial){visible[i]=null;UpdateTile(i);}
            if(latest!=null && latest.partial){latest=null;strip.Clear();}
            if(route!=null)RouteLost();
            else{
                if(copyMySpeech){copyMySpeech=false;DrawPage();}
                RefreshDeviceMenus();Notice(reason,true);
            }
        }
        MicPanel micPage;
        string matchedCable;
        void ShowMicrophone(){ConfigureCallMic(false);}
        void ConfigureCallMic(bool forApp){
            HideChoices();
            micPage=new MicPanel(HideChoices,()=>!closed&&!Live&&!Recording&&!StudyBusy,delegate(string selection){
                var list=CablePair.Find(CoreSound.Ports(false),CoreSound.Ports(true));
                int index=list.FindIndex(x=>x.Receive.Id==selection);
                if(index<0){ConfigureCallMic(forApp);return;}
                matchedCable=selection;if(forApp)PickCallApp();else ShowGuide(index);
            },595);
            Dialog(micPage,HideChoices,474);
        }
        bool copyMySpeech;
        long copySince;
        void StopCopySpeech(){
            copyMySpeech=false;DrawPage();Notice("已停止自动复制，通话翻译继续");
        }
        void SendChoices(){
            if(copyMySpeech){StopCopySpeech();return;}
            HideChoices();
            var title=U.Row(new UIElement[]{U.Line("怎样把译文给对方",17,U.Main,true),U.Btn("",HideChoices,"ghost","close",32)},0,32);
            var text=U.T("文字聊天时，可以说完一句就自动复制我的译文。在聊天框按 Ctrl + V，检查后自己发送。仅限本次，会替换剪贴板中的内容。",13,U.Soft);
            text.LineHeight=20;
            var enable=U.Btn(Live?"本次自动复制我的译文":"开始双向翻译后可开启自动复制",delegate{
                if(listening==null || !Live || tab!=1)return;
                copySince=listening.ClockMs;copyMySpeech=true;
                HideChoices();DrawPage();Notice("自动复制我的下一句译文 · 请核对后再粘贴发送");
            },"primary",null,36,12.6);enable.IsEnabled=Live && listening!=null;
            var audio=U.T("推荐先选通话应用，挂断后自动恢复输入。若选择手动核对，请自己在通话软件中选虚拟麦克风，并在结束后切回。",13,U.Soft);
            audio.LineHeight=20;
            Dialog(U.Stack(title,U.Gap(14),U.B(U.Stack(U.Line("文字  ·  无需安装驱动",14,U.Main,true),U.Gap(7),text,U.Gap(12),enable),U.Card,11,13),
                U.Gap(10),U.B(U.Stack(U.Line("语音  ·  使用虚拟麦克风",14,U.Main,true),U.Gap(7),audio,U.Gap(12),
                U.Btn("选通话应用",PickCallApp,"primary",null,36,12.6),U.Gap(7),
                U.Row(new UIElement[]{U.Btn("安装与配置虚拟麦克风",ShowMicrophone,"active",null,36,12.6),null,
                    U.Btn("核对本次发送",AudioGuide,"",null,36,12.6)},0,7,147)),U.Card,11,13)),HideChoices,474);
        }
        void AudioGuide(){
            var check=MicState.Detect(matchedCable);
            if(check.Pair==null || check.Conflict || check.Restart){ShowMicrophone();return;}
            var wires=CablePair.Find(CoreSound.Ports(false),CoreSound.Ports(true));
            ShowGuide(Math.Max(0,wires.FindIndex(x=>x.Receive.Id==check.Pair.Receive.Id)));
        }
        void ShowGuide(int preferred){
            HideChoices();
            var wires=CablePair.Find(CoreSound.Ports(false),CoreSound.Ports(true));
            var pair=wires.Count==0?null:wires[preferred%wires.Count];
            if(pair==null||VirtualMic.RestartPending()){ShowMicrophone();return;}
            string problem=
                !Live?"先开始双向翻译，再回来确认线路。":
                !listening.Active?"请等麦克风与对方声音都连接成功，再重新检测。":
                YiShi.Language.Chinese(from) && YiShi.Language.Chinese(to)?"简繁转换不适用自动发送。":
                !Wave.Supports(from)?"未找到目标语言的离线语音，请到资源管理补全。":
                !RouteReady(pair)?"专线不可用。请将系统默认设备、默认通信设备和一式的两路声音与专线分开。":"";
            bool terms=Wave.Extra(from) && opt.VoiceAgreement!=Wave.Policy;
            var title=U.Row(new UIElement[]{U.Line("只把译文送给对方",17.3,U.Main,true),U.Btn("",HideChoices,"ghost","close",32)},0,32);
            var lead=U.T("耳机可以是蓝牙的。语音通话软件只听它选中的麦克风。要让它只收到译声，需选电脑内的虚拟麦克风，无需接线。请先征得对方同意并说明会用 AI 合成。",12.7,U.Soft);lead.LineHeight=19;
            var group=U.Stack(title,U.Gap(9),lead,U.Gap(12));
            string[] heads={"一式接收你的原声","通话软件只接收专线","先在通话软件里测试麦克风"};
            string[] notes={
                "「我的麦克风」选耳麦或电脑麦克风，「对方声音」选通话耳机。蓝牙模式切换后若听不到，请重新选择通话软件实际使用的设备。",
                "一式的发送端  ·  "+pair.Send.Name+"\n通话软件的麦克风  ·  "+pair.Receive.Name,
                "一式无法替通话软件静音。开口时，通话软件的麦克风电平应保持静止。关闭原声监听和混音，确认不会自动切回实体麦克风后再启用。断线时请先在通话软件里静音。"};
            for(int i=0;i<heads.Length;i++){
                var body=U.T(notes[i],12.7,U.Soft);body.LineHeight=18.5;
                var heading=U.Line((i+1)+"    "+heads[i],13.6,U.Accent,true);
                var row=U.Row(new UIElement[]{heading,wires.Count>1 && i==1?U.Btn("换条线",delegate{ShowGuide(preferred+1);},"",null,27,12):null},0,80);
                group.Children.Add(U.B(U.Stack(row,U.Gap(5),body),U.Card,10,11));
                group.Children.Add(U.Gap(9));
            }
            string description=problem!=""?problem:terms?"请先查看并同意目标语音的独立许可。":"仅本次有效。每句说完自动发送，识别和翻译可能出错。设备断开后须重新确认。";
            var hint=U.T(description,12.5,problem==""?U.Accent:U.Warn,true);hint.LineHeight=19;
            group.Children.Add(hint);
            var refresh=U.Btn("重新检测",delegate{ShowGuide(preferred);},"",null,39,12.6);
            var enable=U.Btn(!Live?"先开始双向翻译":problem!=""?"暂时无法开启":terms?"查看语音许可":"已核对麦克风，开启本次自动发送",delegate{
                if(!Live){HideChoices();StartLive();return;}
                if(terms){ModelTerms(from,delegate{ShowGuide(preferred);});return;}
                if(!RouteReady(pair)){ShowGuide(preferred);return;}
                HideChoices();Arm(pair);
            },problem==""?"primary":"muted",null,39,13);
            enable.IsEnabled=!Live || problem=="";
            var list=U.Scroll(group);list.MaxHeight=526;
            Dialog(U.Stack(list,U.Gap(12),U.Row(new UIElement[]{refresh,null,enable},106,8,0)),HideChoices,470);
        }
#if DEV
        internal Func<CablePair,bool> RouteProbe;
        internal Action<string> TimingProbe;
#endif
        bool RouteReady(CablePair pair){
            if(pair==null || tab!=1 || closed || listening==null)return false;
#if DEV
            if(RouteProbe!=null)return RouteProbe(pair);
#endif
            return pair.Connected(listening,outputs[sourcePort].Id,inputs[micPort].Id) && !ForeignPlayback(pair);
        }
        void Arm(CablePair pair){
            if(appLease==null && InputLease.Pending){Notice("上次通话还在恢复输入，请先挂断并打开原应用。",true);return;}
            if(!RequireSpeech(from))return;
            if(CharacterIndex(from,OutgoingVoice(from))>=0 && !ResourceStore.Has("voice-zh-plus")){Notice("请先下载人物包，或选择快速合成",true);return;}
            if(VirtualMic.Busy || VirtualMic.RestartPending() || route!=null || !RouteReady(pair) || !Wave.Supports(from) ||
                (Wave.Extra(from) && opt.VoiceAgreement!=Wave.Policy))return;
            StopSpeech();
            // Discard speech heard before confirmation. A dedicated render
            // endpoint does not need to suspend either capture stream.
            listening.HoldDevices(true);interruptedClient="";
            echoTicket++;listening.Suspend(true);captureEpoch++;
            listening.Suspend(false);
            sentLines=0;route=pair;routeWarning="";int stamp=++routeEpoch;
            DrawPage();Notice("仅本次自动发送 · 只合成「我」的最终译文");
            WarmOutgoing();WatchRoute(stamp);
        }
        async void WatchRoute(int stamp){
            while(!closed && stamp==routeEpoch && route!=null){
                await Task.Delay(appLease==null?480:180);
                if(closed || stamp!=routeEpoch || route==null)return;
                try{if(RouteReady(route)){if(!TrackApp())return;continue;}}catch{}
                RouteLost();return;
            }
        }
        void Disarm(bool redraw,bool ending=false){
            if(!ending&&listening!=null)listening.HoldDevices(false);
            copyMySpeech=false;route=null;routeEpoch++;outgoing.Clear();DropHead();
            var source=sending;sending=null;
            if(source!=null)source.Cancel();
            var engine=senderVoice;senderVoice=null;if(engine!=null)engine.Dispose();
            bool app=appLease!=null;
            ReleaseInput(redraw);
            if(!closed && redraw){DrawPage();if(!app)Notice("自动发送已关闭 · 请核对通话软件的输入设备");}
        }
        void RouteLost(){
            if(appLease!=null){
                interruptedClient=appLease.Plan.Client;
                Disarm(false,true);
                if(Live)StopLive(true);
                routeWarning="译声和收音已停止 · 请检查蓝牙，再重新接通";
                if(!closed){DrawPage();Notice(routeWarning,true);}
                return;
            }
            Disarm(false,true);
            if(Live)StopLive(true);
            routeWarning="自动发送已停，请先在通话软件中静音并核对线路。";
            DrawPage();Notice(routeWarning,true);
        }
        void Submit(SpokenLine item){
            if(copyMySpeech && tab==1 && route==null && item.Side==1 && !item.partial && !item.Stale &&
                item.At>=copySince && CablePair.Sendable(item,to,from)){
                CopyCall(item.translated);return;
            }
            if(route==null || item.Side!=1)return;
            if(appLease!=null && (!appLease.Connected || item.At<sendAfter)){DropHead();return;}
            if(item.partial){DraftVoice(item);return;}
            if(item.Stale){DropHead();Notice("这句处理较晚，仅留在通话记录中");return;}
            if(!CablePair.Sendable(item,to,from)){DropHead();Notice(item.uncertainNumber?"本句未发送 · 数字没听清，请逐位重说":"本句未发送 · 没有可靠的独立译文",true);return;}
            if(outgoing.Count>=2){DropHead();Notice("已有两句等待，本句未发送",true);return;}
            outgoing.Enqueue(new PendingSpeech{Text=item.translated,Start=item.startMs,Until=item.Until});
            if(sending==null)SendNext();
        }
        async void SendNext(){
            if(route==null || sending!=null || outgoing.Count==0 || closed)return;
            var pair=route;int stamp=routeEpoch;
            var message=outgoing.Dequeue();
            var current=listening;long startDelay=-1;
            var source=sending=new CancellationTokenSource();var token=source.Token;
            var language=from;int voice=OutgoingVoice(language);double speed=opt.VoiceSpeed;
            string agreement=opt.VoiceAgreement;
            bool character=CharacterIndex(language,voice)>=0;
            string name=VoiceName(language,voice);
            int delivered=0;bool rendering=true;
            VoiceHead prepared=null;
            try{
                if(!RouteReady(pair)){RouteLost();return;}
                if(!RecipientReady())return;
                if((DateTime.UtcNow-message.At).TotalSeconds>9){Notice("已跳过积压太久的一句",true);return;}
                Notice("正在合成译文 · "+name);
                var engine=TalkEngine();
                prepared=FindHead(message,language,voice,speed,agreement);
#if DEV
                if(TimingProbe!=null)TimingProbe("request");
#endif
                var stream=OutgoingBatch(engine,message.Text,language,voice,speed,agreement,token,prepared);
                for(int i=0;i<stream.Count;i++){
                    rendering=true;
                    int index=i;
                    Wave sound=i==0?await stream.First():await Task.Run(()=>stream.At(index),token);
                    try{
#if DEV
                        if(i==0 && TimingProbe!=null)TimingProbe("synth");
#endif
                        if(closed || stamp!=routeEpoch || token.IsCancellationRequested)return;
                        if(!RouteReady(pair)){RouteLost();return;}
                        if(!RecipientReady())return;
                        if(i==0 && (DateTime.UtcNow-message.At).TotalSeconds>(character?18:9)){
                            Notice("本句合成等待过久，未发送。可切换快速合成。",true);return;
                        }
                        rendering=false;
                        Notice("正在发送译声 · "+name+(stream.Count>1?"   "+(i+1)+" / "+stream.Count:""));
                        await Task.Run(delegate{
                            token.ThrowIfCancellationRequested();
#if DEV
                            if(PlaybackProbe!=null){PlaybackProbe(pair.Send.Id,sound,token);return;}
#endif
                            CoreSound.PlaySequence(pair.Send.Id,sound.Pcm,sound.Rate,token,null,onStarted:delegate{
                                // Local WASAPI start only. The remote playout time is not observable.
                                if(index==0 && current!=null && message.Until>0)
                                    startDelay=Math.Max(0,current.ClockMs-message.Until);
                            });
                        },token);
                        delivered++;
                    }finally{Array.Clear(sound.Pcm,0,sound.Pcm.Length);}
                }
                if(!closed && stamp==routeEpoch){
                    sentLines++;Notice("已送至专线 · "+name+(startDelay<0?"":" · 本机起播 "+startDelay+" ms"));
                }
            }catch(OperationCanceledException){}
            catch(Exception failure){
                if(!closed && stamp==routeEpoch){
                    if(!rendering)RouteLost();
                    else Notice((delivered==0?"本句未发送 · ":"本句未发完 · ")+CallVoiceError(failure,name,character),true);
                }
            }
            finally{
                if(prepared!=null)prepared.Forget();
                if(delivered==0 && stamp==routeEpoch)DropHead();
                source.Cancel();source.Dispose();
                if(sending==source){sending=null;SendNext();}
            }
        }
    }
}
