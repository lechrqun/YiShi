// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Collections.Generic;
namespace YiShi {
    internal sealed partial class Listening {
        sealed class VirtualTapV:IDisposable {
            public void Dispose(){}
        }
        internal void CheckPinnedV(Action<bool,string> check){
            string current="ear",last=null; bool present=true;
            int opens=0;
            Status=s=>{};Changed=s=>{};
            desired[1]="";
            ResolveDevice=(id,mic)=>CoreSound.Follows(id)?current:id=="ear"&&!present?null:id;
            OpenTap=(id,mic,push,ready,failed)=>{
                opens++;last=id;ready();return new VirtualTapV();
            };
            CheckDevice(1);
            check(ActualMic=="ear" && opens==1,"fake default earphone stream");
            check(PinMic("ear") && !PinMic("") && !PinMic("@communications"),"pin a concrete endpoint only");
            current="pc";CheckDevice(1);
            check(ActualMic=="ear"&&opens==1,"no default switch, no stream restart");
            HoldDevices(true);
            check(!PinMic("pc"),"no changes on armed route");
            present=false;CheckDevice(1);CheckDevice(1);
            check(ActualMic==null&&opens==1&&last=="ear","loss never opens computer microphone");
            HoldDevices(false);
            present=true;CheckDevice(1);
            check(ActualMic=="ear"&&opens==2,"reconnect same endpoint");
            check(PinMic("pc")&&ActualMic==null,"explicit selection disconnects prior endpoint");
            CheckDevice(1);check(ActualMic=="pc"&&opens==3,"explicit computer selection respected");
        }
    }
    internal static class CallMicV {
        static void Check(bool ok,string msg){
            if(!ok)throw new Exception(msg);Console.WriteLine("PASS "+msg);
        }
        [STAThread]public static int Main(string[] args){
            if(!File.Exists("preview.tag"))return 2;
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            try{
                Directory.CreateDirectory("tests");
                var ports=new List<AudioPort>{
                    new AudioPort("默认",""),new AudioPort("通信","@communications"),
                    new AudioPort("麦克风阵列 (Realtek(R) Audio)","pc"),
                    new AudioPort("CABLE Output","cable","VB-Audio Virtual Cable"),
                    new AudioPort("耳机 (OPPO Enco Clip2)","ear")};
                Check(new CallMicChoice(ports,"","ear","pc").Selected.Id=="ear","default headset");
                Check(new CallMicChoice(ports,"@communications","pc","ear").Selected.Id=="ear","communications headset");
                Check(new CallMicChoice(ports,"pc","ear","ear").Selected.Id=="pc","explicit input beats default");
                Check(new CallMicChoice(ports,"lost","pc","ear").Selected==null,"absent pinned input requires confirmation");
                Check(new CallMicChoice(ports,"","cable","ear").Selected==null,"no automatic capture when default is cable");
                Check(CallMicChoice.Validate(ports,"cable")==null&&CallMicChoice.Validate(ports,"")==null,"cable and aliases rejected");
                Check(CallMicChoice.Validate(ports.Where(x=>x.Id!="ear").ToList(),"ear")==null,"unplugged before confirm rejected");
                foreach(var theme in new[]{"light","dark"}){
                    StudioUI.Configure(theme);
                    var mic=new CallMicChoice(ports,"","ear","ear");
                    var path=Studio.CallMicPath(mic,"简体中文","微信","英语","CABLE Output (VB-Audio Virtual Cable)","自动 · 耳机 (OPPO Enco Clip2)");
                    var host=StudioUI.B(path,StudioUI.Paper,16,16);
                    StudioProof.Save("mic-v-"+theme,host,462,270);
                    var scroll=(ScrollViewer)((StackPanel)((Border)path).Child).Children[2];
                    var stack=(StackPanel)scroll.Content;
                    Check(stack.Children.Count==2&&scroll.ScrollableHeight==0,"two real mic buttons, no virtual options");
                    int changes=0;mic.Changed=()=>changes++;
                    var button=(Button)stack.Children[1];
                    Check(button.ActualWidth>350 && VisualTreeHelper.HitTest(button,new Point(40,14))!=null,"visible clickable row");
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Check(mic.Selected.Id=="pc"&&changes==1,"click selects PC only on request");
                    ((Button)stack.Children[0]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Check(mic.Selected.Id=="ear"&&changes==2,"click restores headset");
                }
                using(var live=new Listening("en","zh",true))live.CheckPinnedV(Check);
                return 0;
            }catch(Exception e){Console.WriteLine(e);return 1;}
        }
    }
}
