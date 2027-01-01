// SPDX-License-Identifier: GPL-3.0-only
// Interactive proof on a private Win32 desktop. Render WPF trees only.
using System;
using System.IO;
using System.Linq;
using System.Diagnostics;
using System.Reflection;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace YiShi {
    internal static partial class InPlaceProof {
        static TextWriter log;
        static int total;
        static Controller ui;
        static Palette Host{get{return ui.Menu;}}
        static void Check(bool ok,string note){
            if(!ok)throw new Exception(note);total++;log.WriteLine("PASS "+note);
        }
        static void Wait(int ms=45){
            var sw=Stopwatch.StartNew();
            do{
                var frame=new DispatcherFrame();
                Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,new Action(delegate{frame.Continue=false;}));
                Dispatcher.PushFrame(frame);Thread.Sleep(4);
            }while(sw.ElapsedMilliseconds<ms);
        }
        static void Shot(string name,Window window=null){
            var root=(FrameworkElement)(window??Host).Content; root.UpdateLayout();
            var bmp=new RenderTargetBitmap((int)Math.Ceiling(root.ActualWidth),(int)Math.Ceiling(root.ActualHeight),96,96,PixelFormats.Pbgra32);
            bmp.Render(root);
            var codec=new PngBitmapEncoder();codec.Frames.Add(BitmapFrame.Create(bmp));
            using(var s=File.Create(name+".png"))codec.Save(s);
        }
        static IEnumerable<T> Tree<T>(DependencyObject v) where T:DependencyObject{
            if(v is T)yield return (T)v;
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(v);i++)
                foreach(var child in Tree<T>(VisualTreeHelper.GetChild(v,i)))yield return child;
        }
        static string Caption(Button b){
            var s=AutomationProperties.GetName(b);
            if(s!="")return s;
            if(b.Content is string)return (string)b.Content;
            return String.Join(" ",Tree<TextBlock>(b).Select(t=>t.Text));
        }
        static Button Find(string label,Window win=null){
            Wait(19); var list=Tree<Button>((win??Host)).Where(b=>b.IsVisible && b.IsHitTestVisible && b.IsEnabled).ToList();
            var item=list.FirstOrDefault(b=>Caption(b).StartsWith(label,StringComparison.Ordinal));
            if(item==null)throw new Exception(label+" missing, visible: "+String.Join("|",list.Select(Caption)));
            return item;
        }
        static void Press(string label,Window win=null){
            var b=Find(label,win);
            var root=(FrameworkElement)(win??Host).Content;
            b.BringIntoView(); Wait(38);
            var p=b.TranslatePoint(new Point(b.ActualWidth*.5,b.ActualHeight*.5),root);
            var hit=VisualTreeHelper.HitTest(root,p);
            Check(hit!=null && (hit.VisualHit==b || b.IsAncestorOf(hit.VisualHit)),"hit "+label+" "+p);
            b.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,b));Wait();
        }
        static void Nav(string tag){
            if(tag=="help"||tag=="about"||tag=="feedback"||tag=="guide"){
                if(tag!="guide"&&Host.Face.Pane!="general")Nav("general");
                string name=tag=="guide"?"about.guide":"settings."+tag;
                var button=Tree<Button>(Host).First(b=>Convert.ToString(b.Tag)==name);
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,button));Wait(90);
                Check(tag=="guide"?Host.Touring:ui.desk.Section==tag,"settings "+tag);
                return;
            }
            Wait(); var f=Host.Face; var r=f.Target(tag);
            if(r.IsEmpty)throw new Exception(tag+" missing from "+f.Page+" / "+f.Pane);
            var p=new Point(r.Left+r.Width*.5,r.Top+r.Height*.5);
            var hit=VisualTreeHelper.HitTest((Visual)Host.Content,p);
            Check(f.Hit(p)==tag && hit!=null && (hit.VisualHit==f || f.IsAncestorOf(hit.VisualHit)),"nav "+tag);
            f.Press(p,false); f.Press(p,true);Wait(75);
        }
        static void KeyPress(Key key){
            var args=new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(Host),0,key);
            args.RoutedEvent=Keyboard.PreviewKeyDownEvent;Host.RaiseEvent(args);
            if(!args.Handled){args.RoutedEvent=Keyboard.KeyDownEvent;Host.RaiseEvent(args);}
            Check(args.Handled,"key "+key);Wait();
        }
        static void Call(string method,params object[] args){
            typeof(Studio).GetMethod(method,BindingFlags.Instance|BindingFlags.NonPublic).Invoke(ui.Room,args);Wait();
        }
        static void Run(){
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            var opt=new Options{Motion="off",HolidayMusic=false};
            using(ui=new Controller(opt)){
                ui.Dock.Sample=delegate{return new System.Drawing.Point(-99000,-99000);};
                Host.KeySample=delegate{return false;};
                ui.Start(false,false);Wait();
                Check(!opt.GuideSeen && ui.Dock.Sleeping && !opt.StudioDetached,"first start, dock, inline");
                ui.StartGuide();Wait(110);
                Check(Host.Touring && Host.IsVisible && !ui.Dock.Sleeping,"opened guide");
                Shot("01-guide");Press("下一步");KeyPress(Key.Right);KeyPress(Key.Left);Press("下一步");Press("演示");
                Shot("02-demo");Check(Find("演示").Content.ToString().Contains("你好"),"demo translation");
                Press("下一步");Shot("03-tools");Press("下一步");Press("下一步");Shot("04-end");Press("开始使用");
                Check(Options.Load().GuideSeen && Host.IsVisible && ui.desk!=null && Host.Face.Pane=="quick","tour persisted, usable quick translation");
                DeskProof(opt);Host.Dismiss();Wait();
                ui.ShowSettings();Wait(120);Shot("05-main");Nav("about");Nav("guide");Press("跳过");
                Check(!Host.Touring && !Host.IsVisible,"skip and replay");
                ui.StartGuide();Wait();KeyPress(Key.Escape);Check(!Host.Touring && !Host.IsVisible,"escape and replay");
                ui.ShowSettings();Wait(120);Nav("resources");Shot("06-resources");
                Check(Host.Hosting && Window.GetWindow(Tree<Downloads>(Host).Single())==Host && Tree<Downloads>(Host).Single().IsVisible,"integrated resources");
                Press("共享组件");Shot("07-parts");Press("一键下载共享组件");Shot("07-confirm");Press("取消");Press("外观与动作");Shot("08-looks");Find("一键下载全部外观");
                Press("按语种下载");KeyPress(Key.Escape);Check(!Host.Hosting && Host.IsVisible,"Esc leaves resources only");
                Nav("film");Shot("09-film");
                Check(ui.Room.Inline && Host.Face.Pane=="film" && ui.Room.Showing && !ui.Room.IsVisible,"film inline");
                Press("通话翻译");Shot("10-call");Check(Host.Face.Pane=="call","switch via tab");
                Nav("learn");Shot("11-learn");var room=ui.Room;
                Check(Host.Face.Pane=="learn" && ui.Room==room && !room.IsVisible,"learning integrated");
                Press("语速");Shot("12-rates");Press("0.75×");Check(Options.Load().VoiceSpeed==.75,"slow saved");
                Press("语速");Press("1.25×");Check(Options.Load().VoiceSpeed==1.25,"fast saved");
                Press("语速");KeyPress(Key.Escape);Check(!room.HasDialog && room.Showing,"Esc closes modal");
                Press("情景对话");Shot("20-scene");Press("整段播放");
                Check(Host.Face.Pane=="resources" && !room.Showing,"missing speech opens resources in place");
                KeyPress(Key.Escape);Check(room.Showing && Host.Face.Pane=="learn","resume from missing speech");
                Press("查词跟读");
                Nav("resources");Check(!room.Showing && Host.Face.Pane=="resources","navigate to resources");
                KeyPress(Key.Escape);Check(Host.Face.Pane=="learn" && room.Showing,"return from resources");
                Press("浮窗");Check(Options.Load().StudioDetached && room.IsVisible && !Host.IsVisible,"pop out and save");
                Shot("13-float",room);Press("嵌回",room);
                Check(!Options.Load().StudioDetached && !room.IsVisible && Host.Face.Pane=="learn" && Host.IsVisible,"re-embed and save");
                Nav("film");Call("Compact",true);Check(room.IsVisible && !Host.IsVisible && !opt.StudioDetached,"compact mode");
                Press("展开",room);Check(room.Inline && room.Showing && !room.IsVisible,"restore compact");
                Call("HideForPicker");Check(!Host.IsVisible && !room.IsVisible && ui.Room==room,"hide while choosing subtitle area");
                Call("Compact",false);Check(Host.Face.Pane=="film" && room.Showing,"restore after picker");
                Press("本地预译");Shot("21-file");Press("电脑声音");
                Nav("help");Check(ui.Room==null && Host.Hosting && Host.Face.Pane=="general","return to navigation");Shot("14-keys");
                Tree<Button>(Host).First(b=>Convert.ToString(b.Tag)=="editkey.8").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));Wait();var edit=Application.Current.Windows.OfType<ShortcutEditor>().Single();Shot("15-edit",edit);
                Keycap(edit,"slot.key");Keycap(edit,"vk.71");
                Check(edit.Choice==0x300+71,"preserve Ctrl Alt and switch S to G");
                Keycap(edit,"slot.1");Keycap(edit,"mod.4");Check(edit.Choice==0x600+71,"replace Alt with Shift");
                Keycap(edit,"slot.add");Keycap(edit,"mod.1");Check(edit.Choice==0x700+71,"add Alt with mouse");
                Keycap(edit,"slot.4");Keycap(edit,"mod.4");Check(edit.Choice==0x300+71,"remove Shift with mouse");
                var pick=Tree<Button>(edit).First(b=>b.Height==33);int prev=opt.Shortcuts[7];
                Press(Caption(pick),edit);Press("保存",edit);
                Check(Options.Load().Shortcuts[7]!=prev && opt.Shortcuts[7]!=0 && !Host.BusyEditor,"save recommendation");
                ui.Action("view.dark");Nav("quick");Shot("dark-quick");Nav("general");Shot("dark-general");Nav("feedback");Shot("dark-contact");Nav("resources");Shot("16-dark-resource");Nav("learn");Shot("17-dark-learn");
                Press("语速");Shot("18-dark-modal");KeyPress(Key.Escape);KeyPress(Key.Escape);
                Check(ui.Room==null && Host.IsVisible && !Host.Hosting,"Esc leaves tools");
                Nav("about");Nav("guide");Shot("19-dark-guide");Press("跳过");
                ui.ShowSettings();Wait(90);Nav("film");Host.Dismiss();Wait();
                Check(ui.Room==null && !Host.IsVisible && !Host.Hosting,"dismiss cleans up");
            }
            log.WriteLine("PASS "+total+" assertions");
        }
        [STAThread] static int Main(){
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
            using(log=TextWriter.Synchronized(new StreamWriter("checks.txt",false,System.Text.Encoding.UTF8){AutoFlush=true})){
                try{Run();return 0;}catch(Exception e){log.WriteLine(e);return 1;}
            }
        }
    }
}
