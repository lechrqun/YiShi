// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Box=System.Drawing.Rectangle;
using Pt=System.Drawing.Point;

namespace YiShi {
    internal static class StudioUI {
        internal static bool Night {get;private set;}
        internal static bool Configure(string preference){
            bool old=Night;
            Night=preference=="dark";
            if(preference=="system"){
                try{Night=Convert.ToInt32(Microsoft.Win32.Registry.GetValue(
                    @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize",
                    "AppsUseLightTheme",1))==0;}catch{Night=false;}
            }
            return Night!=old;
        }
        internal static string Paper{get{return Night?"141B28":"F6F7F9";}}
        internal static string Card{get{return Night?"1F293B":"FFFFFF";}}
        internal static string BorderInk{get{return Night?"394960":"DCE1E8";}}
        internal static string Main{get{return Night?"F2F5F9":"20262F";}}
        internal static string Soft{get{return Night?"B5C4DA":"576576";}}
        internal static string Accent{get{return Night?"9DC5FF":"2065CD";}}
        internal static string Dark{get{return Night?"10243E":"FFFFFF";}}
        internal static string Mauve{get{return Night?"C5CFFF":"5445A5";}}
        internal static string Quiet{get{return Night?"2D3B53":"EAF0F8";}}
        internal static string Warn{get{return Night?"FFBAB2":"A83F36";}}
        internal static string Input{get{return Night?"151E2D":"F2F5F9";}}
        static string Tone(string color){
            switch(color){
                case "0C111C":case "0B111A":return Night?"0F1623":"E7EBF1";
                case "192935":case "223840":case "26353D":return Night?"23354B":"EAF2FF";
                case "2D434F":return Night?"3C5066":"CDDEF6";
                case "182132":return Card;
                case "202D40":case "243046":return Quiet;
                case "101825":return Input;
                case "C0060B14":return Night?color:"6B182940";
                default:return color;
            }
        }
        internal static TextBlock Raw(string text,double size=13,string color=null,bool bold=false){
            return new TextBlock{Text=text??"",FontSize=size,FontFamily=Ink.Cn,TextWrapping=TextWrapping.Wrap,
                FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Foreground=Ink.B(color??Main),
                VerticalAlignment=VerticalAlignment.Center};
        }
        internal static TextBlock RawLine(string text,double size=13,string color=null,bool bold=false){
            var block=Raw(text,size,color,bold);block.TextWrapping=TextWrapping.NoWrap;block.TextTrimming=TextTrimming.CharacterEllipsis;return block;
        }
        internal static TextBlock T(string text,double size=13,string color=null,bool bold=false){
            var t=new UiLabel{Text=text??"",FontSize=size,FontFamily=Ink.Cn,TextWrapping=TextWrapping.Wrap,
                FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Foreground=Ink.B(color??Main),
                VerticalAlignment=VerticalAlignment.Center};
            TextOptions.SetTextFormattingMode(t,TextFormattingMode.Ideal);I18n.FitTextBlock(t,size);
            return t;
        }
        internal static TextBlock Line(string text,double size=13,string color=null,bool bold=false){
            var t=T(text,size,color,bold);t.TextWrapping=TextWrapping.NoWrap;t.TextTrimming=TextTrimming.CharacterEllipsis;return t;
        }
        internal static Border B(UIElement child,string fill=null,double radius=12,double padding=12,string edge=null){
            return new Border{Background=Ink.B(Tone(fill??Card)),BorderBrush=edge==null?null:Ink.B(Tone(edge)),
                BorderThickness=new Thickness(edge==null?0:1),CornerRadius=new CornerRadius(radius),
                Padding=new Thickness(padding),Child=child};
        }
        internal static StackPanel Stack(params UIElement[] children){
            var s=new StackPanel();
            foreach(var c in children)if(c!=null)s.Children.Add(c);return s;
        }
        internal static StackPanel Flow(params UIElement[] children){
            var s=Stack(children);s.Orientation=Orientation.Horizontal;return s;
        }
        internal static Grid Row(UIElement[] items,params double[] sizes){
            var g=new Grid();
            for(int i=0;i<items.Length;i++){
                double w=i<sizes.Length?sizes[i]:0;
                var len=w>0?new GridLength(w):w==0?new GridLength(1,GridUnitType.Star):GridLength.Auto;
                g.ColumnDefinitions.Add(new ColumnDefinition{Width=len});
                if(items[i]!=null){Grid.SetColumn(items[i],i);g.Children.Add(items[i]);}
            }
            return g;
        }
        internal static Border Gap(double h){return new Border{Height=h};}
        internal static FrameworkElement Icon(string kind,string color,double size=16){
            string data;
            switch(kind){
                case "film":data="M3,4 L21,4 Q22,4 22,6 L22,17 Q22,19 20,19 L4,19 Q2,19 2,17 L2,6 Q2,4 3,4Z M10,9 L15,12 L10,15Z M8,22 L16,22";break;
                case "call":data="M3,5 L6,2 Q7,1 8,3 L10,7 8,10 Q10,15 15,17 L18,14 22,17 Q23,18 21,20 L19,22 Q12,22 6,15 Q2,10 3,5Z";break;
                case "study":data="M12,6 Q7,3 2,5 L2,19 Q7,17 12,20 Q17,17 22,19 L22,5 Q17,3 12,6 L12,20 M5,9 L9,10 M5,13 L9,14";break;
                case "mic":data="M8,6 Q8,2 12,2 Q16,2 16,6 L16,10 Q16,14 12,14 Q8,14 8,10Z M5,10 C5,20 19,20 19,10 M12,18 L12,22 M9,22 L15,22";break;
                case "listen":data="M3,10 L3,14 M7.5,6 L7.5,18 M12,2 L12,22 M16.5,6 L16.5,18 M21,10 L21,14";break;
                case "play":data="M4,9 L8,9 14,4 14,20 8,15 4,15Z M17,8 Q21,12 17,16 M20,5 Q26,12 20,19";break;
                case "area":data="M3,9 L3,3 9,3 M15,3 L21,3 21,9 M3,15 L3,21 9,21 M15,21 L21,21 21,15 M6,11 L18,11 M6,15 L14,15";break;
                case "swap":data="M3,8 L21,8 16,3 M21,16 L3,16 8,21";break;
                case "close":data="M5,5 L19,19 M5,19 L19,5";break;
                case "mini":data="M4,14 L4,20 10,20 M20,10 L20,4 14,4 M10,14 L4,20 M14,10 L20,4";break;
                case "open":data="M4,4 L20,4 20,20 4,20Z M5,9 L20,9";break;
                case "down":data="M5,9 L12,16 19,9";break;
                case "stop":data="M5,5 L19,5 19,19 5,19Z";break;
                case "back":data="M10,5 L3,12 10,19 M4,12 L21,12";break;
                case "check":data="M4,12 L10,18 21,6";break;
                case "history":data="M3,7 Q9,-1 17,4 C25,9 21,22 11,21 Q4,20 3,14 M3,3 L3,8 8,8 M12,7 L12,12 16,14";break;
                default:data="M12,2 L15,9 22,12 15,15 12,22 9,15 2,12 9,9Z";break;
            }
            var path=new Path{Data=Geometry.Parse(data),Stroke=Ink.B(color),StrokeThickness=1.76,
                StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round};
            var area=new Canvas{Width=24,Height=24};area.Children.Add(path);
            return new Viewbox{Width=size,Height=size,Child=area,VerticalAlignment=VerticalAlignment.Center};
        }
        static ControlTemplate BuildTemplate(){
            var root=new FrameworkElementFactory(typeof(Border));
            root.SetValue(Border.CornerRadiusProperty,new CornerRadius(9));
            root.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));
            root.SetValue(Border.BorderBrushProperty,new TemplateBindingExtension(Control.BorderBrushProperty));
            root.SetValue(Border.BorderThicknessProperty,new TemplateBindingExtension(Control.BorderThicknessProperty));
            root.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Control.PaddingProperty));
            var child=new FrameworkElementFactory(typeof(ContentPresenter));
            child.SetValue(FrameworkElement.HorizontalAlignmentProperty,new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
            child.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
            root.AppendChild(child);return new ControlTemplate(typeof(Button)){VisualTree=root};
        }
        static readonly ControlTemplate capsule=BuildTemplate();
        internal static Button Btn(string text,Action action,string kind="",string icon=null,double h=35,double size=13){
            string background=kind=="primary"?Accent:kind=="ghost"?"00000000":kind=="alert"?(Night?"432D39":"FDE6E3"):
                kind=="active"?(Night?"2C4665":"D3E4FE"):kind=="muted"?Input:Quiet;
            string fg=kind=="primary"?Dark:kind=="active"?Accent:kind=="alert"?Warn:kind=="ghost"?Soft:Main;
            string hover=kind=="primary"?(Night?"BEDCFF":"1855B7"):kind=="alert"?(Night?"603943":"FFD7D3"):
                kind=="active"?(Night?"36577D":"C6DBFF"):(Night?"35435B":"DBE6F5");
            var b=new UiButton{Height=h,Cursor=Cursors.Hand,Template=capsule,Background=Ink.B(background),
                BorderThickness=new Thickness(0),Padding=new Thickness(6,0,6,0),Foreground=Ink.B(fg),FontSize=size,
                FontFamily=Ink.Cn,FontWeight=kind=="primary"?FontWeights.SemiBold:FontWeights.Normal,
                HorizontalContentAlignment=HorizontalAlignment.Center,VerticalContentAlignment=VerticalAlignment.Center};
            if(icon!=null){
                var sp=Flow(Icon(icon,fg,Math.Min(18,h*.52)));
                if(text!=""){var title=Line(text,size,fg,kind=="primary");title.Margin=new Thickness(7,0,0,0);sp.Children.Add(title);}
                b.Content=sp;
            }else {b.Content=text;if(!String.IsNullOrEmpty(text))I18n.FitButton(b);}
            b.MouseEnter+=delegate{b.Background=Ink.B(hover);};
            b.MouseLeave+=delegate{b.Background=Ink.B(background);};
            b.PreviewMouseLeftButtonDown+=delegate{b.Opacity=.63;};
            b.LostMouseCapture+=delegate{b.Opacity=b.IsEnabled?1:.42;};
            b.Click+=delegate{b.BeginAnimation(UIElement.OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(.6,1,TimeSpan.FromMilliseconds(155)){FillBehavior=System.Windows.Media.Animation.FillBehavior.Stop});};
            if(icon=="close"&&b.ToolTip==null)b.ToolTip=I18n.T("关闭");
            b.IsEnabledChanged+=delegate{b.Opacity=b.IsEnabled?1:.42;};
            b.Click+=delegate{if(action!=null)action();};
            if(!String.IsNullOrEmpty(text))System.Windows.Automation.AutomationProperties.SetName(b,I18n.T(text));
            return b;
        }
        internal static Button Select(string label,Action show){
            var b=Btn("",show,"muted",null,38);
            b.HorizontalContentAlignment=HorizontalAlignment.Stretch;
            var title=Line(label,13.3,Main,true);title.Margin=new Thickness(7,0,2,0);
            b.Content=Row(new UIElement[]{title,Icon("down",Soft,14)},0,23);
            b.ToolTip=I18n.T(label);
            System.Windows.Automation.AutomationProperties.SetName(b,I18n.T(label));
            return b;
        }
        // This immutable local template only styles vertical scroll bars.
        static readonly Style darkScroll=(Style)System.Windows.Markup.XamlReader.Parse(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='{x:Type ScrollBar}'>
 <Style.Triggers>
  <Trigger Property='Orientation' Value='Vertical'>
   <Setter Property='Width' Value='12'/>
   <Setter Property='Template'>
    <Setter.Value>
     <ControlTemplate TargetType='{x:Type ScrollBar}'>
      <Border Background='Transparent' Padding='4,2,1,2'>
       <Track x:Name='PART_Track' Orientation='Vertical' IsDirectionReversed='True'>
        <Track.DecreaseRepeatButton>
         <RepeatButton Opacity='0' Focusable='False' Command='ScrollBar.PageUpCommand'/>
        </Track.DecreaseRepeatButton>
        <Track.Thumb>
         <Thumb MinHeight='6'>
          <Thumb.Template>
           <ControlTemplate TargetType='{x:Type Thumb}'>
            <Border CornerRadius='4' Background='#5C7087'/>
           </ControlTemplate>
          </Thumb.Template>
         </Thumb>
        </Track.Thumb>
        <Track.IncreaseRepeatButton>
         <RepeatButton Opacity='0' Focusable='False' Command='ScrollBar.PageDownCommand'/>
        </Track.IncreaseRepeatButton>
       </Track>
      </Border>
     </ControlTemplate>
    </Setter.Value>
   </Setter>
  </Trigger>
 </Style.Triggers>
</Style>");
        internal static void Dress(FrameworkElement view){
            view.Resources[typeof(ScrollBar)]=darkScroll;
        }
        internal static ScrollViewer Scroll(UIElement child){
            var view=new ScrollViewer{Content=child,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,PanningMode=PanningMode.VerticalOnly};
            Dress(view);return view;
        }
    }
}
