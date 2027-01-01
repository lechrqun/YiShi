// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using Box=System.Drawing.Rectangle;

namespace YiShi {
    // Explicit, separate route for editors with opaque input surfaces. Only a
    // user click in this pad can write the clipboard or request a single paste.
    internal static class ManualPaste {
        [StructLayout(LayoutKind.Explicit,Size=40)]
        internal struct Input {
            [FieldOffset(0)] public uint type;
            [FieldOffset(8)] public ushort key;
            [FieldOffset(12)] public uint flags;
        }
        [DllImport("user32.dll")]
        static extern uint SendInput(uint count,Input[] inputs,int size);
        [DllImport("user32.dll")] public static extern uint GetClipboardSequenceNumber();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        // Ask Windows to omit a manual draft from history and cloud sync.
        // These flags are advisory for non-Windows clipboard managers.
        internal static DataObject PrivateText(string value){
            var data=new DataObject();
            data.SetText(value,TextDataFormat.UnicodeText);
            foreach(string name in new[]{"ExcludeClipboardContentFromMonitorProcessing",
                "CanIncludeInClipboardHistory","CanUploadToCloudClipboard"}){
                data.SetData(name,new System.IO.MemoryStream(new byte[4],false),false);
            }
            return data;
        }
        internal static bool StillOurs(DataObject data,uint serial){
            try{return data!=null && serial!=0 && Clipboard.IsCurrent(data) && GetClipboardSequenceNumber()==serial;}
            catch{return false;}
        }
        internal static Input[] Gesture(){
            return new[]{new Input{type=1,key=17},new Input{type=1,key=86},
                new Input{type=1,key=86,flags=2},new Input{type=1,key=17,flags=2}};
        }
        internal static bool Matches(string oldId,string focus,uint previous,uint current,bool foreground,bool keys){
            return foreground && !keys && previous!=0 && previous==current && !String.IsNullOrEmpty(oldId) && oldId==focus;
        }
        public static bool Request(ChatWindow target,string identity,string now,uint number){
            if(!Matches(identity,now,number,GetClipboardSequenceNumber(),target.Foreground,
               Win.Down(16)||Win.Down(17)||Win.Down(18)||Win.Down(91)||Win.Down(92)||Win.Down(86)))return false;
            var input=Gesture();
            if(!target.Foreground || GetClipboardSequenceNumber()!=number)return false;
            return SendInput(4,input,Marshal.SizeOf(typeof(Input)))==4;
        }
    }

