// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using U=YiShi.StudioUI;

namespace YiShi {
    internal sealed class SoundClinic:ContentControl {
        readonly SoundPolicy api;
        readonly Action back,applied;
        readonly Func<bool> idle;
        readonly DockPanel pane=new DockPanel();
        readonly TextBlock result=U.T("",12.3,U.Soft);
        readonly ProgressBar meter=new ProgressBar{Minimum=0,Maximum=100,Height=6};
        SoundMap map;
        AudioPort speaker,mic;
        bool pickOut,pickIn,detached;
        CancellationTokenSource beep;
        AudioTap tap;
        DispatcherTimer timer;
        int probe;
        internal SoundClinic(Action close,Func<bool> canChange,Action onChange,SoundPolicy policy=null){
            api=policy??new WindowsSoundPolicy();back=close;applied=onChange;idle=canChange;
            HorizontalContentAlignment=HorizontalAlignment.Stretch;
            VerticalContentAlignment=VerticalAlignment.Stretch;
            Content=pane;
            Unloaded+=delegate{StopTest();};
            Reload();
        }
        internal void Detach(){detached=true;StopTest();}
        void StopTest(){
            probe++;
            if(timer!=null){timer.Stop();timer=null;}
            if(tap!=null){tap.Dispose();tap=null;}
            if(beep!=null){beep.Cancel();beep.Dispose();beep=null;}
            meter.Value=0;
        }
        void Message(string s,bool problem=false){
            result.Text=I18n.T(s);result.Foreground=Ink.B(problem?U.Warn:U.Soft);
            result.ToolTip=result.Text;
        }
        void Reload(){
            StopTest();if(detached)return;
            try{
                map=new SoundMap(api);speaker=map.Suggest(false);mic=map.Suggest(true);
                pickOut=pickIn=false;Build();
            }catch{pane.Children.Clear();pane.Children.Add(U.Stack(U.T("读取声音设备失败，请检查耳机连接。"),U.Gap(9),U.Btn("重新检测",Reload),U.Gap(8),U.Btn("返回",back)));}
        }
        static Button Button(string id,string label,Action act,string kind="",double h=31){
            var b=U.Btn(label,act,kind,null,h,12.6);b.Tag=id;
            System.Windows.Automation.AutomationProperties.SetAutomationId(b,"sound."+id);return b;
        }
        void Header(string caption,Action exit,bool refresh){
            pane.Children.Clear();
            var header=U.Row(new UIElement[]{U.Line(caption,16.5,U.Main,true),
                refresh?Button("refresh","重新检测",Reload,"ghost"):null,
                Button("back","返回",exit,"ghost")},0,92,57);
            header.Margin=new Thickness(0,0,0,7);DockPanel.SetDock(header,Dock.Top);pane.Children.Add(header);
        }
        bool Safe(){
            if(detached)return false;
            if(!idle()||VirtualMic.Busy||(InputLease.Pending&&InputLease.NeedsRelaunch()=="")){
                Message("请先结束通话、听译或录音。线路释放后可重新检测。",true);return false;
            }
            try{
                if(api.Recording()){Message("有应用正在使用麦克风。请先挂断或停止录音。",true);return false;}
            }catch{Message("无法确认麦克风是否空闲，请重新检测。",true);return false;}
            return true;
        }
        static string DeviceName(AudioPort p){return p==null?"未找到可用设备":p.Name;}
        void Pick(bool input){
            StopTest();Header(input?"选择麦克风":"选择扬声器或耳机",Build,false);
            var list=U.Stack(U.T("这里只列出已连接的实体设备。选好后可先测试，再应用。",12.8,U.Soft),U.Gap(9));
            var current=input?mic:speaker;
            int i=0;
            foreach(var item in (input?map.Inputs:map.Outputs).Where(SoundMap.IsReal)){
                var picked=item;bool chosen=current!=null&&current.Id==item.Id;
                var button=Button("port"+i++,(chosen?"✓  ":"")+picked.Name,delegate{
                    if(input){mic=picked;pickIn=true;}else{speaker=picked;pickOut=true;}
                    Build();Message("已选择，测试通过后点「应用所选设备」。");
                },chosen?"active":"",39);
                button.ToolTip=picked.Name;list.Children.Add(button);list.Children.Add(U.Gap(7));
            }
            if(i==0)list.Children.Add(U.T("未发现实体设备。请连接耳机或启用电脑自带设备，再返回重新检测。",13,U.Warn));
            pane.Children.Add(U.Scroll(list));
        }
        string State(bool input){
            int b=input?3:0;
            if(!map.Problems(input))return "";
            var p=map.Current(b+1);
            if(p==null)return input?"麦克风已断开":"播放设备已断开";
            if(CoreSound.VirtualOutput(p))return input?"录音默认指向虚拟线路":"播放默认指向虚拟线路";
            return input?"有录音设备需要恢复":"有播放设备需要恢复";
        }
        FrameworkElement Device(bool input){
            var selected=input?mic:speaker;
            string key=input?"mic":"speaker";
            var choose=Button(key+"Pick","更换",()=>Pick(input),"ghost",29);
            var test=Button(key+"Test",input?"测麦克风":"试听",()=>Test(input),"active",29);
            bool muted=false;int level=selected==null?-1:api.Level(selected.Id,out muted);
            bool issue=muted||level==0;
            test.IsEnabled=selected!=null;
            string volume=selected==null?"未连接":muted?"已静音":level<0?"音量未知":"音量 "+level+"%";
            var status=U.Line(volume,12.1,issue?U.Warn:U.Soft);
            var row=U.Row(new UIElement[]{U.Line(input?"麦克风":"扬声器 / 耳机",13.6,U.Main,true),status,
                issue?Button(key+"Unmute",muted?"取消静音":"设为 20%",()=>FixLevel(selected,input,muted),"active",27):null,choose,test},
                0,74,issue?78:1,53,77);
            var title=U.RawLine(DeviceName(selected),13,U.Main);
            title.ToolTip=title.Text;
            var summary=U.Stack(row,U.Gap(3),title);
            if(input){summary.Children.Add(U.Gap(7));summary.Children.Add(meter);}
            return U.B(summary,U.Card,11,10,U.BorderInk);
        }
        void Build(){
            StopTest();if(detached)return;
            // Reuse the status and level controls across a refresh.
            foreach(FrameworkElement item in new FrameworkElement[]{meter,result}){
                var parent=item.Parent as Panel;if(parent!=null)parent.Children.Remove(item);
            }
            Header("声音排查",back,true);
            var a=State(false);var b=State(true);
            bool bad=a!=""||b!="";
            string problem=String.Join("，",new[]{a,b}.Where(x=>x!=""));
            if(a!=""&&b!=""&&CoreSound.VirtualOutput(map.Current(1))&&CoreSound.VirtualOutput(map.Current(4)))
                problem="电脑的播放和录音都选成了虚拟线路";
            bool pending=InputLease.Pending;
            string reopen=pending?InputLease.NeedsRelaunch():"";
            string main=pending?"正在等待通话应用释放麦克风":bad?problem:"电脑默认设备已连接";
            bool sm=false,mm=false;
            int sv=speaker==null?-1:api.Level(speaker.Id,out sm);
            int mv=mic==null?-1:api.Level(mic.Id,out mm);
            bool quiet=sm||mm||sv==0||mv==0;
            if(reopen.Length>0)main="请重新打开「"+reopen+"」，让一式恢复它的麦克风";
            if(!bad&&!pending&&quiet)main="有设备已静音或音量为零";
            var title=U.T(main,13.1,bad||pending||quiet?U.Warn:U.Accent,true);
            var detail=U.T(reopen.Length>0?"不用拨号。打开后稍等，再点「重新检测」。也可以先检查电脑声音。":pending?"请先挂断，等应用释放麦克风。一式会自动恢复原输入。":quiet&&!bad?"请核对设备名称，再点取消静音或调高音量。":bad?"已列出可用的实体设备。先试听或试说，确认后再恢复。":"通话发送只临时切换所选应用。其他声音继续用原设备。",12.2,U.Soft);
            var info=U.B(U.Stack(title,U.Gap(3),detail),U.Quiet,10,10);
            var apply=Button("apply",pickOut||pickIn?"应用所选设备":bad?"恢复电脑声音":"让一式跟随电脑",Apply,"primary",35);
            var body=U.Stack(info,U.Gap(7),Device(false),U.Gap(7),Device(true),U.Gap(9),apply,U.Gap(6),result);
            Message(pickIn||pickOut?"应用将更改所选方向的 Windows 默认和通信设备，并恢复异常线路。":
                bad?"恢复只修复异常的默认设备，其他设备保持不变。":"试听仅播放提示音。测麦克风时只显示音量，不保存声音。");
            if(!idle())Message("当前正在使用音频。结束听译、录音或通话后可测试和更换。",true);
            bool ok;
            foreach(var app in AppPins.Find(map,out ok)){
                var item=app;
                var label=U.RawLine(item.Label+" · "+item.Type+"固定在虚拟线路",12.8,U.Warn,true);
                label.ToolTip=label.Text;
                body.Children.Add(U.Gap(7));body.Children.Add(U.Row(new UIElement[]{label,
                    Button("app"+item.Pid,"跟随电脑",()=>Release(item),"active")},0,100));
            }
            if(!ok){body.Children.Add(U.Gap(6));body.Children.Add(U.T("无法读取单个应用的设备选择，请检查应用内的声音设置。",12,U.Soft));}
            body.Children.Add(U.Gap(8));body.Children.Add(U.Row(new UIElement[]{
                Button("os","Windows 声音设置",()=>Open("sound"),"ghost"),
                Button("mixer","各应用音量",()=>Open("apps-volume"),"ghost")},0,0));
            pane.Children.Add(U.Scroll(body));
        }
        void Open(string page){
            StopTest();
            try{Process.Start(new ProcessStartInfo("ms-settings:"+page){UseShellExecute=true});}
            catch{Message("请打开 Windows 设置中的「系统 → 声音」。",true);}
        }
        void Release(AppPins pin){
            StopTest();if(!Safe())return;
            if(map.Problems(true)||map.Problems(false)){Message("请先恢复电脑的默认设备。",true);return;}
            try{
                if(!pin.Release())throw new IOException();
                Reload();Message("已解除 "+pin.Label+" 的虚拟线路固定。请重新打开视频或通话。");
            }catch{Reload();Message("该应用未能切换。请点各应用音量，或在应用内选择默认。",true);}
        }
        void Apply(){
            StopTest();if(!Safe())return;
            try{
                var request=map.RepairTargets(speaker==null?null:speaker.Id,mic==null?null:mic.Id,pickOut,pickIn);
                bool changed=map.Apply(request);
                var readback=new SoundMap(api);
                if(!readback.Problem(1)||!readback.Problem(4))applied();
                Reload();
                if(map.Problems(true)||map.Problems(false)){Message("仍有设备不可用。请接好设备，再重新检测。",true);return;}
                Message(changed?"已恢复并核对设备。若旧视频仍无声，请重新打开视频。":"一式已跟随电脑的默认设备。");
            }catch(InvalidOperationException e){Reload();Message(e.Message,true);}
            catch{Reload();Message("Windows 未完成更换。请点下方「Windows 声音设置」核对。",true);}
        }
        void FixLevel(AudioPort port,bool input,bool muted){
            StopTest();if(!Safe())return;
            try{
                if(!(api is WindowsSoundPolicy))return;
                CoreSound.RepairLevel(port.Id,input,muted);Build();
                bool after;int level=api.Level(port.Id,out after);
                bool fail=level<0||(muted?after:level==0);
                Message(fail?"未能更改，请检查实体静音键或声音设置。":"已更新，请再测试一次。",fail);
            }catch{Message("无法更改，请检查设备连接和实体静音键。",true);}
        }
        static byte[] Tone(){
            // A single low-level diagnostic pulse with a fade at both ends.
            var data=new byte[19200];
            for(int i=0;i<data.Length/2;i++){
                var sample=(short)(2600*Math.Sin(2*Math.PI*520*i/24000)*Math.Min(1,Math.Min(i,9599-i)/900.0));
                data[2*i]=(byte)sample;data[2*i+1]=(byte)(sample>>8);
            }
            return data;
        }
        void Test(bool input){
            if(tap!=null||beep!=null){StopTest();Message("已停止检测。");return;}
            if(!Safe())return;
            var port=input?mic:speaker;if(port==null)return;
            try{
                if(!api.Ports(input).Any(p=>p.Id==port.Id&&SoundMap.IsReal(p))){Reload();Message("设备已断开，请重新选择。",true);return;}
            }catch{Reload();Message("暂时无法读取设备，请重新检测。",true);return;}
#if DEV
            if(SampleTest!=null)SampleTest(input,port.Id);
            return;
#else
            try{if(input)Probe(port);else Play(port);}
            catch{StopTest();Message("无法启动检测，请重新选择设备并检查权限。",true);}
#endif
        }
#if DEV
        internal Action<bool,string> SampleTest;
#endif
        async void Play(AudioPort port){
            var source=beep=new CancellationTokenSource();int stamp=++probe;
            Message("正在试听所选扬声器或耳机…");
            try{
                await Task.Run(()=>CoreSound.Play(port.Id,Tone(),24000,source.Token));
                if(stamp==probe)Message("听到提示音了吗？没有声音可换个设备，或检查音量和静音键。");
            }catch{if(stamp==probe)Message("播放失败，请更换设备后再试。",true);}
            finally{if(beep==source){beep=null;source.Dispose();}}
        }
        void Probe(AudioPort port){
            int stamp=++probe,best=0,peak=0;
            var watch=Stopwatch.StartNew();
            Action<string,bool> finish=(s,warn)=>{if(stamp==probe){StopTest();Message(s,warn);}};
            tap=new AudioTap(port.Id,true,pcm=>{
                int high=0;
                for(int j=0;j+1<pcm.Length;j+=2)high=Math.Max(high,Math.Abs((int)BitConverter.ToInt16(pcm,j)));
                if(high>Volatile.Read(ref peak))Interlocked.Exchange(ref peak,high);
                Array.Clear(pcm,0,pcm.Length);
            },delegate{},s=>Dispatcher.BeginInvoke(new Action(()=>finish(s,true))));
            Message("请对着麦克风说话，5 秒后自动停止。再次点击可提前结束。");
            timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(90)};
            timer.Tick+=delegate{
                if(stamp!=probe)return;
                int n=Interlocked.Exchange(ref peak,0);best=Math.Max(best,n);
                meter.Value=Math.Min(100,Math.Sqrt(n/12500.0)*100);
                if(watch.ElapsedMilliseconds>=5000)finish(best>=300?"检测到麦克风信号。":best>30?"声音较小，请靠近麦克风或检查输入音量。":"没有检测到声音，请检查静音键、麦克风权限或更换设备。",best<300);
            };
            timer.Start();
        }
    }
}
