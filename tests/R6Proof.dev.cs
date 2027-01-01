// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Threading;
using System.Collections.Generic;
using System.Reflection;
namespace YiShi {
 internal static class R6Proof{
 [STAThread] static int Main(){return InPlaceProof.RunR6();}
 }
 internal static partial class InPlaceProof {
   internal static int RunR6(){
    using(log=new StreamWriter("checks.txt",false,System.Text.Encoding.UTF8){AutoFlush=true}){
    try{
     if(!File.Exists("fixture.test")||!Package.Preview||!Locations.Same(Environment.CurrentDirectory,SetupFlow.Root))throw new Exception("need fixture");
     var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
     SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
     var speakers=new List<AudioPort>{new AudioPort("CABLE Input","line","VB-Audio Virtual Cable"),new AudioPort("Speakers","real"),new AudioPort("Headphones","bt")};
     Check(CoreSound.LocalPort(speakers,"","line","real").Id=="real","skip virtual default");
     Check(CoreSound.LocalPort(speakers,"","bt","real").Id=="bt","honor physical default");
     Check(CoreSound.LocalPort(speakers,"bt","real","real").Id=="bt","honor chosen output");
     Check(CoreSound.LocalPort(speakers,"","line","line")==null,"ambiguous output requires choice");
     speakers.RemoveAt(2);Check(CoreSound.LocalPort(speakers,"","line","line").Id=="real","only physical output");
     speakers.RemoveAt(1);Check(CoreSound.LocalPort(speakers,"","line","line")==null,"do not send to cable");
     var actual=CoreSound.Speaker("");Check(!CoreSound.VirtualOutput(actual),"resolved physical device without playback");
     CoreSound.PlaySequence(actual.Id,new byte[19200],48000,CancellationToken.None,null,null,2);
     Check(true,"local audio endpoint accepted 100ms digital silence");
     string path=Path.GetFullPath("fixture.mp4");
     foreach(int at in new[]{0,1500}){
       int bytes=0,level=0,unit=0;
       PersonalAudio.Render(path,at,1,CancellationToken.None,(rate,channels,b,next)=>{unit=rate*channels*2;
        while(b!=null){bytes+=b.Length;for(int i=0;i+1<b.Length;i+=2)level=Math.Max(level,Math.Abs((int)BitConverter.ToInt16(b,i)));b=next();}
       });
       Check(level>200&&unit>0&&Math.Abs(bytes-(6000-at)*unit/1000)<unit/3,"sound data at "+at+"ms "+bytes+" bytes, peak "+level);
     }
     var opt=new Options{Motion="off",GuideSeen=true,HolidayMusic=false,StudioDetached=true};
     bool restoredResult=false;
     using(ui=new Controller(opt)){
      ui.Dock.Sample=delegate{return new System.Drawing.Point(-99000,-99000);};Host.KeySample=delegate{return false;};
      ui.Start(false,false);
      var pt=Win.Center(ui.Wand.Bounds);
      Action right=delegate{ui.Wand.Pointer(0x204,pt,false);ui.Wand.Pointer(0x205,pt,false);};
      right();Wait(250);
      Check(Host.IsVisible,"right click opened");
      var cover=new Window{Width=200,Height=120,ShowInTaskbar=false,Title="YiShi fixture"};
      cover.Show();cover.Activate();Wait(110);
      bool hadFocus=cover.IsActive;
      var beforeFocus=Win.GetForegroundWindow();
      log.WriteLine("FOCUS native fixture before="+(beforeFocus==new System.Windows.Interop.WindowInteropHelper(cover).Handle)+" no foreground before="+(beforeFocus==IntPtr.Zero));
      right();Wait(230);
      restoredResult=Host.IsVisible&&(!hadFocus||Host.Owns(Win.GetForegroundWindow()));
      log.WriteLine("FOCUS no foreground after="+(Win.GetForegroundWindow()==IntPtr.Zero));
      log.WriteLine("FOCUS fixture="+hadFocus+" main="+Host.IsActive+" foreground="+Host.Owns(Win.GetForegroundWindow()));
      cover.Close();
      for(int j=0;j<10;j++)right();Wait();Check(Host.IsVisible,"repeat right click keeps window");
      Check(Host.ShowInTaskbar&&Host.IsVisible,"main taskbar");
      bool done=false;IntPtr hit;
      var pointer=new IntPtr((Host.Bounds.Right-1)&65535 | ((Host.Bounds.Bottom-1)<<16));
      Check(Host.TestFrame(Win.NCHITTEST,pointer,ref done,out hit)&&hit.ToInt32()==17,"resize edge");
      Check(Host.Face.Target("minimize").X<Host.Face.Target("maximize").X && Host.Face.Target("maximize").X<Host.Face.Target("close").X&&Host.Face.Target("fullFrame").IsEmpty,"window order in palette");
      Shot("main");Host.ToggleFrame(false);Wait(180);Shot("screen-large");
      Check(Host.Face.Target("close").Right>Host.ActualWidth-65,"wide screen commands");Host.ToggleFrame(false);Wait();
      Host.Face.Dispatch("resources");Wait(350);Shot("resources");
      Check(Tree<TextBlock>(Host).Any(x=>x.Text.Contains("影视增强识别")),"optional model tile");
      var initial=Host.Bounds;var maxButton=Tree<Button>(Host).First(x=>Convert.ToString(x.ToolTip)=="最大化或还原");
      var all=Tree<Button>(Host).ToList();
      var minButton=all.First(x=>Convert.ToString(x.ToolTip)=="最小化");
      Check(!all.Any(x=>Convert.ToString(x.ToolTip)=="全屏 · F11")&&minButton.TranslatePoint(new Point(),Host).X<maxButton.TranslatePoint(new Point(),Host).X,"three window controls");
      right();Wait();Check(Host.Hosting && Host.Face.Pane=="resources","right keeps existing page");
      var corner=maxButton.TranslatePoint(new Point(16,16),Host);
      Check(corner.X>Host.ActualWidth*.83&&corner.Y<65,"controls top right "+corner);
      maxButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,maxButton));Wait();
      Check(Host.Bounds.Width>=initial.Width && Host.Hosting,"maximize keeps page");
      Shot("wide");Check(maxButton.TranslatePoint(new Point(16,16),Host).X>Host.ActualWidth-110,"wide title pinned");
      Host.ToggleFrame(false);Wait();Check(Host.Bounds==initial,"restore size");
      Nav("general");Wait(180);Shot("general");
      Check(Host.Face.Target("help").IsEmpty&&Host.Face.Target("feedback").IsEmpty&&Host.Face.Target("about").IsEmpty,"single settings navigation entry");
      Action<string> tab=delegate(string id){
          var nav=Tree<Button>(Host).First(b=>Convert.ToString(b.Tag)=="settings."+id);
          nav.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,nav));Wait(125);
          Check(ui.desk.Section==id&&Host.Face.Pane=="general","setting section "+id);
      };
      Check(Tree<Button>(Host).Count(b=>Convert.ToString(b.Tag).StartsWith("settings."))==4,"four sections");
      tab("feedback");Shot("feedback");
      var field=Tree<TextBox>(Host).First(x=>!x.IsReadOnly);
      field.Text="test draft";
      tab("about");Shot("about");
      Check(Tree<TextBlock>(Host).Any(t=>t.Text.Contains("GPL-3.0-only")),"license shown");
      Host.Face.Checking=true;Host.Face.UpdateStatus="fixture";ui.desk.RefreshAbout();
      Check(Tree<TextBlock>(Host).Any(t=>t.Text=="fixture"),"status updates inline");
      Host.Face.Checking=false;Host.Face.UpdateStatus="这里检查软件版本。下载模型和外观请打开「资源管理」。";
      tab("feedback");Check(Tree<TextBox>(Host).Any(x=>x.Text=="test draft"),"feedback draft retained");
      tab("general");
      Host.Face.Dispatch("jump.about");Wait(150);Check(ui.desk.Section=="about","about search");
      Nav("guide");Wait(150);
      Check(Host.Touring&&!Host.Hosting,"guide opens from about");Host.TourDone(false);Wait(100);
      Host.Face.Dispatch("jump.feedback");Wait(150);Check(ui.desk.Section=="feedback","feedback search");
      foreach(var language in YiShi.Language.All){
          I18n.Start(language.Code);
          ui.GoDesk("general");Host.UpdateLayout();
          Check(Tree<Button>(Host).Count(b=>Convert.ToString(b.Tag).StartsWith("settings.")&&b.IsVisible&&b.ActualWidth>0)==4,"settings "+language.Code);
      }
      I18n.Start("zh");ui.GoDesk("general");Wait(140);
      tab("general");
      var keyTab=Tree<Button>(Host).First(b=>Convert.ToString(b.Content)=="快捷键" || Tree<TextBlock>(b).Any(t=>t.Text=="快捷键"));
      keyTab.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,keyTab));Wait(180);
      Check(Host.Face.Pane=="general"&&Tree<Button>(Host).Count(b=>Convert.ToString(b.Tag).StartsWith("editkey."))==9,"nine shortcuts inside general");Shot("keys");
      var kc=Tree<Button>(Host).First(b=>Convert.ToString(b.Tag)=="editkey.8");
      kc.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,kc));Wait(180);
      var editor=Application.Current.Windows.OfType<ShortcutEditor>().Single();Check(editor.IsVisible,"editor opens");editor.Close();Wait(180);
      Host.Face.Dispatch("jump.help");Wait(160);
      Check(Host.Face.Pane=="general" && Tree<Button>(Host).Any(b=>Convert.ToString(b.Tag)=="editkey.8"),"shortcut search route");
      Host.Face.Dispatch("general");Wait(180);
      var theme=Tree<ComboBox>(Host).First(x=>x.Items.Count==3);
      theme.SelectedIndex=1;Wait(220);Check(opt.ToolsTheme=="dark","theme in general");Shot("dark");tab("about");Shot("dark-about");tab("feedback");Shot("dark-feedback");tab("general");
      ui.Action("view.light");Wait();
      Host.Face.Dispatch("learn");Wait(200);
      var tools=ui.Room;
      Check(tools!=null&&tools.ShowInTaskbar&&tools.IsVisible&&Host.IsVisible,"detached tool independent");
      Shot("tools",tools);
      var btn=Tree<Button>(tools).First(x=>Convert.ToString(x.ToolTip)=="最大化或还原");
      btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,btn));Wait();
      Check(tools.FullFrame&&!Host.FullFrame,"tool maximizes independently");
      tools.ToggleFrame(false);Wait();
      var previous=tools.Bounds;
      var reduced=new System.Drawing.Rectangle(previous.X,previous.Y,Math.Max(440,previous.Width-48),Math.Max(490,previous.Height-65));
      tools.Locate(reduced,false);Wait();tools.RememberFrame();Wait();
      Check(Options.Load().ToolFrame.Width==tools.Bounds.Width,"size persisted to isolated profile");
      var state=tools.Bounds;ui.Action("hide");Wait(350);
      Check(ui.Room==tools && tools.IsVisible && tools.Bounds==state && Host.IsVisible,"fold ball only");
      Host.MinimizeFrame();Wait();Check(tools.IsVisible&&tools.WindowState!=WindowState.Minimized,"independent minimize");
      right();Wait();Check(Host.WindowState!=WindowState.Minimized,"right click restores");ui.Action("hide");Wait();tools.Close();Wait();
      Host.Face.Dispatch("film");Wait();tools=ui.Room;
      Check(tools!=null&&tools.Bounds==state,"tool placement restored");
      string track=Path.GetFullPath("different.srt");
      File.WriteAllText(track,"1\r\n00:00:00,000 --> 00:00:04,100\r\nHow are you?\r\n你好吗？\r\n");
      DispatchDrop(new DropMedia{Track=track});
      Check(tools.WaitingTrack==track,"caption held before movie");
      Shot("subtitle-first",tools);
      File.WriteAllText("fixture.srt","1\r\n00:00:00,000 --> 00:00:04,100\r\nOther captions\r\n");
      DispatchDrop(new DropMedia{File=path});Wait(400);
      Check(tools.WaitingTrack==null&&Tree<TextBlock>(tools).Any(x=>x.Text.Contains("different.srt")),"queued track overrides same stem");
      Shot("paired",tools);
      var deck=new FilmDeck(path,opt,()=>{},(s,b)=>{});
      using(deck){
       var v=new Window{Background=System.Windows.Media.Brushes.White,Content=new Border{Background=System.Windows.Media.Brushes.White,Padding=new Thickness(8),Child=deck.Inline()},Width=532,Height=610,ShowInTaskbar=false};
       v.Show();Wait(1000);deck.Reset(true,null);deck.Progress(3000);Wait(80);
       Shot("progress",v);
       var progress=Tree<ProgressBar>(v).First();
       Check(progress.IsVisible&&progress.Value>46&&progress.Value<54,"pretranslation progress "+progress.Value);
       deck.Finish(false);Wait();Check(progress.Value==100,"progress complete");v.Close();
      }
      Host.Face.Dispatch("quick");Wait(120);Shot("quick");Host.ToggleFrame(false);Wait(200);Shot("quick-wide");
      Check(Tree<TextBox>(Host).Any(x=>x.ActualWidth>Host.ActualWidth*.55 && x.ActualHeight>100),"editor grows");
      Host.ToggleFrame(false);Wait();Check(ui.Room==tools&&tools.IsVisible,"quick panel leaves floating tool alone");
      ui.ToTray();Wait(250);Check(ui.InTray&&!Host.IsVisible&&!ui.Wand.IsVisible,"tray no capture or hidden microphone");
      ui.RestoreTray();Wait(180);Check(!ui.InTray&&Host.IsVisible,"tray restore");
     }
     log.WriteLine("CHECKS before foreground assertion "+total);Check(restoredResult,"return from test window");log.WriteLine("PASS total "+total);return 0;
    }catch(Exception e){log.WriteLine(e);return 1;}
    }
   }
 }
}