// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using U=YiShi.StudioUI;
namespace YiShi {
    internal sealed partial class Palette {
        readonly Grid hostRoot=new Grid();
        readonly Grid contentPane=new Grid();
        readonly Viewbox paneScale=new Viewbox{Stretch=Stretch.Uniform};
        internal Action HostEscape;
        internal bool Hosting {get{return Face.Pane!="";}}
        readonly Canvas slot=new Canvas{Width=PaletteFace.W,Height=PaletteFace.H};
        void InitHost(){
            // Near-transparent perimeter keeps native edge resize hit testing.
            hostRoot.Background=Ink.B("01000000");
            Face.HorizontalAlignment=HorizontalAlignment.Center;Face.VerticalAlignment=VerticalAlignment.Center;
            hostRoot.SizeChanged+=delegate{
                double k=Math.Min(hostRoot.ActualWidth/PaletteFace.W,hostRoot.ActualHeight/PaletteFace.H);
                if(k>0){
                    k=Math.Min(1,k);
                    Face.Width=hostRoot.ActualWidth;Face.Height=hostRoot.ActualHeight;
                    slot.Width=Face.Width/k;slot.Height=Face.Height/k;
                    contentPane.Width=slot.Width-218;contentPane.Height=slot.Height-24;
                }
            };
            hostRoot.Children.Add(Face);
            // The embedded tool owns the right side of the native client.
            // Drag its heading, while leaving buttons, edits and modal controls alone.
            PreviewMouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){
                if(!Hosting || Touring || BusyEditor || Mouse.Captured!=null || !IsEnabled)return;
                Point pos=e.GetPosition(contentPane);
                if(pos.X<0 || pos.X>contentPane.Width || pos.Y<0 || pos.Y>52)return;
                var hit=e.OriginalSource as DependencyObject;
                while(hit!=null && hit!=contentPane){
                    if(hit is System.Windows.Controls.Primitives.ButtonBase || hit is TextBox || hit is ComboBox ||
                       hit is System.Windows.Controls.Primitives.Thumb || hit is Slider || hit is System.Windows.Controls.Primitives.ScrollBar)return;
                    var element=hit as FrameworkElement;
                    if(element!=null && element.Cursor==Cursors.Hand)return;
                    hit=hit is Visual?VisualTreeHelper.GetParent(hit):LogicalTreeHelper.GetParent(hit);
                }
                if(hit!=contentPane)return;
                e.Handled=true;if(e.ClickCount==2){ToggleFrame(false);return;}if(FullFrame)return;try{DragMove();}catch(InvalidOperationException){}
            };
            
            Canvas.SetLeft(contentPane,205);Canvas.SetTop(contentPane,11);
            contentPane.Width=548;contentPane.Height=566;
            slot.Children.Add(contentPane);
            paneScale.Child=slot;paneScale.Visibility=Visibility.Collapsed;
            hostRoot.Children.Add(paneScale);Content=hostRoot;
            KeyDown+=delegate(object sender,KeyEventArgs args){
                if(args.Key!=Key.Escape || !Hosting)return;
                args.Handled=true;skipEsc=true;
                if(HostEscape!=null)HostEscape();
            };
        }
        internal void Mount(string id,FrameworkElement control,int w,int h){
            if(!IsVisible)Open();
            if(Touring)TourDone(false);
            if(!contentPane.Children.Contains(control)){
                contentPane.Children.Clear();control.Width=control.Height=Double.NaN;control.Margin=new Thickness((548-w)*.5,0,(548-w)*.5,0);
                control.HorizontalAlignment=HorizontalAlignment.Stretch;
                control.VerticalAlignment=VerticalAlignment.Stretch;
                contentPane.Children.Add(control);
            }
            Face.Pane=id;paneScale.Visibility=Visibility.Visible;
            Face.InvalidateVisual();AcceptInput(true);Raise();Activate();
        }
        internal void Unmount(){
            if(!Hosting)return;
            contentPane.Children.Clear();paneScale.Visibility=Visibility.Collapsed;
            Face.Pane="";Face.InvalidateVisual();skipEsc=KeySample(27);AcceptInput(true);
        }
    }
    internal sealed partial class Studio {
        internal Palette Host;
        internal bool Inline {get{return Host!=null && !opt.StudioDetached && !small;}}
        internal bool Showing{get{return view.IsVisible;}}
        bool HostExcluded{get{return Inline?Host.Excluded:Excluded;}}
        internal void EscapeStudio(){
            if(modal.Visibility==Visibility.Visible)GoBack();
            else if(Recording)EndPractice(false);
            else if(playing!=null || LessonActive)StopSpeech();
            else GoBack();
        }
        internal void PauseForResources(){
            if(rehearsal!=null)HideChoices();
            PauseFilm();EndProbe();
            // Keep a local file job, but never hide the only stop control for a live input.
            bool stop=Live && !(tab==0 && mode==2), recording=Recording;
            if(stop)StopLive(false);
            if(recording)EndPractice(false);
            StopSpeech();
            if(stop || recording){
                DrawPage();
                Notice("打开资源管理时已停止采集，可在这里重新开始");
            }
        }
        internal void RestoreInline(){
            if(!Inline || closed)return;
            if(IsVisible)Hide();
            if(Content!=null)Content=null;
            Host.Mount(new[]{"film","call","learn"}[tab],view,W,566);
        }
        void HideForPicker(){
            if(Inline){Host.Unmount();Host.Dismiss();}else Hide();
        }
        void ChangeHost(){
            if(Host==null)return;
            if(!Inline)RememberFrame();
            opt.StudioDetached=!opt.StudioDetached;
            if(!opt.StudioDetached && IsVisible)Hide();
            Save();Compact(false);
            if(opt.StudioDetached)Activate();
        }
        internal static readonly double[] Rates={.65,.75,.8,.9,1,1.1,1.2,1.25,1.35,1.5};
        internal static string RateName(double rate){return rate.ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)+"×";}
        Button SpeedButton(){
            var speed=U.Btn("语速  "+RateName(opt.VoiceSpeed),delegate{
                Choose("朗读速度",Rates.Select(r=>RateName(r)+(r==1?"   ·   标准":r>1?"   ·   加速":"   ·   慢速")).ToArray(),
                    Array.IndexOf(Rates,opt.VoiceSpeed),delegate(int n){
                        opt.VoiceSpeed=Rates[n];Save();DrawPage();Notice("语速已设为 "+RateName(opt.VoiceSpeed)+"，从下一句生效");
                    });
            },"",null,32,12.5);
            speed.ToolTip=I18n.T("从 0.65× 慢速到 1.5× 加速");return speed;
        }
    }
    internal sealed partial class Controller {
        string toolOrigin;
        void LeavePane(string key){
            if(key.StartsWith("jump."))key=key.Substring(5);
            if(PaletteFace.Tool(key)&&!PaletteFace.Tool(Menu.Face.Pane)&&Room==null)
                toolOrigin=Menu.Face.Pane;
            if(!Menu.Hosting)return;
            string current=Menu.Face.Pane;
            if(current==key || (PaletteFace.Tool(current) && PaletteFace.Tool(key)))return;
            if(DeskPanel.IsDesk(current))DropDesk();
            if(key=="resources")return;
            Menu.Unmount();
            if(current=="resources" && downloads!=null && !downloads.Busy)downloads.Close();
            if(Room!=null && Room.Inline && !PaletteFace.Tool(key))CloseStudio();
        }
    }
}
