// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DC=System.Windows.Media.DrawingContext;

namespace YiShi {
    // Exercise the actual transparent WPF targets without reading a user's screen.
    internal static class MoonTest {
        static int failures;
        static void Check(bool ok,string label){
            if(!ok)failures++;
            Console.WriteLine((ok?"PASS ":"FAIL ")+label);
        }
        static byte[] Render(int w,int h,Action<DC> paint){
            var v=new DrawingVisual();
            using(var d=v.RenderOpen())paint(d);
            var target=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            target.Render(v);
            var pixels=new byte[w*h*4];target.CopyPixels(pixels,w*4,0);
            return pixels;
        }
        static bool Clear(byte[] raster){
            for(int i=3;i<raster.Length;i+=4)if(raster[i]>0)return false;
            return true;
        }
        static bool InkAt(byte[] pixels,double u){
            double a=2*Math.PI*u;
            int best=0;
            for(int r=137;r<=205;r++){
                int x=(int)(360-r*Math.Sin(a)),y=(int)(360-r*Math.Cos(a));
                best=Math.Max(best,pixels[4*(y*720+x)+3]);
            }
            return best>76;
        }
        static void Direction(){
            double previous=-1;
            bool monotone=true;
            for(int k=0;k<=1000;k++){
                double value=MoonTide.Sweep(k/1000.0);
                if(value<previous || value<0 || value>1)monotone=false;
                previous=value;
            }
            Check(monotone && previous==1 && MoonTide.Sweep(.785)==1,"One counter-clockwise sweep from twelve");
            byte[] first=null;
            foreach(double p in new[]{.202,.36,.52,.685,.761,.785,.202}){
                var stamp=Panorama.Frame(720,720,p*MoonTide.Stage,2*p,0,true,1);
                var pixels=new byte[720*720*4];stamp.CopyPixels(pixels,720*4,0);
                if(first==null)first=pixels;
                else if(p==.202){
                    bool same=true;
                    for(int i=0;i<pixels.Length;i++)if(Math.Abs(first[i]-pixels[i])>1){same=false;break;}
                    Check(same,"Restart clears ink and water");
                }
                double u=MoonTide.Sweep(p);string report="";
                int errors=0,count=0;
                foreach(double probe in new[]{.054,.101,.148,.20,.25,.30,.36,.42,.49,.55,.589,.64,.665,.739,.805,.875,.94}){
                    if(Math.Abs(u-probe)<.079)continue;
                    bool hit=InkAt(pixels,probe);
                    count++;
                    if(hit!=(u>probe)){errors++;report+=" "+probe.ToString("F3");}
                }
                Check(errors==0,"At turn "+u.ToString("F3")+" correct pigment "+(count-errors)+"/"+count+" arc samples"+report);
            }
            var f=new LunarDevice.Uniforms{phase=(float)LunarFlight.Strike,aspect=16f/9f};
            LunarFlight.Pose(ref f);
            double water=f.horizon+f.eyeHeight*f.lens/f.cutDepth;
            Check(Math.Abs(water-f.cy-f.radius)<.0001 && Math.Abs(MoonTide.Sweep(f.phase/MoonTide.Stage)-.5)<.0001,
                "Tip contacts the lake at six o'clock");
            float h=f.horizon;f.phase=1;LunarFlight.Pose(ref f);
            Check(h==f.horizon && f.cy+f.radius<h && f.cy+f.radius>h-.033 && f.leafY<.004,
                  "Fixed horizon, low moon and leaf touching water");
        }
        static void Lake(int w,int h,Func<double,double,byte[]> scene,string label,int[] corners,int center){
            var early=scene(.194,0);var joined=scene(.46,0);var full=scene(1,0);var leave=scene(1,.53);
            int weak=0;foreach(int c in corners)if(early[c+3]<132 || joined[c+3]<250 || full[c+3]<250)weak++;
            Check(weak==0 && early[center+3]<141 && joined[center+3]>=248,label+" both banks precede closure, no portal");
            int lit=0,total=0,gaps=0,delta=0;
            int x=w/2;
            foreach(int y in new[]{(int)(h*.325),(int)(h*.409),(int)(h*.464)}){
                if(full[4*(w*y+x)+1]>169)lit++;
            }
            for(int j=0;j<w*h*4;j+=4*13){
                if(full[j+3]<249)gaps++;
                delta+=full[j]-full[j+2];total++;
            }
            Check(lit>=2 && delta>23*total && gaps<2,label+" moonlight over a fully covered blue lake");
            Check(leave[center+3]<40,label+" opening for text during the mist retreat");
            var later=Render(w,h,d=>Panorama.Draw(d,Magic.MoonId,w,h,1,4.17,0));
            int changed=0,span=0,shine=0;
            for(int y=(int)(h*.711);y<h;y+=2)for(int i=0;i<w;i+=3){
                int j=4*(w*y+i);
                if(Math.Abs(later[j+1]-full[j+1])>4)changed++;
                if(Math.Abs(i-w/2)<Math.Min(w,h)*.084 && full[j+1]>138)shine++;
                span++;
            }
            Check(changed>span*.082 && shine>span*.009,label+" moving lake reflection while holding still");
        }
        static void Screen(string id,int w,int h){
            bool blue=id==Magic.MoonId;
            string label=id+" "+w+"x"+h;
            Func<double,double,byte[]> scene=(p,v)=>Render(w,h,d=>Panorama.Draw(d,id,w,h,p,p*3.48,v));
            int[] corners={4*(1+w),4*(w-2+w),4*(w*(h-2)+1),4*(w*(h-2)+w-2)};
            int center=4*((h/2)*w+(w/2));
            Check(Clear(scene(0,0)) && Clear(scene(1,1)),label+" clean start and transparent exit");
            if(blue){Lake(w,h,scene,label,corners,center);return;}
            var pen=scene(.58,0);
            var partial=scene(.814,0);
            var full=scene(1,0);
            var leave=scene(1,.428);
            bool edges=true;
            foreach(int c in corners){
                if(pen[c+3]>9 || partial[c+3]>9 || full[c+3]<249 || leave[c+3]<221){
                    edges=false;Console.WriteLine("Edge {0} {1} {2} {3}",pen[c+3],partial[c+3],full[c+3],leave[c+3]);
                }
            }
            Check(edges && partial[center+3]>215 && leave[center+3]<22,label+" corners last to appear and last to clear");
            int n=0,soft=0,cut=0,open=0;
            double delta=0;
            for(int k=0;k<w*h*4;k+=4*11){
                n++;delta+=full[k]-full[k+2];
                if(pen[k+3]>16)soft++;
                if(full[k+3]<248)cut++;
                if(partial[k+3]>16)open++;
            }
            Check(soft>0 && soft<open && open<n && cut<=n/500,label+" circle grows to fill screen ("+soft+"/"+open+"/"+(n-cut)+" of "+n+")");
            Check(Math.Abs(delta/n)<13,label+" mean blue minus red "+(delta/n).ToString("F1"));
        }
        [STAThread]static int Main(string[] args){
            Panorama.ForceSoftware=Array.IndexOf(args,"--warp")>=0;
            Panorama.ForceVector=Array.IndexOf(args,"--vector")>=0;
            MoonTide.Snapshot=Xuan.Snapshot=false;
            var titles=new HashSet<string>();var active=new HashSet<string>();
            foreach(string style in Magic.Styles){
                titles.Add(Magic.StyleName(style));active.Add(Magic.AfterName(style));
            }
            Check(Magic.ClassicStyles.Length==13 && Friends.Styles.Length==14+Friends.FromAlbum.Length &&
                titles.Count==Magic.Styles.Length && active.Count==Magic.Styles.Length && Magic.Styles.Length==27+Friends.FromAlbum.Length,Magic.Styles.Length+" themes with different active symbols");
            Panorama.Prepare(Magic.MoonId);
            if(Panorama.ForceVector){
                Check(!Panorama.Ready,"Vector path requested");
                var start=Render(800,450,d=>Panorama.Draw(d,Magic.MoonId,800,450,.241,.75,0));
                var open=Render(800,450,d=>Panorama.Draw(d,Magic.MoonId,800,450,1,4.1,0));
                var end=Render(800,450,d=>Panorama.Draw(d,Magic.MoonId,800,450,1,5.4,1));
                Check(!Clear(start) && !Clear(open) && Clear(end),"Vector-only opening and transparent exit");
                return failures;
            }
            if(Panorama.ForceSoftware)Check(Panorama.Software,"Windows software rasterizer");
            Check(Panorama.Ready,"3D shader, shore, brush, elevation and albedo loaded");
            Direction();
            foreach(string id in new[]{Magic.MoonId,Magic.RiverId}){
                Screen(id,960,540);Screen(id,415,760);Screen(id,1191,380);Screen(id,615,615);
            }
            Panorama.Shutdown();
            return failures==0?0:1;
        }
    }
}
