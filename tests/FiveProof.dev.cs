// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using P=System.Drawing.Point;
using U=YiShi.StudioUI;
namespace YiShi {
    internal static partial class InPlaceProof {
        static MicState SimulateWire(int mode){
            var outList=new List<AudioPort>{new AudioPort("蓝牙听筒","ear")};
            var inList=new List<AudioPort>{new AudioPort("蓝牙耳机","mic")};
            if(mode>0){
                outList.Add(new AudioPort("CABLE Input (VB-Audio Virtual Cable)","r","VB-Audio Virtual Cable","CABLE Input"));
                if(mode>1)inList.Add(new AudioPort("CABLE Output (VB-Audio Virtual Cable)","m","VB-Audio Virtual Cable","CABLE Output"));
            }
            return MicState.Inspect(outList,inList,(s,b)=>b?(mode==3?"m":"mic"):"ear",false,mode==4,null);
        }
        static void VerifyPanel(){
            var panel=Tree<MicPanel>(Host).Single();
            int state=0;panel.Fixture=()=>SimulateWire(state);
            panel.Refresh();Wait(120);Shot("安装虚拟麦克风");
            Check(Find("一键下载并安装").IsEnabled,"explicit install action present before a call");
            Check(Find("已有 ZIP").IsHitTestVisible && Tree<Border>(panel).Any(x=>x.AllowDrop),"offline file can be dropped on card");
            Press("重新检测");Check(Find("一键下载并安装")!=null,"recheck does not auto-install");
            state=1;panel.Refresh();Wait();
            Check(!Tree<Button>(panel).Any(b=>Caption(b).Contains("下载并安装")),"partial device does not show install");
            state=2;panel.Refresh();Wait();Shot("线路就绪");
            Press("刷新设备");Wait(150);
            Check(Find("应用音量与设备")!=null,"system audio settings available");
            state=3;panel.Refresh();Wait();Shot("线路冲突");
            Check(!Tree<Button>(panel).Any(b=>Caption(b).Contains("下一步")),"no accidental activation on default device conflict");
            state=4;panel.Refresh();Wait();
            Check(Tree<TextBlock>(panel).Any(t=>t.Text.Contains("重启电脑后")),"restart status");
            Call("HideChoices");
        }
        internal static int VerifyFive(string[] args){
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
            using(log=TextWriter.Synchronized(new StreamWriter("checks.txt",false,System.Text.Encoding.UTF8){AutoFlush=true})){
                try{
                    var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                    SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                    var opt=new Options{Motion="off",GuideSeen=true,HolidayMusic=false,ToolsTheme="light"};
                    using(ui=new Controller(opt)){
                        ui.Dock.Sample=delegate{return new P(-99000,-99000);};
                        Host.KeySample=delegate{return false;};
                        ui.Start(false,false);Wait(130);ui.GoDesk("call");Wait(160);
                        Press("发送译文");Shot("发送译文");Press("安装与配置虚拟麦克风");VerifyPanel();
                        ui.GoDesk("general");Wait(160);Shot("通用设置");
                        Check(Find("创建或检查").IsEnabled,"repair action visible (no real desktop writes)");
                        ui.GoDesk("resources");Wait(140);Shot("资源管理");
                        Check(Find("选择资源包").AllowDrop,"resource ZIP picker can also accept drop");
                        Press("配置");Wait(130);Shot("资源管理虚拟麦克风");
                        var panel=Tree<MicPanel>(Host).Single();panel.Fixture=()=>SimulateWire(2);
                        panel.Refresh();Wait();Check(Find("刷新设备")!=null,"works from resources page without speech models");
                        ui.GoDesk("call");Wait(180);U.Configure("dark");Press("发送译文");Press("安装与配置虚拟麦克风");
                        var other=Tree<MicPanel>(Host).Single();other.Fixture=()=>SimulateWire(0);other.Refresh();Wait();Shot("深色虚拟麦克风");
                        Call("HideChoices");U.Configure("light");
                    }
                    var w=new SetupWindow(1);w.Show();Wait(160);Shot("选择安装",w);
                    Check(Tree<CheckBox>(w).Any(b=>b.IsChecked==true&&(string)b.Content=="创建桌面快捷方式"),"default shortcut enabled");
                    Check(Tree<CheckBox>(w).Any(b=>b.IsChecked==false&&(string)b.Content=="开机自启"),"startup opt-in");
                    foreach(string which in new[]{"只装软件","轻量中英","中英通话","全部下载"})Press(which,w);
                    Check(!VirtualMic.Busy,"no driver launch on page views, rechecks, setup");
                    w.Close();
                    log.WriteLine("PASS "+total+" assertions, isolated UI only");return 0;
                }catch(Exception ex){log.WriteLine(ex);return 1;}
            }
        }
    }
    internal static class FiveProof {
        [STAThread]static int Main(string[] a){return InPlaceProof.VerifyFive(a);}
    }
}
