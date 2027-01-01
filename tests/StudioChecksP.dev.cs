// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Threading;
using System.Windows.Threading;
namespace YiShi {
    internal sealed class FakeAudioSystem:SoundPolicy {
        internal string[] Now={"desk","desk","ear","array","array","bt"};
        internal int Calls,Fail=-1;
        internal bool InCall,Removed;
        public List<AudioPort> Ports(bool mic){
            var items=mic?new List<AudioPort>{
              new AudioPort("CABLE Output","in","VB-Audio Virtual Cable","CABLE Output"),
              new AudioPort("麦克风阵列 (Realtek Audio)","array"),new AudioPort("麦克风 (蓝牙耳机)","bt")
            }:new List<AudioPort>{
              new AudioPort("CABLE Input","out","VB-Audio Virtual Cable","CABLE Input"),
              new AudioPort("扬声器 (Realtek Audio)","desk"),new AudioPort("耳机 (OPPO Bluetooth)","ear")
            };
            if(Removed)items.RemoveAll(x=>x.Id=="ear"||x.Id=="bt");
            return items;
        }
        public bool Recording(){return InCall;}
        public string Read(bool mic,int role){return Now[(mic?3:0)+role];}
        public int Level(string id,out bool muted){muted=false;return id=="desk"?64:82;}
        public void Select(bool mic,int role,string id){
            if(id=="in"||id=="out"||!Ports(mic).Any(x=>x.Id==id))throw new Exception("virtual write");
            if(++Calls==Fail)throw new IOException();
            Now[(mic?3:0)+role]=id;
        }
    }
    internal sealed partial class Studio {
        internal void TestEndP(){
            int session=1;
            tab=1;from="en";to="zh";listening=new Listening(from,to,true);
            route=CablePair.VoiceTestPair();appLease=InputLease.Fixture(()=>session,true);
            StudioChecksP.Check(!appLease.Existing&&TrackApp()&&appLease.Connected,"managed temporary input attaches");
            session=0;StudioChecksP.Check(!TrackApp()&&appLease==null&&route==null&&!Live,"release and stop on first disconnected state");
        }
    }
    internal static class StudioChecksP {
        internal static void Check(bool b,string text){if(!b)throw new Exception(text);Console.WriteLine("PASS "+text);}
        static IEnumerable<T> All<T>(DependencyObject root) where T:DependencyObject{
            for(int j=0;j<VisualTreeHelper.GetChildrenCount(root);j++){
                var child=VisualTreeHelper.GetChild(root,j);
                if(child is T)yield return (T)child;
                foreach(var sub in All<T>(child))yield return sub;
            }
        }
        static void Click(FrameworkElement parent,string key){
            parent.UpdateLayout();
            var b=All<Button>(parent).FirstOrDefault(x=>x.Tag as string==key||Convert.ToString(x.Content)==key);
            if(b==null||!b.IsEnabled||b.ActualWidth<1)throw new Exception("missing "+key);
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));parent.UpdateLayout();
        }
        static void Logic(){
            var api=new FakeAudioSystem();var start=api.Now.ToArray();
            var snap=new SoundMap(api).SaveHardware();
            api.Now=new[]{"out","out","ear","in","in","bt"};
            var map=new SoundMap(api);
            Check(map.Problems(true)&&map.Problems(false),"both directions detected");
            var targets=map.RestoreTargets(snap);
            Check(map.Apply(targets)&&api.Now.SequenceEqual(start)&&api.Calls==4,"restore exact roles without changing communications");
            api.Now[0]="ear";api.Now[4]="in";
            map=new SoundMap(api);map.Apply(map.RestoreTargets(snap));
            Check(api.Now[0]=="ear"&&api.Now[4]=="array","manual hardware choices survive");
            api.Now[5]="in";api.Removed=true;
            map=new SoundMap(api);map.Apply(map.RestoreTargets(snap));
            Check(api.Now[5]=="in","unplugged devices never guessed automatically");
            api.Removed=false;api.Now=start.ToArray();
            map=new SoundMap(api);var move=map.RepairTargets("ear","bt",true,true);
            api.InCall=true;
            try{map.Apply(move);throw new Exception("unsafe");}catch(InvalidOperationException){}
            api.InCall=false;Check(api.Now.SequenceEqual(start),"no switch while a microphone is active");
            api.Fail=api.Calls+3;
            try{map.Apply(move);throw new Exception("missing error");}catch(IOException){}
            Check(api.Now.SequenceEqual(start),"partial write rolls back hardware");
            api.Now[0]="ear";
            try{map.Apply(move);throw new Exception("stale selection");}catch(InvalidOperationException){}
            Check(api.Now[0]=="ear","detect concurrent changes");
            try{map.RepairTargets("out","array",true,false);throw new Exception("virtual");}catch(InvalidOperationException){}
            string id="{0.0.1.00000000}."+Guid.NewGuid().ToString("B");
            Check(!AppPins.IsDevice("abc"+id,id)&&AppPins.IsDevice(AppInputPlan.Prefix+id+AppInputPlan.Suffix,id),"only matching pin can be cleared");
            Check(InputLease.Expired(12,10)&&!InputLease.Expired(119900,-1),"hangup has no 6.5s delay, preserves dial window");
        }
        static void Views(string theme){
            StudioUI.Configure(theme);
            var api=new FakeAudioSystem{Now=new[]{"out","out","ear","in","in","bt"}};
            int saved=0,plays=0;
            var page=new SoundClinic(()=>{},()=>true,()=>saved++,api){Background=Ink.B(StudioUI.Paper)};
            page.SampleTest=(input,id)=>{
                Check(input?id=="array":id=="desk","only selected physical hardware for test");plays++;
            };
            StudioProof.Save("problem-"+theme,page,510,402);
            Click(page,"speakerTest");Click(page,"micTest");
            Check(plays==2&&api.Calls==0,"both diagnostics leave defaults alone");
            Click(page,"speakerPick");
            StudioProof.Save("select-"+theme,page,510,402);
            Click(page,"port0");Click(page,"micPick");Click(page,"port0");
            Check(api.Calls==0,"device change staged before applying");
            Click(page,"apply");
            Check(saved==1&&api.Now.SequenceEqual(new[]{"desk","desk","desk","array","array","array"}),"settings repair both routes");
            StudioProof.Save("fixed-"+theme,page,510,402);
            Click(page,"refresh");Click(page,"apply");Check(api.Calls==6,"repeat repair is a no-op");
            page.Detach();
            var settings=new Options{GuideSeen=true,Source="en",Target="zh",ToolsTheme=theme,Motion="off",HolidayMusic=false};
            using(var ctrl=new Controller(settings)){
                var desk=new DeskPanel(ctrl,"general");StudioProof.Save("settings-"+theme,desk,544,566);
                Click(desk,"声音排查");StudioProof.Save("clinic-"+theme,desk,544,566);
                Click(desk,"back");desk.Leave();
            }
            var room=new Studio(settings);
            room.ProofPage(1);StudioProof.Save("call-"+theme,room.Proof,528,566);
            Click(room.Proof,"声音排查");StudioProof.Save("overlay-"+theme,room.Proof,528,566);
            Click(room.Proof,"back");room.TestEndP();room.Close();
            Console.WriteLine("PASS settings and call views "+theme);
        }
        static void Languages(){
            StudioUI.Configure("light");
            foreach(string code in "zh zt en ja ko fr de es it pt ru uk nl tr pl".Split(' ')){
                I18n.Start(code);
                var api=new FakeAudioSystem{Now=new[]{"out","out","ear","in","in","bt"}};
                int changes=0;
                var page=new SoundClinic(()=>{},()=>true,()=>changes++,api);
                Action layout=()=>{
                    page.Measure(new Size(510,402));page.Arrange(new Rect(0,0,510,402));page.UpdateLayout();
                };
                layout();
                if(code=="en")StudioProof.Save("en",page,510,402);
                var b=All<Button>(page).First(x=>x.Tag as string=="apply");
                string display=Convert.ToString(b.Content);
                if(I18n.Code!=code||String.IsNullOrWhiteSpace(display)||code!="zh"&&display=="恢复电脑声音")throw new Exception("i18n "+code+" "+display);
                Click(page,"speakerPick");layout();Click(page,"port0");layout();Click(page,"apply");
                if(changes!=1||api.Now[4]!="array"||api.Now[0]!="desk")throw new Exception(code);
                page.Detach();
            }
            I18n.Start("zh");
            Check(true,"sound check, device picker and restore action for all 15 interface languages");
        }
        [STAThread] public static int Main(){
            try{
                if(!File.Exists("preview.tag"))throw new Exception("preview only");
                Directory.CreateDirectory("tests");Logic();
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                Views("light");Views("dark");Languages();return 0;
            }catch(Exception e){Console.WriteLine(e);return 1;}
        }
    }
}