    internal sealed class WritePad:FloatWindow {
        readonly TextBox input,output;
        readonly TextBlock info,count;
        readonly Button copy,paste,direction;
        readonly Options options;
        readonly DispatcherTimer wait=new DispatcherTimer();
        readonly Canvas panel=new Canvas{Width=401,Height=384};
        readonly LocalEngine engine=new LocalEngine{ReclaimIdle=true};
        int revision;
        bool done,accepted,pasting;
        string identity;
        ChatWindow target;
        IntPtr targetHwnd;
        bool Ready {get{
#if DEV
            if(SimulateFocus)return true;
#endif
            return IsActive;
        }}
#if DEV
        internal bool SimulateFocus=false;
        internal string Description {get{return info.Text;}}
        internal bool CanCommit {get{return copy.IsEnabled || paste.IsEnabled;}}
        internal FrameworkElement SamplePanel {get{return panel;}}
#endif
        public Action Swap;
        public Action<string> SpeakResult;
        public Action<string> Finished;
        internal string Result {get{return output.Text;}}
        internal void SetDraft(string s){input.Text=s;}
        static TextBlock LabelText(string s,double size,string color,bool bold){
            return new UiLabel{Text=s,FontFamily=Ink.Cn,FontSize=size,Foreground=Ink.B(color),
                FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center};
        }
        static Button ButtonText(string label,double width,double height,bool primary){
            var button=new UiButton{Content=label,Width=width,Height=height,
                FontFamily=Ink.Cn,Foreground=Ink.B(primary?"112B30":"E0EAF8"),FontSize=12.8,
                FontWeight=primary?FontWeights.SemiBold:FontWeights.Normal,Cursor=Cursors.Hand};
            string normal=primary?"A6EADC":"293550",over=primary?"C5FCF0":"3D4E6F";
            button.Background=Ink.B(normal);
            var edge=new FrameworkElementFactory(typeof(Border));
            edge.SetValue(Border.CornerRadiusProperty,new CornerRadius(10));
            edge.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Control.BackgroundProperty));
            var content=new FrameworkElementFactory(typeof(ContentPresenter));
            content.SetValue(FrameworkElement.HorizontalAlignmentProperty,HorizontalAlignment.Center);
            content.SetValue(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center);
            edge.AppendChild(content);button.Template=new ControlTemplate(typeof(Button)){VisualTree=edge};
            button.MouseEnter+=delegate{button.Background=Ink.B(over);};
            button.MouseLeave+=delegate{button.Background=Ink.B(normal);};
            button.IsEnabledChanged+=delegate{button.Opacity=button.IsEnabled?1:.45;};
            return button;
        }
        void Put(UIElement control,double x,double y){
            Canvas.SetLeft(control,x);Canvas.SetTop(control,y);panel.Children.Add(control);
        }
        TextBox Editor(double y,bool readOnly){
            var box=new TextBox{IsReadOnly=readOnly,BorderThickness=new Thickness(0),
                AcceptsReturn=!readOnly,MaxLength=readOnly?0:DraftSession.MaxLength,Padding=new Thickness(0),
                TextWrapping=TextWrapping.Wrap,Background=Brushes.Transparent,
                Foreground=Ink.B(readOnly?"CDF7E8":"F8F9FF"),CaretBrush=Brushes.White,
                VerticalScrollBarVisibility=ScrollBarVisibility.Auto,
                FontFamily=Ink.Cn,FontSize=14.3,IsUndoEnabled=!readOnly,UndoLimit=readOnly?0:18};
            System.Windows.Automation.AutomationProperties.SetName(box,readOnly?"译文":"原文");
            var surface=new Border{Width=367,Height=83,CornerRadius=new CornerRadius(12),
                Background=Ink.B(readOnly?"162731":"121929"),BorderBrush=Ink.B(readOnly?"315254":"343E59"),
                BorderThickness=new Thickness(1),Padding=new Thickness(11,9,10,8),Child=box};
            Put(surface,17,y);return box;
        }
        string Direction(){
            return YiShi.Language.Label(options.WriteFrom)+"   ⇄   "+YiShi.Language.Label(options.WriteTo);
        }
        internal WritePad(Options opt):base(false,true){
            Title=I18n.T("一式 · 兼容译写");options=opt;
            var bg=new Border{Background=Ink.Fade(1.17,"212A43","151C2F","111A29"),
                BorderBrush=Ink.B("516482"),BorderThickness=new Thickness(1),
                CornerRadius=new CornerRadius(18),Width=401,Height=384};
            Put(bg,0,0);
            var heading=LabelText("兼容译写",17,"F4F5FF",true);
            Put(heading,20,17);
            bg.MouseLeftButtonDown+=delegate(object o,MouseButtonEventArgs e){
                if(e.GetPosition(panel).Y<=54 && e.LeftButton==MouseButtonState.Pressed)DragMove();
            };
            heading.MouseLeftButtonDown+=delegate{if(Mouse.LeftButton==MouseButtonState.Pressed)DragMove();};
            direction=ButtonText(Direction(),172,31,false);Put(direction,167,13);
            direction.ToolTip=I18n.T("交换输入语言和目标语言");
            direction.Click+=delegate{if(Swap!=null){Swap();input.Focus();}};
            var quit=ButtonText("×",32,31,false);quit.FontSize=17;Put(quit,352,13);
            quit.Click+=delegate{Close();};
            Put(LabelText("原文",12.2,"D6DFEF",true),20,58);
            count=LabelText("0 / 360",11.8,"AEBAD4",false);count.TextAlignment=TextAlignment.Right;count.Width=82;Put(count,299,58);
            input=Editor(81,false);
            Put(LabelText("译文",12.2,"A7E8D6",true),20,175);
            info=LabelText("等待输入",11.8,"BBC7DC",false);info.Width=290;info.TextAlignment=TextAlignment.Right;Put(info,90,175);
            output=Editor(198,true);
            copy=ButtonText("复制译文",90,40,false);paste=ButtonText("复制并粘贴到原窗口",183,40,true);
            var speak=ButtonText("朗读",78,40,false);Put(speak,17,301);
            speak.Click+=delegate{if(!copy.IsEnabled || String.IsNullOrWhiteSpace(output.Text))return;
                if(SpeakResult!=null)SpeakResult(output.Text);};
            Put(copy,103,301);Put(paste,201,301);
            var footer=LabelText("仅按按钮时写入剪贴板，不会发送消息",11.9,"AFBFD2",false);
            footer.TextAlignment=TextAlignment.Center;footer.Width=365;Put(footer,18,351);
            copy.Click+=delegate{Commit(false);};paste.Click+=delegate{Commit(true);};
            copy.IsEnabled=paste.IsEnabled=false;
            wait.Interval=TimeSpan.FromMilliseconds(375);
            wait.Tick+=delegate{wait.Stop();Translate();};
            input.TextChanged+=delegate{Queue();};
            Content=new Viewbox{Stretch=Stretch.Uniform,Child=panel};
            Activated+=delegate{if(!done)Queue();};
            Deactivated+=delegate{
                if(done || pasting)return;
                // Losing the window cancels both inference and permission to
                // paste to the previous foreground control. Copy remains manual.
                wait.Stop();revision++;identity=null;paste.IsEnabled=false;
                info.Text="已暂停，回来后可继续输入";
            };
            Closed+=delegate{
                done=true;wait.Stop();revision++;engine.Dispose();
                input.Clear();output.Clear();input.IsUndoEnabled=false;
            };
            PreviewKeyDown+=delegate(object o,KeyEventArgs e){
                if(e.Key==Key.Escape){e.Handled=true;Close();}
            };
        }
        public void Refresh(){direction.Content=Direction();Queue();}
        void Queue(){
            if(done || pasting)return;
            wait.Stop();revision++;copy.IsEnabled=paste.IsEnabled=false;
            output.Clear();
            count.Text=input.Text.Length+" / "+DraftSession.MaxLength;
            if(DraftSession.Protected(input.Text)){
                info.Text="含敏感信息、链接或指令，未翻译";return;
            }
            info.Text=String.IsNullOrWhiteSpace(input.Text)?"等待输入":"等待停笔";
            if(Ready && !String.IsNullOrWhiteSpace(input.Text))wait.Start();
        }
        async void Translate(){
            if(done || !Ready)return;
            int token=revision;
            string original=input.Text,from=options.WriteFrom,to=options.WriteTo;
            if(DraftSession.Protected(original)){info.Text="含敏感信息、链接或指令，未翻译";return;}
            if(original.Length>DraftSession.MaxLength){info.Text="请精简到 360 个字符以内";return;}
            info.Text="正在本地翻译…";
            try{
                string result=await Task.Run(()=>engine.Draft(original,from,to));
                if(done || token!=revision || !Ready || original!=input.Text)return;
                if(String.IsNullOrWhiteSpace(result) || result==original){info.Text="未得到译文，请检查语言";return;}
                output.Text=result;
                copy.IsEnabled=true;
                paste.IsEnabled=identity!=null && target!=null && target.Alive;
                info.Text=paste.IsEnabled?"请核对，再粘贴":"可复制，回到聊天窗口手动粘贴";
            }catch{if(!done && token==revision)info.Text="翻译失败，请修改后重试";}
        }
        public async void Open(Box anchor,IntPtr external){
            targetHwnd=external;
            target=new ChatWindow(external);
            if(target.Foreground){
                var job=Task.Run(()=>target.PasteIdentity());
                if(await Task.WhenAny(job,Task.Delay(320))==job && job.Status==TaskStatus.RanToCompletion)
                    identity=job.Result;
            }
            if(done)return;
            if(Win.GetForegroundWindow()!=external){Close();return;}
            var middle=Win.Center(anchor);var area=Forms.Screen.FromPoint(middle).WorkingArea;
            double k=Math.Min(Win.Scale(middle),Math.Min((area.Width-18)/401.0,(area.Height-18)/384.0));
            int w=Win.Px(401*k),h=Win.Px(384*k);
            int x=anchor.Left-6-w>=area.Left?anchor.Left-6-w:anchor.Right+6;
            Present(Win.Inside(new Box(x,middle.Y-h/2,w,h),area,6));
            Activate();input.Focus();Keyboard.Focus(input);
        }
        async void Commit(bool requestPaste){
            if(done || pasting || !IsActive || !copy.IsEnabled || String.IsNullOrWhiteSpace(output.Text))return;
            if(requestPaste && !paste.IsEnabled)return;
            string value=output.Text;
            var data=ManualPaste.PrivateText(value);
            try{Clipboard.SetDataObject(data,!requestPaste);}
            catch{info.Text="剪贴板正忙，请稍后重试";return;}
            uint number=ManualPaste.GetClipboardSequenceNumber();
            if(!requestPaste){info.Text="已复制，可返回聊天窗口粘贴";return;}
            if(!ManualPaste.StillOurs(data,number)){info.Text="剪贴板已变化，已取消粘贴";return;}
            pasting=true;copy.IsEnabled=paste.IsEnabled=false;
            Hide();
            try{
                if(target.Alive)ManualPaste.SetForegroundWindow(targetHwnd);
                await Task.Delay(92);
                if(!done && target.Foreground){
                    var job=Task.Run(()=>target.PasteIdentity());
                    if(await Task.WhenAny(job,Task.Delay(310))==job && !done && job.Status==TaskStatus.RanToCompletion)
                        accepted=ManualPaste.StillOurs(data,number) && ManualPaste.Request(target,identity,job.Result,number);
                }
            }catch{accepted=false;}
            if(done)return;
            string note=accepted?"已请求粘贴，请核对后手动发送":
                number==ManualPaste.GetClipboardSequenceNumber()?"已复制，请在原输入框手动粘贴":"剪贴板已变化，已取消粘贴";
            Close();if(Finished!=null)Finished(note);
        }
    }
}
