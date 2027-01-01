// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Text;
namespace YiShi {
    internal static class Preview {
        public static byte[] Paint(int w,int h,double dpi,Action<DrawingContext> draw){
            var v=new DrawingVisual();using(var d=v.RenderOpen())draw(d);
            var target=new RenderTargetBitmap(Win.Px(w*dpi),Win.Px(h*dpi),96*dpi,96*dpi,PixelFormats.Pbgra32);
            target.Render(v);return Bytes(target);
        }
        public static byte[] Bytes(BitmapSource target){
            var png=new PngBitmapEncoder(); png.Frames.Add(BitmapFrame.Create(target));
            using(var ms=new MemoryStream()){png.Save(ms);return ms.ToArray();}
        }
        public static void Icon(){
            var sizes=new[]{16,20,24,32,40,48,64,96,128,256};
            using(var stream=File.Create("src/wand.ico"))
            using(var writer=new BinaryWriter(stream)){
                writer.Write((short)0);writer.Write((short)1);writer.Write((short)sizes.Length);
                int pos=6+16*sizes.Length;
                var images=new byte[sizes.Length][];
                for(int k=0;k<sizes.Length;k++){
                    int n=sizes[k];var img=Paint(52,52,n/52.0,delegate(DrawingContext d){Emblem.Draw(d,26,26,52);});images[k]=img;
                    writer.Write((byte)(n%256));writer.Write((byte)(n%256));writer.Write((short)0);writer.Write((short)1);writer.Write((short)32);
                    writer.Write(img.Length);writer.Write(pos);pos+=img.Length;
                }
                foreach(var img in images)writer.Write(img);
            }
        }
        [STAThread]static void Main(){
            Console.OutputEncoding=new UTF8Encoding(false);
            Icon();
            PanelStudy.Render("tests");
            File.Copy("tests/main.png","tests/menu.png",true);
            File.Copy("tests/writing.png","tests/write.png",true);
            File.WriteAllBytes("tests/art.png",Paint(640,336,1.6,delegate(DrawingContext d){
                d.DrawRectangle(Ink.Fade(.5,"18192B","484C78","EFEBFB"),null,new Rect(0,0,640,336));
                Magic.Draw(d,Magic.WandId,170,168,.92,.42,.83,0);
                Magic.Wand(d,170,168,1,false,0,.42,1);
                Magic.Wand(d,390,75,1,false,0,.2,0);
                Magic.Wand(d,390,166,1,true,0,.3,0);
                Magic.Wand(d,390,255,1.5,false,1,.2,1);
                Magic.Wand(d,532,165,3,false,0,.2,0);
            }));
        }
    }
}
