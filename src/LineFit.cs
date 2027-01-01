// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Media;
using Box=System.Drawing.Rectangle;

namespace YiShi {
    // A recognizer reports a crop, not a font or a baseline. Measure the
    // physical ink once, before translation or partial results can affect it.
    internal sealed class LineFit {
        internal Box Ink,Slot;
        internal DesktopCaption Desktop;
        internal SourceRun Original;
        internal Color Paper,Color;
        internal double Em,Cy;
        internal bool Bold;
        internal int Anchor,Align;
        double estimate,measuredCy;
        int iconFence;
        bool measuredBold;
        int core;
        static readonly Regex Descender=new Regex("[gjpqyQ,;]");
        static readonly Regex Ascender=new Regex("[A-Z0-9bdtfhkli!?:;]");
        static readonly Regex Latin=new Regex(@"^[\x20-\x7e\u00a0-\u024f\u1e00-\u1eff\u2010-\u206f]+$");
        static readonly Regex Marker=new Regex(@"^[•●▪◦‣·∙○◆▶►■▫☐✓✔]\s*");
        static int Diff(Color a,Color b){
            return Math.Abs(a.R-b.R)+2*Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B);
        }
        static int Diff(Frame f,int x,int y,Color color){
            int n=(y*f.Width+x)*4;
            return Math.Abs(f.Data[n]-color.B)+2*Math.Abs(f.Data[n+1]-color.G)+Math.Abs(f.Data[n+2]-color.R);
        }
        static int Border(Frame f,Box r,int step,Color bg){
            int start=step<0?r.Left-1:r.Right;
            for(int i=0;i<r.Height*3.8;i++){
                int x=start+i*step;
                if(x<0 || x>=f.Width)break;
                int n=0;
                for(int j=1;j<=5;j++)if(Diff(f,x,r.Y+j*r.Height/6,bg)>44)n++;
                if(n>=4)return i;
            }
            return -1;
        }
        static Box Probe(Frame f,Row row,List<Row> rows){
            var r=row.Rect;
            int xPad=Win.Clamp(Win.Px(r.Height*.31),3,20),yPad=Win.Clamp(Win.Px(r.Height*.42),3,25);
            int l=r.Left-xPad,t=r.Top-yPad,b=r.Bottom+yPad,z=r.Right+xPad;
            if(row.text.Length>=12&&row.text.IndexOf(' ')>0)z+=Math.Min(4,r.Height/6);
            foreach(var neighbor in rows){
                if(neighbor==row)continue;
                var q=neighbor.Rect;
                if(q.Right>r.Left && q.Left<r.Right){
                    if(q.Top>=r.Bottom)b=Math.Min(b,(q.Top+r.Bottom+1)/2);
                    if(q.Bottom<=r.Top)t=Math.Max(t,(q.Bottom+r.Top)/2);
                }
                if(q.Bottom>r.Top && q.Top<r.Bottom){
                    if(q.Left>=r.Right)z=Math.Min(z,(q.Left+r.Right+1)/2);
                    if(q.Right<=r.Left)l=Math.Max(l,(q.Right+r.Left)/2);
                }
            }
            return Box.Intersect(new Box(0,0,f.Width,f.Height),Box.FromLTRB(l,t,z,b));
        }
        // A dense, bold crop may have more ink than paper. Only reverse the
        // two colours when both surrounding horizontal edges independently
        // agree that the candidate foreground is the surrounding paper.
        void CheckPaper(Frame f,Box r){
            if(Color.A==0 || Diff(Paper,Color)<120 || r.Top<=1 || r.Bottom>=f.Height-1)return;
            int pad=Math.Max(2,Math.Min(10,r.Height/5));
            if(r.Top<pad||r.Bottom+pad>f.Height)return;
            foreach(int y in new[]{r.Top-pad,r.Bottom+pad-1}){
                int paper=0,ink=0,n=0;
                for(int x=r.Left;x<r.Right;x+=Math.Max(1,r.Width/64)){
                    if(Diff(f,x,y,Paper)<32)paper++;
                    if(Diff(f,x,y,Color)<32)ink++;
                    n++;
                }
                if(ink*5<n*4 || paper*6>n)return;
            }
            var old=Paper;Paper=Color;Color=old;
        }
        // A CJK source often needs extra space for alphabetic output. A row
        // may grow only into verified, same-colour blank pixels to its right.
        // Never grow through a neighbour, a protected field or an icon.
        internal void FitLatin(Frame f,List<Box> obstacles,string value){
            if(f==null || Align!=0 || Desktop!=null || String.IsNullOrEmpty(value) ||
               Slot.Width<Em*1.7 || Ink.Width<4 || Em<7 || Color.A==0 || Diff(Color,Paper)<90)return;
            int gap=Math.Max(2,Win.Px(Em*.23));
            int needed=Anchor+Win.Px(LineBreaks.Advance(value,Em)*1.04);
            if(needed<=Slot.Right)return;
            int limit=Math.Min(f.Width-Math.Min(Slot.Left,Win.Px(Em)),Math.Min(needed+gap,Slot.Right+Win.Px(Math.Min(Em*18,Slot.Width*2.1))));
            if(obstacles!=null)foreach(var o in obstacles){
                if(o.Top>=Slot.Bottom || o.Bottom<=Slot.Top || o==Slot)continue;
                if(o.Right<=Slot.Right)continue;
                limit=Math.Min(limit,o.Left);
            }
            int edge=Slot.Right;
            if(limit<=edge+gap)return;
            if(f.Shield.Blocks(f.Area,Box.FromLTRB(Slot.Left,Slot.Top,limit,Slot.Bottom))){
                int lo=edge,hi=limit;
                while(lo+1<hi){
                    int m=lo+(hi-lo)/2;
                    if(f.Shield.Blocks(f.Area,Box.FromLTRB(Slot.Left,Slot.Top,m,Slot.Bottom)))hi=m;
                    else lo=m;
                }
                limit=lo;
            }
            for(;edge<limit;edge++){
                bool clean=true;
                for(int y=Slot.Top;y<Slot.Bottom;y++){
                    if(Diff(f,edge,y,Paper)>12){clean=false;break;}
                }
                if(!clean)break;
            }
            if(edge-gap<=Slot.Right)return;
            var more=Box.FromLTRB(Slot.Left,Slot.Top,edge-gap,Slot.Bottom);
            if(f.Shield.Blocks(f.Area,more))return;
            Slot=more;
            if(f.RecoverSource)Original=new SourceRun(f,Slot);
        }
        void Measure(Frame f,Row row,List<Row> rows){
            Box r=row.Rect;
            Ink=r;Paper=f.Palette(r,out Color);
            if(row.text.Any(c=>c>=0x3400 && c<=0x9fff))CheckPaper(f,r);
            int contrast=Diff(Paper,Color);
            if(Color.A==0 || contrast<62){SetMetrics(row,0,0);return;}
            var region=Probe(f,row,rows);
            int gate=Win.Clamp(contrast/38,15,27);
            int[] cols=new int[region.Width],height=new int[region.Height];
            int lt=region.Width,rt=0,top=region.Height,bottom=0;
            for(int y=0;y<region.Height;y++){
                int count=0;
                for(int x=0;x<region.Width;x++){
                    if(Diff(f,x+region.Left,y+region.Top,Paper)<gate)continue;
                    count++;cols[x]++;
                }
                height[y]=count;
            }
            // Avoid neighbouring separator lines and unrelated rows beyond
            // the crop, while retaining dots, accent marks and descenders.
            int first=r.Top-region.Top,last=first+r.Height;
            while(first>0 && height[first-1]>0 && height[first-1]<region.Width*.94)first--;
            while(last<height.Length && height[last]>0 && height[last]<region.Width*.94)last++;
            Array.Clear(cols,0,cols.Length);
            int coverage=0;
            for(int y=first;y<last;y++){
                height[y]=0;
                for(int x=0;x<region.Width;x++){
                    int diff=Diff(f,x+region.X,y+region.Y,Paper);
                    if(diff<gate)continue;
                    if(diff>contrast*.36)coverage++;
                    cols[x]++;
                    height[y]++;
                    lt=Math.Min(lt,x);rt=Math.Max(rt,x+1);
                    top=Math.Min(top,y);bottom=Math.Max(bottom,y+1);
                }
            }
            if(rt<=lt || bottom-top<r.Height*.46 || coverage>r.Width*r.Height*(row.text.Any(c=>c>=0x3400 && c<=0x9fff)?1.24:.69)){
                SetMetrics(row,0,0);return;
            }
            bool marked=Marker.IsMatch(row.text);
            // An icon and its caption can arrive in a single OCR rectangle.
            // Split only at a measured blank gap, never by a guessed character offset.
            bool prefixed=ScreenWords.IconPrefix(row.text);
            for(int q=lt+1;q<rt && q-lt<=r.Height*1.6;q++){
                if(cols[q]!=0||cols[q-1]==0)continue;
                int firstText=q;
                while(firstText<rt&&cols[firstText]==0)firstText++;
                int space=firstText-q;
                if(firstText==rt || space<Math.Max(3,r.Height*(prefixed?.23:.40)))continue;
                int width=q-lt;
                bool isolated=width>=r.Height*.60 && width<=r.Height*1.48 &&
                    (rt-firstText)>=r.Height*Math.Max(1.4,row.text.Count(c=>Char.IsLetterOrDigit(c))*.265);
                // A separated initial is legitimate in a sentence (A ..., I ...).
                if(!prefixed&&(!isolated||Regex.IsMatch(row.text,@"^[\p{L}\d]{1,2}\s")||!Latin.IsMatch(row.text)))continue;
                if(prefixed)row.text=ScreenWords.StripIcon(row.text);
                lt=firstText;iconFence=region.X+firstText;
                top=last;bottom=first;
                for(int yy=first;yy<last;yy++)for(int xx=lt;xx<rt;xx++){
                    if(Diff(f,xx+region.X,yy+region.Y,Paper)<gate)continue;
                    top=Math.Min(top,yy);bottom=Math.Max(bottom,yy+1);
                }
                break;
            }
            // Keep a list glyph, indentation and its gap on the original UI.
            // Some OCR backends include the dot on only alternate lines.
            int end=lt;
            while(end<rt && cols[end]>0)end++;
            int head=end;
            while(head<rt && cols[head]==0)head++;
            if(iconFence==0 && head<rt && head-end>=r.Height*(marked?.17:.35) && end-lt<=r.Height*.84){
                int dotTop=last,dotBottom=first;
                for(int y=first;y<last;y++)for(int x=lt;x<end;x++)
                    if(Diff(f,x+region.X,y+region.Y,Paper)>=gate){
                        dotTop=Math.Min(dotTop,y);dotBottom=Math.Max(dotBottom,y+1);
                    }
                if(marked || (dotBottom-dotTop<r.Height*.63 && (lt+region.X<r.Left+2))){
                    lt=head;
                    row.text=Marker.Replace(row.text,"",1);
                }
            }
            // A neighbouring icon just outside the crop must not be erased.
            for(int x=lt;x<r.Left-region.Left-1;x++)
                if(cols[x]==0)lt=x+1;
            for(int x=rt-1;x>r.Right-region.Left;x--)
                if(cols[x]==0)rt=x;
            // The English recognizer sometimes ends its box just before
            // the final period. Only accept a small, detached baseline mark.
            if(rt>lt&&r.Height>=10&&(Char.IsUpper(row.text[0])||row.text.EndsWith("."))&&Regex.IsMatch(row.text,@"^[A-Za-z][A-Za-z '’-]+ [A-Za-z '’-]{4,}[a-z]\.?$")){
                int start=rt;
                while(start<cols.Length&&cols[start]==0)start++;
                int stop=start;
                while(stop<cols.Length&&cols[stop]>0)stop++;
                if(stop>start&&start-rt<=r.Height*.24&&stop-start<=r.Height*.28&&
                   stop+region.X<f.Width&&start+region.X>=r.Right-1){
                    int dotT=last,dotB=first;
                    for(int yy=first;yy<last;yy++)for(int xx=start;xx<stop;xx++)
                        if(Diff(f,xx+region.Left,yy+region.Top,Paper)>=gate){
                            dotT=Math.Min(dotT,yy);dotB=Math.Max(dotB,yy+1);
                        }
                    if(dotB>dotT&&dotB-dotT<=r.Height*.22&&dotT>=top+(bottom-top)*.55&&
                       dotB>=bottom-r.Height*.36&&dotB<=bottom+1&&
                       (stop<cols.Length||Diff(f,stop+region.X,dotT+region.Y,Paper)<gate)){
                        rt=stop;if(!row.text.EndsWith("."))row.text+=".";
                    }
                }
            }
            if(rt<=lt || rt-lt<r.Width*.37){SetMetrics(row,0,0);return;}
            int peak=height.Max(),firstSolid=top,lastSolid=bottom;
            while(firstSolid<bottom-1 && height[firstSolid]<peak*.17)firstSolid++;
            while(lastSolid>top+1 && height[lastSolid-1]<peak*.17)lastSolid--;
            Ink=new Box(lt+region.Left,top+region.Top,rt-lt,bottom-top);
            int left=Border(f,Ink,-1,Paper),right=Border(f,Ink,1,Paper);
            if(Ink.Width<Ink.Height*10 && left>=Ink.Height*.25 && right>=Ink.Height*.25 &&
               Math.Abs(left-right)<Math.Max(5,Ink.Height*.58))Align=1;
            core=Math.Max(0,lastSolid-firstSolid);
            SetMetrics(row,coverage,peak);
        }
        void SetMetrics(Row row,int coverage,int peak){
            string s=row.text;
            bool latin=Latin.IsMatch(s);
            bool down=latin && Descender.IsMatch(s);
            bool up=latin && Ascender.IsMatch(s);
            double factor=latin?(up?.75:.55)+(down?.235:0):.94;
            if(latin && !down && up && s.Contains("(") && s.Contains(")"))factor=.93;
            double h=Ink.Height;
            if(latin && down && core>0 && core>=h*.95 && s.Length>4 && h<row.h*.9)factor-=.14;
            estimate=Win.Limit(h/factor,5,280);
            Cy=Ink.Top+h*.5-(down?estimate*.11:0)+((!up && latin)?-estimate*.075:0);
            Bold=peak>0 && coverage>Ink.Width*estimate*.33;
            Anchor=Ink.Left;
        }
        static double Median(IEnumerable<double> data){
            var a=data.OrderBy(x=>x).ToArray();int n=a.Length;
            return (a[(n-1)/2]+a[n/2])*.5;
        }
        static bool Aligned(int a,int b,double em){return Math.Abs(a-b)<=Math.Max(2,em*.12);}
        static bool Peer(LineFit a,LineFit b,bool similarColor){
            double scale=Math.Max(a.estimate,b.estimate);
            if(Math.Abs(a.estimate-b.estimate)>Math.Max(1.8,scale*(similarColor?.145:.085)))return false;
            if(Math.Abs(a.measuredCy-b.measuredCy)>scale*15)return false;
            bool same=Aligned(a.Ink.Left,b.Ink.Left,scale) || Aligned(a.Ink.Right,b.Ink.Right,scale);
            return same || Math.Abs(a.measuredCy-b.measuredCy)<scale*.38 || (similarColor &&
                Math.Abs(a.Ink.Left-b.Ink.Left)<scale*6 && Math.Abs(a.measuredCy-b.measuredCy)<scale*8);
        }
        void Normalize(Frame frame,List<LineFit> lines,double body){
            var peers=lines.Where(p=>Peer(this,p,Diff(Color,p.Color)<105 && Diff(Paper,p.Paper)<85)).ToList();
            Em=Win.Limit(Math.Round(Median(peers.Select(p=>p.estimate))*2)*.5,5,280);
            var left=peers.Where(p=>Aligned(p.Ink.Left,Ink.Left,Em)).ToList();
            var right=peers.Where(p=>Aligned(p.Ink.Right,Ink.Right,Em)).ToList();
            if(Align!=1){
                if(right.Count>left.Count && right.Count>=3){
                    Align=2;Anchor=Win.Px(Median(right.Select(p=>(double)p.Ink.Right)));
                }else Anchor=Win.Px(Median(left.Select(p=>(double)p.Ink.Left)));
            }
            if(Em>body*1.27)Bold=true;
            else if(peers.Count>1)Bold=peers.Count(p=>p.measuredBold)*2>peers.Count;
            var baseline=peers.Where(p=>Math.Abs(p.measuredCy-measuredCy)<=Em*.12).ToList();
            if(baseline.Count>1)Cy=Math.Round(Median(baseline.Select(p=>p.measuredCy))*2)*.5;
            else Cy=Math.Round(Cy*2)*.5;
            int up=(int)Math.Floor(Cy-Em*.46),down=(int)Math.Ceiling(Cy+Em*.46);
            int l=Math.Min(Ink.Left,Anchor),z=Math.Max(Ink.Right,Anchor);
            if(Align==1){l=Ink.Left;z=Ink.Right;}
            if(iconFence>0){l=Math.Max(l,iconFence);Anchor=Math.Max(Anchor,l);}
            foreach(var p in lines){
                if(this==p || p.Ink.Left>=z || p.Ink.Right<=l)continue;
                if(p.Ink.Bottom<=Ink.Top)up=Math.Max(up,(p.Ink.Bottom+Ink.Top+1)/2);
                if(p.Ink.Top>=Ink.Bottom)down=Math.Min(down,(p.Ink.Top+Ink.Bottom)/2);
            }
            Slot=Box.Intersect(new Box(0,0,frame.Width,frame.Height),
                Box.FromLTRB(l,Math.Min(up,Ink.Top),z,Math.Max(down,Ink.Bottom)));
        }
        internal static void Prepare(Frame f,List<Row> rows){
            rows.RemoveAll(r=>r.x<0 || r.y<0 || r.w<3 || r.h<4 || r.x>f.Width-r.w || r.y>f.Height-r.h ||
                String.IsNullOrWhiteSpace(r.text) || f.Shield.Blocks(f.Area,r.Rect));
            var lines=new List<LineFit>();
            foreach(var r in rows){
                r.Fit=new LineFit();r.Fit.Measure(f,r,rows);
                r.Fit.measuredCy=r.Fit.Cy;r.Fit.measuredBold=r.Fit.Bold;
                if(r.text.Any(char.IsLetterOrDigit))lines.Add(r.Fit);
            }
            if(lines.Count==0){rows.Clear();return;}
            double body=Median(lines.Select(p=>p.estimate));
            rows.RemoveAll(r=>!r.text.Any(char.IsLetterOrDigit));
            foreach(var r in rows)r.Fit.Normalize(f,lines,body);
            rows.RemoveAll(r=>r.Fit.Slot.IsEmpty || f.Shield.Blocks(f.Area,r.Fit.Slot));
        }
    }

    // Translate a wrapped paragraph with context, then return one run to each
    // physical line. Prefer phrase/word boundaries and keep Unicode clusters.
    internal static class LineBreaks {
        const string Closing=",.!?:;)]}%。、，！？：；）】》’”」』…";
        const string Opening="([{（【《‘“「『";
        static double Weight(char c){
            if(Char.IsWhiteSpace(c))return .27;
            if(c>=0x2e80 && c<0xfff0)return 1;
            if("ilI.,:;!|'".IndexOf(c)>=0)return .27;
            if("WmMw@".IndexOf(c)>=0)return .85;
            return Char.IsUpper(c)?.65:.53;
        }
        internal static double Advance(string value,double em){return value.Sum(c=>Weight(c))*em;}
        internal static bool Legible(string value,double room,double em,string target){
            if(String.IsNullOrEmpty(value)||em<=0)return true;
            double natural=Advance(value,em)*(TranslationFace.Asian(target)?.92:1);
            return room>=natural*.68;
        }
        internal static string[] Flow(string text,int[] widths,double em=0){
            text=Regex.Replace(text.Trim(),@"\s+"," ");
            if(widths.Length==1)return new[]{text};
            var result=new string[widths.Length];
            int[] positions=StringInfo.ParseCombiningCharacters(text);
            int count=positions.Length;
            if(count==0){for(int i=0;i<result.Length;i++)result[i]="";return result;}
            var sum=new double[count+1];
            for(int i=0;i<count;i++)sum[i+1]=sum[i]+Weight(text[positions[i]]);
            var binds=new bool[text.Length];
            foreach(Match token in Regex.Matches(text,@"(?:[$€£¥]\s*)?\d+(?:[.,]\d+)*(?:\s*(?:万|萬|亿|億|千|%|[kKmMbB]))?(?:美元|英镑|欧元|元|粉丝|粉絲)?|[A-Za-z0-9_]+(?:[-.][A-Za-z0-9_]+)*"))
                for(int k=token.Index+1;k<token.Index+token.Length;k++)binds[k]=true;
            foreach(Match token in Regex.Matches(text,@"(?i)\b[A-Z][a-z0-9-]{1,18}\s+v?\d+(?:\.\d+){1,3}\b|\bClaude Code\b|\bGitHub Copilot\b|智能体|无限画布|工作区|额度|一应俱全|通行证|模型|自己|自己的|名字|区分|其他|单词|辨别|学名|免费获得|顶尖|剩余|重置|分钟|小时"))
                for(int k=token.Index+1;k<token.Index+token.Length;k++)binds[k]=true;
            int prev=0,total=widths.Sum();
            for(int line=0;line<result.Length;line++){
                if(prev==count){result[line]="";continue;}
                int from=positions[prev];
                if(line==result.Length-1){result[line]=text.Substring(from).Trim();break;}
                int limit=Math.Max(prev+1,count-(widths.Length-line-1));
                double best=Double.PositiveInfinity;
                int pick=prev+1;
                double target=(sum[count]-sum[prev])*widths[line]/Math.Max(total,1);
                for(int p=prev+1;p<=limit;p++){
                    double used=sum[p]-sum[prev];
                    double cost=Math.Abs(used-target);
                    if(p<count){
                        char a=text[positions[p-1]],b=text[positions[p]];
                        if(binds[positions[p]])cost+=4;
                        if(Closing.IndexOf(b)>=0 || Opening.IndexOf(a)>=0)cost+=6;
                        else if(char.IsWhiteSpace(a) || char.IsWhiteSpace(b))cost-=.6;
                        else if(Closing.IndexOf(a)>=0){
                            // On a roomy line, finish the clause rather than
                            // cutting a word just to make the two runs equal.
                            double room=em>0?widths[line]/em:0;
                            cost-=room>=target*1.35 && used<room*.95 && used>=target*.78 &&
                                used<=target*1.38?Math.Min(7,target*.38):1.65;
                        }
                        else if(a<0x2e80 && b<0x2e80 && char.IsLetterOrDigit(a) && char.IsLetterOrDigit(b))cost+=3.25;
                        if(used<Math.Min(1.25,target*.4))cost+=2;
                    }
                    if(cost<best){best=cost;pick=p;}
                }
                result[line]=text.Substring(from,(pick==count?text.Length:positions[pick])-from).Trim();
                prev=pick;total-=widths[line];
            }
            return result;
        }
    }
}
