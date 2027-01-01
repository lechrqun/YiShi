// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DC=System.Windows.Media.DrawingContext;

namespace YiShi {
    // Static stage paint is computed from the same frozen vector drawings.
    // Only this small, bounded set of plates is rasterised. Actors, gestures,
    // the wind, shadows, snowfall and lighting are live vector paths.
    internal sealed class TheatrePaint {
        readonly DrawingGroup layer;
        readonly Rect crop;
        readonly double density;
        readonly int width,height;
        readonly Set owner;
        volatile BitmapSource surface;
        static readonly object sync=new object();
        static readonly Queue<TheatrePaint> pending=new Queue<TheatrePaint>();
        static bool painting;
        internal sealed class Set{
            internal readonly int Id;
            internal readonly Rect Camera;
            internal readonly double Density;
            internal volatile bool Gone;
            internal readonly Dictionary<int,TheatrePaint> Items=new Dictionary<int,TheatrePaint>();
            internal Set(int id,double width,double height,double dpi){
                Id=id;
                Camera=new Rect(640-width*.5-2,360-height*.5-2,width+4,height+4);
                Density=dpi;
            }
            internal bool Fits(int id,double width,double height,double dpi){
                return !Gone && id==Id && Math.Abs(width+4-Camera.Width)<.01 &&
                       Math.Abs(height+4-Camera.Height)<.01 && Math.Abs(dpi-Density)<.045;
            }
        }
        internal TheatrePaint(Set set,DrawingGroup group){
            owner=set;layer=group;
            if(set==null || group==null || !group.IsFrozen)return;
            var box=layer.Bounds;
            if(box.IsEmpty)return;
            box.Inflate(2,2);box.Intersect(owner.Camera);
            if(box.IsEmpty || box.Width<=.01 || box.Height<=.01)return;
            density=Math.Min(owner.Density,Math.Sqrt(3510000/(box.Width*box.Height)));
            width=(int)Math.Ceiling(box.Width*density);height=(int)Math.Ceiling(box.Height*density);
            if(width<1 || height<1 || width>6144 || height>4096)return;
            crop=new Rect(box.Left,box.Top,width/density,height/density);
            lock(sync){
                pending.Enqueue(this);
                if(painting)return;
                painting=true;
                try{
                    var th=new Thread(PaintAll){IsBackground=true,Name="YiShi stage"};
                    th.SetApartmentState(ApartmentState.STA);th.Start();
                }catch(Exception){painting=false;pending.Clear();}
            }
        }
        static void PaintAll(){
            try{
                while(true){
                    TheatrePaint item;
                    lock(sync){
                        if(pending.Count==0){painting=false;return;}
                        item=pending.Dequeue();
                    }
                    if(item.owner.Gone)continue;
                    try{item.Paint();}catch(Exception){/* Retain vector fallback. */}
                }
            }finally{
                var d=System.Windows.Threading.Dispatcher.FromThread(Thread.CurrentThread);
                if(d!=null && !d.HasShutdownStarted)d.InvokeShutdown();
            }
        }
        void Paint(){
            if(owner.Gone)return;
            var v=new DrawingVisual();
            using(var context=v.RenderOpen()){
                context.PushTransform(new MatrixTransform(density,0,0,density,-crop.X*density,-crop.Y*density));
                context.DrawDrawing(layer);
                context.Pop();
            }
            var t=new RenderTargetBitmap(width,height,96,96,PixelFormats.Pbgra32);
            t.Render(v);
            if(owner.Gone)return;
            t.Freeze();surface=t;
        }
        internal bool Ready {get{return surface!=null;}}
        internal void Draw(DC d){
            var img=surface;
            if(img!=null)d.DrawImage(img,crop);else d.DrawDrawing(layer);
        }
    }
    internal sealed partial class Friends{
        static TheatrePaint.Set recent;
        TheatrePaint.Set paint;
        internal static int ReadyPlates {
            get{
                int n=0;if(recent!=null)foreach(var plate in recent.Items.Values)if(plate.Ready)n++;
                return n;
            }
        }
        internal static void DropPaint(){
            if(recent!=null)recent.Gone=true;
            recent=null;
        }
        void BindPaint(double w,double h,double density){
            if(density<=.01)return;
            double r=Math.Max(1.34,Math.Min(2.10,density*1.19));
            if(recent==null || !recent.Fits(id,w,h,r)){
                DropPaint();
                recent=new TheatrePaint.Set(id,w,h,r);
            }
            paint=recent;
        }
        void Plate(int key,DrawingGroup group){
            if(paint==null){d.DrawDrawing(group);return;}
            TheatrePaint plate;
            if(!paint.Items.TryGetValue(key,out plate)){
                plate=new TheatrePaint(paint,group);paint.Items[key]=plate;
            }
            plate.Draw(d);
        }
        void Plate(int key,Action<Friends> draw){
            if(paint==null){draw(this);return;}
            TheatrePaint plate;
            if(!paint.Items.TryGetValue(key,out plate)){
                var group=new DrawingGroup();
                using(var ctx=group.Open())draw(new Friends(ctx,id,1,0,0,0,true));
                group.Freeze();plate=new TheatrePaint(paint,group);paint.Items[key]=plate;
            }
            plate.Draw(d);
        }
    }
}