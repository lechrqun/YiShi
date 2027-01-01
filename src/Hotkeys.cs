// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Media;
using U=YiShi.StudioUI;
using Box=System.Drawing.Rectangle;

namespace YiShi {
    // Low byte = virtual key. High byte = MOD_ALT, MOD_CONTROL, MOD_SHIFT.
    internal static class Hotkeys {
        internal static int[] Defaults(){return "TRHLIUJSC".Select(k=>0x300+(int)k).ToArray();}
        internal static bool Valid(int value){
            int m=value>>8, k=value&255;
            if(value==0)return true;
            if(m<0 || m>7)return false;
            if(k>=112 && k<=122)return true; // F12 is reserved by Windows
            return (m&3)!=0 && ((k>=65&&k<=90)||(k>=48&&k<=57)||
                (k>=96&&k<=107)||k==109||k==110||k==111||(k>=186&&k<=192)||
                (k>=219&&k<=222)||k==32||(k>=33&&k<=40)||k==45||k==46);
        }
        internal static string KeyName(int k){
            if(k>=112&&k<=122)return "F"+(k-111);
            if(k>=96&&k<=105)return "Num "+(k-96);
            if(k>=186&&k<=192)return ";=,-./\u0060"[k-186].ToString();
            if(k>=219&&k<=222)return "[\\]'"[k-219].ToString();
            if(k>=32&&k<=40)return new[]{"空格","PgUp","PgDn","End","Home","←","↑","→","↓"}[k-32];
            switch(k){case 45:return "Ins";case 46:return "Del";case 106:return "Num ×";case 107:return "Num +";
                case 109:return "Num -";case 110:return "Num .";case 111:return "Num /";}
            return k==0?"选按键":((char)k).ToString();
        }
        internal static void Validate(Options opt){
            var a=opt.Shortcuts;
            if(a!=null && a.Length==7)opt.Shortcuts=a=a.Concat(Defaults().Skip(7).Select(v=>a.Contains(v)?0:v)).ToArray();
            if(a==null || a.Length!=9 || a.Any(x=>!Valid(x)) ||
               a.Where(x=>x!=0).GroupBy(x=>x).Any(g=>g.Count()>1))opt.Shortcuts=Defaults();
        }
        internal static string Name(int value){
            if(value==0)return "未设置";
            int k=value&255;
            return ((value&512)!=0?"Ctrl + ":"")+((value&256)!=0?"Alt + ":"")+((value&1024)!=0?"Shift + ":"")+
                KeyName(k);
        }
    }

