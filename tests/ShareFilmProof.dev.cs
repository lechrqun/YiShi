// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Security.Cryptography;
using P=System.Drawing.Point;

namespace YiShi {
    internal static partial class InPlaceProof {
        static string VideoHash(string path){
            using(var f=File.OpenRead(path))using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(f));
        }
        static void Refused(Action action,string label){
            try{action();}catch(Exception){Check(true,label);return;}
            Check(false,label);
        }
        internal static int FilmShare(string[] args){
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
            using(log=TextWriter.Synchronized(new StreamWriter("share.log",false,System.Text.Encoding.UTF8){AutoFlush=true})){
                try{
                    var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                    SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                    var opt=new Options{Motion="off",GuideSeen=true,HolidayMusic=false,ToolsTheme="light",HearFrom="en",HearTo="zh",HearDual=true};
                    string root=Path.GetFullPath("独立收件人");
                    Directory.CreateDirectory(root);
                    var film=Path.Combine(root,"离线 试看.mp4");
                    File.Copy(args[0],film,false);
                    string original=VideoHash(film);
                    var cues=SubtitleFiles.Read(args[1]);
                    bool demo=args.Length>3 && args[3]=="--demo";
                    if(demo)foreach(var row in cues){string before=row.heard;row.heard=row.translated;row.translated=before;}
                    int expected=demo?6:9;
                    Check(cues.Count==expected,"load actual offline bilingual SRT");
                    Check(ResourceStore.InstalledCount==0,"no speech or translation models on recipient");
                    Check(SubtitleFiles.Companion(film)==null&&FilmContainer.Track(film)==null,"no false match");
                    string primary=Path.ChangeExtension(film,".yisub");
                    var plain=Path.Combine(root,"通用.srt");
                    var web=Path.Combine(root,"网页.vtt");
                    var native=Path.Combine(root,"一式合并.mp4");
                    var soft=Path.Combine(root,"通用轨道.mp4");
                    var hard=Path.Combine(root,"直接显示.mp4");
                    Action<FilmCopy,string> write=(kind,file)=>{
                        Studio.RenderCopy(kind,film,file,cues,true,CancellationToken.None,p=>{});
                        Check(File.Exists(file)&&new FileInfo(file).Length>32,"write "+kind+" "+new FileInfo(file).Length);
                    };
                    write(FilmCopy.YiSub,primary);
                    write(FilmCopy.Srt,plain);
                    write(FilmCopy.Vtt,web);
                    foreach(string file in new[]{primary,plain,web}){
                        var rows=SubtitleFiles.Read(file);
                        Check(rows.Count==cues.Count&&rows.Zip(cues,(a,b)=>a.startMs==b.startMs&&a.endMs==b.endMs&&
                            FilmFile.Subtitle(a,true)==FilmFile.Subtitle(b,true)).All(x=>x),"text/timing roundtrip "+Path.GetExtension(file));
                    }
                    Check(SubtitleFiles.Companion(film)==primary,"same-stem automatic pairing");
                    var one=YiSub.Decode(YiSub.Encode(cues,false));
                    Check(one.Count==expected&&one[0].heard==cues[0].translated,"only translation shared on request");
                    var damaged=File.ReadAllBytes(primary);damaged[30]^=4;
                    Refused(()=>YiSub.Decode(damaged),"detect modified document");
                    Refused(()=>write(FilmCopy.Movie,film),"cannot overwrite source");
                    Refused(()=>write(FilmCopy.YiSub,primary),"existing export preserved");
                    string abort=Path.Combine(root,"取消.mp4");
                    var cancel=new CancellationTokenSource();
                    Refused(()=>FilmContainer.Export(film,abort,YiSub.Encode(cues,true),cancel.Token,p=>cancel.Cancel()),"copy cancellation");
                    Check(!File.Exists(abort)&&!Directory.GetFiles(root,".YiShi-*").Any(),"cancel leaves no partial copy");
                    write(FilmCopy.Movie,native);
                    var copy=FilmContainer.Track(native);
                    Check(copy!=null&&copy.Count==expected&&copy[0].translated==cues[0].translated,"embedded YiShi subtitles");
                    string again=Path.Combine(root,"二次导出.mp4");
                    Studio.RenderCopy(FilmCopy.Movie,native,again,cues,true,CancellationToken.None,p=>{});
                    Check(VideoHash(again)==VideoHash(native),"re-export does not accumulate stale tracks");
                    Check(VideoHash(film)==original,"source bytes untouched");
                    var temp=Path.Combine(ResourceStore.Home,FilmTools.Name);
                    Directory.CreateDirectory(ResourceStore.Home);
                    using(var raw=File.OpenRead(args[2]))FilmTools.InstallChecked(raw,temp,CancellationToken.None);
                    Check(File.Exists(Path.Combine(temp,"LICENSE"))&&File.Exists(Path.Combine(temp,"ffmpeg.exe")),"verified optional FFmpeg build and license");
                    string relocate=Path.Combine(root,"moved","1.0.0");
                    ResourceStore.StageCopy(relocate,CancellationToken.None,null);
                    Check(File.Exists(Path.Combine(relocate,FilmTools.Name,"ffmpeg.exe"))&&File.Exists(Path.Combine(temp,"ffmpeg.exe")),"optional video component migrated with original preserved");
                    write(FilmCopy.Soft,soft);write(FilmCopy.Burn,hard);
                    var standard=FilmContainer.Track(soft);
                    if(standard!=null)log.WriteLine("mov_text count "+standard.Count+" first "+standard[0].startMs+" / "+standard[0].translated);
                    Check(standard!=null&&standard.Count==cues.Count&&Math.Abs(standard[0].startMs-cues[0].startMs)<20&&standard[0].translated==cues[0].translated,"MP4 movable text track import");
                    Check(FilmContainer.Track(hard)==null,"burned copy does not double-draw subtitles");
                    Check(VideoHash(film)==original,"original unchanged after all exports");
                    using(ui=new Controller(opt)){
                        ui.Dock.Sample=delegate{return new P(-99000,-99000);};Host.KeySample=delegate{return false;};
                        ui.Start(false,false);Wait(120);ui.GoDesk("film");Wait(130);Press("本地预译");
                        foreach(string name in new[]{film,native,soft,hard}){
                            Call("UseMedia",name);
                            var deck=FilmField<FilmDeck>("filmDeck");
                            PlayWait(()=>deck!=null&&deck.IsReady,12,"playable "+Path.GetFileName(name));
                            Check(deck.IsVideo&&deck.MutedInTests&&!ui.Room.Live,"local only, no translation invoked");
                            Check(deck.Count==(name==hard?0:expected),"appropriate subtitle layer");
                            deck.Seek(2100);Wait(260);
                            if(name!=hard)Check(deck.OnScreen.Contains(cues[0].translated),"automatic subtitle text");
                            Shot(Path.GetFileNameWithoutExtension(name));
                            if(name==film){
                                Press("导出与分享");Shot("分享选项");
                                Check(Find("保存一式字幕")!=null&&Find("标准 SRT")!=null,"native default and portable choices");
                                Call("HideChoices");
                            }
                        }
                        Call("UseMedia",web);
                        Check(FilmField<FilmDeck>("filmDeck").Count==expected,"manual subtitle selection");
                        var obj=new DataObject(DataFormats.FileDrop,new[]{web,film});
                        Call("ReceivePair",obj);
                        Check(FilmField<FilmDeck>("filmDeck").Count==expected&&FilmField<string>("mediaFile")==film,"pair drop in either order");
                        Check(ResourceStore.InstalledCount==0,"no resource downloads in playback flow");
                    }
                    log.WriteLine("PASS "+total+" checks, original test video retained. No actual speakers or clipboard.");return 0;
                }catch(Exception ex){log.WriteLine(ex);return 1;}
            }
        }
    }
    internal static class ShareFilmProof {
        [STAThread]static int Main(string[] a){return InPlaceProof.FilmShare(a);}
    }
}
