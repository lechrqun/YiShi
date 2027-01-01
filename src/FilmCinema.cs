// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using Box=System.Drawing.Rectangle;
namespace YiShi {
    internal sealed partial class FilmDeck {
        readonly DispatcherTimer idle=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(2100)};
        readonly DispatcherTimer click=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(260)};
        Box normalBox;
        bool revealed,covered,attached;
        Point? lastPointer;
        double savedMinimumWidth,savedMinimumHeight;
        IntPtr PlayerHandle {get{return new WindowInteropHelper(window).Handle;}}
        void AttachCinema(Window player){
            if(!attached){
                attached=true;
                idle.Tick+=delegate{
                    if(!full||expanded==null){idle.Stop();return;}
                    if(expanded.Held||Mouse.LeftButton==MouseButtonState.Pressed)return;
                    HideControls();
                };
                click.Tick+=delegate{click.Stop();if(window!=null&&!disposed)Toggle();};
            }
            player.PreviewMouseMove+=delegate(object sender,MouseEventArgs e){
                if(!full)return;
                Point point=e.GetPosition(player);
                if(lastPointer.HasValue && (point-lastPointer.Value).Length<2)return;
                lastPointer=point;Reveal();
            };
            player.PreviewMouseDown+=delegate{if(full)Reveal();};
            player.Activated+=delegate{if(full)Cover(true);};
            player.Deactivated+=delegate{click.Stop();if(full){HideControls();Cover(false);}};
            player.SourceInitialized+=delegate{HwndSource.FromHwnd(PlayerHandle).AddHook(ScreenChanged);};
        }
        IntPtr ScreenChanged(IntPtr h,int message,IntPtr w,IntPtr l,ref bool handled){
            if(full && (message==0x007E||message==0x02E0)){
                window.Dispatcher.BeginInvoke(new Action(delegate{
                    if(full && window!=null && PlayerHandle==h)FitMonitor();
                }),DispatcherPriority.Loaded);
            }
            return IntPtr.Zero;
        }
        void PictureClick(int count){
            if(count>=2){click.Stop();Full();return;}
            click.Stop();click.Start();
        }
        void FitMonitor(){
            IntPtr h=PlayerHandle;
            Box screen=Forms.Screen.FromHandle(h).Bounds;
            Win.SetWindowPos(h,IntPtr.Zero,screen.Left,screen.Top,screen.Width,screen.Height,Win.NoAct|Win.NoOwnerZ|Win.NoZ);
        }
        void Cover(bool active){
            if(covered==active)return;
            covered=active;
            if(window!=null && window.IsVisible)window.Topmost=active;
            if(Theater!=null)Theater(active);
        }
        void HideControls(){
            idle.Stop();revealed=false;
            if(expanded!=null)expanded.ShowControls(false);
        }
        void Reveal(){
            if(!full||expanded==null)return;
            if(!revealed){revealed=true;expanded.ShowControls(true);}
            idle.Stop();idle.Start();
        }
        void EndCinema(){
            click.Stop();idle.Stop();revealed=false;lastPointer=null;Cover(false);
        }
        void Full(){
            if(window==null||disposed)return;
            var h=PlayerHandle;
            click.Stop();
            if(!full){
                restore=window.WindowState;
                var screen=Forms.Screen.FromHandle(h).Bounds;
                window.WindowState=WindowState.Normal;
                normalBox=Win.WindowBox(h);
                savedMinimumWidth=window.MinWidth;savedMinimumHeight=window.MinHeight;
                window.MinWidth=window.MinHeight=0;
                window.WindowStyle=WindowStyle.None;window.ResizeMode=ResizeMode.NoResize;
                full=true;
                HideControls();
                lastPointer=Mouse.GetPosition(window);
                Win.SetWindowPos(h,IntPtr.Zero,screen.Left,screen.Top,screen.Width,screen.Height,Win.NoAct|Win.NoOwnerZ|Win.NoZ);
                Cover(window.IsActive);
            }else{
                full=false;EndCinema();
                window.WindowStyle=WindowStyle.SingleBorderWindow;
                window.ResizeMode=ResizeMode.CanResize;
                window.MinWidth=savedMinimumWidth;window.MinHeight=savedMinimumHeight;
                Win.SetWindowPos(h,IntPtr.Zero,normalBox.Left,normalBox.Top,normalBox.Width,normalBox.Height,Win.NoAct|Win.NoOwnerZ|Win.NoZ);
                window.WindowState=restore;
            }
            Paint(true);
        }
    }
}
