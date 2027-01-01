// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
// Native rendering only. No real desktop, edit control or sound output.
using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DC=System.Windows.Media.DrawingContext;
using Box=System.Drawing.Rectangle;
namespace YiShi {
    internal static class GestureProof {
        static int checks;
        static void Check(bool ok,string msg){checks++;if(!ok)throw new Exception(msg);}
        static byte[] Pixels(Visual v,int w,int h,double dpi=1){
            var r=new RenderTargetBitmap(w,h,dpi*96,dpi*96,PixelFormats.Pbgra32);
            var a=new byte[w*h*4];r.Render(v);r.CopyPixels(a,w*4,0);return a;
        }
        static byte[] Pixels(int w,int h,Action<DC> draw){
            var v=new DrawingVisual();using(var d=v.RenderOpen())draw(d);
            return Pixels(v,w,h);
        }
        static int Islands(byte[] rgba,int w,int h){
            // Ignore translucent ground shadows, subpixel antialiasing and
            // a few tiny decorative marks. A detached paw is a large island.
            var buf=new int[w*h];int big=0;
            for(int k=0;k<w*h;k++){
                if(rgba[k*4+3]<128)continue;
                int start=0,end=1;buf[0]=k;rgba[k*4+3]=0;
                while(start<end){
                    int u=buf[start++],x=u%w,y=u/w;
                    for(int i=-1;i<=1;i++)for(int j=-1;j<=1;j++){
                        if(x+i<0 || y+j<0 || x+i>=w || y+j>=h)continue;
                        int t=u+i+j*w;
                        if(rgba[t*4+3]<128)continue;
                        rgba[t*4+3]=0;buf[end++]=t;
                    }
                }
                if(end>=127)big++;
            }
            return big;
        }
        static void Poses(){
            for(int i=0;i<Friends.Styles.Length;i++){
                double far=0,large=0;
                for(int j=0;j<=160;j++){
                    double u=j/160.0;
                    var v=new DrawingVisual();
                    using(var d=v.RenderOpen())Friends.Icon(d,i,0,0,1,u,1,u*4.2,1);
                    var r=v.ContentBounds;far=Math.Max(far,Extent(r));
                    if(!Friends.Full(i)){
                        using(var d=v.RenderOpen())Friends.Stage(d,i,0,0,1,u,u*3.15,true);
                        large=Math.Max(large,Extent(v.ContentBounds));
                    }
                }
                Check(far<=33 && large<=180,Friends.Names[i]+" clipped "+far+" "+large);
                // Compare actual desktop-sized icons, not just their labels.
                var a=Pixels(66,66,d=>Friends.Icon(d,i,33,33,1,0,0,0,0));
                var b=Pixels(66,66,d=>Friends.Icon(d,i,33,33,1,1,0,0,0));
                int diff=0;
                for(int n=0;n<a.Length;n+=4){
                    if(Math.Abs(a[n]-b[n])+Math.Abs(a[n+1]-b[n+1])+Math.Abs(a[n+2]-b[n+2])+Math.Abs(a[n+3]-b[n+3])>78)diff++;
                }
                Check(diff>142,"Weak icon difference "+i+" "+diff);
                if(i==0 || i==1 || i==2 || i==4){
                    for(int j=0;j<=72;j++){
                        double u=j/72.0;
                        var pixels=Pixels(360,360,d=>Friends.Stage(d,i,180,180,1,u,u*3.15,true));
                        int count=Islands(pixels,360,360);
                        Check(count==1,Friends.Names[i]+" disconnected silhouette "+u+" islands "+count);
                    }
                }
                Console.WriteLine("PASS {0} icon {1:F2}/33, stage {2:F1}/180, changed pixels {3}",Friends.Styles[i],far,large,diff);
            }
        }
        static double Extent(Rect r){
            if(r.IsEmpty)return 0;
            return Math.Max(Math.Max(-r.X,-r.Y),Math.Max(r.Right,r.Bottom));
        }
        static void Guard(int index,int width,int height,double scale){
            var area=new Box(-1614,77,width,height);
            var a=new Box(area.X+width/4,area.Y+height*3/5,width/2,height/6);
            var b=new Box(area.X+width/3,area.Y+height*4/9,width/3,height/10);
            var map=new EditMap(new[]{a,b},new[]{a,b},a);
            var chart=new ChartFace{Screen=area,Shield=map,StyleId=Friends.Styles[index],Width=width/scale,Height=height/scale,Demo=false};
            chart.Measure(new Size(chart.Width,chart.Height));chart.Arrange(new Rect(0,0,chart.Width,chart.Height));
            foreach(double u in new[]{.28,.73,1.0}){
                chart.Progress=u;chart.Time=u*Friends.Duration(index,true,false);chart.Alpha=1;
                chart.InvalidateVisual();chart.Arrange(new Rect(0,0,chart.Width,chart.Height));chart.UpdateLayout();
                var rgba=Pixels(chart,width,height,scale);
                int leaked=0;
                foreach(var r in map.Active){
                    var clip=EditMap.Local(area,r);
                    for(int y=clip.Top+1;y<clip.Bottom-1;y++)for(int x=clip.Left+1;x<clip.Right-1;x++)
                        if(rgba[4*(y*width+x)+3]!=0)leaked++;
                }
                Check(leaked==0,"Draft or IME obscured "+index+" "+u+" ("+leaked+" px)");
                foreach(int x in new[]{2,width-3})foreach(int y in new[]{2,height-3})
                    Check(rgba[4*(y*width+x)+3]>247,"Unpainted edge "+index+" "+width+"x"+height);
            }
            chart.ClearMask();Friends.DropPaint();
            Check(Friends.ReadyPlates==0,"Old scenery held after close");
        }
        static void Paint(int role){
            int w=896,h=504;
            double u=.864,time=Friends.Duration(role,true,false)*u;
            var path=Pixels(w,h,d=>Friends.WideFrame(d,role,w,h,u,time));
            Pixels(w,h,d=>Friends.WideFrame(d,role,w,h,u,time,1.45));
            int plates=3;
            int i=0;while(i<300 && Friends.ReadyPlates<plates){Thread.Sleep(10);i++;}
            Check(Friends.ReadyPlates==plates,"Background cache "+role);
            var baked=Pixels(w,h,d=>Friends.WideFrame(d,role,w,h,u,time,1.45));
            long difference=0;int alpha=0;
            for(int j=0;j<path.Length;j++){
                difference+=Math.Abs(path[j]-baked[j]);
                if((j&3)==3 && baked[j]<252)alpha++;
            }
            double mean=difference/(double)path.Length;
            Check(mean<2.9 && alpha<.01*w*h,"Background became blurry or incomplete "+mean+" "+alpha);
            Console.WriteLine("PASS {0} cached and vector mean channel difference {1:0.###}/255",Friends.Styles[role],mean);
            Friends.DropPaint();
        }
        static void Sound(){
            var full=HolidayCue.Fragment(HolidayCue.Original,0);
            Check(full.Length==1113644,"Embedded holiday score");
            foreach(bool slow in new[]{false,true}){
                double len=Friends.Duration(Friends.Noel,false,slow);
                var trim=HolidayCue.Fragment(len,0);
                int a=44+4*(int)Math.Round(48000*HolidayCue.Chime);
                int b=44+4*(int)Math.Round(48000*(HolidayCue.Chime-HolidayCue.Cue(len)));
                int bad=0;for(int j=-6000;j<6000;j++)if(trim[b+j]!=full[a+j])bad++;
                Check(bad==0,"Holiday cue shifted");
                Check(Math.Abs((b-44)/(192000.0*len)-HolidayCue.Chime/5.8)<.00004,"Star chime");
                Check(trim[44]==0 && trim[trim.Length-1]==0,"Clipped phrase");
                var tail=HolidayCue.Fragment(len,.52);
                Check(tail.Length==trim.Length-99840,"Resume at original sample");
            }
            using(var t=new HolidayCue()){
                foreach(int k in new[]{0,2,3,9,10,11,12})Check(!t.Play(k,true,5.8,0) && !t.Engaged,"Other theme made sound");
                Check(!t.Play(Friends.Noel,false,5.8,0) && !t.Engaged,"Mute");
                Check(!t.Play(Friends.Noel,true,11.6,0) && !t.Engaged,"Half speed");
            }
            Console.WriteLine("PASS PCM chime sync, short/slow, pause offsets, muted and other themes");
        }
        [STAThread]static int Main(string[] args){
            try{
                if(Array.IndexOf(args,"--sound")>=0){Sound();return 0;}
                if(Array.IndexOf(args,"--scene")<0){
                    Poses();Sound();
                }
                for(int k=Friends.Noel;k<=Friends.Noel;k++){
                    Guard(k,768,432,1);
                    Guard(k,432,792,1.5);
                    Guard(k,1014,396,1.25);
                    Paint(k);
                }
                Console.WriteLine("PASS "+checks+" conditions. Centered artwork, icon bounds and protected edits. No capture or playback.");
                return 0;
            }catch(Exception e){Console.WriteLine("FAIL "+e);return 1;}
            finally{Friends.DropPaint();}
        }
    }
}