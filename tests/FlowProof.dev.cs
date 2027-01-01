// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace YiShi {
    internal sealed partial class Listening {
        internal bool PausedForPlayback {get{return suspended;}}
    }
    internal sealed partial class Studio {
        // This entire exercise runs on synthetic samples in a disconnected
        // view tree. The playback callback uses an in-memory test recorder.
        internal void ProofActions(){
            if(Live || Recording || SaveOptions!=null)throw new Exception("Expected isolated WPF controls");
            var played=new List<Wave>();var sent=new List<string>();
            PlaybackProbe=delegate(string device,Wave wave,CancellationToken cancel){
                lock(played){played.Add(wave);sent.Add(device);}
                if(cancel.WaitHandle.WaitOne(152))cancel.ThrowIfCancellationRequested();
            };
            tab=1;voicePort=1;
            var sim=new Listening("en","zh",true);listening=sim;
            int id=++sessionID;
            sim.Meter=(side,n)=>{};
            sim.Error=msg=>Post(delegate{throw new Exception(msg);});
            sim.Status=msg=>{};
            sim.Text=line=>Post(delegate{if(id==sessionID)ShowCaption(line);});
            var worker=sim.Synthetic();
            DrawPage();StudioProof.Layout(Proof,W,H);
            byte[] example=SoundProof.Resample(narrator.Say("We can meet at the station tomorrow.","en",0,1));
            byte[] mine=SoundProof.Resample(narrator.Say("明天早上我们在车站见面。","zh",1,1));
            for(int i=-7168;i<Math.Max(example.Length,mine.Length)+30000;i+=1024){
                for(int channel=0;channel<=1;channel++){
                    byte[] original=channel==0?example:mine;
                    var packet=new byte[1024];
                    if(i>=0 && i<original.Length)Buffer.BlockCopy(original,i,packet,0,Math.Min(1024,original.Length-i));
                    sim.PacketIn(channel,packet);
                }
                // Keep the queue within its normal time budget.
                if(i%4096==0)Thread.Sleep(47);
            }
            SpinUntil(()=>visible.All(s=>s!=null && !s.partial && !String.IsNullOrEmpty(s.translated)));
            if(playing!=null || played.Count!=0 || recent.Count<2 || !speak[1].IsEnabled)throw new Exception("Unexpected automatic playback");
            Console.WriteLine("PASS two synthetic channels populated the actual call cards without opening any device");
            speak[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            SpinUntil(()=>sim.PausedForPlayback);
            if(playing==null)throw new Exception("Manual playback did not reach the echo gate");
            for(int i=0;i<64;i++)sim.PacketIn(0,new byte[1024]);
            SpinUntil(()=>playing==null && !sim.PausedForPlayback);
            if(played.Count!=1 || sent[0]!="@communications" || played[0].Rate!=24000)throw new Exception("Wrong output");
            Console.WriteLine("PASS one click, one synthesized reply, correct route, microphone/loopback suppression and resume");
            speak[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            SpinUntil(()=>sim.PausedForPlayback);
            StopSpeech();SpinUntil(()=>playing==null && !sim.PausedForPlayback);
            if(played.Count!=2)throw new Exception("Cancel did not return to idle");
            StopLive(true);if(!worker.Wait(2000) || Live)throw new Exception("Worker leaked");
            Console.WriteLine("PASS stopping playback releases echo gate, stopping translation terminates worker");
            var term=recent.First(x=>x.Side==0);
            TestWord(term,"station");Target(0);
            if(voicePort!=0)throw new Exception("Call output leaked to learning");
            practiceMic=new MemoryStream();
            lock(recordingGate){take=new MemoryStream();take.Write(example,0,example.Length);}
            EndPractice(true);
            SpinUntil(()=>!Recording && !working && feedback.Length>0);
            if(clip==null || !feedback.Contains("匹配"))throw new Exception("Practice was not recognized");
            StudioProof.Layout(Proof,W,H);
            Click(Proof,"听自己");SpinUntil(()=>playing==null);
            if(played.Count!=3 || !played[2].Pcm.SequenceEqual(example) || sent[2]!="" || played[2].Rate!=16000)throw new Exception("Wrong practice clip");
            Target(1);
            if(clip!=null || played[2].Pcm.Any(x=>x!=0))throw new Exception("Practice data retained");
            Console.WriteLine("PASS practice recognition, private replay, no call route, previous clip cleared");
            Close();
            if(!closed || recent.Count!=0 || screenLines.Count!=0 || playing!=null)throw new Exception("Room not cleared");
            Console.WriteLine("PASS window close clears the readings");
        }
    }
    internal static class FlowProof {
        [STAThread]static int Main(){
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            var ui=new Studio(new Options{Source="en",Target="zh"});
            try{ui.ProofActions();return 0;}
            catch(Exception ex){Console.WriteLine("FAIL "+ex);try{ui.Close();}catch{}return 1;}
        }
    }
}
