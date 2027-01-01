// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Threading;
using Box=System.Drawing.Rectangle;
namespace YiShi {
    internal static class FullSceneProof {
        static int n;
        static void Ok(bool value,string label){
            if(!value)throw new InvalidOperationException(label);
            File.AppendAllText("scene.log","PASS "+label+"\n");n++;
        }
        static byte[] Draw(ChartFace f,EditMap map,string save){
            f.Shield=map;f.InvalidateVisual();
            f.Measure(new Size(f.Width,f.Height));f.Arrange(new Rect(0,0,f.Width,f.Height));f.UpdateLayout();
            int w=(int)f.Width,h=(int)f.Height;
            var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            bmp.Render(f);var data=new byte[w*h*4];bmp.CopyPixels(data,4*w,0);
            if(save!=null){
                var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
                using(var stream=File.Create(save))png.Save(stream);
            }
            return data;
        }
        [STAThread] static int Main(string[] args){
            try{
                File.WriteAllText("scene.log","");
                ResourceStore.Install(ResourceStore.Item("pet9"),args[0],CancellationToken.None,p=>{});
                var method=typeof(ChartFace).GetMethod("Holes",BindingFlags.NonPublic|BindingFlags.Instance);
                var screen=new Box(-1920,75,1920,1080);
                var r=new Box(-1220,1008,795,62);
                var shield=new EditMap(new[]{r},new[]{r},Box.Empty);
                var face=new ChartFace{Screen=screen,Shield=shield,Width=1280,Height=720,Slow=true,Alpha=1};
                foreach(var id in Magic.Styles){
                    face.StyleId=id;
                    var clip=method.Invoke(face,null);
                    Ok((clip==null)==Magic.FullScreen(id),"cutout policy "+id);
                }
                Ok(Magic.Styles.Count(Magic.FullScreen)==6,"six full effects");
                face.StyleId=Friends.Styles[Friends.Noel];
                foreach(double t in new[]{.17,.5,.88,1.0}){
                    face.Progress=t;face.Time=t*4.52;
                    Draw(face,EditMap.Empty,null);Draw(face,EditMap.Empty,null);
                    var clean=Draw(face,EditMap.Empty,null);
                    var test=Draw(face,shield,t==.88?"圣诞礼物-输入框覆盖.png":null);
                    int differences=0;
                    for(int yy=620;yy<666;yy++)for(int xx=459;xx<1005;xx++)
                        for(int c=0;c<4;c++)if(test[4*(1280*yy+xx)+c]!=clean[4*(1280*yy+xx)+c])differences++;
                    File.AppendAllText("scene.log","Editor area byte differences: "+differences+" Full scene equal: "+test.SequenceEqual(clean)+"\n");
                    Ok(differences==0,"identical paint over editor with and without input focus "+t);
                    byte min=255;
                    for(int y=621;y<665;y++)for(int x=466;x<998;x++)min=Math.Min(min,test[4*(1280*y+x)+3]);
                    Ok(min>=254,"input area wholly painted "+t+" min alpha="+min);
                    Ok(shield.Active[0]==r && shield.Blocks(screen,EditMap.Local(screen,r)),"separate OCR protection still in effect");
                }
                face.StyleId=Magic.OriginId;
                Ok(method.Invoke(face,null)!=null,"floating style keeps editor unobstructed");
                File.AppendAllText("scene.log","PASS "+n+" checks, synthetic editor only, no desktop pixels\n");return 0;
            }catch(Exception ex){File.AppendAllText("scene.log",ex.ToString());return 1;}
        }
    }
}
