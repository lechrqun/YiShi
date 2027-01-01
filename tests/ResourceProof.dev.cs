// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
// Compile as a standalone DEV console in a fresh preview directory. The
// source argument is read-only. No external requests, audio I/O or user data.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;

namespace YiShi {
    internal static class ResourceProof {
        static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
        static string Source;
        static string InputDirectory(Module m){
            return Source;
        }
        static void Assert(bool ok,string label){if(!ok)throw new InvalidDataException(label);}
        static void Expect<T>(Action action) where T:Exception{
            try{action();}catch(T){return;}
            throw new InvalidOperationException("Expected "+typeof(T).Name);
        }
        static void Clean(){
            Assert(!Directory.EnumerateFileSystemEntries(ResourceStore.Home).Any(p=>Path.GetFileName(p).StartsWith(".")),
                "leftover installation files");
        }
        static void Reopen(int expected){
            var start=new ProcessStartInfo(Assembly.GetExecutingAssembly().Location,"--count "+expected){
                WorkingDirectory=Root,UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};
            using(var p=Process.Start(start)){
                Assert(p.WaitForExit(16000) && p.ExitCode==0,"re-open inventory "+expected);
            }
        }
        static void BadPackages(){
            Module m=ResourceStore.Item("stars");
            foreach(double limit in new[]{.1,.75,1.0}){
                using(var cut=new CancellationTokenSource()){
                    Expect<OperationCanceledException>(delegate{
                        ResourceStore.Install(m,InputDirectory(m),cut.Token,value=>{if(value>=limit)cut.Cancel();});
                    });
                    Assert(!ResourceStore.Has(m.Id),"cancelled module marked ready");
                    Clean();
                }
            }
            var bad=Directory.CreateDirectory(Path.Combine(Root,"bad-"+Guid.NewGuid().ToString("N"))).FullName;
            var wrong=Path.Combine(bad,m.Filename);
            File.WriteAllText(wrong,"incomplete");
            Expect<InvalidDataException>(delegate{ResourceStore.Install(m,bad,CancellationToken.None,x=>{});});
            byte[] data=File.ReadAllBytes(Path.Combine(Source,m.Filename));data[data.Length/2]^=1;
            File.WriteAllBytes(wrong,data);
            Expect<InvalidDataException>(delegate{ResourceStore.Install(m,bad,CancellationToken.None,x=>{});});
            Assert(!ResourceStore.Has(m.Id) && ResourceStore.InstalledCount==0,"wrong digest accepted");Clean();
            File.Delete(wrong);Directory.Delete(bad);
            Console.WriteLine("PASS copy, extraction and pre-commit cancellation, short file and wrong digest");
        }
        static void Install(Module m){
            double previous=0;
            ResourceStore.Install(m,InputDirectory(m),CancellationToken.None,delegate(double v){
                Assert(v>=previous-.000001 && v<=1.000001,"progress");previous=v;
            });
            Assert(previous>.999999 && ResourceStore.Has(m.Id),"module not ready: "+m.Id);
            string dir=Path.Combine(ResourceStore.Home,m.Id);
            var items=Directory.GetFiles(dir,"*",SearchOption.AllDirectories).Where(x=>Path.GetFileName(x)!=".ready").ToList();
            Assert(items.Count==m.Count && items.Sum(x=>new FileInfo(x).Length)==m.Size,"inventory: "+m.Id);
            if(m.IsArt){
                foreach(var file in items){
                    var leaf=Path.GetFileName(file);
                    if(file.EndsWith(".yclip")){
                        int id=int.Parse(m.Id.Substring(m.Id.StartsWith("album-")?6:3));
                        var strip=MotionStrip.Find(id);
                        Assert(strip!=null && strip.ReadFrame(0).Length>1000,"motion: "+leaf);
                    }else using(var stream=ResourceStore.Art("YiShi."+leaf)){
                        Assert(stream!=null && stream.Length==new FileInfo(file).Length,"art: "+leaf);
                    }
                }
            }
            Clean();Console.WriteLine("PASS "+m.Id+" "+m.Count+" entries "+m.Size+" bytes");
        }
        static void CheckCore(){
            Assert(!Wave.Supports("en") && File.Exists(Wave.ModelPath("wordnet.zip")),"unexpected speech model");
            using(var local=new LocalEngine()){
                var toChinese=local.Draft("Can we meet at the train station tomorrow?","en","zh");
                var toEnglish=local.Draft("我们明天在图书馆见面吧。","zh","en");
                Assert(toChinese.Any(c=>c>0x3400 && c<0x9fff) && toEnglish.ToLowerInvariant().Contains("library"),"translation");
                var word=local.Learn("carefully","Read the instructions carefully.","en","zh");
                Assert(!String.IsNullOrWhiteSpace(word.exampleTo) && !String.IsNullOrWhiteSpace(word.meaning) &&
                    !String.IsNullOrWhiteSpace(word.definition) && String.IsNullOrWhiteSpace(word.pron),"wordnet without voice");
                Console.WriteLine("PASS lite, bilingual translation + WordNet: "+toChinese+" / "+toEnglish+" / "+word.exampleTo);
            }
        }
        static void CheckEngines(){
            using(var local=new LocalEngine()){
                foreach(var l in Language.All){
                    var code=l.Code;
                    Assert(Wave.Supports(code),"voice path "+code);
                    var other=code=="en"?"ja":"en";
                    local.Warm(code,other,true);
                    if(code=="en")continue;
                    string term=File.ReadLines(Path.Combine(ResourceStore.Home,"lang-"+code,"terms.txt")).Skip(1).First();
                    Assert(local.Run(new[]{"File"},"en",code,true).Single()==term,"terminology "+code);
                }
                Console.WriteLine("PASS 15 languages: translation and OCR model initialization, language tables and voice paths");
                var word=local.Learn("reserve","","en","zh");
                Assert(word.meaning=="预订" && !String.IsNullOrWhiteSpace(word.pron),"speech lexicon");
                foreach(var lang in new[]{"en","zh"}){
                    string sentence=lang=="en"?"Could you tell me how to get to the train station?":"今天下午三点，我们一起去图书馆，好吗？";
                    Wave sample=local.Say(sentence,lang,0,1.0);
                    var pcm=SoundProof.Resample(sample);
                    var result=local.Practice(sentence,pcm,lang);
                    Assert(sample.Rate==24000 && sample.Pcm.Length>36000 && result.count>0 && result.matched>.6*result.count,"practice "+lang);
                    Console.WriteLine("PASS local "+lang+" synth + recognition: "+result.matched+"/"+result.count+" "+result.heard);
                    if(lang=="en")Assert(!String.IsNullOrWhiteSpace(local.Practice("",pcm,"en").heard),"AI dictation");
                }
                var fr=local.Draft("Good evening, how are you?","en","fr");
                Assert(!String.IsNullOrWhiteSpace(fr) && !fr.Contains("Good evening"),"multilingual translation");
                Expect<InvalidOperationException>(delegate{local.Say("Bonjour.","fr",0,1.0);});
                Console.WriteLine("PASS AI dictation, multilingual translation, extra voice consent gate: "+fr);
            }
        }
        static void RemoveAll(){
            Expect<InvalidOperationException>(delegate{ResourceStore.Remove(ResourceStore.Item("core"));});

            Expect<InvalidOperationException>(delegate{ResourceStore.Remove(ResourceStore.Item("voice-zh"));});
            var stars=ResourceStore.Item("stars");
            var extra=Path.Combine(ResourceStore.Home,"stars","extra-untracked.txt");
            File.WriteAllText(extra,"test-only");
            Expect<IOException>(delegate{ResourceStore.Remove(stars);});
            Assert(File.Exists(extra),"untracked file removed");
            Reopen(48);File.Delete(extra);Reopen(49);
            foreach(var m in ResourceStore.Packs.Reverse()){
                ResourceStore.Remove(m);
                Assert(!ResourceStore.Has(m.Id),"still installed "+m.Id);
            }
            Clean();Reopen(0);
            Assert(!Directory.EnumerateFileSystemEntries(ResourceStore.Home).Any(),"not empty");
            Console.WriteLine("PASS dependency guards, changed inventory protection, restart, full removal");
        }
        [STAThread]static int Main(string[] args){
            Console.OutputEncoding=Encoding.UTF8;
            try{
                if(!File.Exists(Path.Combine(Root,"resource-proof.tag")) || !Package.Preview ||
                    Directory.Exists(Path.Combine(Root,"engine")) || Package.Installed ||
                    !Path.GetFullPath(ResourceStore.Home).StartsWith(Path.GetFullPath(Root),StringComparison.OrdinalIgnoreCase))return 81;
                if(args.Length==2 && args[0]=="--count")
                    return ResourceStore.InstalledCount==int.Parse(args[1])?0:82;
                if(args.Length!=1 || Directory.Exists(ResourceStore.Home))return 83;
                Source=Path.GetFullPath(args[0]);
                Assert(ResourceStore.Packs.Length==49 && ResourceStore.InstalledCount==0 &&
                    ResourceStore.Packs.All(m=>m.Id!="motion" && File.Exists(Path.Combine(InputDirectory(m),m.Filename))),"fixture");
                Assert(ResourceStore.Resolve(new[]{"poly"}).Select(m=>m.Id).SequenceEqual(new[]{"core","poly"}),"resolve poly");
                Assert(ResourceStore.Resolve(new[]{"listen","voice-en"}).Count()==3,"resolve speech");
                BadPackages();
                foreach(var m in ResourceStore.Resolve(ResourceStore.Lite).ToArray())Install(m);
                CheckCore();
                foreach(var m in ResourceStore.Packs.Where(m=>!ResourceStore.Has(m.Id)))Install(m);
                Reopen(49);
                CheckEngines();
                RemoveAll();
                return 0;
            }catch(Exception error){Console.WriteLine("FAIL "+error);return 1;}
        }
    }
}
