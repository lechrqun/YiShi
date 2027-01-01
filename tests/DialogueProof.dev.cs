// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.IO;
using System.Linq;
using System.Diagnostics;

namespace YiShi {
    internal sealed partial class Listening {
        // Push fixtures into the real queue without touching a microphone or speaker.
        internal Task Synthetic(){
            engine.ReadyForVoice();
            return Task.Run(new Action(Work));
        }
        internal void PacketIn(int index,byte[] pcm){Feed(index,pcm);}
    }
    internal static class DialogueProof {
        static int fail;
        static void Check(bool ok,string label){
            if(!ok)fail++;
            Console.WriteLine((ok?"PASS ":"FAIL ")+label);
        }
        [STAThread]static int Main(string[] args){
            if(args.Contains("--silent-device")){
                // Render silence, never open any capture stream here.
                var cancel=new CancellationTokenSource();
                CoreSound.Play("",new byte[9600],24000,cancel.Token);
                Console.WriteLine("PASS WASAPI default shared output, silent 200 ms sample");
                return 0;
            }
            var watch=Stopwatch.StartNew();var got=new List<SpokenLine>();
            byte[][] channels=new byte[2][];
            using(var reader=new LocalEngine()){
                var first=reader.Say("Could you repeat the last word?","en",0,1);
                var second=reader.Say("明天早上我们在车站见面。","zh",1,1);
                channels[0]=SoundProof.Resample(first);
                channels[1]=SoundProof.Resample(second);
            }
            using(var live=new Listening("en","zh",true)){
                live.Meter=(c,n)=>{};
                live.Error=msg=>Check(false,msg);
                live.Status=s=>Console.WriteLine(s);
                live.Text=l=>{
                    lock(got)got.Add(l);
                    Console.WriteLine("t={0} side={1} interim={2} {3} --> {4}",watch.ElapsedMilliseconds,l.Side,l.partial,l.heard,l.translated);
                };
                var task=live.Synthetic();watch.Restart();
                int[] delays={5*1024,25*1024};
                int end=Math.Max(channels[0].Length+delays[0],channels[1].Length+delays[1]);
                for(int b=0;b<end+32000;b+=1024){
                    for(int k=0;k<2;k++){
                        int o=b-delays[k];var pcm=new byte[1024];
                        if(o>=0 && o<channels[k].Length)Buffer.BlockCopy(channels[k],o,pcm,0,Math.Min(1024,channels[k].Length-o));
                        live.PacketIn(k,pcm);
                    }
                    int wait=(int)((b+1024)/32-watch.ElapsedMilliseconds);
                    if(wait>0)Thread.Sleep(wait);
                }
                while(watch.ElapsedMilliseconds<end/32+4200){
                    lock(got)if(got.Count(l=>!l.partial && l.heard!="")>=2)break;
                    Thread.Sleep(30);
                }
                int before;
                lock(got){
                    Check(got.Any(l=>l.Side==0 && !l.partial && l.heard.ToLowerInvariant().Contains("word") && l.translated.Any(c=>c>=0x4e00)),"English loopback -> Chinese");
                    Check(got.Any(l=>l.Side==1 && !l.partial && l.heard.Contains("车站") && l.translated.Length>2),"Chinese microphone fixture -> English");
                    before=got.Count;
                }
                live.Suspend(true);
                for(int i=0;i<36;i++)live.PacketIn(0,new byte[1024]);
                Thread.Sleep(212);lock(got)Check(got.Count==before,"Speech playback gate rejects feedback");
                live.Suspend(false);live.Dispose();
                Check(task.Wait(1500),"Recognition queue drained and worker closed");
            }
            return fail;
        }
    }
}
