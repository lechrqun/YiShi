// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using Box=System.Drawing.Rectangle;
using Pt=System.Drawing.Point;
using Forms=System.Windows.Forms;

namespace YiShi {
    // Uses a private options directory, a dummy chat field and local WPF
    // controls. Nothing is captured and no real keystrokes are generated.
    internal static class PanelChecks {
        static int checks=0;
        static void Check(bool ok,string name){
            if(!ok)throw new Exception(name);
            checks++;
        }
        static void Geometry(){
            var opt=new Options();
            var f=new PaletteFace(opt);
            foreach(double density in new[]{.65,1,1.25,1.5,1.75,2,2.5}){
                foreach(var page in new[]{"","writing","src","dst","wsrc","wdst","find","look","faces","cute","cuteIcons","meadow","meadowIcons","album","albumIcons"}){
                    f.Reset();f.Page=page;f.Writing=f.CanUndo=true;
                    if(page=="album" || page=="albumIcons"){
                        if(!Friends.HasAlbum)continue;
                        f.Album=true;f.Meadow=f.Cartoon=false;f.Page=page=="album"?"look":"faces";
                    }
                    if(page=="cute" || page=="cuteIcons"){f.Cartoon=true;f.Page=page=="cute"?"look":"faces";}
                    if(page=="meadow" || page=="meadowIcons"){f.Meadow=true;f.Cartoon=false;f.Page=page=="meadow"?"look":"faces";}
                    if(page=="find")f.Find("");
                    var img=new DrawingVisual();
                    using(var d=img.RenderOpen())f.Paint(d,PaletteFace.W*density,PaletteFace.H*density,1);
                    var bounds=new Rect(0,0,PaletteFace.W*density,PaletteFace.H*density);
                    var rects=new List<Rect>();
                    foreach(string id in f.Labels.Keys){
                        var r=f.Target(id);
                        string tag=page+" "+id+" "+density;
                        Check(bounds.Contains(r) && r.Height>=23*density-0.01 && r.Width>21*density,"Bounds "+tag);
                        Check(f.Hit(new Point(r.X+r.Width/2,r.Y+r.Height/2))==id,"Dispatch "+tag);
                        Check(!rects.Any(prev=>Rect.Intersect(prev,r).Width>.005 && Rect.Intersect(prev,r).Height>.005),"Collision "+tag);
                        rects.Add(r);
                    }
                    if(page=="find")Check(f.Found.All(row=>!f.Target("jump."+row.Split('|')[0]).IsEmpty),"All results visible");
                    if(f.Page=="look" || f.Page=="faces"){
                        var shown=f.Album?Friends.Styles.Skip(Friends.LocalStart):f.Meadow?Friends.Styles.Skip(Friends.PetCount).Take(Friends.LocalStart-Friends.PetCount):f.Cartoon?Friends.Styles.Take(Friends.PetCount):Magic.ClassicStyles;
                        Check(shown.All(id=>!f.Target("theme."+id).IsEmpty),"All visible styles");
                        Check(Magic.Styles.Except(shown).All(id=>f.Target("theme."+id).IsEmpty),"No hidden hit areas");
                        Check(!f.Target("holidaySound").IsEmpty==(f.Meadow && f.Page=="look"),"Holiday switch scoped to meadow");
                    }
                    if(page=="src" || page=="wsrc" || page=="dst" || page=="wdst")
                        Check(Language.All.All(l=>!f.Target("lang."+l.Code).IsEmpty),"All languages");
                }
                foreach(Box view in new[]{new Box(-1080,-350,1080,1920),new Box(0,0,800,558),new Box(0,0,2560,1540),new Box(2200,100,5120,1400)}){
                    foreach(int at in new[]{view.Left,view.Right-66,view.Left+view.Width/2})
                        Check(view.Contains(Palette.Place(new Box(at,view.Bottom-70,66,66),view,density)),"DPI fit");
                }
            }
            foreach(var phrase in new[]{"倪克斯女神","尼克斯女神","夜之女神","nyx","卡罗牌","塔罗牌"}){
                f.Find(phrase);Check(f.Found.Any(row=>row.StartsWith("meadow|")),"Search "+phrase);
            }
            foreach(var theme in Magic.Styles){
                bool album=Friends.Local(Friends.Index(theme)),pet=Friends.Index(theme)>=0,wide=Friends.Wide(Friends.Index(theme));
                f.Find(Magic.StyleName(theme));
                Check(f.Found.Any(x=>x.StartsWith(album?"album|":wide?"meadow|":pet?"cute|":"look|")),theme+" search");
                f.Find(Magic.AfterName(theme));
                Check(f.Found.Any(x=>x.StartsWith(album?"albumIcons|":wide?"meadowIcons|":pet?"cuteIcons|":"faces|")),theme+" symbol");
            }
            for(int display=0;display<2;display++){
                double len=display==0?1.33:2.72;
                foreach(double hz in new[]{24,30,60,90,120,144}){
                    double prev=0,finish=0;
                    for(int i=0;i<hz*len*4;i++){
                        double u=i/(hz*len);
                        double p=Chart.WaitingMoon(u);
                        Check(p>=prev && p<=.996,"Monotone while waiting");
                        if(u<LunarFlight.Land)Check(Math.Abs(p-u)<.00001,"Moon is independent of worker");
                        if(finish==0 && MoonTide.Sweep(p/MoonTide.Stage)>=1)finish=u*len;
                        prev=p;
                    }
                    Check(finish>0 && finish<.465*len+1.1/hz,"Complete stroke");
                }
            }
            Console.WriteLine("PASS panel geometry, hit targets, all pages, placement, search and moon clock ("+checks+" checks)");
        }
        static async Task Click(PaletteFace f,string id){
            var r=f.Target(id);
            Check(!r.IsEmpty,"Missing "+id+" on "+f.Page);
            var at=new Point(r.X+r.Width/2,r.Y+r.Height/2);
            f.Press(at,false);f.Press(at,true);
            await Task.Delay(70);
        }
        static async Task Test(Application app,bool editor){
            Controller c=null;Window stub=null;int result=1;
            try{
                Geometry();
                var area=Forms.Screen.PrimaryScreen.WorkingArea;
                var chat=new TextBox{Text="draft safe",CaretIndex=3};
                if(editor){
                    stub=new Window{Width=90,Height=42,Content=chat,WindowStyle=WindowStyle.None,Title="YiShi test field",
                        Opacity=.001,ShowInTaskbar=false,Topmost=false};
                    stub.Show();stub.Activate();chat.Focus();await Task.Delay(90);
                }
                var focus=Win.GetForegroundWindow();
                var opt=new Options{Source="en",Target="zh",Style=Magic.MoonId,AutoHide=false};
                c=new Controller(opt);
                c.Menu.Opacity=.001;c.Wand.Opacity=.001;c.Fx.Opacity=.001;c.Hint.Opacity=.001;
                bool escape=false;
                c.Menu.KeySample=key=>key==27 && escape;
                c.Start(false,false);c.ShowSettings();await Task.Delay(340);
                var f=c.Menu.Face;
                Check(c.Menu.IsVisible && c.Menu.Excluded && area.Contains(c.Menu.Bounds),"Real menu native bounds");
                Check(f.Children.Count==f.Labels.Count && f.Children.Count>=20,"Windows button peers");
                await Click(f,"dark");await Click(f,"follow");await Click(f,"precise");
                Check(opt.Dark && !opt.Follow && opt.Precision,"Home switches");
                Check(Options.Load().Dark && Options.Load().Precision,"Persistence");
                await Click(f,"dst");await Click(f,"lang.fr");
                Check(opt.Target=="fr" && opt.Source=="en" && f.Page=="","French");
                await Click(f,"swap");Check(opt.Source=="fr" && opt.Target=="en","Swap");
                await Click(f,"src");await Click(f,"lang.en");
                Check(opt.Source=="en" && opt.Target=="fr","Same code swaps");
                await Click(f,"writing");await Click(f,"wdst");await Click(f,"lang.ja");await Click(f,"delay.850");
                Check(opt.WriteTo=="ja" && opt.WriteDelay==850 && opt.Target=="fr" && f.Page=="writing","Write scope");
                await Click(f,"look");await Click(f,"motion.slow");await Click(f,"edge");
                Check(opt.Motion=="slow" && opt.AutoHide,"Motion & dock");
                await Click(f,"faces");await Click(f,"previous");Check(f.Page=="look","Appearance return");
                await Click(f,"tab.cartoon");Check(f.Cartoon && !f.Target("theme.dango").IsEmpty,"Open cartoon collection");
                await Click(f,"faces");Check(f.Cartoon && f.Page=="faces","Compare cartoons");
                await Click(f,"tab.traditional");Check(!f.Cartoon && !f.Target("theme.moon-tide").IsEmpty,"Classic faces");
                await Click(f,"tab.cartoon");await Click(f,"previous");Check(f.Cartoon && f.Page=="look","Return to cartoons");
                if(Friends.HasAlbum){
                    await Click(f,"tab.album");
                    Check(f.Album && !f.Target("theme."+Friends.Styles[Friends.LocalStart]).IsEmpty,"Album page");
                    await Click(f,"faces");Check(f.Album && f.Page=="faces","Album icons");
                    await Click(f,"previous");
                }else Check(f.Target("tab.album").IsEmpty,"No personal tab in public build");
                await Click(f,"tab.meadow");
                Check(f.Meadow && !f.Cartoon && !f.Target("theme.arcana").IsEmpty && !f.Target("theme.snow-gift").IsEmpty,"Meadow pages");
                Check(opt.HolidayMusic,"Music preference on new options");
                await Click(f,"holidaySound");Check(!opt.HolidayMusic && !Options.Load().HolidayMusic,"Mute persists");
                await Click(f,"faces");Check(!f.Target("theme.nyx").IsEmpty && f.Target("theme.post-wolf").IsEmpty && f.Target("holidaySound").IsEmpty,"Nyx available, retired styles hidden");
                await Click(f,"previous");await Click(f,"holidaySound");
                Check(opt.HolidayMusic && Options.Load().HolidayMusic,"Music preference restored");
                await Click(f,"general");c.Action("about");Check(f.Pane=="general" && c.desk.Section=="about","About");
                c.Action("help");Check(f.Pane=="general" && c.desk.Section=="help","Shortcuts");
                Check(Win.GetForegroundWindow()==focus,"Ordinary clicks never take focus");
                if(editor){
                    await Click(f,"find");var e=c.Menu.SearchControl;
                    Check(e!=null && e.IsKeyboardFocusWithin,"Keyboard belongs to search");
                    e.Text="翻译";await Task.Delay(80);
                    Check(f.Found.Count>2 && f.Finding,"Search filters");
                    e.Text="摇落月";await Task.Delay(80);
                    Check(f.Found.Count==1,"Search for a theme");
                    f.SearchKey(Key.Enter);await Task.Delay(100);
                    Check(f.Page=="look" && !e.IsVisible && e.Text=="","Search goes to page, clears query");
                    Check(Win.GetForegroundWindow()==focus && chat.Text=="draft safe","Return focus to dummy chat");
                    await Click(f,"find");e.Text="布丁";await Task.Delay(85);f.SearchKey(Key.Enter);await Task.Delay(75);
                    Check(f.Cartoon && f.Page=="look" && !f.Target("theme.flan").IsEmpty,"Search finds cartoon");
                    await Click(f,"find");e.Text="圣诞配乐";await Task.Delay(85);f.SearchKey(Key.Enter);await Task.Delay(75);
                    Check(f.Meadow && f.Page=="look" && !f.Target("holidaySound").IsEmpty,"Search finds holiday music");
                    await Click(f,"find");e.Text="missing-e908";await Task.Delay(50);
                    Check(f.Found.Count==0,"Empty search");
                    f.SearchKey(Key.Escape);await Task.Delay(75);
                    Check(f.Page=="look" && !f.Finding && !e.IsVisible,"Escape restores page");
                }
                await Click(f,"screen");await Click(f,"lookCard");await Click(f,"theme."+Magic.MoonId);
                Check(!c.Menu.IsVisible && c.Fx.IsVisible && !c.On,"Theme previews without translation");
                c.Fx.Stop();c.OpenMenu();await Task.Delay(170);
                await Click(f,"look");await Click(f,"tab.cartoon");await Click(f,"theme.flan");
                Check(Options.Load().Style=="flan" && c.Fx.IsVisible && !c.On,"Persist cartoon with preview");
                c.Fx.Stop();c.OpenMenu();await Task.Delay(160);
                await Click(f,"look");Check(f.Cartoon && !f.Target("theme.flan").IsEmpty,"Current theme page remembered");
                c.ShowSettings();Check(c.Menu.IsVisible,"Settings request does not toggle off");
                await Click(f,"close");Check(!c.Menu.IsVisible && c.Wand.IsVisible,"Close leaves wand");
                c.ShowSettings();await Task.Delay(125);escape=true;await Task.Delay(180);escape=false;
                Check(!c.Menu.IsVisible,"Escape dismisses settings");
                c.ShowSettings();await Task.Delay(120);await Click(f,"dark");await Click(f,"dark");
                Check(opt.Dark && Options.Load().Dark,"Rapid toggles preserve the last state");
                await Click(f,"close");
                var sample=new DraftTest.FakeWindow{Text="模拟草稿"};
                c.Writer.Start(sample,opt);c.ShowSettings();await Task.Delay(100);
                Check(c.Writer.Active && c.Menu.IsVisible,"Private session started");
                c.PrivacyStop();c.PrivacyStop();await Task.Delay(155);
                Check(!c.Writer.Active && !c.On && !c.Busy && !c.Layer.IsVisible && !c.Fx.IsVisible &&
                    !c.Menu.IsVisible && c.Room==null && sample.Writes==0 && sample.Text=="模拟草稿",
                    "Session lock and suspend must end private activities without resuming or touching drafts");
                Console.WriteLine("PASS switches, languages, preview, accessibility and focus; editor="+editor+" total "+checks);
                result=0;
            }catch(Exception e){Console.WriteLine("FAIL "+e);}
            finally{if(c!=null)c.Dispose();if(stub!=null)stub.Close();app.Shutdown(result);}
        }
        [STAThread]static int Main(string[] args){
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            app.Startup+=async delegate{await Test(app,Array.IndexOf(args,"--editor")>=0);};
            return app.Run();
        }
    }
}