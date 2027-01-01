// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Web.Script.Serialization;
namespace YiShi {
 internal static class FilmHearingProof{
  [STAThread] public static int Main(string[] args){
   try{
    string dir=AppDomain.CurrentDomain.BaseDirectory;
    if(!File.Exists(Path.Combine(dir,"preview.tag")))throw new Exception("missing preview");
    Console.WriteLine("local model detected "+(FilmHearing.Nearby()!=null));
    if(!Locations.Same(ResourceStore.Home,args[1]))throw new Exception("incorrect test root");
    bool high=args[2]=="enhanced";
    if(high&&!FilmHearing.Ready)FilmHearing.Install(FilmHearing.Nearby()??throwNull(),CancellationToken.None,x=>{});
    if(high&&!FilmHearing.Ready)throw new Exception("model missing");
    List<SpokenLine> result=null;
    using(var completed=new ManualResetEvent(false))
    using(var movie=new MovieText(System.Drawing.Rectangle.Empty,"en","zh"){Enhanced=high}){
     movie.Error=s=>{Console.WriteLine(s);completed.Set();};
     int next=0;
     movie.BeginFile(args[0],(ms,n)=>{if(ms>=next){Console.WriteLine(ms+" "+n);next=ms+60000;}},rows=>{result=rows;completed.Set();});
     if(!completed.WaitOne(600000)||result==null||result.Count==0)return 1;
     var ser=new JavaScriptSerializer();
     File.WriteAllLines(Path.Combine(dir,args[2]+".jsonl"),result.Select(x=>ser.Serialize(new{x.startMs,x.endMs,x.heard,x.translated})));
     File.WriteAllText(Path.Combine(dir,args[2]+".srt"),FilmFile.Srt(result,true));
     Console.WriteLine("count "+result.Count+" empty "+result.Count(x=>String.IsNullOrWhiteSpace(x.translated))+" end "+result.Last().endMs);
     int t=0;foreach(var row in result){if(row.startMs<t||row.endMs<=row.startMs)throw new Exception("timeline");t=row.endMs;}
    }
    return 0;
   } catch(Exception ex){Console.WriteLine(ex);return 1;}
  }
  static string throwNull(){throw new IOException("missing source");}
 }
}