// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Windows;
using System.Windows.Input;
using Forms=System.Windows.Forms;
using Box=System.Drawing.Rectangle;
namespace YiShi {
    internal sealed class SavedWindow {
        public int Left,Top,Width,Height;
        public bool Large;
        internal Box Restore(Box initial){
            if(Width<320||Height<300||Width>16384||Height>16384||Math.Abs((double)Left)>50000||Math.Abs((double)Top)>50000)return initial;
            var b=new Box(Left,Top,Width,Height);
            var work=Forms.Screen.FromRectangle(b).WorkingArea;
            if(!work.IntersectsWith(b))return initial;
            b.Width=Math.Min(b.Width,work.Width-4);b.Height=Math.Min(b.Height,work.Height-4);
            return Win.Inside(b,work,2);
        }
        internal void Remember(Box b){
            if(b.Width<320||b.Height<300||b.X<=-30000||b.Y<=-30000)return;
            Left=b.X;Top=b.Y;Width=b.Width;Height=b.Height;
        }
    }
    internal partial class FloatWindow {
        SavedWindow frame;
        internal static FrameworkElement FrameButtons(){
            var strip=new System.Windows.Controls.StackPanel{Orientation=System.Windows.Controls.Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
            string[] labels={"最小化","最大化或还原"};
            string[] paths={"M0,5.5 L11,5.5","M0,0 L10,0 10,10 0,10 Z"};
            foreach(int n in new[]{0,1}){
                int index=n;
                var b=StudioUI.Btn("",delegate{
                    var f=Window.GetWindow(strip) as FloatWindow;if(f==null)return;
                    if(index==0)f.MinimizeFrame();else f.ToggleFrame(false);
                },"ghost",null,32);
                b.Width=32;b.Padding=new Thickness(0);
                System.Windows.Controls.ToolTipService.SetInitialShowDelay(b,260);
                b.ToolTip=I18n.T(labels[n]);System.Windows.Automation.AutomationProperties.SetName(b,I18n.T(labels[n]));
                b.Content=new System.Windows.Shapes.Path{Data=System.Windows.Media.Geometry.Parse(paths[n]),Stroke=Ink.B(StudioUI.Soft),StrokeThickness=1.25,
                    HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center,SnapsToDevicePixels=true};
                strip.Children.Add(b);
            }
            return strip;
        }
        Action persistBounds;
        bool fullscreen,large,placing,compactWindow;
        internal bool FullFrame{get{return fullscreen||large;}}
        internal void ConfigureFrame(SavedWindow memory,Action save){
            frame=memory;persistBounds=save;ShowInTaskbar=true;
            ResizeMode=ResizeMode.CanResize;
            Closing+=delegate{RememberFrame();};
            StateChanged+=delegate{
                if(placing||WindowState!=WindowState.Maximized)return;
                placing=true;WindowState=WindowState.Normal;placing=false;
                if(!FullFrame)ToggleFrame(false);
            };
        }
        internal void RememberFrame(){
            if(frame==null||compactWindow||placing||!IsVisible||WindowState!=WindowState.Normal)return;
            if(!FullFrame)frame.Remember(Bounds);
            frame.Large=large;if(persistBounds!=null)persistBounds();
        }
        internal void ShowFrame(Box initial,bool compact=false){
            if(IsVisible&&!compactWindow&&!FullFrame&&!compact)RememberFrame();
            compactWindow=compact;
            placing=true;
            try{
                if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
                var normal=compact?initial:frame.Restore(initial);
                if(!compact)frame.Remember(normal);
                var screen=Forms.Screen.FromRectangle(normal);
                large=!compact&&frame.Large;
                if(compact)fullscreen=false;
                Present(fullscreen?screen.Bounds:large?screen.WorkingArea:normal);
            }finally{placing=false;}
        }
        internal void ToggleFrame(bool full){
            if(frame==null||compactWindow)return;
            RememberFrame();
            if(full)fullscreen=!fullscreen;
            else{large=!large;fullscreen=false;}
            frame.Large=large;
            var normal=frame.Restore(Bounds);var d=Forms.Screen.FromRectangle(normal);
            Locate(fullscreen?d.Bounds:large?d.WorkingArea:normal,true);
            if(persistBounds!=null)persistBounds();
        }
        internal void MinimizeFrame(){RememberFrame();WindowState=WindowState.Minimized;}
#if DEV
        internal bool TestFrame(int message,IntPtr lp,ref bool handled,out IntPtr result){return FrameMessage(message,IntPtr.Zero,lp,ref handled,out result);}
#endif
        protected bool FrameMessage(int m,IntPtr w,IntPtr l,ref bool handled,out IntPtr result){
            result=IntPtr.Zero;
            if(frame==null||compactWindow)return false;
            if(m==0x232){RememberFrame();return false;}
            if(m==0x112 && ((w.ToInt64()&0xfff0)==0xf030 || (w.ToInt64()&0xfff0)==0xf120&&FullFrame&&WindowState!=WindowState.Minimized)){
                ToggleFrame(false);handled=true;return true;
            }
            if(m==0x24 && !FullFrame && l!=IntPtr.Zero){
                var dpi=Win.GetDpiForWindow(Hwnd)/96.0;
                var area=Forms.Screen.FromHandle(Hwnd).WorkingArea;
                System.Runtime.InteropServices.Marshal.WriteInt32(l,24,Math.Min(area.Width,Win.Px((this is Palette?625:440)*dpi)));
                System.Runtime.InteropServices.Marshal.WriteInt32(l,28,Math.Min(area.Height,Win.Px(490*dpi)));
                handled=true;return true;
            }
            if(m!=Win.NCHITTEST||FullFrame)return false;
            var p=Win.Unpack(l);var b=Bounds;int r=Win.Px(7*Win.GetDpiForWindow(Hwnd)/96.0);
            bool left=p.X<b.Left+r,right=p.X>=b.Right-r,top=p.Y<b.Top+r,bottom=p.Y>=b.Bottom-r;
            int hit=top?(left?13:right?14:12):bottom?(left?16:right?17:15):left?10:right?11:0;
            if(hit==0)return false;
            result=new IntPtr(hit);handled=true;return true;
        }
    }
}