// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Threading.Tasks;
using U=YiShi.StudioUI;

namespace YiShi {
    internal sealed partial class Studio {
        string interruptedClient="";
        static readonly int thisProcess=System.Diagnostics.Process.GetCurrentProcess().Id;
        static bool ForeignPlayback(CablePair cable){
            var ports=CoreSound.Ports(false);
            return CoreSound.SessionClients(0).OtherPlayback(thisProcess,id=>cable.SharesOutput(ports,id));
        }
        // Endpoint IDs and session activity only. No waveform or call contents are read.
        internal static MicClient PeerNow(MicSessions live,CablePair cable){
            if(cable==null)return null;
            var id=cable.Receive.Id;
            foreach(var entry in live.Active){
                if(!entry.Value.Contains(id))continue;
                var c=MicClient.Inspect(entry.Key);
                if(c!=null && live.State(c.Path,id)==1){
                    c.Active=c.Recent=true;return c;
                }
            }
            return null;
        }
        sealed class Receiver {
            internal MicClient App;
            internal CablePair Pair;
            internal bool Conflict,Feedback;
        }
        Receiver FindReceiver(string chosen){
#if DEV
            if(FixtureClient!=null)return new Receiver{App=FixtureClient,Pair=FixtureCable};
#endif
            var state=MicState.Detect(chosen);
            if(state.Restart || state.Pair==null)return null;
            var sessions=CoreSound.MicClients();
            foreach(var pair in state.Pairs){
                if(!sessions.Uses(pair.Receive.Id))continue;
                var app=PeerNow(sessions,pair);
                bool feedback=ForeignPlayback(pair);
                return new Receiver{App=app,Pair=pair,Conflict=app==null||state.Conflict||feedback,Feedback=feedback};
            }
            return null;
        }
        bool OfferCurrentCall(){
            try{
                var found=FindReceiver(matchedCable);
                if(found==null)return false;
                if(found.Conflict){Notice(found.Feedback?"有应用正把声音播放到虚拟线路，请先把通话播放设备改回耳机。":"线路被多个应用占用或与系统默认冲突，请先核对。",true);return true;}
                ConfirmAppInput(found.App,found.Pair,true);
                return true;
            }catch{return false;}
        }
        void JoinFromBanner(Receiver expected){
            if(closed||choosingInput||route!=null||tab!=1||copyMySpeech)return;
            try{
                var current=FindReceiver(expected.Pair.Receive.Id);
                if(current!=null && !current.Conflict && current.Pair.Receive.Id==expected.Pair.Receive.Id &&
                   expected.App!=null && expected.App.Pid==current.App.Pid && expected.App.Birth==current.App.Birth &&
                   AppInputPlan.Equal(expected.App.Path,current.App.Path)){
                    ConfirmAppInput(current.App,current.Pair,true);return;
                }
            }catch{}
            Notice("线路刚刚变化，请重新核对通话应用。",true);
        }
        int sentLines;
        FrameworkElement WireNotice(){
            var box=U.B(null,U.Input,10,11);
            box.Margin=new Thickness(0,0,0,7);
            box.Visibility=Visibility.Collapsed;
            var timer=new DispatcherTimer(DispatcherPriority.Background,Dispatcher){Interval=TimeSpan.FromMilliseconds(1150)};
            bool busy=false;int incarnation=0;string last=null;
            Action<Receiver> paint=found=>{
                bool alert=false,join=false;
                string title="",help="";
                if(appLease!=null){
                    title=leaseNote;
                    help=appLease.Connected?(sentLines==0?"等待完整发言 · 只发送你的译声":"已向虚拟麦克风播放 "+sentLines+" 句译声，接收情况以对方为准。")
                        :appLease.Switching?"请保持静音。如未切换，请在通话应用内选择 CABLE Output。":appLease.LastActive<0?"请在两分钟内拨号。接通前不会发送。":"麦克风已释放，正在等待本次通话结束。";
                }else if(route!=null){
                    title="本次已开启手动线路发送";
                    help="请在通话应用内核对输入设备。停止时记得切回耳机。";
                }else if(choosingInput){
                    title="正在检查通话线路";
                }else if(found!=null){
                    alert=true;
                    if(found.Feedback){
                        title="虚拟线路收到了其他应用的播放声";
                        help="请先静音。把通话应用的扬声器切回耳机，检查蓝牙是否被手机占用。";
                    }else if(found.Conflict){
                        title="请核对系统默认设备和专线占用";
                        help="请检查系统默认设备并关闭其他占用专线的应用。";
                    }else{
                        bool again=AppInputPlan.Equal(interruptedClient,found.App.Path);
                        title=found.App.Label+(again?" · 译声已中断":" · 正在等译声");
                        help=copyMySpeech?"当前仅复制文字，先点「停复制」再接通译声。":again?
                            "确认耳机已连接，再重新接通。双连耳机可暂时断开手机。":"对方暂时听不到你的声音。可恢复原声，或重新接通译声。";
                        join=!copyMySpeech;
                    }
                }else if(Live && !copyMySpeech){
                    title="只看双语字幕 · 未发送译声";
                    help="要让对方听到译声，请点「实时通话翻译」。";
                }
                string key=title+"|"+help+(join?"|"+found.App.Pid+"|"+found.App.Birth+"|"+found.Pair.Receive.Id:"");
                if(last==key)return;
                last=key;
                if(title==""){box.Visibility=Visibility.Collapsed;box.Child=null;return;}
                var words=U.Stack(U.Line(title,13,alert?U.Warn:U.Main,true),help==""?null:U.Gap(3),help==""?null:ExplainInput(help));
                if(join){
                    var identity=found;
                    var button=U.Btn(AppInputPlan.Equal(interruptedClient,found.App.Path)?"重新接通":"接通译声",()=>JoinFromBanner(identity),"primary",null,36,12.5);
                    button.ToolTip=found.App.Path;
                    var original=U.Btn("恢复原声",()=>OriginalOptions(identity.App.Path,identity.App.Label,identity.Pair.Receive.Id),"active",null,32,12.4);
                    box.Child=U.Row(new UIElement[]{words,null,U.Stack(button,U.Gap(4),original)},0,8,100);
                }else box.Child=words;
                box.Visibility=Visibility.Visible;
            };
            Action refresh=async delegate{
                if(busy || !box.IsLoaded || !timer.IsEnabled || closed || tab!=1 || small || !Showing || modal.Visibility==Visibility.Visible)return;
                if(route!=null||choosingInput){paint(null);return;}
                busy=true;int ticket=incarnation;
                var choice=matchedCable;
                try{
                    var result=await Task.Run(()=>FindReceiver(choice));
                    if(ticket==incarnation&&box.IsLoaded&&!closed&&tab==1&&timer.IsEnabled)paint(result);
                }catch{if(ticket==incarnation)paint(null);}
                finally{busy=false;}
            };
            timer.Tick+=delegate{refresh();};
            box.Loaded+=delegate{timer.Start();refresh();};
            box.Unloaded+=delegate{timer.Stop();incarnation++;};
            if(Live||choosingInput)paint(null);
#if DEV
            if(FixtureClient!=null)paint(new Receiver{App=FixtureClient,Pair=FixtureCable});
#endif
            return box;
        }
#if DEV
        internal MicClient FixtureClient;
        internal CablePair FixtureCable;
#endif
    }
}
