// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;
namespace YiShi {
 internal static partial class CoreSound {
  // Create a session identity for our test process. No stream, no microphone or playback.
  internal static void SessionFixture(string pin,Action test){
   Enumeration items=null;Endpoint point=null;object manager=null;IntPtr ctrl=IntPtr.Zero;
   try{
    items=(Enumeration)new Devices();items.Find(pin,out point);
    Guid iid=typeof(SessionManager).GUID;point.Activate(ref iid,23,IntPtr.Zero,out manager);
    ((SessionManager)manager).SessionControl(IntPtr.Zero,0,out ctrl);
    test();
   }finally{if(ctrl!=IntPtr.Zero)Marshal.Release(ctrl);Drop(manager);Drop(point);Drop(items);}
  }
 }
 internal static class PolicyProbe {
  [STAThread] internal static void Main(string[] args){
   if(InputLease.IsGuard(args)){Environment.ExitCode=InputLease.Guard(args);return;}
   var process=Process.GetCurrentProcess();
   if(!process.ProcessName.Equals("YiShi.Dev",StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException();
   if(args.Length==1 && args[0]=="proof"){AppInputProof.Run();return;}
   var sessions=CoreSound.MicClients();
   Console.WriteLine("sessions "+sessions.Seen.Count+" apps "+MicClient.Clients(sessions).Count);
   var pair=CablePair.Find(CoreSound.Ports(false),CoreSound.Ports(true)).First();
   if(args.Length==2 && args[0]=="abrupt"){Environment.ExitCode=AppInputProof.SimulateExit(Int32.Parse(args[1]),pair);return;}
   if(args.Length==1&&args[0]=="observe"){
    var c=Studio.PeerNow(sessions,pair);
    if(c==null){Console.WriteLine("no eligible receiver");return;}
    var leg=InputLease.Join(c,pair.Receive.Id);
    Console.WriteLine("receiver "+c.Label+" existing="+leg.Existing+" state="+leg.Check()+" released="+leg.End()+" pending="+InputLease.Pending);return;
   }
   var plan=new AppInputPlan{Client=process.MainModule.FileName,Pid=process.Id,Birth=process.StartTime.ToUniversalTime().Ticks,Wire=AppInputPlan.Prefix+pair.Receive.Id+AppInputPlan.Suffix};
   CoreSound.SessionFixture(pair.Receive.Id,delegate{
    using(var w=new WindowsInput()){
     plan.Read(w);Console.WriteLine("defaults "+plan.Before.Count(x=>x==""));
     if(plan.Before.Any(x=>x!="") || args.Length==0)return;
     if(args[0]=="guard"){AppInputProof.CheckGuard(process,plan,w);return;}
     if(args[0]=="lease"){
      var c=new MicClient{Label="test",Path=plan.Client,Pid=plan.Pid,Birth=plan.Birth};
      var l=InputLease.Begin(c,pair.Receive.Id);
      try{
       Thread.Sleep(350);
       Console.WriteLine("leased "+plan.Selected(w)+" state "+l.Check());
       Console.WriteLine("actual selection console/communications "+(CoreSound.Resolve("",true)==pair.Receive.Id)+"/"+(CoreSound.Resolve("@communications",true)==pair.Receive.Id));
      }finally{Console.WriteLine("restored "+l.End()+" pending "+InputLease.Pending);}
      Thread.Sleep(350);
      Console.WriteLine("actual back "+(CoreSound.Resolve("",true)!=pair.Receive.Id && CoreSound.Resolve("@communications",true)!=pair.Receive.Id));
      Console.WriteLine("exact match "+Enumerable.Range(0,3).All(i=>w.Get(process.Id,i)==plan.Before[i]));
      return;
     }
     if(args[0]!="isolated")return;
     try{
      plan.Switch(w);Console.WriteLine("self switch "+plan.Selected(w));
     }finally{
      Console.WriteLine("self restored "+plan.Restore(w,process.Id));
      Console.WriteLine("exact match "+Enumerable.Range(0,3).All(i=>w.Get(process.Id,i)==plan.Before[i]));
     }
    }
   });
  }
 }
}
