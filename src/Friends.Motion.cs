// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows;
using System.Globalization;
using DC=System.Windows.Media.DrawingContext;
namespace YiShi {
    // A private album is opt-in, adjacent to the app or preview, never
    // discovered by scanning the user's profile, desktop, cloud or network.
    internal static class LocalAlbum {
        static readonly Lazy<string> folder=new Lazy<string>(Locate);
        internal static bool LocalFile(string path){
            if(!File.Exists(path))return false;
            const FileAttributes mask=FileAttributes.Directory|FileAttributes.ReparsePoint|FileAttributes.Offline;
            return (File.GetAttributes(path)&mask)==0;
        }
        static bool DirectorySafe(string path){
            return Directory.Exists(path) && (File.GetAttributes(path)&(FileAttributes.ReparsePoint|FileAttributes.Offline))==0;
        }
        static string Locate(){
            try{
                var home=new DirectoryInfo(AppDomain.CurrentDomain.BaseDirectory);
                if(home.Parent==null || home.FullName.StartsWith(@"\\",StringComparison.Ordinal))return null;
                if(new DriveInfo(home.Root.FullName).DriveType==DriveType.Network)return null;
                for(var p=home;p!=null;p=p.Parent)if(!DirectorySafe(p.FullName))return null;
                string dir=Path.Combine(home.Parent.FullName,"六测画册");
#if !ART_ONLY
                if(Package.Preview){
                    string trial=Path.GetFullPath(Path.Combine(SetupFlow.Origin,@"..\六测画册"));
                    if(Directory.Exists(trial))dir=trial;
                }
#endif
                if(!DirectorySafe(dir))return null;
                for(var check=new DirectoryInfo(dir);check!=null;check=check.Parent)
                    if(!DirectorySafe(check.FullName))return null;
                var marker=Path.Combine(dir,"画册启用.txt");
                if(!LocalFile(marker) || new FileInfo(marker).Length>128)return null;
                return File.ReadAllText(marker,Encoding.UTF8).Trim()=="YiShi.LocalAlbum.1"?dir:null;
            }catch(Exception){return null;}
        }
        internal static string Section(string name){
            try{
                var root=folder.Value;
                if(root==null || name!="动作")return null;
                var path=Path.Combine(root,name);
                return DirectorySafe(root) && DirectorySafe(path)?path:null;
            }catch(Exception){return null;}
        }
    }
    // A bounded, data-only clip. There is no embedded script, path, URI,
    // archive extraction, audio track, native media player or plugin loader.
    internal sealed class MotionStrip {
        internal readonly int Id,Count,Start,Length,Idle,Active;
        internal readonly string Name,Ending,Story;
        const int Rate=24;
        internal readonly int Side;
        readonly int FrameBytes;
        readonly string file;
        readonly long size;
        readonly int[] lens;
        readonly long[] offsets;
        readonly byte[][] sums;
        internal double Seconds {get{return Count/(double)Rate;}}
        internal double Span {get{return Length/(double)Rate;}}
        internal volatile bool Broken;
        static bool Regular(string file){
            var f=File.GetAttributes(file);
            return (f & (FileAttributes.ReparsePoint|FileAttributes.Directory|FileAttributes.Offline))==0;
        }
        static void Require(bool test){
            if(!test)throw new InvalidDataException("Invalid local animation data");
        }
        static string Label(BinaryReader b,int max){
            int n=b.ReadByte();
            Require(n>0 && n<=max*3);
            var bytes=b.ReadBytes(n);Require(bytes.Length==n);
            var text=new UTF8Encoding(false,true).GetString(bytes);
            Require(text.Length>0 && text.Length<=max);
            foreach(char c in text)Require(c>=0x4e00 && c<=0x9fff && Char.IsLetter(c));
            return text;
        }
        internal MotionStrip(string path,int id){
            file=path;
            Require(Regular(path));
            using(var f=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read))
            using(var b=new BinaryReader(f)){
                size=f.Length;
                Require(size>=128 && size<=(id>=20?320:115)*1024*1024);
                Require(Encoding.ASCII.GetString(b.ReadBytes(8))=="YISHIA1\n");
                Id=b.ReadInt32();
                Require(id==Id && ((id>=0 && id<=9)||(id>=20 && id<=28)));
                Side=b.ReadInt32();
                Require((Side==432 || (id>=20 && (Side==720 || Side==1440))) && b.ReadInt32()==Rate);
                FrameBytes=checked(4*Side*Side);
                Count=b.ReadInt32();Require(Count>=24 && Count<=144);
                Start=b.ReadInt32();Length=b.ReadInt32();Idle=b.ReadInt32();Active=b.ReadInt32();
                Require(Start>=0 && Start<Count && Length>=20 && Length<=Count-Start &&
                    Idle>=0 && Active>=0 && Idle<Count && Active<Count);
                Name=Label(b,5);Ending=Label(b,5);Story=Label(b,11);
                offsets=new long[Count];lens=new int[Count];sums=new byte[Count][];
                long next=f.Position+Count*36;
                for(int j=0;j<Count;j++){
                    lens[j]=b.ReadInt32();Require(lens[j]>0 && lens[j]<FrameBytes+8192);
                    offsets[j]=next;next+=lens[j];Require(next<=size);
                    sums[j]=b.ReadBytes(32);Require(sums[j].Length==32);
                }
                Require(next==size);
            }
        }
        internal static MotionStrip FindAt(string dir,int id){
            try{
                string path=Path.Combine(dir,id.ToString("00",CultureInfo.InvariantCulture)+".yclip");
                if(!Directory.Exists(dir) || (File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0 ||
                        !File.Exists(path))return null;
                return new MotionStrip(path,id);
            }catch(Exception){return null;}
        }
        internal static MotionStrip Find(int id){
            try{
                string home=AppDomain.CurrentDomain.BaseDirectory;
                if(home.StartsWith(@"\\",StringComparison.Ordinal))return null;
#if ART_ONLY
                if(id<10)return FindAt(Path.Combine(home,"motion"),id);
#else
                if(id<10)return FindAt(ResourceStore.MotionDir(id),id);
#endif
                var dir=LocalAlbum.Section("动作");
                return dir==null?null:FindAt(dir,id);
            }catch(Exception){return null;}
        }
        internal byte[] ReadFrame(int i){
            return ReadFrame(i,new byte[FrameBytes]);
        }
        byte[] ReadFrame(int i,byte[] bytes){
            Require(i>=0 && i<Count && Regular(file));
            byte[] chunk=new byte[lens[i]];
            using(var f=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read)){
                Require(f.Length==size);f.Position=offsets[i];ReadToEnd(f,chunk);
            }
            using(var hash=new SHA256Cng()){
                byte[] sum=hash.ComputeHash(chunk);
                for(int j=0;j<32;j++)Require(sum[j]==sums[i][j]);
            }
            using(var ms=new MemoryStream(chunk,false))
            using(var z=new DeflateStream(ms,CompressionMode.Decompress)){
                ReadToEnd(z,bytes);Require(z.ReadByte()==-1);
            }
            for(int n=4*Side;n<bytes.Length;n++)bytes[n]=unchecked((byte)(bytes[n]+bytes[n-4*Side]));
            return bytes;
        }
        static void ReadToEnd(Stream source,byte[] dest){
            int offset=0;
            while(offset<dest.Length){
                int n=source.Read(dest,offset,dest.Length-offset);
                if(n<=0)throw new EndOfStreamException();offset+=n;
            }
        }
        // WPF copies the bytes into the frozen bitmap. Reuse a decode buffer
        // per worker so that 24 fps does not add 47 MiB/s to the large heap.
        [ThreadStatic] static byte[] scratch;
        internal BitmapSource Decode(int i){
            if(scratch==null || scratch.Length!=FrameBytes)scratch=new byte[FrameBytes];
            var bytes=ReadFrame(i,scratch);
            var frame=BitmapSource.Create(Side,Side,96,96,PixelFormats.Pbgra32,null,bytes,Side*4);
            frame.Freeze();return frame;
        }
        readonly BitmapSource[] stills=new BitmapSource[2];
        internal BitmapSource Thumb(bool active){
            int k=active?1:0;if(stills[k]!=null)return stills[k];
            try{
                var source=Decode(active?Active:Idle);
                var visual=new DrawingVisual();
                // The same still feeds a 169 DIP preview on 150–200% DPI
                // screens. Keep its detail without retaining a whole take.
                int side=Id>=20?(Side==1440?512:336):144;
                RenderOptions.SetBitmapScalingMode(visual,BitmapScalingMode.HighQuality);
                using(var d=visual.RenderOpen())d.DrawImage(source,new Rect(0,0,side,side));
                var small=new RenderTargetBitmap(side,side,96,96,PixelFormats.Pbgra32);
                small.Render(visual);small.Freeze();
                return stills[k]=small;
            }catch(Exception){Broken=true;return null;}
        }
        internal int Position(double u,bool demo,bool slow){
            u=Math.Max(0,Math.Min(1,u));
            if(demo)return Math.Min(Count-1,(int)(Count*u));
            int n=slow?Math.Min(Count,Math.Max(Length+18,84)):Length;
            int from=Math.Max(0,Math.Min(Count-n,Start-(n-Length)/2));
            return from+Math.Min(n-1,(int)(n*u));
        }
        internal double Duration(bool demo,bool slow){
            return demo?Seconds:slow?Math.Min(Count,Math.Max(Length+18,84))/(double)Rate:Span;
        }
        // Keep at most one character's look-ahead queue. A quick switch
        // invalidates old work without scheduling a timer or blocking the UI.
        static readonly object gate=new object();
        static MotionStrip owner;
        static int epoch,requested;
        static bool queued;
        static readonly Dictionary<int,BitmapSource> cells=new Dictionary<int,BitmapSource>();
        static bool Near(int pos){return pos>=requested-1 && pos<=requested+7;}
        static void RenderAhead(object job){
            while(true){
                MotionStrip item;int pos,tag;
                lock(gate){
                    item=owner;tag=epoch;
                    if(item==null || item.Broken){queued=false;return;}
                    pos=requested;
                    while(pos<item.Count && Near(pos) && cells.ContainsKey(pos))pos++;
                    if(pos>=item.Count || !Near(pos)){queued=false;return;}
                }
                try{
                    var frame=item.Decode(pos);
                    lock(gate){if(epoch==tag && item==owner && Near(pos))cells[pos]=frame;}
                }catch(Exception){item.Broken=true;}
            }
        }
        internal static void Clear(){
            lock(gate){owner=null;cells.Clear();epoch++;}
        }
        internal void Prepare(int i){
            if(Broken)return;
            lock(gate){
                if(owner!=this){owner=this;epoch++;cells.Clear();}
                if(i!=requested){
                    requested=i;
                    foreach(int f in new List<int>(cells.Keys))if(!Near(f))cells.Remove(f);
                }
                if(queued)return;
                for(int k=i;k<=Math.Min(i+7,Count-1);k++){
                    if(!cells.ContainsKey(k)){
                        queued=true;
                        if(!ThreadPool.QueueUserWorkItem(RenderAhead))queued=false;
                        break;
                    }
                }
            }
        }
        internal BitmapSource Frame(int i){
            if(Broken)return null;
            BitmapSource ready;
            lock(gate){
                if(owner==this && cells.TryGetValue(i,out ready)){
                    if(i!=requested)Prepare(i);
                    return ready;
                }
            }
            // Always show the requested original frame, never interpolate or
            // deform a still if the user seeks to an unprimed time.
            try{
                ready=Decode(i);Prepare(i);
                lock(gate){if(owner==this && Near(i))cells[i]=ready;}
                return ready;
            }catch(Exception){Broken=true;return null;}
        }
        internal static int Cached {get{lock(gate)return cells.Count;}}
        internal static readonly MotionStrip[] All=Load();
        // Called on the UI thread after the optional cartoon pack changes.
        // Private clips are discovered only by the opt-in album loader.
        internal static void RefreshBundled(){
            Clear();
            for(int i=0;i<10;i++)All[i]=Find(i);
        }
        static MotionStrip[] Load(){
            var result=new MotionStrip[29];
            for(int i=0;i<result.Length;i++)if(i<10 || i>=20)result[i]=Find(i);
            return result;
        }
    }
}
