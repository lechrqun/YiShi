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
using PixelFormat=System.Drawing.Imaging.PixelFormat;

namespace YiShi {
    internal static class ScreenT {
        static void Check(bool ok,string id){if(!ok)throw new Exception(id);Console.WriteLine("PASS "+id);}
        static void Geometry(){
            var wrap=new List<Row>{
                new Row(new Box(40,30,610,20),"I booked the train tickets online using my"),
                new Row(new Box(41,56,530,20),"American Express card and received the receipt."),
                new Row(new Box(38,100,98,19),"Pat Smith"),
                new Row(new Box(152,100,192,19),"@pat_99 · 10h"),
                new Row(new Box(40,140,205,20),"Send me a message."),
                new Row(new Box(720,150,98,19),"Tigers"),
                new Row(new Box(827,150,52,18),"12-5"),
                new Row(new Box(720,190,202,20),"@sample_2025"),
                new Row(new Box(40,173,60,20),"Grok")};
            var social=new List<Row>{
                new Row(new Box(32,8,140,21),"Alex Rodriguez"),
                new Row(new Box(244,10,90,20),"@example1"),
                new Row(new Box(32,70,160,21),"@example2"),
                new Row(new Box(638,64,97,19),"Example Topic"),
                new Row(new Box(638,95,60,17),"15,672"),
                new Row(new Box(638,160,105,19),"Another Name"),
                new Row(new Box(638,192,42,18),"200K"),
                new Row(new Box(32,118,230,19),"Send me a message.")};
            var body=Block.Layout(social,"en");
            Check(body.Count==1 && body[0].Input=="Send me a message.","account badges and aligned trend titles preserved");
            Check(!ScreenWords.CanPaint("It's time.","到了 It's time. 时间","zh"),"reject duplicated English clause");
            var items=Block.Layout(wrap,"en");
            Check(items.Count==2&&items[0].Count==2&&items[0].Input.Contains("my American")&&items[1].Input=="Send me a message.","join wrapped proper name, preserve profile and sports labels");
            Check(!LineBreaks.Legible("不应在很窄的单个按钮上显示这么长的译文",45,26,"zh"),"no compressed slivers");
            var lines=LineBreaks.Flow("一起努力，目标是 20 万粉丝，怎么样？",new[]{210,140});
            Check(lines.Any(s=>s.Contains("20 万粉丝")),"keep number with unit");
        }
        internal static Frame Pixels(Bitmap b){
            var r=new Box(0,0,b.Width,b.Height);
            var data=b.LockBits(r,ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
            byte[] bytes=new byte[b.Width*b.Height*4];try{Marshal.Copy(data.Scan0,bytes,0,bytes.Length);}finally{b.UnlockBits(data);}
            return new Frame(r,bytes);
        }
        static void Sample(LocalEngine engine,Frame f,bool precise){
            var rows=engine.Read(f,"en",precise);
            var id=precise?"fine":"fast";
            LineFit.Prepare(f,rows);
            var items=Block.Layout(rows,"en");
            var page=new Pipeline(engine).Translate(f,"en","zh",precise,CancellationToken.None,null);
            Console.WriteLine(id+" rows "+rows.Count+" eligible "+items.Count+" labels "+page.Labels.Count);
            using(var log=new StreamWriter(id+".txt",false,System.Text.Encoding.UTF8)){
                foreach(var r in rows.OrderBy(r=>r.y)) log.WriteLine("{0},{1} {2}x{3} {4:f2} {5} {6}",r.x,r.y,r.w,r.h,r.confidence,ScreenWords.CanRead(r,"en")?"+":"-",r.text);
                foreach(var item in items)log.WriteLine(">> {0} {1} {2}",item.Rect.Y,item.Count,item.Input);
                foreach(var t in page.Labels)log.WriteLine("=> {0},{1} {2}x{3} {4:f0} {5}",t.Rect.X,t.Rect.Y,t.Rect.Width,t.Rect.Height,t.Fit.Em,t.Value);
            }
            int width=f.Area.Width,height=f.Area.Height;
            var vis=new DrawingVisual();
            using(var dc=vis.RenderOpen()){
                var pic=BitmapSource.Create(width,height,96,96,PixelFormats.Bgr32,null,f.Data,width*4);
                dc.DrawImage(pic,new System.Windows.Rect(0,0,width,height));
                TranslationFace.Draw(dc,page,false);
            }
            var result=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);result.Render(vis);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(result));
            using(var stream=File.Create(id+".png"))png.Save(stream);
        }
        [STAThread]public static int Main(string[] args){
            try{
                if(args.Length!=2||!File.Exists("preview.tag")||!File.Exists(args[1]))throw new Exception("isolated input required");
                Geometry();
                Locations.PointTo(AppDomain.CurrentDomain.BaseDirectory,args[0]);
                using(var b=new Bitmap(args[1]))using(var engine=new LocalEngine()){
                    var f=Pixels(b);
                    foreach(bool precise in new[]{false,true})Sample(engine,f,precise);
                }
                return 0;
            }catch(Exception e){Console.WriteLine(e);return 1;}
        }
    }
}
