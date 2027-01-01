// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Threading;
using Box=System.Drawing.Rectangle;
using Pt=System.Drawing.Point;
using Condition=System.Windows.Automation.Condition;

namespace YiShi {
    // Physical desktop coordinates. Only rectangles cross the UIA boundary.
    // The screen reader never asks for an edit's contents, selection or name.
    internal sealed class EditMap {
        internal static readonly EditMap Empty=new EditMap(new Box[0],new Box[0],Box.Empty);
        internal readonly Box[] Bounds,Active;
        internal readonly Box Composer;
        internal EditMap(Box[] all,Box[] active,Box search){Bounds=all;Active=active;Composer=search;}
        internal EditMap Including(Box extra){
            if(extra.Width<2 || extra.Height<2)return this;
            return new EditMap(Bounds.Concat(new[]{extra}).ToArray(),Active.Concat(new[]{extra}).ToArray(),Composer);
        }
        internal bool Same(EditMap other){
            return other!=null && Composer==other.Composer && Bounds.SequenceEqual(other.Bounds) && Active.SequenceEqual(other.Active);
        }
        internal bool Blocks(Box area,Box label){
            label.Offset(area.X,area.Y);
            foreach(Box skip in Bounds)if(skip.IntersectsWith(label))return true;
            return false;
        }
        internal static Box Local(Box screen,Box box){
            Box r=Box.Intersect(box,screen);
            if(r.IsEmpty)return Box.Empty;r.Offset(-screen.Left,-screen.Top);return r;
        }
    }

