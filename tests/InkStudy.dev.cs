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
    internal static class InkStudy {
        static string[] Selected={Magic.LineId,Magic.ChalkId,Magic.OriginId};
        static void Tile(DC d,int size,string id,double p,double t,double fade){
            bool night=id==Magic.ChalkId;
            d.DrawRectangle(Ink.B(night?"0B0B0B":"F2F2F0"),null,new Rect(0,0,size,size));
            d.PushOpacity(1-fade);
            Magic.Draw(d,id,size/2,size/2,size/355.0,t,p,0);
            d.Pop();
        }
        static void Sheet(DC d,int size,double[] seq,int count){
            for(int row=0;row<seq.Length;row++)for(int i=0;i<count;i++){
                d.PushTransform(new TranslateTransform(i*size,row*size));
                Tile(d,size,Selected[i],seq[row],seq[row]*3,0);
                d.Pop();
            }
        }
        static void Movie(string ff){
            const int size=350,w=1050,h=350,rate=24;
            const string args=@"-filter_complex ""split[a][b];[a]palettegen=max_colors=156:stats_mode=full:reserve_transparent=0[p];[b][p]paletteuse=dither=none:diff_mode=rectangle"" -loop 0";
            string flag="-hide_banner -loglevel error -f rawvideo -pix_fmt bgra -video_size "+w+"x"+h+" -framerate "+rate+" -i pipe:0 -an "+args+" -y docs/brushwork.gif";
            var start=new ProcessStartInfo(ff,flag){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true};
            var pixels=new byte[w*h*4];var target=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            using(var proc=Process.Start(start)){
                for(int i=0;i<114;i++){
                    double sec=i/(double)rate;
                    double p=Win.Limit((sec-.054)/3.48,0,1),fade=Win.Limit((sec-4.155)/.54,0,1);
                    var v=new DrawingVisual();
                    using(var d=v.RenderOpen()){
                        for(int j=0;j<Selected.Length;j++){
                            d.PushTransform(new TranslateTransform(j*size,0));
                            Tile(d,size,Selected[j],p,sec,fade*fade*(3-2*fade));
                            d.Pop();
                        }
                    }
                    target.Render(v);target.CopyPixels(pixels,w*4,0);
                    proc.StandardInput.BaseStream.Write(pixels,0,pixels.Length);
                }
                proc.StandardInput.Close();proc.WaitForExit();if(proc.ExitCode!=0)throw new Exception("Encoder failed");
            }
        }
        [STAThread]static void Main(string[] args){
            File.WriteAllBytes("tests/silk.png",Preview.Paint(1480,740,1,d=>Sheet(d,740,new[]{1.0},2)));
            File.WriteAllBytes("tests/silk-proof.png",Preview.Paint(1050,1400,1,d=>Sheet(d,350,new[]{.21,.47,.68,1},3)));
            File.WriteAllBytes("docs/brushwork.png",Preview.Paint(1470,490,1,d=>Sheet(d,490,new[]{1.0},3)));
            if(args.Length>0)Movie(args[0]);
        }
    }
}