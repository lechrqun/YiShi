// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using U=YiShi.StudioUI;

namespace YiShi {
    internal sealed partial class Controller {
        internal DeskPanel desk;
        internal bool ManualBlocked{get{return Room!=null && Room.AudioInUse;}}
        internal bool CanRelocate{get{return !On && !FilmHearing.Installing&&!CudaKit.Installing&&!CudaKit.Checking && !FilmTools.Installing && (downloads==null || !downloads.Busy) && Room==null && Pad==null && !Writer.Active;}}
        internal void PersistDesk(){Save();Sync();}
        internal void GoDesk(string key){
            if(closed)return;
            string section=key;
            if(DeskPanel.IsSettings(key))key="general";
            LeavePane(key);
            if(DeskPanel.IsDesk(key)){
                if(desk!=null)desk.Leave();
                if(!Menu.IsVisible){if(Dock.Collapsed)Dock.Wake();Sync();Menu.Open();}
                desk=new DeskPanel(this,key,section);
                Menu.Mount(key,desk,544,566);
            }else Menu.Face.Dispatch(key);
        }
        internal void OpenReading(string value,string lang){
            if(closed || String.IsNullOrWhiteSpace(value))return;
            GoDesk("quick");
            desk.AcceptTranslation(value,lang);
        }
        internal void OpenStarter(){DropDesk();OpenResources(ResourceStore.Starter,null);}
        internal void GetVoice(string lang,bool more){
            DropDesk();OpenResources(more?new[]{"voice-zh-plus","lang-"+lang}:ResourceStore.SpeechFor(lang),null);
        }
        internal void DropDesk(){var old=desk;desk=null;if(old!=null)old.Leave();}
    }
    internal sealed partial class Studio {
        internal bool AudioInUse{get{return Live || Recording || LessonActive || route!=null;}}
    }
    internal sealed partial class DeskPanel:ContentControl {
        internal readonly string Page;
        readonly Controller ui;
        readonly Options opt;
        readonly DockPanel surface=new DockPanel();
        readonly TextBlock hint;
        internal bool left;
        internal static bool IsSettings(string id){return id=="general"||id=="help"||id=="feedback"||id=="about";}
        internal static bool IsDesk(string id){return id=="quick"||id=="gallery"||IsSettings(id);}
        internal DeskPanel(Controller owner,string page,string section=null){
            Page=page;ui=owner;opt=owner.Opt;
            HorizontalContentAlignment=HorizontalAlignment.Stretch;VerticalContentAlignment=VerticalAlignment.Stretch;
            var name=page=="quick"?"即译与朗读":page=="gallery"?"截图相册":"设置";
            var top=U.Row(new UIElement[]{U.Line(name,19,U.Main,true),
                U.Btn(page=="quick"?"资源管理":"即译与朗读",delegate{ui.GoDesk(page=="quick"?"resources":"quick");},"ghost",null,32,12.8),null,
                FloatWindow.FrameButtons(),U.Btn("",delegate{ui.GoDesk("screen");},"ghost","close",32)},0,96,8,64,34);
            top.Margin=new Thickness(0,0,0,10);
            DockPanel.SetDock(top,Dock.Top);surface.Children.Add(top);
            hint=U.Line("",12.3,U.Soft);hint.Height=30;hint.TextTrimming=TextTrimming.CharacterEllipsis;
            DockPanel.SetDock(hint,Dock.Bottom);surface.Children.Add(hint);
            Content=U.B(surface,U.Paper,13,15);
            if(page=="quick")Quick();else if(page=="gallery")Gallery();else {
                DockPanel.SetDock(settingsBar,Dock.Top);
                settingsBar.Margin=new Thickness(0,0,0,8);
                surface.Children.Add(settingsBar);
                OpenSection(section??"general");
            }
        }
        void Body(UIElement child,bool scroll=true){
            int first=Page=="general"?3:2;
            if(surface.Children.Count>first)surface.Children.RemoveAt(first);
            surface.Children.Add(scroll?(UIElement)U.Scroll(child):child);
        }
        internal string Status{get{return hint.Text;}}
        void Note(string msg,bool error=false){
            if(left)return;
            hint.Text=msg;hint.ToolTip=msg;hint.Foreground=Ink.B(error?U.Warn:U.Soft);
        }
        static TextBox Field(string text,double h,bool locked=false,double size=14.3){
            var input=new TextBox{Text=text,IsReadOnly=locked,TextWrapping=TextWrapping.Wrap,AcceptsReturn=true,Height=h,
                VerticalScrollBarVisibility=ScrollBarVisibility.Auto,FontSize=size,FontFamily=Ink.Cn,Padding=new Thickness(8,6,8,5),
                SpellCheck={IsEnabled=false},BorderThickness=new Thickness(0),Background=Ink.B(U.Input),Foreground=Ink.B(U.Main),
                CaretBrush=Ink.B(U.Main),MaxLength=2000};
            return input;
        }
        static TextBlock Info(string label){
            var line=U.T(label,12.5,U.Soft);line.LineHeight=20;return line;
        }
        static Border Card(params UIElement[] rows){return U.B(U.Stack(rows),U.Card,12,12,U.BorderInk);}
        static Grid Pair(string label,UIElement right,double w=134){
            return U.Row(new UIElement[]{U.Line(label,14,U.Main,true),right},0,w);
        }
        internal void Leave(){
            if(left)return;left=true;CloseSound();opt.IncludeReport=false;if(copying!=null)copying.Cancel();StopQuick();ReleaseVoice();replay.Clear();CloseGallery();
        }
        void Copy(string text){
            if(String.IsNullOrWhiteSpace(text))return;
            try{
#if DEV
                if(TextSink!=null)TextSink(text);else
#endif
                Clipboard.SetDataObject(ManualPaste.PrivateText(text),true);Note("已复制");
            }catch{Note("剪贴板正忙，请稍后重试",true);}
        }
#if DEV
        internal Action<string> TextSink;
#endif
    }
}
