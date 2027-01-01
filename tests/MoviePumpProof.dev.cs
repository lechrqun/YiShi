// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;

namespace YiShi {
    // Use the real file decoder and buffer writer. A deterministic device clock
    // substitutes for the physical endpoint and records every submitted frame.
    internal static class MoviePumpProof {
        static StreamWriter log;
        static int cases;
        static void Check(bool result,string label){if(!result)throw new Exception(label);}
        static void Compare(int rate,int channels,List<byte[]> parts,int step,string title){
            int stride=2*channels,cap=rate/8,all=parts.Sum(packet=>packet.Length)/stride;
            int cursor=0,submitted=0,drops=0,first=0,begins=0,ticks=0,pending=0;
            byte[] raw=parts.SelectMany(p=>p).ToArray();
            int old=0,prior=0,waits=0;
            // Previous rule: wait until <=10 ms remain before requesting a new packet.
            foreach(byte[] p in parts){
                int todo=p.Length/stride;
                while(todo>0){
                    int write=Math.Min(cap-prior,todo);
                    prior+=write;todo-=write;
                    do{
                        int demand=(waits++%9==8?step*2:step)*rate/1000;
                        if(prior<demand&&p!=parts.Last())old++;
                        prior=Math.Max(0,prior-demand);
                    }while(todo==0&&prior>rate/100);
                }
            }
            CoreSound.PumpMovie(parts[0],rate,stride,()=>++cursor<parts.Count?parts[cursor]:null,
                CancellationToken.None,cap,()=>pending,(block,n)=>{
                    Check(pending+n<=cap,"overflow");
                    if(submitted==0)first=n;
                    for(int i=0;i<n*stride;i++)if(block[i]!=raw[submitted*stride+i])throw new Exception("PCM mismatch");
                    submitted+=n;pending+=n;
                },()=>begins++,ms=>{
                    int demand=(ticks++%9==8?step*2:step)*rate/1000;
                    if(pending<demand && submitted<all)drops++;
                    pending=Math.Max(0,pending-demand);
                    if(ticks>20000)throw new Exception("timeout");
                });
            Check(submitted==all && begins==1 && drops==0 && pending==0 && first==Math.Min(cap,all),"失真或断流");
            log.WriteLine(title+"  "+rate+" Hz  ch="+channels+"  packets="+parts.Count+"  poll="+step+"ms  frames="+all+"  prior="+old+"  now="+drops+"  PCM=exact");
            cases++;
        }
        [STAThread] static int Main(string[] files){
            using(log=new StreamWriter("audio.txt",false,System.Text.Encoding.UTF8)){
                try{
                    foreach(var file in files){
                        foreach(int start in new[]{0,1357})foreach(double speed in new[]{1.0,0.5,1.25,2.0}){
                            bool called=false;
                            PersonalAudio.Render(file,start,speed,CancellationToken.None,(rate,channels,packet,next)=>{
                                called=true;var buffers=new List<byte[]>();
                                while(packet!=null){buffers.Add(packet);packet=next();}
                                Check(channels==2 && rate==(int)(Int32.Parse(Path.GetFileNameWithoutExtension(file))*speed),"wrong channel/rate");
                                Check(buffers.Count>1,"media empty");
                                foreach(int ms in new[]{7,16,32})Compare(rate,channels,buffers,ms,Path.GetFileName(file)+" "+start+"ms x"+speed);
                            });Check(called,"no packets");
                        }
                    }
                    var random=new Random(913);
                    var splits=new List<byte[]>();
                    for(int i=0;i<880;i++){var bytes=new byte[2*random.Next(1,401)];random.NextBytes(bytes);splits.Add(bytes);}
                    Compare(16000,1,splits,16,"mono");
                    Compare(48000,2,new List<byte[]>{new byte[7*4]},16,"short");
                    Compare(48000,2,new List<byte[]>{new byte[6000*4],new byte[12000*4]},16,"exact boundary");
                    var c=new CancellationTokenSource();int sent=0;bool stopped=false;
                    try{
                        CoreSound.PumpMovie(new byte[4096],48000,4,()=>new byte[4096],c.Token,6000,()=>0,(b,n)=>sent++,()=>{},ms=>c.Cancel());
                    }catch(OperationCanceledException){stopped=true;}
                    Check(stopped&&sent==1,"cancel");
                    bool invalid=false;
                    try{CoreSound.PumpMovie(new byte[3],48000,4,null,CancellationToken.None,6000,()=>0,(b,n)=>{},()=>{},ms=>{});}
                    catch(InvalidDataException){invalid=true;}
                    Check(invalid,"invalid packet");
                    log.WriteLine("PASS "+cases+" streams, cancellation and malformed data. No physical playback.");
                    Console.WriteLine("PASS "+cases);return 0;
                }catch(Exception e){Console.WriteLine(e);return 1;}
            }
        }
    }
}
