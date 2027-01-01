// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace YiShi {
    internal sealed class Lesson {
        internal string Set,Text,Translation,Answer,Meaning,Use;
        internal string[] Choices;
        internal int SceneIndex=-1;
        internal string Full {get{return Text.Replace("___",Answer);}}
        internal SpokenLine Line {get{return new SpokenLine{From="en",To="zh",heard=Full,translated=Translation,Side=3};}}
        internal static List<Lesson> Read(){
            var result=new List<Lesson>();
            int scene=0;
            try{
                string file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"lessons.tsv");
                foreach(var line in File.ReadLines(file,Encoding.UTF8)){
                    if(line.StartsWith("#") || line.Length>1500)continue;
                    var c=line.Split('\t');
                    bool quiz=c.Length==9 && c[0]=="Q" && c[2].Contains("___");
                    if(!quiz && !(c.Length==7 && c[0]=="D"))continue;
                    if(c.Any(String.IsNullOrWhiteSpace))continue;
                    var item=new Lesson{Set=c[1],Text=c[2],Translation=c[3],Answer=c[4],Meaning=c[5],Use=c[6]};
                    if(!quiz){if(scene>=40)continue;item.SceneIndex=scene++;}
                    if(quiz){
                        item.Choices=new[]{c[4],c[7],c[8]};
                        var slot=new Random((result.Count+1)*113).Next(3);
                        item.Choices[0]=item.Choices[slot];item.Choices[slot]=c[4];
                    }
                    result.Add(item);
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}
            return result;
        }
    }

    internal sealed class SavedReading {
        public bool Word{get;set;}
        public string Source{get;set;}
        public string Target{get;set;}
        public string Text{get;set;}
        public string Translation{get;set;}
        public string Usage{get;set;}
        internal bool Valid {
            get{return Language.Find(Source)!=null && Language.Find(Target)!=null && Source!=Target &&
                !String.IsNullOrWhiteSpace(Text) && Text.Length<=1200 && Translation!=null && Translation.Length<=3000 &&
                Usage!=null && Usage.Length<=900;}
        }
        internal bool Matches(SavedReading other){
            return other.Word==Word && other.Source==Source && Target==other.Target &&
                Text.Equals(other.Text,Word?StringComparison.OrdinalIgnoreCase:StringComparison.Ordinal);
        }
        internal SpokenLine Line {get{return new SpokenLine{From=Source,To=Target,heard=Text,translated=Translation,Side=3};}}
    }

    internal sealed class StudyLibrary {
        const int Maximum=500;
        const int Size=4*1024*1024;
        readonly string path=StudyPath("book.json");
        readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=Size,RecursionLimit=8};
        internal readonly List<SavedReading> Entries=new List<SavedReading>();
        internal bool ReadFailed {get;private set;}
#if DEV
        internal static string TestFolder;
#endif
        internal static string StudyPath(string leaf){
#if DEV
            if(!String.IsNullOrEmpty(TestFolder))return Path.Combine(TestFolder,leaf);
#endif
            var file=Options.FileName;
            return Path.Combine(Path.GetDirectoryName(file),Path.GetFileNameWithoutExtension(file)+"-study-"+leaf);
        }
        internal StudyLibrary(){
            try{
                var meta=new FileInfo(path);
                if(!meta.Exists)return;
                if(meta.Length>Size || (meta.Attributes&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
                var items=json.Deserialize<List<SavedReading>>(File.ReadAllText(path,Encoding.UTF8));
                if(items==null || items.Count>Maximum || items.Any(x=>x==null || !x.Valid))throw new InvalidDataException();
                Entries.AddRange(items);
            }catch{ReadFailed=true;}
        }
        internal bool Contains(SavedReading item){return Entries.Any(x=>x.Matches(item));}
        // Only explicit favorite actions enter this file. An invalid or locked
        // file must not be overwritten and a failed save must not alter the UI.
        internal string Toggle(SavedReading item){
            if(ReadFailed)return "收藏夹读取失败，未覆盖原文件";
            if(item==null || !item.Valid)return "内容过长或缺少语言信息，暂时无法收藏";
            var updated=Entries.Where(x=>!x.Matches(item)).ToList();
            if(updated.Count==Entries.Count){
                if(updated.Count>=Maximum)return "已收藏 500 条，请先移除几条";
                updated.Insert(0,item);
            }
            string tmp=null;
            try{
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                if(File.Exists(path) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)return "无法写入收藏夹";
                byte[] bytes=Encoding.UTF8.GetBytes(json.Serialize(updated));
                if(bytes.Length>Size)return "收藏夹文件过大，请先移除几条";
                var candidate=path+"."+Guid.NewGuid().ToString("N")+".tmp";
                using(var output=new FileStream(candidate,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                    tmp=candidate;output.Write(bytes,0,bytes.Length);output.Flush(true);
                }
                if(File.Exists(path))File.Replace(tmp,path,null);else File.Move(tmp,path);
                tmp=null;Entries.Clear();Entries.AddRange(updated);return "";
            }catch{return "未保存，请确认收藏夹目录可写";}
            finally{if(tmp!=null)try{File.Delete(tmp);}catch{}}
        }
    }
}
