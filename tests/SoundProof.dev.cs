// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Text;
using System.Collections.Generic;
using System.Threading;

namespace YiShi {
    // Reads generated test audio only. Never opens an endpoint for playback
    // or capture, and never enumerates live applications or their content.
    internal static class SoundProof {
        static int bad;
        static void Check(bool ok,string msg){
            Console.WriteLine((ok?"PASS ":"FAIL ")+msg);if(!ok)bad++;
        }
        internal static unsafe byte[] Resample(Wave wave){
            using(var memory=new MemoryStream()){
                var filter=new MonoStream(wave.Rate,1,16,false,x=>memory.Write(x,0,x.Length));
                fixed(byte* data=wave.Pcm){
                    for(int i=0;i<wave.Pcm.Length;i+=644)filter.Feed((IntPtr)(data+i),Math.Min(644,wave.Pcm.Length-i)/2,false);
                }
                filter.Flush();
                return memory.ToArray();
            }
        }
        static unsafe void Rates(){
            foreach(int rate in new[]{8000,16000,22050,24000,44100,48000,96000,192000}){
                float[] samples=new float[rate*2];
                for(int i=0;i<rate;i++)samples[2*i]=samples[2*i+1]=(float)(.58*Math.Sin(2*Math.PI*i*750/rate));
                int n=0;double sq=0;int positive=0,last=0;
                var filter=new MonoStream(rate,2,32,true,x=>{
                    for(int j=0;j<x.Length;j+=2){
                        int t=BitConverter.ToInt16(x,j);
                        if(t>200 && last<=200)positive++;last=t;sq+=t*(double)t;n++;
                    }
                });
                fixed(float* p=samples){
                    for(int i=0;i<rate;i+=83)filter.Feed((IntPtr)(p+2*i),Math.Min(83,rate-i),false);
                }
                filter.Flush();
                double rms=Math.Sqrt(sq/n)/32768;
                Check(n==16000 && Math.Abs(rms-.41)<.009 && Math.Abs(positive-750)<8,"Resample "+rate+" to mono, N="+n+" cycles="+positive);
            }
        }
        internal static void Wav(string path,Wave w){
            using(var writer=new BinaryWriter(File.Create(path))){
                writer.Write(0x46464952);writer.Write(36+w.Pcm.Length);writer.Write(0x45564157);
                writer.Write(0x20746d66);writer.Write(16);writer.Write((short)1);writer.Write((short)1);
                writer.Write(w.Rate);writer.Write(w.Rate*2);writer.Write((short)2);writer.Write((short)16);
                writer.Write(0x61746164);writer.Write(w.Pcm.Length);writer.Write(w.Pcm);
            }
        }
        [STAThread]static int Main(string[] args){
            Console.OutputEncoding=Encoding.UTF8;
            Rates();
            Console.WriteLine("Device choices (including defaults) "+CoreSound.Ports(false).Count+"/"+CoreSound.Ports(true).Count);
            Console.WriteLine("Available offline voices "+String.Join(",",Language.All.Where(l=>Wave.Supports(l.Code)).Select(l=>l.Code)));
            using(var speech=new LocalEngine())using(var recognition=new LocalEngine()){
                recognition.ReadyForVoice();
                var zero=recognition.Listen(new byte[144000],0,"en","zh",true,true);
                Check(zero.lines.Length==0 && !zero.speaking,"Silence does not produce subtitles");
                for(int i=0;i<4;i++){
                    string[] sample={"Could you tell me how to get to the train station?","今天下午三点，我们一起去图书馆，好吗？",
                                     "Let's meet at the coffee shop tomorrow morning.","我等一下给你打电话。"};
                    string[] key={"station","图书馆","coffee","电话"};
                    int side=i%2;
                    string a=side==0?"en":"zh",b=side==0?"zh":"en";
                    var sw=Stopwatch.StartNew();var wave=speech.Say(sample[i],a,i/2,1.0);long elapsed=sw.ElapsedMilliseconds;
                    Check(wave.Rate==24000 && wave.Pcm.Length>36000,"Synthesized "+a+" "+(i/2)+" in "+elapsed+" ms");
                    if(args.Length>0)Wav(Path.Combine(args[0],"voice-"+i+".wav"),wave);
                    var input=Resample(wave);
                    var heard=new List<SpokenLine>();var pcm=new byte[input.Length+28224];
                    Buffer.BlockCopy(input,0,pcm,8000,input.Length);
                    int provisional=0;sw.Restart();
                    for(int k=0;k<pcm.Length;k+=5120){
                        int n=Math.Min(pcm.Length-k,5120);var part=new byte[n];Buffer.BlockCopy(pcm,k,part,0,n);
                        var r=recognition.Listen(part,side,a,b,k==0,k+n==pcm.Length);
                        provisional+=r.lines.Count(l=>l.partial);
                        heard.AddRange(r.lines.Where(l=>!l.partial && l.heard.Length>0));
                    }
                    string whole=String.Join("",heard.Select(l=>l.heard)).ToLowerInvariant();
                    string translation=String.Join(" ",heard.Select(l=>l.translated));
                    Check(whole.Contains(key[i]) && translation.Length>1 && provisional>0,
                          "Voice to captions "+sw.ElapsedMilliseconds+" ms total / "+provisional+" interim / "+whole+" -> "+translation);
                    var attempt=recognition.Practice(sample[i],pcm,a);
                    Check(attempt.count>0 && attempt.matched>.66*attempt.count,"Repeat recognized "+attempt.matched+"/"+attempt.count);
                }
                var miss=recognition.Practice("a test",new byte[88200],"en");
                Check(miss.matched==0 && String.IsNullOrEmpty(miss.heard),"Silent practice is not a pass");
                var card=speech.Learn("meeting","Are you coming to the meeting?","en","zh");
                Check(card.note.Contains("in a meeting") && card.example.Contains("Friday") && card.exampleTo.Contains("周五"),"Phrase usage and bilingual example");
                var word=speech.Learn("carefully","Read this carefully.","en","zh");
                Check(!String.IsNullOrEmpty(word.definition) && word.example.Contains("carefully"),"WordNet definition and example");
            }
            return bad;
        }
    }
}
