// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Threading;
using System.IO;
namespace YiShi {
 internal static class EnhancedDownload {
 [STAThread]static int Main(string[] args){
 try{
 ResourceStore.Home=Path.Combine(SetupFlow.Root,"fixture","1.0.0");
 int last=-1;
 Action<double> report=x=>{int step=(int)(x*10);if(step!=last){last=step;Console.WriteLine(step*10+"%");}};
 FilmHearing.Install(args.Length==0?null:args[0],CancellationToken.None,report);
 if(!FilmHearing.Ready)throw new Exception("incomplete");
 OnlineMedia.Simulate=(a,b,c,d)=>{throw new Exception("unexpected request");};
 FilmHearing.Install(null,CancellationToken.None,x=>{throw new Exception("duplicated install");});
 Console.WriteLine("PASS installed, subsequent call did no work");
 return 0;
 }catch(Exception ex){Console.WriteLine(ex.ToString());return 1;}
 }
 }
}