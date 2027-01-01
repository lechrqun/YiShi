// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace YiShi {
    // Called by Setup before committing the new version. No UI, capture or
    // preference files. Portable users can run this diagnostic themselves.
    internal static class Package {
        static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
        // The legacy marker selects the local resource and settings layout. Release status is independent.
        internal static readonly bool Preview=File.Exists(Path.Combine(Root,"preview.tag"));
        internal static bool Lite {get{return !ResourceStore.Has("multi");}}
        internal static string Edition {get{return ("Windows x64 · "+I18n.T("正式版"))+" · "+(Lite?"按需安装":"多语种");}}
        public static bool Bundled{get{return File.Exists(Path.Combine(Root,"files.sha256"));}}
        public static bool Installed{get{return File.Exists(Path.Combine(Root,"installed.tag"));}}
        static bool ReferencePoint(string path){
            return (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0;
        }
        internal static readonly HashSet<string> UnsafeExtra=new HashSet<string>(new[]{
            ".exe",".com",".dll",".sys",".pyd",".py",".pyw",".pyc",".pyo",".pth","._pth",".zip",".jar",
            ".bat",".cmd",".ps1",".vbs",".vbe",".js",".jse",".scr",".msc",".cpl",".msi",".reg",".hta",".wsf",
            ".ocx",".config",".manifest",".lnk",".url",".yclip"
        },StringComparer.OrdinalIgnoreCase);
        internal static bool Relative(string name){
            if(String.IsNullOrWhiteSpace(name) || name.Length>500 || name.IndexOf('\\')>=0 ||
               name.Contains(":") || name.Contains("//") || name[0]=='/')return false;
            foreach(string segment in name.Split('/')){
                if(segment=="" || segment.Trim()!=segment || segment.EndsWith(".") ||
                   segment.IndexOfAny(Path.GetInvalidFileNameChars())>=0)return false;
                var stem=segment.Split('.')[0].Trim().ToUpperInvariant();
                if(stem=="CON" || stem=="AUX" || stem=="PRN" || stem=="NUL" ||
                    System.Text.RegularExpressions.Regex.IsMatch(stem,@"^(COM|LPT)[0-9¹²³]$"))return false;
            }
            return true;
        }
        internal static bool FileLine(string entry,out string relative){
            relative=null;
            if(entry==null || entry.Length<67 || entry.Substring(64,2)!="  ")return false;
            for(int i=0;i<64;i++)if(!Uri.IsHexDigit(entry[i]))return false;
            relative=entry.Substring(66);
            return Relative(relative);
        }
        static string VerifyLocation(string home,string name,HashSet<string> validDirectories){
            string path=home;
            foreach(var part in name.Split('/')){
                path=Path.Combine(path,part);
                if(validDirectories.Contains(path))continue;
                var attrs=File.GetAttributes(path);
                if((attrs&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException();
                if((attrs&FileAttributes.Directory)!=0)validDirectories.Add(path);
            }
            return path;
        }
        internal static bool Inspect(string home,HashSet<string> seen){
            if(ReferencePoint(home))return false;
            var root=new DirectoryInfo(home);
            var manifest=Path.Combine(home,"files.sha256");
            if(ReferencePoint(manifest) || new FileInfo(manifest).Length>4*1024*1024)return false;
            var checkedDirs=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            using(var hash=new SHA256Cng()){
                foreach(var entry in File.ReadLines(manifest,new UTF8Encoding(false,true))){
                    string name;
                    if(!FileLine(entry,out name) || !seen.Add(name) || seen.Count>30000)return false;
                    string path=VerifyLocation(home,name,checkedDirs);
                    using(var stream=File.OpenRead(path)){
                        string digest=BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","");
                        if(!String.Equals(digest,entry.Substring(0,64),StringComparison.OrdinalIgnoreCase))return false;
                    }
                }
            }
            if(seen.Count==0)return false;
            // Never descend into arbitrary portable-user directories. Inspect
            // every tracked subtree and require all active code to be listed.
            var todo=new Stack<DirectoryInfo>();todo.Push(root);
            while(todo.Count>0){
                var dir=todo.Pop();
                foreach(var entry in dir.EnumerateFileSystemInfos()){
                    bool folder=(entry.Attributes&FileAttributes.Directory)!=0;
                    if(folder && !checkedDirs.Contains(entry.FullName)){
                        if(dir.FullName==root.FullName && !entry.Name.Equals("motion",StringComparison.OrdinalIgnoreCase) &&
                           !entry.Name.Equals("engine",StringComparison.OrdinalIgnoreCase) &&
                           !entry.Name.Equals("models",StringComparison.OrdinalIgnoreCase))continue;
                        return false;
                    }
                    if((entry.Attributes&FileAttributes.ReparsePoint)!=0)return false;
                    if(folder){todo.Push((DirectoryInfo)entry);continue;}
                    string rel=entry.FullName.Substring(root.FullName.TrimEnd('\\').Length+1).Replace('\\','/');
                    if(seen.Contains(rel) || rel=="files.sha256")continue;
                    if(dir.FullName!=root.FullName || UnsafeExtra.Contains(entry.Extension))return false;
                }
            }
            return true;
        }
        public static int Check(){
            // The installer verifies just the immutable shell. Every optional
            // module has an independently pinned archive and install record.
            if(!Bundled)return 10;
            try{
                var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if(!Inspect(Root,seen))return 11;
                foreach(string item in new[]{"一式.exe","bridge.py","translate.py","vision.py","glossary.tsv",
                        "voice.py","say.py","yishi-cpu.dll","yishi-vulkan.dll","natural_zh.py","polyglot.py","learning.py","lessons.tsv","phrases.tsv",
                        "notices/VOICE.md","notices/Supertonic-3-OpenRAIL.txt","notices/WordNet-3.0.txt",
                        "models.lock.json","notices/README.md","notices/MOON.md","LICENSE"})
                    if(!seen.Contains(item))return 11;
                if(ResourceStore.Packs.Length!=40)return 11;
            }catch{return 11;}
            return 0;
        }
    }
}
