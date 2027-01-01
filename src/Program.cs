// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.Win32;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using Box=System.Drawing.Rectangle;
using Pt=System.Drawing.Point;
using Forms=System.Windows.Forms;

[assembly:AssemblyTitle("一式")]
[assembly:AssemblyDescription("本地屏幕翻译 · YiShi")]
[assembly:AssemblyProduct("YiShi")]
[assembly:AssemblyCopyright("Copyright © 2026 YiShi contributors · GPL-3.0-only")]
[assembly:AssemblyVersion(YiShi.ClientRelease.Number+".0")]
[assembly:AssemblyFileVersion(YiShi.ClientRelease.Number+".0")]
[assembly:AssemblyInformationalVersion(YiShi.ClientRelease.Number)]

namespace YiShi {
    internal sealed partial class Controller : IDisposable {
        internal readonly Options Opt;
        internal readonly WriteMode Writer;
        internal WritePad Pad;
        internal Studio Room;
        List<SpokenLine> passages=new List<SpokenLine>();
        readonly Stopwatch readTime=Stopwatch.StartNew();
        internal readonly Wand Wand;
        internal readonly Overlay Layer;
        internal readonly Chart Fx;
        internal readonly EditGuard Guard=new EditGuard();
        internal readonly EdgeDock Dock;
        internal readonly Hint Hint;
        internal readonly Palette Menu;
        internal readonly Picker Picker;
        readonly Dispatcher dispatcher;
        readonly LocalEngine engine=new LocalEngine();
#if DEV
        internal LocalEngine ProbeEngine {get{return engine;}}
        internal Func<byte[]> SyntheticSource;
        internal Func<IntPtr> SyntheticForeground;
        internal Action SyntheticResume;
        internal Func<Frame,Action<double,Result>,Result> SyntheticTranslate;
#endif
        readonly Pipeline pipeline;
        readonly SemaphoreSlim queue=new SemaphoreSlim(1,1);
        readonly DispatcherTimer watch=new DispatcherTimer();
        internal Box Region;
        internal bool On,Busy;
        internal Result Last;
        internal long LastMs;
        internal int Pages;
        volatile bool closed;
        bool securityHook,energyHook;
        bool wasOn,closing,dragging=false;
        int revision;
        IntPtr foreground;
        Box display;
        CancellationTokenSource active;
        readonly Stopwatch idle=Stopwatch.StartNew();
        bool loaded;
        string note="本地翻译";
        bool usePolling=true,hotkeysEnabled;
        public Controller(Options opts){
            Opt=opts;CudaKit.Disabled=Opt.DisableCuda;LocalEngine.SetProcessor(Opt.ForceCpuSpeech);I18n.Start(Opt.InterfaceLanguage);StudioUI.Configure(Opt.ToolsTheme);dispatcher=Dispatcher.CurrentDispatcher;
            pipeline=new Pipeline(engine);Writer=new WriteMode(After);Writer.Changed=WriterChanged;
            Wand=new Wand();Wand.SetStyle(Opt.Style);Wand.Transitions=Opt.Motion!="off";Layer=new Overlay();Fx=new Chart();Hint=new Hint();
            Menu=new Palette(Wand,Opt);Picker=new Picker();
            Menu.IsVisibleChanged+=delegate{ClipPanel();};
            Menu.LocationChanged+=delegate{ClipPanel();};
            Menu.SizeChanged+=delegate{ClipPanel();};
            Layer.IsVisibleChanged+=delegate{ClipPanel();};
            Layer.LocationChanged+=delegate{ClipPanel();};
            Layer.SizeChanged+=delegate{ClipPanel();};
            Fx.SkipBlocked=delegate{return closed || dragging || Picker.IsVisible || Menu.BusyEditor ||
                Menu.Touring || Menu.Hosting || Menu.Face.Finding || Pad!=null || (Writer.Active && !Writer.Paused);};
            Layer.Pruned=delegate(Result old,Result reduced){if(Last==old)Last=reduced;};
            Guard.Changed=delegate(EditMap map){
                Layer.Face.Shield=map;Layer.Face.InvalidateVisual();
                Fx.Protect(map);
            };
            Dock=new EdgeDock(Wand,Opt,delegate{return dragging || Menu.IsVisible || Picker.IsVisible || Pad!=null || Fx.Playing || Hint.IsVisible || Busy;});
            ListenForMedia();
            Dock.Grip.MouseRightButtonDown+=delegate(object s,System.Windows.Input.MouseButtonEventArgs e){e.Handled=true;Dock.Wake();RightMenu();};
            Wand.Clicked=Toggle;Wand.RightClick=RightMenu;Wand.Pick=Choose;
            Wand.AllowRightShot=delegate{return false;};
            Wand.RightShot=delegate{UseTranslation(true);};
            Wand.KeyCommand=Shortcut;
            Wand.BringBack=ShowAgain;
            Wand.OpenSettings=ShowSettings;Wand.UpdateRequest=SetupRequest;
            Wand.Closing+=delegate(object s,System.ComponentModel.CancelEventArgs e){
                if(!closing){e.Cancel=true;dispatcher.BeginInvoke(new Action(Exit));}
            };
            Wand.DragStart=delegate{dragging=true;Dock.Detach();Hint.Clear();Menu.Dismiss();Fx.Stop();};
            Wand.DragEnd=delegate{
                dragging=false;Dock.Attach(true);
                var p=Win.Center(Wand.Bounds);Opt.Pos=true;Opt.X=p.X;Opt.Y=p.Y;Save();
                if(Opt.Edge!="")Hint.Tell(Wand,"贴边已开启    鼠标移回这里即可唤出",1450);
                if(Forms.Screen.FromPoint(p).Bounds!=display){
                    display=Forms.Screen.FromPoint(p).Bounds;Region=Box.Empty;if(On)Begin();
                }
            };
            Wand.DisplayChanged=delegate{Win.Later(dispatcher,360,HandleDisplay);};
            Wand.Approaching=delegate{
                if(closed || On || dragging || Picker.IsVisible || Menu.IsVisible || Fx.IsVisible)return;
                if(Opt.Motion!="off"){
                    var screen=Forms.Screen.FromPoint(Win.Center(Wand.Bounds)).Bounds;
                    Panorama.Approach(Opt.Style,screen.Width,screen.Height);
                    int actor=Friends.Index(Opt.Style);
                    if(Magic.FullScene(Opt.Style) || Magic.BladeTheme(Opt.Style) || Friends.Full(actor))Fx.Prime(screen);
                    else if(actor>=0)Fx.Prime(Chart.Place(screen));
                    if(actor>=0){
                        Friends.Warm(actor);
                        if(actor==Friends.Noel && !LocalEngine.MemoryTight())
                            Friends.PrimeSnow(screen.Width,screen.Height,Win.Scale(Win.Center(screen)),Opt.Motion=="slow");
                    }
                }
                // Only warm recognition after an explicit region selection.
            };
            Wand.HoverTip=delegate{
                if(Menu.IsVisible || Picker.IsVisible || !Wand.IsVisible || dragging)return;
                var dir=YiShi.Language.Label(Opt.Source)+" → "+YiShi.Language.Label(Opt.Target);
                string text=On?(Last!=null && Last.Labels.Count>0?Last.Labels.Count+" 处 · "+LastMs+" ms    "+Hotkeys.Name(Opt.Shortcuts[7]):"正在跟随画面    点击停止"):"点击翻译    右键设置语言和外观";
                if(Writer.Active)text="输入翻译 · "+Writer.Status;
                Hint.Tell(Wand,dir+"    "+text,0);
            };
            Wand.LeaveTip=Hint.DismissTooltip;
            Picker.Finished=Picked;
            Menu.Face.Command=Action;
            Menu.Closing+=delegate(object o,System.ComponentModel.CancelEventArgs args){
                if(!closed&&!dispatcher.HasShutdownStarted&&!closing){args.Cancel=true;Menu.Dismiss();}
            };
            Menu.SavePosition=Save;Menu.Face.Navigate=LeavePane;
            Menu.HostEscape=delegate{
                if(DeskPanel.IsDesk(Menu.Face.Pane)){
                    if(desk==null || !desk.EscapeDesk())GoDesk("screen");
                }else if(Menu.Face.Pane=="resources"){if(downloads!=null)downloads.Close();}
                else if(Room!=null)Room.EscapeStudio();
            };
            watch.Interval=TimeSpan.FromMilliseconds(190);
            watch.Tick+=delegate{Watch();};
        }
        void After(Action action){
            if(!closed && !dispatcher.HasShutdownStarted)
                dispatcher.BeginInvoke(DispatcherPriority.Normal,new Action(delegate{if(!closed)action();}));
        }
        void DetectLibrary(){
            CudaKit.Detect(delegate{After(delegate{if(downloads!=null)downloads.RefreshCuda();});});
        }
        public void Start(bool hotkeys,bool preload){
            if(preload)DetectLibrary();
            if(hotkeys)StartTray();
            Diagnostics.Mark(LogKind.打开一式);
            var work=Forms.Screen.PrimaryScreen.WorkingArea;
            double k=Win.Scale(Win.Center(work));
            var p=new Pt(work.Right-Win.Px(84*k),work.Top+Win.Px(work.Height*.55));
            bool restored=false;
            if(Opt.Pos){
                var saved=new Pt(Opt.X,Opt.Y);
                foreach(var s in Forms.Screen.AllScreens) if(s.WorkingArea.Contains(saved)){p=saved;restored=true;break;}
            }
            display=Forms.Screen.FromPoint(p).Bounds;
            Wand.Present(YiShi.Wand.Place(p));
            Dock.Start(restored);Wand.Raise();
            Layer.Ensure();Fx.Ensure();Hint.Ensure();Menu.Ensure();
            usePolling=!Layer.Excluded;
            hotkeysEnabled=hotkeys;
            if(hotkeys)BindKeys();
            try{SystemEvents.UserPreferenceChanged+=UserTheme;}catch{}
            // Do not continue reading, listening or writing in an unattended
            // session. Resuming Windows never starts those features implicitly.
            try{SystemEvents.SessionSwitch+=SessionChanged;securityHook=true;}catch(InvalidOperationException){}catch(System.Runtime.InteropServices.ExternalException){}
            try{SystemEvents.PowerModeChanged+=PowerChanged;energyHook=true;}catch(InvalidOperationException){}catch(System.Runtime.InteropServices.ExternalException){}
            watch.Start();
            if(preload && !LocalEngine.Conserve){
                if(Magic.FullScene(Opt.Style))Panorama.Preload(Opt.Style);
                if(Opt.Style==Magic.LineId||Opt.Style==Magic.ChalkId)Xuan.Preload(Xuan.Kind.Line);
                if(Opt.Style==Magic.OriginId)Xuan.Preload(Xuan.Kind.Twin);
                if(Magic.BladeTheme(Opt.Style))SwordWash.Preload(Opt.Style==Magic.RiftId);
                if(Opt.Style==Magic.TaoId || Opt.Style==Magic.InkId)Task.Run(new Action(SumiPainting.Prepare));
                // Read models on demand. At startup the user may only need the menu or the tray.
            }
        }
        void QueuePrivacyStop(){
            if(closed || dispatcher.HasShutdownStarted)return;
            dispatcher.BeginInvoke(DispatcherPriority.Send,new Action(delegate{
                if(!closed)PrivacyStop();
            }));
        }
        void SessionChanged(object sender,SessionSwitchEventArgs args){
            if(args.Reason==SessionSwitchReason.SessionUnlock || args.Reason==SessionSwitchReason.ConsoleConnect ||
                args.Reason==SessionSwitchReason.RemoteConnect)callLocked=false;
            switch(args.Reason){
            case SessionSwitchReason.SessionLock:case SessionSwitchReason.SessionLogoff:
            case SessionSwitchReason.ConsoleDisconnect:case SessionSwitchReason.RemoteDisconnect:
                callLocked=true;QueuePrivacyStop();break;
            }
        }
        void PowerChanged(object sender,PowerModeChangedEventArgs args){
            if(args.Mode==PowerModes.Suspend)QueuePrivacyStop();
        }
        internal void PrivacyStop(){
            if(closed)return;
            CloseCallPrompt();
            Writer.Stop();
            Cancel();wasOn=false;passages.Clear();loaded=false;
            DropDesk();if(Room!=null)CloseStudio();
            ClosePad();
            if(Picker.IsVisible)Picker.Complete(Box.Empty);
            Menu.Dismiss();Stop();Fx.ReleasePaint();WriterChanged(null);
            int token=revision;
            Task.Run(delegate{
                try{engine.Standby(true,delegate{return !closed && token==revision;});}
                catch(Exception){}
            });
        }
        void HandleDisplay(){
            if(closed || Picker.IsVisible)return;
            var center=Win.Center(Wand.Bounds);
            var s=Forms.Screen.FromPoint(center);
            var work=s.WorkingArea;
            if(!work.Contains(center))center=new Pt(work.Right-Win.Px(84*Win.Scale(Win.Center(work))),work.Top+work.Height/2);
            Wand.MoveTo(center);Dock.Attach(false);Menu.Dismiss();Hint.Clear();Fx.Stop();
            CloseStudio();passages.Clear();display=s.Bounds;if(!display.Contains(Region))Region=Box.Empty;
            if(On)Begin();
        }
        int lastRestMinute;
        void ParkReader(){
            if(!loaded)return;
            int minute=(int)idle.Elapsed.TotalMinutes;
            if(idle.Elapsed.TotalSeconds<4)return;
            var plan=LocalEngine.CurrentBudget();
            bool trim=plan.Lean && idle.Elapsed.TotalSeconds>=plan.QuietSeconds;
            if(!trim && (minute<3 || lastRestMinute>=minute))return;
            bool first=lastRestMinute==0;
            lastRestMinute=minute;
            bool release=trim || LocalEngine.MemoryTight() || minute>=5;
            if(!first && !release)return;
            if(release)loaded=false;
            int token=revision;
            Task.Run(delegate{
                // Release earlier when memory is tight, even on a fast CPU.
                try{engine.Standby(release,delegate{return !closed && token==revision;});}
                catch(Exception){/* The next request will recreate the worker. */}
            });
        }
        bool Outside(IntPtr window){
            return window!=IntPtr.Zero && (Room==null || window!=Room.Hwnd) &&
                (selectingText==null || window!=selectingText.Hwnd) &&
                !Menu.Owns(window) && window!=Picker.Hwnd && window!=Wand.Hwnd;
        }
        IntPtr ReadForeground(){
#if DEV
            if(SyntheticForeground!=null)return SyntheticForeground();
#endif
            return Win.GetForegroundWindow();
        }
        bool CurrentPage(int id){
            if(closed || !On || id!=revision)return false;
            var current=ReadForeground();
            if(current==foreground || !Outside(current) || CapturePause.Active(current))return true;
            Watch();return On && id==revision;
        }
        void Watch(){
            if(closed)return;
            if(InTray)return;
            CheckCallUsage();
            if(passages.Count>0 && readTime.Elapsed.TotalMinutes>=2)passages.Clear();
            if(selectingText!=null)return;
            if(!On || Picker.IsVisible || dragging){
                if(!On)ParkReader();
                return;
            }
            var fg=ReadForeground();
            if(CapturePause.Active(fg))return;
            if(fg!=foreground && Outside(fg)){
                foreground=fg;
                if(Opt.Follow && usePolling){
                    // Leave the transparent HWND in place during rapid foreground switches.
                    Cancel(false);Layer.Update(null,Opt.Dark);Last=null;passages.Clear();
                    int transition=revision;
                    var wait=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(125)};
                    wait.Tick+=delegate{
                        wait.Stop();
                        if(closed || !On || transition!=revision)return;
                        IntPtr current=ReadForeground();
                        if(CapturePause.Active(current)){wait.Start();return;}
                        if(current!=fg && Outside(current)){Watch();return;}
#if DEV
                        if(SyntheticResume!=null){SyntheticResume();return;}
#endif
                        Begin(false);
                    };
                    wait.Start();
                }else if((!Opt.Follow || !usePolling) && (Pad==null || fg!=Pad.Hwnd)){
                    // A frozen page must not lie over a different window.
                    Stop();passages.Clear();
                }
            }
        }
        void Warm(){
            if(closed || !Ready(Opt.Source,Opt.Target))return;
            var a=Opt.Source;var b=Opt.Target;bool precise=Opt.Precision;
            int id=revision;
            lastRestMinute=0;idle.Restart();loaded=true;
            Task.Run(delegate{
                try{
                    if(closed || id!=revision)return;
                    engine.Warm(a,b,precise);
                    if(!precise)SystemReader.Engine(a);
                }catch(Exception){
                    After(delegate{
                        if(id==revision && !On)Hint.Tell(Wand,"本地模型未就绪，点击重试",3000);
                    });
                }
            });
        }
        void Save(){if(!Opt.Save())Hint.Tell(Wand,"设置未能保存，本次仍然有效",2300);}
        void WriterChanged(string notice){
            // Reserve the undo chord exclusively for a still-valid foreground draft.
            bool wantUndo=hotkeysEnabled && Writer.Active && !Writer.Paused && Writer.CanUndo;
            if(wantUndo){
                if(!Menu.Face.Keys.Contains(6))Register(6,Opt.Shortcuts[5]);
            }else if(Menu.Face.Keys.Remove(6))Win.UnregisterHotKey(Wand.Hwnd,6);
            Wand.SetWriting(Writer.Active,Writer.Paused);Sync();
            if(!String.IsNullOrEmpty(notice) && !Menu.IsVisible && !Picker.IsVisible && Wand.IsVisible){
                if(Writer.CanUndo && Menu.Face.Keys.Contains(6))notice+="    "+Hotkeys.Name(Opt.Shortcuts[5])+" 还原";
                Hint.Tell(Wand,notice,2200);
            }
        }
        void CloseStudio(){
            if(Room!=null){var old=Room;Room=null;old.Close();}
        }
        void SavePassages(Result source){
            if(source==null || source.Labels.Count==0)return;
            var protectedWords=new HashSet<SpokenLine>();
            foreach(var label in source.Labels){
                if(label.Passage!=null && Guard.Current.Blocks(source.Area,label.Rect))protectedWords.Add(label.Passage);
            }
            var seen=new HashSet<string>(StringComparer.Ordinal);
            var batch=new List<SpokenLine>();
            foreach(var label in source.Labels){
                var item=label.Passage;
                if(item==null || String.IsNullOrWhiteSpace(item.heard) || item.heard.Length>640 ||
                   protectedWords.Contains(item) || !seen.Add(item.heard))continue;
                batch.Add(new SpokenLine{From=source.Target==Opt.Source?Opt.Target:Opt.Source,To=source.Target,heard=item.heard,
                    translated=item.translated,Side=2});
                if(batch.Count==130)break;
            }
            passages=batch;readTime.Restart();
        }
        void OpenStudio(int page){
            if(Picker.IsVisible)return;
            if(!Opt.StudioDetached && !Menu.IsVisible)ShowSettings();
            Hint.Clear();ClosePad();Fx.Stop();
            if(Last!=null)SavePassages(Last);
            if(Room==null){
                var studio=new Studio(Opt);Room=studio;
                studio.Host=Menu;
                studio.Theater=delegate(bool active){
                    if(active){Hint.Clear();Fx.Stop();}
                    Dock.Cinema(active,InTray);
                };
                studio.SaveOptions=Save;studio.Settings=delegate{
                    if(studio.Inline){
                        string origin=toolOrigin;toolOrigin=null;
                        Menu.Unmount();CloseStudio();Sync();
                        if(DeskPanel.IsDesk(origin))GoDesk(origin);
                        else if(origin=="resources")OpenResources(null,null);
                        else Menu.Face.RestoreToolSearch();
                    }
                    else ShowSettings();
                };
                studio.ThemeChanged=delegate{Sync();};
                studio.ResourcesNeeded=delegate(string[] ids){OpenResources(ids,null);};
                studio.Opening=delegate{if(On)Stop();Hint.Clear();Fx.Stop();};
                studio.Closed+=delegate{if(Room==studio)Room=null;passages.Clear();};
            }
            Room.Open(page,Forms.Screen.FromPoint(Win.Center(Wand.Bounds)).Bounds,
                readTime.Elapsed.TotalMinutes<2?passages:null,Wand.Bounds);
        }
        void ClosePad(){
            if(Pad!=null)Pad.Close();
        }
        void OpenPad(){
            if(!ReadyFor(Opt.WriteFrom,Opt.WriteTo))return;
            Menu.Dismiss();Hint.Clear();
            if(Pad!=null){if(Pad.IsVisible)Pad.Activate();return;}
            IntPtr target=Win.GetForegroundWindow();
            Writer.Stop();WriterChanged(null);
            var pad=new WritePad(Opt);Pad=pad;
            pad.SpeakResult=delegate(string value){OpenReading(value,Opt.WriteTo);};
            pad.Swap=delegate{WriteOptions("wswap");};
            pad.Finished=delegate(string message){if(!closed)Hint.Tell(Wand,message,2800);};
            pad.Closed+=delegate{if(Pad==pad)Pad=null;};
            pad.Open(Wand.Bounds,target);
        }
        void WritingToggle(){
            if(Pad!=null){
                ClosePad();Hint.Tell(Wand,"请在原聊天输入框重新开启",2300);return;
            }
            Menu.Dismiss();Hint.Clear();
            if(Writer.Active){Writer.Stop();WriterChanged("输入翻译已关闭");return;}
            if(!ReadyFor(Opt.WriteFrom,Opt.WriteTo))return;
            if(!Writer.Start(Opt)){Hint.Tell(Wand,"请先点击聊天窗口的输入框，再开启",2600);return;}
            WriterChanged("仅此窗口    "+Language.Label(Opt.WriteFrom)+" → "+Language.Label(Opt.WriteTo)+"    停笔后替换");
        }
        void WriteOptions(string key){
            string a=Opt.WriteFrom,b=Opt.WriteTo;
            if(key=="wswap"){a=Opt.WriteTo;b=Opt.WriteFrom;}
            else if(key.StartsWith("wsrc.")){a=key.Substring(5);if(a==b)b=Opt.WriteFrom;}
            else if(key.StartsWith("wdst.")){b=key.Substring(5);if(a==b)a=Opt.WriteTo;}
            else if(key.StartsWith("delay.")){
                int delay;
                if(!int.TryParse(key.Substring(6),out delay) || (delay!=850 && delay!=1350 && delay!=2200))return;
                if(delay==Opt.WriteDelay)return;
                Opt.WriteDelay=delay;
            }else return;
            if(a==b || Language.Find(a)==null || Language.Find(b)==null)return;
            if((Writer.Active || Pad!=null) && !ReadyFor(a,b))return;
            Opt.WriteFrom=a;Opt.WriteTo=b;Save();Writer.Restart(Opt);WriterChanged(null);
            if(Pad!=null)Pad.Refresh();
        }
        public void Shortcut(int id){
            if(editing!=null){if(id>=1 && id<=9)editing.Pick(Opt.Shortcuts[id-1]);return;}
            if(closed || dragging)return;
            if(Picker.IsVisible){Picker.Complete(Box.Empty);return;}
            if(id==8 || id==9){if(On)UseTranslation(id==8);return;}
            if(id==6){if(Writer.Active && !Writer.Paused)Writer.Undo();return;}
            if(id==3){
                if(Wand.IsVisible && !Dock.Collapsed)Conceal();else ShowAgain();return;
            }
            if(!Wand.IsVisible)ShowAgain();
            if(id==1)Toggle();else if(id==2)Choose();else if(id==4)OpenMenu();else if(id==5)WritingToggle();else if(id==7)OpenPad();
        }
        void ShowAgain(){
            if(closed)return;
            ResumeBall();Dock.Wake();
            Wand.Raise();
            Hint.Tell(Wand,"左键翻译    右键设置语言和外观",1600);
        }
        void Conceal(){
            Hint.Clear();Dock.Collapse();Sync();
        }
        void Sync(){
            if(desk!=null)desk.RefreshAbout();
            Menu.Face.BallHidden=Dock.Collapsed;
            Menu.Face.Writing=Writer.Active;Menu.Face.Paused=Writer.Paused;
            Menu.Face.WriteStatus=Writer.Status;Menu.Face.CanUndo=Writer.CanUndo;
            Menu.Face.Translating=On;Menu.Face.Region=!Region.IsEmpty;
            Menu.Face.Status=Busy?"翻译中":On && singleSource!=null?singleSource:On && Last!=null && Last.Labels.Count>0?Last.Labels.Count+" 处 · "+LastMs+" ms":On && Opt.Follow?"等待画面":note;
            Menu.Face.InvalidateVisual();
        }
        internal void ShowSettings(){
            ResumeBall();
            if(closed || dragging || Picker.IsVisible)return;
            if(Menu.IsVisible){Menu.BringForward();return;}
            if(!Wand.IsVisible || Dock.Collapsed)ShowAgain();
            OpenMenu();
        }
        void RightMenu(){
            Wand.CancelRight();
            if(closed || dragging)return;
            if(Picker.IsVisible || selectingText!=null){Hint.Tell(Wand,"按 Esc 结束选择",1600);return;}
            Hint.Clear();
            if(!Menu.IsEnabled){
                foreach(Window owned in Menu.OwnedWindows)if(owned.IsVisible && owned.IsEnabled){owned.Activate();return;}
                Win.RestoreDialog(Menu.Hwnd);return;
            }
            if(!Menu.IsVisible){Sync();Menu.Open(true);return;}
            if(Menu.WindowState==WindowState.Minimized || !Menu.Owns(Win.GetForegroundWindow()))Menu.OpenFromLauncher();
        }
        public void OpenMenu(){
            Wand.CancelRight();
            if(Picker.IsVisible)return;
            if(Menu.IsVisible && (!Menu.IsActive || Menu.WindowState==WindowState.Minimized)){Hint.Clear();Menu.BringForward();return;}
            if(Menu.Hosting){Menu.Dismiss();return;}
            Hint.Clear();
            if(Menu.IsVisible){Menu.Dismiss();return;}
            Sync();Menu.Open();
        }
        public void Action(string key){
            if(closed)return;
            if(key=="webOnce"){
                if(!Busy && !On){Menu.Dismiss();Begin(true,true);}return;
            }
            if(key=="autoPair"){
                if(!On){Opt.AutoPair=!Opt.AutoPair;Save();Sync();}return;
            }
            if(DeskPanel.IsDesk(key)){GoDesk(key);return;}
            if(Preferences(key))return;
            if(key=="film" || key=="call" || key=="learn"){OpenStudio(key=="film"?0:key=="call"?1:2);return;}
            if(key=="writePad"){OpenPad();return;}
            if(key=="writingToggle"){WritingToggle();return;}
            if(key=="undo"){Menu.Dismiss();if(Writer.Active && !Writer.Paused)Writer.Undo();return;}
            if(key=="wswap" || key.StartsWith("wsrc.") || key.StartsWith("wdst.") || key.StartsWith("delay.")){WriteOptions(key);return;}
            if(key=="close"){Menu.Dismiss();return;}
            if(key=="license" || key=="sources"){
                Menu.Dismiss();
                try{
                    string root=AppDomain.CurrentDomain.BaseDirectory;
                    if(!File.Exists(Path.Combine(root,"LICENSE")))root=Path.GetFullPath(Path.Combine(root,".."));
                    string item=Path.Combine(root,key=="license"?"LICENSE":"src");
                    if(key=="sources" && Package.Preview){
                        item=Path.GetFullPath(Path.Combine(SetupFlow.Origin,@"..\源码\src"));
                        if(!Directory.Exists(item))item=Path.GetFullPath(Path.Combine(SetupFlow.Origin,@"..\Source\YiShi-Code.zip"));
                    }
                    else if(key=="sources" && !Directory.Exists(item)){ReleaseInfo.Open();return;}
                    if(!File.Exists(item) && !Directory.Exists(item))throw new FileNotFoundException();
                    var open=new ProcessStartInfo();
                    open.FileName=key=="license"?Path.Combine(Environment.SystemDirectory,"notepad.exe"):
                        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe");
                    open.Arguments=(key=="sources"?"/select,":"")+"\""+item+"\"";
                    open.UseShellExecute=false;
                    var p=Process.Start(open);if(p!=null)p.Dispose();
                }catch{Hint.Tell(Wand,"请在一式目录中查看 LICENSE 和源码",2600);}
                return;
            }
            if(key=="toggle"){Toggle();return;}
            if(key=="hide"){Conceal();return;}
            if(key=="exit"){ToTray();return;}
            if(key=="select"){Choose();return;}
            if(key=="full"){
                bool changed=!Region.IsEmpty;Region=Box.Empty;
                if(On && changed)Begin();Sync();return;
            }
            if(key.StartsWith("theme.")){
                var id=key.Substring(6);
                if(!Magic.Valid(id))return;
                if(!ResourceStore.OwnsStyle(id)){
                    OpenResources(new[]{ResourceStore.ForStyle(id)},id);return;
                }
                ApplyStyle(id);return;
            }
            if(key=="time.less" || key=="time.more" || key=="time.bar"){
                if(key!="time.bar")Opt.MotionTenths=Win.Clamp((int)Math.Round(Opt.Entrance*10)+(key=="time.more"?1:-1),3,100);
                key="motion.custom";
            }
            if(key.StartsWith("motion.")){
                var id=key.Substring(7);
                if(!Options.ValidMotion(id))return;
                Opt.Motion=id;Wand.Transitions=id!="off";if(id=="off")Fx.Stop();Save();Sync();return;
            }
            if(key=="holidaySound"){
                Opt.HolidayMusic=!Opt.HolidayMusic;
                if(!Opt.HolidayMusic)Fx.Silence();
                Save();Sync();return;
            }
            if(key=="edge"){
                Opt.AutoHide=!Opt.AutoHide;Dock.ApplySwitch();Save();Sync();return;
            }
            if(key=="dark"){
                Opt.Dark=!Opt.Dark;Save();
                if(On && Last!=null && !Fx.AwaitingCover){Layer.Update(Last,Opt.Dark);RaiseControls();}
                Sync();return;
            }
            string a=Opt.Source,b=Opt.Target;
            bool recognition=false;
            if(key=="follow"){
                Opt.Follow=!Opt.Follow;Save();Sync();
                if(On)Begin(false);return;
            }else if(key=="precise"){
                Opt.Precision=!Opt.Precision;recognition=true;
            }else if(key=="swap"){
                a=Opt.Target;b=Opt.Source;
            }else if(key.StartsWith("src.")){
                a=key.Substring(4);if(a==b)b=Opt.Source;
            }else if(key.StartsWith("dst.")){
                b=key.Substring(4);if(a==b)a=Opt.Target;
            }else return;
            if(Language.Find(a)==null || Language.Find(b)==null || a==b)return;
            if(!recognition && a==Opt.Source && b==Opt.Target)return;
            if(On && !ReadyFor(a,b))return;
            if(!recognition)Opt.AutoPair=false;
            passages.Clear();Opt.Source=a;Opt.Target=b;Save();
            if(On){Layer.Clear();Last=null;Begin();}else{revision++;lastRestMinute=0;idle.Restart();}
            Sync();
        }
        void Choose(){
            if(Picker.IsVisible)return;
            wasOn=On;Stop();Menu.Dismiss();Hint.Clear();
            display=Forms.Screen.FromPoint(Win.Center(Wand.Bounds)).Bounds;
            Picker.Begin(display);
            if(!loaded && !LocalEngine.Conserve)Warm();
        }
        void Picked(Box selection){
            if(closed)return;
            if(!selection.IsEmpty)Region=selection;
            Wand.Raise();Sync();
            if(!selection.IsEmpty || wasOn){
                int id=revision;
                Win.Later(dispatcher,65,delegate{if(!closed && id==revision && !Picker.IsVisible)Begin();});
            }
        }
        public void Toggle(){
            if(Picker.IsVisible)return;
            Menu.Dismiss();Hint.Clear();
            if(On)Stop();else Begin();
        }
        void Cancel(bool cancelGesture=true){
            if(cancelGesture)Wand.CancelRight();
            revision++;EndPick();
            var prev=active;active=null;
            if(prev!=null)prev.Cancel();
        }
        public void Stop(){Stop(false);}
        void Stop(bool finishChart){
            watch.Interval=TimeSpan.FromMilliseconds(190);
            Cancel();Guard.Stop();On=Busy=false;BindTools();if(!finishChart)Fx.Stop();Hint.Clear();Layer.Clear();Last=null;note="本地翻译";lastRestMinute=0;idle.Restart();
            Wand.SetState(false,false);Sync();
        }
        void ClipPanel(){
            if(!Layer.IsVisible || !Menu.IsVisible || Menu.Hwnd==IntPtr.Zero || Layer.Hwnd==IntPtr.Zero){Layer.Face.Clip=null;return;}
            var a=Layer.Bounds;var b=Menu.Bounds;double s=96.0/Math.Max(1.0,Win.GetDpiForWindow(Layer.Hwnd));
            Layer.Face.Clip=new System.Windows.Media.CombinedGeometry(System.Windows.Media.GeometryCombineMode.Exclude,
                new System.Windows.Media.RectangleGeometry(new System.Windows.Rect(0,0,a.Width*s,a.Height*s)),
                new System.Windows.Media.RectangleGeometry(new System.Windows.Rect((b.X-a.X)*s,(b.Y-a.Y)*s,b.Width*s,b.Height*s)));
        }
        void RaiseControls(){
            if(Dock.Watching)return;
            Fx.Raise();if(Pad!=null && Pad.IsActive)Pad.Raise();
            Dock.Raise();Wand.Raise();Menu.Lift();Hint.Raise();
        }
        public void Begin(){Begin(true);}
        public void Begin(bool cast){Begin(cast,false);}
        void Begin(bool cast,bool online){
            if(closed || Picker.IsVisible || !ReadyFor(Opt.Source,Opt.Target))return;
            Cancel(cast);singleSource=null;
            if(Room!=null && Room.Live)Room.StopLive(true);
            watch.Interval=TimeSpan.FromMilliseconds(80);
            On=true;BindTools();Busy=true;loaded=true;Hint.Clear();lastRestMinute=0;idle.Restart();
            if(cast){
                Wand.SetState(false,true);Fx.Quiet=Room!=null;Fx.Cast(Wand,Opt,false);
                if(Fx.AwaitingCover){Layer.Clear();Last=null;}
                if(Menu.IsVisible)Menu.Lift();
            }else{Fx.Stop();Wand.SetState(true,true);}
            Sync();
            display=Forms.Screen.FromPoint(Win.Center(Wand.Bounds)).Bounds;
            if(!Region.IsEmpty && !display.Contains(Region))Region=Box.Empty;
            Box area=Region.IsEmpty?display:Region;
#if DEV
            if(Guard.OnlyWindow!=IntPtr.Zero && !Win.WindowBox(Guard.OnlyWindow).Contains(area))
                throw new InvalidOperationException("Refusing to capture outside the selected test fixture.");
#endif
            Guard.Begin(area);
            bool follow=!online && Opt.Follow && usePolling;
            bool automatic=Opt.AutoPair;
            if(Layer.IsVisible && Layer.Face.Data!=null && (Layer.Face.Data.Area!=area || !Layer.Face.Data.Labels.TrueForAll(l=>l.Fit.Original!=null))){Layer.Clear();Last=null;}
            string a=Opt.Source,b=Opt.Target;bool precise=Opt.Precision;
            foreground=ReadForeground();
            int id=revision;
            var signal=new CancellationTokenSource();active=signal;
            var token=signal.Token;
            var start=Stopwatch.StartNew();
            Task.Run(delegate{
                try{
                    queue.Wait(token);
                    try{Scan(area,a,b,precise,follow,id,token,start,cast,online,automatic);}
                    finally{queue.Release();}
                }catch(OperationCanceledException){}catch(OwnReadUnavailable){
                    After(delegate{
                        if(id!=revision || !On)return;
                        // Never feed the translated lettering back to OCR.
                        usePolling=false;Layer.Clear();Last=null;Begin(false);
                        Hint.Tell(Wand,"已改为单次翻译，可截取译文",2100);
                    });
                }catch(Exception ex){
                    After(delegate{
                        if(id!=revision || !On)return;
                        Stop();Hint.Tell(Wand,ex is TimeoutException?"本地模型响应较慢，点击重试":"翻译失败，请重试或检查模型文件",3200);
#if DEV
                        Console.WriteLine("FAIL {0}",ex);
#endif
                    });
                }
            });
        }
        void Scan(Box area,string a,string b,bool precise,bool follow,int id,CancellationToken cancel,Stopwatch sw,bool cast,bool online=false,bool automatic=false){
            using(var grab=new Grabber(Layer)){
#if DEV
                grab.SyntheticSource=SyntheticSource;
#endif
                bool first=true;
                Frame frame=null;Result previous=null;
                bool revisedDuringInference=false;
                var quiet=Stopwatch.StartNew();
                while(true){
                    cancel.ThrowIfCancellationRequested();
                    if(first){
#if DEV
                        if(SyntheticSource==null)
#endif
                        {Win.DwmFlush();Guard.FirstFrame(cancel);}
                        grab.Grab(area,Guard);grab.Changed(true);
                    }else{
                        // Idle screens cost a sampled comparison, never another model pass.
                        bool moving=false;int settle=0;
                        for(;;){
                            if(cancel.WaitHandle.WaitOne(moving||revisedDuringInference?85:235))return;
                            cancel.ThrowIfCancellationRequested();
                            if(CapturePause.Active(Win.GetForegroundWindow()))continue;
                            grab.Grab(area,Guard);
                            double delta=grab.Changed(false);
                            if(moving || revisedDuringInference || delta>Math.Min(.003,Math.Max(.00028,145.0/(area.Width*area.Height)))){
                                if(delta>.009 && (!moving || ++settle<5)){
                                    var stable=grab.Retain(frame,previous);
                                    if(!moving && stable==previous && previous!=null && previous.Labels.Count>0 && !revisedDuringInference && quiet.ElapsedMilliseconds<500)continue;
                                    if(stable!=previous){
                                        previous=stable;
                                        After(delegate{
                                            if(CurrentPage(id)){
                                                Last=stable;
                                                if(!Fx.AwaitingCover && !SameLayer(Layer.Face.Data,stable)){Layer.Update(stable,Opt.Dark);RaiseControls();}
                                            }
                                        });
                                    }
                                    grab.Changed(true);
                                    moving=true;
                                    continue;
                                }
                                grab.Changed(true);
                                break;
                            }
                        }
                        sw.Restart();
                    }
                    frame=grab.Copy(area,frame);
                    frame.RecoverSource=follow;
#if DEV
                    if(SyntheticSource==null)
#endif
                        frame.Tiles=DesktopTiles.VisibleOn(area,frame.Shield);
                    if(first)After(delegate{if(id==revision)Fx.Advance(.20);});
                    bool initial=first;
                    Action<double,Result> progress=delegate(double p,Result partial){
                        bool paint=!follow && partial.Labels.Count>0 && (sw.ElapsedMilliseconds>160 || partial.Pending>20);
                        After(delegate{
                            if(id!=revision || !On)return;
                            if(initial)Fx.Advance(p);
                            if(paint && !Fx.AwaitingCover && CurrentPage(id)){Layer.Update(partial,Opt.Dark);RaiseControls();}
                        });
                    };
                    var res=
#if DEV
                        SyntheticTranslate!=null?SyntheticTranslate(frame,progress):
#endif
                        pipeline.Translate(frame,a,b,precise,cancel,progress,automatic);
                    cancel.ThrowIfCancellationRequested();
                    revisedDuringInference=false;
                    if(follow && sw.ElapsedMilliseconds>95 && !CapturePause.Active(Win.GetForegroundWindow())){
                        // Avoid placing an old paragraph over a newly scrolled view.
                        grab.Grab(area,Guard);
                        if(grab.Changed(false)>.007){
                            var stable=grab.Retain(frame,res);
                            revisedDuringInference=stable!=res;
                            res=stable;
                        }
                    }
                    previous=res;quiet.Restart();
                    long elapsed=sw.ElapsedMilliseconds;
                    After(delegate{
                        if(!CurrentPage(id))return;
                        Last=res;LastMs=elapsed;Pages++;
                        SavePassages(res);
                        if(initial){
                            Fx.Finish(delegate{
                                // A follow-up scan can replace Last during a long
                                // reveal. Never restore an old or cancelled page.
                                if(!CurrentPage(id) || Last==null)return;
                                Busy=false;
                                if(!SameLayer(Layer.Face.Data,Last))Layer.Update(Last,Opt.Dark);
                                Wand.SetState(true,false);
                                if(Last.Labels.Count==0 && cast){
                                    if(!follow){Stop(true);Hint.Tell(Wand,"没找到可翻译的"+Language.Label(a)+"，试试框选",2200);return;}
                                    Hint.Tell(Wand,"未找到"+Language.Label(a)+"，正在跟随画面",2150);
                                }else if(online && Last.Labels.Count>0){
                                    var page=Last;After(delegate{ReviewWebPage(page,id,cancel);});
                                }else if(Last.Target!=b && Last.Labels.Count>0){
                                    Hint.Tell(Wand,I18n.T("本机自动识别")+" · "+Language.Label(b)+" → "+Language.Label(a),2300);
                                }else if(!usePolling && Opt.Follow)Hint.Tell(Wand,"当前系统仅支持单次翻译",2300);
                                RaiseControls();Sync();
                            });
                        }else if(!Fx.AwaitingCover){
                            if(!SameLayer(Layer.Face.Data,res))Layer.Update(res,Opt.Dark);
                            RaiseControls();Sync();
                        }
                    });
                    if(!follow)return;
                    first=false;
                }
            }
        }
        static bool SameLayer(Result one,Result two){
            if(one==null || two==null || one.Area!=two.Area || one.Target!=two.Target || one.Labels.Count!=two.Labels.Count)return false;
            for(int i=0;i<one.Labels.Count;i++){
                var a=one.Labels[i];var b=two.Labels[i];
                if(a.Rect!=b.Rect || a.Value!=b.Value || a.Base!=b.Base || a.TextColor!=b.TextColor || a.Lines!=b.Lines ||
                   a.Fit.Em!=b.Fit.Em || a.Fit.Anchor!=b.Fit.Anchor || a.Fit.Align!=b.Fit.Align ||
                   a.Fit.Bold!=b.Fit.Bold || a.Fit.Cy!=b.Fit.Cy || !DesktopCaption.Same(a.Fit.Desktop,b.Fit.Desktop))return false;
            }
            return true;
        }
        public void Exit(){
            Dispose();
            if(Application.Current!=null)Application.Current.Shutdown();
        }
        public void Dispose(){
            if(closed)return;
            closed=closing=true;CudaKit.StopDetection();EndTray();if(updateView!=null)updateView.Close();watch.Stop();CloseCallPrompt();
            try{SystemEvents.UserPreferenceChanged-=UserTheme;}catch{}
            if(downloads!=null)downloads.Shut();
            if(editing!=null)editing.Close();
            if(securityHook)SystemEvents.SessionSwitch-=SessionChanged;
            if(energyHook)SystemEvents.PowerModeChanged-=PowerChanged;
            CloseStudio();passages.Clear();ClosePad();Dock.Dispose();Writer.Dispose();Cancel();Guard.Dispose();
            foreach(int id in Menu.Face.Keys)Win.UnregisterHotKey(Wand.Hwnd,id);
            engine.Dispose();
            Panorama.Shutdown();
            Fx.Stop();Fx.ReleasePaint();Menu.Dismiss();Hint.Clear();Layer.Clear();
            foreach(var w in new FloatWindow[]{Picker,Layer,Menu,Hint,Fx,Wand}){
                try{w.Close();}catch{}
            }
        }
    }
    internal static class Program {
        static bool SameInstance(){
            using(var self=Process.GetCurrentProcess()){
                foreach(var p in Process.GetProcessesByName(self.ProcessName)){
                    using(p)try{
                        if(p.Id!=self.Id && p.SessionId==self.SessionId &&
                           String.Equals(p.MainModule.FileName,self.MainModule.FileName,StringComparison.OrdinalIgnoreCase))return true;
                    }catch{}
                }
            }
            return false;
        }
        [STAThread] static void Main(string[] args){
            if(InputLease.IsGuard(args)){Environment.ExitCode=InputLease.Guard(args);return;}
            if(args.Length>0 && args[0]=="--apply-update"){Environment.ExitCode=ClientRelease.Apply(args);return;}
            if(args.Length==1 && args[0]=="--verify"){
                Environment.ExitCode=Package.Check();return;
            }
            if(args.Length==1){
                int requested=Array.IndexOf(SetupFlow.Flags,args[0]);
                if(requested>=0){Environment.ExitCode=SetupFlow.Run(requested);return;}
            }
            bool settings=args.Length==1 && args[0]=="--settings";
            bool first;
            using(var instance=new Mutex(true,@"Local\YiShi.Interactive.1A136B30",out first)){
                if(!first){
                    if(Package.Preview && !SameInstance()){
                        MessageBox.Show("另一份一式正在运行。请先从系统托盘或旧版悬浮球菜单退出旧版，再打开六测版。\n原程序、通话和设置均保持不变。","一式 · 六测版",MessageBoxButton.OK,MessageBoxImage.Information);
                        return;
                    }
                    var h=Win.FindWindow(null,Wand.WindowName);
                    if(h!=IntPtr.Zero)Win.PostMessage(h,settings?Wand.Settings:Wand.Summon,IntPtr.Zero,IntPtr.Zero);
                    return;
                }
                try{
                    InputLease.Resume();
                    DriverDefaults.Resume(true);
                    var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                    using(var ui=new Controller(Options.Load())){
                        app.DispatcherUnhandledException+=delegate(object sender,DispatcherUnhandledExceptionEventArgs ev){
                            ev.Handled=true;
                            try{
                                ui.PrivacyStop();
                                if(ui.Wand.IsVisible)ui.Hint.Tell(ui.Wand,"显示异常，已停止读屏、输入和音频",2400);
                            }catch{
                                // An unsafe half-alive session must not keep a worker running.
                                app.Shutdown(1);
                            }
                        };
                        ui.Start(true,true);
                        if(args.Length==1 && args[0]=="--resources")ui.Action("resources");
                        else if(args.Length==1 && args[0]=="--resume-tray")ui.ToTray();
                        else if(!ui.Opt.GuideSeen)ui.StartGuide();
                        else if(settings)ui.ShowSettings();
                        else if(ui.Opt.ShowOnStart && !((args.Length==1 && args[0]=="--startup") && ui.Opt.StartupQuiet))ui.GoDesk("quick");
                        Win.Later(app.Dispatcher,2200,delegate{ui.CheckClient(true);});
                        app.Run();
                    }
                }catch(Exception e){
                    MessageBox.Show("一式未能启动。请检查应用文件与本地环境。\n"+e.GetType().Name,"一式",MessageBoxButton.OK,MessageBoxImage.Information);
                }finally{instance.ReleaseMutex();}
            }
        }
    }
}
