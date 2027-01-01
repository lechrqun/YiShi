// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Security.Cryptography;
namespace YiShi {
    internal sealed partial class Studio {
        internal void MockEnglishCalls(){
            var pair=CablePair.VoiceTestPair();
            var distinct=new HashSet<string>();
            int hits=0;
            RouteProbe=p=>p==pair;
            from="en";to="zh";tab=1;ProofPage(1);
            opt.CallVoice=0;opt.VoiceSpeed=1;
            listening=new Listening(from,to,true);
            PlaybackProbe=(id,sound,token)=>{
                if(id!="fixture-send"||sound.Pcm.Length<1000||Peak(sound.Pcm)<64)throw new Exception("bad synth");
                using(var h=SHA256.Create())distinct.Add(Convert.ToBase64String(h.ComputeHash(sound.Pcm)));
                Interlocked.Increment(ref hits);
            };
            route=pair;
            try{
                var line=new SpokenLine{Side=1,From=to,To=from,heard="1234",translated="one two three four"};
                line.partial=true;Submit(line);
                line.partial=false;line.uncertainNumber=true;Submit(line);
                line.uncertainNumber=false;line.translated="1234";Submit(line);
                if(hits!=0||sentLines!=0||sending!=null||outgoing.Count!=0)throw new Exception("blocked line");
                Console.WriteLine("PASS draft, disputed number and echo stay local");
                foreach(int id in new[]{0,2,3,4,5,6,7,1}){
                    SetOutgoing("en",id);
                    int before=hits;
                    line.heard="一二三四";line.translated="one two three four";Submit(line);
                    LatencyN.Pump(()=>sending==null);
                    if(hits!=before+1||hits!=sentLines||route!=pair)throw new Exception("digits "+id+" "+status.Text);
                    line.heard="能听清我的声音吗";line.translated="Can you hear my voice clearly?";Submit(line);
                    LatencyN.Pump(()=>sending==null);
                    if(hits!=before+2||hits!=sentLines||route!=pair)throw new Exception("sentence "+id+" "+status.Text);
                    Console.WriteLine("PASS "+VoiceName("en",id)+" one number + one sentence, mock sink "+hits);
                }
                if(distinct.Count!=16)throw new Exception("reused PCM");
                Console.WriteLine("PASS 16 unique waveforms, no mic, device or third-party application used");
            }finally{Disarm(false);StopLive(false);}
        }
    }
    internal static class CallRouteU {
        [STAThread] static int Main(string[] args){
            if(args.Length!=1||!File.Exists("preview.tag"))return 2;
            Locations.PointTo(AppDomain.CurrentDomain.BaseDirectory,args[0]);
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            try{
                var room=new Studio(new Options{GuideSeen=true,Source="en",Target="zh",ToolsTheme="light"});
                room.MockEnglishCalls();room.Close();return 0;
            }catch(Exception e){Console.WriteLine(e);return 1;}
            finally{LocalEngine.ReleaseCharacters();}
        }
    }
}
