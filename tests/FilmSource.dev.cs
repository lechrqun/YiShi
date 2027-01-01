// SPDX-License-Identifier: GPL-3.0-only
// Render only our own generated controls. No desktop or microphone access.
using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Linq;
namespace YiShi {
    internal static partial class InPlaceProof {
        static void ImageFile(string name,Visual v,int width,int height,double density=1){
            var bmp=new RenderTargetBitmap((int)(width*density),(int)(height*density),96*density,96*density,PixelFormats.Pbgra32);
            bmp.Render(v);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
            using(var file=File.Create(name+".png"))enc.Save(file);
        }
        static void Art(string name){
            Wait(140);var root=(FrameworkElement)Host.Content;root.UpdateLayout();
            ImageFile(name,root,(int)Math.Ceiling(root.ActualWidth),(int)Math.Ceiling(root.ActualHeight),3);
        }
        internal static void Film(){
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            log=new StreamWriter("checks.txt",false,System.Text.Encoding.UTF8){AutoFlush=true};
            try{
                foreach(int n in new[]{16,32,64,128,256,512,1024}){
                    var visual=new DrawingVisual();
                    using(var d=visual.RenderOpen())Emblem.Draw(d,n/2.0,n/2.0,n);
                    ImageFile("mark"+n,visual,n,n);
                }
                var orb=new Orb{Width=66,Height=66,Hover=0,Reveal=1,Active=true};
                orb.Measure(new Size(66,66));orb.Arrange(new Rect(0,0,66,66));orb.UpdateLayout();
                ImageFile("orb",orb,66,66,8);
                var opt=new Options{Motion="off",HolidayMusic=false,GuideSeen=true,StudyFrom="zh",StudyTo="en"};
                using(ui=new Controller(opt)){
                    ui.Dock.Sample=delegate{return new System.Drawing.Point(-99000,-99000);};
                    Host.KeySample=delegate{return false;};ui.Start(false,false);Wait();
                    ui.GoDesk("quick");Art("quick");
                    Press("中文角色");Art("voice");Press("晴晴");Art("voice-other");
                    Nav("screen");Art("screen");Nav("film");Art("subtitles");
                    Press("本地预译");Art("local");Nav("call");Art("call");Nav("learn");Art("learn");
                    Press("情景对话");Art("scene");
                    Nav("help");Art("keys");Nav("resources");Art("resource");
                    ui.Action("view.dark");Nav("learn");Art("learn-dark");Press("情景对话");Art("scene-dark");
                    Nav("quick");Art("quick-dark");
                    Nav("screen");Art("screen-dark");Nav("film");Art("subtitles-dark");
                }
                log.WriteLine("PASS explicit UI only");
            }catch(Exception e){log.WriteLine(e);throw;}finally{log.Dispose();}
        }
    }
    internal static class FilmSource {
        [STAThread]static int Main(){
            if(!Package.Preview||!File.Exists("film-test.tag"))return 4;
            try{InPlaceProof.Film();return 0;}catch{return 2;}
        }
    }
}
