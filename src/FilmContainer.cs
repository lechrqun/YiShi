// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Threading;
namespace YiShi {
    // ISO BMFF user extension box in a NEW COPY. Never edit or shift source tracks.
    // The original stco/co64 addresses and compressed audio/video bytes stay identical.
    internal static class FilmContainer {
        static readonly byte[] Id={0xd6,0x17,0x61,0x74,0xe3,0x85,0x46,0xc1,0x87,0x53,0x9b,0xb6,0x65,0xde,0x0b,0xc4};
        internal static bool MP4(string path){
            string ext=Path.GetExtension(path).ToLowerInvariant();
            return ext==".mp4"||ext==".m4v";
        }
        sealed class Layout {
            internal long Offset=-1,Length,OpenBox=-1;
        }
        static byte[] Read(Stream s,int length){
            byte[] b=new byte[length];int offset=0;
            while(offset<length){
                int n=s.Read(b,offset,length-offset);if(n==0)throw new InvalidDataException();offset+=n;
            }
            return b;
        }
        static long Size(byte[] b,int start,int n){
            long value=0;for(int i=0;i<n;i++)value=checked(value*256+b[start+i]);return value;
        }
        static void Size(Stream s,long n){
            if(n<8||n>UInt32.MaxValue)throw new InvalidDataException();
            byte[] data={(byte)(n>>24),(byte)(n>>16),(byte)(n>>8),(byte)n};s.Write(data,0,4);
        }
        static Layout Inspect(FileStream f){
            long offset=0,end=f.Length;
            bool iso=false,media=false,movie=false;
            var layout=new Layout();int count=0;
            while(offset<end){
                if(++count>100000||end-offset<8)throw new InvalidDataException();
                f.Position=offset;
                var header=Read(f,8);long length=Size(header,0,4);int first=8;
                string kind=Encoding.ASCII.GetString(header,4,4);
                if(length==1){length=Size(Read(f,8),0,8);first=16;}
                else if(length==0){layout.OpenBox=offset;length=end-offset;}
                if(length<first||length>end-offset)throw new InvalidDataException();
                if(kind=="ftyp")iso=true;
                if(kind=="moov")movie=true;
                if(kind=="mdat")media=true;
                if(kind=="uuid" && length>=first+16 && Read(f,16).SequenceEqual(Id)){
                    if(length-first-16<=0||length-first-16>SubtitleFiles.Limit)throw new InvalidDataException();
                    layout.Offset=offset;layout.Length=length;
                }
                offset+=length;
            }
            if(!iso||!media||!movie)throw new InvalidDataException();
            return layout;
        }
        internal static List<SpokenLine> Track(string path){
            if(!MP4(path)||!FilmFile.Local(path))return null;
            using(var file=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
                var layout=Inspect(file);
                if(layout.Offset<0)return IsoTextTrack.Load(file);
                file.Position=layout.Offset;
                int header=Size(Read(file,4),0,4)==1?32:24;
                file.Position=layout.Offset+header;
                return YiSub.Decode(Read(file,(int)layout.Length-header));
            }
        }
        internal static void Export(string source,string destination,byte[] packet,CancellationToken stop,Action<double> report){
            if(!FilmFile.Local(source)||!MP4(source)||!Locations.Local(destination)||!MP4(destination)||
                Locations.Same(source,destination)||File.Exists(destination))throw new IOException("请另选一个新的 MP4 文件名，保留原片。");
            var check=YiSub.Decode(packet);
            string tmp=Path.Combine(Path.GetDirectoryName(destination),".YiShi-"+Guid.NewGuid().ToString("N")+".mp4");
            bool owns=false;
            try{
                using(var input=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read,262144,FileOptions.SequentialScan)){
                    var layout=Inspect(input);long length=input.Length;
                    if(layout.Offset>=0){
                        if(layout.Offset+layout.Length!=length)throw new InvalidDataException();
                        length=layout.Offset;
                    }
                    if(new DriveInfo(Path.GetPathRoot(tmp)).AvailableFreeSpace<length+packet.Length+1048576)
                        throw new IOException("空间不足，请改存到其他磁盘。");
                    using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None,262144,FileOptions.SequentialScan)){
                        owns=true;input.Position=0;int pct=-1;byte[] buf=new byte[1048576];
                        while(input.Position<length){
                            stop.ThrowIfCancellationRequested();
                            int n=input.Read(buf,0,(int)Math.Min(buf.Length,length-input.Position));
                            if(n==0)throw new EndOfStreamException();
                            output.Write(buf,0,n);
                            int v=(int)(input.Position*98d/length);if(v!=pct){pct=v;report(v/100d);}
                        }
                        if(layout.OpenBox>=0 && layout.OpenBox<length){
                            output.Position=layout.OpenBox;Size(output,length-layout.OpenBox);output.Position=length;
                        }
                        Size(output,packet.Length+24);
                        output.Write(Encoding.ASCII.GetBytes("uuid"),0,4);
                        output.Write(Id,0,16);output.Write(packet,0,packet.Length);output.Flush(true);
                    }
                }
                stop.ThrowIfCancellationRequested();
                var read=Track(tmp);
                if(read==null||read.Count!=check.Count)throw new InvalidDataException();
                stop.ThrowIfCancellationRequested();
                File.Move(tmp,destination);owns=false;report(1);
            }finally{if(owns&&File.Exists(tmp))try{File.Delete(tmp);}catch{}}
        }
    }
}
