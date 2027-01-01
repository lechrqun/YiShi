// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Collections.Generic;

namespace YiShi {
    internal sealed partial class Studio {
        internal void ReturnCheck(AudioPort[] targets,Action<bool,string> check){
            int clicks=0;
            Action show=()=>OriginalDialog("微信",targets,()=>clicks++);
            ProofPage(1);
            show();
            StudioProof.Save("return-v",Proof,528,670);
            Func<Button[]> buttons=()=>ReturnV.Buttons(modal).OrderBy(b=>b.TranslatePoint(new Point(),modal).X).ToArray();
            var actions=buttons();
            check(actions.Length==2&&actions.All(b=>b.ActualWidth>150&&VisualTreeHelper.HitTest(b,new Point(8,9))!=null),"both stop choices fit");
            actions[0].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check(clicks==0&&modal.Visibility==Visibility.Collapsed,"keep does not restore");
            show();HideChoices();check(clicks==0,"dismiss keeps private");
            show();StudioProof.Layout(Proof,528,670);
            buttons()[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            check(clicks==1&&modal.Visibility==Visibility.Collapsed,"explicit return only");
            OriginalDialog("微信",null,null);StudioProof.Layout(Proof,528,670);
            check(buttons().Length==1,"manual device has no false restore action");
            HideChoices();
        }
    }
    internal static class ReturnV {
        internal static IEnumerable<Button> Buttons(DependencyObject o){
            if(o is Button){yield return (Button)o;yield break;}
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(o);i++)
                foreach(var b in Buttons(VisualTreeHelper.GetChild(o,i)))yield return b;
        }
        sealed class Mock:InputPolicy{
            public string[] pins;
            public int writes;
            public string Get(int pid,int role){return pins[role];}
            public void Set(int pid,int role,string item){if(pid!=55)throw new Exception();pins[role]=item;writes++;}
        }
        static string Id(int i){return "{0.0.1.00000000}.{00000000-0000-0000-0000-00000000000"+i+"}";}
        static string Pin(int i){return AppInputPlan.Prefix+Id(i)+AppInputPlan.Suffix;}
        static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS "+name);}
        [STAThread]public static int Main(string[] args){
            if(!File.Exists("preview.tag"))return 2;
            try{
                var ports=new[]{new AudioPort("耳机 (OPPO Enco Clip2)",Id(1)),new AudioPort("Realtek",Id(2)),new AudioPort("CABLE Output",Id(5),"VB-Audio Virtual Cable")};
                var p=new AppInputPlan{Client="test",Pid=55,Wire=Pin(5),Before=new[]{"","",Pin(1)},Key="call-A"};
                AudioPort[] now;
                Check(!InputLease.RealTargets(p,ports,r=>Id(5),out now),"cable cannot be original");
                Check(!InputLease.RealTargets(p,ports,r=>Id(4),out now),"missing device");
                Check(InputLease.RealTargets(p,ports,r=>Id(1),out now),"bound original + default");
                var saved=now.Select(x=>x.Id).ToArray();
                var api=new Mock{pins=new[]{Pin(5),Pin(5),Pin(5)}};
                Func<int,bool,bool> restore=(state,same)=>InputLease.ReturnPolicy(api,p,"call-A","test",Id(5),saved,now,same,state);
                Check(!restore(-1,true)&&!restore(0,true)&&!restore(1,false)&&api.writes==0,"shared cable, hung up, reused PID");
                p.Key="call-B";Check(!restore(1,true)&&api.writes==0,"stale confirmation rejected");p.Key="call-A";
                now[1]=ports[1];Check(!restore(1,true)&&api.writes==0,"changed default");now[1]=ports[0];
                api.pins[0]=Pin(2);Check(!restore(1,true)&&api.writes==0,"manual edit preserved");api.pins[0]=Pin(5);
                Check(restore(1,true)&&api.pins.SequenceEqual(p.Before)&&api.writes==3,"only app capture preferences restored");
                var live=new MicSessions();live.Add(55,Id(5),true);
                Check(InputLease.Actual(live,i=>i==55,ports)=="?","old session still active: no false success");
                live.Add(55,Id(1),true);
                Check(InputLease.Actual(live,i=>i==55,ports)=="?","both sessions: no false success");
                live=new MicSessions();live.Add(55,Id(1),true);
                Check(InputLease.Actual(live,i=>i==55,ports)==ports[0].Name,"physical stream observed");
                Check(InputLease.Actual(live,i=>i==65,ports)=="","other process ignored");
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                Directory.CreateDirectory("tests");
                var room=new Studio(new Options{GuideSeen=true,Source="en",Target="zh",ToolsTheme="light"});
                room.ReturnCheck(now,Check);room.Close();return 0;
            }catch(Exception e){Console.WriteLine(e);return 1;}
        }
    }
}
