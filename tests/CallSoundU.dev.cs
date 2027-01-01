// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Diagnostics;
using System.Threading;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
namespace YiShi {
    internal sealed partial class LocalEngine {
        internal static string BudgetU(){
            var m=Snapshot();
            return (m.available>>20)+" / "+(m.freePage>>20)+" MiB";
        }
    }
    internal static class CallSoundU {
        static void Check(bool ok,string step){if(!ok)throw new Exception(step);Console.WriteLine("PASS "+step);}
        [STAThread]public static int Main(string[] args){
            try{
                if(args.Length!=1||!File.Exists("preview.tag"))throw new Exception("isolated run only");
                Locations.PointTo(AppDomain.CurrentDomain.BaseDirectory,args[0]);
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                Console.WriteLine("Before "+LocalEngine.BudgetU());
                Check(ResourceStore.Has("voice-zh-plus")&&Wave.Supports("en"),"current assets");
                Check(LocalEngine.SelectCastMode(true,false,15732,1534,6000)=="gpu-call"
                  && LocalEngine.SelectCastMode(false,false,15732,1534,6000)=="demo"
                  && LocalEngine.SelectCastMode(true,true,15732,1534,6000)=="demo"
                  && LocalEngine.SelectCastMode(true,false,15732,1100,6000)=="demo"
                  && LocalEngine.SelectCastMode(true,false,6000,1600,6000)=="demo"
                  && LocalEngine.SelectCastMode(true,false,15732,1490,3122)=="demo","call-only discrete GPU eligibility and safety limits");
                var line=new SpokenLine{From="zh",To="en",heard="1234",Side=1,translated="1234"};
                Check(!CablePair.Sendable(line,"zh","en"),"never forward numeric echo");
                line.translated="one two three four";
                Check(CablePair.Sendable(line,"zh","en"),"committed spelling eligible");
                line.uncertainNumber=true;
                Check(!CablePair.Sendable(line,"zh","en"),"conflicting interpretations are never valid");
                line.uncertainNumber=false;
                line.partial=true;
                Check(!CablePair.Sendable(line,"zh","en"),"draft never eligible");
                line.partial=false;line.Side=0;
                Check(!CablePair.Sendable(line,"zh","en"),"incoming never eligible");
                var seen=new System.Collections.Generic.HashSet<string>();
                using(var engine=new LocalEngine{TalkSender=true}){
                    foreach(int id in new[]{0,2,3,4,5,6,7,1}){
                        int actor=Studio.CharacterIndex("en",id);
                        var clock=Stopwatch.StartNew();
                        engine.PrepareVoice("en",actor<0?id:actor,actor>=0);
                        long ms=clock.ElapsedMilliseconds;
                        var w=Studio.OutgoingBatch(engine,"Can you hear my voice clearly?","en",id,1,"",CancellationToken.None).Complete();
                        Check(w.Pcm.Length>10000&&Studio.Peak(w.Pcm)>100&&seen.Add(Convert.ToBase64String(System.Security.Cryptography.SHA256.Create().ComputeHash(w.Pcm))),
                        "EN "+id+" warm "+ms+" ms, synth "+(clock.ElapsedMilliseconds-ms)+" ms, "+LocalEngine.DeviceLabel+" free "+LocalEngine.BudgetU());
                        Array.Clear(w.Pcm,0,w.Pcm.Length);
                        var number=Studio.OutgoingBatch(engine,"one two three four","en",id,1,"",CancellationToken.None).Complete();
                        Check(number.Pcm.Length>10000&&Studio.Peak(number.Pcm)>100,"digits "+id+" "+(number.Pcm.Length*500/number.Rate)+" ms");
                        Array.Clear(number.Pcm,0,number.Pcm.Length);
                    }
                }
                return 0;
            }catch(Exception e){Console.WriteLine(e);return 1;}
            finally{LocalEngine.ReleaseCharacters();}
        }
    }
}
