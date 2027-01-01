// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using U=YiShi.StudioUI;
namespace YiShi {
    internal sealed partial class Controller {
        internal void StartGuide(){
            if(Menu.Hosting)LeavePane("dismiss");
            if(!Wand.IsVisible || Dock.Collapsed)Dock.Wake();
            if(!Menu.IsVisible){Sync();Menu.Open();}
            Menu.BeginTour(delegate(bool finish){
                if(closed)return;
                Opt.GuideSeen=true;Save();
                if(finish){Menu.Dismiss();if(!On && !dragging)Dock.Rest();}
            });
        }
    }
    internal sealed partial class Palette{
        Viewbox tour;
        Action<bool> tourCompleted;
        internal bool Touring{get{return tour!=null;}}
        internal int GuideStep;
        readonly string[] guideNames={"认识一式","下载要用的语言","翻译屏幕或选区","保存截图和复制文字","边听边学","调整进场与快捷键"};
        internal void BeginTour(Action<bool> done){
            if(Touring)return;
            tourCompleted=done;GuideStep=0;EndSearch();Face.Reset();AcceptInput(true);Activate();
            tour=new Viewbox{Stretch=Stretch.Uniform};
            hostRoot.Children.Add(tour);
            PreviewKeyDown+=GuideKey;TourFrame();
        }
        void GuideKey(object sender,KeyEventArgs e){
            if(e.Key==Key.Escape)TourDone(true);
            else if(e.Key==Key.Right || e.Key==Key.Enter)NextGuide();
            else if(e.Key==Key.Left && GuideStep>0){GuideStep--;TourFrame();}
            else return;
            e.Handled=true;
        }
        internal void NextGuide(){
            if(!Touring)return;
            if(GuideStep>=guideNames.Length-1){TourDone(false);if(Face.Command!=null)Face.Command("quick");return;}
            GuideStep++;TourFrame();
        }
        internal void TourDone(bool finish){
            if(!Touring)return;
            PreviewKeyDown-=GuideKey;hostRoot.Children.Remove(tour);tour=null;
            Face.Page="";Face.InvalidateVisual();skipEsc=KeySample(27);AcceptInput(false);
            var done=tourCompleted;tourCompleted=null;if(done!=null)done(finish);
        }
        void TourFrame(){
            bool last=GuideStep==guideNames.Length-1;
            string[] body={
                "一式平时收在屏幕边缘。鼠标移到把手即可展开，左键翻译或收起译文，右键打开设置。可以拖动悬浮球换个位置。",
                "在「即译与朗读」试用中英例句和英文朗读。要翻译更多内容或识屏，到「资源管理」选择「轻量 · 中英翻译与朗读」。中文人物音色可再添加「中文自由朗读」。",
                "左边选择原文语言，右边选译文语言。读整屏可以直接点「翻译屏幕」，也可以按住 Shift 单击悬浮球圈出一段。",
                I18n.T("译文截图")+"  ·  "+Hotkeys.Name(Face.Opt.Shortcuts[7])+"    →    Ctrl + V\n"+I18n.T("选取译文")+"  ·  "+Hotkeys.Name(Face.Opt.Shortcuts[8]),
                "「影视字幕」适合听译，「通话翻译」可选择耳机和麦克风。「点词跟读」里选练习和对照语言，听双人对话或查词。点「浮窗」可以单独放在旁边。",
                I18n.T("外观与贴边")+"  ·  "+I18n.T("进场动画")+"\n"+I18n.T("设置")+" → "+I18n.T("快捷键")+"  ·  "+I18n.T("点组合键，逐个换键")
            };
            var targets=new[]{new Rect(22,23,162,48),new Rect(22,429,168,32),new Rect(219,80,512,188),
                new Rect(358,21,243,48),new Rect(22,254,168,94),new Rect(22,464,168,33)};
            var scene=new Canvas{Width=766,Height=590,Background=Brushes.Transparent};
            var shape=new CombinedGeometry(GeometryCombineMode.Exclude,new RectangleGeometry(new Rect(9,8,748,573),15,15),
                new RectangleGeometry(targets[GuideStep],10,10));
            scene.Children.Add(new System.Windows.Shapes.Path{Data=shape,Fill=Ink.B("97111D32"),Stroke=Ink.B("6685B8FF"),StrokeThickness=1.5});
            var skip=U.Btn("跳过",delegate{TourDone(true);},"ghost",null,34);
            var previous=U.Btn("上一步",delegate{GuideStep--;TourFrame();},"",null,37);
            previous.Visibility=GuideStep==0?Visibility.Hidden:Visibility.Visible;
            var next=U.Btn(last?"开始使用":"下一步",NextGuide,"primary",null,37);
            var desc=U.T(body[GuideStep],14.1,U.Main);desc.LineHeight=24;
            var header=U.Row(new UIElement[]{U.Line("快速上手     "+(GuideStep+1)+" / "+guideNames.Length,13,U.Accent,true),skip},0,60);
            var controls=U.Row(new UIElement[]{U.Line("←  →  翻页",12,U.Soft),previous,null,next},0,87,8,105);
            var group=U.Stack(header,U.Gap(5),U.Line(guideNames[GuideStep],21,U.Main,true),U.Gap(10),desc,U.Gap(19),controls);
            if(GuideStep==2){
                var demo=U.Btn("演示   ·   Hello, how are you?",null,"active",null,33);
                demo.Click+=delegate{demo.Content=demo.Content.ToString().Contains("Hello")?"你好，最近怎么样？   ·   再点收起":"演示   ·   Hello, how are you?";};
                group.Children.Insert(5,U.Gap(6));group.Children.Insert(6,demo);
            }
            var card=U.B(group,U.Card,17,20,U.BorderInk);card.Width=442;
            Canvas.SetLeft(card,242);Canvas.SetTop(card,GuideStep==2?276:GuideStep==3?120:153);
            scene.Children.Add(card);tour.Child=scene;
        }
    }
}
