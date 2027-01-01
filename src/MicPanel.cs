// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using U=YiShi.StudioUI;

namespace YiShi {
    // The same inline panel is available even if speech recognition hasn't been installed.
    internal sealed class MicPanel:ContentControl {
        readonly Action back;
        readonly Action<string> next;
        readonly Func<bool> idle;
        readonly double limit;
        string local;
        TextBlock info;
        CancellationTokenSource operation;
        volatile bool left;
        bool manual;
        MicState state;
#if DEV
        internal Func<MicState> Fixture;
#endif
        internal MicPanel(Action close,Func<bool> canInstall,Action<string> ready,double height){
            back=close;idle=canInstall;next=ready;limit=height;
            HorizontalContentAlignment=HorizontalAlignment.Stretch;
            FontFamily=Ink.Cn;
            Unloaded+=delegate{Detach();};
            Loaded+=delegate{left=false;};
            Refresh();
        }
        internal void Detach(){
            left=true;
            if(operation!=null)operation.Cancel();
        }
        static TextBlock P(string text,string color=null,bool bold=false){
            var t=U.T(text,12.8,color??U.Soft,bold);t.LineHeight=19;return t;
        }
        void Message(string text,bool warn=false){
            info.Text=text;info.Foreground=Ink.B(warn?U.Warn:U.Accent);
        }
        void Link(string url){
            try{using(var p=Process.Start(new ProcessStartInfo(url){UseShellExecute=true})){}}
            catch{Message("无法打开，请在浏览器或系统设置中查看 "+url,true);}
        }
        internal void ChooseFile(string file){Chosen(file);}
        void Chosen(string file){
            if(operation!=null)return;
            if(!Locations.Local(file)||!File.Exists(file)||!file.EndsWith(".zip",StringComparison.OrdinalIgnoreCase)){
                Message("请使用从 VB-Audio 获取的原始 Pack46 ZIP 文件。",true);return;
            }
            local=file;Refresh();Message("已选择 "+Path.GetFileName(file)+"，确认安装时会核对文件。");
        }
        void Browse(){
            var dialog=new OpenFileDialog{Filter="VB-CABLE 官方压缩包|*.zip",CheckFileExists=true,Multiselect=false,
                Title=I18n.T("选择 VB-Audio 原版 VBCABLE_Driver_Pack46.zip")};
            var owner=Window.GetWindow(this);
            if((owner==null?dialog.ShowDialog():dialog.ShowDialog(owner))==true)Chosen(dialog.FileName);
        }
        internal void Refresh(){
            if(operation!=null)return;
#if DEV
            state=Fixture==null?MicState.Detect(null):Fixture();
#else
            state=MicState.Detect(null);
#endif
            var title=U.Row(new UIElement[]{U.Line("虚拟麦克风",18,U.Main,true),U.Btn("重新检测",Refresh,"ghost",null,31,12.7),
                U.Btn("",back,"ghost","close",31)},0,91,32);
            var box=U.Stack();
            bool unavailable=state.Conflict||state.Restart||state.Pair==null&&!state.CanInstall;
            string detail=state.Restart?"VB-Audio 要求安装后重启 Windows。请先保存工作，自行重启，再打开一式。":
                state.Pair==null?state.Partial?"请重启电脑，检查声音设置中 CABLE Input 和 CABLE Output 是否已启用。未重复安装。":
                "一式将合成的译声送入通话软件。蓝牙耳机可以继续用，无需实体线。":
                state.Conflict && state.InUse=="扬声器和麦克风"?"播放和录音都在用虚拟线路。打开 Windows 声音设置，将输出和输入都改回真实耳麦，再点刷新设备。通话应用可单独接收译声。":
                state.Conflict?"系统的默认"+state.InUse+"或默认通信设备不能与译声共用线路。请将它们设为真实的耳麦，重新检测。":
                "已自动选好一式的发送端。通话软件还需要单独选定下面的麦克风。";
            box.Children.Add(U.B(U.Stack(U.Line(state.Summary,14.5,unavailable?U.Warn:U.Accent,true),U.Gap(5),P(detail)),U.Quiet,11,12));
            box.Children.Add(U.Gap(12));
            if(state.CanInstall){
                bool ok=idle()&&!VirtualMic.Busy;
                var action=U.Btn(!ok?"请先停止听译或录音":manual?"打开官方安装界面":local==null?"一键下载并安装":"校验并安装官方 ZIP",
                    Install,"primary",null,40,13.5);action.IsEnabled=ok;
                var file=U.Btn(local==null?"已有 ZIP":"改为下载",delegate{if(local==null)Browse();else{local=null;Refresh();}},"",null,40,12.6);
                file.ToolTip=I18n.T("选择或拖入官方原包，支持 Ctrl + V。仍需点击安装。");
                var panel=U.Stack(U.Line("VB-Audio  ·  VB-CABLE    1.3 MB",14,U.Main,true),U.Gap(6),
                    P("独立的捐赠软件，仅按需获取。点击安装即同意厂商许可。将校验原包和数字签名，然后由 Windows 请求管理员确认。"),
                    U.Gap(8),P("请先结束通话，安装后须重启。Windows 可能切换默认设备，请核对耳机和麦克风。一式不会代改系统默认。",U.Main),
                    U.Gap(12),U.Row(new UIElement[]{action,null,file},0,7,103));
                var block=U.B(panel,U.Card,12,13,U.BorderInk);
                LocalInput.Bind(block,Chosen,s=>Message(s,true));box.Children.Add(block);
                box.Children.Add(U.Gap(8));
                box.Children.Add(P("完成后，在通话软件里把麦克风设为 CABLE Output。一式仍从你的真实麦克风收音。"));
            }else if(state.Pair!=null&&!state.Restart){
                var pair=state.Pair;
                var rows=U.Stack(U.Line("一式  ·  发送译声到",12.3,U.Soft),U.Gap(4),P(pair.Send.Name,U.Main,true),U.Gap(11),
                    U.Line("通话软件  ·  麦克风选",12.3,U.Soft),U.Gap(4),P(pair.Receive.Name,U.Main,true),U.Gap(10),
                    P("在一式中「我的麦克风」选真实耳麦。不要选虚拟麦克风或 16 Ch。请先静音，再测试是否只有译声。"));
                box.Children.Add(U.B(rows,U.Card,11,12,U.BorderInk));box.Children.Add(U.Gap(9));
                box.Children.Add(U.Row(new UIElement[]{U.Btn("刷新设备",Refresh,"active",null,34,12.6),null,
                    U.Btn("应用音量与设备",()=>Link("ms-settings:apps-volume"),"",null,34,12.6)},0,6,0));
                if(next!=null&&!state.Conflict){
                    box.Children.Add(U.Gap(8));box.Children.Add(U.Btn("下一步  ·  核对本次发送",()=>next(pair.Receive.Id),"primary",null,38));
                }else if(next==null)box.Children.Add(P("到「通话翻译 → 实时通话翻译」临时切换麦克风。"));
            }
            if(unavailable){
                box.Children.Add(U.Gap(7));
                box.Children.Add(U.Btn("打开 Windows 声音设置",()=>Link("ms-settings:sound"),"",null,34,12.6));
            }
            box.Children.Add(U.Gap(10));
            box.Children.Add(U.Row(new UIElement[]{U.Btn("官方网站",()=>Link(VirtualMic.Site),"ghost",null,28,12.4),
                U.Btn("厂商许可",()=>Link(VirtualMic.License),"ghost",null,28,12.4),
                U.Btn("支持 VB-Audio",()=>Link(VirtualMic.Donate),"ghost",null,28,12.4)},0,0,0));
            var scroll=U.Scroll(box);scroll.MaxHeight=limit-112;
            info=P("安装不会开启录音或自动发送，发送需每次确认。");
            Content=U.Stack(title,U.Gap(10),scroll,U.Gap(11),info);
        }
        async void Install(){
            if(operation!=null||!idle()||!state.CanInstall||VirtualMic.Busy||left)return;
            var source=operation=new CancellationTokenSource();
            bool runManual=manual;
            var bar=new ProgressBar{Maximum=100,Height=5,Foreground=Ink.B(U.Accent)};
            var step=P("正在获取 VB-Audio 官方原包…",U.Main);
            var cancel=U.Btn("取消",()=>source.Cancel(),"",null,35);
            Content=U.Stack(U.Line("安装虚拟麦克风",17,U.Main,true),U.Gap(17),step,U.Gap(11),bar,U.Gap(17),cancel);
            string message="";bool warn=true;
            try{
                var token=source.Token;
                int code=await Task.Run(()=>VirtualMic.Install(local,runManual,token,x=>{
                    Dispatcher.BeginInvoke(new Action(delegate{
                        if(operation!=source||left)return;
                        bar.Value=x;
                        if(x>=96){step.Text="请在 Windows 确认 VB-Audio 安装请求，等待厂商安装程序完成。";cancel.IsEnabled=false;}
                        else step.Text=x>=91?"正在校验驱动和安装程序的数字签名…":"正在读取并校验  "+x+"%";
                    }));
                },()=>!left&&!token.IsCancellationRequested&&!Dispatcher.HasShutdownStarted && Dispatcher.Invoke(idle)));
                var result=MicState.Detect(null);
                if(result.Restart||result.Partial||result.Pair!=null){
                    message="已检测到驱动，请保存工作并重启 Windows。";warn=false;
                }else{
                    manual=true;
                    message="尚未检测到驱动（返回 "+code+"）。可再试官方安装界面，或重启后重新检测。";
                }
            }catch(OperationCanceledException){message="已取消，未启动安装。";}
            catch(Win32Exception e){message=e.NativeErrorCode==1223?"已取消管理员授权，未安装。":"Windows 无法打开安装程序，请检查管理员权限。";}
            catch(WebException){message="无法连接 VB-Audio。可从官方网站下载 Pack46，再点「已有 ZIP」。";}
            catch(InvalidDataException){message="与核准的 Pack46 原包或数字签名不符，未执行。请核对文件和系统日期。";}
            catch(InvalidOperationException e){message=e.Message;}
            catch(UnauthorizedAccessException){message="没有权限读取文件或写入本地临时目录。";}
            catch(Exception){message="未完成安装，请检查存储空间和 Windows 设备状态。";}
            finally{if(source.IsCancellationRequested)message="已取消。";operation=null;source.Dispose();}
            if(!left){Refresh();Message(message,warn);}
        }
    }
}
