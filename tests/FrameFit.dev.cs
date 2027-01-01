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
 internal static class FrameFit{
 [STAThread] static int Main(){return InPlaceProof.RunFrameFit();}
 }
 internal static partial class InPlaceProof {
   internal static int RunFrameFit(){
    using(log=new StreamWriter("checks.txt",false,System.Text.Encoding.UTF8){AutoFlush=true}){
    try{
     if(!File.Exists("fixture.test")||!Package.Preview||!Locations.Same(Environment.CurrentDirectory,SetupFlow.Root))throw new Exception("need fixture");
     var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
     SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
     var opt=new Options{Motion="off",GuideSeen=true,HolidayMusic=false,StudioDetached=true};
     using(ui=new Controller(opt)){
      ui.Dock.Sample=delegate{return new System.Drawing.Point(-99000,-99000);};Host.KeySample=delegate{return false;};
      ui.Start(false,false);ui.ShowSettings();Wait(200);
      Host.Face.Dispatch("learn");Wait(260);
      var tools=ui.Room;Check(tools!=null && tools.IsVisible,"tools visible");
      var originalTool=tools.Bounds;
      double factor=Win.GetDpiForWindow(tools.Hwnd)/96.0;
      Action<string,int,int> testSize=delegate(string label,int w,int h){
          var work=System.Windows.Forms.Screen.FromRectangle(originalTool).WorkingArea;
          var box=new System.Drawing.Rectangle(work.Left+24,work.Top+24,Math.Min(work.Width-48,(int)(w*factor)),Math.Min(work.Height-48,(int)(h*factor)));
          tools.Locate(box,false);Wait(280);tools.UpdateLayout();
          var extent=tools.Proof.TransformToAncestor(tools).TransformBounds(new Rect(0,0,tools.Proof.ActualWidth,tools.Proof.ActualHeight));
          log.WriteLine("FRAME "+label+" client "+tools.ActualWidth+"x"+tools.ActualHeight+" body "+extent);
          Check(Math.Abs(extent.Left)<1.2 && Math.Abs(extent.Top)<1.2 && Math.Abs(extent.Right-tools.ActualWidth)<1.2 && Math.Abs(extent.Bottom-tools.ActualHeight)<1.2,label+" all edges flush");
          var max=Tree<Button>(tools).First(x=>Convert.ToString(x.ToolTip)=="最大化或还原");
          var at=max.TranslatePoint(new Point(max.ActualWidth*.5,max.ActualHeight*.5),tools);
          Check(at.X>tools.ActualWidth-102 && at.Y<60,label+" controls follow right edge");
          var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(tools.ActualWidth),(int)Math.Ceiling(tools.ActualHeight),96,96,System.Windows.Media.PixelFormats.Pbgra32);
          bmp.Render(tools);
          var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
          using(var fs=File.Create(label+".png"))png.Save(fs);
      };
      testSize("landscape",936,548);testSize("portrait",487,823);
      testSize("minimum",440,490);
      Press("语速",tools);Wait(120);Check(tools.HasDialog,"speed sheet opens in narrow window");
      Shot("dialog",tools);tools.EscapeStudio();Wait(120);
      testSize("normal",528,672);
      Call("Compact",true);Wait(180);Shot("mini",tools);Check(tools.ActualHeight<60,"mini strip compact");
      Call("Compact",false);Wait(180);
      Check(tools.ActualHeight>400,"restore from mini");
      tools.ToggleFrame(false);Wait(200);Shot("max",tools);
      var frame=tools.Proof.TransformToAncestor(tools).TransformBounds(new Rect(0,0,tools.Proof.ActualWidth,tools.Proof.ActualHeight));
      Check(Math.Abs(frame.Width-tools.ActualWidth)<1.2&&Math.Abs(frame.Height-tools.ActualHeight)<1.2,"maximized fills window");tools.ToggleFrame(false);Wait(180);
      Press("影视字幕",tools);testSize("film",1040,595);
      Press("通话翻译",tools);testSize("call",924,607);
      Press("点词跟读",tools);ui.Action("view.dark");Wait(220);testSize("dark",970,622);
      Press("嵌回",tools);Wait(160);Check(Host.Hosting&&tools.Inline,"embedded");Shot("embedded");
      Press("语速");Wait(130);Check(tools.HasDialog,"embedded dialog");Shot("embedded-dialog");tools.EscapeStudio();Wait(100);
      Press("浮窗");Wait(160);Check(!tools.Inline&&tools.IsVisible,"detach again");testSize("detached",880,550);
      

      tools.Close();Wait(80);
     }
     log.WriteLine("PASS total "+total);return 0;
    }catch(Exception e){log.WriteLine(e);return 1;}
    }
   }
 }
}
