// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Box=System.Drawing.Rectangle;
namespace YiShi {
    // Keep the overlay visible to the compositor and every external capture
    // tool, even during an OCR pass. Cache only the source pixels that we
    // covered. Never take a snapshot of a protected input or another monitor.
    internal sealed class SourceRun {
        internal readonly byte[] Data;
        internal readonly Box Rect;
        internal SourceRun(Frame f,Box r){
            Rect=r;
            Data=new byte[checked(4*r.Width*r.Height)];
            for(int y=0;y<r.Height;y++)
                Buffer.BlockCopy(f.Data,4*((r.Y+y)*f.Width+r.X),Data,y*4*r.Width,4*r.Width);
        }
        internal static void Store(Frame f,List<Row> rows){
            if(!f.RecoverSource)return;
            foreach(var r in rows){
                var slot=r.Fit.Slot;
                if(!slot.IsEmpty && !f.Shield.Blocks(f.Area,slot))r.Fit.Original=new SourceRun(f,slot);
            }
        }
    }
    internal sealed class VisibleRuns {
        internal readonly Result Page;
        internal readonly long Presented;
        internal VisibleRuns(Result page){
            Page=page;Presented=System.Diagnostics.Stopwatch.GetTimestamp();
        }
        internal double Age {
            get{return (System.Diagnostics.Stopwatch.GetTimestamp()-Presented)*1000.0/System.Diagnostics.Stopwatch.Frequency;}
        }
    }
    // The 2/255 residual of the source in a live overlay lets us tell when
    // glyphs change even if exactly the same label bounds are occupied.
    // Polling compares composed pixels; recognition receives source pixels.
    internal sealed class SurfaceReader {
        readonly Dictionary<Label,byte[]> baselines=new Dictionary<Label,byte[]>();
        VisibleRuns previous;
        internal void Reset(){
            previous=null;baselines.Clear();
        }
        static unsafe bool Moved(byte* address,int stride,Box r,byte[] prior){
            int hits=0;
            int need=Math.Max(3,Math.Min(32,r.Width*r.Height/520));
            fixed(byte* start=prior){
                byte* original=start;
                for(int y=r.Top;y<r.Bottom;y++){
                    byte* pixel=address+y*stride+r.Left*4;
                    for(int x=0;x<r.Width;x++,pixel+=4,original+=4){
                        int diff=Math.Abs(pixel[0]-original[0])+Math.Abs(pixel[1]-original[1])*2+Math.Abs(pixel[2]-original[2]);
                        if(diff>=3 && ++hits>=need)return true;
                    }
                }
            }
            return false;
        }
        internal unsafe List<Label> Restore(IntPtr raw,Box area,EditMap shield,VisibleRuns visible){
            var dirty=new List<Label>();
            if(visible==null || visible.Page.Area!=area){Reset();return dirty;}
            var page=visible.Page;
            if(previous!=visible){
                var keep=new HashSet<Label>(page.Labels);
                var drop=new List<Label>();
                foreach(var pair in baselines)if(!keep.Contains(pair.Key))drop.Add(pair.Key);
                foreach(var label in drop)baselines.Remove(label);
                previous=visible;
            }
            int stride=area.Width*4;
            // Check all boxes before restoring any of them; two ink slots can
            // meet on the same anti-aliased pixel.
            foreach(var label in page.Labels){
                var box=label.Rect;
                var original=label.Fit.Original;
                if(shield.Blocks(area,box)){baselines.Remove(label);continue;}
                if(original==null || original.Rect!=box){dirty.Add(label);continue;}
                byte[] displayed;
                if(!baselines.TryGetValue(label,out displayed)){
                    displayed=new byte[original.Data.Length];
                    int offset=0,count=box.Width*4;
                    for(int y=box.Top;y<box.Bottom;y++,offset+=count)
                        Marshal.Copy(IntPtr.Add(raw,y*stride+box.X*4),displayed,offset,count);
                    baselines.Add(label,displayed);
                }else if(Moved((byte*)raw,stride,box,displayed))dirty.Add(label);
            }
            if(dirty.Count!=0)return dirty;
            foreach(var label in page.Labels){
                var box=label.Rect;
                if(shield.Blocks(area,box))continue;
                var data=label.Fit.Original.Data;
                int n=box.Width*4,src=0;
                for(int y=box.Top;y<box.Bottom;y++,src+=n)
                    Marshal.Copy(data,src,IntPtr.Add(raw,y*stride+box.X*4),n);
            }
            return dirty;
        }
    }
}