// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Linq;

namespace YiShi {
    // A portable, offline subtitle document. This digest detects corruption only.
    // It contains no device ID, recipient ID, name, source pathname or secret.
    internal static class YiSub {
        static readonly byte[] Magic=Encoding.ASCII.GetBytes("YiShi.Subtitles/1\n");
        const string Tag="一式 · YiShi 1.0.0";
        internal static byte[] Encode(IList<SpokenLine> rows,bool dual){
            if(rows==null||rows.Count<1||rows.Count>SubtitleFiles.MaxRows)throw new InvalidDataException();
            using(var body=new MemoryStream()){
                using(var deflate=new DeflateStream(body,CompressionLevel.Optimal,true))
                using(var w=new BinaryWriter(deflate,SubtitleFiles.Utf8)){
                    w.Write(Tag);w.Write(rows.Count);
                    int prev=-1;long size=0;
                    for(int i=0;i<rows.Count;i++){
                        var x=rows[i];int start=x.startMs,end=FilmFile.CueEnd(rows,i);
                        if(start<prev||start<0||end<=start||end>864000000)throw new InvalidDataException();
                        prev=start;
                        string a=(x.heard??"").Trim(),b=(x.translated??"").Trim();
                        if(a==b)b="";
                        if(!dual && b!=""){a=b;b="";}
                        if(a==""&&b!=""){a=b;b="";}
                        if(a==""||a.Length+b.Length>SubtitleFiles.MaxText)throw new InvalidDataException();
                        size+=SubtitleFiles.Utf8.GetByteCount(a)+SubtitleFiles.Utf8.GetByteCount(b)+18;
                        if(size>SubtitleFiles.Limit-512)throw new InvalidDataException();
                        w.Write(start);w.Write(end);w.Write(a);w.Write(b);
                    }
                }
                if(body.Length>SubtitleFiles.Limit-100)throw new InvalidDataException();
                using(var stream=new MemoryStream()){
                    stream.Write(Magic,0,Magic.Length);
                    body.Position=0;body.CopyTo(stream);
                    using(var sha=SHA256.Create()){
                        var digest=sha.ComputeHash(stream.GetBuffer(),0,(int)stream.Length);
                        stream.Write(digest,0,digest.Length);
                    }
                    return stream.ToArray();
                }
            }
        }
        internal static List<SpokenLine> Decode(byte[] packet){
            if(packet==null || packet.Length<Magic.Length+36 || packet.Length>SubtitleFiles.Limit ||
               !packet.Take(Magic.Length).SequenceEqual(Magic))throw new InvalidDataException("无法识别一式字幕版本");
            int n=packet.Length-32;
            using(var sha=SHA256.Create()){
                if(!sha.ComputeHash(packet,0,n).SequenceEqual(packet.Skip(n)))throw new InvalidDataException("一式字幕校验未通过");
            }
            using(var src=new MemoryStream(packet,Magic.Length,n-Magic.Length,false))
            using(var zip=new DeflateStream(src,CompressionMode.Decompress))
            using(var plain=new MemoryStream()){
                var data=new byte[32768];int got;
                while((got=zip.Read(data,0,data.Length))>0){
                    if(plain.Length+got>SubtitleFiles.Limit)throw new InvalidDataException();
                    plain.Write(data,0,got);
                }
                plain.Position=0;
                using(var r=new BinaryReader(plain,SubtitleFiles.Utf8)){
                    if(r.ReadString()!=Tag)throw new InvalidDataException();
                    int count=r.ReadInt32();if(count<1||count>SubtitleFiles.MaxRows)throw new InvalidDataException();
                    var result=new List<SpokenLine>(count);
                    int prev=-1;
                    for(int i=0;i<count;i++){
                        int start=r.ReadInt32(),end=r.ReadInt32();
                        string first=r.ReadString(),second=r.ReadString();
                        if(start<0 || start<prev || end<=start || end>864000000 || first.Length==0 ||
                            first.Length+second.Length>SubtitleFiles.MaxText || first.IndexOf('\0')>=0 || second.IndexOf('\0')>=0)
                            throw new InvalidDataException();
                        prev=start;
                        result.Add(new SpokenLine{heard=first,translated=second,startMs=start,endMs=end,ExactTime=true,Side=2});
                    }
                    if(plain.Position!=plain.Length)throw new InvalidDataException();
                    return result;
                }
            }
        }
    }
}
