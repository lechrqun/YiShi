// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Runtime.InteropServices;
using System.Threading;
namespace YiShi {
    internal static class CompletionProof{
        internal static void Shot(SetupComplete f,string name,double scale=1){
            var root=(FrameworkElement)f.Content;
            var size=new Size(f.Width,f.Height);
            root.Measure(size);root.Arrange(new Rect(0,0,size.Width,size.Height));root.UpdateLayout();
            var bmp=new RenderTargetBitmap((int)Math.Ceiling(f.Width*scale),(int)Math.Ceiling(f.Height*scale),96*scale,96*scale,PixelFormats.Pbgra32);
            var page=new DrawingVisual();
            using(var context=page.RenderOpen()){
                context.DrawRectangle(Ink.B("EBF0F6"),null,new Rect(0,0,f.Width,f.Height));

            }
            bmp.Render(page);bmp.Render(root);
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using(var file=File.Create(name+".png"))enc.Save(file);
        }
        internal static void Examples(){
            string app=SetupFlow.DefaultApp,data=SetupFlow.DefaultData;
            foreach(string mode in new[]{"new","update","backup","warning","repair","empty"}){
                bool backup=mode=="backup",warn=mode=="warning",empty=mode=="empty";
                var view=new SetupComplete(app,empty?Path.Combine(SetupFlow.Root,@"未下载\1.0.0"):data,empty?0:mode=="new"?9:40,
                    mode=="update"||backup,mode=="repair",!backup,backup?Path.Combine(SetupFlow.Root,new string('A',50)+"备份"):null,mode=="new",
                    warn?"未能创建桌面快捷方式，可在一式的设置中补建。\n未能设置开机自启，可在一式的设置中重试。":"");
                Shot(view,mode);if(mode=="new")Shot(view,"retina",2);view.Close();
            }
        }
        [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint thread);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr h,int item,System.Text.StringBuilder text,int len,out int used);
        static void Require(bool flag,string what){
            if(!flag)throw new Exception(what);File.AppendAllText("window.txt","PASS "+what+Environment.NewLine);
        }
        static void CheckWindows(){
            var name=new System.Text.StringBuilder(240);int length;
            if(!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,name,480,out length)||
               !name.ToString().StartsWith("YishiProof_"))throw new InvalidOperationException("Run on an isolated desktop only");
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            StudioUI.Configure("light");
            ExistingTrial.TestCandidates=new string[0];
            SetupFlow.FixtureBase=Path.Combine(SetupFlow.Root,"sample");
            int launched=0;
            SetupComplete.TestOpen=delegate(string path){if(path!=SetupFlow.DefaultApp)throw new Exception("target");launched++;};
            for(int i=0;i<3;i++){
                var old=new SetupWindow(0);old.DryRun();app.MainWindow=old;old.Show();
                var view=new SetupComplete(SetupFlow.DefaultApp,SetupFlow.DefaultData,20,i==1,i==2,true,null,false,"");
                view.Present(old);InPlaceProof.Pause();
                Require(app.MainWindow==view && view.IsVisible && !old.IsVisible && !view.Topmost,"独立完成窗口替换向导 "+i);
                Require(view.open.IsDefault && view.IsHitTestVisible && view.open.ActualWidth>120 && view.later.ActualWidth>80,"按钮可点击 "+i);
                if(i==0){
                    SetupComplete.TestOpen=delegate{throw new IOException();};
                    view.open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Require(view.IsVisible && launched==0,"无法启动时可重试");
                    SetupComplete.TestOpen=delegate(string path){if(path!=SetupFlow.DefaultApp)throw new Exception("target");launched++;};
                }
                var button=i==0?view.open:i==1?view.later:view.exit;
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                InPlaceProof.Pause();
                Require(!view.IsVisible && launched==1,"打开、稍后和关闭均只执行所选操作 "+i);
            }
            app.Shutdown();
        }
        [STAThread] static int Main(string[] args){
            try{
                if(args.Length>0){try{CheckWindows();}catch(Exception e){File.AppendAllText("window.txt",e.ToString());return 1;}Console.WriteLine("Window PASS");return 0;}
                new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                StudioUI.Configure("light");Examples();Console.WriteLine("Rendered");return 0;
            }catch(Exception ex){Console.WriteLine(ex);return 1;}
        }
    }
}
