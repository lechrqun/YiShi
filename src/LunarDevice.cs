// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace YiShi {
    // The application owns this D3D11 device. No hooks, capture surfaces or
    // shared resources from other processes. A frame returned to WPF is a
    // premultiplied BGRA texture with the same physical aspect as the monitor.
    internal sealed unsafe class LunarDevice:IDisposable {
        [DllImport("d3d11.dll",ExactSpelling=true),DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
        static extern int D3D11CreateDevice(IntPtr adapter,uint type,IntPtr software,uint flags,
            uint* levels,uint count,uint sdk,out IntPtr device,out uint selected,out IntPtr context);
        // Unmodified D3D11 interfaces from the Windows SDK, x64 ABI.
        [StructLayout(LayoutKind.Sequential)]struct TextureDesc {
            public int width,height,levels,array,format,samples,quality,usage,bind,cpu,misc;
        }
        [StructLayout(LayoutKind.Sequential)]struct BufferDesc {public int bytes,usage,bind,cpu,misc,stride;}
        [StructLayout(LayoutKind.Sequential)]struct Memory2D {public IntPtr data;public int pitch,depth;}
        [StructLayout(LayoutKind.Sequential)]struct SampleDesc {
            public int filter,u,v,w;public float bias;public int aniso,comparison;
            public float borderR,borderG,borderB,borderA,low,high;
        }
        [StructLayout(LayoutKind.Sequential)]internal struct Uniforms {
            internal float width,height,phase,seconds;
            internal float fade,turn,angle,mode;
            internal float brush,aspect,close,drift;
            internal float horizon,cy,radius,lens;
            internal float eyeHeight,cutDepth,leafX,leafY;
            internal float leafZ,leafSpin,leafTilt,contact;
            #if !SWORD_THEATRE
            internal fixed float bodies[MirrorLake.Count*4];
#endif
        }
        delegate int MakeBuffer(IntPtr self,ref BufferDesc desc,IntPtr init,out IntPtr handle);
        delegate int MakeTexture(IntPtr self,ref TextureDesc desc,Memory2D* init,out IntPtr handle);
        delegate int MakeView(IntPtr self,IntPtr texture,IntPtr desc,out IntPtr handle);
        delegate int MakeSampler(IntPtr self,ref SampleDesc desc,out IntPtr handle);
        delegate int MakeShader(IntPtr self,IntPtr bytecode,UIntPtr length,IntPtr linkage,out IntPtr handle);
        delegate void Bind(IntPtr self,int start,int count,IntPtr* handles);
        delegate void Output(IntPtr self,int start,int count,IntPtr* uavs,IntPtr counters);
        delegate void Kernel(IntPtr self,IntPtr shader,IntPtr instances,int n);
        delegate void Upload(IntPtr self,IntPtr texture,int index,IntPtr box,void* data,int row,int slice);
        delegate void Dispatch(IntPtr self,int nx,int ny,int nz);
        delegate void Copy(IntPtr self,IntPtr to,IntPtr from);
        delegate int Map(IntPtr self,IntPtr resource,int index,int access,int flags,out Memory2D region);
        delegate void Unmap(IntPtr self,IntPtr resource,int index);
        delegate void Clear(IntPtr self);

        static T Entry<T>(IntPtr self,int index) where T:class {
            IntPtr proc=Marshal.ReadIntPtr(Marshal.ReadIntPtr(self),IntPtr.Size*index);
            return (T)(object)Marshal.GetDelegateForFunctionPointer(proc,typeof(T));
        }
        static void Verify(int hr){if(hr<0)Marshal.ThrowExceptionForHR(hr);}
        readonly List<IntPtr> arena=new List<IntPtr>();
        readonly List<IntPtr> targets=new List<IntPtr>();
        IntPtr dev,ctx,constants,clamp,wrap,noise;
#if !SWORD_THEATRE
        IntPtr mainShader,postShader,mirrorShader,mirrorPost,rock,heightModel,grove,brushMap;
#endif
        IntPtr swords,pine,pass,fittings,dragon,rain,sever,head,gap,armour,bones,boneView,claw,relief;
        readonly float[] joints=new float[SwordSpine.Count*4*SwordSpine.Rows];
        IntPtr linearView,linearWrite,final,finalWrite,cpu;
        int width,height;
        Bind bindIn,bindConstants,bindSamplers;
        Output bindOut;Kernel use;Upload update;Dispatch dispatch;Copy copy;Map map;Unmap unmap;
        Clear clear;
        WriteableBitmap surface;
        bool preparing=false;
#if !SWORD_THEATRE
        // Issue a real dispatch as the pointer arrives. Keep the GPU
        // allocation but never create UI-owned bitmaps on this worker.
        internal void Prime(int w,int h,string style){
            preparing=true;
            try{
                double ar=w/(double)h;
                if(Magic.BladeTheme(style)){
                    bool dark=style==Magic.RiftId;
                    RenderBlade(w,h,SwordArt.Shot(ar,.016,.046,0,dark),dark);
                }else{
                    var sky=new Uniforms{phase=.018f,seconds=.048f,aspect=(float)ar};
                    Render(w,h,sky,style==Magic.MirrorId);
                }
            }finally{preparing=false;}
        }
#endif
        static IntPtr Track(List<IntPtr> owner,IntPtr handle){owner.Add(handle);return handle;}
        static void Free(List<IntPtr> owner){
            for(int i=owner.Count-1;i>=0;i--)if(owner[i]!=IntPtr.Zero)Marshal.Release(owner[i]);
            owner.Clear();
        }
#if DEV
        internal bool HasTargets {get{return targets.Count>0;}}
#endif
        internal void ReleaseTargets(){
            if(ctx!=IntPtr.Zero && clear!=null)clear(ctx);
            surface=null;width=height=0;linearView=linearWrite=IntPtr.Zero;Free(targets);
        }
        public void Dispose(){
            ReleaseTargets();Free(arena);ctx=dev=IntPtr.Zero;
        }
        static Stream Resource(string name){
            var input=ResourceStore.Art("YiShi."+name);
            if(input==null)throw new InvalidDataException(name);
            return input;
        }
        IntPtr Shader(string name){
            using(var input=Resource(name+".cso"))using(var stream=new MemoryStream()){
                input.CopyTo(stream);byte[] code=stream.ToArray();
                fixed(byte* ptr=code){
                    IntPtr handle;
                    Verify(Entry<MakeShader>(dev,18)(dev,(IntPtr)ptr,(UIntPtr)code.Length,IntPtr.Zero,out handle));
                    return Track(arena,handle);
                }
            }
        }
        IntPtr Sampler(int mode){
            var desc=new SampleDesc{filter=0x15,u=mode,v=mode,w=mode,aniso=1,comparison=1,high=1000};
            IntPtr handle;Verify(Entry<MakeSampler>(dev,23)(dev,ref desc,out handle));
            return Track(arena,handle);
        }
        IntPtr Texture(int w,int h,int fmt,int usage,int flags,byte[] pixels=null,int stride=0){
            var desc=new TextureDesc{width=w,height=h,format=fmt,levels=1,array=1,samples=1,usage=usage,
                                     bind=flags,cpu=usage==3?0x20000:0};
            IntPtr handle;
            fixed(byte* source=pixels){
                var data=new Memory2D{data=(IntPtr)source,pitch=stride};
                Verify(Entry<MakeTexture>(dev,5)(dev,ref desc,pixels==null?null:&data,out handle));
            }
            return Track(pixels==null?targets:arena,handle);
        }
        IntPtr View(IntPtr texture,bool write,bool temporary){
            IntPtr handle;Verify(Entry<MakeView>(dev,write?8:7)(dev,texture,IntPtr.Zero,out handle));
            return Track(temporary?targets:arena,handle);
        }
        IntPtr Data(string name,bool dem,bool alpha=false){
            using(var input=Resource(name)){
                var source=BitmapDecoder.Create(input,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad).Frames[0];
                BitmapSource a=source;
                PixelFormat fmt=dem?PixelFormats.Gray16:alpha?PixelFormats.Pbgra32:PixelFormats.Bgra32;
                if(source.Format!=fmt)a=new FormatConvertedBitmap(source,fmt,null,0);
                int stride=a.PixelWidth*(dem?2:4);var bytes=new byte[stride*a.PixelHeight];
                a.CopyPixels(bytes,stride,0);
                return View(Texture(a.PixelWidth,a.PixelHeight,dem?56:87,1,8,bytes,stride),false,false);
            }
        }
        internal readonly bool Software;
        internal LunarDevice(bool software=false){
            Software=software;
            try{
                uint level=0xb000,chosen;
                Verify(D3D11CreateDevice(IntPtr.Zero,software?5u:1u,IntPtr.Zero,0x20,&level,1,7,out dev,out chosen,out ctx));
                Track(arena,dev);Track(arena,ctx);
                map=Entry<Map>(ctx,14);unmap=Entry<Unmap>(ctx,15);dispatch=Entry<Dispatch>(ctx,41);
                copy=Entry<Copy>(ctx,47);update=Entry<Upload>(ctx,48);
                bindIn=Entry<Bind>(ctx,67);bindOut=Entry<Output>(ctx,68);use=Entry<Kernel>(ctx,69);
                bindSamplers=Entry<Bind>(ctx,70);bindConstants=Entry<Bind>(ctx,71);clear=Entry<Clear>(ctx,110);
                BufferDesc desc=new BufferDesc{bytes=sizeof(Uniforms),bind=4};
                Verify(Entry<MakeBuffer>(dev,3)(dev,ref desc,IntPtr.Zero,out constants));Track(arena,constants);
                wrap=Sampler(1);clamp=Sampler(3);
                var paper=new byte[256*256*4];new Random(3871).NextBytes(paper);
                noise=View(Texture(256,256,28,1,8,paper,1024),false,false);
            }catch{Dispose();throw;}
        }
#if !SWORD_THEATRE
        internal void WarmSky(bool mirror){
            if(rock==IntPtr.Zero)rock=Data("lroc_color_2k.jpg",false);
            if(heightModel==IntPtr.Zero)heightModel=Data("ldem_4_uint.tif",true);
            if(grove==IntPtr.Zero)grove=Data("MoonGrove.png",false);
            if(brushMap==IntPtr.Zero)brushMap=Data("MoonBrush.png",false);
            if(!mirror){
                if(mainShader==IntPtr.Zero)mainShader=Shader("Scene");
                if(postShader==IntPtr.Zero)postShader=Shader("Develop");
                return;
            }
            if(mirrorShader==IntPtr.Zero)mirrorShader=Shader("Mirror.Scene");
            if(mirrorPost==IntPtr.Zero)mirrorPost=Shader("Mirror.Develop");
        }
#endif
        internal void WarmBlade(bool dark){
            if(swords==IntPtr.Zero)swords=Shader("Swords");
            if(dark){
                if(pass==IntPtr.Zero)pass=Data("Vermilion.png",false);
                if(dragon==IntPtr.Zero)dragon=Data("InkCloud.png",false);
                if(sever==IntPtr.Zero)sever=Data("Sever.png",false);
                if(head==IntPtr.Zero)head=Data("LongShou.png",false,true);
                if(claw==IntPtr.Zero)claw=Data("Talon.png",false,true);
                if(gap==IntPtr.Zero)gap=Data("CloudGap.png",false);
                if(armour==IntPtr.Zero)armour=Data("DragonScale.png",false);
                if(relief==IntPtr.Zero){
                    byte[] vol=DragonStage.Sculpt();
                    relief=View(Texture(DragonStage.W,DragonStage.H,28,1,8,vol,DragonStage.W*4),false,false);
                }
                if(boneView==IntPtr.Zero){
                    // Keep the entire skeleton with the material atlas when a
                    // temporary screen-sized UAV is released after a shot.
                    bones=Texture(SwordSpine.Count,SwordSpine.Rows,2,0,8,new byte[joints.Length*4],SwordSpine.Count*16);
                    boneView=View(bones,false,false);
                }
            }else{
                if(pine==IntPtr.Zero)pine=Data("PineShore.png",false);
                if(rain==IntPtr.Zero)rain=Data("RainGorge.png",false);
            }
            if(fittings==IntPtr.Zero)fittings=Data("SwordFittings.png",false,true);
        }
        internal BitmapSource RenderBlade(int w,int h,Uniforms frame,bool dark){
            WarmBlade(dark);Resize(w,h);
            frame.width=w;frame.height=h;
            update(ctx,constants,0,IntPtr.Zero,&frame,0,0);
            IntPtr* slot=stackalloc IntPtr[11];
            slot[0]=constants;bindConstants(ctx,0,1,slot);
            slot[0]=wrap;slot[1]=clamp;bindSamplers(ctx,0,2,slot);
            slot[0]=dark?pass:pine;slot[1]=fittings;slot[2]=noise;slot[3]=dark?dragon:rain;
            slot[4]=dark?sever:IntPtr.Zero;
            if(dark){
                SwordSpine.Evaluate(frame,joints);
                fixed(float* ptr=joints)update(ctx,bones,0,IntPtr.Zero,ptr,SwordSpine.Count*16,0);
                slot[5]=head;slot[6]=gap;slot[7]=armour;slot[8]=boneView;slot[9]=claw;
            }else slot[5]=slot[6]=slot[7]=slot[8]=slot[9]=IntPtr.Zero;
            slot[10]=dark?relief:IntPtr.Zero;
            bindIn(ctx,0,11,slot);
            slot[0]=finalWrite;bindOut(ctx,0,1,slot,IntPtr.Zero);
            use(ctx,swords,IntPtr.Zero,0);dispatch(ctx,(w+7)/8,(h+7)/8,1);
            slot[0]=IntPtr.Zero;bindIn(ctx,8,1,slot);
            slot[0]=IntPtr.Zero;bindOut(ctx,0,1,slot,IntPtr.Zero);
            return ReadSurface(w,h,true);
        }
        void Resize(int w,int h,bool sky=false){
            if(width==w && height==h && (!sky || linearView!=IntPtr.Zero)){
                if(!preparing && (surface==null || !surface.Dispatcher.CheckAccess()))
                    surface=new WriteableBitmap(w,h,96,96,PixelFormats.Pbgra32,null);
                return;
            }
            ReleaseTargets();
            if(sky){
                var linear=Texture(w,h,10,0,0x88);
                linearWrite=View(linear,true,true);linearView=View(linear,false,true);
            }
            final=Texture(w,h,42,0,0x80);finalWrite=View(final,true,true);
            cpu=Texture(w,h,42,3,0);
            if(!preparing)surface=new WriteableBitmap(w,h,96,96,PixelFormats.Pbgra32,null);
            width=w;height=h;
        }
#if !SWORD_THEATRE
        internal BitmapSource Render(int w,int h,Uniforms frame,bool mirror=false){
            WarmSky(mirror);Resize(w,h,true);
            frame.width=w;frame.height=h;
            if(mirror)MirrorLake.Pose(ref frame);
            else LunarFlight.Pose(ref frame);
            update(ctx,constants,0,IntPtr.Zero,&frame,0,0);
            IntPtr* slot=stackalloc IntPtr[5];
            slot[0]=constants;bindConstants(ctx,0,1,slot);
            slot[0]=wrap;slot[1]=clamp;bindSamplers(ctx,0,2,slot);
            slot[0]=rock;slot[1]=heightModel;slot[2]=noise;slot[3]=grove;slot[4]=brushMap;bindIn(ctx,0,5,slot);
            slot[0]=linearWrite;bindOut(ctx,0,1,slot,IntPtr.Zero);
            use(ctx,mirror?mirrorShader:mainShader,IntPtr.Zero,0);dispatch(ctx,(w+7)/8,(h+7)/8,1);
            slot[0]=IntPtr.Zero;slot[1]=finalWrite;bindOut(ctx,0,2,slot,IntPtr.Zero);
            slot[0]=linearView;bindIn(ctx,5,1,slot);
            use(ctx,mirror?mirrorPost:postShader,IntPtr.Zero,0);dispatch(ctx,(w+7)/8,(h+7)/8,1);
            slot[0]=IntPtr.Zero;bindIn(ctx,5,1,slot);bindOut(ctx,1,1,slot,IntPtr.Zero);
            return ReadSurface(w,h);
        }
#endif
        BitmapSource ReadSurface(int w,int h,bool blade=false){
            copy(ctx,cpu,final);
            Memory2D pixels;Verify(map(ctx,cpu,0,1,0,out pixels));
            try{
                if(!preparing)surface.WritePixels(new Int32Rect(0,0,w,h),pixels.data,pixels.pitch*h,pixels.pitch);
            }finally{unmap(ctx,cpu,0);}
            if(preparing)return null;
#if DEV
            if(blade?SwordWash.Snapshot:MoonTide.Snapshot)return surface.Clone();
#endif
            return surface;
        }
    }
}