    // Geometry discovery is independent of the opt-in draft writer. Check
    // native focus and IME windows on the dispatcher, query accessibility on
    // a single background worker so a slow provider cannot freeze the UI.
    internal sealed class EditGuard:IDisposable {
        [StructLayout(LayoutKind.Sequential)]struct Info {
            public int cb,flags;
            public IntPtr active,focus,capture,menuOwner,moveSize,caret;
            public Win.RECT caretRect;
        }
        delegate bool Visitor(IntPtr hwnd,IntPtr state);
        [DllImport("user32.dll")]static extern bool EnumWindows(Visitor callback,IntPtr context);
        [DllImport("user32.dll")]static extern bool EnumChildWindows(IntPtr parent,Visitor callback,IntPtr context);
        [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr handle,out uint process);
        [DllImport("user32.dll")]static extern bool GetGUIThreadInfo(uint thread,ref Info info);
        [DllImport("user32.dll")]static extern bool ClientToScreen(IntPtr h,ref Pt point);
        [DllImport("user32.dll")]static extern IntPtr GetAncestor(IntPtr h,int flags);
        [DllImport("user32.dll")]static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder s,int capacity);
        [DllImport("dwmapi.dll")]static extern int DwmGetWindowAttribute(IntPtr h,int name,out int value,int size);
        static readonly int Self=Process.GetCurrentProcess().Id;
        static string Class(IntPtr h){
            if(h==IntPtr.Zero)return "";
            var s=new StringBuilder(160);GetClassName(h,s,s.Capacity);return s.ToString().ToLowerInvariant();
        }
        static bool Editor(string name){
            return name=="edit" || name.StartsWith("richedit") || name.StartsWith("windowsforms10.edit.") ||
                   name.StartsWith("windowsforms10.richedit") || name.StartsWith("windowsforms10.combobox.") || name=="scintilla" || name=="combobox" ||
                   name=="comboboxex32" || name=="notepadtexteditor" || name=="tedit" || name=="tmemo" ||
                   name=="textbox" || name=="textarea" || name=="passwordbox" || name=="richeditd2dpt";
        }
        static bool InputPanel(string name){
            return name.Contains("candidate") || name.StartsWith("imepad") || name.StartsWith("microsoft.ime") ||
                   name.Contains("inputwindow") || name=="mscanduiwindow" || name=="msctfime ui" ||
                   name.StartsWith("ciceroui") || name.Contains("pinyin") || name=="sohui_hostwnd";
        }
        // A transient gesture may dismiss the visual only if both taps
        // originated in the same non-editing control. No text is requested.
        internal static IntPtr SpaceFocus(IntPtr front){
            if(front==IntPtr.Zero || front!=Win.GetForegroundWindow())return IntPtr.Zero;
            uint pid;uint thread=GetWindowThreadProcessId(front,out pid);
            var info=new Info{cb=Marshal.SizeOf(typeof(Info))};
            if(thread==0 || !GetGUIThreadInfo(thread,ref info) || info.flags!=0 ||
               info.focus==IntPtr.Zero || info.caret!=IntPtr.Zero || info.menuOwner!=IntPtr.Zero ||
               info.active!=front || info.capture!=IntPtr.Zero)return IntPtr.Zero;
            string name=Class(info.focus);
            return name=="" || Editor(name) || InputPanel(name)?IntPtr.Zero:info.focus;
        }
        // Run off the dispatcher, once after a pair of taps. Custom
        // editors can host a WPF or browser input in a generic native pane.
        internal static bool PlainControl(){
            try{
                var e=AutomationElement.FocusedElement;
                if(e==null)return false;
                var type=e.Current.ControlType;
                if(e.Current.IsPassword || type==ControlType.Edit || type==ControlType.ComboBox ||
                   type==ControlType.Spinner || type==ControlType.MenuItem)return false;
                var locked=e.GetCurrentPropertyValue(ValuePattern.IsReadOnlyProperty,true);
                if(locked is bool)return (bool)locked;
                // A document with no read-only flag might be a rich text
                // editor. Keep user input in charge in ambiguous cases.
                return type!=ControlType.Document;
            }catch(Exception){return false;}
        }
        static readonly HashSet<string> Chats=new HashSet<string>(StringComparer.OrdinalIgnoreCase){
            "Claude","claude-desktop","ChatGPT","Codex","Slack","ms-teams","Teams","Discord","WeChat","Weixin",
            "QQ","Telegram","Lark","Feishu","DingTalk","WhatsApp","Signal","WXWork","WeCom","LINE"
        };
        static string App(uint pid){
            try{using(var process=Process.GetProcessById((int)pid))return process.ProcessName;}
            catch{return "";}
        }
        static Box Padded(Box r,int pad,Box area){
            if(r.Width<=1 || r.Height<=1)return Box.Empty;
            r.Inflate(pad,pad);return Box.Intersect(r,area);
        }
        static void Add(List<Box> list,Box r){
            if(r.Width<=1 || r.Height<=1)return;
            for(int j=list.Count-1;j>=0;j--){
                if(list[j].Contains(r))return;
                if(r.Contains(list[j]))list.RemoveAt(j);
            }
            list.Add(r);
        }
        static bool VisibleAt(IntPtr window,Box r){
            if(r.Width<2 || r.Height<2)return false;
            Pt mid=Win.Center(r);
            if(GetAncestor(Win.WindowFromPoint(mid),2)==window)return true;
            return GetAncestor(Win.WindowFromPoint(new Pt(r.Left+r.Width/7,mid.Y)),2)==window ||
                   GetAncestor(Win.WindowFromPoint(new Pt(r.Right-r.Width/7,mid.Y)),2)==window;
        }
        struct Region {
            public Box Rect;
            public bool Focus;
            public IntPtr Window;
        }
        sealed class Pick {
            public Box Area,Client;
            public IntPtr Handle;
            public bool Chat;
            public int Pad;
        }
        static Box Physical(Rect r){
            if(r.IsEmpty || !(r.Width>1 && r.Width<100000 && r.Height>1 && r.Height<100000) ||
               !(Math.Abs(r.X)<100000 && Math.Abs(r.Y)<100000))return Box.Empty;
            return Box.FromLTRB((int)Math.Floor(r.Left),(int)Math.Floor(r.Top),(int)Math.Ceiling(r.Right),(int)Math.Ceiling(r.Bottom));
        }
        static readonly AutomationProperty[] Request={
            AutomationElement.BoundingRectangleProperty,AutomationElement.ControlTypeProperty,
            AutomationElement.HasKeyboardFocusProperty,AutomationElement.IsPasswordProperty,
            AutomationElement.IsOffscreenProperty,AutomationElement.IsValuePatternAvailableProperty,
            AutomationElement.IsTextPatternAvailableProperty,AutomationElement.IsKeyboardFocusableProperty,
            ValuePattern.IsReadOnlyProperty
        };
        static Condition TypeIs(ControlType c){return new PropertyCondition(AutomationElement.ControlTypeProperty,c);}
        static readonly Condition Editors=new OrCondition(TypeIs(ControlType.Edit),TypeIs(ControlType.ComboBox),
            new PropertyCondition(AutomationElement.IsPasswordProperty,true),
            new AndCondition(new OrCondition(TypeIs(ControlType.Document),TypeIs(ControlType.Pane),
                                             TypeIs(ControlType.Group),TypeIs(ControlType.Custom)),
                new OrCondition(new PropertyCondition(AutomationElement.IsValuePatternAvailableProperty,true),
                    new AndCondition(new PropertyCondition(AutomationElement.IsKeyboardFocusableProperty,true),
                                     new PropertyCondition(AutomationElement.IsTextPatternAvailableProperty,true)))));
        static void Discover(Pick host,List<Region> found){
            try{
                var root=AutomationElement.FromHandle(host.Handle);
                if(root==null)return;
                var request=new CacheRequest{TreeScope=TreeScope.Element,AutomationElementMode=AutomationElementMode.None};
                foreach(var item in Request)request.Add(item);
                using(request.Activate()){
                    var elements=root.FindAll(TreeScope.Descendants,Editors);
                    foreach(AutomationElement e in elements){
                        try{
                            var info=e.Cached;
                            if(info.IsOffscreen)continue;
                            Box r=Physical(info.BoundingRectangle);
                            if(r.IsEmpty || !host.Area.IntersectsWith(r))continue;
                            bool definite=info.IsPassword || info.ControlType==ControlType.Edit || info.ControlType==ControlType.ComboBox;
                            if(!definite){
                                object locked=e.GetCachedPropertyValue(ValuePattern.IsReadOnlyProperty,true);
                                bool editable=locked is bool && !(bool)locked;
                                bool giant=r.Height>host.Client.Height*.66 && r.Width>host.Client.Width*.61;
                                if(!editable && (!info.IsKeyboardFocusable || giant || (locked is bool && (bool)locked)))continue;
                                if(giant && host.Chat && info.ControlType==ControlType.Document)continue;
                            }
                            var hit=Box.Intersect(r,host.Area);
                            if(!VisibleAt(host.Handle,hit))continue;
                            AddRegion(found,host,r,info.HasKeyboardFocus);
                        }catch(ElementNotAvailableException){}catch(InvalidOperationException){}
                        if(found.Count>=256)break;
                    }
                }
            }catch(Exception){/* The native and caret checks still run on inaccessible providers. */}
        }
        static void AddRegion(List<Region> found,Pick host,Box r,bool focus){
            Box part=Padded(r,host.Pad,host.Area);
            if(!part.IsEmpty)found.Add(new Region{Rect=part,Focus=focus,Window=host.Handle});
        }

