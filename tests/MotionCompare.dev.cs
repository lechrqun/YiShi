// SPDX-License-Identifier: GPL-3.0-only
// Local album quality proof using the owner's supplied frames only. No capture or audio.
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
namespace YiShi{
    internal static class MotionCompare{
        static double Smooth(double x){x=Math.Min(1,Math.Max(0,x));return x*x*(3-2*x);}
        static double Limit(double v,double size){return Math.Max(size*.5,Math.Min(1-size*.5,v));}
        static int[] Box(MotionStrip motion){
            var data=motion.ReadFrame(motion.Active);int left=1440,right=0,top=1440;
            for(int j=3;j<data.Length;j+=4)if(data[j]>80){
                int x=(j/4)%1440,y=(j/4)/1440;
                left=Math.Min(left,x);right=Math.Max(right,x);top=Math.Min(top,y);
            }
            return new[]{(left+right)/2,top};
        }
        [STAThread] static int Main(string[] args){
            if(!Package.Preview||!File.Exists("compare-test.tag")||args.Length<4||File.Exists(args[3]))return 9;
            using(var log=new StreamWriter("compare.log",false,Encoding.UTF8){AutoFlush=true})try{
                var op=new ProcessStartInfo(args[2],"-hide_banner -nostdin -loglevel error -n -f rawvideo -pix_fmt bgra -s 1920x1080 -framerate 24 -i pipe:0 -an -vf scale=in_range=pc:out_range=tv:out_color_matrix=bt709,format=yuv420p -colorspace bt709 -color_primaries bt709 -color_trc bt709 -c:v libx264 -threads 5 -preset veryfast -crf 15 -movflags +faststart \""+args[3]+"\""){UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true};
                var pixels=new byte[1920*1080*4];
                using(var ff=Process.Start(op)){
                    try{
                        int start=args.Length==5?Int32.Parse(args[4]):20;if(start<20||start>28)return 9;
                        for(int id=start;id<=(args.Length==5?start:28);id++){
                            var old=MotionStrip.FindAt(args[0],id);var hd=MotionStrip.FindAt(args[1],id);
                            if(old==null||hd==null||old.Side!=720||hd.Side!=1440||hd.Count!=120||old.Count!=120||old.Name!=hd.Name||hd.Seconds!=5)throw new Exception("source");
                            var box=Box(hd);
                            for(int f=0;f<120;f++){
                                double a=Smooth((f-28)/36.0)*(1-Smooth((f-99)/20.0)),sz=1-.59*a;
                                var v=new DrawingVisual();RenderOptions.SetBitmapScalingMode(v,BitmapScalingMode.HighQuality);
                                using(var d=v.RenderOpen()){
                                    d.DrawRectangle(Ink.B("EEF3F9"),null,new Rect(0,0,1920,1080));
                                    double x=Limit(.5+(box[0]/1440.0-.5)*a,sz);
                                    double y=Limit(.5+(box[1]/1440.0+.136-.5)*a,sz);
                                    for(int j=0;j<2;j++){
                                        d.PushClip(new RectangleGeometry(new Rect(960*j,0,960,960)));
                                        d.DrawImage(j==0?old.Decode(f):hd.Decode(f),new Rect(960*j+480-x*960/sz,480-y*960/sz,960/sz,960/sz));
                                        d.Pop();
                                    }
                                    d.DrawRectangle(Ink.B("CEDAE7"),null,new Rect(959,0,2,960));
                                    d.DrawRectangle(Ink.B("101C31"),null,new Rect(0,960,1920,120));
                                    d.DrawRectangle(Ink.B("317ACF"),null,new Rect(0,960,1920.0*(f+1)/120,5));
                                    Ink.Txt(d,"原画册",48,1020,30,"B6C5DA",true,1);
                                    Ink.Txt(d,"720 × 720",204,1020,30,"FAFAFA",true,1);
                                    Ink.Txt(d,(id-19).ToString("00")+"  /  09      "+hd.Name,784,1020,31,"F1F7FC",true,1);
                                    Ink.Txt(d,"高清画册",1509,1020,30,"73E8C9",true,1);
                                    Ink.Txt(d,"1440 × 1440",1684,1020,30,"FFFFFF",true,1);
                                }
                                var frame=new RenderTargetBitmap(1920,1080,96,96,PixelFormats.Pbgra32);frame.Render(v);
                                frame.CopyPixels(pixels,1920*4,0);
                                ff.StandardInput.BaseStream.Write(pixels,0,pixels.Length);
                                if(f%16==0)GC.Collect();
                            }
                            log.WriteLine("PASS "+id+" 120 matched frames at 24 fps");
                        }
                    }finally{ff.StandardInput.Close();}
                    ff.WaitForExit();if(ff.ExitCode!=0)return ff.ExitCode;
                }
                log.WriteLine("PASS "+(args.Length==5?120:1080)+" private source frames, paired");return 0;
            }catch(Exception e){log.WriteLine(e);return 4;}
        }
    }
}
