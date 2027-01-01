// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Box=System.Drawing.Rectangle;
using DC=System.Windows.Media.DrawingContext;
using P=System.Windows.Point;
namespace YiShi {
    // All names and wallpaper are generated test fixtures. No user files,
    // screen pixels or clipboard operations are required.
    internal static class DesktopProof {
        static int failed;
        static void Check(bool ok,string message){
            if(!ok)failed++;
            Console.WriteLine((ok?"PASS  ":"FAIL  ")+message);
        }
        static string[] samples={"New folder","新建文件夹","Downloads","Travel Photos","Blender 4.5","Documents",
            "一式 YiShi","Meeting Notes","Screenshots","Setup.exe","Project Files","Music",
            "New folder (2)","设计资料","Vacation Photos","Report.docx","Shared Files","Recycle Bin"};
        static void Folder(DC d,double x,double y,int i){
            d.PushTransform(new TranslateTransform(x,y));
            Ink.Shape(d,"M-23,-10 Q-23,-15 -19,-15 L-6,-15 -1,-11 18,-11 Q21,-11 21,-8 L21,14 -23,14Z",
                Ink.Fade(1.57,"FFCB51","E38920","CE7720"),Ink.Pen("7C694306",.8));
            Ink.Rounded(d,new Rect(-20,-8,39,17),1.8,Ink.B("FFFDF0"),null);
            Ink.Shape(d,"M-23,-5 L1,-5 6,-9.4 21,-9.4 Q23,-9.4 23,-7 L22,14 Q22,17 19,17 L-19,17 Q-22,17 -22,14Z",
                Ink.Fade(1.49,"FFF0A0","FFD34C","F6AD33"),Ink.Pen("8ED99621",.69));
            if(i==4 || i==9 || i==15){
                d.DrawEllipse(Ink.B("F8FCFF"),Ink.Pen("92CFE1",1),new P(13,10),9.6,9.6);
                Ink.Center(d,i==4?"B":i==9?"EN":"W",13,9.7,9,"294C9A",true,1);
            }
            d.Pop();
        }
        internal static byte[] Draw(int w,int h,double k,DesktopTiles cells){
            return Preview.Paint(w,h,k,d=>{
                d.DrawRectangle(Ink.Fade(.84,"103E73","17559E","4E7BBB","1E3059"),null,new Rect(0,0,w,h));
                Ink.Shape(d,"M0,207 Q144,85 285,221 T680,137 L680,420 0,420Z",Ink.Fade(1.4,"53AEE4FF","041E488F"),null);
                Ink.Shape(d,"M0,273 C124,234 130,90 350,114 S480,232 680,243 L680,410 0,410Z",Ink.Fade(1.3,"45D9F6FF","12055A8F"),null);
                for(int i=0;i<samples.Length;i++){
                    int col=i%6,row=i/6;
                    double cx=57+col*84,y=12+row*98;
                    Folder(d,cx,y+24,i);
                    string name=samples[i];
                    var full=Ink.Words(name,12,Brushes.White,false,k);
                    string[] parts=full.Width<73.5?new[]{name}:LineBreaks.Flow(name,new[]{69,62});
                    int grid=Win.Px(98*k);
                    var rect=new Box(Win.Px((cx-38)*k),Win.Px(y*k),Win.Px(76*k),Win.Px((53+16*parts.Length)*k));
                    var tile=DesktopTiles.Geometry(rect,grid,k);tile.Name=name;cells.Items.Add(tile);
                    for(int n=0;n<parts.Length;n++){
                        string text=parts[n];double baseline=y+61+n*16;
                        var word=Ink.Words(text,12,Brushes.White,false,k);
                        var p=new P(cx-word.Width*.5,baseline-word.Height*.5);
                        var shadow=word.BuildGeometry(p);
                        d.DrawGeometry(null,Ink.Pen("91122438",2.1),shadow);d.DrawText(word,p);
                    }
                }
            });
        }
        static byte[] Composite(byte[] png,Frame raw,Result page){
            var back=BitmapSource.Create(raw.Width,raw.Height,96,96,PixelFormats.Bgra32,null,raw.Data,raw.Width*4);
            return Preview.Paint(raw.Width,raw.Height,1,d=>{
                d.DrawImage(back,new Rect(0,0,raw.Width,raw.Height));
                if(page!=null)TranslationFace.Draw(d,page,false);
            });
        }
        static void Run(Pipeline engine,double k,bool precise){
            int w=534,h=311;
            var cells=new DesktopTiles();
            var input=Draw(w,h,k,cells);
            var f=Proof.FrameFromPng(input);
            bool record=k==1.5 && precise;
            if(record){
                File.WriteAllBytes("tests/desk-input.png",input);
                var baseline=engine.Translate(f,"en","zh",precise,CancellationToken.None,null);
                Console.WriteLine("Former OCR: "+String.Join(" / ",baseline.Labels.Select(l=>l.Value)));
                File.WriteAllBytes("tests/desk-before.png",Composite(input,f,baseline));
            }
            f.Tiles=cells;
            var result=engine.Translate(f,"en","zh",precise,CancellationToken.None,null);
            string[] names=result.Labels.Select(l=>l.Value).ToArray();
            Console.WriteLine("{0}x {1} labels: {2}",k,precise?"precise":"Windows",String.Join(" / ",names));
            Check(names.Contains("新建文件夹") && names.Contains("下载") && names.Contains("文档") && names.Contains("新建文件夹 (2)"),"Single and double-line captions; numbered copies");
            Check(result.Labels.All(l=>l.Fit.Desktop!=null && cells.Items.Any(i=>i.Caption==l.Rect)),"All translated glyphs stay in a native caption");
            Check(!result.Labels.Any(l=>cells.Items.Any(i=>i.Caption==l.Rect && (i.Name.Contains(".") || i.Name.Any(c=>c>=0x3400)))),"No program, extension or mixed CJK label translated");
            Check(result.Labels.Count==12,"12 translatable folder names, no fragments or icon text");
            var composed=Composite(input,f,result);
            if(record)File.WriteAllBytes("tests/desk-after.png",composed);
            var dst=Proof.FrameFromPng(composed);
            var control=Proof.FrameFromPng(Composite(input,f,null));
            int stray=0;
            for(int y=0;y<f.Height;y++)for(int x=0;x<f.Width;x++){
                int i=4*(y*f.Width+x);
                if((control.Data[i]!=dst.Data[i] || control.Data[i+1]!=dst.Data[i+1] || control.Data[i+2]!=dst.Data[i+2]) &&
                    !result.Labels.Any(l=>l.Rect.Contains(x,y)))stray++;
            }
            Check(stray==0,"Outside pixels unchanged "+stray);
            var protectedBox=cells.Items[0].Caption;
            f.Shield=new EditMap(new[]{protectedBox},new[]{protectedBox},Box.Empty);
            var renamed=engine.Translate(f,"en","zh",precise,CancellationToken.None,null);
            Check(!renamed.Labels.Any(l=>l.Rect.IntersectsWith(protectedBox)),"Active rename excluded");
        }
        [STAThread]static int Main(string[] args){
            Console.OutputEncoding=new UTF8Encoding(false);
            using(var device=new LocalEngine()){
                var p=new Pipeline(device);
                Run(p,1.5,true);
                if(Array.IndexOf(args,"--all")>=0){
                    Run(p,1,false);Run(p,1.25,true);Run(p,1.5,false);Run(p,2,true);
                }
            }
            return failed;
        }
    }
}