// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using System.Windows.Media.Imaging;

namespace YiShi{
    internal static class TrialProof{
        static void Check(bool test,string msg){if(!test)throw new Exception(msg);}
        static void Snap(string name,FrameworkElement v,int w,int h){
            StudioProof.Layout(v,w,h);
            var bmp=new RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
            bmp.Render(v);
            File.WriteAllBytes("proof/"+name+".png",Preview.Bytes(bmp));
        }
        static void Frames(){
            var frame=new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{frame.Continue=false;}));
            Dispatcher.PushFrame(frame);Thread.Sleep(4);
        }
        static void Time(Controller c,int tenths){
            var sw=Stopwatch.StartNew();
            c.Opt.Motion="custom";c.Opt.MotionTenths=tenths;
            c.Fx.Cast(c.Wand,c.Opt,false);
            sw.Restart();
            while(c.Fx.Playing && sw.ElapsedMilliseconds<4000)Frames();
            long elapsed=sw.ElapsedMilliseconds;
            Check(!c.Fx.Playing && Math.Abs(elapsed-tenths*100)<200,"duration "+elapsed);
            Console.WriteLine("PASS animation {0}ms, observed {1}ms ({2} frames), without translation completion",tenths*100,elapsed,c.Fx.Frames);
        }
        [STAThread] static int Main(){
            Console.OutputEncoding=System.Text.Encoding.UTF8;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            if(!Package.Preview || !File.Exists("trial-proof.tag"))return 4;
            try{
                Directory.CreateDirectory("proof");
                var opt=new Options();bool visit;
                Check(ResourceStore.Packs.Length==17 && ResourceStore.InstalledCount==0,"catalog");
                Check(opt.Style==Magic.OriginId && Magic.Styles.Where(ResourceStore.OwnsStyle).Single()==Magic.OriginId,"default");
                Check(ReleaseInfo.Interpret("{\"tag_name\":\"v2.0.0\",\"prerelease\":false,\"draft\":false}",out visit).Contains("发现正式版") && visit,"greater");
                Check(!ReleaseInfo.Interpret("{\"tag_name\":\"v2.0.0\",\"prerelease\":true,\"draft\":false}",out visit).Contains("发现正式版") && !visit,"pre");
                Check(ReleaseInfo.Interpret("{\"tag_name\":\"1.0.0\",\"prerelease\":false,\"draft\":false}",out visit).Contains("未发现"),"current");
                Console.WriteLine("PASS Origin only, offline catalog and release version rules");
                using(var c=new Controller(opt)){
                    c.Start(false,true);c.ShowSettings();
                    for(int i=0;i<5;i++)Frames();
                    Check(c.Menu.IsVisible && c.Wand.IsVisible,"startup");
                    c.Action("editkey.1");
                    for(int i=0;i<3;i++)Frames();
                    Check(c.Menu.BusyEditor && c.Menu.OwnedWindows.OfType<ShortcutEditor>().Any(),"editor open");
                    var edit=c.Menu.OwnedWindows.OfType<ShortcutEditor>().First();
                    edit.Pick(0x700+65);
                    Snap("editkey",((Viewbox)edit.Content).Child as FrameworkElement,409,277);
                    edit.Close();Check(!c.Menu.BusyEditor,"editor close");
                    c.Menu.Dismiss();
                    Console.WriteLine("PASS startup without models, palette, shortcut dialog and cancellation");
                    Check(Math.Abs(opt.Entrance-.8)<.001,"default time");
                    c.Action("time.more");Check(opt.Motion=="custom" && opt.MotionTenths==9,"time button");
                    c.Action("motion.off");c.Fx.Cast(c.Wand,opt,false);Check(!c.Fx.Playing,"off");
                    Check(c.Remap(2,opt.Shortcuts[0])!=null && c.Remap(2,'A')!=null,"invalid keys");
                    Check(c.Remap(2,0x700+75)==null && c.Remap(3,0)==null,"key set");
                    var again=Options.Load();
                    Check(again.Shortcuts.SequenceEqual(opt.Shortcuts) && again.Motion=="off" && again.MotionTenths==9,"load");
                    c.Action("resetkeys");Check(opt.Shortcuts.SequenceEqual(Hotkeys.Defaults()),"reset");
                    c.Action("motion.normal");
                    Console.WriteLine("PASS animation preferences, hotkey validity, collision, replacement, disable, reload, reset");
                    var face=c.Menu.Face;
                    for(int i=1;i<=7;i++)if(i!=6)face.Keys.Add(i);
                    foreach(var theme in new[]{"light","dark"}){
                        c.Action("view."+theme);
                        foreach(var page in new[]{"","look","faces","help","about","src","writing","cartoon","meadow"}){
                            face.Reset();face.Page=page;
                            if(page=="cartoon" || page=="meadow"){face.Page="look";face.Cartoon=page=="cartoon";face.Meadow=page=="meadow";}
                            File.WriteAllBytes("proof/"+theme+"-"+(page==""?"main":page)+".png",
                                Preview.Paint(766,590,1,d=>face.Paint(d,766,590,1)));
                            Check(!face.Target("resources").IsEmpty,"resources");
                        }
                        var studio=new Studio(opt);
                        for(int i=0;i<3;i++){
                            studio.ProofPage(i);Snap(theme+"-tools"+i,studio.Proof,528,672);
                        }
                        studio.Close();
                        var dl=new Downloads();dl.Build();
                        Snap(theme+"-download",dl.Proof,588,662);
                        dl.ProofArt();Snap(theme+"-art",dl.Proof,588,662);
                        dl.ProofRequest("nyx");Snap(theme+"-offer",dl.Proof,588,662);
                        dl.Close();
                    }
                    face.Keys.Clear();
                    Console.WriteLine("PASS light and dark palettes, studio, catalog, request confirmation");
                    Time(c,3);Time(c,8);Time(c,15);
                }
                return 0;
            }catch(Exception e){Console.WriteLine("FAIL "+e);return 1;}
        }
    }
}
