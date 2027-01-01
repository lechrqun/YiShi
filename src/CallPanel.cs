// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using U=YiShi.StudioUI;
using IOPath=System.IO.Path;

namespace YiShi {
    internal sealed partial class Studio {
        readonly Button[] copyLine=new Button[2];
        readonly List<CallJournal> calls=new List<CallJournal>();
        CallJournal currentCall;
        bool archiveNext,recordNext,moreSound;
        TextBlock micState;
        Button sendAction;
        Action callHistoryRefresh;
        int historyAge;
        long lastVoice=-1,lastMic=-1;
        int rawLevel;
        AudioTap probeTap;
        DispatcherTimer probeTimer;
        int probeStamp;
        internal static int RestorePort(List<AudioPort> ports,string id){
            if(String.IsNullOrEmpty(id))return 0;
            int old=ports.FindIndex(x=>x.Id==id);
            if(old>=0)return old;
            if(id.Length>512 || !id.StartsWith("{"))return 0;
            ports.Add(new AudioPort("上次选择的设备",id));
            return ports.Count-1;
        }
        internal static int Peak(byte[] bytes){
            int value=0;
            for(int i=0;i+1<bytes.Length;i+=2)value=Math.Max(value,Math.Abs((int)BitConverter.ToInt16(bytes,i)));
            return value;
        }
        internal static string MicResult(int peak,bool packets){
            if(!packets)return "没有收到音频。请检查麦克风权限，并重选蓝牙通话输入。";
            if(peak<42)return "麦克风几乎静音。请检查耳机静音键和 Windows 输入音量。";
            if(peak<450)return "收到声音，但电平偏低。请靠近麦克风或调高输入音量。";
            return "麦克风有信号。请确认「我说」的语言与实际发言一致。";
        }
        void EndProbe(){
            probeStamp++;
            if(probeTimer!=null)probeTimer.Stop();
            probeTimer=null;
            var old=probeTap;probeTap=null;if(old!=null)old.Dispose();
        }
        void ProbeMic(){
            if(Live || Recording || closed)return;
            HideChoices();StopSpeech();
            int stamp=probeStamp;
            var port=inputs[micPort];
            var msg=U.T("将检测 6 秒，请对着耳机说一句话。只测音量，不保存录音。",13,U.Soft);
            var bar=U.B(null,U.Accent,4,0);bar.Height=9;bar.Width=1;bar.HorizontalAlignment=HorizontalAlignment.Left;
            var holder=U.B(bar,U.Paper,6,5);
            var number=U.Line("等待麦克风连接",14,U.Main,true);
            var finish=U.Btn("停止检测",HideChoices,"primary",null,35);
            var settings=U.Btn("系统输入设置",delegate{
                try{Process.Start(new ProcessStartInfo("ms-settings:sound"){UseShellExecute=true});}catch{Notice("请从 Windows 设置中打开声音",true);}
            },"",null,35,12.6);
            var head=U.Line("检测麦克风",17,U.Main,true);
            Dialog(U.Stack(head,U.Gap(8),U.T(PortLabel(1),13,U.Soft),U.Gap(20),holder,U.Gap(8),number,U.Gap(8),msg,U.Gap(18),
                U.Row(new UIElement[]{settings,null,finish},150,10,0)),HideChoices);
            int count=0,best=0,level=0;
            var time=Stopwatch.StartNew();
            Action<string> done=s=>{
                if(stamp!=probeStamp)return;
                EndProbe();msg.Text=s;number.Text="检测结束";finish.Content="完成";
            };
            probeTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(120)};
            probeTimer.Tick+=delegate{
                if(stamp!=probeStamp)return;
                int n=Interlocked.Exchange(ref level,0);
                best=Math.Max(best,n);
                bar.Width=Math.Max(1,Math.Min(406,406*Math.Sqrt(n/12500.0)));
                number.Text="正在听 · "+Math.Max(0,6-(int)time.Elapsed.TotalSeconds)+" 秒    输入峰值 "+Math.Round(n*100.0/32768,1)+"%";
                if(time.Elapsed.TotalSeconds>=6)done(MicResult(best,Volatile.Read(ref count)>0));
            };
            probeTimer.Start();
            try{
                probeTap=new AudioTap(port.Id,true,pcm=>{
                    int n=Peak(pcm);Interlocked.Increment(ref count);
                    if(n>Volatile.Read(ref level))Interlocked.Exchange(ref level,n);
                },delegate{},problem=>Post(()=>done(problem)));
            }catch{done("无法打开所选麦克风，请检查连接和权限。");}
        }
        void BeginJournal(Listening live,Action<SpokenLine> display){
            var journal=new CallJournal(archiveNext);
            currentCall=journal;calls.Insert(0,journal);
            lastVoice=lastMic=-1;rawLevel=0;
            journal.Warning=msg=>Post(delegate{
                if(currentCall==journal){Notice(msg,true);if(tab==1 && modal.Visibility!=Visibility.Visible)DrawPage();}
            });
            if(recordNext){
                try{journal.StartAudio(live.ClockMs);}catch{recordNext=false;Notice("录音文件无法创建，仅开启翻译",true);}
            }
            live.Samples=(side,pcm,ms)=>{
                if(side==1){
                    int n=Peak(pcm);Interlocked.Exchange(ref lastMic,ms);Volatile.Write(ref rawLevel,n);
                    if(n>=140)Interlocked.Exchange(ref lastVoice,ms);
                }
                journal.Samples(side,pcm,ms);
            };
            live.Text=line=>{journal.Add(line);display(line);};
            live.Ended=delegate{
                journal.Seal(live.ClockMs,live.Truncated);
                Post(delegate{
                    if(currentCall!=journal || tab!=1)return;
                    if(callHistoryRefresh!=null)callHistoryRefresh();
                    if(!Live){
                        var turns=journal.Snapshot();
                        for(int i=0;i<2;i++){visible[i]=turns.LastOrDefault(t=>t.Side==i);UpdateTile(i);}
                        bool warning=journal.Incomplete || journal.Issue.Length>0;
                        if(routeWarning!="" && !warning){Notice(routeWarning,true);return;}
                        Notice(journal.Issue!=""?journal.Issue:journal.Incomplete?"部分声音未能处理，请核对记录":
                            turns.Length==0?"已停止 · 本次没有识别到完整发言":journal.TextFile!=""?"双语全文和摘要已保存 · 点通话记录查看":"已停止 · 点通话记录可查看、复制或导出",warning);
                    }
                });
            };
        }
        void CallTick(){
            if(tab!=1 || listening==null)return;
            if(callHistoryRefresh!=null && ++historyAge%7==0)callHistoryRefresh();
            if(micState==null || small)return;
            if(sendAction!=null && appLease!=null){
                string label=I18n.T(appLease.Connected?"停止发送译声":"取消切换");
                if(!Object.Equals(sendAction.Content,label))sendAction.Content=label;
            }
            long now=listening.ClockMs,last=Interlocked.Read(ref lastMic),voice=Interlocked.Read(ref lastVoice);
            bool has=last>=0 && now-last<2000,heard=voice>=0 && now-voice<2300;
            string info=heard?"麦克风有信号":now<4000?"等待发言":has?"声音很轻或已静音":"未收到麦克风信号";
            var usingId=listening.ActualMic;
            var active=usingId==null?null:inputs.FirstOrDefault(p=>p.Id==usingId);
            string hardware=active==null?"":"   ·   "+active.Name;
            micState.Text=routeWarning!=""?routeWarning:info+(currentCall!=null && currentCall.Recording?"   ● 正在录音":"")+hardware;
            micState.ToolTip=(appLease!=null?leaseNote+" · "+info:MicResult(heard?900:Volatile.Read(ref rawLevel),has))+hardware;
            micState.Foreground=Ink.B(routeWarning!="" || !heard && now>=4000 || currentCall!=null && currentCall.Recording?U.Warn:U.Accent);
        }
        FrameworkElement CallPage(){
            var panel=U.B(U.Stack(Port("对方声音",0),U.Gap(4),Port("我的麦克风",1),moreSound?U.Gap(7):null,moreSound?SpeakOptions():null),U.Card,12,8);
            var test=U.Btn("声音排查",InspectSound,"",null,30,12.2);
            test.ToolTip=I18n.T("试听、测麦克风和恢复默认设备");
            var sound=U.Btn(moreSound?"收起设置":"声音设置",delegate{moreSound=!moreSound;DrawPage();},"",null,30,12.2);
            var history=U.Btn("通话记录",CallHistory,"",null,30,12.2);
            var guide=U.Btn(copyMySpeech?"停复制":"发送译文",SendChoices,copyMySpeech?"alert":"",null,30,12.2);
            guide.IsEnabled=!choosingInput && route==null && (copyMySpeech || !InputLease.Pending);
            var mainAction=route==null?
                U.Btn(choosingInput?"正在检查…":InputLease.Pending?"接续或恢复":"实时通话翻译",PickCallApp,"primary","mic",42,14.5):
                U.Btn(appLease!=null&&!appLease.Connected?"取消切换":"停止发送译声",delegate{UserStop(false);},"alert",null,42,13.6);
            mainAction.IsEnabled=!choosingInput && !copyMySpeech;
            mainAction.ToolTip=route!=null?"停发后选择恢复原声或保留虚拟麦克风，字幕继续":copyMySpeech?"请先停止复制":"选择通话应用，把译声送给对方";
            sendAction=mainAction;
            bool rec=Live && currentCall!=null && currentCall.Recording;
            var choose=U.Btn(rec?"停止录音":Live?"记录设置":"记录与录音",delegate{
                if(rec){currentCall.StopAudio();DrawPage();Notice("录音已停止，翻译继续");}
                else CallOptions();
            },rec?"alert":"",null,38,12.2);
            micState=U.Line(routeWarning!=""?routeWarning:Live?"等待麦克风":recordNext?"● 将录音 · 请先征得同意":archiveNext?"将自动保存文字和摘要":"仅本次查看 · 未录音",11.7,rec || recordNext || routeWarning!=""?U.Warn:U.Soft);
            choose.Height=30;
            var action=U.Row(new UIElement[]{mainAction,null,StartButton(),null,OutgoingControl()},0,7,145,7,136);
            var tools=U.Row(new UIElement[]{test,null,history,null,sound,null,guide,null,choose},0,5,0,5,0,5,0,5,0);
            UIElement detail=micState;
            if(!Live && route==null && !choosingInput){
                var preview=U.Btn("模拟通话",OpenCallPreview,"active","play",30,12.6);
                preview.ToolTip=I18n.T("先听对方会听到的译声，只在本机播放");
                detail=U.Row(new UIElement[]{preview,null,micState},122,9,0);
            }
            CallTick();
            bool showDevices=!Live||moreSound;
            var remote=Tile(0,false);var local=Tile(1,false);
            return StretchStudy.Rows(U.Stack(Pair(),U.Gap(7),action,U.Gap(7),WireNotice(),showDevices?panel:null,
                showDevices?U.Gap(6):null,tools,U.Gap(5),detail,U.Gap(5),remote,U.Gap(7),local),remote,local);
        }
        static CheckBox CallCheck(string text,bool value){
            return new CheckBox{Content=U.T(text,13,U.Main,true),IsChecked=value,VerticalContentAlignment=VerticalAlignment.Center,
                Padding=new Thickness(6,0,0,0),MinHeight=28};
        }
        internal void CheckEndpoints(CallUse use){
            if(closed || Live)return;
            HideChoices();
            string app=use==null?"通话软件":use.App;
            var capture=CoreSound.Ports(true);var playback=CoreSound.Ports(false);
            var input=use==null?null:capture.FirstOrDefault(x=>x.Id==use.Input);
            var render=use==null?null:playback.FirstOrDefault(x=>x.Id==use.Output);
            bool wire=CablePair.IsCable(input);if(CablePair.IsCable(render))render=null;
            string lead=use==null?"请手动选择麦克风和播放设备。":
                "已检测到"+app+"使用麦克风。请先确认设备，选好后再点「开始双向翻译」。";
            string issue=wire?"检测到虚拟麦克风。一式需要使用真实耳麦收音，此处保留你的麦克风选择。":
                "如果有电平但识别不了，请先核对「我说」的语言。在麦克风没有电平时，检查蓝牙耳机静音键、通话输入和 Windows 麦克风权限。";
            var top=U.Row(new UIElement[]{U.Line(app+"使用的设备",17,U.Main,true),U.Btn("",HideChoices,"ghost","close",30)},0,30);
            var devices=U.B(U.Stack(U.Line("输入 · 我的麦克风",12,U.Soft),U.Gap(5),
                U.T(input==null?"无法唯一确定，请手动选择":input.Name,13.5,U.Main,true),U.Gap(14),
                U.Line("输出 · 对方声音",12,U.Soft),U.Gap(5),U.T(render==null?"对方发言时再检查，或手动选择":render.Name,13.5,U.Main,true)),U.Card,10,13);
            var match=U.Btn("一式使用以上设备",delegate{
                if(input!=null && !wire){micPort=PortIndex(inputs,input);opt.CallMicrophone=input.Id;}
                if(render!=null){sourcePort=PortIndex(outputs,render);opt.CallPlayback=render.Id;}
                Save();HideChoices();DrawPage();Notice("已按确认结果匹配设备，可先测麦克风");
            },"primary",null,38,12.8);
            match.IsEnabled=input!=null && !wire || render!=null;
            var again=U.Btn("手动选择",HideChoices,"",null,38,12.7);
            var fields=U.Stack(top,U.Gap(12),U.T(lead,13,U.Soft),U.Gap(15),devices,U.Gap(14),U.T(issue,12.6,U.Soft),U.Gap(19),
                U.Row(new UIElement[]{again,null,match},130,10,0));
            Dialog(fields,HideChoices);
        }
        static int PortIndex(List<AudioPort> list,AudioPort item){
            int i=list.FindIndex(x=>x.Id==item.Id);
            if(i>=0){list[i]=item;return i;}
            list.Add(item);return list.Count-1;
        }
        void CallOptions(){
            HideChoices();
            bool active=Live && currentCall!=null;
            var head=U.Row(new UIElement[]{U.Line(active?"本次通话":"记录与录音",17,U.Main,true),U.Btn("",HideChoices,"ghost","close",32)},0,32);
            var wechat=CallCheck("微信",opt.RemindWeChat);
            var web=CallCheck("浏览器",opt.RemindBrowser);
            var remind=U.Row(new UIElement[]{wechat,web},0,0);
            var privacy=U.T("每隔约 2 秒检查所选应用是否在用麦克风。仅看设备状态，不收音。浏览器无法区分网页，其他网页使用话筒也会提醒。",12.3,U.Soft);
            privacy.LineHeight=18;
            var save=CallCheck("保存双语全文和本地摘要",active?currentCall.SaveText:archiveNext);
            var audio=CallCheck("录制双方声音（本机立体声 WAV）",active?currentCall.Recording:recordNext);
            var remember=CallCheck("每次手动开始通话翻译时自动应用这些选择",opt.CallRemember);
            var hint=U.T("请先告知对方并取得同意。左声道来自所选播放设备，包括该设备上的其他声音，右声道来自你的麦克风。文件只保存在本机，随时可停止录音。",12.6,U.Soft);hint.LineHeight=20;
            var foot=U.T("提醒不会直接开启录音或发送译声。未保存的文字会在关闭工具时清除。",12.4,U.Soft);foot.LineHeight=19;
            var accept=U.Btn(active?"应用到本次通话":"保存选择",delegate{
                bool write=save.IsChecked==true,mic=audio.IsChecked==true,auto=remember.IsChecked==true;
                if(active && Live){
                    if(mic && !currentCall.Recording){
                        try{currentCall.StartAudio(listening.ClockMs);}catch{HideChoices();Notice("录音未开启，请检查可用空间",true);return;}
                    }
                    if(!mic)currentCall.StopAudio();
                    currentCall.SaveText=write;
                }
                archiveNext=write;recordNext=mic;opt.CallRemember=auto;opt.CallSave=auto && write;opt.CallAudio=auto && mic;
                opt.RemindWeChat=wechat.IsChecked==true;opt.RemindBrowser=web.IsChecked==true;
                Save();HideChoices();DrawPage();
                Notice(mic?"已选择录音，请先取得双方同意":write?"本次结束后将保存双语全文和摘要":"只在本次工具中查看");
            },"primary",null,39);
            Dialog(U.Stack(head,U.Gap(10),save,U.Gap(8),audio,U.Gap(7),U.B(hint,U.Card,9,11),U.Gap(12),remember,U.Gap(6),foot,U.Gap(15),
                U.Line("通话提醒",14,U.Main,true),U.Gap(6),remind,U.Gap(4),privacy,U.Gap(14),accept),HideChoices);
        }
    }
}
