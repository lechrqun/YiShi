// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using U=YiShi.StudioUI;
namespace YiShi {
    internal sealed partial class Studio {
        InputLease appLease;
        bool choosingInput;
        long sendAfter;
        string leaseNote="";
        static TextBlock ExplainInput(string text,bool warning=false){
            var t=U.T(text,12.6,warning?U.Warn:U.Soft);t.LineHeight=19;return t;
        }
        void PickCallApp(){
            if(appLease!=null){UserStop(false);return;}
            if(route!=null || copyMySpeech || choosingInput)return;
            if(OfferCurrentCall())return;
            if(InputLease.Pending){RetryInput();DrawPage();return;}
            HideChoices();
            try{
                var state=MicState.Detect(matchedCable);
                if(state.Restart || state.Conflict || state.Pair==null){ConfigureCallMic(true);return;}
                var live=CoreSound.MicClients();
                var receiver=PeerNow(live,state.Pair);
                if(receiver!=null){if(!OfferCurrentCall())Notice("通话设备已变化，请重试。",true);return;}
                ShowCallApps(MicClient.Clients(live),state.Pair);
            }catch{Notice("Windows 暂未提供应用输入列表，仍可使用本机字幕。",true);}
        }
        void ShowCallApps(List<MicClient> apps,CablePair cable){
            HideChoices();
            var header=U.Row(new UIElement[]{U.Line("本次通话用哪个应用？",17,U.Main,true),U.Btn("",HideChoices,"ghost","close",32)},0,32);
            var body=new StackPanel();
            if(!apps.Any(x=>x.Label=="微信")){
                body.Children.Add(U.B(U.Stack(U.Line("微信",14,U.Main,true),U.Gap(3),ExplainInput("先打开电脑版微信，再刷新列表。")),U.Card,10,11));
                body.Children.Add(U.Gap(6));
            }
            foreach(var c in apps){
                var selected=c;
                var name=U.Line(c.Label,14,U.Main,true);name.ToolTip=c.Path;
                string hint=c.Active?"通话中 · 请先静音，再尝试切换":System.IO.Path.GetFileName(c.Path);
                var choose=U.Btn(c.Active?"接入通话":"选择",()=>ConfirmAppInput(selected,cable),c.Active?"primary":"active",null,32,12.5);
                choose.ToolTip=c.Path;
                body.Children.Add(U.B(U.Row(new UIElement[]{U.Stack(name,U.Gap(2),U.Line(hint,11.6,U.Soft)),null,choose},0,8,76),U.Card,10,11));
                body.Children.Add(U.Gap(6));
            }
            var list=U.Scroll(body);list.MaxHeight=241;
            var info=ExplainInput(apps.Any(c=>c.Active)?"已接听也可以试。先在通话应用中静音，再接入。应用如果没有切换，请在通话中将麦克风选为 CABLE Output。":"先选应用，再拨号。只临时切换它的麦克风，耳机照常听。挂断并释放麦克风后，自动恢复原选择。");
            var tip=ExplainInput("没看到应用？打开它的麦克风设置或测试页，退出测试后刷新。浏览器多个标签可能共用输入，暂不代切。");
            var actions=U.Row(new UIElement[]{U.Btn("刷新列表",PickCallApp,"",null,34,12.5),null,
                U.Btn("其他发送方式",SendChoices,"",null,34,12.5)},0,8,0);
            Dialog(U.Stack(header,U.Gap(8),info,U.Gap(14),list,U.Gap(6),tip,U.Gap(12),actions),HideChoices,462);
        }
        void RetryInput(){
            HideChoices();
            try{
                var p=InputLease.Load();
                if(p==null || InputLease.Recover(p.Key)){routeWarning="";Notice("已解除本次临时输入");return;}
            }catch{}
            Notice("仍未恢复。请挂断并打开原应用，或在 Windows 音量合成器中检查该应用的输入。",true);
        }
        void ConfirmAppInput(MicClient app,CablePair pair,bool existing=false,string pending=null){
            HideChoices();
            string problem=InputLease.Pending&&!existing?"请先恢复上次通话的输入。":
                CoreSound.VirtualOutput(outputs[sourcePort])?"一式要用真实耳机和麦克风，请先更换。":
                !Live&&(recordNext||archiveNext)?"已选择保留本次通话。请先确认记录设置并启动字幕。":
                YiShi.Language.Chinese(from)&&YiShi.Language.Chinese(to)?"请选择不同语言。":"";
            var mic=new CallMicChoice(CoreSound.Ports(true),pending??inputs[micPort].Id,
                CoreSound.Resolve("",true),CoreSound.Resolve("@communications",true));
            var header=U.Row(new UIElement[]{U.Line(existing||app.Active?"接上正在进行的通话":"只在本次发送译声",17,U.Main,true),U.Btn("",HideChoices,"ghost","close",32)},0,32);
            var path=CallMicPath(mic,YiShi.Language.Label(to),app.Label,YiShi.Language.Label(from),pair.Receive.Name,PortLabel(0));
            var terms=ExplainInput(existing?"请先征得对方同意。确认后，只有你接下来说完的句子会合成为译声，先前的话不会补发。":"请先取得对方同意。每句说完后才发送合成译声。拨号时先静音，看到「译声已接通」并确认应用没有改用原声后再说话。");
            var tip=ExplainInput(problem!=""?problem:app.Active&&!existing?"先在通话应用中静音，未切换成功时对方可能听见原声。看到接通提示、核对输入后再开口。":existing?"已在使用虚拟麦克风。挂断后解除 Windows 上的虚拟线路固定。若在应用内部手动指定过设备，请在应用内选「默认」。":"停发时可恢复原声或保留虚拟麦克风。挂断后恢复原输入。两分钟未接通自动取消。",problem!="");
            var go=U.Btn(existing?"确认接通译声":app.Active?"已静音，尝试接入":Live?"确认本次发送":"开始翻译并临时切换",delegate{
                if(mic.Selected!=null)BeginAppInput(app,pair,existing,mic.Selected.Id);
            },"primary",null,38,13);
            mic.Changed=delegate{go.IsEnabled=problem=="" && mic.Selected!=null;};mic.Changed();
            Dialog(U.Stack(header,U.Gap(8),path,U.Gap(10),terms,U.Gap(7),tip,U.Gap(12),
                U.Row(new UIElement[]{U.Btn("返回",existing?(Action)HideChoices:PickCallApp,"",null,38),null,go},103,8,0)),HideChoices,462);
            if(!existing)modalBack=PickCallApp;
        }
        internal static FrameworkElement CallMicPath(CallMicChoice mic,string myLanguage,string app,string theirLanguage,string receive,string playback){
            return U.B(U.Stack(U.Line(I18n.T("本次麦克风  ·  我说")+myLanguage,13,U.Main,true),U.Gap(4),
                mic.Build(),U.Gap(5),U.Line("只用于本次听译，结束后恢复原选择",11.8,U.Soft),
                U.Gap(11),U.Line(I18n.T("发给  ·  ")+app+"   /   "+theirLanguage,13,U.Main,true),
                U.Gap(3),U.Line(receive,12,U.Soft),U.Gap(10),U.Line(I18n.T("我听  ·  ")+playback,12,U.Soft)),U.Card,11,13);
        }
        int previousCallMic=-1;
        void RestoreCallMic(){
            if(previousCallMic>=0){micPort=previousCallMic;previousCallMic=-1;}
        }
        async void BeginAppInput(MicClient client,CablePair pair,bool existing,string oneCallMic){
            if(closed||tab!=1||route!=null||copyMySpeech||choosingInput)return;
            HideChoices();
            bool started=!Live;routeWarning="";
            if(started&&(archiveNext||recordNext))return;
            if(CharacterIndex(from,OutgoingVoice(from))>=0 && !ResourceStore.Has("voice-zh-plus")){
                Notice("请先下载人物包，或选择快速合成",true);return;
            }
            if(!RequireSpeech(from))return;
            if(!Wave.Supports(from)){Notice("请在资源管理补全对方语言的朗读包。",true);return;}
            if(Wave.Extra(from)&&opt.VoiceAgreement!=Wave.Policy){ModelTerms(from,()=>ConfirmAppInput(client,pair,existing,oneCallMic));return;}
            var selected=CallMicChoice.Validate(CoreSound.Ports(true),oneCallMic);
            if(selected==null){Notice("本次麦克风已断开，请重新选择。",true);return;}
            if(!started&&(listening==null||!listening.PinMic(selected.Id))){Notice("收音状态有变化，请重新确认。",true);return;}
            if(previousCallMic<0)previousCallMic=micPort;
            micPort=PortIndex(inputs,selected);
            if(started){
                try{StartLive();}finally{if(!Live)RestoreCallMic();}
            }
            if(listening==null||!Live)return;
            int stamp=sessionID;var source=listening;
            choosingInput=true;DrawPage();
            try{
                Notice("正在检查麦克风和耳机…");
                for(int i=0;i<150 && !source.Active;i++){
                    await Task.Delay(100);
                    if(closed||stamp!=sessionID||listening!=source)return;
                }
                if(closed||stamp!=sessionID||tab!=1||route!=null||copyMySpeech||source.ActualMic!=oneCallMic||!RouteReady(pair))
                    throw new InvalidOperationException("请确认两路声音已连接，系统默认设备和一式都应使用实体设备。");
                appLease=existing?InputLease.Join(client,pair.Receive.Id):InputLease.Begin(client,pair.Receive.Id);
                leaseNote=I18n.T("等待拨号")+" · "+client.Label;
                Arm(pair);
                if(route==null)throw new InvalidOperationException("线路已变化，本次未开启。");
                if(existing){
                    if(!TrackApp())return;
                    Notice("已接上通话 · 请说一句完整的话");
                }else if(client.Active)Notice("等待应用切换麦克风 · 未接通前请保持静音");
                else Notice("请在两分钟内拨号 · 等待应用接入虚拟麦克风");
            }catch(Exception ex){
                if(appLease!=null)Disarm(false,started);
                if(started&&stamp==sessionID)StopLive(true);
                routeWarning=ex is InvalidOperationException?ex.Message:"暂时无法切换，请在应用的麦克风测试页试用后刷新。";
                Notice(routeWarning,true);
            }finally{choosingInput=false;if(!closed && tab==1)DrawPage();}
        }
        void EndSelectedCall(string reason,bool warn){
            bool stayed=appLease!=null&&appLease.Existing;
            Disarm(false,true);
            if(Live)StopLive(true);
            if(!closed){
                routeWarning=reason+(stayed?" · 未更改应用输入":InputLease.Pending?" · 等待恢复输入":" · 已解除临时切换");
                Notice(routeWarning,warn);
            }
        }
        bool TrackApp(){
            var l=appLease;if(l==null)return true;
            int status=l.Check();
            if(status<0){
                EndSelectedCall(status==-3?"应用没有切换，请在通话中选 CABLE Output":status==-1?"麦克风与选择不符，未发送。请先在通话应用静音":"应用或输入已变化，已停发",true);
                return false;
            }
            if(status==0){
                if(l.Switching)leaseNote=l.Label+" · 正在切换麦克风";
                // An already active session has no dialling period. Never resume after it ends.
                if(l.Existing){EndSelectedCall("应用已释放虚拟麦克风，译声已停",false);return false;}
                if(l.Connected){
                    l.Connected=false;outgoing.Clear();DropHead();if(sending!=null)sending.Cancel();
                    EndSelectedCall("通话已结束",false);return false;
                }
                if(l.TimedOut){EndSelectedCall(l.LastActive<0?"未拨号，已取消":"通话已结束",false);return false;}
                return true;
            }
            if(!l.Connected){
                DropHead();sendAfter=listening.ClockMs;
                captureEpoch++;listening.Suspend(true);listening.Suspend(false);
                leaseNote=I18n.T("译声已接通")+" · "+l.Label;Notice(leaseNote);
            }
            l.MarkActive();return true;
        }
        bool RecipientReady(){
            if(appLease==null)return true;
            try{return appLease.Connected && appLease.Check()==1;}catch{return false;}
        }
        async void RestoreStatus(){
            for(int i=0;i<300 && !closed;i++){
                await Task.Delay(i<15?200:1000);
                if(InputLease.Pending)continue;
                if(!closed&&!restoringInput&&tab==1&&appLease==null&&modal.Visibility!=Visibility.Visible){
                    routeWarning="";DrawPage();Notice("已解除本次临时输入");
                }
                return;
            }
        }
        void ReleaseInput(bool feedback){
            var lease=appLease;appLease=null;leaseNote="";sendAfter=0;
            if(lease==null)return;
            bool ok=lease.End();
            if(!ok&&!closed)RestoreStatus();
            if(!closed && feedback)Notice(lease.Existing?"已停发。若要说原声，请在通话应用内切回耳机。":ok?"已停发 · 已恢复通话前的麦克风":"已停发 · 挂断后自动恢复麦克风",!ok);
        }
    }
}
