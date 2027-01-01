// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Windows.Threading;
namespace YiShi {
    internal static class R4Proof {
        [STAThread]static int Main(string[] args){return InPlaceProof.R4Checks(args);}
    }
    internal static partial class InPlaceProof {
        static void DispatchDrop(DropMedia item){
            typeof(Controller).GetMethod("OfferMedia",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(ui,new object[]{item});
            Wait(120);
        }
        internal static int R4Checks(string[] args){
            using(log=new StreamWriter("checks.txt",false,System.Text.Encoding.UTF8){AutoFlush=true}){
                try{
                    if(!File.Exists("fixture.test")||!Package.Preview||!Locations.Same(Environment.CurrentDirectory,SetupFlow.Root))throw new Exception("isolated preview only");
                    var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                    SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                    string desktop=Path.GetFullPath(@"..\links-"+new DirectoryInfo(Environment.CurrentDirectory).Name),old=Path.GetFullPath("..\\"+"old-"+new DirectoryInfo(Environment.CurrentDirectory).Name),data=Path.GetFullPath(@"..\data\1.0.0");
                    Directory.CreateDirectory(desktop);
                    Locations.PointTo(old,data);
                    Check(ExistingTrial.Known(old),"recognized previous R3 shell");
                    string exe=Path.Combine(old,"一式.exe");
                    string link=UserShortcut.CreateIn(desktop,exe);
                    Check(ExistingTrial.FindInstall(desktop,new string[0])==old,"find non-default install by verified shortcut");
                    Check(ExistingTrial.SelectFolder(old)==old,"no nested installation");
                    string detected=ExistingTrial.FindInstall(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),new string[0]);
                    if(detected!=null)Check(ExistingTrial.Known(detected),"recognize existing shortcut read-only");
                    else log.WriteLine("NO existing desktop target");
                    Check(ExistingTrial.Target(args[1])==args[1],"use an existing resource root directly");
                    ResourceStore.SelectForSetup(Path.GetFullPath(args[1]));
                    Check(ResourceStore.InstalledCount==40,"all forty existing component inventories reusable (read-only)");
                    ResourceShelf.Select(args[0],false);
                    var route=new ResourceChoice();
                    Check(route.Required(SetupFlow.Parts(3))==0,"complete local media, zero network needed");
                    SetupFlow.InstallResources(3,data,CancellationToken.None,(name,p)=>{});
                    Check(ResourceStore.InstalledCount==10,"offline data installed");
                    var wizard=new SetupWindow(3);wizard.SetExisting(old);wizard.Show();Wait(120);
                    Check(Tree<Button>(wizard).Any(b=>Caption(b)=="更新一式"),"upgrade option visible");
                    Shot("update",wizard);wizard.Close();
                    int callbacks=0;
                    SetupFlow.InstallResources(3,data,CancellationToken.None,(s,p)=>callbacks++);
                    Check(callbacks==0,"reuse without download or reinstall");
                    string mismatch=Path.Combine(data,"lang-zh","extra.test");
                    File.WriteAllText(mismatch,"fixture");
                    SetupFlow.InstallResources(3,data,CancellationToken.None,(s,p)=>callbacks++);
                    Check(callbacks>0&&!File.Exists(mismatch)&&ResourceStore.InstalledCount==10&&Directory.GetDirectories(data,".original-lang-zh-*").Any(),"repair a damaged component with backup");
                    bool rejected=false;
                    try{SetupFlow.CheckUpgrade(desktop,data);}catch(ArgumentException){rejected=true;}
                    Check(rejected,"unrelated nonempty directory rejected");
                    var settings=Path.Combine(old,"options.json");var archive=Path.Combine(old,"译文截图","sample");
                    Directory.CreateDirectory(Path.GetDirectoryName(archive));File.WriteAllText(archive,"image");
                    File.WriteAllText(settings,"{\"Source\":\"ja\"}");
                    SetupFlow.CopyShell(Path.GetFullPath("next"),old,data,true,true);
                    Check(File.Exists(exe)&&File.ReadAllText(archive)=="image"&&File.ReadAllText(settings).Contains("ja"),"updated retaining preferences and screenshot fixture");
                    Check(Directory.Exists(SetupFlow.Previous)&&File.Exists(Path.Combine(SetupFlow.Previous,"一式.exe")),"old executable backed up");
                    Check(UserShortcut.CreateIn(desktop,exe,true)==link,"reuse shortcut");
                    var clean=Path.GetFullPath(@"..\clean-"+new DirectoryInfo(Environment.CurrentDirectory).Name);
                    Locations.PointTo(clean,data);File.WriteAllText(Path.Combine(clean,"options.json"),"old");
                    SetupFlow.CopyShell(Path.GetFullPath("next"),clean,data,true,false);
                    Check(!File.Exists(Path.Combine(clean,"options.json"))&&File.ReadAllText(Path.Combine(SetupFlow.Previous,"options.json"))=="old","optional reset preserves old profile in backup");
                    var stateFile=Options.FileName;
                    if(File.Exists(stateFile)&&!Path.GetFullPath(stateFile).StartsWith(Path.GetFullPath("..")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new Exception("unsafe profile");
                    Directory.CreateDirectory(Path.GetDirectoryName(stateFile));
                    File.WriteAllText(stateFile,"{\"HearDual\":false}");
                    Check(Options.Load().HearDual,"old single-language preference migrates to bilingual");
                    File.WriteAllText(stateFile,"{\"HearDual\":false,\"FilmFormatChosen\":true}");
                    Check(!Options.Load().HearDual,"new explicit single-language preference remembered");
                    var opt=new Options{GuideSeen=true,AutoHide=false,Motion="off",HolidayMusic=false,ToolsTheme="light",HearFrom="en",HearTo="zh"};
                    using(ui=new Controller(opt)){
                        ui.Dock.Sample=delegate{return new System.Drawing.Point(-99000,-99000);};Host.KeySample=delegate{return false;};
                        ui.Start(false,false);Wait();
                        Check(ui.Wand.AllowDrop&&ui.Dock.Grip.AllowDrop&&Host.AllowDrop,"media drop targets");
                        var allowed=ui.Wand.AllowRightShot;
                        ui.Wand.AllowRightShot=()=>true;
                        var p0=Win.Center(ui.Wand.Bounds);
                        ui.Wand.Pointer(0x204,p0,false);ui.Wand.Pointer(0x205,p0,false);
                        typeof(Controller).GetMethod("Cancel",BindingFlags.NonPublic|BindingFlags.Instance).Invoke(ui,new object[]{false});
                        Wait(650);Check(Host.IsVisible,"single right click survives background cancellation");
                        ui.Wand.AllowRightShot=allowed;
                        Wait(100);Shot("screen");Check(Host.IsVisible&&!Host.Topmost,"menu in normal z band");
                        ui.GoDesk("general");Wait(120);Shot("settings");
                        foreach(var culture in Language.All){
                            var select=Tree<ComboBox>(Host).First(x=>x.Items.Count==15);
                            select.SelectedIndex=Array.IndexOf(Language.All,culture);Wait(100);
                            Check(I18n.Code==culture.Code && (culture.Code=="zh"||I18n.Count>2000)&&opt.HearFrom=="en"&&opt.HearTo=="zh","language "+culture.Code);
                            if(culture.Code=="en"||culture.Code=="ja"||culture.Code=="de")Shot("settings-"+culture.Code);
                            Check(StudioUI.Raw("屏幕翻译").Text=="屏幕翻译","literal subtitle unmodified "+culture.Code);
                            if(culture.Code=="en"){
                                Check(Options.Load().InterfaceLanguage=="en","language persisted");
                                ui.GoDesk("quick");Wait(150);Shot("quick-en");
                                ui.GoDesk("general");Wait();
                            }
                        }
                        var src=Path.GetFullPath("sample.mp4");
                        var item=DropMedia.Read(new DataObject(DataFormats.FileDrop,new[]{src}));
                        Check(item!=null&&item.File==src,"single local video");
                        Check(DropMedia.Read(new DataObject(DataFormats.FileDrop,new[]{src,src}))==null,"reject two videos");
                        foreach(var c in new[]{"en","zh"}){
                            Tree<ComboBox>(Host).First(x=>x.Items.Count==15).SelectedIndex=Array.FindIndex(Language.All,q=>q.Code==c);Wait(120);
                            ui.GoDesk("screen");Wait();Shot("screen-"+c);
                            DispatchDrop(item);Shot("drop-"+c);
                            Check(Tree<CheckBox>(Host).Any(q=>(q.Content as string)==I18n.T("双语字幕")&&q.IsChecked==true),"bilingual "+c);
                            if(c=="en"){Call("HideChoices");ui.GoDesk("general");Wait();}
                        }
                        Press("只翻译音轨并导出字幕");Wait();
                        Check(ui.Room.Live&&FilmField<FilmDeck>("filmDeck")==null,"audio-only export without starting player");
                        PlayWait(()=>!ui.Room.Live,150,"offline audio translation");Wait(200);Shot("export");
                        var rows=FilmField<List<SpokenLine>>("subtitles");
                        Check(rows.Count>0&&rows.Any(x=>FilmFile.Subtitle(x,true).Contains("\n")),"bilingual rows "+rows.Count);
                        string sub=Path.GetFullPath("sample.srt");
                        File.WriteAllText(sub,FilmFile.Srt(rows,true));
                        Check(File.ReadAllText(sub).Contains(rows[0].translated),"bilingual SRT");
                        Call("HideChoices");var pair=DropMedia.Read(new DataObject(DataFormats.FileDrop,new[]{sub,src}));
                        Check(pair!=null&&pair.File==src&&pair.Track==sub,"paired media drop");
                        DispatchDrop(pair);Press("直接打开原片或已有字幕");
                        var deck=FilmField<FilmDeck>("filmDeck");PlayWait(()=>deck.IsReady,10,"player ready");
                        Check(deck.Count==rows.Count&&deck.MutedInTests&&!ui.Room.Live,"open existing subtitles without translating");
                        deck.Pause();File.Move(sub,"other.srt");string second=Path.GetFullPath("second.mp4");File.Copy(src,second);
                        DispatchDrop(new DropMedia{File=second});Press("边看边翻译");
                        deck=FilmField<FilmDeck>("filmDeck");
                        PlayWait(()=>deck.IsPlaying&&deck.Count>0,120,"play while translating");
                        Check(deck.MutedInTests,"silent synthetic playback");
                        PlayWait(()=>deck.OnScreen.Contains("\n"),25,"visible bilingual subtitle cue");Shot("playing");ui.Room.StopLive(true);deck.Pause();
                        DispatchDrop(item);Press("先预译，完成后再看");Wait(120);
                        deck=FilmField<FilmDeck>("filmDeck");Check(ui.Room.Live&&!deck.IsPlaying,"pretranslate paused");ui.Room.StopLive(true);
                    }
                    log.WriteLine("PASS total "+total);return 0;
                }catch(Exception e){log.WriteLine(e);return 1;}
            }
        }
    }
}