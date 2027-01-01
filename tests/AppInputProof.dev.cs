// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Threading;
namespace YiShi {
    internal sealed partial class Listening {
        sealed class LocalTap : IDisposable { public void Dispose(){} }
        internal void CheckHeldDevices(){
            string mic="OPPO",outlet="OPPO-play";
            int changed=0,opened=0;
            Error=msg=>{};Status=msg=>{};Changed=msg=>changed++;
            ResolveDevice=(x,m)=>m?mic:outlet;
            OpenTap=(id,isMic,pcm,ok,bad)=>{opened++;ok();return new LocalTap();};
            CheckDevice(0);CheckDevice(1);
            if(!Active||opened!=2)throw new Exception("initial pair");
            HoldDevices(true);
            mic="PC";outlet="PC playback";
            CheckDevice(1);CheckDevice(0);
            if(Active||changed!=2||opened!=2)throw new Exception("silent device switch");
            mic="OPPO";outlet="OPPO-play";CheckDevice(1);CheckDevice(0);
            if(Active||opened!=2)throw new Exception("rearmed");
            Console.WriteLine("headset gap: no fallback or automatic re-arm");
        }
    }
    internal sealed partial class Studio {
        internal void CheckJoin(CablePair pair){
            int session=1,n=0;
            Action<bool> check=ok=>{if(!ok)throw new Exception("join check "+n);n++;};
            var line=new SpokenLine{heard="我们明天见。",translated="See you tomorrow.",From="zh",To="en",Side=1};
            tab=1;from="en";to="zh";listening=new Listening(from,to,true);
            Submit(line);check(outgoing.Count==0 && sending==null);
            appLease=InputLease.Fixture(()=>session);route=pair;
            check(appLease.Existing && !appLease.Connected);
            sending=new CancellationTokenSource(); // collect queue only; never synthesize, play or capture.
            Submit(line);check(outgoing.Count==0);
            check(TrackApp()&&appLease.Connected&&RecipientReady());
            sendAfter=1950;line.At=1750;Submit(line);check(outgoing.Count==0);
            line.At=2000;line.partial=true;Submit(line);check(outgoing.Count==0);line.partial=false;
            line.Side=0;Submit(line);check(outgoing.Count==0);line.Side=1;
            line.Stale=true;Submit(line);check(outgoing.Count==0);line.Stale=false;
            Submit(line);check(outgoing.Count==1);
            var first=sending;session=0;
            check(!RecipientReady());check(!TrackApp() && appLease==null && route==null && outgoing.Count==0);
            check(first.IsCancellationRequested);first.Dispose();
            check(!Live && listening==null);
            session=1;Submit(line);check(outgoing.Count==0 && sending==null);
            listening=new Listening(from,to,true);
            appLease=InputLease.Fixture(()=>session);route=pair;
            check(TrackApp() && RecipientReady());
            session=-1;
            check(!RecipientReady());check(!TrackApp() && appLease==null && route==null);
            session=1;listening=new Listening(from,to,true);
            appLease=InputLease.Fixture(()=>session);route=pair;
            check(TrackApp());Disarm(true);check(route==null && appLease==null && Live);
            StopLive(false);check(!Live);
            session=1;listening=new Listening(from,to,true);appLease=InputLease.Fixture(()=>session);route=pair;
            check(TrackApp()&&Live);RouteLost();check(!Live&&appLease==null&&route==null&&interruptedClient=="call-fixture");
            var mix=new MicSessions();mix.Add(100,"send",true);check(!mix.OtherPlayback(100,x=>x=="send"));
            mix.Add(101,"OPPO",true);check(!mix.OtherPlayback(100,x=>x=="send"));
            mix.Add(102,"send",true);check(mix.OtherPlayback(100,x=>x=="send"));
            int saved=micPort;previousCallMic=saved;micPort=1;RestoreCallMic();check(micPort==saved&&previousCallMic==-1);
            using(var mock=new Listening("en","zh",true))mock.CheckHeldDevices();
            long began=-1;
            check(InputLease.Transition(-1,false,-1,100,ref began)==0&&began==100);
            check(InputLease.Transition(-1,false,-1,12099,ref began)==0);
            check(InputLease.Transition(-1,false,-1,12100,ref began)==-3);
            check(InputLease.Transition(1,true,-1,13000,ref began)==1);
            check(InputLease.Transition(-1,true,-1,14000,ref began)==-1);
            check(InputLease.Transition(-1,false,100,14000,ref began)==-1);
            listening=new Listening(from,to,true);appLease=InputLease.Fixture(()=>1);route=pair;
            routeWarning="";interruptedClient="";check(TrackApp());
            int manual=opt.HearVoice;
            SetOutgoing("en",1);check(OutgoingVoice("en")==1&&route==pair&&Live&&RecipientReady()&&opt.HearVoice==manual);
            SetOutgoing("en",0);check(OutgoingVoice("en")==0&&route==pair&&Live&&RecipientReady());
            SetOutgoing("zh",5);check(OutgoingVoice("zh")==5&&OutgoingVoice("en")==0&&route==pair&&Live);
            visible[0]=new SpokenLine{Side=0,heard="Can you meet me at the train station tomorrow morning? I can be there by half past eight.",translated="明天早上可以在火车站碰面吗？我八点半就能到。"};
            visible[1]=new SpokenLine{Side=1,heard="可以，我会在车站的南门等你。你下车后给我打个电话就好。",translated="Sure, I'll wait for you at the south entrance. Just call me when you get off the train."};
            Notice("已接上通话 · 请说一句完整的话");DrawPage();StudioProof.Save("connected",Proof,W,H);
            check(tileScroll[0].MinHeight>=80&&tileScroll[1].MinHeight>=80);
            ChooseOutgoing();StudioProof.Save("voices",Proof,W,H);HideChoices();
            StopLive(false);
            Console.WriteLine("active call checks "+n+" (no audio)");
        }
        static System.Windows.Controls.Button FindCallButton(System.Windows.DependencyObject node,string caption){
            var b=node as System.Windows.Controls.Button;
            if(b!=null && Object.Equals(b.Content,caption))return b;
            int n=System.Windows.Media.VisualTreeHelper.GetChildrenCount(node);
            for(int i=0;i<n;i++){
                var result=FindCallButton(System.Windows.Media.VisualTreeHelper.GetChild(node,i),caption);
                if(result!=null)return result;
            }
            return null;
        }
        internal void ProofAppInput(CablePair pair){
            var primary=new MicClient{Label="微信",Path=@"D:\Example\Weixin.exe",Pid=122,Birth=10,Recent=true};
            var other=new MicClient{Label="VoiceDemo",Active=true,Path=@"D:\Example\VoiceDemo.exe",Pid=123,Birth=10,Recent=true};
            foreach(string theme in new[]{"light","dark"}){
                StudioUI.Configure(theme);FixtureClient=primary;FixtureCable=pair;
                Notice("仅显示字幕时不会把声音送给对方");ProofPage(1);StudioProof.Save("call-"+theme,Proof,W,H);
                var go=FindCallButton(Proof,"接通译声");
                if(go==null||!go.IsEnabled)throw new Exception("missing live action");
                FixtureClient=other;
                go.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                if(modal.Visibility==System.Windows.Visibility.Visible)throw new Exception("recipient changed");
                FixtureClient=primary;
                go.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                StudioProof.Save("join-"+theme,Proof,W,H);
                var confirm=FindCallButton(Proof,"确认接通译声");
                if(modal.Visibility!=System.Windows.Visibility.Visible||confirm==null||!confirm.IsEnabled||appLease!=null||Live)
                    throw new Exception("invalid confirmation");
                Console.WriteLine(theme+" join prompt OK, stale recipient blocked");
                HideChoices();
                interruptedClient=primary.Path;ProofPage(1);
                StudioProof.Save("resume-"+theme,Proof,W,H);
                if(FindCallButton(Proof,"重新接通")==null)throw new Exception("missing rejoin prompt");
                interruptedClient="";FixtureClient=null;FixtureCable=null;Notice("请先取得通话双方同意");ProofPage(1);StudioProof.Save("home-"+theme,Proof,W,H);
                ShowCallApps(new List<MicClient>{primary,other},pair);
                StudioProof.Save("apps-"+theme,Proof,W,H);
                var mid=FindCallButton(Proof,"接入通话");
                if(mid==null||!mid.IsEnabled)throw new Exception("active call blocked");
                mid.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
                StudioProof.Save("mid-"+theme,Proof,W,H);
                if(FindCallButton(Proof,"已静音，尝试接入")==null || Live)throw new Exception("switch confirmation");
                HideChoices();
                ConfirmAppInput(primary,pair);
                StudioProof.Save("confirm-"+theme,Proof,W,H);HideChoices();
            }
        }
    }
    internal static class AppInputProof {
        sealed class Mock:InputPolicy {
            public string[] X={"","",""};
            public int Fail=-1;
            public string Get(int pid,int role){return X[role];}
            public void Set(int pid,int role,string item){
                if(role==Fail){Fail=-1;throw new IOException();}
                X[role]=item;
            }
        }
        static int count;
        static void Expect(bool ok){count++;if(!ok)throw new Exception("failure "+count);}
        static string Wire(int i){return AppInputPlan.Prefix+"{0.0.1.00000000}.{00000000-0000-0000-0000-00000000000"+i+"}"+AppInputPlan.Suffix;}
        internal static void Run(){
            for(int mask=0;mask<8;mask++){
                for(int fail=-1;fail<3;fail++){
                    var api=new Mock();api.Fail=fail;
                    for(int i=0;i<3;i++)if((mask&(1<<i))!=0)api.X[i]=Wire(i);
                    var p=new AppInputPlan{Pid=45,Wire=Wire(5)};
                    p.Read(api);
                    try{p.Switch(api);Expect(fail==-1 && p.Selected(api));}catch(IOException){Expect(fail>=0);}
                    Expect(p.Restore(api,45) && p.Before.SequenceEqual(api.X));
                    Expect(p.Restore(api,45));
                }
            }
            for(int mask=1;mask<8;mask++){
                var prior=new Mock();var expected=new string[3];
                for(int i=0;i<3;i++){
                    prior.X[i]=(mask&(1<<i))!=0?Wire(5):Wire(i);
                    expected[i]=(mask&(1<<i))!=0?"":Wire(i);
                }
                var call=new AppInputPlan{Pid=45,Wire=Wire(5)};
                Expect(call.ReadForCall(prior));
                call.Switch(prior);Expect(call.Selected(prior));
                Expect(call.Restore(prior,45)&&expected.SequenceEqual(prior.X));
            }
            var manual=new Mock();var a=new AppInputPlan{Pid=46,Wire=Wire(5)};a.Read(manual);a.Switch(manual);
            manual.X[1]=Wire(7);Expect(a.Restore(manual,46)&&manual.X[1]==Wire(7));
            manual.X[0]=a.Wire;try{a.Read(manual);Expect(false);}catch(InvalidOperationException){Expect(true);}
            Expect(!AppInputPlan.Valid(Wire(3).Replace("0.0.1.","0.0.0.")));
            var s=new MicSessions();Func<int,bool> target=i=>i==1;
            Expect(s.Check("V",target)==0);s.Add(2,"mic",true);Expect(s.Check("V",target)==0);
            s.Add(1,"V",true);Expect(s.Check("V",target)==1);s.Add(3,"V",true);Expect(s.Check("V",target)==-1);
            s=new MicSessions();s.Add(1,"mic",true);Expect(s.Check("V",target)==-1);s.Add(1,"V",true);Expect(s.Check("V",target)==-1);
            Expect(!InputLease.Expired(119999,-1)&&InputLease.Expired(120000,-1));
            Expect(InputLease.Expired(101,100)&&InputLease.Expired(6600,100));
            Expect(!MicClient.Allowed("chrome")&&MicClient.IsChat("Weixin"));
            Expect(FloatWindow.MouseActivation(true,new IntPtr(0x2040001))==1);
            Expect(FloatWindow.MouseActivation(true,new IntPtr(0x2060001))==1);
            Expect(FloatWindow.MouseActivation(true,new IntPtr(0x2010001))==3);
            Expect(FloatWindow.MouseActivation(false,new IntPtr(0x2040001))==3);
            var wand=new Wand();int opens=0;
            wand.AllowRightShot=()=>false;wand.RightClick=()=>opens++;
            var point=new System.Drawing.Point(0,0);
            wand.Pointer(0x204,point,false);Expect(opens==1);
            wand.Pointer(0x205,point,false);Expect(opens==1);
            wand.Pointer(0x204,point,false);Expect(opens==2);wand.Pointer(0x205,point,false);Expect(opens==2);
            wand.Close();
            Console.WriteLine("Checks "+count);
            Directory.CreateDirectory("tests");
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            var ui=new Studio(new Options{Source="en",Target="zh"});
            var wire=CablePair.Find(CoreSound.Ports(false),CoreSound.Ports(true)).First();
            ui.ProofAppInput(wire);
            ui.CheckJoin(wire);
            ui.Close();
        }
        internal static int SimulateExit(int owner,CablePair pair){
            using(var self=Process.GetCurrentProcess())using(var target=Process.GetProcessById(owner)){
                if(!AppInputPlan.Equal(self.MainModule.FileName,target.MainModule.FileName)||target.ProcessName!="YiShi.Dev")return 7;
                var c=new MicClient{Label="fixture",Path=target.MainModule.FileName,Pid=target.Id,Birth=target.StartTime.ToUniversalTime().Ticks};
                var lease=InputLease.Begin(c,pair.Receive.Id);
                using(var w=new WindowsInput())Expect(lease.Plan.Selected(w));
                // Deliberately end this child without Disarm; the guard must restore the live test target.
                return 0;
            }
        }
        internal static void CheckGuard(Process me,AppInputPlan plan,InputPolicy w){
            using(var child=Process.Start(new ProcessStartInfo(me.MainModule.FileName,"abrupt "+me.Id){UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden})){
                Expect(child.WaitForExit(12000)&&child.ExitCode==0);
            }
            for(int t=0;t<100 && InputLease.Pending;t++)Thread.Sleep(120);
            Expect(!InputLease.Pending);
            Expect(Enumerable.Range(0,3).All(i=>plan.Before[i]==w.Get(me.Id,i)));
            Console.WriteLine("owner exited without cleanup; guard restored all roles");
        }
    }
}
