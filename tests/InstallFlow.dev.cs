// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Automation;
using System.Collections.Generic;
namespace YiShi {
    internal sealed partial class Controller{
        internal void ProofKeys(){
            Wand.Ensure();hotkeysEnabled=true;
            int one=0x700+121,blocked=0x700+122;
            var guard=new FloatWindow(false,false);
            guard.Ensure();
            try{
                if(!Win.RegisterHotKey(guard.Hwnd,10,0x4007,122))throw new Exception("Need a spare test shortcut");
                if(Remap(4,one)!=null || !Menu.Face.Keys.Contains(4))throw new Exception("register");
                if(Remap(4,blocked)==null || Opt.Shortcuts[3]!=one || !Menu.Face.Keys.Contains(4))throw new Exception("rollback");
                if(Win.RegisterHotKey(guard.Hwnd,11,0x4007,121))throw new Exception("shortcut lost");
                Remap(4,0);
                if(!Win.RegisterHotKey(guard.Hwnd,11,0x4007,121))throw new Exception("shortcut still bound");
                Console.WriteLine("PASS native registration, collision rollback, removal");
            }finally{
                Win.UnregisterHotKey(guard.Hwnd,10);Win.UnregisterHotKey(guard.Hwnd,11);
                guard.Close();hotkeysEnabled=false;
            }
        }
        internal Downloads ProofDownload {get{return downloads;}}
        internal void ProofInstall(string style){OpenResources(new[]{ResourceStore.ForStyle(style)},style);}
    }
    internal static class InstallFlow{
        static IEnumerable<Button> Buttons(DependencyObject node){
            if(node is Button)yield return (Button)node;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
                foreach(var b in Buttons(VisualTreeHelper.GetChild(node,i)))yield return b;
        }
        static void Click(Downloads window,string name){
            window.Proof.UpdateLayout();
            var btn=Buttons(window.Proof).First(b=>AutomationProperties.GetName(b)==name && b.IsEnabled);
            btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        static void Pump(Func<bool> ok){
            var clock=Stopwatch.StartNew();
            while(!ok() && clock.ElapsedMilliseconds<60000){
                var frame=new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{frame.Continue=false;}));
                Dispatcher.PushFrame(frame);Thread.Sleep(5);
            }
            if(!ok())throw new Exception("timeout");
        }
        static void SaveWave(string path,Wave w){
            using(var f=new BinaryWriter(new FileStream(path,FileMode.Create,FileAccess.Write))){
                f.Write("RIFF".ToCharArray());f.Write(w.Pcm.Length+36);f.Write("WAVEfmt ".ToCharArray());
                f.Write(16);f.Write((short)1);f.Write((short)1);f.Write(w.Rate);f.Write(w.Rate*2);
                f.Write((short)2);f.Write((short)16);f.Write("data".ToCharArray());f.Write(w.Pcm.Length);f.Write(w.Pcm);
            }
        }
        static void CheckSparse(){
            var actual=ResourceStore.Packs.Where(x=>!x.IsArt && ResourceStore.Has(x.Id)).Select(x=>x.Id);
            var want=new[]{"core","lang-ja","multi","ocr-cjk","poly","lang-fr","ocr-latin"};
            if(!actual.OrderBy(x=>x).SequenceEqual(want.OrderBy(x=>x)))throw new Exception("unexpected assets: "+String.Join(",",actual));
            if(!ResourceStore.Pair("ja","fr").All(ResourceStore.Has) || !Wave.Supports("ja") || !Wave.Supports("fr") ||
                Wave.Supports("de") || Wave.Supports("en") || Wave.Supports("zh"))throw new Exception("voice readiness");
            if(ResourceStore.Resolve(ResourceStore.SpeechFor("de")).Single().Id!="lang-de" ||
                ResourceStore.Resolve(ResourceStore.Pair("ja","zh")).Single().Id!="lang-zh")throw new Exception("shared dependency");
        }
        static void LanguageChecks(Downloads d){
            d.Proof.UpdateLayout();
            foreach(var lang in Language.All){
                foreach(string action in new[]{"翻译","朗读"}){
                    if(Buttons(d.Proof).Count(b=>AutomationProperties.GetName(b)==Language.Label(lang.Code)+action)!=1)
                        throw new Exception("missing language control "+lang.Code+" "+action);
                }
            }
            Click(d,Language.Label("ja")+"翻译");Click(d,"开始下载");Pump(()=>!d.Busy);
            if(ResourceStore.Packs.Count(m=>!m.IsArt && ResourceStore.Has(m.Id))!=4 || !ResourceStore.TextFor("ja").All(ResourceStore.Has) ||
                Wave.Supports("ja") || ResourceStore.Has("lang-fr"))throw new Exception("Japanese text only");
            using(var engine=new LocalEngine()){
                var missing=engine.Run(new[]{"ファイル"},"ja","fr",true);
                if(missing[0]=="Fichier")throw new Exception("uninstalled table");
                Click(d,Language.Label("ja")+"朗读");Click(d,"开始下载");Pump(()=>!d.Busy);
                if(!Wave.Supports("ja") || Wave.Supports("fr") || ResourceStore.Has("voice-en") || ResourceStore.Has("voice-zh"))
                    throw new Exception("Japanese speech model");
                bool gated=false;
                try{engine.Say("こんにちは。","ja",0,1);}catch(InvalidOperationException){gated=true;}
                if(!gated)throw new Exception("voice terms gate");
                Click(d,Language.Label("fr")+"朗读");Click(d,"开始下载");Pump(()=>!d.Busy);
                if(!Wave.Supports("fr") || ResourceStore.Has("ocr-latin") ||
                    ResourceStore.Resolve(ResourceStore.TextFor("fr")).Single().Id!="ocr-latin")throw new Exception("French speech only");
                Click(d,Language.Label("fr")+"翻译");Click(d,"开始下载");Pump(()=>!d.Busy);
                CheckSparse();
                if(engine.Run(new[]{"ファイル"},"ja","fr",true)[0]!="Fichier" ||
                    engine.Run(new[]{"Édition"},"fr","ja",true)[0]!="編集")throw new Exception("new table in warmed engine");
                engine.Warm("ja","fr",true);engine.Warm("fr","ja",true);
                string sentence=engine.Draft("Où se trouve la gare la plus proche ?","fr","ja");
                if(String.IsNullOrWhiteSpace(sentence) || !sentence.Any(x=>x>=0x3040 && x<=0x9fff))throw new Exception("French to Japanese");
                Console.WriteLine("PASS 30 language controls, independent ja and fr, shared speech model consent gate, hot-loaded terms, both OCR models, fr to ja: "+sentence);
            }
            var start=new ProcessStartInfo(System.Reflection.Assembly.GetExecutingAssembly().Location,"--sparse"){
                WorkingDirectory=AppDomain.CurrentDomain.BaseDirectory,UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden};
            using(var p=Process.Start(start)){
                if(!p.WaitForExit(16000) || p.ExitCode!=0)throw new Exception("reopen sparse");
            }
            Console.WriteLine("PASS restart with exactly 7 components and no unrelated languages, synthesis or recognition");
        }
        [STAThread]static int Main(string[] args){
            Console.OutputEncoding=System.Text.Encoding.UTF8;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            if(!Package.Preview || !File.Exists("trial-proof.tag"))return 4;
            try{
                if(args.Length==1 && args[0]=="--sparse"){CheckSparse();return 0;}
                if(Directory.Exists(ResourceStore.Home))return 4;
                using(var c=new Controller(new Options())){
                    c.ProofKeys();
                    c.Action("theme.nyx");var d=c.ProofDownload;
                    if(d==null || c.Opt.Style!=Magic.OriginId)throw new Exception("installed early");
                    Click(d,"下载并应用");Pump(()=>!d.Busy);
                    if(c.Opt.Style!="nyx" || c.ProofDownload!=null)throw new Exception("not applied");
                    c.Action("resources");d=c.ProofDownload;
                    Click(d,"外观与动作");Click(d,"移除");Click(d,"确认移除");
                    if(c.Opt.Style!=Magic.OriginId || ResourceStore.Has("stars"))throw new Exception("not removed");
                    Click(d,"下载");Pump(()=>!d.Busy);
                    if(!ResourceStore.Has("classic") || ResourceStore.InstalledCount!=1)throw new Exception("single click");
                    Click(d,"一键下载全部外观");Click(d,"取消下载");Pump(()=>!d.Busy);
                    if(!ResourceStore.Has("classic") || ResourceStore.InstalledCount>=21)throw new Exception("cancel");
                    Click(d,"一键下载全部外观");Pump(()=>!d.Busy);
                    if(ResourceStore.InstalledCount!=21 || ResourceStore.Has("personal") || ResourceStore.Has("core") ||
                        c.Opt.Style!=Magic.OriginId || Magic.Styles.Count(ResourceStore.OwnsStyle)!=36 ||
                        MotionStrip.All.Take(10).Any(p=>p==null))throw new Exception("one click appearance install");
                    if(!Buttons(d.Proof).Any(b=>AutomationProperties.GetName(b)=="全部已安装" && !b.IsEnabled))throw new Exception("completion");
                    Console.WriteLine("PASS single-click skin, bulk cancel and resume, all 35 public additions active in 21 groups; no personal, voice, language or preference changes");
                    Click(d,"按语种下载");LanguageChecks(d);
                    Click(d,"轻量 · 中英翻译与朗读");Click(d,"开始下载");Pump(()=>!d.Busy);
                    if(!ResourceStore.Has("core") || ResourceStore.Has("listen"))throw new Exception("lite");
                    using(var engine=new LocalEngine()){
                        Console.WriteLine("PASS shell buttons, optional theme, automatic fallback and lite translation: "+engine.Draft("Can you hear me?","en","zh"));
                    }
                    Click(d,"下载");Click(d,"开始下载");Pump(()=>!d.Busy);
                    if(!ResourceStore.Has("listen"))throw new Exception("listen");
                    Click(d,Language.Label("zh")+"朗读");Click(d,"开始下载");Pump(()=>!d.Busy);
                    if(!ResourceStore.Has("voice-zh") || ResourceStore.Has("voice-en"))throw new Exception("voice");
                    using(var engine=new LocalEngine()){
                        for(int i=0;i<=1;i++){
                            var sample=engine.Say("你好，你能听清我说话吗？我刚换了耳机。我们明天下午三点见，好吗？","zh",i,1);
                            SaveWave("voice-"+i+".wav",sample);
                        }
                        Console.WriteLine("PASS separate speech downloads and two local synthesis previews; no device opened");
                    }
                    d.Close();
                    foreach(var p in ResourceStore.Packs.Where(p=>ResourceStore.Has(p.Id)).Reverse())ResourceStore.Remove(p);
                }
                return 0;
            }catch(Exception e){Console.WriteLine("FAIL "+e);return 1;}
        }
    }
}
