// SPDX-License-Identifier: GPL-3.0-only
#if DEV
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Diagnostics;
namespace YiShi {
 internal static class DeliveryW {
  public static int Main(string[] args){
   if(!File.Exists("preview.tag")||!File.Exists("isolated.flag"))return 2;
   var root=Path.GetFullPath(@"Data\1.0.0");
   ResourceChoice.NetworkOnly=true;
   ResourceStore.SelectForSetup(root);
   var clock=Stopwatch.StartNew();
   var all=SetupFlow.Parts(2);
   var selected=args.Length>0 ? args.Select(id=>all.First(x=>x.Id==id)).ToArray():SetupFlow.Parts(3).Concat(all).Distinct().ToArray();
   int ranges=0;
   OnlineMedia.RangeWritten=delegate(long a,long b){ranges++;};
   foreach(var p in selected){
    if(ResourceStore.Has(p.Id))continue;
    Console.WriteLine("START "+p.Id+" "+OnlineMedia.Bytes(p));Console.Out.Flush();
    try{
     using(var cancel=new CancellationTokenSource(TimeSpan.FromMinutes(80))){
      int last=-1;
      ResourceStore.Install(p,null,cancel.Token,x=>{int at=(int)(x*10);
       if(at>last){last=at;Console.WriteLine("PROGRESS "+p.Id+" "+at*10+" "+clock.ElapsedMilliseconds+" slices="+ranges);Console.Out.Flush();}});
     }
     if(!ResourceStore.Has(p.Id))throw new IOException("not ready");
     Console.WriteLine("PASS "+p.Id+" "+clock.ElapsedMilliseconds);Console.Out.Flush();
    }catch(Exception e){Console.WriteLine("FAIL "+p.Id+" "+e.Message);Console.Out.Flush();}
   }
   Console.WriteLine("total "+ResourceStore.InstalledCount);
   return selected.All(x=>ResourceStore.Has(x.Id))?0:1;
  }
 }
}
#endif