// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using Box=System.Drawing.Rectangle;
using Pt=System.Drawing.Point;

namespace YiShi {
    internal static class Win {
        public const int HOTKEY=0x0312, MOUSEACTIVATE=0x0021, NCHITTEST=0x84, DISPLAYCHANGE=0x007e;
        const int GWL_EXSTYLE=-20, EX_TRANSPARENT=0x20, EX_NOACTIVATE=0x08000000, EX_TOOLWINDOW=0x80, EX_APPWINDOW=0x40000;
        public static readonly IntPtr TopMost=new IntPtr(-1);
        public const uint NoAct=0x0010, NoZ=0x0004, NoSize=0x0001, NoMove=0x0002, NoOwnerZ=0x0200;
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int l,t,r,b; public Box Box { get { return System.Drawing.Rectangle.FromLTRB(l,t,r,b); } } }
        [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr ctx);
        [DllImport("user32.dll")] public static extern IntPtr SetCapture(IntPtr h);
        [DllImport("user32.dll")] public static extern bool ReleaseCapture();
        [DllImport("user32.dll")] public static extern IntPtr GetCapture();
        public static Pt Unpack(IntPtr value){
            long packed=value.ToInt64();return new Pt((short)(packed&65535),(short)((packed>>16)&65535));
        }
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out Pt pt);
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h,int id);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h,out RECT r);
        [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(Pt p);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(Pt pt, uint flags);
        [DllImport("user32.dll")] public static extern IntPtr GetDesktopWindow();
        [DllImport("user32.dll")] public static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(IntPtr h,int type,out uint x,out uint y);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int w,int height,uint flags);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int n);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int n, int value);
        [DllImport("user32.dll",SetLastError=true)] public static extern bool SetWindowDisplayAffinity(IntPtr h, uint affinity);
        [DllImport("dwmapi.dll")] public static extern int DwmFlush();
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern uint RegisterWindowMessage(string name);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h,uint msg,IntPtr wp,IntPtr lp);
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] public static extern IntPtr FindWindow(string cls,string title);

        public static Pt Cursor { get { Pt p; GetCursorPos(out p); return p; } }
        public static bool Down(int key){return (GetAsyncKeyState(key) & 0x8000)!=0;}
        public static int Px(double n){return (int)Math.Round(n,MidpointRounding.AwayFromZero);}
        public static int Clamp(int v,int low,int high){return Math.Max(low,Math.Min(v,high));}
        public static double Limit(double v,double a,double b){return Math.Max(a,Math.Min(v,b));}
        public static double Scale(Pt p) {
            uint x,y;
            if(GetDpiForMonitor(MonitorFromPoint(p,2),0,out x,out y)==0 && x>0) return x/96.0;
            return 1;
        }
        [DllImport("user32.dll")] static extern IntPtr GetLastActivePopup(IntPtr h);
        [DllImport("user32.dll",EntryPoint="SetForegroundWindow")] static extern bool ForegroundDialog(IntPtr h);
        internal static void RestoreDialog(IntPtr h){var target=GetLastActivePopup(h);if(target!=IntPtr.Zero && target!=h)ForegroundDialog(target);}
        public static Pt Center(Box b){return new Pt(b.Left+b.Width/2,b.Top+b.Height/2);}
        public static Box WindowBox(IntPtr h){RECT r; GetWindowRect(h,out r);return r.Box;}
        public static Box Inside(Box r,Box area,int pad){
            return new Box(Clamp(r.X,area.Left+pad,area.Right-r.Width-pad),Clamp(r.Y,area.Top+pad,area.Bottom-r.Height-pad),r.Width,r.Height);
        }
        public static void Configure(IntPtr hwnd,bool pass,bool active,bool tasks=false){
            int style=GetWindowLong(hwnd,GWL_EXSTYLE);
            style=tasks?(style|EX_APPWINDOW)&~EX_TOOLWINDOW:(style | EX_TOOLWINDOW) & ~EX_APPWINDOW;
            if(!active)style|=EX_NOACTIVATE;else style&=~EX_NOACTIVATE;
            if(pass) style |=EX_TRANSPARENT;
            SetWindowLong(hwnd,GWL_EXSTYLE,style);
        }
        public static void Raise(IntPtr h) { SetWindowPos(h,TopMost,0,0,0,0,NoAct|NoSize|NoMove|NoOwnerZ); }
        public static void Later(Dispatcher d, int ms,Action a){
            var timer=new DispatcherTimer(DispatcherPriority.Background,d);
            timer.Interval=TimeSpan.FromMilliseconds(ms);
            timer.Tick+=delegate{timer.Stop();a();};timer.Start();
        }
    }

    // All always-on-top surfaces use native physical coordinates. Only the wand,
    // menu, open language tools and region picker accept input.
    internal partial class FloatWindow : Window {
        public IntPtr Hwnd {get;private set;}
        public bool Excluded {get;private set;}
        readonly bool pass;
        bool active;
        internal void AcceptInput(bool value){
            active=value;Focusable=value;ShowActivated=value;
            if(Hwnd!=IntPtr.Zero)Win.Configure(Hwnd,pass,value,ShowInTaskbar);
        }
        public Box Bounds {get {return Win.WindowBox(Hwnd);}}
        public FloatWindow(bool transparent,bool focusable,bool visibleInSnips=false,bool floating=true) {
            pass=transparent;active=focusable;
            WindowStyle=WindowStyle.None; WindowStartupLocation=WindowStartupLocation.Manual;
            ResizeMode=ResizeMode.NoResize; AllowsTransparency=true;
            Background=Brushes.Transparent; ShowInTaskbar=false; Topmost=floating;
            ShowActivated=active; Focusable=active; Left=0; Top=0; Width=1; Height=1;
            UseLayoutRounding=true; TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
            SourceInitialized+=delegate {
                Hwnd=new WindowInteropHelper(this).Handle;
                Win.Configure(Hwnd,pass,active,ShowInTaskbar);
                HwndSource.FromHwnd(Hwnd).AddHook(Hook);
                // A translated run is ordinary visible desktop content.
                // Keep controls and transient animations out of captures.
                if(!visibleInSnips)Excluded=Win.SetWindowDisplayAffinity(Hwnd,0x11);
            };
        }
        protected virtual IntPtr Hook(IntPtr h,int m,IntPtr wp,IntPtr lp,ref bool handled){
            IntPtr result;if(FrameMessage(m,wp,lp,ref handled,out result))return result;
            if(m==Win.MOUSEACTIVATE && !active){
                handled=true;
                return new IntPtr(MouseActivation(this is Wand || this is EdgeHandle,lp));
            }
            if(m==Win.NCHITTEST && pass){handled=true;return new IntPtr(-1);}
            return IntPtr.Zero;
        }
        internal static int MouseActivation(bool launcher,IntPtr detail){
            int message=(int)((detail.ToInt64()>>16)&0xffff);
            // Only a real right press on a launcher should activate this application.
            return launcher&&(message==0x204 || message==0x206)?1:3;
        }
        public void Ensure(){
            if(Hwnd==IntPtr.Zero) new WindowInteropHelper(this).EnsureHandle();
        }
        public void Locate(Box b,bool raise){
            Ensure();
            Win.SetWindowPos(Hwnd,Topmost?Win.TopMost:IntPtr.Zero,b.Left,b.Top,b.Width,b.Height,Win.NoAct|Win.NoOwnerZ|(raise?0:Win.NoZ));
        }
        public void Present(Box b){
            Ensure();Locate(b,true);
            if(!IsVisible) Show();
            // WPF may have applied a suggested DPI-change rectangle on first show.
            if(Bounds!=b) Locate(b,true);
        }
        public void Raise(){if(IsVisible && Topmost) Win.Raise(Hwnd);}
        [System.Runtime.InteropServices.DllImport("user32.dll")]
        static extern bool SetForegroundWindow(IntPtr hwnd);
        // Only in response to a direct user action. Leave the normal window in the normal z band.
        internal void BringForward(){
            if(!IsVisible||!IsEnabled||Hwnd==IntPtr.Zero)return;
            if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
            Win.SetWindowPos(Hwnd,Topmost?Win.TopMost:IntPtr.Zero,0,0,0,0,Win.NoSize|Win.NoMove|Win.NoOwnerZ|Win.NoAct);
            Activate();
            if(Win.GetForegroundWindow()!=Hwnd)SetForegroundWindow(Hwnd);
        }
        int frontTicket;
        internal void OpenFromLauncher(){
            if(!IsVisible || !IsEnabled || Hwnd==IntPtr.Zero)return;
            if(WindowState==WindowState.Minimized)WindowState=WindowState.Normal;
            var rect=Bounds;
            if(!Array.Exists(System.Windows.Forms.Screen.AllScreens,s=>{
                Box part=Box.Intersect(s.WorkingArea,rect);return part.Width>=48 && part.Height>=32;
            })){
                var area=System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position).WorkingArea;
                int w=Math.Min(area.Width,Math.Max(320,rect.Width)),h=Math.Min(area.Height,Math.Max(280,rect.Height));
                Locate(new Box(area.Left+(area.Width-w)/2,area.Top+(area.Height-h)/2,w,h),true);
            }
            uint keep=Win.NoSize|Win.NoMove|Win.NoOwnerZ;
            Win.SetWindowPos(Hwnd,IntPtr.Zero,0,0,0,0,keep);
            if(Win.GetForegroundWindow()!=Hwnd)Activate();
            if(Win.GetForegroundWindow()==Hwnd||Topmost)return;
            // If focus was denied, ensure the requested page is visible. Do not keep it pinned.
            int token=++frontTicket;
            Win.SetWindowPos(Hwnd,Win.TopMost,0,0,0,0,keep|Win.NoAct);
            Win.Later(Dispatcher,95,delegate{
                if(token!=frontTicket||Hwnd==IntPtr.Zero)return;
                Win.SetWindowPos(Hwnd,new IntPtr(-2),0,0,0,0,keep|Win.NoAct);
            });
        }
        internal bool SnipShield(bool value){
            Ensure();
            if(value==Excluded)return true;
            if(!Win.SetWindowDisplayAffinity(Hwnd,value?0x11u:0u))return false;
            Excluded=value;return true;
        }
    }

    internal sealed class Language {
        public string Code, Name, Local;
        public Language(string code,string name,string local){Code=code;Name=name;Local=local;}
        public static readonly Language[] All=new Language[]{
            new Language("en","英语","English"),new Language("zh","简体中文","简体中文"),new Language("zt","繁体中文","繁體中文"),
            new Language("ja","日语","日本語"),new Language("ko","韩语","한국어"),new Language("fr","法语","Français"),
            new Language("de","德语","Deutsch"),new Language("es","西班牙语","Español"),new Language("it","意大利语","Italiano"),
            new Language("pt","葡萄牙语","Português"),new Language("ru","俄语","Русский"),new Language("uk","乌克兰语","Українська"),
            new Language("nl","荷兰语","Nederlands"),new Language("tr","土耳其语","Türkçe"),new Language("pl","波兰语","Polski")
        };
        public static Language Find(string code){return Array.Find(All,delegate(Language l){return l.Code==code;});}
        public override string ToString(){return I18n.T(Name);}
        public static string Label(string code){var l=Find(code);return l==null?"?":l.Name;}
        public static bool Chinese(string code){return code=="zh" || code=="zt";}
    }
    internal sealed class EntranceTime {
        public string Pace="normal";
        public int Tenths=8;
        internal bool Safe {get{return Options.ValidMotion(Pace) && Tenths>=3 && Tenths<=100;}}
    }
    internal sealed class Options {
        public string Source="en",Target="zh";
        public bool Follow=true, Dark=false, Pos=false, Precision=false;
        public bool AutoPair=true;
        public int X,Y;
        public string Style=Magic.OriginId,Motion="normal";
        public string ToolsTheme="light";
        public SavedWindow MainFrame=new SavedWindow(),ToolFrame=new SavedWindow();
        public bool StudioDetached=false, GuideSeen=false;
        public bool ShowOnStart=false, StartupQuiet=true;
        [System.Web.Script.Serialization.ScriptIgnore] public bool IncludeReport=false;
        public string ShotLocation="";
        public string StudyFrom="en",StudyTo="zh";
        public double VoiceSpeed=1.1;
        // One ordered pair per Mandarin dialogue. Null entries use the default cast.
        public string[] MandarinCast=new string[10];
        public System.Collections.Generic.Dictionary<string,string> LessonVoices=new System.Collections.Generic.Dictionary<string,string>();
        public int MandarinReading=0,MandarinPartner=-1;
        public bool CallFastMandarinChosen=false;
        public int EnglishReading=-1;
        // -1 preserves the existing character setting. 0/1 are explicit
        // lightweight choices confined to the Quick Read window.
        public int QuickMandarin=-1;
        public bool DisableCuda=false;
        public bool ForceCpuSpeech=false;
        internal string CastAt(int row){
            string pair=MandarinCast!=null && row>=0 && row/4<MandarinCast.Length?MandarinCast[row/4]:null;
            return pair!=null && pair.Length==2 && StudyCast.ValidActor(pair[0]-'0') && StudyCast.ValidActor(pair[1]-'0') && pair[0]!=pair[1]?pair:StudyCast.Scene(row)==null?"01":StudyCast.Scene(row).Voices;
        }
        internal void SetCast(int row,string pair){
            if(row<0 || row>=40)return;
            if(MandarinCast==null || MandarinCast.Length!=10)MandarinCast=new string[10];
            MandarinCast[row/4]=pair;
        }
        public int MotionTenths=8;
        public System.Collections.Generic.Dictionary<string,EntranceTime> StyleTimes=new System.Collections.Generic.Dictionary<string,EntranceTime>();
        internal void RememberTime(){
            if(StyleTimes==null)StyleTimes=new System.Collections.Generic.Dictionary<string,EntranceTime>();
            if(!Magic.Valid(Style) || !ValidMotion(Motion))return;
            StyleTimes[Style]=new EntranceTime{Pace=Motion,Tenths=Win.Clamp(MotionTenths,3,100)};
        }
        internal void UseAppearance(string style){
            if(!Magic.Valid(style))return;
            RememberTime();Style=style;
            EntranceTime saved;
            if(StyleTimes.TryGetValue(style,out saved) && saved!=null && saved.Safe){
                Motion=saved.Pace;MotionTenths=saved.Tenths;
            }else{
                Motion="normal";MotionTenths=Win.Clamp(Magic.StandardTenths(style),3,100);
            }
        }
        internal double FadeBudget {
            get{
                // The private bell cue contains exactly 199332 stereo frames.
                // Leave 280 ms for the visual fade after all 4.52 s of sound.
                if(Friends.Index(Style)==Friends.Noel && Math.Abs(Entrance-4.8)<.0001)return .28;
                return Math.Min(.32,Entrance*.22);
            }
        }
        public int[] Shortcuts=Hotkeys.Defaults();
        internal static bool ValidMotion(string pace){
            return pace=="fast" || pace=="normal" || pace=="slow" || pace=="custom" || pace=="off";
        }
        internal double Entrance {get{
            if(Motion=="off")return 0;
            return (Motion=="custom"?Win.Clamp(MotionTenths,3,100):Magic.PresetTenths(Style,Motion))*.1;
        }}
        public string WriteFrom="zh",WriteTo="en";
        public int WriteDelay=1350;
        public bool AutoHide=true;
        public bool AutoCopyShots=true;
        public bool CallRemember=false,CallSave=false,CallAudio=false;
        public bool RemindWeChat=false,RemindBrowser=false;
        public string CallMicrophone="",CallPlayback="";
        public string QuickOutput="";
        public bool HolidayMusic=true;
        public string HearFrom="",HearTo="",VoiceAgreement="";
        public string InterfaceLanguage="zh";
        public bool FilmFormatChosen=false,BetterFilm=true,RememberFilms=true;
        public bool HearDual=true,HearSlow=false;
        public int HearVoice=0,HearAnchor=0,HearSize=1;
        public int CallVoice=-1,CallMandarin=-1,CallOther=-1;
        public string Edge="";
        // Keep portable installations self-contained. A read-only installation
        // uses per-user storage instead. No screen data is part of this file.
        static string[] Routes(){
#if DEV
            return new[]{Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,@"..\tests\state\options.json"))};
