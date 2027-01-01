// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;
using P=System.Drawing.Point;
namespace YiShi {
    internal static partial class InPlaceProof {
        [DllImport("user32.dll")]static extern bool GetWindowDisplayAffinity(IntPtr hwnd,out uint value);
        [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr hwnd,int i);
        [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp);
        [DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr hwnd,uint cmd);
        static bool OwnedAbove(IntPtr dialog){
            int count=0;for(var win=GetWindow(Host.Hwnd,3);win!=IntPtr.Zero && ++count<512;win=GetWindow(win,3))if(win==dialog)return true;
            return false;
        }
        internal static int WindowsAndSetup(){
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
            using(log=TextWriter.Synchronized(new StreamWriter("checks.txt",false,System.Text.Encoding.UTF8){AutoFlush=true})){
                try{
                    var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                    SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                    var opt=new Options{Motion="off",GuideSeen=true,HolidayMusic=false};
                    using(ui=new Controller(opt)){
                        ui.Dock.Sample=delegate{return new P(-99000,-99000);};
                        Host.KeySample=delegate{return false;};
                        ui.Start(false,false);Wait();ui.GoDesk("quick");Wait(200);
                        uint aff=0;
                        Check(GetWindowDisplayAffinity(Host.Hwnd,out aff) && aff==0,"native display affinity NONE on main window");
                        Check((GetWindowLong(Host.Hwnd,-20)&8)==0,"no WS_EX_TOPMOST");
                        var b=Host.Bounds;
                        var work=System.Windows.Forms.Screen.FromRectangle(b).WorkingArea;
                        int dx=b.Left-40>work.Left?-39:39,dy=b.Top-38>work.Top?-36:36;
                        var sample=new P(b.Left+53,b.Top+40);Host.ReadDragPoint=()=>sample;
                        var down=new IntPtr((40<<16)+53);
                        SendMessage(Host.Hwnd,0x201,new IntPtr(1),down);
                        Check(Win.GetCapture()==Host.Hwnd,"drag captured from main header");
                        sample.Offset(dx,dy);SendMessage(Host.Hwnd,0x200,new IntPtr(1),down);SendMessage(Host.Hwnd,0x202,IntPtr.Zero,down);Wait(130);
                        Check(Host.Bounds.Left==b.Left+dx && Host.Bounds.Top==b.Top+dy && Win.GetCapture()!=Host.Hwnd,"drag moves full hosted window and releases");
                        Shot("home");ui.GoDesk("film");Wait(100);Press("本地预译");Shot("media");
                        var dialog=new Window{Title="模拟文件选择框",Owner=Host,WindowStartupLocation=WindowStartupLocation.CenterOwner,Width=320,Height=240,ShowInTaskbar=false};
                        Win.Later(dialog.Dispatcher,500,delegate{
                                log.WriteLine("CHECK owner refresh");
                                Host.Lift();
                                bool correct=OwnedAbove(new WindowInteropHelper(dialog).Handle) && (GetWindowLong(Host.Hwnd,-20)&8)==0;
                                dialog.DialogResult=correct;
                            });
                        Check(dialog.ShowDialog()==true,"owner stays behind modal file window after display refresh");
                        Check(GetWindowDisplayAffinity(Host.Hwnd,out aff) && aff==0,"normal file workflow capture enabled");
                        ui.GoDesk("call");Wait(90);Press("发送译文");Shot("send-options");
                        Press("安装与配置虚拟麦克风");Shot("send-check");Call("HideChoices");
                        ui.GoDesk("general");Wait(130);Shot("settings");
                    }
                    var wizard=new SetupWindow(1);wizard.Show();Wait(150);Shot("installer",wizard);
                    Check(Tree<CheckBox>(wizard).Any(c=>c.IsVisible && c.IsChecked==true && (string)c.Content=="创建桌面快捷方式"),"desktop shortcut default selected");
                    Check(Tree<TextBox>(wizard).Where(c=>c.IsVisible).All(c=>c.AllowDrop),"setup paths allow drop");
                    wizard.Close();log.WriteLine("PASS "+total+" assertions");return 0;
                }catch(Exception ex){log.WriteLine(ex);return 1;}
            }
        }
    }
    internal static class WindowProof {
        [STAThread]static int Main(){return InPlaceProof.WindowsAndSetup();}
    }
}
