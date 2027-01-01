// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.IO;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Box=System.Drawing.Rectangle;
using Color=System.Drawing.Color;
using FontFamily=System.Drawing.FontFamily;
using PixelFormat=System.Drawing.Imaging.PixelFormat;

namespace YiShi {
    internal static class OverlayQ {
        static void Check(bool ok,string id){if(!ok)throw new Exception(id);Console.WriteLine("PASS "+id);}
        static Frame Pixels(Bitmap b){
            var r=new Box(0,0,b.Width,b.Height);
            var data=b.LockBits(r,ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            byte[] bytes=new byte[b.Width*b.Height*4];try{Marshal.Copy(data.Scan0,bytes,0,bytes.Length);}finally{b.UnlockBits(data);}
            return new Frame(r,bytes);
        }
        static void Sample(LocalEngine engine,Frame f,bool fixture,string id){
            foreach(bool precise in new[]{false,true}){
                var rows=engine.Read(f,"en",precise);
                int old=rows.Count;
                LineFit.Prepare(f,rows);
                var pending=Block.Layout(rows,"en");
                var res=new Pipeline(engine).Translate(f,"en","zh",precise,CancellationToken.None,null);
                string method=precise?"model":"fast";
                Console.WriteLine(id+" "+method+" rows "+old+" eligible "+pending.Count+" labels "+res.Labels.Count);
                if(fixture){
                    foreach(var r in rows)Console.WriteLine("  "+r.text+" "+r.Rect+" "+r.confidence);
                    foreach(var v in res.Labels)Console.WriteLine(" -> "+v.Value+" "+v.Rect);
                    Check(res.Labels.All(l=>l.Rect.Y>=113 && l.Rect.Bottom<=211 && l.Rect.X>40),"protect symbols, title and mixed script");
                    Check(res.Labels.Any(l=>l.Rect.Y>=113 && l.Rect.Y<164),"keep real settings");
                }else{
                    Check(!res.Labels.Any(),"no paint in user crop "+id+" "+method);
                }
            }
        }
        static void Icon(bool dark){
            using(var b=new Bitmap(320,70,PixelFormat.Format32bppArgb)){
                using(var g=Graphics.FromImage(b))using(var font=new Font("Segoe UI",22,GraphicsUnit.Pixel))
                using(var pen=new System.Drawing.Pen(dark?Color.White:Color.Black,3))
                using(var ink=new SolidBrush(dark?Color.White:Color.Black)){
                    g.Clear(dark?Color.FromArgb(25,26,30):Color.White);
                    g.DrawEllipse(pen,9,20,21,21);
                    g.DrawString("Settings",font,ink,49,16);
                }
                var f=Pixels(b);
                foreach(var text in new[]{"O Settings","Settings","● Settings"}){
                    var row=new Row(new Box(7,17,129,29),text);
                    var rows=new List<Row>{row};LineFit.Prepare(f,rows);
                    Check(rows.Count==1&&row.Fit.Slot.Left>=46&&row.Fit.Ink.Left>=46&&row.text=="Settings","icon untouched "+text+" "+row.Fit.Slot);
                    var block=new Block(row){Target="zh",Output="设置"};
                    var res=new Result{Area=f.Area,Target="zh",Labels=block.Labels().ToList()};
                    var vis=new DrawingVisual();using(var dc=vis.RenderOpen())TranslationFace.Draw(dc,res,false);
                    var result=new RenderTargetBitmap(b.Width,b.Height,96,96,PixelFormats.Pbgra32);result.Render(vis);
                    byte[] bytes=new byte[f.Data.Length];result.CopyPixels(bytes,b.Width*4,0);
                    int count=0;
                    for(int y=0;y<b.Height;y++)for(int x=0;x<b.Width;x++){
                        if(bytes[4*(x+y*b.Width)+3]==0)continue;
                        if(x<46 || x>147)throw new Exception("paint outside text");
                        count++;
                    }
                    Check(count>100,"paint only inside label");
                }
            }
        }
        [STAThread]public static int Main(string[] args){
            try{
                if(!File.Exists("preview.tag")||args.Length<1)return 2;
                Locations.PointTo(AppDomain.CurrentDomain.BaseDirectory,args[0]);
                var bad=new[]{"O","Q","0","%","Dot","O Dot","◎ Dot","dot.","I Python ($$)","Python","Python3","仿真Python上机模拟考试","I Python S","$ $","Ola","I","○ ○"};
                var good=new[]{"Open","Open file","Paste","Save","Yes","OK","Next","Read aloud","The total is $29.99","Install Python to continue.","Turn off the light.","A file is missing."};
                Func<string,bool> read=s=>ScreenWords.CanRead(new Row(new Box(0,0,Math.Max(18,s.Length*10),s=="Ola"?100:18),s),"en");
                foreach(var v in bad)if(read(v))throw new Exception("leak "+v);
                foreach(var v in good)if(!read(v))throw new Exception("rejected "+v);
                Check(true,"17 protected source patterns, 12 positive controls");
                foreach(var v in new[]{"I","$","I Python ($$)","欧拉","O",".","$$测试","测试￥"})if(ScreenWords.CanPaint("Sample",v,"zh"))throw new Exception("leak out "+v);
                Check(ScreenWords.CanPaint("Price $12","价格 $12","zh")&&ScreenWords.CanPaint("Search","搜索","zh"),"noise rejected, money preserved");
                Icon(false);Icon(true);
                using(var engine=new LocalEngine()){
                    if(args.Length==2){
                        using(var src=new Bitmap(args[1])){
                            if(src.Width<1800||src.Height<1340)throw new Exception("user image dimensions");
                            double sx=src.Width/2560.0,sy=src.Height/1600.0;
                            foreach(var spec in new[]{new[]{12,174,184,51},new[]{9,1240,354,46}}){
                                var r=new Box((int)(spec[0]*sx),(int)(spec[1]*sy),(int)(spec[2]*sx),(int)(spec[3]*sy));
                                using(var part=src.Clone(r,PixelFormat.Format32bppArgb))
                                    Sample(engine,Pixels(part),false,spec[0]==12?"Dot":"Python");
                            }
                        }
                    }
                    using(var bmp=new Bitmap(646,322,PixelFormat.Format32bppArgb)){
                        using(var g=Graphics.FromImage(bmp))using(var font=new Font("Microsoft YaHei UI",21,GraphicsUnit.Pixel))
                        using(var pen=new System.Drawing.Pen(Color.Black,2))using(var ink=new SolidBrush(Color.Black)){
                            g.Clear(Color.White);
                            g.DrawEllipse(pen,15,19,20,20);
                            g.DrawString("Dot",font,ink,53,12);
                            g.DrawString("仿真Python上机模拟考试",font,ink,15,66);
                            g.DrawEllipse(pen,13,125,20,20);
                            g.DrawString("Settings",font,ink,54,117);
                            g.DrawString("Save changes",font,ink,54,169);
                            g.DrawEllipse(pen,13,224,80,80);
                            g.DrawString("I Python ($$)",font,ink,174,255);
                        }
                        Sample(engine,Pixels(bmp),true,"fixture");
                    }
                }
                return 0;
            }catch(Exception err){Console.WriteLine(err);return 1;}
        }
    }
}
