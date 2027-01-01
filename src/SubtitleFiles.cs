// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace YiShi {
    // Use only explicit local files and exact companion names; never scan an entire library.
    internal static class SubtitleFiles {
        internal const int Limit=16*1024*1024,MaxRows=60000,MaxText=12000;
        internal static readonly UTF8Encoding Utf8=new UTF8Encoding(false,true);
        static readonly Regex TimePattern=new Regex(@"^\s*((?:\d{1,3}:)?\d{1,2}:\d{2}[.,]\d{1,3})\s*-->\s*((?:\d{1,3}:)?\d{1,2}:\d{2}[.,]\d{1,3})(?:\s+.*)?$",RegexOptions.CultureInvariant);
        static int Ms(string value){
            string[] fields=value.Replace(',','.').Split(':','.');
            int last=fields.Length-1;
            int hrs=last==3?Int32.Parse(fields[0],CultureInfo.InvariantCulture):0;
            int min=Int32.Parse(fields[last-2],CultureInfo.InvariantCulture),sec=Int32.Parse(fields[last-1],CultureInfo.InvariantCulture);
            if(hrs>240||min>=60||sec>=60)throw new InvalidDataException();
            return (((hrs*60)+min)*60+sec)*1000+Int32.Parse(fields[last].PadRight(3,'0'),CultureInfo.InvariantCulture);
        }
        static string Plain(string s){
            string plain=Regex.Replace(s,@"</?(?:i|b|u|c(?:\.[\w-]+)?|font(?: [^>]{0,200})?|v(?: [^>]{0,200})?)>", "",RegexOptions.IgnoreCase);
            return System.Net.WebUtility.HtmlDecode(plain).Trim();
        }
        internal static List<SpokenLine> TextTrack(string text){
            if(text.Length>Limit || text.IndexOf('\0')>=0)throw new InvalidDataException();
            var lines=new List<SpokenLine>();
            string[] all=text.TrimStart('\uFEFF').Replace("\r\n","\n").Replace('\r','\n').Split('\n');
            for(int i=0;i<all.Length;i++){
                if(all[i].Length>MaxText)throw new InvalidDataException();
                if(all[i].StartsWith("NOTE ",StringComparison.Ordinal)||all[i]=="NOTE"||all[i]=="STYLE"||all[i]=="REGION"){
                    while(i<all.Length&&!String.IsNullOrWhiteSpace(all[i]))i++;
                    continue;
                }
                if(!all[i].Contains("-->"))continue;
                var m=TimePattern.Match(all[i]);if(!m.Success)continue;
                int first=Ms(m.Groups[1].Value),end=Ms(m.Groups[2].Value);var body=new List<string>();int length=0;
                while(i+1<all.Length&&!String.IsNullOrWhiteSpace(all[i+1])&&!TimePattern.IsMatch(all[i+1])){
                    string row=all[++i];length+=row.Length;
                    if(length>MaxText)throw new InvalidDataException();
                    row=Plain(row);if(row!="")body.Add(row);
                }
                if(end<=first||body.Count==0)continue;
                string original=String.Join("\n",body),translated="";
                if(body.Count==2 && DifferentScripts(body[0],body[1])){
                    original=body[0];translated=body[1];
                }
                lines.Add(new SpokenLine{startMs=first,endMs=end,heard=original,translated=translated,Side=2,ExactTime=true});
                if(lines.Count>MaxRows)throw new InvalidDataException();
            }
            if(lines.Count==0)throw new InvalidDataException("未找到可用的字幕时间轴");
            return lines.OrderBy(x=>x.startMs).ToList();
        }
        static int Script(string s){
            if(Regex.IsMatch(s,@"[\u3040-\u30ff]"))return 1;
            if(Regex.IsMatch(s,@"[\u3400-\u9fff]"))return 2;
            if(Regex.IsMatch(s,@"[\uac00-\ud7af]"))return 3;
            if(Regex.IsMatch(s,@"[\u0400-\u04ff]"))return 4;
            if(Regex.IsMatch(s,@"[a-zA-Z]"))return 5;
            return 0;
        }
        internal static bool DifferentScripts(string a,string b){
            int x=Script(a),y=Script(b);return x!=0 && y!=0 && x!=y;
        }
        internal static bool Supported(string file){
            return new[]{".srt",".vtt",".yisub"}.Contains(Path.GetExtension(file).ToLowerInvariant());
        }
        internal static List<SpokenLine> Read(string path){
            if(!Locations.Local(path)||!File.Exists(path)||!Supported(path))throw new FileNotFoundException();
            byte[] bytes;
            using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
                if(f.Length==0||f.Length>Limit)throw new InvalidDataException();
                bytes=new byte[(int)f.Length];int pos=0,n;
                while(pos<bytes.Length&&(n=f.Read(bytes,pos,bytes.Length-pos))>0)pos+=n;
                if(pos!=bytes.Length)throw new InvalidDataException();
            }
            if(path.EndsWith(".yisub",StringComparison.OrdinalIgnoreCase))return YiSub.Decode(bytes);
            string text;
            try{
                using(var stream=new MemoryStream(bytes,false))
                using(var r=new StreamReader(stream,Utf8,true))text=r.ReadToEnd();
            }catch(DecoderFallbackException){
                text=Encoding.GetEncoding(936,EncoderFallback.ExceptionFallback,DecoderFallback.ExceptionFallback).GetString(bytes);
            }
            return TextTrack(text);
        }
        internal static string Companion(string media){
            string stem=Path.Combine(Path.GetDirectoryName(media),Path.GetFileNameWithoutExtension(media));
            foreach(string name in new[]{".yisub",".一式.yisub",".srt",".一式.srt",".vtt",".一式.vtt",".zh.srt",".zh-CN.srt",".en.srt"}){
                string file=stem+name;
                if(File.Exists(file)&&Locations.Local(file))return file;
            }
            return null;
        }
        internal static string Vtt(IList<SpokenLine> rows,bool dual){
            var text=new StringBuilder("WEBVTT\n\nNOTE Subtitles processed with YiShi 1.0.0\n\n");
            for(int i=0;i<rows.Count;i++){
                var item=rows[i];
                text.Append(FilmFile.Clock(item.startMs).Replace(',','.')).Append(" --> ")
                    .Append(FilmFile.Clock(FilmFile.CueEnd(rows,i)).Replace(',','.')).Append('\n');
                text.Append(FilmFile.Subtitle(item,dual).Replace("&","&amp;").Replace("<","&lt;").Replace(">","&gt;")).Append("\n\n");
            }
            return text.ToString();
        }
    }
}
