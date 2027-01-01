// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Text;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media;
using Windows.Storage.Streams;
using Windows.Media.Ocr;
using Windows.Graphics.Imaging;
using Windows.Foundation;
using Box=System.Drawing.Rectangle;

namespace YiShi {
    internal sealed class OwnReadUnavailable:Exception {}
    // A top-down DIB lets us monitor small samples without copying entire frames
    // to managed memory on every timer tick. Only the stable frame goes to OCR.
    internal sealed class Grabber : IDisposable {
        [StructLayout(LayoutKind.Sequential)]
        struct BI { public uint size; public int w,h; public ushort planes,bpp; public uint compression,imageSize; public int x,y;public uint used,important; }
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h,IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateDIBSection(IntPtr dc,ref BI bmi,uint usage,out IntPtr data,IntPtr section,uint offset);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dc,int x,int y,int w,int h,IntPtr src,int sx,int sy,uint rop);
        [DllImport("gdi32.dll")] static extern bool GdiFlush();
        IntPtr dc,dib,old,addr; int w,h;
        byte[] baseline;
        readonly Overlay overlay;
        internal Grabber(Overlay surface=null){overlay=surface;}
        public void Dispose(){
            if(dc!=IntPtr.Zero){
                if(old!=IntPtr.Zero)SelectObject(dc,old);
                if(dib!=IntPtr.Zero) DeleteObject(dib);
                DeleteDC(dc);
            }
            dc=dib=old=addr=IntPtr.Zero; w=h=0; baseline=null;
        }
        void Prepare(IntPtr screen,int width,int height){
            if(w==width && h==height && addr!=IntPtr.Zero)return;
            Dispose(); w=width;h=height;
            dc=CreateCompatibleDC(screen);
            var head=new BI{size=(uint)Marshal.SizeOf(typeof(BI)),w=w,h=-h,planes=1,bpp=32};
            dib=CreateDIBSection(screen,ref head,0,out addr,IntPtr.Zero,0);
            if(dc==IntPtr.Zero || dib==IntPtr.Zero || addr==IntPtr.Zero)throw new InvalidOperationException("未能建立屏幕缓冲区");
            old=SelectObject(dc,dib);
        }
        internal EditMap Shield=EditMap.Empty;
        internal void Grab(Box area,EditGuard guard){
            ReadCore(area,guard.Current);Shield=guard.Current;
            if(!Shield.Composer.IsEmpty){
                var extra=ComposerEdges.Locate(addr,area,Shield.Composer);
                if(!extra.IsEmpty){Shield=Shield.Including(extra);guard.Observe(Shield);}
            }
            Mask(addr,area,Shield);
        }
        // Wipe detected edits in the private capture before change detection,
        // copying to managed memory and either OCR engine. A blinking caret
        // and typing alone should not continually retranslate the page.
        internal static unsafe void Mask(IntPtr data,Box area,EditMap map){
            foreach(var skip in map.Bounds){
                Box r=EditMap.Local(area,skip);
                if(r.Width<=0 || r.Height<=0)continue;
                for(int y=r.Top;y<r.Bottom;y++){
                    uint* row=(uint*)data+y*area.Width;
                    for(int x=r.Left;x<r.Right;x++)row[x]=0xff808080u;
                }
            }
        }
        readonly SurfaceReader composed=new SurfaceReader();
        bool replaced;
        public void Grab(Box area){ReadCore(area,EditMap.Empty);}
#if DEV
        internal Func<byte[]> SyntheticSource;
#endif
        void ReadCore(Box area,EditMap protectedAreas){
#if DEV
            if(SyntheticSource!=null){
                byte[] pixels=SyntheticSource();
                if(pixels.Length!=area.Width*area.Height*4)throw new ArgumentException("Synthetic frame size");
                Prepare(IntPtr.Zero,area.Width,area.Height);
                Marshal.Copy(pixels,0,addr,pixels.Length);return;
            }
#endif
            if(overlay==null){ReadSurface(area);return;}
            // A publication and our read can overlap. Wait only for a newly
            // drawn frame to reach DWM, never hide a window for a capture.
            for(int attempt=0;attempt<6;attempt++){
                VisibleRuns page=overlay.Presented;
                if(page!=null && page.Age<48)Thread.Sleep(Math.Max(1,(int)(49-page.Age)));
                ReadSurface(area);
                if(page!=overlay.Presented)continue;
                var stale=composed.Restore(addr,area,protectedAreas,page);
                if(stale.Count==0)return;
                overlay.Stale(page,stale);replaced=true;
                Thread.Sleep(32);Win.DwmFlush();
            }
            throw new OwnReadUnavailable();
        }
        void ReadSurface(Box area){
            Shield=EditMap.Empty;
            IntPtr src=GetDC(IntPtr.Zero);
            if(src==IntPtr.Zero)throw new InvalidOperationException("当前桌面无法读取");
            try{
                Prepare(src,area.Width,area.Height);
                if(!BitBlt(dc,0,0,w,h,src,area.Left,area.Top,0x40CC0020))
                    throw new InvalidOperationException("无法读取这块画面");
                GdiFlush();
            }finally{ReleaseDC(IntPtr.Zero,src);}
        }
        public Frame Copy(Box area,Frame previous){
            var bytes=previous!=null && previous.Area==area?previous.Data:new byte[checked(w*h*4)];
            Marshal.Copy(addr,bytes,0,bytes.Length);
            Frame frame=previous!=null && previous.Area==area?previous:new Frame(area,bytes);
            frame.Shield=Shield;
            return frame;
        }
        // Keep an existing label if the glyph strokes are still in place. This
        // avoids flashing all the labels just because an unrelated video moved.
        public unsafe bool SameLetters(Frame old,Label label){
            var r=label.Rect;
            if(Shield.Blocks(old.Area,r))return false;
            int x1=Math.Max(0,r.Left),x2=Math.Min(w,r.Right),y1=Math.Max(0,r.Top),y2=Math.Min(h,r.Bottom);
            int sx=Math.Max(1,(x2-x1)/88), sy=Math.Max(1,(y2-y1)/26);
            int total=0,change=0,strokes=0,moved=0;
            int bg=label.Base.R+label.Base.G*2+label.Base.B;
            byte* now=(byte*)addr;
            fixed(byte* data=old.Data){
                for(int y=y1;y<y2;y+=sy){
                    int i=(y*w+x1)*4;
                    for(int x=x1;x<x2;x+=sx,i+=sx*4){
                        int prev=data[i]+data[i+1]*2+data[i+2];
                        int pix=now[i]+now[i+1]*2+now[i+2];
                        bool diff=Math.Abs(prev-pix)>146;
                        total++;if(diff)change++;
                        if(Math.Abs(prev-bg)>225){strokes++;if(diff)moved++;}
                    }
                }
            }
            if(total==0)return false;
            return strokes>=5 ? moved<=strokes*.16 : change<=total*.072;
        }
        public Result Retain(Frame old,Result original){
            if(old==null || original==null || original.Labels.Count==0)return original;
            var stable=new List<Label>();
            foreach(var v in original.Labels)if(SameLetters(old,v))stable.Add(v);
            if(stable.Count==original.Labels.Count)return original;
            return new Result{Area=original.Area,Labels=stable,Target=original.Target,N=original.N,
                Pending=original.Pending,Recognition=original.Recognition,Translation=original.Translation,Obstacles=original.Obstacles};
        }
        public void Reset(){baseline=null;}
        public unsafe double Changed(bool remember){
            int gap=(w*h>3000000?6:(w*h>700000?4:2));
            int n=((w+gap-1)/gap)*((h+gap-1)/gap);
            bool first=(baseline==null || baseline.Length!=n);
            if(first)baseline=new byte[n];
            int total=0,delta=0; byte* data=(byte*)addr;
            for(int y=0;y<h;y+=gap){
                byte* ptr=data+y*w*4;
                for(int x=0;x<w;x+=gap,ptr+=gap*4){
                    int l=(ptr[0]+(ptr[1]<<1)+ptr[2])>>2;
                    if(Math.Abs(l-baseline[total])>=27)delta++;
                    if(first || remember)baseline[total]=(byte)l;
                    total++;
                }
            }
            double difference=first?1.0:delta/(double)total;
            if(replaced){
                difference=Math.Max(.006,difference);
                if(remember)replaced=false;
            }
            return difference;
        }
    }
    internal sealed class Frame {
        public readonly Box Area;
        public readonly byte[] Data;
        internal DesktopTiles Tiles=DesktopTiles.Empty;
        internal bool RecoverSource;
        internal EditMap Shield=EditMap.Empty;
        public int Width { get{return Area.Width;} }
        public int Height { get{return Area.Height;} }
        public Frame(Box area,byte[] data){Area=area;Data=data;}
        // A dense colour cluster is usually the background even for dark, bold text.
        public Color Palette(Box r,out Color fg){
            fg=Colors.Transparent;
            int l=Math.Max(0,r.Left-2),t=Math.Max(0,r.Top-2);
            int right=Math.Min(Width,r.Right+2),bottom=Math.Min(Height,r.Bottom+2);
            var groups=new Dictionary<int,int>();
            int count=0,best=-1,sx=Math.Max(1,(right-l)/40),sy=Math.Max(1,(bottom-t)/14);
            for(int y=t;y<bottom;y+=sy)for(int x=l;x<right;x+=sx){
                int i=(y*Width+x)*4;
                int key=((Data[i]>>4)<<8)|((Data[i+1]>>4)<<4)|(Data[i+2]>>4);
                int hits;groups.TryGetValue(key,out hits);
                groups[key]=++hits;
                if(hits>count){count=hits;best=key;}
            }
            int n=0,red=0,green=0,blue=0,peak=0,mode=0,dist=0;
            int bgR=(best&15)*16+8,bgG=((best>>4)&15)*16+8,bgB=((best>>8)&15)*16+8;
            groups.Clear();
            for(int y=t;y<bottom;y+=sy)for(int x=l;x<right;x+=sx){
                int i=(y*Width+x)*4;
                int key=((Data[i]>>4)<<8)|((Data[i+1]>>4)<<4)|(Data[i+2]>>4);
                if(key!=best){
                    int diff=Math.Abs(Data[i+2]-bgR)+Math.Abs(Data[i+1]-bgG)*2+Math.Abs(Data[i]-bgB);
                    if(diff>dist && x>=r.Left && x<r.Right && y>=r.Top && y<r.Bottom){
                        fg=Color.FromRgb(Data[i+2],Data[i+1],Data[i]);dist=diff;
                    }
                    continue;
                }
                int color=(Data[i+2]<<16)|(Data[i+1]<<8)|Data[i],freq;groups.TryGetValue(color,out freq);
                groups[color]=++freq;if(freq>peak){peak=freq;mode=color;}
                n++;blue+=Data[i];green+=Data[i+1];red+=Data[i+2];
            }
            if(n==0 || count<((right-l)*(bottom-t)/Math.Max(1,sx*sy))/9){fg=Colors.Transparent;return Color.FromRgb(25,27,40);}
            if(peak>=n*.35)return Color.FromRgb((byte)(mode>>16),(byte)(mode>>8),(byte)mode);
            return Color.FromRgb((byte)(red/n),(byte)(green/n),(byte)(blue/n));
        }
    }
    internal static class SystemReader {
        static readonly Dictionary<string,OcrEngine> engines=new Dictionary<string,OcrEngine>();
        public static OcrEngine Engine(string code){
            if(code!="en" && code!="zh") return null;
            lock(engines){
                OcrEngine e;
                if(!engines.TryGetValue(code,out e)){
                    try{e=OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language(code=="en"?"en-US":"zh-Hans-CN"));}
                    catch{e=null;}
                    engines[code]=e;
                }
                return e;
            }
        }
        public static List<Row> Read(Frame f,string language){
            var engine=Engine(language);
            if(engine==null || f.Width>OcrEngine.MaxImageDimension || f.Height>OcrEngine.MaxImageDimension)return null;
            using(var writer=new DataWriter()){
                writer.WriteBytes(f.Data);
                using(var sb=SoftwareBitmap.CreateCopyFromBuffer(writer.DetachBuffer(),BitmapPixelFormat.Bgra8,f.Width,f.Height,BitmapAlphaMode.Ignore)){
                    var req=engine.RecognizeAsync(sb);
                    var done=new TaskCompletionSource<OcrResult>();
                    req.Completed=delegate(IAsyncOperation<OcrResult> op,AsyncStatus status){
                        try{done.TrySetResult(op.GetResults());}catch(Exception err){done.TrySetException(err);}
                    };
                    if(!done.Task.Wait(9000)){req.Cancel();throw new TimeoutException("识字超时");}
                    var result=done.Task.GetAwaiter().GetResult();
                    var lines=new List<Row>();
                    foreach(var line in result.Lines){
                        Box r=Box.Empty;
                        var text=new StringBuilder();
                        int prevRight=-1;
                        string prev=null;
                        foreach(var word in line.Words){
                            var bb=word.BoundingRect;
                            Box b=Box.FromLTRB(Math.Max(0,(int)bb.Left),Math.Max(0,(int)bb.Top),
                                Math.Min(f.Width,(int)Math.Ceiling(bb.Right)),Math.Min(f.Height,(int)Math.Ceiling(bb.Bottom)));
                            if(b.Width<=0 || b.Height<=0 || String.IsNullOrWhiteSpace(word.Text))continue;
                            int gap=b.Left-prevRight;
                            if(!r.IsEmpty && (gap>Math.Max(10,Math.Min(r.Height,b.Height)*1.12)
                                 || b.Top>r.Bottom || r.Top>b.Bottom || ScreenWords.Separate(prev,word.Text,gap,Math.Min(r.Height,b.Height)))){
                                lines.Add(new Row(r,text.ToString()));r=Box.Empty;text.Clear();prev=null;
                            }
                            if(prev!=null && (language=="en" || (!IsCJK(prev[prev.Length-1]) && !IsCJK(word.Text[0]) && gap>Math.Max(1,b.Height/9))))text.Append(' ');
                            text.Append(word.Text);prev=word.Text;prevRight=b.Right;
                            r=r.IsEmpty?b:Box.Union(r,b);
                        }
                        if(!r.IsEmpty)lines.Add(new Row(r,text.ToString()));
                    }
                    return lines;
                }
            }
        }
        static bool IsCJK(char c){return c>=0x2e80 && c<=0x9fff || c>=0xff00;}
    }
}