        readonly DispatcherTimer clock=new DispatcherTimer(DispatcherPriority.Normal);
        readonly Stopwatch elapsed=Stopwatch.StartNew();
        List<Pick> hosts=new List<Pick>();
        List<Region> native=new List<Region>(),access=new List<Region>();
        readonly List<Box> panels=new List<Box>();
        Task<List<Region>> scan;
        int generation,version;
        Box area;
        long nextHosts,nextScan;
        IntPtr foreground,focus;
        volatile bool ready;
        internal volatile EditMap Current=EditMap.Empty;
        EditMap shown=EditMap.Empty;
        volatile EditMap observed=EditMap.Empty;
        internal Action<EditMap> Changed;
        internal void Observe(EditMap mask){
            if(!mask.Composer.IsEmpty)observed=mask;
        }
#if DEV
        // Tests must explicitly supply their private host. Never inspect a live
        // user's desktop as a side effect of running the automated test suite.
        internal IntPtr OnlyWindow;
        internal bool AsChat=false,SkipProvider;
#endif
        public EditGuard(){
            clock.Interval=TimeSpan.FromMilliseconds(60);
            clock.Tick+=delegate{Refresh();};
        }
        public void Begin(Box region){
            Stop();
#if DEV
            if(OnlyWindow==IntPtr.Zero)return;
#endif
            area=region;
            ready=false;nextHosts=nextScan=0;
            Refresh();clock.Start();
        }
        public void FirstFrame(CancellationToken cancel){
            var watch=Stopwatch.StartNew();
            while(!ready && watch.ElapsedMilliseconds<172){
                if(cancel.WaitHandle.WaitOne(8))cancel.ThrowIfCancellationRequested();
            }
        }
        public void Stop(){
            generation++;clock.Stop();ready=true;area=Box.Empty;
            hosts.Clear();access.Clear();native.Clear();panels.Clear();
            foreground=focus=IntPtr.Zero;
            observed=EditMap.Empty;Set(EditMap.Empty);
        }
        public void Dispose(){Stop();Changed=null;}
        void Set(EditMap value){
            if(!value.Same(Current))Current=value;
            var check=observed;
            if(!value.Composer.IsEmpty && check.Composer==value.Composer && check.Active.Length>0)
                value=value.Including(check.Active[check.Active.Length-1]);
            if(value.Same(shown))return;
            shown=value;
            if(Changed!=null)Changed(value);
        }
        static bool Usable(IntPtr h){
            if(h==IntPtr.Zero || !Win.IsWindowVisible(h) || IsIconic(h))return false;
            int cloak;
            return DwmGetWindowAttribute(h,14,out cloak,4)!=0 || cloak==0;
        }
        static bool Matches(Pick a,Pick b){
            return a.Handle==b.Handle && a.Client==b.Client && a.Area==b.Area;
        }
        void Hosts(){
            var found=new List<Pick>();var edits=new List<Region>();panels.Clear();
            EnumWindows(delegate(IntPtr h,IntPtr ignored){
#if DEV
                if(h!=OnlyWindow)return true;
#endif
                if(!Usable(h))return true;
                Box outer=Win.WindowBox(h),r=Box.Intersect(outer,area);
                if(r.Width<3 || r.Height<3)return true;
                uint pid;GetWindowThreadProcessId(h,out pid);
#if !DEV
                if(pid==Self)return true;
#endif
                string name=Class(h);
                if(name=="workerw" || name=="progman" || name=="shell_traywnd" || name=="shell_secondarytraywnd" ||
                   name=="tooltips_class32" || name=="sysshadow" || name=="ime")return true;
                int pad=Math.Max(3,Win.Px(4*Win.Scale(Win.Center(r))));
                string app=App(pid);
                if(InputPanel(name) || app.Equals("TextInputHost",StringComparison.OrdinalIgnoreCase) ||
                   app.Equals("TabTip",StringComparison.OrdinalIgnoreCase)){
                    if(r.Width<area.Width*.9 || r.Height<area.Height*.8)Add(panels,Padded(r,pad,area));
                    return true;
                }
                if(outer.Width<45 || outer.Height<14 || (found.Count>=6 && h!=foreground))return true;
                if(h!=foreground && !VisibleAt(h,r))return true;
                var host=new Pick{Handle=h,Area=area,Client=outer,Chat=Chats.Contains(app),Pad=pad};
#if DEV
                host.Chat=AsChat;
#endif
                if(h==foreground)found.Insert(0,host);else found.Add(host);
                EnumChildWindows(h,delegate(IntPtr child,IntPtr dummy){
                    if(!Win.IsWindowVisible(child) || !Editor(Class(child)))return true;
                    Box box=Win.WindowBox(child);
                    if(VisibleAt(h,Box.Intersect(r,box)))AddRegion(edits,host,box,child==focus);
                    return edits.Count<256;
                },IntPtr.Zero);
                return true;
            },IntPtr.Zero);
            if(found.Count!=hosts.Count || !found.Zip(hosts,Matches).All(b=>b)){
                generation++;nextScan=0;
                access.RemoveAll(e=>!found.Any(cur=>cur.Handle==e.Window && hosts.Any(prev=>Matches(cur,prev))));
            }
            hosts=found;native=edits;
        }
        void ReadProvider(long now){
            if(scan!=null && scan.IsCompleted){
                if(version==generation && scan.Status==TaskStatus.RanToCompletion){
                    access=scan.Result;ready=true;
                }
                if(scan.IsFaulted)GC.KeepAlive(scan.Exception);
                scan=null;
            }
            if(scan!=null || now<nextScan)return;
            if(hosts.Count==0){ready=true;return;}
#if DEV
            if(SkipProvider){ready=true;return;}
#endif
            var group=hosts.ToArray();
            version=generation;
            nextScan=now+(group.Any(h=>h.Chat)?340:525);
            scan=Task.Run(delegate{
                var list=new List<Region>();
                foreach(var host in group)Discover(host,list);
                return list;
            });
        }
        void Refresh(){
            if(area.IsEmpty)return;
            long now=elapsed.ElapsedMilliseconds;
            IntPtr front=Win.GetForegroundWindow();
#if DEV
            front=OnlyWindow;
#endif
            var info=new Info{cb=Marshal.SizeOf(typeof(Info))};
            uint pid;
            if(front!=IntPtr.Zero){
                uint thread=GetWindowThreadProcessId(front,out pid);
                if(thread!=0)GetGUIThreadInfo(thread,ref info);
            }
            bool switched=foreground!=front || focus!=info.focus;
            if(switched){foreground=front;focus=info.focus;nextHosts=nextScan=0;}
            if(now>=nextHosts){
                Hosts();nextHosts=now+203;
            }
            ReadProvider(now);
            var all=new List<Box>();var active=new List<Box>();
            foreach(var panel in panels){Add(all,panel);Add(active,panel);}
            var host=hosts.FirstOrDefault(h=>h.Handle==front);
            foreach(var e in native.Concat(access)){
                Add(all,e.Rect);if(e.Focus && e.Window==front)Add(active,e.Rect);
            }
            Box composer=Box.Empty;
            // A desktop rename edit is hosted by the shell, which is
            // deliberately absent from the ordinary editor provider list.
            if(host==null && focus!=IntPtr.Zero && Editor(Class(focus))){
                string hostName=Class(front);
                if(hostName=="workerw" || hostName=="progman"){
                    Box hit=Padded(Win.WindowBox(focus),5,area);
                    Add(active,hit);Add(all,hit);
                }
            }
            if(host!=null){
                if(Editor(Class(focus))){
                    Box hit=Padded(Win.WindowBox(focus),host.Pad,area);
                    Add(active,hit);Add(all,hit);
                }
                // The caret is also exposed by some custom editors without an
                // Edit peer. Keep the whole line clear while a provider updates.
                if(info.caret!=IntPtr.Zero){
                    var q=info.caretRect;Pt pos=new Pt(q.l,q.t);
                    if(q.b>q.t && q.b-q.t<512 && ClientToScreen(info.caret,ref pos) && host.Client.Contains(pos)){
                        int line=q.b-q.t;
                        int bleed=Math.Max(host.Pad,line/3);
                        if(!all.Any(b=>b.Contains(pos))){
                            Box row=Box.Intersect(Win.WindowBox(info.caret),host.Client);
                            row=Box.Intersect(new Box(row.Left,pos.Y-bleed,row.Width,line+2*bleed),area);
                            Add(all,row);Add(active,row);
                        }else foreach(Box r in all)if(r.Contains(pos))Add(active,r);
                    }
                }
                if(host.Chat && !access.Concat(native).Any(e=>e.Window==front &&
                   e.Rect.Bottom>host.Client.Top+host.Client.Height*.70 && e.Rect.Width>host.Client.Width*.22)){
                    composer=host.Client;
                }
            }
            Set(new EditMap(all.ToArray(),active.ToArray(),composer));
        }
    }
}
