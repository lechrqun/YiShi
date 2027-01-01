// SPDX-License-Identifier: GPL-3.0-only
// Scan every supplied cell. Never opens a real editor, audio device or overlay.
using System;
using System.IO;
using System.Threading;
using System.Diagnostics;
using System.Collections.Generic;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows;
using System.Linq;
using System.Globalization;
namespace YiShi{
    internal static class MotionProof{
        static int checks=0,frames=0;
        static void Check(bool ok,string label){if(!ok)throw new Exception(label);checks++;}
        static void Reject(string dir,string name,int id,byte[] buf){
            string file=Path.Combine(dir,id.ToString("00",CultureInfo.InvariantCulture)+".yclip");
            File.WriteAllBytes(file,buf);var clip=MotionStrip.FindAt(dir,id);
            Check(clip==null || clip.Frame(0)==null,name);
        }
        static void Invalid(string source,int key){
            string dir=Path.GetFullPath("tests/state/invalid-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string file=Path.Combine(dir,key.ToString("00",CultureInfo.InvariantCulture)+".yclip");
            try{
                var original=File.ReadAllBytes(source);
                Reject(dir,"not animation",key,new byte[2048]);
                Reject(dir,"header only",key,original.Take(96).ToArray());
                Reject(dir,"truncated",key,original.Take(original.Length-21).ToArray());
                int num=BitConverter.ToInt32(original,20);int start=40;
                for(int j=0;j<3;j++)start+=1+original[start];
                foreach(int i in new[]{8,12,16,20,24,28,32,36,start}){
                    byte[] good=new byte[4];Buffer.BlockCopy(original,i,good,0,4);
                    for(int b=0;b<4;b++)original[i+b]=255;
                    Reject(dir,"numeric field "+i,key,original);Buffer.BlockCopy(good,0,original,i,4);
                }
                original[start+36*num+6]^=4;
                Reject(dir,"changed frame",key,original);
                original[start+36*num+6]^=4;
                File.WriteAllBytes(file,original);
                var c=MotionStrip.FindAt(dir,key);Check(c!=null && c.Frame(0)!=null,"valid strip");
                MotionStrip.Clear();
                using(var s=new FileStream(file,FileMode.Open,FileAccess.Write,FileShare.ReadWrite))s.SetLength(16);
                Check(c.Frame(6)==null && c.Broken,"late invalidation");
            }finally{if(File.Exists(file))File.Delete(file);Directory.Delete(dir,false);}
        }
        static void CheckStrip(MotionStrip c){
            int changed=0,hold=0,longest=0;
            byte[] last=null;double maxArea=0,minArea=1;int edge=0;int n=0;
            var elapsed=new List<double>();
            for(int i=0;i<c.Count;i++){
                var t=Stopwatch.StartNew();
                var bytes=c.ReadFrame(i);
                elapsed.Add(t.Elapsed.TotalMilliseconds);
                int coverage=0;long delta=0;int leaked=0;int spill=0;
                for(int at=0;at<bytes.Length;at+=4){
                    int a=bytes[at+3],k=at/4;
                    if(a>100)coverage++;
                    int side=c.Side;
                    if(a>160 && (k%side==1||k%side==side-2||k/side==1||k/side==side-2))edge++;
                    if(bytes[at+2]>a || bytes[at+1]>a || bytes[at]>a)leaked++;
                    if(c.Id>=20 && bytes[at+1]>Math.Max(bytes[at],bytes[at+2])+20)spill++;
                    if(last!=null && (k&3)==0){
                        delta+=Math.Abs(last[at+3]-a)+Math.Abs(last[at+1]-bytes[at+1]);
                    }
                }
                double area=coverage/(double)(c.Side*c.Side);
                minArea=Math.Min(minArea,area);maxArea=Math.Max(maxArea,area);
                Check(area>.004 && area<.859 && leaked==0 && spill==0,"matte "+c.Id+" "+i+" bad premultiplication "+leaked+" spill "+spill+" coverage "+area);
                if(delta>2450){changed++;longest=Math.Max(longest,hold);hold=0;}else hold++;
                last=bytes;frames++;n++;
            }
            longest=Math.Max(longest,hold);
            Check(changed>c.Count/5,"Insufficient motion "+c.Name);
            foreach(bool demo in new[]{false,true})foreach(bool slow in new[]{false,true}){
                int first=c.Position(0,demo,slow),end=c.Position(1,demo,slow),previous=-1;
                int count=(int)Math.Round(c.Duration(demo,slow)*24);
                Check(count==1+end-first && first>=0 && end<c.Count && count>=20,"span");
                for(int j=0;j<301;j++){
                    int here=c.Position(j/300.0,demo,slow);
                    Check(here>=first && here<=end && (previous<0 || (previous<=here && here<=previous+1)),"skip");
                    previous=here;
                }
            }
            Check(c.Thumb(false)!=null && c.Thumb(true)!=null,"thumbnails");
            for(int i=0;i<c.Count;i+=11){
                var f=c.Frame(i);Check(f!=null && f.IsFrozen && MotionStrip.Cached<=9,"bounded cache");
            }
            MotionStrip.Clear();elapsed.Sort();
            Console.WriteLine("PASS {0:00} {1} {9}² {2} frames, {3} motion, max hold {4}, {5:P1}-{6:P1}, p95 decode {7:F2} ms, hard edge {8}",c.Id,c.Name,n,changed,longest,minArea,maxArea,elapsed[(int)(n*.95)],edge,c.Side);
        }
        [STAThread]static int Main(string[] args){
            try{
                var watch=Stopwatch.StartNew();
                int count=0;
                foreach(var item in MotionStrip.All){
                    if(item==null)continue;
                    CheckStrip(item);count++;
                }
                if(args.Length>0){
                    Check(count==int.Parse(args[0]),"Count "+count);
                    if(args.Length>1)Invalid(args[1],0);
                }
                Check(count>0 && MotionStrip.Cached==0,"Empty or retained queue");
                Console.WriteLine("PASS "+checks+" motion checks on "+count+" strips, "+frames+" original frames, "+watch.Elapsed.TotalSeconds.ToString("F1")+"s");
                return 0;
            }catch(Exception e){Console.WriteLine("FAIL "+e);return 1;}
        }
    }
}
