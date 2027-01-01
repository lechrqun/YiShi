// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace YiShi {
    internal static class FriendStudy {
        internal static void Save(string to,int width,int height,Action<DrawingContext> draw){
            var visual=new DrawingVisual();
            using(var dc=visual.RenderOpen())draw(dc);
            var t=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            t.Render(visual);var encoder=new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(t));
            using(var f=File.Create(to))encoder.Save(f);
        }
        internal static void Row(DrawingContext d,int start,double sec,bool paired,double top){
            string bg=start==3?"F4F3ED":start==0?"FCF4E9":"F2F2FC";
            string text=start==3?"263D39":start==0?"59362A":"464067";
            string sub=start==3?"698075":start==0?"97705D":"7C76A0";
            d.PushTransform(new TranslateTransform(0,top));
            d.DrawRectangle(Ink.B(bg),null,new Rect(0,0,1440,500));
            Ink.Txt(d,Friends.Groups[start/3],56,54,29,text,true,1);
            Ink.Txt(d,"一式    /    "+(paired?"悬浮图标":"出场动作"),1204,54,19,sub,false,1);
            for(int i=0;i<3;i++){
                int k=start+i;double cx=258+i*462;
                var tile=new Rect(cx-216,103,432,354);
                Ink.Rounded(d,tile,28,Ink.B("FFFFFF"),Ink.Pen("0F493932",1));
                if(paired){
                    Friends.Icon(d,k,cx-99,247,3,0,0,0,0);
                    Friends.Icon(d,k,cx+99,247,3,1,0,0,0);
                    var line=Ink.Pen(sub,2.3);
                    Ink.Line(d,line,cx-11,247,cx+11,247);Ink.Line(d,line,cx+5,240,cx+12,247);Ink.Line(d,line,cx+5,254,cx+12,247);
                }else{
                    double p=Math.Max(0,Math.Min(1,(sec-i*.08)/3.15));
                    double fade=Math.Max(0,Math.Min(1,(sec-3.67-i*.08)/.42));
                    d.PushOpacity(1-fade*fade*(3-2*fade));
                    Friends.Stage(d,k,cx,240,.84,p,sec);
                    d.Pop();
                }
                Ink.Center(d,Friends.Names[k]+"   ·   "+Friends.Endings[k],cx,364,23,text,true,1);
                Ink.Center(d,Friends.Tales[k],cx,408,18,sub,false,1);
            }
            d.Pop();
        }
        static void Motion(string ffmpeg,string dst){
            const int width=1440,height=1500,fps=48,frames=214;
            string flags="-loglevel error -hide_banner -f rawvideo -pixel_format bgra -video_size 1440x1500 -framerate 48 -i pipe:0 -an -c:v libx264 -crf 15 -preset veryfast -threads 4 -pix_fmt yuv420p -movflags faststart -y \""+dst+"\"";
            var start=new System.Diagnostics.ProcessStartInfo(ffmpeg,flags){UseShellExecute=false,RedirectStandardInput=true,CreateNoWindow=true};
            using(var child=System.Diagnostics.Process.Start(start)){
                var t=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
                var buf=new byte[width*height*4];
                for(int i=0;i<frames;i++){
                    var v=new DrawingVisual();
                    using(var d=v.RenderOpen()){
                        for(int band=0;band<3;band++)Row(d,band*3,i/(double)fps-band*.074,false,band*500);
                    }
                    t.Render(v);t.CopyPixels(buf,width*4,0);child.StandardInput.BaseStream.Write(buf,0,buf.Length);
                }
                child.StandardInput.Close();child.WaitForExit();
                if(child.ExitCode!=0)throw new IOException("Failed to encode motion sheet");
            }
        }
        static void Extents(){
            for(int kind=0;kind<Friends.Styles.Length;kind++){
                if(Friends.Full(kind))continue;
                double small=0,large=0;int worst=0;
                for(int i=0;i<=96;i++){
                    double p=i/96.0;
                    for(int mode=0;mode<2;mode++){
                        var v=new DrawingVisual();
                        using(var d=v.RenderOpen()){
                            if(mode==0)Friends.Icon(d,kind,0,0,1,p,1,2.8*p,1);
                            else Friends.Stage(d,kind,0,0,1,p,3.15*p);
                        }
                        var r=v.ContentBounds;if(r.IsEmpty)continue;
                        double mx=Math.Max(Math.Max(-r.X,-r.Y),Math.Max(r.Right,r.Bottom));
                        if(mode==0)small=Math.Max(small,mx);
                        else if(mx>large){large=mx;worst=i;}
                    }
                }
                if(small>33 || large>180)throw new Exception("Clipped illustration "+Friends.Styles[kind]);
                Console.WriteLine(Friends.Styles[kind]+" icon "+small.ToString("F1")+"/33 stage "+large.ToString("F1")+"/180 at "+worst);
            }
        }
        [STAThread]static void Main(string[] args){
            if(args.Length==0){Extents();return;}
            if(args.Length<2)throw new ArgumentException("Expected output directory and selection");
            string dir=args[0];Directory.CreateDirectory(dir);
            if(args[1]=="--render"){Motion(args[2],args[3]);return;}
            if(args[1]=="--check"){Extents();return;}
            int first=int.Parse(args[1]),n=int.Parse(args[2]);
            if(n==3 || n==9){
                Save(Path.Combine(dir,"pairs-"+first+".png"),1440,n/3*500,d=>{
                    for(int q=0;q<n/3;q++)Row(d,first+q*3,0,true,q*500);
                });
            }
            Save(Path.Combine(dir,"poses-"+first+".png"),1060,285*n,d=>{
                for(int j=0;j<n;j++){
                    int id=first+j;double y=285*(j+.5);
                    for(int q=0;q<3;q++){
                        double p=q==0?0:q==1?.515:1;
                        d.DrawRectangle(Ink.B(q==1?"20273C":q==2?"F6F0EB":"F6F8FA"),null,new Rect(265*q,y-142.5,265,285));
                        Friends.Icon(d,id,265*q+132,y,4.45,p,0,0,0);
                    }
                    d.DrawRectangle(Ink.B("FFFFFF"),null,new Rect(795,y-142.5,265,142.5));
                    d.DrawRectangle(Ink.B("2C3244"),null,new Rect(795,y,265,142.5));
                    for(int side=0;side<2;side++){
                        Friends.Icon(d,id,855+138*side,y-71,1,side,0,0,0);
                        Friends.Icon(d,id,855+138*side,y+70,1.65,side,0,0,0);
                    }
                }
            });
        }
    }
}
