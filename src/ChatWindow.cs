// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Automation;

namespace YiShi {
    internal sealed class DraftField {
        public string Id,Value;
        public Func<string,bool> Replace;
        public DraftField(string id,string value,Func<string,bool> replace){Id=id;Value=value;Replace=replace;}
    }
    internal interface IChatWindow {
        bool Alive {get;}
        bool Foreground {get;}
        DraftField Read(string boundId,out string issue);
    }

    // This adapter only runs for a window explicitly chosen by the user. It
    // never reads the clipboard, hooks a keyboard or synthesizes a keystroke.
    internal sealed class ChatWindow:IChatWindow {
        [StructLayout(LayoutKind.Sequential)]
        struct GuiInfo {
            public int size,flags;
            public IntPtr active,focus,capture,menuOwner,moveSize,caret;
            public Win.RECT caretRect;
        }
        [DllImport("user32.dll")] static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr h);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out uint pid);
        [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint id,ref GuiInfo info);
        [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr h,uint mode);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr h,StringBuilder text,int len);
        [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetWindowLong(IntPtr h,int index);
        [DllImport("user32.dll",EntryPoint="SendMessageTimeoutW",CharSet=CharSet.Unicode)]
        static extern IntPtr Message(IntPtr h,uint m,IntPtr wp,IntPtr lp,uint flags,uint timeout,out IntPtr output);
        [DllImport("user32.dll",EntryPoint="SendMessageTimeoutW",CharSet=CharSet.Unicode)]
        static extern IntPtr ReadText(IntPtr h,uint m,IntPtr wp,StringBuilder text,uint flags,uint timeout,out IntPtr output);
        [DllImport("user32.dll",EntryPoint="SendMessageTimeoutW",CharSet=CharSet.Unicode)]
        static extern IntPtr WriteText(IntPtr h,uint m,IntPtr wp,string text,uint flags,uint timeout,out IntPtr output);
        const string Other="请回到已绑定的输入框",Wait="等待聊天输入框",Unsupported="此输入框不支持直接替换",Blocked="已跳过敏感或只读输入框";
        const uint SafeFlags=0x0002|0x0001;
        const uint MaxWait=180;
        readonly IntPtr window;
        readonly uint pid,thread;
        static readonly uint Self=(uint)Process.GetCurrentProcess().Id;
        // A label check complements, but never replaces, IsPassword.
        static readonly Regex ProtectedLabel=new Regex(@"pass(word|code)|passphrase|credential|secret|security.?code|one.?time|verification|验证码|密码|密钥|口令|信用卡|card.?number|驗證碼|密碼|通行码|動態碼|动态码|安全码|安全碼|支付码|支付碼|otp|two.?factor|2fa|pin.?code|\bpin\b|authenticator|cvv|cvc.?code|iban|\bpassword\b|address.?bar|omnibox|搜索|查找|search|网址|地址栏|urlbar|browser.?address|検索|パスワード|認証コード|검색|비밀번호|인증번호|recherche|mot.?de.?passe|suche|passwort|buscar|contraseña|pesquisar|senha|cerca|parola.?d.?ordine|поиск|пароль|пошук|zoeken|wachtwoord|arama|şifre|szukaj|hasło",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
#if DEV
        internal IntPtr Fixture=IntPtr.Zero;
        internal bool FixtureNeedsFocus=false;
        internal bool AllowFixture {get{return Fixture!=IntPtr.Zero && pid==Self;}}
#endif
        internal static bool PrivateField(string tag){return ProtectedLabel.IsMatch(tag??"");}
        static bool BlockedEdit(AutomationElement element){
            var i=element.Current;
            return i.IsPassword || !i.IsEnabled || i.IsOffscreen ||
                PrivateField((i.AutomationId??"")+" "+(i.Name??"")+" "+(i.ClassName??""));
        }
        static bool ProtectedNative(IntPtr handle){
            try{return BlockedEdit(AutomationElement.FromHandle(handle));}
            catch{return true;}
        }
        public ChatWindow(IntPtr handle){
            window=handle;thread=GetWindowThreadProcessId(window,out pid);
        }
        public bool Alive {
            get{
                if(window==IntPtr.Zero || thread==0 || !IsWindow(window) || window==Win.GetDesktopWindow() || window==Win.GetShellWindow())return false;
#if DEV
                if(AllowFixture)return true;
#endif
                uint process;return pid!=Self && pid!=0 && GetWindowThreadProcessId(window,out process)==thread && pid==process;
            }
        }
        public bool Foreground{
            get{
#if DEV
                if(AllowFixture)return !FixtureNeedsFocus || Win.GetForegroundWindow()==window;
#endif
                return Alive && Win.GetForegroundWindow()==window;
            }
        }
        IntPtr Focus(){
#if DEV
            if(AllowFixture && !FixtureNeedsFocus)return Fixture;
#endif
            var info=new GuiInfo{size=Marshal.SizeOf(typeof(GuiInfo))};
            if(!Foreground || !GetGUIThreadInfo(thread,ref info) || info.focus==IntPtr.Zero || GetAncestor(info.focus,2)!=window)return IntPtr.Zero;
            return info.focus;
        }
        static string ClassOf(IntPtr h){
            var b=new StringBuilder(130);GetClassName(h,b,b.Capacity);return b.ToString();
        }
        static bool NativeEdit(string type){
            return type.Equals("Edit",StringComparison.OrdinalIgnoreCase) ||
                   type.StartsWith("RichEdit",StringComparison.OrdinalIgnoreCase) ||
                   type.StartsWith("WindowsForms10.EDIT.",StringComparison.OrdinalIgnoreCase) ||
                   type.StartsWith("WindowsForms10.RichEdit",StringComparison.OrdinalIgnoreCase);
        }
        static int Number(IntPtr h,uint message){
            IntPtr result;
            if(Message(h,message,IntPtr.Zero,IntPtr.Zero,SafeFlags,MaxWait,out result)==IntPtr.Zero)return -1;
            return unchecked((int)result.ToInt64());
        }
        static bool Writable(IntPtr h){
            // Reject ES_PASSWORD, ES_READONLY, disabled controls and custom
            // password characters before asking for any text.
            return Win.IsWindowVisible(h) && IsWindowEnabled(h) && (GetWindowLong(h,-16)&0x820)==0 && Number(h,0xD2)==0;
        }
        static bool NativeValue(IntPtr h,out string value){
            value=null;
            int n=Number(h,0xE);
            if(n<0 || n>DraftSession.MaxLength)return false;
            int selection=Number(h,0xb0);
            if(selection<0 || (selection&65535)!=(selection>>16))return false;
            var text=new StringBuilder(n+2);IntPtr got;
            if(ReadText(h,0xD,new IntPtr(n+2),text,SafeFlags,MaxWait,out got)==IntPtr.Zero)return false;
            value=text.ToString();return got.ToInt64()==value.Length && value.Length<=n;
        }
        DraftField Native(IntPtr h,string expected,out string issue){
            string id="native/"+h.ToInt64();
            if(expected!="" && expected!=id){issue=Other;return null;}
            if(!Writable(h)){issue=Blocked;return null;}
            // A native handle can be reused by an editor which changes role.
            // Recheck the provider before reading, and again before committing.
            if(ProtectedNative(h)){issue=Blocked;return null;}
            if(!Foreground || Focus()!=h){issue=Other;return null;}
            string text;
            if(!NativeValue(h,out text)){issue="等待短文本或取消选区";return null;}
            issue="";
            return new DraftField(id,text,delegate(string translated){
                string latest;IntPtr result;
                if(!Foreground || Focus()!=h || !Writable(h) || ProtectedNative(h) || !NativeValue(h,out latest) || latest!=text || Focus()!=h || !Foreground)return false;
                if(WriteText(h,0xC,IntPtr.Zero,translated,SafeFlags,400,out result)==IntPtr.Zero || result==IntPtr.Zero)return false;
                if(Focus()==h && Foreground){
                    var pos=new IntPtr(translated.Length);
                    Message(h,0xB1,pos,pos,SafeFlags,MaxWait,out result);
                }
                return true;
            });
        }
        internal static IntPtr FocusOn(IntPtr top){
            uint process;
            var info=new GuiInfo{size=Marshal.SizeOf(typeof(GuiInfo))};
            uint tid=GetWindowThreadProcessId(top,out process);
            if(tid==0 || !GetGUIThreadInfo(tid,ref info) || info.focus==IntPtr.Zero || GetAncestor(info.focus,2)!=top)return IntPtr.Zero;
            return info.focus;
        }
        // Reproduce the text insertion event of a keyboard, without routing
        // keys through the system. No control code (not even CR) is accepted.
        internal static bool Insert(IntPtr top,IntPtr h,string text,Func<bool> sameEditor=null){
            if(h==IntPtr.Zero || String.IsNullOrEmpty(text) || text.Length>1200 || Regex.IsMatch(text,@"[\p{Cc}\u2028\u2029]"))return false;
            if(NativeEdit(ClassOf(h)) && !Writable(h))return false;
            IntPtr got;
            foreach(char c in text){
                // Different web controls can share one render-host handle.
                if(sameEditor!=null && !sameEditor())return false;
                if(Win.GetForegroundWindow()!=top || FocusOn(top)!=h)return false;
                if(Message(h,0x0102,new IntPtr(c),new IntPtr(1),SafeFlags,220,out got)==IntPtr.Zero)return false;
            }
            return true;
        }
        static bool SelectionIsActive(AutomationElement edit){
            object p;
            if(!edit.TryGetCurrentPattern(TextPattern.Pattern,out p))return false;
            var pattern=(TextPattern)p;
            if(pattern.SupportedTextSelection==SupportedTextSelection.None)return false;
            var selected=pattern.GetSelection();
            foreach(var r in selected){
                if(r.CompareEndpoints(System.Windows.Automation.Text.TextPatternRangeEndpoint.Start,r,System.Windows.Automation.Text.TextPatternRangeEndpoint.End)!=0)return true;
            }
            return false;
        }
        DraftField Editable(AutomationElement edit,TextPattern pattern,string id,out string issue){
            issue=Unsupported;
            var range=pattern.DocumentRange;
            object readOnly=range.GetAttributeValue(TextPattern.IsReadOnlyAttribute);
            if(!(readOnly is bool) || (bool)readOnly || edit.Current.IsPassword || !edit.Current.HasKeyboardFocus)return null;
            if(SelectionIsActive(edit)){issue="请先取消文字选区";return null;}
            IntPtr h=FocusOn(window);
            if(h==IntPtr.Zero || !Foreground)return null;
            string text=range.GetText(DraftSession.MaxLength+1);
            if(text==null || text.Length>DraftSession.MaxLength){issue="只处理短消息";return null;}
            issue="";
            return new DraftField(id,text,delegate(string translated){
                // Direct SetValue silently bypasses the editor's input event in
                // Chromium contenteditable elements. Select the exact editable
                // range instead, and deliver printable text only to its HWND.
                if(String.IsNullOrWhiteSpace(translated) || translated.Length>1200 || Regex.IsMatch(translated,@"[\p{Cc}\u2028\u2029]"))return false;
                if(!Foreground || h!=FocusOn(window) || !edit.Current.HasKeyboardFocus || BlockedEdit(edit) || SelectionIsActive(edit))return false;
                var current=pattern.DocumentRange;
                if(current.GetText(DraftSession.MaxLength+1)!=text || !Object.Equals(current.GetAttributeValue(TextPattern.IsReadOnlyAttribute),false))return false;
                if(!Foreground || h!=FocusOn(window) || !edit.Current.HasKeyboardFocus)return false;
                current.Select();
                if(!Foreground || h!=FocusOn(window) || !edit.Current.HasKeyboardFocus)return false;
                for(int i=0;i<10;i++){
                    if(!Foreground || h!=FocusOn(window) || !edit.Current.HasKeyboardFocus || edit.Current.IsPassword)return false;
                    var ranges=pattern.GetSelection();
                    if(ranges.Length==1 && ranges[0].GetText(DraftSession.MaxLength+1)==text)
                        return Insert(window,h,translated,delegate{
                            // Focus may move within a single browser tab.
                            return Foreground && edit.Current.HasKeyboardFocus && !BlockedEdit(edit);
                        });
                    System.Threading.Thread.Sleep(14);
                }
                return false;
            });
        }
        internal DraftField Accessible(AutomationElement edit,string expected,bool fixture,out string issue){
            issue=Wait;if(edit==null || !Foreground)return null;
            var current=edit.Current;
            if(current.IsPassword || !current.IsEnabled || !current.IsKeyboardFocusable || current.IsOffscreen){issue=Blocked;return null;}
            if(!fixture && !current.HasKeyboardFocus)return null;
            if(current.ControlType!=ControlType.Edit && current.ControlType!=ControlType.Document &&
               current.ControlType!=ControlType.Group && current.ControlType!=ControlType.Pane)return null;
            if(current.AutomationId=="RootWebArea")return null;
            if((uint)current.ProcessId!=pid){
                // Some web renderers supply an element through a child process.
                // Accept it only if the accessible parent chain reaches this HWND.
                AutomationElement up=edit;bool belongs=false;
                for(int i=0;i<24 && up!=null;i++){
                    int h=up.Current.NativeWindowHandle;
                    if(h!=0 && GetAncestor(new IntPtr(h),2)==window){belongs=true;break;}
                    up=TreeWalker.ControlViewWalker.GetParent(up);
                }
                if(!belongs){issue=Other;return null;}
            }
            string id="uia/"+String.Join(".",edit.GetRuntimeId());
            if(expected!="" && id!=expected){issue=Other;return null;}
            if(ProtectedLabel.IsMatch((current.AutomationId??"")+" "+(current.Name??"")+" "+(current.ClassName??""))){issue=Blocked;return null;}
            object raw;
            bool hasValue=edit.TryGetCurrentPattern(ValuePattern.Pattern,out raw);
            object tp;
            if((current.FrameworkId=="Chrome" || !hasValue) && edit.TryGetCurrentPattern(TextPattern.Pattern,out tp)){
                var candidate=Editable(edit,(TextPattern)tp,id,out issue);
                if(candidate!=null || !hasValue || current.FrameworkId=="Chrome")return candidate;
            }
            if(!hasValue){issue=Unsupported;return null;}
            var pattern=(ValuePattern)raw;
            if(pattern.Current.IsReadOnly){issue=Blocked;return null;}
            if(SelectionIsActive(edit)){issue="请先取消文字选区";return null;}
            if(!Foreground || (!fixture && !edit.Current.HasKeyboardFocus))return null;
            string text=pattern.Current.Value;
            if(text==null || text.Length>DraftSession.MaxLength){issue="只处理短消息";return null;}
            issue="";
            return new DraftField(id,text,delegate(string translated){
                if(!Foreground || (!fixture && !edit.Current.HasKeyboardFocus) || BlockedEdit(edit) ||
                   pattern.Current.IsReadOnly || pattern.Current.Value!=text || SelectionIsActive(edit))return false;
                if(!Foreground || (!fixture && !edit.Current.HasKeyboardFocus))return false;
                pattern.SetValue(translated);return true;
            });
        }
        // The manual pad does not retrieve a draft. Only the focus identity
        // and protection flags are compared across the explicit paste action.
        internal string PasteIdentity(){
            if(!Foreground)return null;
            IntPtr focus=Focus();
            if(focus==IntPtr.Zero || !IsWindowEnabled(focus))return null;
            var cls=ClassOf(focus);
            if(NativeEdit(cls) && !Writable(focus))return null;
            try{
                var e=AutomationElement.FocusedElement;
#if DEV
                if(AllowFixture)e=AutomationElement.FromHandle(focus);
#endif
                if(e==null)return null;
                var cur=e.Current;
                string tag=(cur.AutomationId??"")+" "+(cur.Name??"")+" "+(cur.ClassName??"");
                if(cur.IsPassword || !cur.IsEnabled || cur.IsOffscreen || PrivateField(tag))return null;
                if(!cur.IsKeyboardFocusable || cur.AutomationId=="RootWebArea")return null;
#if DEV
                if(!AllowFixture && !cur.HasKeyboardFocus)return null;
#else
                if(!cur.HasKeyboardFocus)return null;
#endif
                if(cur.ControlType==ControlType.Button || cur.ControlType==ControlType.MenuItem ||
                   cur.ControlType==ControlType.Hyperlink || cur.ControlType==ControlType.CheckBox ||
                   cur.ControlType==ControlType.ListItem || cur.ControlType==ControlType.TabItem)return null;
                object value;
                if(e.TryGetCurrentPattern(ValuePattern.Pattern,out value)){
                    if(((ValuePattern)value).Current.IsReadOnly)return null;
                }else if(e.TryGetCurrentPattern(TextPattern.Pattern,out value)){
                    if(!Object.Equals(((TextPattern)value).DocumentRange.GetAttributeValue(TextPattern.IsReadOnlyAttribute),false))return null;
                }else if(!NativeEdit(cls) && cur.ControlType!=ControlType.Edit)return null;
                if(SelectionIsActive(e))return null;
                if(!Foreground || Focus()!=focus)return null;
                return focus.ToInt64()+"/"+cur.ProcessId+"/"+String.Join(".",e.GetRuntimeId());
            }catch{return null;}
        }
        public DraftField Read(string expected,out string issue){
            issue=Wait;
            if(!Foreground)return null;
            try{
                var h=Focus();
                if(h!=IntPtr.Zero && NativeEdit(ClassOf(h)))return Native(h,expected,out issue);
                return Accessible(AutomationElement.FocusedElement,expected,false,out issue);
            }catch(Exception){issue=Unsupported;return null;}
        }
    }
}
