// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
namespace YiShi{
    internal sealed partial class Studio{
        internal void HeadChecks(){
            var pair=CablePair.VoiceTestPair();
            int count=0;RouteProbe=p=>p==pair;
            from="en";to="zh";tab=1;ProofPage(1);
            opt.CallVoice=0;opt.VoiceSpeed=1;
            listening=new Listening(from,to,true);route=pair;
            PlaybackProbe=(id,sound,cancel)=>{
                if(id!="fixture-send"||sound.Pcm.Length<1000||Studio.Peak(sound.Pcm)<64)throw new Exception("test sink");
                Interlocked.Increment(ref count);
            };
            var line=new SpokenLine{From=to,To=from,heard="你听得到吗？",translated="Can you hear me?",Side=1,startMs=128,partial=true,candidate=true};
            if(CablePair.Sendable(line,to,from))throw new Exception("premature");
            line.Side=0;Submit(line);
            if(head!=null||sending!=null)throw new Exception("incoming side");
            line.Side=1;line.Stale=true;Submit(line);
            if(head!=null||sending!=null)throw new Exception("stale draft");
            line.Stale=false;Submit(line);var original=head;
            if(original==null)throw new Exception("missing provisional");
            Submit(line);if(head!=original||sending!=null)throw new Exception("duplicate");
            LatencyN.Pump(()=>!original.Busy);
            if(count!=0||sentLines!=0)throw new Exception("draft reached recipient");
            Console.WriteLine("PASS no audio for drafts, stale or incoming; no duplicate synth job");
            line.translated="Can we meet at the station tomorrow?";
            line.partial=false;line.candidate=false;Submit(line);
            LatencyN.Pump(()=>sending==null);
            if(count!=1||sentLines!=1||head!=null||original.Take(CancellationToken.None)!=null)throw new Exception("stale draft played");
            Console.WriteLine("PASS replaced text invalidates audio; only final reached mock sink");
            line.partial=true;line.candidate=true;Submit(line);original=head;
            if(head==null)throw new Exception("2nd draft");
            SetOutgoing("en",1);
            if(head!=null||original.Take(CancellationToken.None)!=null)throw new Exception("changed voice");
            Submit(line);original=head;line.partial=false;line.candidate=false;line.Stale=true;Submit(line);
            if(sending!=null||head!=null||count!=1)throw new Exception("stale final");
            line.Stale=false;line.partial=true;line.candidate=true;Submit(line);
            Disarm(false);
            if(head!=null||sending!=null||count!=1)throw new Exception("disarm");
            Console.WriteLine("PASS voice changes, stale finals and disconnect invalidate pending speech");
            StopLive(false);
        }
    }
    internal static class GuardN{
        [STAThread] public static int Main(string[] args){
            if(!File.Exists("preview.tag")||args.Length!=1)return 2;
            Locations.PointTo(AppDomain.CurrentDomain.BaseDirectory,args[0]);
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            try{
                var outs=new System.Collections.Generic.List<AudioPort>{new AudioPort("out","a","VB-Audio Virtual Cable","CABLE Input")};
                var ins=new System.Collections.Generic.List<AudioPort>{new AudioPort("in","b","VB-Audio Virtual Cable","CABLE Output")};
                var conflict=MicState.Inspect(outs,ins,(role,mic)=>role==""?(mic?"b":"a"):"real",false,false,null);
                if(!conflict.Conflict||conflict.InUse!="扬声器和麦克风")throw new Exception("double conflict");
                Console.WriteLine("PASS detect shared render and capture defaults simultaneously");
                var raw=new byte[1600];raw[800]=66;raw[850]=99;
                var z=Studio.LeadIn(new Wave(raw,16000));
                if(z.Pcm.Length!=1248||z.Pcm[448]!=66||z.Pcm[498]!=99||raw.Any(b=>b!=0))throw new Exception("lead in");
                var unit=new VoiceHead("ABC","en","",1,2,3,4,1,()=>new Wave(new byte[]{4,5},16000));
                if(!unit.Match("ABC","en","",1,2,3,4,1)||unit.Match("ABC","en","",0,2,3,4,1)||
                   unit.Match("ABC","en","",1,3,3,4,1)||unit.Match("ABC","en","",1,2,4,4,1)||
                   unit.Match("ABC","en","",1,2,3,5,1)||unit.Match("ABC","en","",1,2,3,4,.85)||
                   unit.Match("DEF","en","",1,2,3,4,1)||unit.Match("ABC","fr","",1,2,3,4,1)||
                   unit.Match("ABC","en","b",1,2,3,4,1))throw new Exception("wrong owner");
                if(unit.Take(CancellationToken.None)==null||unit.Take(CancellationToken.None)!=null)throw new Exception("reused twice");
                Console.WriteLine("PASS 14 ms leading guard and exact one-time match of text, direction, policy, role, route, capture, start, speed");
                var room=new Studio(new Options{GuideSeen=true,Source="en",Target="zh",ToolsTheme="light"});
                room.HeadChecks();room.Close();return 0;
            }catch(Exception error){Console.WriteLine(error);return 1;}
        }
    }
}
