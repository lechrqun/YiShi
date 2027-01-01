// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Box=System.Drawing.Rectangle;
using P=System.Windows.Point;
namespace YiShi {
    class Proof {
        public static Frame FrameFromPng(byte[] png){
            using(var ms=new MemoryStream(png)){
                var dec=new PngBitmapDecoder(ms,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
                var im=new FormatConvertedBitmap(dec.Frames[0],PixelFormats.Bgra32,null,0);
                byte[] pix=new byte[im.PixelHeight*im.PixelWidth*4];im.CopyPixels(pix,im.PixelWidth*4,0);
                return new Frame(new Box(0,0,im.PixelWidth,im.PixelHeight),pix);
            }
        }
        static void Scene(DrawingContext d,Result r,double k,bool show,bool chart,bool dark){
            DemoScene.Draw(d,false,k);
            if(show){
                d.PushTransform(new ScaleTransform(1/k,1/k));TranslationFace.Draw(d,r,dark);d.Pop();
            }
            if(chart)Magic.Draw(d,Magic.TaoId,332,218,.94,.84,.97,0);
            Magic.Button(d,Magic.TaoId,606,106,1,show,0,.3,chart?1:0);
        }
        [STAThread]static void Main(string[] args){
            Console.OutputEncoding=new UTF8Encoding(false);
            const int w=DemoScene.W,h=DemoScene.H;
            double k=1.5;
            var raw=Preview.Paint(w,h,k,d=>DemoScene.Draw(d,false,k));
            var frame=FrameFromPng(raw);
            using(var engine=new LocalEngine()){
                var pipe=new Pipeline(engine);
                var result=pipe.Translate(frame,"en","zh",false,CancellationToken.None,null);
                Console.WriteLine("{0} translated: {1}",result.Labels.Count,String.Join(" ",result.Labels.Select(r=>r.Value)));
                File.WriteAllBytes("docs/overlay.png",Preview.Paint(w,h,k,d=>Scene(d,result,k,true,false,false)));
                File.WriteAllBytes("docs/overlay-dark.png",Preview.Paint(w,h,k,d=>Scene(d,result,k,true,false,true)));
                File.WriteAllBytes("docs/casting.png",Preview.Paint(w,h,k,d=>Scene(d,result,k,false,true,false)));
                File.WriteAllBytes("docs/example.png",Preview.Paint(1388,476,k,delegate(DrawingContext d){
                    d.DrawRectangle(Ink.Fade(.5,"16192E","383F68","20233F"),null,new Rect(0,0,1388,476));
                    for(int i=0;i<2;i++){
                        d.PushTransform(new TranslateTransform(20+684*i,20));
                        d.PushClip(new RectangleGeometry(new Rect(0,0,w,h),15,15));
                        Scene(d,result,k,i==1,false,false);d.Pop();d.Pop();
                    }
                }));
            }
        }
    }
}
