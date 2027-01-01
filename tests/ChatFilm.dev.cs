// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Box=System.Drawing.Rectangle;
namespace YiShi {
    // An entirely local demonstration: use the WebChat sample, real OCR and
    // text layout, the same chart and icon as the app, and scripted clicks.
    internal static class ChatFilm {
        const int rate=30;
        const double start=1.228,duration=2.72,stop=7.062;
        static double Ease(double x){x=Win.Limit(x,0,1);return x*x*(3-2*x);}
        static DrawingVisual Paint(Action<DrawingContext> action){
            var v=new DrawingVisual();using(var d=v.RenderOpen())action(d);return v;
        }
        static void Pointer(DrawingContext d,double x,double y,double t){
            double offset=(1-Ease((t-.27)/.78)+Ease((t-1.63)/.44)-Ease((t-6.08)/.86)+Ease((t-7.29)/.6));
            x-=71*offset;y+=198*offset;
            d.PushTransform(new TranslateTransform(x,y));
            foreach(double click in new[]{start,stop}){
                var u=Win.Limit((t-click)/.32,0,1);
                if(u>0 && u<1){
                    d.PushOpacity(.87*(1-u));
                    Ink.Ring(d,null,Ink.Pen("C6EDFF",2),43*Ease(u));
                    d.Pop();
                }
            }
            Ink.Shape(d,"M0 0 L3 26 L9 20 L15 32 L21 29 L15 17 L24 17 Z",Brushes.White,Ink.Pen("15191B",1.4));
            d.Pop();
        }
        [STAThread]static int Main(string[] args){
            var raw=Proof.FrameFromPng(File.ReadAllBytes("tests/state/chat.png"));
            var mask=LayoutProof.FromSample();
            if(mask.Bounds.Length==0 || raw.Width<600 || raw.Height<480)return 1;
            Result page;
            using(var engine=new LocalEngine())
                page=new Pipeline(engine).Translate(LayoutProof.Masked(raw,mask),"en","zh",true,CancellationToken.None,null);
            if(page.Labels.Count<7)return 2;
            var w=raw.Width&~1;var h=raw.Height&~1;
            var area=new Box(0,0,w,h);
            var src=LayoutProof.ImageOf(raw);
            var original=Paint(d=>d.DrawImage(src,new Rect(0,0,raw.Width,raw.Height)));
            var translated=Paint(d=>TranslationFace.Draw(d,page,false,mask));
            var chart=new ChartFace{Screen=area,StyleId=Magic.MoonId,Demo=false,Shield=mask,Width=w,Height=h};
            double x=w-62,y=h*.455;
            MoonTide.Snapshot=false;
            chart.Measure(new Size(w,h));chart.Arrange(new Rect(0,0,w,h));
            var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            var buf=new byte[w*h*4];long checkedPixels=0;
            bool export=args.Length>0 && File.Exists(args[0]);
            Process proc=null;
            if(export){
                string cmd="-hide_banner -loglevel error -f rawvideo -pix_fmt bgra -video_size "+w+"x"+h+
                    " -framerate "+rate+" -i pipe:0 -an -c:v libx264 -crf 15 -pix_fmt yuv420p -preset veryfast -threads 4 -movflags faststart -y docs/chat.mp4";
                proc=Process.Start(new ProcessStartInfo(args[0],cmd){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true});
            }
            try{
                for(int i=0;i<rate*8;i++){
                    if(!export && i!=0 && i!=67 && i!=86 && i!=119 && i!=124 && i!=153 && i!=221)continue;
                    double t=i/(double)rate,a=t-start;
                    bool shown=a>=duration && t<stop;
                    bmp.Render(original);
                    if(shown)bmp.Render(translated);
                    if(a>0 && a<duration+.114+.365){
                        chart.Time=a;chart.Progress=Win.Limit(a/duration,0,1);
                        chart.Alpha=1-Win.Limit((a-duration-.114)/.365,0,1);
                        chart.InvalidateVisual();chart.UpdateLayout();
                        bmp.Render(chart);
                    }
                    bmp.Render(Paint(d=>{
                        double active=Ease((a-duration)/.42)-Ease((t-stop)/.36);
                        double casting=Win.Limit((a+.015)*10,0,1)*(1-Ease((a-duration)/.17));
                        Magic.SwitchIcon(d,Magic.MoonId,x,y,1.43,active,0,t,casting);
                        Pointer(d,x+7,y+8,t);
                    }));
                    bmp.CopyPixels(buf,w*4,0);
                    foreach(var field in mask.Active){
                        var box=Box.Intersect(field,area);
                        for(int yy=box.Top+1;yy<box.Bottom-1;yy++)for(int xx=box.Left+1;xx<box.Right-1;xx++){
                            int c=4*(yy*w+xx),k=4*(yy*raw.Width+xx);
                            checkedPixels++;
                            if(buf[c]!=raw.Data[k] || buf[c+1]!=raw.Data[k+1] || buf[c+2]!=raw.Data[k+2])
                                throw new Exception("Covered draft at frame "+i+" pixel "+xx+","+yy);
                        }
                    }
                    if(i==67 || i==86 || i==119 || i==124 || i==153)
                        File.WriteAllBytes("tests/chatfilm-"+i+".png",Preview.Bytes(bmp));
                    if(export)proc.StandardInput.BaseStream.Write(buf,0,buf.Length);
                }
                Console.WriteLine("PASS Draft unchanged at {0} sampled pixels before encoding",checkedPixels);
            }finally{
                if(proc!=null){proc.StandardInput.Close();proc.WaitForExit();int result=proc.ExitCode;proc.Dispose();if(result!=0)throw new Exception("Encoder failed");}
                Panorama.Shutdown();
            }
            return 0;
        }
    }
}
