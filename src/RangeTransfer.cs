// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
namespace YiShi {
    internal static partial class OnlineMedia {
        // Bounded read-ahead. A single writer only commits contiguous,
        // validated byte ranges. The original SHA-256 remains authoritative.
        const int SliceBytes=4*1024*1024;
        const int Prefetch=3;
#if DEV
        internal static Action<long,long> RangeWritten;
#endif
        static bool MatchesRange(long from,long to,long size,long received,string range){
            if(from<0||from>to||to>=size||received!=to-from+1)return false;
            return range==String.Format(CultureInfo.InvariantCulture,"bytes {0}-{1}/{2}",from,to,size);
        }
        static byte[] Part(Asset asset,Uri address,long from,int length,CancellationToken token,Action<Uri> resolved){
            var last=from+length-1;
            for(int hop=0;hop<6;hop++){
                token.ThrowIfCancellationRequested();
                var req=(HttpWebRequest)WebRequest.Create(address);
                req.UserAgent="YiShi/1.0.0 (resource download)";
                req.Accept="application/octet-stream";req.AutomaticDecompression=DecompressionMethods.None;
                req.Timeout=20000;req.ReadWriteTimeout=35000;req.AllowAutoRedirect=false;
                req.PreAuthenticate=false;req.UseDefaultCredentials=false;
                req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.BypassCache);
                req.AddRange(from,last);
                using(token.Register(req.Abort)){
                    try{
                        using(var response=(HttpWebResponse)req.GetResponse()){
                            int code=(int)response.StatusCode;
                            if(code==301||code==302||code==303||code==307||code==308){
                                Uri next;
                                if(!Uri.TryCreate(address,response.Headers["Location"],out next)||!Route(address.Host,next))throw new WebException("Invalid resource route");
                                address=next;continue;
                            }
                            if(code!=206||!MatchesRange(from,last,asset.Length,response.ContentLength,response.Headers["Content-Range"]))
                                throw new WebException("Range unavailable");
                            if(resolved!=null)resolved(address);
                            byte[] buf=new byte[length];int pos=0;
                            using(var s=response.GetResponseStream()){
                                while(pos<length){
                                    token.ThrowIfCancellationRequested();
                                    int n=s.Read(buf,pos,Math.Min(131072,length-pos));
                                    if(n<=0)throw new WebException("Short range");
                                    pos+=n;
                                }
                            }
                            return buf;
                        }
                    }catch(WebException e){
                        if(e.Response!=null)e.Response.Dispose();
                        token.ThrowIfCancellationRequested();throw;
                    }catch(IOException e){throw new WebException("Interrupted range",e);}
                }
            }
            throw new WebException("Redirect limit");
        }
        static void ReadAhead(Asset asset,FileStream file,CancellationToken token,Action<double> progress){
            // Resolve one short request through the same allowlist first.
            // Keep the signed location in memory for this transfer only.
            var address=new Uri(asset.Url);
            file.Position=file.Length;
            var seed=Part(asset,address,file.Length,512*1024,token,x=>address=x);
            file.Write(seed,0,seed.Length);
            progress((double)file.Position/asset.Length);
            using(var group=CancellationTokenSource.CreateLinkedTokenSource(token)){
                var pending=new Queue<Task<byte[]>>();var stop=group.Token;
                long next=file.Position;
                try{
                    while(file.Position<asset.Length){
                        token.ThrowIfCancellationRequested();
                        while(next<asset.Length&&pending.Count<Prefetch){
                            long offset=next;int count=(int)Math.Min(SliceBytes,asset.Length-offset);next+=count;
                            pending.Enqueue(Task.Run(()=>Part(asset,address,offset,count,stop,null),stop));
                        }
                        var bytes=pending.Dequeue().GetAwaiter().GetResult();
                        token.ThrowIfCancellationRequested();
                        long pos=file.Position;file.Write(bytes,0,bytes.Length);
#if DEV
                        if(RangeWritten!=null)RangeWritten(pos,file.Position);
#endif
                        progress((double)file.Position/asset.Length);
                    }
                }finally{
                    group.Cancel();
                    foreach(var t in pending){try{t.GetAwaiter().GetResult();}catch(Exception){}}
                }
            }
        }
    }
}
