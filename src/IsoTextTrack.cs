// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
namespace YiShi {
    // Non-fragmented ISO BMFF tx3g subtitles. We read only bounded sample tables and
    // UTF text from media-data boxes, never external data references or video frames.
    internal sealed class IsoTextTrack {
        struct Box {
            internal string Type;
            internal long Start,End;
        }
        readonly Stream file;
        int boxes;
        readonly byte[] buffer=new byte[8];
        IsoTextTrack(Stream source){file=source;}
        const int Cap=120000;
        long Read(long pos,int length,long end){
            if(pos<0||pos>end-length||length>8||length<1)throw new InvalidDataException();
            file.Position=pos;int used=0;
            while(used<length){
                int n=file.Read(buffer,used,length-used);
                if(n==0)throw new EndOfStreamException();used+=n;
            }
            long x=0;
            for(int i=0;i<length;i++)x=checked(x*256+buffer[i]);
            return x;
        }
        long Val(Box b,long offset,int bytes=4){
            if(b.Type==null || offset<0)throw new InvalidDataException();
            return Read(checked(b.Start+offset),bytes,b.End);
        }
        string Name(Box b,int offset){Val(b,offset);return Encoding.ASCII.GetString(buffer,0,4);}
        List<Box> Boxes(Box parent){
            var children=new List<Box>();if(parent.Type==null)return children;
            long offset=parent.Start;
            while(offset<parent.End){
                if(++boxes>22000)throw new InvalidDataException();
                long length=Read(offset,4,parent.End);
                Read(offset+4,4,parent.End);string kind=Encoding.ASCII.GetString(buffer,0,4);int size=8;
                if(length==1){size=16;length=Read(offset+8,8,parent.End);}
                if(length==0)length=parent.End-offset;
                if(length<size||length>parent.End-offset)throw new InvalidDataException();
                children.Add(new Box{Start=offset+size,End=offset+length,Type=kind});offset+=length;
            }
            return children;
        }
        static Box Find(List<Box> boxes,string name){return boxes.FirstOrDefault(b=>b.Type==name);}
        int Count(Box b,int at){
            long value=Val(b,at);if(value>Cap||value==0)throw new InvalidDataException();return (int)value;
        }
        int Scale(Box header){
            long value=Val(header,Val(header,0,1)==1?20:12);
            if(value<1||value>Int32.MaxValue)throw new InvalidDataException();
            return (int)value;
        }
        double Leading(List<Box> track,int scale,int movieScale){
            var edit=Find(Boxes(Find(track,"edts")),"elst");if(edit.Type==null)return 0;
            int fields=Val(edit,0,1)==1?8:4;
            int count=Count(edit,4);if(count>2)return 0;
            double prior=0;
            for(int i=0;i<count;i++){
                long pos=8+i*(fields*2+4),interval=Val(edit,pos,fields);
                if(Val(edit,pos+fields,1)==255){prior+=interval*1000d/movieScale;continue;}
                return prior-Val(edit,pos+fields,fields)*1000d/scale;
            }
            return 0;
        }
        List<SpokenLine> ReadText(List<Box> track,List<Box> roots,int movieScale){
            var media=Boxes(Find(track,"mdia"));
            var handle=Find(media,"hdlr");
            if(handle.Type==null || !new[]{"text","sbtl","subt"}.Contains(Name(handle,8)))return null;
            int scale=Scale(Find(media,"mdhd"));
            var stbl=Boxes(Find(Boxes(Find(media,"minf")),"stbl"));
            var desc=Find(stbl,"stsd");
            if(desc.Type==null || Name(desc,12)!="tx3g")return null;
            var sizes=Find(stbl,"stsz");var times=Find(stbl,"stts");var map=Find(stbl,"stsc");
            var offsets=Find(stbl,"stco");int field=4;
            if(offsets.Type==null){offsets=Find(stbl,"co64");field=8;}
            int total=Count(sizes,8),groups=Count(times,4),mapping=Count(map,4),chunks=Count(offsets,4);
            long fixedSize=Val(sizes,4);
            var ms=new int[total+1];
            long ticks=0;int sample=0;
            double leading=Leading(track,scale,movieScale);
            if(Math.Abs(leading)>864000000)throw new InvalidDataException();
            for(int k=0;k<groups;k++){
                long n=Val(times,8+k*8),delta=Val(times,12+k*8);
                if(n>total-sample)throw new InvalidDataException();
                for(int j=0;j<n;j++){
                    double point=ticks*1000d/scale+leading;
                    if(point>864000000)throw new InvalidDataException();
                    ms[sample++]=(int)Math.Max(0,Math.Round(point));ticks+=delta;
                }
            }
            if(sample!=total || ticks*1000d/scale+leading>864000000)throw new InvalidDataException();
            ms[total]=(int)Math.Max(0,Math.Round(ticks*1000d/scale+leading));
            int row=0;long lengthSum=0;
            var spans=roots.Where(b=>b.Type=="mdat").ToArray();
            if(spans.Length==0||spans.Length>128||Val(map,8)!=1)throw new InvalidDataException();
            var result=new List<SpokenLine>();sample=0;
            for(int c=1;c<=chunks;c++){
                if(row+1<mapping&&Val(map,8+(row+1)*12)==c)row++;
                long samples=Val(map,12+row*12);
                if(samples<=0||samples>total-sample||Val(map,16+row*12)!=1)throw new InvalidDataException();
                long pos=Val(offsets,8+(c-1)*field,field);
                for(int j=0;j<samples;j++,sample++){
                    long size=fixedSize==0?Val(sizes,12+sample*4):fixedSize;
                    if(size>131072 || !spans.Any(s=>pos>=s.Start&&pos<=s.End-size) || (lengthSum+=size)>SubtitleFiles.Limit)throw new InvalidDataException();
                    if(size>=2 && ms[sample+1]>ms[sample]){
                        int len=(int)Read(pos,2,pos+size);
                        if(len>size-2||len>SubtitleFiles.MaxText*4)throw new InvalidDataException();
                        if(len!=0){
                            var bytes=new byte[len];
                            int got=0;
                            while(got<len){int take=file.Read(bytes,got,len-got);if(take==0)throw new EndOfStreamException();got+=take;}
                            string words;
                            using(var reader=new StreamReader(new MemoryStream(bytes,false),SubtitleFiles.Utf8,true))
                                words=reader.ReadToEnd().Trim().Replace("\r\n","\n");
                            if(words.Length>SubtitleFiles.MaxText)throw new InvalidDataException();
                            var parts=words.Split('\n');
                            bool dual=parts.Length==2&&SubtitleFiles.DifferentScripts(parts[0],parts[1]);
                            if(words!=""&&words.IndexOf('\0')<0)
                                result.Add(new SpokenLine{Side=2,ExactTime=true,startMs=ms[sample],endMs=ms[sample+1],
                                    heard=dual?parts[0]:words,translated=dual?parts[1]:""});
                        }
                    }
                    pos+=size;
                }
            }
            return sample==total&&result.Count>0&&result.Count<=SubtitleFiles.MaxRows?result:null;
        }
        internal static List<SpokenLine> Load(Stream file){
            try{
                var reader=new IsoTextTrack(file);
                var roots=reader.Boxes(new Box{Type="file",Start=0,End=file.Length});
                var movie=reader.Boxes(Find(roots,"moov"));int scale=reader.Scale(Find(movie,"mvhd"));
                foreach(var t in movie.Where(b=>b.Type=="trak")){
                    var rows=reader.ReadText(reader.Boxes(t),roots,scale);
                    if(rows!=null)return rows;
                }
            }catch(IOException){}catch(InvalidDataException){}catch(OverflowException){}catch(DecoderFallbackException){}
            return null;
        }
    }
}