    // Own keyboard focus only while the user edits a shortcut. This avoids
    // hooks and prevents typing into the window under the settings palette.
    internal sealed class ShortcutEditor : FloatWindow {
        internal int Choice;
        readonly TextBlock notice,prompt;
        readonly Func<int,string> apply;
        readonly StackPanel slots,keyboard;
        readonly Button save;
        int selected;
        static readonly int[] masks={2,1,4};
        static string Mod(int mask){return mask==2?"Ctrl":mask==1?"Alt":"Shift";}
        static StackPanel Row(){return new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center};}
        internal ShortcutEditor(string title,int initial,int standard,int[] suggestions,Func<int,string> set):base(false,true){
            Title=I18n.T("一式 · 设置快捷键");Choice=initial;apply=set;
            notice=U.T("",12.5,U.Warn);notice.Height=24;
            prompt=U.Line("",12.8,U.Soft);prompt.TextAlignment=TextAlignment.Center;
            var header=U.Row(new UIElement[]{U.Line("修改快捷键    /    "+title,17,U.Main,true),U.Btn("",Close,"ghost","close",31)},0,32);
            slots=Row();keyboard=U.Stack();
            var picks=U.Row(suggestions.Select(candidate=>(UIElement)U.Btn(Hotkeys.Name(candidate),delegate{Pick(candidate);},"",null,33,12.4)).ToArray());
            foreach(FrameworkElement b in picks.Children)b.Margin=new Thickness(3,0,3,0);
            save=U.Btn("保存",Commit,"primary");
            var changes=U.Row(new UIElement[]{U.Btn("恢复默认",delegate{Pick(standard);}),null,U.Btn("清除",delegate{Pick(0);}),null,
                U.Btn("取消",Close,"ghost"),null,save},103,6,74,100,76,6,0);
            var body=U.Stack(header,U.Gap(7),U.Line("先点上方要换的键，再点下方键盘。也可以直接按下新的组合键。",13,U.Soft),
                U.Gap(9),U.B(U.Stack(slots,U.Gap(6),prompt),U.Quiet,10,10),U.Gap(8),keyboard,U.Gap(8),
                U.Line("也可以选推荐组合",12.5,U.Soft,true),U.Gap(5),picks,U.Gap(6),notice,changes);
            var outer=U.B(body,U.Card,15,18,U.BorderInk);outer.Width=572;outer.Height=531;
            Content=new Viewbox{Child=outer};PreviewKeyDown+=Read;Refresh();
        }
        Button Cap(string text,int width,Action click,string kind,string code,bool top=false){
            var b=U.Btn(text,click,kind,null,top?36:30,top?14:12.6);b.Margin=new Thickness(2);b.Width=width;b.Padding=new Thickness(1);
            b.Tag=code;return b;
        }
        void Select(int mask){selected=mask;Refresh();}
        internal void ReplaceModifier(int bit){
            int m=Choice>>8;
            if(selected>0){
                m&=~selected;
                if(bit!=selected)m|=bit;
            }else if(selected<0)m|=bit;
            else m^=bit;
            Choice=(m<<8)|(Choice&255);Select(0);
        }
        internal void ReplaceMain(int k){
            if(!Hotkeys.Valid(0x300|k)){notice.Text="此键不能作为主键。请使用下方键盘或数字小键盘。";return;}
            Choice=(Choice&0x700)|k;Select(0);
        }
        void Refresh(){
            int m=Choice>>8,k=Choice&255;slots.Children.Clear();keyboard.Children.Clear();
            foreach(int bit in masks)if((m&bit)!=0){
                int now=bit;
                slots.Children.Add(Cap(Mod(bit),77,delegate{Select(now);},selected==bit?"primary":"muted","slot."+bit,true));
            }
            if(m!=7)slots.Children.Add(Cap("＋ 修饰键",87,delegate{Select(-1);},selected<0?"primary":"muted","slot.add",true));
            slots.Children.Add(Cap(Hotkeys.KeyName(k),95,delegate{Select(0);},selected==0?"primary":"muted","slot.key",true));
            prompt.Text=selected>0?"选择 Ctrl、Alt 或 Shift 替换它，点相同键可移除":selected<0?"点 Ctrl、Alt 或 Shift 添加修饰键":"更换主键会保留其余按键。F1 至 F11 可单独使用。";
            foreach(var keys in new[]{Enumerable.Range(112,11).ToArray(),new[]{49,50,51,52,53,54,55,56,57,48,189,187},
                "QWERTYUIOP".Select(c=>(int)c).Concat(new[]{219,221}).ToArray(),
                "ASDFGHJKL".Select(c=>(int)c).Concat(new[]{186,222,220}).ToArray(),
                "ZXCVBNM".Select(c=>(int)c).Concat(new[]{188,190,191,38,46}).ToArray()}){
                var row=Row();
                foreach(int vk in keys){int n=vk;row.Children.Add(Cap(Hotkeys.KeyName(n),keys.Length==11?44:40,delegate{ReplaceMain(n);},k==vk?"active":"","vk."+n));}
                keyboard.Children.Add(row);
            }
            var last=Row();keyboard.Children.Add(last);
            foreach(int bit in masks){
                int now=bit;last.Children.Add(Cap(Mod(bit),64,delegate{ReplaceModifier(now);},(m&bit)!=0?"active":"","mod."+bit));
            }
            foreach(int vk in new[]{32,36,35,37,40,39}){
                int n=vk;last.Children.Add(Cap(Hotkeys.KeyName(n),vk==32?78:45,delegate{ReplaceMain(n);},k==n?"active":"","vk."+n));
            }
            save.IsEnabled=Hotkeys.Valid(Choice);
            notice.Text=save.IsEnabled?(Choice==0?"保存后将停用这一项快捷键。":""):(k==0?"请选择一个主键。":"为避免影响打字，普通按键需要搭配 Ctrl 或 Alt。");
        }
        internal void Pick(int value){
            if(!Hotkeys.Valid(value)){notice.Text="此组合会影响打字或已由系统保留。";return;}
            Choice=value;Select(0);
        }
        void Commit(){if(save.IsEnabled){string result=apply(Choice);if(result==null)Close();else notice.Text=result;}}
        void Read(object sender,KeyEventArgs args){
            Key key=args.Key==Key.System?args.SystemKey:args.Key==Key.ImeProcessed?args.ImeProcessedKey:args.Key;
            if(key==Key.Tab)return;
            args.Handled=true;
            if(args.IsRepeat)return;
            if(key==Key.Escape){Close();return;}
            if(key==Key.Enter){if(Keyboard.FocusedElement is Button){
                ((Button)Keyboard.FocusedElement).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));return;}
                Commit();return;}
            int vk=KeyInterop.VirtualKeyFromKey(key);
            if(vk>=160 && vk<=165){if(selected!=0)ReplaceModifier(vk<162?4:vk<164?2:1);return;}
            var mods=Keyboard.Modifiers;
            if((mods&ModifierKeys.Windows)!=0){notice.Text="Windows 键组合由系统保留";return;}
            if(mods==ModifierKeys.None)ReplaceMain(vk);
            else Pick(((int)mods<<8)|vk);
        }
        internal void Open(Palette parent){
            Owner=parent;var b=parent.Bounds;
            double scale=Math.Min(b.Width/766.0,b.Height/590.0);
            int w=Win.Px(572*scale),h=Win.Px(531*scale);
            IsVisibleChanged+=delegate{if(IsVisible)Focus();};
            Present(new Box(b.Left+(b.Width-w)/2,b.Top+(b.Height-h)/2,w,h));
            Activate();Keyboard.Focus(this);
        }
    }
    internal sealed partial class Controller {
        ShortcutEditor editing;
        bool Register(int id,int value){
            if(value==0 || !hotkeysEnabled)return true;
            if(!Win.RegisterHotKey(Wand.Hwnd,id,0x4000U|(uint)(value>>8),(uint)(value&255)))return false;
            Menu.Face.Keys.Add(id);return true;
        }
        void Free(int id){
            if(Menu.Face.Keys.Remove(id))Win.UnregisterHotKey(Wand.Hwnd,id);
        }
        void BindKeys(){
            for(int i=1;i<=7;i++)if(i!=6)Register(i,Opt.Shortcuts[i-1]);
            BindTools();
            WriterChanged(null);
        }
        void BindTools(){
            for(int i=8;i<=9;i++){
                if(On && hotkeysEnabled){if(!Menu.Face.Keys.Contains(i))Register(i,Opt.Shortcuts[i-1]);}
                else Free(i);
            }
        }
        internal string Remap(int id,int value){
            if(id<1 || id>9 || !Hotkeys.Valid(value))return "无效的快捷键";
            int index=Array.IndexOf(Opt.Shortcuts,value);
            if(value!=0 && index>=0 && index!=id-1)return "已用于「"+PaletteFace.actionNames[index]+"」";
            int old=Opt.Shortcuts[id-1];bool had=Menu.Face.Keys.Contains(id);
            Free(id);
            if(!Register(id,value)){
                if(had)Register(id,old);
                return "系统或其他应用已占用，请换一组按键";
            }
            Opt.Shortcuts[id-1]=value;
            BindTools();WriterChanged(null);Save();Sync();return null;
        }
        internal int[] Suggestions(int id){
            int key=Hotkeys.Defaults()[id-1]&255;
            var options=new[]{0x300+key,0x600+key,0x700+key,0x500+key,0x300+111+id,0x600+111+id,0x700+111+id};
            return options.Concat(Enumerable.Range(112,11).Select(k=>k+0x700)).Distinct().Where(v=>{
                if(Opt.Shortcuts.Contains(v))return false;
                if(!hotkeysEnabled)return true;
                if(!Win.RegisterHotKey(Wand.Hwnd,32,0x4000U|(uint)(v>>8),(uint)(v&255)))return false;
                Win.UnregisterHotKey(Wand.Hwnd,32);return true;
            }).Take(3).ToArray();
        }
        void EditShortcut(int id){
            if(editing!=null || id<1 || id>9)return;
            var window=new ShortcutEditor(PaletteFace.actionNames[id-1],Opt.Shortcuts[id-1],Hotkeys.Defaults()[id-1],Suggestions(id),v=>Remap(id,v));
            editing=window;Menu.BusyEditor=true;Menu.Face.IsEnabled=false;
            window.Closed+=delegate{
                editing=null;Menu.Face.IsEnabled=true;Menu.EndEditor();Sync();if(desk!=null)desk.RefreshShortcutSettings();
            };
            window.Deactivated+=delegate{if(window.IsVisible)window.Close();};
            window.Open(Menu);
        }
    }
}
