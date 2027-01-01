// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using U=YiShi.StudioUI;

namespace YiShi {
    // A user-confirmed return is deliberately separate from crash / hang-up
    // recovery. Never forward raw samples to the virtual output.
    internal sealed partial class InputLease {
        internal static bool OwnsInput(AppInputPlan p,string client,string mic){
            return p!=null&&p.Good()&&!String.IsNullOrEmpty(p.Key)&&!String.IsNullOrEmpty(client)&&
                AppInputPlan.Equal(p.Client,client)&&AppInputPlan.Equal(p.Wire,AppInputPlan.Prefix+mic+AppInputPlan.Suffix);
        }
        internal static bool RealTargets(AppInputPlan p,AudioPort[] ports,Func<int,string> follow,out AudioPort[] result){
            result=new AudioPort[3];
            if(p==null||!p.Good())return false;
            for(int r=0;r<3;r++){
                var id=p.Before[r]==""?follow(r):p.Before[r];
                result[r]=ports.FirstOrDefault(x=>SoundMap.IsReal(x)&&AppPins.IsDevice(id,x.Id));
                if(result[r]==null)return false;
            }
            return true;
        }
        internal static bool CurrentTargets(AppInputPlan p,out AudioPort[] result){
            return RealTargets(p,CoreSound.Ports(true).ToArray(),r=>CoreSound.DefaultId(true,r),out result);
        }
        internal static bool ReturnPolicy(InputPolicy api,AppInputPlan p,string key,string client,string mic,
            string[] confirmed,AudioPort[] now,bool sameProcess,int state){
            if(!sameProcess||state!=1||!OwnsInput(p,client,mic)||key!=p.Key||
               now==null||now.Length!=3||now.Any(x=>!SoundMap.IsReal(x))||
               !confirmed.SequenceEqual(now.Select(x=>x.Id)))return false;
            // Reject a change of either the client or the user's pins since confirmation.
            for(int r=0;r<3;r++){
                var pin=api.Get(p.Pid,r);
                if(!AppInputPlan.Equal(pin,p.Wire)&&!AppInputPlan.Equal(pin,p.Before[r]))return false;
            }
            return p.Restore(api,p.Pid);
        }
        // Called only by the "恢复原声" click. Never used by the background watcher.
        internal static bool ReturnOriginal(string key,string client,string mic,string[] confirmed){
#if DEV
            return false;
#else
            try{
                using(var mutex=new Mutex(false,@"Local\YiShi.RestoreInput.1")){
                    try{if(!mutex.WaitOne(650))return false;}catch(AbandonedMutexException){}
                    try{
                        var p=Load();AudioPort[] now;
                        if(!OwnsInput(p,client,mic)||p.Key!=key||!CurrentTargets(p,out now))return false;
                        using(var api=new WindowsInput()){
                            var sessions=CoreSound.MicClients();
                            if(!ReturnPolicy(api,p,key,client,mic,confirmed,now,MicClient.Same(p.Pid,p.Birth,p.Client),sessions.State(client,mic)))return false;
                        }
                        File.Delete(Journal);
                        return true;
                    }finally{mutex.ReleaseMutex();}
                }
            }catch{return false;}
#endif
        }
        internal static string Actual(MicSessions live,Func<int,bool> owner,AudioPort[] ports){
            var ids=live.Active.Where(x=>owner(x.Key)).SelectMany(x=>x.Value).Distinct().ToArray();
            if(ids.Length==0)return "";
            if(ids.Length!=1)return "?";
            var actual=ports.FirstOrDefault(x=>x.Id==ids[0]);
            return SoundMap.IsReal(actual)?actual.Name:"?";
        }
    }
    internal sealed partial class Studio {
        bool restoringInput;
        void UserStop(bool all){
            var l=appLease;var wire=route;
            bool ask=tab==1&&wire!=null&&(l==null||l.Connected||l.Switching);
            if(all)StopLive(true);else Disarm(true);
            if(!ask||closed)return;
            if(small)Compact(false);
            string client=l==null?"":l.Plan.Client,label=l==null?"通话应用":l.Label;
            OriginalOptions(client,label,wire.Receive.Id);
        }
        void OriginalOptions(string client,string label,string mic){
            if(closed||route!=null||tab!=1||choosingInput||restoringInput)return;
            AppInputPlan plan=null;AudioPort[] targets=null;
            try{
                var p=InputLease.Load();AudioPort[] now;
                if(InputLease.OwnsInput(p,client,mic)&&InputLease.CurrentTargets(p,out now)){
                    plan=p;targets=now;
                }
            }catch{}
            string[] confirmed=targets==null?null:targets.Select(x=>x.Id).ToArray();
            OriginalDialog(label,targets,plan==null?null:(Action)(()=>ReturnVoice(plan.Key,client,label,mic,confirmed)));
        }
        void OriginalDialog(string label,AudioPort[] targets,Action restore){
            HideChoices();
            var head=U.Line("译声已停，接下来怎么说话？",16.5,U.Main,true);
            string input=targets==null?"":String.Join(" / ",targets.Select(x=>x.Name).Distinct());
            var details=ExplainInput(restore==null?
                I18n.T("未能确认原设备或应用自行管理输入。要让对方听到原声，请在")+label+I18n.T("的通话设置中把麦克风改为耳机或系统默认。"):
                I18n.T("恢复后，")+label+I18n.T(" 将直接使用麦克风，对方可能立即听到你的声音。"));
            var source=restore==null?null:ExplainInput(I18n.T("原输入  ·  ")+input);
            var returnBtn=restore==null?null:U.Btn("恢复原声",delegate{HideChoices();restore();},"primary",null,39,13.5);
            var keep=U.Btn("保留虚拟麦克风",delegate{
                HideChoices();Notice("已停发 · 虚拟麦克风不会传送你的原声");
            },"active",null,39,13.5);
            var note=ExplainInput("保留时，一式不发送原声或译声。通话中可再点「恢复原声」。关闭此提示也会保留当前输入。");
            var row=restore==null?(UIElement)keep:U.Row(new UIElement[]{keep,null,returnBtn},0,10,0);
            Dialog(U.Stack(head,U.Gap(12),details,source==null?null:U.Gap(6),source,U.Gap(12),U.B(note,U.Card,10,12),U.Gap(16),row),HideChoices,452);
        }
        async void ReturnVoice(string key,string client,string label,string mic,string[] confirmed){
            if(closed||restoringInput||choosingInput||tab!=1||route!=null)return;
            // Only the explicit click may change the preference. Check the live stream
            // afterwards, as an app can retain its old capture session after a change.
            restoringInput=true;
            try{
                bool changed=InputLease.ReturnOriginal(key,client,mic,confirmed);
                Notice(I18n.T("正在核对")+label+I18n.T("实际使用的麦克风…"));
                string seen="?";
                int stamp=routeEpoch;
                for(int i=0;i<20;i++){
                    if(closed||tab!=1||routeEpoch!=stamp||route!=null||choosingInput)return;
                    try{
                        var sessions=CoreSound.MicClients();
                        seen=InputLease.Actual(sessions,pid=>sessions.Target(pid,client),CoreSound.Ports(true).ToArray());
                        if(seen!=""&&seen!="?")break;
                    }catch{seen="?";}
                    await Task.Delay(150);
                }
                if(closed||tab!=1||routeEpoch!=stamp||route!=null||choosingInput)return;
                bool real=seen!=""&&seen!="?";
                routeWarning=real?"":(changed?I18n.T("已恢复偏好，"):"")+I18n.T("未确认原声。请在")+label+I18n.T("中选耳机或系统默认。");
                DrawPage();Notice(real?label+I18n.T(" 正在使用 · ")+seen:routeWarning,!real);
            }finally{restoringInput=false;}
        }
    }
}
