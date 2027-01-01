// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using P=System.Windows.Point;
using DC=System.Windows.Media.DrawingContext;
using Box=System.Drawing.Rectangle;

namespace YiShi {
    // Translation is a transparent, hit-test-invisible window, never an edited
    // screenshot. Empty pixels show the original live application underneath.
    internal sealed class TranslationFace : FrameworkElement {
        public Result Data;
        internal EditMap Shield=EditMap.Empty;
        public bool Dark;
        public int Drawn {get;private set;}
        static readonly FontFamily JA=new FontFamily("Yu Gothic UI, Meiryo, Microsoft YaHei UI");
        static readonly FontFamily KO=new FontFamily("Malgun Gothic, Microsoft YaHei UI");
        static readonly FontFamily TW=new FontFamily("Microsoft JhengHei UI, Microsoft YaHei UI");
        public TranslationFace(){ClipToBounds=true;TextOptions.SetTextRenderingMode(this,TextRenderingMode.Grayscale);}
        internal static bool Asian(string code){return code=="zh"||code=="zt"||code=="ja"||code=="ko";}
        internal static FontFamily Family(string code){
            switch(code){
                case "zh":return Ink.Cn;case "zt":return TW;case "ja":return JA;case "ko":return KO;
                default:return Ink.Face;
            }
        }
        static void DrawOne(DC d,Label lab,Result data,bool dark,FontFamily font){
            var box=lab.Rect;var fit=lab.Fit;
            if(box.Height<3 || box.Width<2 || box.X<0 || box.Y<0 || box.Right>data.Area.Width || box.Bottom>data.Area.Height)return;
            if(fit.Desktop!=null){fit.Desktop.Draw(d,lab,font,dark);return;}
            var bg=dark?Color.FromRgb(20,25,44):lab.Base;
            var ink=lab.TextColor;
            double lum=bg.R*.25+bg.G*.63+bg.B*.12;
            if(dark || ink.A==0 || Math.Abs(ink.R*.25+ink.G*.63+ink.B*.12-lum)<41)
                ink=lum>=130?Ink.C("121620"):Ink.C("F4F5F6");
            var line=new Rect(box.X,box.Y,box.Width,box.Height);
            d.DrawRectangle(new SolidColorBrush(bg),null,line);
            if(String.IsNullOrEmpty(lab.Value))return;
            // All source measurements are in physical pixels. A long target
            // string fits horizontally, never by changing its type size, line
            // count, anchor or neighbours. There is no overlay margin.
            double size=fit.Em*(Asian(data.Target)?.92:1.0);
            var ft=Ink.Words(lab.Value,size,new SolidColorBrush(ink),fit.Bold,1,font);
            double left=ft.OverhangLeading,top=ft.Height+ft.OverhangAfter-ft.Extent;
            double width=Math.Max(.1,ft.Width-left-ft.OverhangTrailing);
            double height=Math.Max(.1,ft.Extent);
            double available=fit.Align==1?box.Width:fit.Align==2?fit.Anchor-box.Left:box.Right-fit.Anchor;
            double sx=Math.Min(1,Math.Max(1,available)/width);
            double sy=Math.Min(1,box.Height/height);
            double x=fit.Align==1?box.X+(box.Width-sx*width)*.5:fit.Align==2?fit.Anchor-sx*width:fit.Anchor;
            double y=Win.Limit(fit.Cy-height*sy*.5,box.Top,box.Bottom-height*sy);
            d.PushClip(new RectangleGeometry(line));
            d.PushTransform(new TranslateTransform(x-left*sx,y-top*sy));
            if(sx<.99999 || sy<.99999)d.PushTransform(new ScaleTransform(sx,sy));
            d.DrawText(ft,new P());
            if(sx<.99999 || sy<.99999)d.Pop();
            d.Pop();d.Pop();
        }
        public static int Draw(DC d,Result data,bool dark,EditMap map=null){
            if(data==null)return 0;
            var font=Family(data.Target);int n=0;
            foreach(var lab in data.Labels){
                if(map!=null && map.Blocks(data.Area,lab.Rect))continue;
                DrawOne(d,lab,data,dark,font);n++;
            }
            return n;
        }
        protected override void OnRender(DC d){
            if(Data==null || Data.Area.IsEmpty || ActualWidth<=0 || ActualHeight<=0)return;
            d.PushTransform(new ScaleTransform(ActualWidth/Data.Area.Width,ActualHeight/Data.Area.Height));
            Drawn=Draw(d,Data,Dark,Shield);d.Pop();
        }
    }
    internal sealed class Overlay : FloatWindow {
        public readonly TranslationFace Face=new TranslationFace();
        internal volatile VisibleRuns Presented;
        internal Action<Result,Result> Pruned;
        public Overlay():base(true,false,true){Content=Face;}
        // Retire only changed runs; never blank the rest of the desktop while
        // the model is reading newly scrolled or replaced source text.
        internal void Stale(VisibleRuns view,List<Label> changed){
            if(Dispatcher.HasShutdownStarted)return;
            Dispatcher.Invoke(new Action(delegate{
                if(Presented!=view || view==null)return;
                var page=view.Page;
                var drop=new HashSet<Label>(changed);
                var remaining=new Result{Area=page.Area,Target=page.Target,N=page.N,Pending=page.Pending,
                    Recognition=page.Recognition,Translation=page.Translation,Obstacles=page.Obstacles,
                    Labels=page.Labels.Where(l=>!drop.Contains(l)).ToList()};
                Update(remaining,Face.Dark);
                if(Pruned!=null)Pruned(page,remaining);
            }),DispatcherPriority.Normal);
        }
        public void Update(Result data,bool dark){
            if(data==null || data.Labels.Count==0){
                Presented=null;
                if(Face.Data!=null){Face.Data=null;Face.InvalidateVisual();}
                return;
            }
            Face.Data=data;Face.Dark=dark;
            Opacity=data.Labels.Any(l=>l.Fit.Original!=null)?253.0/255:1;
            Face.InvalidateVisual();
            if(!IsVisible || Bounds!=data.Area)Present(data.Area);
            Presented=new VisibleRuns(data);
        }
        public void Clear(){
            if(IsVisible)Hide();
            Presented=null;Face.Data=null;Face.InvalidateVisual();
        }
    }

