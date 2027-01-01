// SPDX-License-Identifier: GPL-3.0-only
// DEV only, requires explicit per-run authorization. Timing only. No input device fallback.
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
namespace YiShi {
 internal static class LocalWireN {
    static readonly int pid=Process.GetCurrentProcess().Id;
    static bool Check(CablePair line,bool opened){
        var outs=CoreSound.Ports(false);
        if(!CablePair.Find(outs,CoreSound.Ports(true)).Any(p=>p.Send.Id==line.Send.Id&&p.Receive.Id==line.Receive.Id))return false;
        // The explicit local calibration can use an idle dedicated VB pair
        // even if chosen globally. No change to CablePair.Available for calls.
        if(line.SharesOutput(outs,CoreSound.Resolve("@communications",false))||
           line.Receive.Id==CoreSound.Resolve("@communications",true))return false;
        var mic=CoreSound.MicClients();
        if(mic.Active.Any(p=>p.Key!=pid && (p.Value.Contains(line.Receive.Id)||MicClient.Inspect(p.Key)!=null)))return false;
        if(mic.Check(line.Receive.Id,k=>k==pid)!=(opened?1:0))return false;
        return !CoreSound.SessionClients(0).OtherPlayback(pid,id=>line.SharesOutput(outs,id));
    }
    static int Main(string[] args){
        if(!File.Exists("preview.tag")||args.Length!=1||args[0]!="approved-loopback-only")return 10;
        var pairs=CablePair.Find(CoreSound.Ports(false),CoreSound.Ports(true));
        Console.WriteLine("candidate pairs "+pairs.Count);
        foreach(var p in pairs){
            var outs=CoreSound.Ports(false);
            foreach(string role in new[]{"","@communications"}) Console.WriteLine("default playback="+p.SharesOutput(outs,CoreSound.Resolve(role,false))+" record="+(p.Receive.Id==CoreSound.Resolve(role,true)));
            var x=CoreSound.MicClients();
            Console.WriteLine("capture busy="+x.Uses(p.Receive.Id)+" active chat apps="+x.Active.Count(k=>MicClient.Inspect(k.Key)!=null)+" playback busy="+ CoreSound.SessionClients(0).OtherPlayback(pid,id=>p.SharesOutput(outs,id)));
        }
        if(pairs.Count!=1||!Check(pairs[0],false)){Console.WriteLine("STOP no single free idle VB cable or active call");return 11;}
        var line=pairs[0];
        if(!CablePair.IsCable(line.Receive)||!CablePair.IsCable(line.Send)||CoreSound.Follows(line.Receive.Id)||CoreSound.Follows(line.Send.Id))return 12;
        Console.WriteLine("Unique VB cable, endpoints idle, no active calls");
        var stop=new ManualResetEvent(false);var opened=new ManualResetEvent(false);var hit=new AutoResetEvent(false);
        var clock=Stopwatch.StartNew();long edges=-1;int active=0;int quiet=0;int conflict=0;
        var input=Task.Run(()=>CoreSound.Listen(line.Receive.Id,true,raw=>{
            double arrival=clock.Elapsed.TotalMilliseconds;
            for(int i=0;i<raw.Length;i+=2){
                if(Math.Abs((int)BitConverter.ToInt16(raw,i))>=300){
                    if(Volatile.Read(ref active)==0)Interlocked.Exchange(ref conflict,1);
                    else if(Interlocked.CompareExchange(ref edges,(long)Math.Round(arrival*1000),-1)==-1)hit.Set();
                }
            }
            Interlocked.Increment(ref quiet);
            Array.Clear(raw,0,raw.Length);
        },()=>opened.Set(),stop));
        try{
            if(!opened.WaitOne(2300))return 13;
            Thread.Sleep(130);
            if(quiet<2||conflict!=0||!Check(line,true)){Console.WriteLine("STOP nonempty or shared input");return 14;}
            var tone=new byte[2*2400];
            for(int i=0;i<1440;i++){
                var v=(short)(3400*Math.Sin(i*2*Math.PI*777/24000)*Math.Min(1,Math.Min(i,1440-i)/65.0));
                tone[2*i]=(byte)v;tone[2*i+1]=(byte)(v>>8);
            }
            for(int i=0;i<3;i++){
                if(conflict!=0||!Check(line,true))return 15;
                using(var c=new CancellationTokenSource()){
                    c.CancelAfter(1400);
                    Interlocked.Exchange(ref edges,-1);hit.Reset();Interlocked.Exchange(ref active,1);
                    var start=clock.Elapsed.TotalMilliseconds;
                    CoreSound.Play(line.Send.Id,tone,24000,c.Token);
                    if(!hit.WaitOne(380)||!Check(line,true)){Console.WriteLine("STOP no exclusive signal received");return 16;}
                    Console.WriteLine("VB render request to first 32ms receive callback, ms "+Math.Round(edges/1000.0-start,1));
                    Thread.Sleep(90);
                    Interlocked.Exchange(ref active,0);
                }
            }
        }finally{stop.Set();input.Wait(2200);}
        Console.WriteLine("PASS no physical devices, signal not stored");return 0;
    }
 }
}
