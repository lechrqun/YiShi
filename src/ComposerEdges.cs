// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using Box=System.Drawing.Rectangle;

namespace YiShi {
    // Some chat renderers expose only one full-page accessibility document.
    // Locate the two long, matching horizontal edges of the composer without
    // recognizing any text. Limit the fallback to a known chat foreground.
    internal static class ComposerEdges {
        struct Edge {
            public int Left,Right,Y;
            public int Width {get{return Right-Left;}}
        }
        static unsafe int Bright(byte* p){return p[0]+(p[1]<<1)+p[2];}
        public static unsafe Box Locate(IntPtr data,Box area,Box window){
            Box search=EditMap.Local(area,window);
            if(search.IsEmpty || search.Bottom<window.Bottom-area.Top-window.Height*.45)return Box.Empty;
            int fallback=window.Bottom-area.Y-Win.Clamp(Win.Px(window.Height*.175),72,290);
            var reserve=Box.FromLTRB(search.Left,Math.Max(search.Top,fallback),search.Right,search.Bottom);
            int top=Math.Max(search.Top+1,window.Top-area.Top+Win.Px(window.Height*.43));
            int step=Win.Clamp(search.Width/330,2,8),stride=area.Width*4;
            int minWidth=Math.Max(78,Math.Min(Win.Px(window.Width*.22),Win.Px(search.Width*.55)));
            var edges=new List<Edge>();
            for(int y=top;y<search.Bottom;y++){
                byte* row=(byte*)data+y*stride;
                int last=-1,left=-1,shade=0,sign=0;
                var best=new Edge();
                for(int x=search.Left;x<search.Right;x+=step){
                    byte* p=row+x*4;
                    int lower=Bright(p),upper=Bright(p-stride),diff=lower-upper;
                    if(Math.Abs(diff)<10)continue;
                    if(last<0 || x-last>step*3 || Math.Abs(shade-lower)>54 || sign*diff<=0){
                        left=x;shade=lower;sign=diff;
                    }
                    last=x;
                    if(last-left>best.Width)best=new Edge{Left=left,Right=last+1,Y=y};
                }
                if(best.Width>=minWidth)edges.Add(best);
            }
            double score=0;Box found=Box.Empty;
            for(int j=edges.Count-1;j>0;j--){
                Edge bottom=edges[j];
                if(bottom.Y<window.Top-area.Top+.74*window.Height)break;
                if(bottom.Y>window.Bottom-area.Top-3)continue;
                for(int i=j-1;i>=0;i--){
                    Edge start=edges[i];
                    int h=bottom.Y-start.Y;
                    if(h<Math.Max(30,window.Height*.037))continue;
                    if(h>window.Height*.44)break;
                    int error=Math.Abs(start.Left-bottom.Left)+Math.Abs(bottom.Right-start.Right);
                    if(error>Math.Max(52,bottom.Width*.095))continue;
                    double quality=bottom.Width+.56*(bottom.Y-top)-error*2.5-Math.Abs(h-window.Height*.13)*.37;
                    if(quality<=score)continue;
                    score=quality;
                    int pad=Win.Clamp(h/7,9,34);
                    found=Box.FromLTRB(Math.Min(start.Left,bottom.Left)-pad,start.Y-4,
                                       Math.Max(start.Right,bottom.Right)+pad,bottom.Y+4);
                }
            }
            Box result=Box.Intersect(search,found.IsEmpty?reserve:found);
            if(result.Width<2 || result.Height<2)return Box.Empty;
            result.Offset(area.Location);return result;
        }
    }
}
