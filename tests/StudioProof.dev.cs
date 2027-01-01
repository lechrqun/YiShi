// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Threading;
using Box=System.Drawing.Rectangle;

namespace YiShi {
    internal sealed partial class Studio {
        static IEnumerable<T> Find<T>(DependencyObject node) where T:DependencyObject{
            var t=node as T;
            if(t!=null)yield return t;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(node);i++)
                foreach(var item in Find<T>(VisualTreeHelper.GetChild(node,i)))yield return item;
        }
        static void Click(DependencyObject host,string title){
            var b=Find<Button>(host).First(x=>System.Windows.Automation.AutomationProperties.GetName(x)==title);
            if(!b.IsEnabled)throw new Exception("Disabled "+title);
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        static void SpinUntil(Func<bool> ready){
            var sw=System.Diagnostics.Stopwatch.StartNew();
            while(!ready() && sw.ElapsedMilliseconds<16000){
                var frame=new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{frame.Continue=false;}));
                Dispatcher.PushFrame(frame);Thread.Sleep(9);
            }
            if(!ready())throw new Exception("Timed out waiting for sample");
        }
        internal void CheckRouting(){
            if(tab!=1 || Live || Recording)throw new Exception("Bad routing test state");
            int old=voicePort;
            voicePort=1;tab=2;
            if(voicePort!=0)throw new Exception("Practice must not inherit a call endpoint");
            tab=0;if(voicePort!=0)throw new Exception("Film must not use the call output");
            tab=1;if(voicePort!=1)throw new Exception("Call device lost");
            voicePort=old;
            var saved=visible[1];
            small=true;DrawPage();StudioProof.Save("mini-call",Proof,308,48);
            if(!miniRead.IsEnabled || !miniRead.ToolTip.ToString().Contains(saved.translated))throw new Exception("Mini read target");
            visible[1]=null;UpdateMini();
            if(miniRead.IsEnabled)throw new Exception("Must not play the remote party");
            visible[1]=saved;small=false;DrawPage();
            Console.WriteLine("PASS independent playback routes and manual compact call control");
        }
        internal void ProofDialogs(){
            // Isolated object with no persistence callback, no active device.
            if(SaveOptions!=null || Recording || Live)throw new Exception("Expected isolated test");
            HideChoices();
            AudioGuide();StudioProof.Save("route",Proof,W,H);HideChoices();
            Say("こんにちは。","ja");
            StudioProof.Save("license",Proof,W,H);
            if(modal.Visibility!=Visibility.Visible || playing!=null || !Find<TextBox>(modal).Single().Text.Contains("(m)"))throw new Exception("Missing terms");
            var license=Find<TextBox>(modal).Single();
            license.ScrollToEnd();StudioProof.Layout(Proof,W,H);
            if(license.VerticalOffset<50)throw new Exception("License text must scroll");
            Click(modal,"暂不启用");
            if(playing!=null || !String.IsNullOrEmpty(opt.VoiceAgreement))throw new Exception("Decline changed user state");
            Say("こんにちは。","ja");StudioProof.Layout(Proof,W,H);Click(modal,"同意许可并启用");
            if(playing!=null || opt.VoiceAgreement!=Wave.Policy)throw new Exception("Consent must not speak");
            ModelTerms(null,null);StudioProof.Layout(Proof,W,H);Click(modal,"停用额外语音");
            if(opt.VoiceAgreement!="" || playing!=null)throw new Exception("Revoke");
            ProofNotice(1);var first=visible[1];
            Correct(first);StudioProof.Save("proofread",Proof,W,H);
            var edits=Find<TextBox>(modal).ToArray();
            edits[0].Text="我们明天见。";
            Click(modal,"重新翻译");
            SpinUntil(()=>edits[1].Text!=first.translated);
            if(String.IsNullOrWhiteSpace(edits[1].Text))throw new Exception("No retranslation");
            edits[1].Text="See you tomorrow at the station.";
            var next=new SpokenLine{Side=1,From="zh",To="en",heard="好。",translated="All right."};
            visible[1]=latest=next;UpdateTile(1);recent.Add(next);
            Click(modal,"只保存");
            if(visible[1]!=next || latest!=next || recent[1].translated!="See you tomorrow at the station." ||
                recent[1].heard!="我们明天见。" || playing!=null || recent[2]!=next)throw new Exception("Stale edit");
            Correct(next);StudioProof.Layout(Proof,W,H);
            Find<TextBox>(modal).Last().Text="Not for playback.";Click(modal,"取消");
            if(playing!=null || next.translated!="All right.")throw new Exception("Cancel wrote draft");
            var partial=new SpokenLine{partial=true,heard="我",translated="I",From="zh",To="en",Side=1};
            visible[1]=partial;UpdateTile(1);Correct(partial);
            if(modal.Visibility==Visibility.Visible || revise[1].IsEnabled || speak[1].IsEnabled)throw new Exception("Provisional playback");
            Console.WriteLine("PASS model terms, decline, isolated consent, no auto playback, revoke, correction, newer utterance, cancel, provisional guards");
        }
        internal void TestWord(SpokenLine line,string s){
            tab=2;LoadStudy(line);DrawPage();Word(s);
            var sw=System.Diagnostics.Stopwatch.StartNew();
            while(card==null && sw.ElapsedMilliseconds<14000){
                var frame=new DispatcherFrame();
                Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(delegate{frame.Continue=false;}));
                Dispatcher.PushFrame(frame);Thread.Sleep(7);
            }
            if(card==null || String.IsNullOrEmpty(card.exampleTo))throw new Exception("No bilingual example");
        }
        internal void ProofNotice(int n){Notice(n==0?"仅在开始后读取选定的声音或字幕区域":"请先取得通话双方同意，再开启麦克风");}
        internal void TestEntry(){showEntry=true;DrawPage();}
        internal void TestMini(){small=true;DrawPage();}
        internal void TestHistory(){History();}
        internal void TestMovie(){tab=0;mode=1;region=new Box(210,604,1440,122);DrawPage();}
    }
    internal static class StudioProof {
        internal static void Layout(FrameworkElement panel,int w,int h){
            panel.Measure(new Size(w,h));panel.Arrange(new Rect(0,0,w,h));panel.UpdateLayout();
        }
        internal static void Save(string filename,FrameworkElement panel,int w,int h){
            panel.Measure(new Size(w,h));panel.Arrange(new Rect(0,0,w,h));panel.UpdateLayout();
            var bmp=new RenderTargetBitmap(Win.Px(w*1.5),Win.Px(h*1.5),144,144,PixelFormats.Pbgra32);
            bmp.Render(panel);
            File.WriteAllBytes("tests/studio-"+filename+".png",Preview.Bytes(bmp));
        }
        [STAThread]static int Main(){
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            var opt=new Options{Source="en",Target="zh",Style=Magic.MoonId};
            var ui=new Studio(opt);
            var menu=new PaletteFace(opt);
            menu.Keys.Add(1);
            Save("menu",menu,PaletteFace.W,PaletteFace.H);
            var actions=new List<string>();
            menu.Command=s=>actions.Add(s);
            foreach(string control in new[]{"film","call","learn"}){
                var r=menu.Target(control);var pt=new Point(r.Left+r.Width/2,r.Top+r.Height/2);
                menu.Press(pt,false);menu.Press(pt,true);
            }
            if(String.Join(",",actions)!="film,call,learn")return 2;
            ui.ProofPage(0);ui.ProofNotice(0);Save("film",ui.Proof,528,672);
            ui.TestMovie();Save("area",ui.Proof,528,672);
            var sample=new SpokenLine{Side=0,heard="Would you mind speaking a little more slowly?",translated="能麻烦你说慢一点吗？",From="en",To="zh"};
            ui.ProofCaption(sample);
            ui.ProofCaption(new SpokenLine{Side=1,heard="好，稍等一下，我把地址发给你。",translated="Sure, one moment. I'll send you the address.",From="zh",To="en"});
            ui.ProofNotice(1);Save("call",ui.Proof,528,672);
            ui.CheckRouting();
            ui.TestHistory();Save("history",ui.Proof,528,672);
            ui.ProofDialogs();
            ui.TestWord(sample,"would you mind");
            Save("learn",ui.Proof,528,672);
            ui.TestWord(new SpokenLine{Side=0,heard="Please read the instructions carefully.",translated="请仔细阅读说明。",From="en",To="zh"},"carefully");
            Save("wordnet",ui.Proof,528,672);
            ui.TestEntry();Save("type",ui.Proof,528,672);
            ui.TestMini();Save("compact",ui.Proof,308,48);
            var screen=new Box(-1920,-20,1920,1080);
            var lower=new Box(-1550,840,1300,200);
            var guard=new EditMap(new[]{lower},new[]{lower},Box.Empty);
            var bounds=Captions.Position(screen,Box.Empty,960,130,0,guard);
            if(lower.IntersectsWith(bounds) || bounds.IsEmpty || !screen.Contains(bounds))return 3;
            var fullMap=new EditMap(new[]{screen},new[]{screen},Box.Empty);
            if(!Captions.Position(screen,Box.Empty,960,130,0,fullMap).IsEmpty)return 4;
            if(ui.Recording || ui.Live)return 5;
            ui.Close();
            Console.WriteLine("PASS three tools, two languages, word lookup, editor-safe captions, no microphone on open");
            return 0;
        }
    }
}