#else
            if(Package.Preview)return new[]{Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"options.json")};
            string home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"YiShi","options.json");
            string local=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"options.json");
            if(Package.Installed)return new[]{Path.GetFullPath(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"..","options.json")),home};
            if(Package.Bundled)return new[]{local,Path.Combine(Path.GetDirectoryName(home),"portable-options.json")};
            return new[]{local,home};
#endif
        }
        public static string FileName {get{return Routes()[0];}}
        public static Options Load(){
            Options result=null;DateTime newest=DateTime.MinValue;
            foreach(string file in Routes()){
                try{
                    var meta=new FileInfo(file);
                    if(!meta.Exists || meta.Length>65536 || (meta.Attributes&FileAttributes.ReparsePoint)!=0)continue;
                    DateTime m=meta.LastWriteTimeUtc;
                    var reader=new JavaScriptSerializer{MaxJsonLength=65536,RecursionLimit=8};
                    Options s=reader.Deserialize<Options>(File.ReadAllText(file,Encoding.UTF8));
                    if(m>=newest && s!=null){
                        result=s;newest=m;
                    }
                }catch{}
            }
            if(result==null)result=new Options();
            if(Language.Find(result.InterfaceLanguage)==null)result.InterfaceLanguage="zh";
            if(!result.FilmFormatChosen)result.HearDual=true;
            // Recover a single invalid pair without losing unrelated choices.
            if(Language.Find(result.Source)==null || Language.Find(result.Target)==null || result.Source==result.Target){
                result.Source="en";result.Target="zh";
            }
            if(result.VoiceAgreement!=Wave.Policy)result.VoiceAgreement="";
            if(result.X < -1000000 || result.X > 1000000 || result.Y < -1000000 || result.Y>1000000){
                result.Pos=false;result.X=result.Y=0;result.Edge="";
            }
            if(Language.Find(result.WriteFrom)==null || Language.Find(result.WriteTo)==null || result.WriteFrom==result.WriteTo){
                result.WriteFrom="zh";result.WriteTo="en";
            }
            if(result.WriteDelay!=850 && result.WriteDelay!=1350 && result.WriteDelay!=2200)result.WriteDelay=1350;
            if(Language.Find(result.HearFrom)==null || Language.Find(result.HearTo)==null || result.HearFrom==result.HearTo)
                result.HearFrom=result.HearTo="";
            result.HearSize=Win.Clamp(result.HearSize,0,2);result.HearAnchor=Win.Clamp(result.HearAnchor,0,2);
            result.HearVoice=Win.Clamp(result.HearVoice,0,1);
            result.CallVoice=Win.Clamp(result.CallVoice,-1,7);
            result.CallOther=Win.Clamp(result.CallOther,-1,5);
            result.CallMandarin=Win.Clamp(result.CallMandarin,-1,5);
            result.MandarinReading=ManualVoice.Lead(result.MandarinReading);
            result.MandarinPartner=Win.Clamp(result.MandarinPartner,-1,3);
            if(!result.CallFastMandarinChosen&&result.CallMandarin>=4)result.CallMandarin=-1;
            result.EnglishReading=Win.Clamp(result.EnglishReading,-1,7);
            if(result.QuickMandarin!=0 && result.QuickMandarin!=1)result.QuickMandarin=-1;
            if(result.MandarinCast==null || result.MandarinCast.Length!=10)result.MandarinCast=new string[10];
            bool available=Magic.Valid(result.Style) && ResourceStore.OwnsStyle(result.Style);
            var saved=result.StyleTimes;
            result.StyleTimes=new System.Collections.Generic.Dictionary<string,EntranceTime>();
            if(saved!=null)foreach(var entry in saved){
                if(Magic.Valid(entry.Key) && entry.Value!=null && entry.Value.Safe)result.StyleTimes[entry.Key]=entry.Value;
            }
            if(result.MotionTenths<3 || result.MotionTenths>100)result.MotionTenths=8;
            Hotkeys.Validate(result);
            if(Language.Find(result.StudyFrom)==null || Language.Find(result.StudyTo)==null || result.StudyFrom==result.StudyTo){
                result.StudyFrom="en";result.StudyTo="zh";
            }
            if(result.HearSlow){result.VoiceSpeed=.8;result.HearSlow=false;}
            if(!(result.VoiceSpeed>=.65 && result.VoiceSpeed<=1.5))result.VoiceSpeed=1;
            if(result.ToolsTheme!="dark" && result.ToolsTheme!="system")result.ToolsTheme="light";
            if(!ValidMotion(result.Motion))result.Motion="normal";
            if(!available)result.UseAppearance(Magic.OriginId);
            else result.RememberTime();
            if(Array.IndexOf(new[]{"left","right","top","bottom"},result.Edge)<0)result.Edge="";
            return result;
        }
        public bool Save(){
            RememberTime();
            foreach(string path in Routes()){
                string temp=null;
                try{
                    string parent=Path.GetDirectoryName(path);
                    Directory.CreateDirectory(parent);
                    if(File.Exists(path) && (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)continue;
                    string name=Path.Combine(parent,".yishi-"+Guid.NewGuid().ToString("N")+".tmp");
                    using(var output=new FileStream(name,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
                        temp=name;
                        var bytes=new UTF8Encoding(false).GetBytes(new JavaScriptSerializer().Serialize(this));
                        output.Write(bytes,0,bytes.Length);
                        output.Flush(true);
                    }
                    if(File.Exists(path))File.Replace(temp,path,null);else File.Move(temp,path);
                    temp=null;
                    return true;
                }catch(Exception ex){
#if DEV
                    Console.WriteLine("Settings write failed: "+ex);
#else
                    System.Diagnostics.Debug.WriteLine(ex.GetType().Name);
#endif
                }finally{
                    if(temp!=null)try{File.Delete(temp);}catch{}
                }
            }
            return false;
        }
    }
    internal sealed class Row {
        public int x,y,w,h;
        public double confidence {get;set;}
        public string text;
        public Box Rect { get { return new Box(x,y,w,h); } }
        internal LineFit Fit;
        internal bool Preserve;
        public Row(){}
        public Row(Box rect,string value){x=rect.Left;y=rect.Top;w=rect.Width;h=rect.Height;text=value;}
    }
    internal sealed class Label {
        public Box Rect; public string Value; public Color Base,TextColor; public int Lines;
        internal readonly LineFit Fit;
        internal SpokenLine Passage;
        internal Label WithText(string value,SpokenLine line){
            var item=(Label)MemberwiseClone();item.Value=value;item.Passage=line;return item;
        }
        internal Label(Row row,string text){
            Fit=row.Fit;Rect=Fit.Slot;Value=text;Lines=1;Base=Fit.Paper;TextColor=Fit.Color;
        }
    }
}