    internal sealed class SelectionFace : FrameworkElement {
        public P A,B;
        public bool Drag;
        public Rect Zone {get {return new Rect(A,B);}}
        public SelectionFace(){Cursor=Cursors.Cross;}
        protected override void OnRender(DC d){
            Rect region=Zone;
            var whole=new RectangleGeometry(new Rect(0,0,ActualWidth,ActualHeight));
            Geometry shade=whole;
            if(Drag && region.Width>0 && region.Height>0){
                shade=new CombinedGeometry(GeometryCombineMode.Exclude,whole,new RectangleGeometry(region));
                Ink.Rounded(d,region,0,Ink.B("01000000"),Ink.Pen("98EBD9",1.55));
                foreach(var p in new[]{region.TopLeft,region.TopRight,region.BottomLeft,region.BottomRight})
                    Ink.Gem(d,Ink.B("FFF3C3"),null,p.X,p.Y,4.3);
            }
            d.DrawGeometry(Ink.B("65091024"),null,shade);
            var dpi=VisualTreeHelper.GetDpi(this).PixelsPerDip;
            string tip=Drag?String.Format("{0} × {1}   ·   松开翻译",Win.Px(region.Width*dpi),Win.Px(region.Height*dpi)):"拖动框选翻译区域    ·    Esc 或右键取消";
            double w=Ink.Words(tip,13,Brushes.White,false,dpi).Width+50;
            double left=Drag?Win.Limit(region.Left,8,ActualWidth-w-8):(ActualWidth-w)/2;
            double top=Drag?(region.Top>50?region.Top-45:Math.Min(ActualHeight-46,region.Bottom+10)):42;
            Ink.Rounded(d,new Rect(left,top,w,35),16,Ink.B("F51A203B"),Ink.Pen("8A8CBB",.75));
            Ink.Star(d,Ink.B("FFE9A4"),left+18,top+17.5,6,4);
            Ink.Txt(d,tip,left+32,top+17,13,"F6F7FF",false,dpi);
        }
    }
    internal sealed class Picker : FloatWindow {
        readonly SelectionFace face=new SelectionFace();
        public Action<Box> Finished;
        bool selecting;
        Box area;
        public Picker():base(false,true){
            Content=face;Cursor=Cursors.Cross;
            MouseLeftButtonDown+=delegate(object o,MouseButtonEventArgs e){
                if(!selecting)return;
                face.Drag=true;face.A=face.B=e.GetPosition(face);face.CaptureMouse();face.InvalidateVisual();
            };
            MouseMove+=delegate(object o,MouseEventArgs e){
                if(!face.Drag)return;
                var p=e.GetPosition(face);face.B=new P(Win.Limit(p.X,0,face.ActualWidth),Win.Limit(p.Y,0,face.ActualHeight));
                face.InvalidateVisual();
            };
            MouseLeftButtonUp+=delegate {
                if(!face.Drag)return;
                var z=face.Zone;double dx=area.Width/face.ActualWidth,dy=area.Height/face.ActualHeight;
                var r=Box.FromLTRB(area.Left+Win.Px(z.Left*dx),area.Top+Win.Px(z.Top*dy),area.Left+Win.Px(z.Right*dx),area.Top+Win.Px(z.Bottom*dy));
                r=Box.Intersect(r,area);
                Complete(r.Width<30 || r.Height<15?Box.Empty:r);
            };
            MouseRightButtonDown+=delegate(object o,MouseButtonEventArgs e){e.Handled=true;Complete(Box.Empty);};
            PreviewKeyDown+=delegate(object o,KeyEventArgs e){if(e.Key==Key.Escape){e.Handled=true;Complete(Box.Empty);}};
            Deactivated+=delegate{if(selecting)Complete(Box.Empty);};
        }
        public void Begin(Box screen){
            face.Drag=false;face.A=face.B=new P();area=screen;face.InvalidateVisual();
            selecting=true;Present(area);
            if(ShowActivated){Activate();Focus();}
        }
        public void Complete(Box result){
            if(!selecting)return;
            selecting=false;face.Drag=false;face.ReleaseMouseCapture();Hide();
            if(Finished!=null)Finished(result);
        }
    }
}
