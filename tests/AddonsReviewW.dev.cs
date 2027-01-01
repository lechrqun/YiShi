// SPDX-License-Identifier: GPL-3.0-only
#if DEV
using System;
using System.IO;
using System.Threading;
using System.Linq;
using System.Diagnostics;
namespace YiShi {
    internal static class AddonsReviewW {
        public static int Main(){
            if(!File.Exists("isolated.flag")||!File.Exists("preview.tag"))return 2;
            var data=Path.GetFullPath(@"Data\1.0.0");ResourceStore.SelectForSetup(data);
            ResourceChoice.NetworkOnly=true;
            var sw=Stopwatch.StartNew();
            foreach(var p in ResourceStore.Packs.Where(x=>x.IsArt)){
                if(ResourceStore.Has(p.Id))continue;
                Console.WriteLine("START "+p.Id+" "+OnlineMedia.Bytes(p));Console.Out.Flush();
                try{
                    ResourceStore.Install(p,null,CancellationToken.None,x=>{});
                    if(!ResourceStore.Has(p.Id))throw new IOException();
                    Console.WriteLine("PASS "+p.Id+" "+sw.ElapsedMilliseconds);
                }catch(Exception e){Console.WriteLine("FAIL "+p.Id+" "+e.GetType().Name);}
                Console.Out.Flush();
            }
            if(!FilmHearing.Ready){
                int last=-1;
                try{
                    FilmHearing.Install(null,CancellationToken.None,x=>{
                        int n=(int)(x*10);if(last!=n){last=n;Console.WriteLine("PROGRESS hearing-small "+n*10+" "+sw.ElapsedMilliseconds);Console.Out.Flush();}
                    });
                }catch(Exception e){Console.WriteLine("FAIL hearing-small "+e.GetType().Name);}
            }
            if(FilmHearing.Ready)Console.WriteLine("PASS hearing-small "+sw.ElapsedMilliseconds);
            return ResourceStore.Packs.Where(p=>p.IsArt).All(p=>ResourceStore.Has(p.Id))&&FilmHearing.Ready?0:1;
        }
    }
}
#endif
