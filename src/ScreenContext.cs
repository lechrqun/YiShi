// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Box=System.Drawing.Rectangle;

namespace YiShi {
    // Inspect the original ink. English-only OCR can discard the entire
    // Chinese part of a line and return just the examples between its words.
    internal static class ScreenContext {
        static readonly Regex Cjk=new Regex(@"[\u3040-\u30ff\u3400-\u9fff\uac00-\ud7af]");
        static readonly Regex Identifier=new Regex(@"(?i)^(?:[\w.-]*[a-z0-9]_[a-z0-9][\w.-]*|(?:[A-Z]\s+)?(?:codex|github|gitlab|vs\s*code|chatgpt)[ _.-]+(?:work|dev|workspace|projects?)|(?:gpt|claude|gemini|llama|qwen|deepseek|mistral|grok)[ -.v]*[0-9][0-9a-z.-]*(?:\s+[a-z0-9-]+){0,3})$");
        static readonly Regex Word=new Regex("[a-zA-Z]+");
        static readonly Regex Ui=new Regex(@"(?i)^(?:copy|cancel|open|paste|cut|undo|redo|file|edit|view|home|next|skip|add|back|save|save as|help|find|search|new|close|ok|settings|print|run|start|stop|send|more|play|download|share|follow)$");
        // System OCR can put adjacent terms of a single expression in separate
        // boxes. Join only explicit connectors, on the same line and across
        // less than one space. Do this before fits and text protection.
        internal static void Stitch(List<Row> rows,string lang){
            if(lang!="en"||rows.Count<2)return;
            var order=rows.Where(x=>x.w>0&&x.h>0&&!string.IsNullOrWhiteSpace(x.text)).OrderBy(x=>x.x).ToList();
            var consumed=new HashSet<Row>();
            for(int i=0;i<order.Count;i++){
                var a=order[i];if(consumed.Contains(a))continue;
                for(int j=i+1;j<order.Count;j++){
                    var b=order[j];int gap=b.x-a.Rect.Right;
                    if(gap>a.h*.74)break;
                    if(gap<0||consumed.Contains(b)||b.h<a.h*.57||b.h>a.h*1.5||
                       Math.Abs((a.y+a.h*.5)-(b.y+b.h*.5))>Math.Max(a.h,b.h)*.29)continue;
                    var left=a.text.TrimEnd();var right=b.text.TrimStart();
                    if(left.Length+right.Length>=450)break;
                    if(!(Regex.IsMatch(left,@"[a-zA-Z0-9)]\s+[+&•·]$")&&Regex.IsMatch(right,@"^[A-Za-z0-9]")||
                        Regex.IsMatch(left,@"\d\s*%$")&&Regex.IsMatch(right,@"(?i)^(?:left|remaining|used|off)\b")||
                        Regex.IsMatch(left,@"[a-zA-Z0-9]\.$")&&Regex.IsMatch(right,@"(?i)^(?:com|org|net|dev|me|ai|io|cn)/")))break;
                    var box=Box.Union(a.Rect,b.Rect);
                    a.text=left+(left.EndsWith(".")?"":" ")+right;
                    a.x=box.X;a.y=box.Y;a.w=box.Width;a.h=box.Height;consumed.Add(b);
                    if(b.confidence>0)a.confidence=a.confidence>0?Math.Min(a.confidence,b.confidence):b.confidence;
                }
            }
            rows.RemoveAll(consumed.Contains);
        }
        // A system reader may drop a bare percentage and retain "left"
        // plus the adjacent gauge icon. Repair *only* a matching usage row
        // with evidence from the pixels. Never infer a value from its peers.
        internal static void ReadMeters(Frame f,List<Row> rows,string a,string b,LocalEngine engine){
            if(a!="en"||!Language.Chinese(b)||!ResourceStore.Has("ocr-en"))return;
            var limits=rows.Where(x=>Regex.IsMatch(x.text??"", @"(?i)\b(?:daily|weekly|monthly|\d+\s*h)\s+limit\b")).ToList();
            if(limits.Count==0)return;
            var broken=rows.Where(r=>r.h>=7&&r.h<=50&&r.w<r.h*8 &&
                 Regex.IsMatch((r.text??"").Trim(),@"(?i)^(?:left|used|remaining)(?:\s*.{1,3})?$")&&
                 limits.Any(t=>t.Rect.Right<r.x&&r.x-t.x<r.h*38&&Math.Abs(r.y-t.y)<r.h)).Take(12).ToList();
            if(broken.Count==0)return;
            var regions=broken.Select(row=>Box.Intersect(new Box(0,0,f.Width,f.Height),
                new Box(row.x-row.h*5,row.y-row.h/2,row.w+row.h*6,row.h*2))).ToList();
            int width=regions.Max(p=>p.Width)+24,height=regions.Sum(p=>p.Height+20);
            if(width<=24||height>1536)return;
            var raw=new byte[width*height*4];
            int start=10;
            foreach(var p in regions){
                for(int i=0;i<p.Height;i++)
                    Buffer.BlockCopy(f.Data,4*((p.Y+i)*f.Width+p.X),raw,4*((start+i)*width+12),4*p.Width);
                start+=p.Height+20;
            }
            List<Row> pass;
            try{pass=engine.Read(new Frame(new Box(0,0,width,height),raw),a,true);}
            catch(OperationCanceledException){throw;}catch{return;}
            start=10;
            for(int j=0;j<regions.Count;j++){
                var p=regions[j];var old=broken[j]; int offset=start;start+=p.Height+20;
                var options=pass.Where(x=>x.y+x.h/2>=offset&&x.y+x.h/2<offset+p.Height&&x.confidence>=.86).ToList();
                if(options.Count!=1)continue;
                var hit=options[0];
                var m=Regex.Match(hit.text.Trim(),@"(?i)^((?:100|\d{1,2})(?:[.,]\d+)?)\s*%\s*(left|remaining|used)\b(?:\s*[@Oo0©ⓘ])?$");
                if(!m.Success||!old.text.Trim().StartsWith(m.Groups[2].Value,StringComparison.OrdinalIgnoreCase))continue;
                var region=hit.Rect;region.Offset(p.Left-12,p.Top-offset);region=Box.Intersect(region,p);
                if(region.IsEmpty||!region.Contains(old.x+old.h/2,old.y+old.h/2))continue;
                if(rows.Any(r=>r!=old&&r.Rect.IntersectsWith(region)&&!Regex.IsMatch(r.text,@"^[\d.,% ]+$")))continue;
                rows.RemoveAll(r=>r!=old&&r.Rect.IntersectsWith(region)&&Regex.IsMatch(r.text,@"^[\d.,% ]+$"));
                old.text=m.Groups[1].Value+"% "+m.Groups[2].Value;old.confidence=hit.confidence;
                old.x=region.X;old.y=region.Y;old.w=region.Width;old.h=region.Height;
            }
        }
        static bool Meter(Row row,List<Row> rows){
            return row.confidence>=.86 && Regex.IsMatch(row.text.Trim(),@"(?i)^(?:100|\d{1,2})(?:[.,]\d+)?%\s*(?:left|used|remaining)$")
                && rows.Any(t=>t.Rect.Right<row.x&&row.x-t.x<row.h*38&&Math.Abs(t.y-row.y)<row.h&&
                    Regex.IsMatch(t.text,@"(?i)\b(?:daily|weekly|monthly|\d+\s*h)\s+limit\b"));
        }
        static bool Ink(Frame f,int x,int y,LineFit fit,int threshold){
            int i=(y*f.Width+x)*4;
            return Math.Abs(f.Data[i]-fit.Paper.B)+2*Math.Abs(f.Data[i+1]-fit.Paper.G)+Math.Abs(f.Data[i+2]-fit.Paper.R)>threshold;
        }
        // A dense square cluster has several independent horizontal AND
        // vertical strokes. Require another cluster nearby to distinguish
        // ordinary capitals and icons. All coordinates are frame-local.
        static int Dense(Frame f,LineFit fit,Box r,int size,int gate){
            if(r.Width<size*.9||r.Height<8)return 0;
            int count=0,last=-10000,begin=-1,t=r.Bottom,b=r.Top;
            for(int x=r.Left;x<=r.Right;x++){
                int low=r.Bottom,high=r.Top;
                if(x<r.Right)for(int y=r.Top;y<r.Bottom;y++){
                    if(!Ink(f,x,y,fit,gate))continue;
                    if(y<low)low=y;high=y+1;
                }
                if(low<high){
                    if(begin<0)begin=x;
                    t=Math.Min(t,low);b=Math.Max(b,high);continue;
                }
                if(begin<0)continue;
                int w=x-begin,h=b-t;
                if(h>=size*.7&&h<=size*1.65&&w>=h*.65&&w<=h*1.42){
                    int a=0,c=0;
                    for(int i=begin;i<x;i++){
                        int runs=0;bool prev=false;
                        for(int j=t;j<b;j++){bool on=Ink(f,i,j,fit,gate);if(on&&!prev)runs++;prev=on;}
                        a=Math.Max(a,runs);
                    }
                    for(int j=t;j<b;j++){
                        int runs=0;bool prev=false;
                        for(int i=begin;i<x;i++){bool on=Ink(f,i,j,fit,gate);if(on&&!prev)runs++;prev=on;}
                        c=Math.Max(c,runs);
                    }
                    if(a>=3&&c>=3&&a+c>=7){
                        if(count>0&&begin-last<=size*3)return 2;
                        last=x;count=1;
                    }
                }
                begin=-1;t=r.Bottom;b=r.Top;
            }
            return count;
        }
        static bool InlineBadge(Frame f,Row r){
            // Compare the most common neutral shade through the text with the
            // paper immediately above and below. Inline code has a subtle fill.
            if(r.h<8||r.h>60||r.w<r.h||r.y<r.h||r.y+2*r.h>=f.Height)return false;
            var band=new int[256];var paper=new int[256];
            for(int x=r.x+r.w/8;x<r.x+r.w*7/8;x+=2){
                for(int y=r.y+r.h/5;y<r.y+4*r.h/5;y+=2)band[f.Data[4*(y*f.Width+x)+1]]++;
                paper[f.Data[4*((r.y-r.h)*f.Width+x)+1]]++;
                paper[f.Data[4*((r.y+2*r.h)*f.Width+x)+1]]++;
            }
            int a=Array.IndexOf(band,band.Max()),b=Array.IndexOf(paper,paper.Max());
            return band[a]*3>=band.Sum()&&paper[b]*2>=paper.Sum()&&Math.Abs(a-b)>=7&&Math.Abs(a-b)<=55;
        }
        static bool Profile(Frame f,Row r,string text){
            // A compact identity next to an avatar, aligned to the foot of a sidebar.
            if(r.x>f.Width*.14||r.y<.87*f.Height||r.w>r.h*12||r.x<r.h||
               !Regex.IsMatch(text,@"^[\p{L}\d_.-]+(?: [\p{L}\d_.-]+){0,2}$")||Ui.IsMatch(text))return false;
            var ink=r.Fit.Ink;
            int h=Math.Max(9,ink.Height);
            int start=Math.Max(0,ink.Left-h*3),end=Math.Max(start,ink.Left-h/4);
            int n=0;
            for(int y=Math.Max(0,ink.Top-h/4);y<Math.Min(f.Height,ink.Bottom+h/4);y++)
            for(int x=start;x<end;x++)if(Ink(f,x,y,r.Fit,114))n++;
            return n>h*h*.36;
        }
        // Verify short fragments with a reader that can actually see Han.
        // Pack only the candidate bands into a bounded scratch frame. No screen
        // text, pixels or language data are retained across pages.
        internal static void Verify(Frame f,List<Row> rows,string a,string b,LocalEngine engine){
            if(a!="en"||!Language.Chinese(b))return;
            var candidates=rows.Where(r=>!r.Preserve&&r.Fit!=null&&r.Fit.Desktop==null&&
                !Meter(r,rows)&&r.h>=7&&r.h<=100&&r.w<=1600&&r.text.Length<=85&&
                (Word.Matches(r.text).Count<=4||r.confidence>0&&r.confidence<.85)&&
                ScreenWords.CanRead(r,a)).ToList();
            if(candidates.Count==0)return;
            var regions=new List<Box>();
            int total=0,width=0;
            foreach(var row in candidates.OrderBy(x=>x.y).ThenBy(x=>x.x)){
                var rect=Box.Intersect(new Box(0,0,f.Width,f.Height),Box.Inflate(row.Rect,row.h*11,Math.Max(7,row.h*3/4)));
                if(rect.IsEmpty)continue;
                int pos=regions.FindLastIndex(c=>c.IntersectsWith(rect)&&
                    Math.Abs(c.Top+c.Bottom-rect.Top-rect.Bottom)<=row.h&&Box.Union(c,rect).Width<2100);
                if(pos>=0){
                    total-=regions[pos].Height+12;
                    regions[pos]=rect=Box.Union(regions[pos],rect);
                }else regions.Add(rect);
                width=Math.Max(width,rect.Width);total+=rect.Height+12;
                if(total>2200)break;
            }
            if(width<=0||total<=0)return;
            byte[] raw=new byte[width*total*4];
            var bands=new List<Tuple<int,Box>>();int y=0;
            foreach(var p in regions){
                bands.Add(Tuple.Create(y,p));
                for(int i=0;i<p.Height;i++)
                    Buffer.BlockCopy(f.Data,4*((p.Y+i)*f.Width+p.X),raw,4*((y+i)*width),4*p.Width);
                y+=p.Height+12;
            }
            var strip=new Frame(new Box(0,0,width,total),raw);
            List<Row> verify=null;
            try{verify=SystemReader.Read(strip,"zh");}catch{}
            if(verify==null&&ResourceStore.Has("ocr-cjk")){
                try{verify=engine.Read(strip,"zh",true);}catch(OperationCanceledException){throw;}catch{}
            }
            if(verify==null)return;
            var spans=new List<Box>();
            foreach(var word in verify){
                if(Cjk.Matches(word.text).Count<2)continue;
                foreach(var band in bands){
                    int y0=band.Item1;
                    if(word.y+word.h/2<y0||word.y+word.h/2>=y0+band.Item2.Height)continue;
                    var span=word.Rect;
                    span.Offset(band.Item2.Left,band.Item2.Top-y0);spans.Add(span);break;
                }
            }
            for(int pass=0;pass<4;pass++){
                bool added=false;
                foreach(var r in candidates){
                    if(r.Preserve)continue;
                    bool badge=InlineBadge(f,r);
                    foreach(var span in spans){
                        var box=r.Rect;
                        int em=Math.Max(box.Height,span.Height);
                        int gap=Math.Max(box.Left-span.Right,span.Left-box.Right);
                        if(Math.Abs(box.Top+box.Bottom-span.Top-span.Bottom)>em*.90)continue;
                        if(gap>em*(badge?3.3:pass==0?1.28:2.1)||gap>0&&r.text.Length>25)continue;
                        r.Preserve=true;added=true;break;
                    }
                }
                if(!added)break;
                spans=candidates.Where(r=>r.Preserve&&r.text.Length<=22).Select(r=>r.Rect).ToList();
            }
        }
        internal static void Mark(Frame f,List<Row> rows,string lang){
            if(lang!="en")return;
            var bounds=new Box(0,0,f.Width,f.Height);
            var native=new List<Row>();
            var narrow=new List<Row>();
            foreach(var r in rows){
                var fit=r.Fit;
                if(fit==null||fit.Desktop!=null)continue;
                var s=r.text.Trim();
                if(Cjk.IsMatch(s)){native.Add(r);continue;}
                if(Meter(r,rows))continue;
                if(Identifier.IsMatch(s)||Profile(f,r,s)||
                   Regex.IsMatch(s,@"^[^a-zA-Z]{0,3}[a-zA-Z]{0,2}\s*[0-9IOlo]+[.·][0-9IOlo]+[.·][0-9IOlo]+\.?$")||
                   Regex.IsMatch(s,@"^(?:[a-zA-Z] )?[fliI]{3,6}$")){r.Preserve=true;continue;}
                if(!ScreenWords.CanRead(r,lang))continue;
                var words=Word.Matches(s);
                int n=words.Count;
                if(n>=5&&s.Length>=24&&s.Count(char.IsLower)>s.Length*.53)continue;
                var ink=Box.Intersect(bounds,fit.Ink);
                int h=ink.Height;
                if(h<8||h>110||ink.Width>3000)continue;
                int gate=Math.Max(48,(Math.Abs(fit.Paper.B-fit.Color.B)+2*Math.Abs(fit.Paper.G-fit.Color.G)+Math.Abs(fit.Paper.R-fit.Color.R))/4);
                int inside=Dense(f,fit,ink,h,gate);
                if(inside>=2){r.Preserve=true;native.Add(r);continue;}
                if(n>3||s.Length>26)continue;
                // A control isolated in a toolbar should still be translated.
                bool badge=InlineBadge(f,r);
                if(Ui.IsMatch(s)&&inside==0&&!badge)continue;
                int range=h*6;
                var left=Box.Intersect(bounds,new Box(ink.Left-range,ink.Top-h/3,range,h+h*2/3));
                var right=Box.Intersect(bounds,new Box(ink.Right,ink.Top-h/3,range,h+h*2/3));
                int near=Dense(f,fit,left,h,gate)+Dense(f,fit,right,h,gate);
                if(inside+near>=2||near>0&&badge){r.Preserve=true;native.Add(r);}
                else if(n<=2&&s.Length<=22)narrow.Add(r);
            }
            // Several inline code chips can appear in sequence. They share
            // a baseline with the surrounding explanation but not a glyph box.
            foreach(var r in narrow){
                var a=r.Fit.Ink;
                bool chip=InlineBadge(f,r);
                foreach(var p in native){
                    var b=p.Fit.Ink;
                    int em=Math.Max(a.Height,b.Height);
                    if(Math.Abs((a.Top+a.Bottom)-(b.Top+b.Bottom))>em*.72)continue;
                    int gap=Math.Max(b.Left-a.Right,a.Left-b.Right);
                    if(chip&&gap<em*72){r.Preserve=true;break;}
                    if(gap>em*10)continue;
                    if(gap<em*1.2||Dense(f,r.Fit,Box.Intersect(bounds,new Box(
                       Math.Min(b.Right,a.Right),Math.Max(0,a.Top-em/3),Math.Max(0,gap),a.Height+2*em/3)),a.Height,116)>0){
                        r.Preserve=true;break;
                    }
                }
            }
        }
    }
}
