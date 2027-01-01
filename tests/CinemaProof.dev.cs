// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Forms=System.Windows.Forms;

namespace YiShi {
    internal sealed partial class FilmDeck {
        internal void TestExpand(){Expand();}
        internal void TestReveal(){Reveal();}
        internal bool TestShown{get{return expanded.ControlsShown;}}
        internal bool Covered{get{return covered;}}
        internal string MovieCaption{get{return expanded.Caption.Text;}}
        internal int MediaTime{get{return (int)source.Position.TotalMilliseconds;}}
        internal void TestRate(){Rate();}
    }
    internal static partial class InPlaceProof {
        [DllImport("user32.dll")] static extern IntPtr GetThreadDesktop(uint thread);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern bool GetUserObjectInformation(IntPtr h,int item,System.Text.StringBuilder text,int len,out int used);
        internal static int Cinema(string dir){
            using(log=TextWriter.Synchronized(new StreamWriter("cinema.txt",false,System.Text.Encoding.UTF8){AutoFlush=true})){
                try{
                    var name=new System.Text.StringBuilder(240);int length;
                    if(!GetUserObjectInformation(GetThreadDesktop(GetCurrentThreadId()),2,name,480,out length)
                        ||!name.ToString().StartsWith("YishiProof_"))throw new InvalidOperationException("Isolated desktop only");
                    var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                    SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                    StudioUI.Configure("light");
                    var test=File.ReadAllLines(Path.Combine(dir,"ref.tsv")).Select(x=>x.Split('\t')).ToArray();
                    var rows=test.Select(x=>new SpokenLine{startMs=int.Parse(x[2]),endMs=int.Parse(x[3]),heard=x[4],translated=x[5]}).ToList();
                    var cursor=new PersonalAudio.Cursor(1570,1.25);cursor.Played(60000,60000);
                    Check(cursor.Position==2820,"倍速时按已播放的采样数换算媒体时间");
                    var guard=new FilmDeck.SyncGuard();
                    Check(!guard.Correct(1650,1640,30)&&!guard.Correct(1650,-1,60),"未准备好和细小抖动不触发校正");
                    Check(!guard.Correct(600,130,100)&&!guard.Correct(630,160,130)&&!guard.Correct(660,190,160)&&guard.Correct(690,220,190)&&!guard.Correct(720,250,220),"独立音轨持续偏离才校正并限制重复跳转");
                    foreach(var stem in new[]{"scene","delayed"}){
                        string movie=Path.Combine(dir,stem+".mp4");
                        int delayed=stem=="scene"?0:1375;
                        byte[] bytes;
                        using(var s=new MemoryStream()){
                            FilmFile.Decode(movie,CancellationToken.None,b=>s.Write(b,0,b.Length));bytes=s.ToArray();
                        }
                        File.WriteAllBytes(stem+".raw",bytes);
                        int heard=0;while(heard+1<bytes.Length&&Math.Abs((int)BitConverter.ToInt16(bytes,heard))<310)heard+=2;
                        Check(Math.Abs(heard/32-1558-delayed)<65,stem+" 预译轨首句 "+heard/32+"ms");
                        int first=-1;
                        PersonalAudio.Render(movie,0,1,CancellationToken.None,(hz,ch,b,next)=>{
                            int index=0;
                            while(b!=null){
                                if(first==-1)for(int n=0;n<b.Length;n+=2*ch)
                                    if(Math.Abs((int)BitConverter.ToInt16(b,n))>310){first=(int)((long)(index+n)*1000/hz/(2*ch));break;}
                                index+=b.Length;b=next();
                            }
                        });
                        Check(Math.Abs(first-heard/32)<12,stem+" 原声与识别轨对齐，首句 "+first+"ms");
                    }
                    var opt=new Options{HearDual=true,HearSize=1};
                    var deck=new FilmDeck(Path.Combine(dir,"scene.mp4"),opt,()=>{},(s,b)=>log.WriteLine(s));
                    var preview=new Window{Content=deck.Inline(),Width=540,Height=668,ShowInTaskbar=false};
                    preview.Show();
                    for(int i=0;i<120&&!deck.IsReady;i++)Wait(75);
                    Check(deck.IsReady&&deck.IsVideo&&deck.MutedInTests,"真实 MP4 画面就绪，隔离静音");
                    deck.Reset(true,null);foreach(var r in rows)deck.Add(r);deck.Finish(false);
                    deck.TestExpand();Wait(330);
                    var w=deck.Expanded;var h=new WindowInteropHelper(w).Handle;
                    var orig=Win.WindowBox(h);
                    var wand=new Wand();
                    wand.Present(Wand.Place(new System.Drawing.Point(180,174)));
                    var dock=new EdgeDock(wand,new Options{AutoHide=true},()=>false);
                    dock.Sample=()=>new System.Drawing.Point(-95000,-95000);
                    dock.Start(false);Wait(90);
                    Check(dock.Grip.IsVisible&&!wand.IsVisible,"进入全屏前处于贴边状态");
                    var mark=new List<bool>();deck.Theater=b=>{mark.Add(b);dock.Cinema(b,false);};
                    deck.Toggle();Wait(680);
                    Check(deck.IsPlaying&&deck.ActiveIndex<0&&deck.MovieCaption=="","片头无对白时无提前字幕");
                    deck.TestFull();Wait(350);
                    var expected=Forms.Screen.FromHandle(h).Bounds;
                    var actual=Win.WindowBox(h);
                    Check(w.WindowStyle==WindowStyle.None&&actual==expected,"全屏覆盖当前显示器 "+actual+" / "+expected);
                    log.WriteLine("active "+w.IsActive+" protected "+deck.Covered);
                    Check(deck.IsPlaying,"全屏切换不暂停");
                    Check(deck.Covered&&dock.Watching&&!dock.Grip.IsVisible&&!wand.IsVisible,"全屏收起悬浮球和贴边把手");
                    for(int i=0;i<80&&deck.PositionMs<1800;i++)Wait(30);
                    Check(deck.ActiveIndex==0&&deck.MovieCaption.Contains(rows[0].heard)&&deck.MovieCaption.Contains(rows[0].translated),"首句出现，保留双语");
                    deck.Pause();int held=deck.PositionMs;Wait(2300);
                    Check(held==deck.PositionMs && !deck.TestShown,"全屏暂停保持时间，控件自动隐藏");
                    Check(!Tree<Button>(w).Any(x=>x.IsVisible)&&!Tree<ProgressBar>(w).Any(x=>x.IsVisible),"没有按钮、进度条和列表遮挡");
                    Shot("full",w);
                    deck.TestReveal();Wait(90);
                    Check(deck.TestShown&&Tree<Button>(w).Any(x=>x.IsVisible&&x.Content as string=="退出全屏"),"交互时临时显示控制条");
                    Shot("controls",w);Wait(2200);
                    Check(!deck.TestShown,"再次自动收起");
                    foreach(int n in new[]{1,3,6,9,0,4}){
                        deck.Seek(int.Parse(test[n][0])+260);Wait(90);
                        Check(deck.ActiveIndex==n&&deck.MovieCaption.Contains(rows[n].heard),"定位对白 "+n);
                        deck.Seek(int.Parse(test[n][1])+800);Wait(60);
                        Check(deck.ActiveIndex<0&&deck.MovieCaption=="","句间停顿 "+n);
                    }
                    deck.TestJump(2);Wait(360);deck.TestRate();Wait(200);
                    Check(deck.IsPlaying&&deck.ActiveIndex==2&&Math.Abs(deck.PositionMs-deck.MediaTime)<125,"跳转、续播、倍速及媒体时间同步");
                    deck.TestFull();Wait(220);
                    Check(Win.WindowBox(h)==orig && w.WindowStyle==WindowStyle.SingleBorderWindow&&!w.Topmost,"退出还原原窗口 "+Win.WindowBox(h)+" / "+orig);
                    Check(deck.IsPlaying,"退出全屏仍在播放");
                    Check(!dock.Watching&&dock.Grip.IsVisible&&!wand.IsVisible,"退出全屏还原贴边状态");
                    dock.Wake();Wait(70);Check(wand.IsVisible,"测试展开悬浮球");
                    deck.Pause();w.WindowState=WindowState.Maximized;Wait(200);deck.TestFull();Wait(160);deck.TestFull();Wait(160);
                    Check(w.WindowState==WindowState.Maximized,"还原最大化状态");
                    deck.TestFull();Wait(200);w.Close();Wait(190);
                    Check(deck.Expanded==null&&!deck.Covered&&mark.Count%2==0,"关闭窗口释放全屏状态 "+mark.Count);
                    Check(wand.IsVisible&&!dock.Watching,"关闭播放器还原展开的悬浮球");
                    dock.Dispose();wand.Close();
                    deck.Dispose();preview.Close();
                    var loc=Locations.SettingsRoot;
                    Check(Locations.Same(loc,SetupFlow.Root)&&Package.Preview,"历史储存在独立试用目录");
                    var video=Path.Combine(dir,"scene.mp4");
                    var prefs=new Options{HearFrom="en",HearTo="zh",HearDual=true,StudioDetached=true,BetterFilm=false};
                    var room=new Studio(prefs);
                    var screen=Forms.Screen.PrimaryScreen.Bounds;
                    room.Open(0,screen,null,new System.Drawing.Rectangle(10,220,48,48));Wait(230);
                    Check(Tree<Button>(room).Any(b=>System.Windows.Automation.AutomationProperties.GetName(b)=="预译历史"&&b.IsVisible),"影视页提供预译历史入口");
                    Shot("film-page",room);
                    room.TryFilm(video,true);
                    for(int i=0;i<900&&room.Live;i++)Wait(100);
                    var saved=FilmHistory.Find(video,"en","zh");
                    Check(saved!=null&&saved.Count==10,"本地预译自动保存 "+room.HistoryMessage);
                    var decoded=saved.Read();
                    Check(decoded.Count==10&&decoded[0].ExactTime&&decoded[0].translated.Length>0&&Math.Abs(decoded[0].startMs-1558)<150,"保存双语和时间轴");
                    Check(FilmHistory.Find(video,"zh","en")==null,"不误用另一种翻译方向");
                    room.CinemaDeck.Seek(10500);Wait(250);room.CinemaDeck.Pause();Wait(100);
                    Shot("finished",room);room.Close();Wait(300);
                    var entry=FilmHistory.List().Single();
                    Check(Math.Abs(entry.Resume-10500)<150,"保存上次位置 "+entry.Resume);
                    var again=new Studio(prefs);again.Open(0,screen,null,new System.Drawing.Rectangle(10,220,48,48));Wait(100);
                    again.HistoryPage();Wait(230);Shot("history",again);
                    again.TryHistory(entry);Wait(950);
                    Check(again.CinemaDeck!=null&&again.CinemaDeck.Count==10&&again.CinemaDeck.IsPlaying&&again.CinemaDeck.PositionMs>10400,"历史打开原片并续播");
                    again.CinemaDeck.Pause();again.Close();Wait(150);
                    var more=new Studio(prefs);more.Open(0,screen,null,new System.Drawing.Rectangle(10,220,48,48));Wait(160);
                    more.TryFilm(video,false);Wait(700);
                    Check(more.CinemaDeck.Count==10&&!more.Live&&more.CinemaDeck.PositionMs>=10400,"重开文件自动加载且不重复识别");
                    more.Close();Wait(130);
                    Check(!entry.Matches(Path.Combine(dir,"delayed.mp4")),"同类其他影片不匹配");
                    Check(FilmFile.Srt(entry.Read(),true).Contains(" --> "),"字幕可独立导出");
                    entry.Remove();
                    Check(File.Exists(video)&&FilmHistory.List().Count==0&&!File.Exists(entry.ResumeFile),"仅删除本机记录及进度，原片保留");
                    log.WriteLine("PASS total "+total);return 0;
                }catch(Exception e){log.WriteLine(e);return 1;}
            }
        }
    }
    internal sealed partial class Studio {
        internal FilmDeck CinemaDeck {get{return filmDeck;}}
        internal string HistoryMessage {get{return status.Text;}}
        internal void TryFilm(string movie,bool run){
            PickMode(2);LoadFilm(movie,null);
            if(run && tab==0 && mode==2 && mediaFile==movie)PrepareFile(++sessionID);
        }
        internal void TryHistory(FilmHistory record){OpenHistory(record);}
        internal void HistoryPage(){ShowHistory(0);}
    }
    internal static class CinemaProof{
        [STAThread] static int Main(string[] args){return InPlaceProof.Cinema(args[0]);}
    }
}
