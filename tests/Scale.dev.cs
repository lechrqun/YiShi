// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.IO;
using Box=System.Drawing.Rectangle;
namespace YiShi {
    // Synthetic OCR crops deliberately omit a few columns of antialiasing.
    // All coordinates are physical pixels, including on a left-hand display.
    internal static class ScaleTest {
        static int failures;
        static void Expect(bool ok,string name){
            Console.WriteLine((ok?"PASS  ":"FAIL  ")+name);
            if(!ok)failures++;
        }
        static Box Bounds(Frame s,int top,int bottom,bool light){
            int l=s.Width,t=s.Height,r=0,b=0;
            for(int y=top;y<bottom;y++)for(int x=0;x<s.Width;x++){
                int pixel=s.Data[(s.Width*y+x)*4+1];
                if(light?pixel>218:pixel<52)continue;
                l=Math.Min(l,x);t=Math.Min(t,y);r=Math.Max(r,x+1);b=Math.Max(b,y+1);
            }
            if(l>=r || t>=b)throw new Exception("Empty text row");
            return Box.FromLTRB(l,t,r,b);
        }
        static void Test(double k,bool light){
            var words=new[]{"Draft history","Review the latest changes.","Confirm the release date.",
                "Check the installation instructions.","We can walk through the details together.","Last updated"};
            var targets=new[]{"草稿历史","查看最近的更改。","确认发布日期。","查看安装说明。","我们可以一起过一遍细节。","最近更新"};
            string key=k.ToString("F2")+" "+(light?"paper":"night")+" ";
            var bytes=Preview.Paint(474,250,k,d=>{
                d.DrawRectangle(Ink.B(light?"FCFCFC":"252525"),null,new Rect(0,0,474,250));
                for(int i=0;i<words.Length;i++)
                    DemoScene.Text(d,words[i],31,25+40*i,i==0?25:i==5?13:16,light?"192936":"F0F2F1",i==0,k);
            });
            var f=Proof.FrameFromPng(bytes);
            var lines=new List<Row>();var source=new Box[words.Length];
            for(int i=0;i<words.Length;i++){
                var r=Bounds(f,Win.Px((5+40*i)*k),Win.Px((45+40*i)*k),light);source[i]=r;
                lines.Add(new Row(Box.FromLTRB(r.Left+i%2,r.Top+(i%3==0?1:0),r.Right-1,r.Bottom-i%2),words[i]));
            }
            LineFit.Prepare(f,lines);
            Expect(lines.Count==words.Length,key+"all rows measured");
            if(lines.Count!=words.Length)return;
            var fits=lines.Select(row=>row.Fit).ToArray();
            Console.WriteLine("  em "+String.Join(" ",fits.Select(p=>p.Em))+" | x "+String.Join(" ",fits.Select(p=>p.Anchor)));
            var body=fits.Skip(1).Take(4).ToArray();
            Expect(body.Max(p=>p.Em)-body.Min(p=>p.Em)<=.5 && body.All(r=>r.Em>=k*14.4 && r.Em<=k*17.65),key+"body type size");
            Expect(body.All(p=>p.Anchor==body[0].Anchor) && Math.Abs(body[0].Anchor-k*31)<2*k,key+"same left edge");
            Expect(fits[0].Em>body[0].Em*1.22 && fits[5].Em<body[0].Em,key+"type hierarchy");
            Expect(Enumerable.Range(0,words.Length).All(i=>fits[i].Slot.Contains(source[i])),key+"all original ink covered");
            lines.Reverse();LineFit.Prepare(f,lines);lines.Reverse();
            Expect(Enumerable.Range(0,words.Length).All(i=>lines[i].Fit.Slot==fits[i].Slot &&
                lines[i].Fit.Cy==fits[i].Cy && lines[i].Fit.Bold==fits[i].Bold &&
                lines[i].Fit.Em==fits[i].Em), key+"independent of detection order");
            var page=new Result{Target="zh",Area=new Box(-f.Width,93,f.Width,f.Height)};
            for(int i=0;i<words.Length;i++)page.Labels.Add(new Label(lines[i],targets[i]));
            var one=page.Labels[2].Rect;one.Offset(page.Area.Location);
            var shield=EditMap.Empty.Including(one);
            var image=Proof.FrameFromPng(Preview.Paint(f.Width,f.Height,1,d=>TranslationFace.Draw(d,page,false,shield)));
            bool clipped=true;int changes=0;
            for(int y=0;y<f.Height;y++)for(int x=0;x<f.Width;x++){
                if(image.Data[(y*f.Width+x)*4+3]==0)continue;
                changes++;
                if(!fits.Any(p=>p.Slot.Contains(x,y)) || page.Labels[2].Rect.Contains(x,y))clipped=false;
            }
            Expect(changes>100 && clipped,key+"negative display origin, protected row and strict clipping");
        }
        [STAThread]static int Main(){
            foreach(var k in new[]{1.0,1.25,1.5,1.75,2.0})
                foreach(var paper in new[]{true,false})Test(k,paper);
            int[] widths={399,410,158};
            var chinese="你可以在这里查看最近的更改，并为下次会议准备好材料。";
            var en="We can review this plan together and prepare for the next meeting.";
            var a=LineBreaks.Flow(chinese,widths);var b=LineBreaks.Flow(en,widths);
            Expect(String.Concat(a)==chinese && a.All(s=>s.Length>0 && !"，。".Contains(s[0])),"Chinese punctuation and content");
            Expect(String.Join(" ",b)==en && b.All(s=>s.Length>0),"English word boundaries and content");
            var rows=new List<Row>{
                new Row(new Box(21,12,407,20),"The following information will be useful"),
                new Row(new Box(21,38,319,20),"when preparing for the meeting."),
                new Row(new Box(560,12,190,20),"Change details")};
            foreach(var row in rows)row.Fit=new LineFit{Ink=row.Rect,Slot=row.Rect};
            var parts=Block.Layout(rows,"en");
            var p=parts.First();p.Output=chinese;
            var result=p.Labels().ToArray();
            Expect(parts.Count==2 && result.Length==2 && result[0].Rect==rows[0].Rect &&
                result[1].Rect==rows[1].Rect && String.Concat(result.Select(l=>l.Value))==chinese,
                "Translated paragraph flows back to original rows, excluding adjacent column");
            return failures;
        }
    }
}
