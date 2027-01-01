// SPDX-License-Identifier: GPL-3.0-only
#if DEV
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Collections.Generic;
using System.Diagnostics;
namespace YiShi{
    internal static class FileReviewW{
        public static int Main(string[] args){
            if(!File.Exists("isolated.flag")||!File.Exists("sample.mp4"))return 2;
            var source=Path.GetFullPath("sample.mp4");var old=ExistingTrial.Digest(source);
            string dir=Path.GetFullPath("export-"+Guid.NewGuid().ToString("N").Substring(0,8));Directory.CreateDirectory(dir);
            Console.WriteLine("output="+Path.GetFileName(dir));
            var lines=SubtitleFiles.Read(Path.GetFullPath("demo.srt"));
            foreach(var mode in new[]{FilmCopy.Soft,FilmCopy.Burn}){
                string dest=Path.Combine(dir,mode+".mp4");
                Studio.RenderCopy(mode,source,dest,lines,true,CancellationToken.None,x=>{});
                ReviewW.Check(File.Exists(dest)&&new FileInfo(dest).Length>1024 && ExistingTrial.Digest(source)==old,"FFmpeg "+mode+" original intact");
            }
            if(args.Length>0){
                string temp=Path.Combine(dir,"hearing-small");
                FilmHearing.Install(args[0],CancellationToken.None,x=>{},temp);
                ReviewW.Check(File.Exists(Path.Combine(temp,".ready")),"enhanced hearing bundle extracted & verified");
            }
            int failures=0;
            foreach(bool enhanced in new[]{false,true}){
                var wait=new ManualResetEventSlim();
                var timer=Stopwatch.StartNew();
                List<SpokenLine> result=null;
                using(var media=new MovieText(new System.Drawing.Rectangle(0,0,480,320),"en","zh")){
                    media.Enhanced=enhanced;
                    media.Error=s=>{Console.WriteLine("error "+s);wait.Set();};
                    media.Status=s=>{};
                    media.BeginFile(source,(a,b)=>{},list=>{result=list;wait.Set();});
                    if(!wait.Wait(100000))throw new TimeoutException("movie");
                    Console.WriteLine("enhanced="+enhanced+" ms="+timer.ElapsedMilliseconds);
                    if(result==null){failures++;continue;}
                    foreach(var row in result)Console.WriteLine(row.startMs+" "+row.endMs+" "+row.heard+" => "+row.translated);
                    string value=String.Join("",result.Select(x=>x.translated));
                    if(!value.Contains("分钟")||value.Contains("到站")||!value.Contains("会议"))failures++;
                }
            }
            Console.WriteLine("failures="+failures);return failures;
        }
    }
}
#endif
