// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Diagnostics;
using DC=System.Windows.Media.DrawingContext;
namespace YiShi {
    internal static class MoonFilm {
        const int W=1600,H=900;
        static readonly string[] ids={Magic.MoonId,Magic.RiverId};
        static readonly double[] frames={.212,.456,.533,.67,.817,1};
        static string sentence;
        static double S(double x){x=Win.Limit(x,0,1);return x*x*(3-2*x);}
        static void Sheet(DC d){
            int w=650,h=362;
            for(int i=0;i<frames.Length;i++)for(int j=0;j<2;j++){
                double x=j*w,y=i*h;
                d.PushTransform(new TranslateTransform(x,y));
                d.DrawRectangle(Ink.B(j==0?"12141C":"E9E8E6"),null,new Rect(0,0,w,h));
                Panorama.Draw(d,ids[j],w,h,frames[i],frames[i]*4.1,0);
                d.Pop();
            }
        }
        static void Panel(DC d,string id,double t,int w,int h,bool gif){
            bool blue=id!=Magic.RiverId,second=!gif && t>=6;
            double sec=second?t-6.49:t-.13;
            double span=second?1.33:4.1,hold=second?.114:.86,outro=second?.365:.72;
            double p=Win.Limit(sec/span,0,1),fade=Win.Limit((sec-span-hold)/outro,0,1);
            double read=S((sec-1.33)/.111)*(1-S((sec-3.15)/.29));
            string baseColor=blue?"06101F":"F3F2F0",title=blue?"E7F0F9":"1C1D1B",detail=blue?"8DAEC6":"575B5B";
            d.DrawRectangle(Ink.B(baseColor),null,new Rect(0,0,w,h));
            d.PushTransform(new ScaleTransform((double)w/W,(double)h/H));
            if(!gif){
                Emblem.Draw(d,98,83,47);
                Ink.Txt(d,"一式",138,82,23,title,true,1);
                Ink.Txt(d,"YiShi",195,83,17,detail,false,1);
            }
            if(second){
                var f=Ink.Words("The moon is beautiful tonight.",57,Ink.B(title),false,1,new FontFamily("Georgia,Times New Roman"));
                d.DrawText(f,new Point(800-f.Width/2,442-f.Height/2));
                if(read>0){
                    d.PushOpacity(read);
                    d.DrawRectangle(Ink.B(baseColor),null,new Rect(800-f.Width/2-1,442-f.Height/2-1,f.Width+2,f.Height+2));
                    Ink.Center(d,sentence,800,441,49,title,false,1);d.Pop();
                }
                Ink.Center(d,"轻快   /   英语  →  简体中文",800,815,20,detail,false,1);
            }else if(!gif){
                string theme=Magic.StyleName(id);var brush=new FontFamily("华文行楷,STXingkai,KaiTi,Microsoft YaHei UI");
                for(int n=0;n<theme.Length;n++){
                    var c=Ink.Words(theme[n].ToString(),87,Ink.B(title),false,1,brush);
                    d.DrawText(c,new Point(186-c.Width*.5,433+(n-(theme.Length-1)*.5)*92-c.Height/2));
                }
                Ink.Center(d,"右键悬浮球    /    外观与贴边    /    "+theme,800,820,20,detail,false,1);
            }
            d.Pop();
            Panorama.Draw(d,id,w,h,p,Math.Max(0,sec),fade);
            if(!gif){
                double u=second?S((sec-1.33)/.41)*(1-S((sec-3.15)/.29)):S((p-.84)/.129)*(1-S((sec-5.22)/.364));
                Magic.SwitchIcon(d,id,w*.914,h*.522,second?1.34:1.66,u,0,t,0);
            }
        }
        static void Movie(string ff,string id,string targetFile,bool gif){
            int w=gif?736:W,h=gif?414:H,rate=gif?24:60;
            string args=gif?@"-filter_complex ""split[a][b];[a]palettegen=max_colors=239:stats_mode=diff:reserve_transparent=0[p];[b][p]paletteuse=dither=none:diff_mode=rectangle"" -loop 0"
                          :"-c:v libx264 -crf 15 -preset veryfast -threads 5 -pix_fmt yuv420p -movflags faststart";
            string flag="-hide_banner -loglevel error -f rawvideo -pix_fmt bgra -video_size "+w+"x"+h+" -framerate "+rate+" -i pipe:0 -an "+args+" -y "+targetFile;
            var start=new ProcessStartInfo(ff,flag){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true};
            var pixels=new byte[w*h*4];var target=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            using(var proc=Process.Start(start)){
                int n=rate*(gif?6:10);
                for(int i=0;i<n;i++){
                    var v=new DrawingVisual();
                    using(var d=v.RenderOpen())Panel(d,id,i/(double)rate,w,h,gif);
                    target.Render(v);target.CopyPixels(pixels,w*4,0);
                    proc.StandardInput.BaseStream.Write(pixels,0,pixels.Length);
                }
                proc.StandardInput.Close();proc.WaitForExit();if(proc.ExitCode!=0)throw new Exception("Encoder failed");
            }
        }
        [STAThread]static void Main(string[] args){
            if(args.Length>1 && args[1]=="--mirror"){
                string id=Magic.MirrorId;
                Panorama.Prepare(id);
                using(var engine=new LocalEngine())sentence=engine.Draft("The moon is beautiful tonight.","en","zh");
                if(String.IsNullOrWhiteSpace(sentence))throw new Exception("Missing sample translation");
                Console.WriteLine("Sample: "+sentence);
                File.WriteAllBytes("docs/mirror.png",Preview.Paint(W,H,1,d=>Panel(d,id,4.44,W,H,false)));
                Movie(args[0],id,"docs/mirror.mp4",false);
                Movie(args[0],id,"tests/mirror.gif",true);
                Panorama.Shutdown();return;
            }
            foreach(var id in ids)Panorama.Prepare(id);
            File.WriteAllBytes("tests/fullscreen-proof.png",Preview.Paint(1300,2172,1,Sheet));
            MoonTide.Snapshot=Xuan.Snapshot=false;
            File.WriteAllBytes("tests/lake.png",Preview.Paint(W,H,1,d=>Panorama.Draw(d,Magic.MoonId,W,H,1,4.25,0)));
            File.WriteAllBytes("tests/river.png",Preview.Paint(W,H,1,d=>Panorama.Draw(d,Magic.RiverId,W,H,1,4.25,0)));
            if(args.Length<1)return;
            if(args.Length>1 && args[1]=="--moon"){
                Movie(args[0],Magic.MoonId,"tests/enter-moon.gif",true);return;
            }
            if(args.Length>1 && args[1]=="--river"){
                Movie(args[0],Magic.RiverId,"tests/river-new.gif",true);
            }
            if(args.Length>1 && args[1]=="--short"){
                Movie(args[0],Magic.MoonId,"tests/moon-lake.gif",true);
                Movie(args[0],Magic.RiverId,"tests/river-scroll.gif",true);
                return;
            }
            using(var engine=new LocalEngine())sentence=engine.Draft("The moon is beautiful tonight.","en","zh");
            if(String.IsNullOrWhiteSpace(sentence))throw new Exception("Missing sample translation");
            Console.WriteLine("Sample: "+sentence);
            foreach(var id in ids){
                if(args.Length>1 && args[1]=="--river" && id!=Magic.RiverId)continue;
                if(args.Length>1 && args[1]=="--only-blue" && id!=Magic.MoonId)continue;
                string baseName=id==Magic.MoonId?"docs/moon":"docs/river";
                File.WriteAllBytes(baseName+".png",Preview.Paint(W,H,1,d=>Panel(d,id,4.44,W,H,false)));
                Movie(args[0],id,baseName+".mp4",false);
            }
        }
    }
}