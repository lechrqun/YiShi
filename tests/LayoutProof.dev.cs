// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Box=System.Drawing.Rectangle;

namespace YiShi {
    // Run WebChat first. Input files are a local HTML sample contained in
    // WebChat.cs and the matching rectangles returned by UI Automation.
    internal class LayoutProof {
        static int failed;
        static void Check(bool good,string name){
            Console.WriteLine((good?"PASS  ":"FAIL  ")+name);
            if(!good)failed++;
        }
        internal static unsafe Frame Masked(Frame source,EditMap mask){
            var f=new Frame(source.Area,(byte[])source.Data.Clone()){Shield=mask};
            fixed(byte* data=f.Data)Grabber.Mask((IntPtr)data,f.Area,mask);
            return f;
        }
        static byte[] Paint(Frame source,Result output,EditMap shield,bool original){
            var pic=BitmapSource.Create(source.Width,source.Height,96,96,PixelFormats.Bgra32,null,source.Data,source.Width*4);
            return Preview.Paint(source.Width,source.Height,1,delegate(DrawingContext d){
                if(original)d.DrawImage(pic,new Rect(0,0,pic.PixelWidth,pic.PixelHeight));
                TranslationFace.Draw(d,output,false,shield);
            });
        }
        static void CheckPixels(Frame input,Frame output,Result page,EditMap mask){
            int outOfBounds=0,different=0,blocked=0;
            var map=new bool[input.Width*input.Height];
            foreach(var lab in page.Labels){
                var r=Box.Intersect(lab.Rect,new Box(0,0,input.Width,input.Height));
                for(int y=r.Top;y<r.Bottom;y++)for(int x=r.Left;x<r.Right;x++)map[y*input.Width+x]=true;
                if(mask.Blocks(input.Area,r))blocked++;
            }
            for(int p=0;p<map.Length;p++){
                int i=p*4;
                if(output.Data[i]==input.Data[i] && output.Data[i+1]==input.Data[i+1] && output.Data[i+2]==input.Data[i+2])continue;
                different++;
                if(!map[p])outOfBounds++;
            }
            Check(different>400 && blocked==0,"Translation is visible and avoids every protected rectangle");
            Check(outOfBounds==0,"Pixels changed outside source rows = "+outOfBounds);
        }
        static void CheckType(Result page){
            var sorted=page.Labels.OrderBy(p=>p.Rect.Top).ToArray();
            var heading=sorted.OrderByDescending(r=>r.Fit.Em).First();
            var rest=sorted.Where(r=>r.Rect.Top>heading.Rect.Bottom).ToArray();
            Check(rest.Length==6,"The heading, paragraphs, list and footnote retain their rows");
            if(rest.Length!=6)return;
            var body=rest.Take(5).ToArray();
            var bullets=body.Skip(1).Take(3).ToArray();
            Check(body.Max(r=>r.Fit.Em)-body.Min(r=>r.Fit.Em)<=.51,"Body and list share a type size");
            Check(bullets.Select(r=>r.Fit.Anchor).Distinct().Count()==1 &&
                  bullets.All(r=>r.Rect.Left>body[0].Fit.Anchor+body[0].Fit.Em),
                  "Bullets remain in place and list text shares a left edge");
            Check(heading.Fit.Em>body[0].Fit.Em*1.3 && body[0].Fit.Em>rest[5].Fit.Em,
                  "Heading, body and metadata maintain their size hierarchy");
            var a=bullets[1].Fit.Cy-bullets[0].Fit.Cy;var b=bullets[2].Fit.Cy-bullets[1].Fit.Cy;
            Check(Math.Abs(a-b)<2,"List baselines preserve the source pitch");
        }
        internal static BitmapSource ImageOf(Frame f){
            return BitmapSource.Create(f.Width,f.Height,96,96,PixelFormats.Bgra32,null,f.Data,f.Width*4);
        }
        static void Compare(Frame a,Frame b){
            const int margin=32;
            int w=a.Width*2+margin*3,h=a.Height+114;
            File.WriteAllBytes("docs/chat.png",Preview.Paint(w,h,1,d=>{
                d.DrawRectangle(Ink.B("111312"),null,new Rect(0,0,w,h));
                for(int j=0;j<2;j++){
                    double x=margin+j*(margin+a.Width);
                    var title=j==0?"英文原文":"简体中文";
                    Ink.Txt(d,title,x+6,41,26,"EEEDE7",true,1);
                    Ink.Txt(d,j==0?"独立聊天样例":"输入框保留原文",x+146,42,21,"A4AAA6",false,1);
                    var box=new Rect(x,82,a.Width,a.Height);
                    d.PushClip(new RectangleGeometry(box,15,15));
                    d.DrawImage(ImageOf(j==0?a:b),box);d.Pop();
                    d.DrawRoundedRectangle(null,Ink.Pen("373A37",1),box,15,15);
                }
            }));
        }
        internal static EditMap FromSample(){
            var boxes=File.ReadAllLines("tests/state/chat-boxes.txt").Where(s=>s.Trim()!="").Select(s=>{
                var b=s.Split(' ').Select(Int32.Parse).ToArray();
                return new Box(b[0],b[1],b[2],b[3]);
            }).ToArray();
            return new EditMap(boxes,boxes,Box.Empty);
        }
        [STAThread]static int Main(string[] args){
            Console.OutputEncoding=new UTF8Encoding(false);
            var source=Proof.FrameFromPng(File.ReadAllBytes("tests/state/chat.png"));
            var mask=FromSample();
            Check(mask.Bounds.Length>=1,"Found input region from independent sample");
            var frame=Masked(source,mask);
            using(var e=new LocalEngine()){
                var pipe=new Pipeline(e);
                foreach(bool precise in new[]{false,true}){
                    string tag=precise?"precise":"native";
                    var rows=e.Read(frame,"en",precise);
                    Console.WriteLine(tag+" "+rows.Count+" source rows");
                    foreach(var row in rows)Console.WriteLine("{0} {1}",row.Rect,row.text);
                    Check(rows.All(r=>!r.text.ToLowerInvariant().Contains("draft")),"Draft excluded before text recognition");
                    var res=pipe.Translate(frame,"en","zh",precise,CancellationToken.None,null);
                    Check(res.Labels.Count>=7,"Message list visible after translation");
                    foreach(var label in res.Labels)Console.WriteLine("  {0} {1} {2} {3} {4}",label.Rect,label.Fit.Em,label.Fit.Cy,label.TextColor,label.Value);
                    var overlay=Paint(source,res,mask,true);
                    File.WriteAllBytes("tests/chat-"+tag+".png",overlay);
                    var output=Proof.FrameFromPng(overlay);
                    CheckPixels(source,output,res,mask);CheckType(res);
                    if(precise)Compare(source,output);
                    var rect=res.Labels.First().Rect;
                    var expanded=mask.Including(rect);
                    var only=Proof.FrameFromPng(Paint(source,res,expanded,false));
                    bool empty=true;
                    for(int y=rect.Y;y<rect.Bottom;y++)for(int x=rect.X;x<rect.Right;x++)
                        if(only.Data[(y*only.Width+x)*4+3]!=0)empty=false;
                    Check(empty,"Late result rejected after input region expands");
                }
            }
            return failed;
        }
    }
}
