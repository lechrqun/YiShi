// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Windows;
using System.Threading;
using System.Windows.Threading;
using System.Windows.Media;
using System.Windows.Controls;
namespace YiShi {
    internal static partial class InPlaceProof {
        internal static int MediaImport(string[] args){
            Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
            using(log=TextWriter.Synchronized(new StreamWriter("checks.txt",false,System.Text.Encoding.UTF8){AutoFlush=true})){
                try{
                    if(!File.Exists("preview.tag") || args.Length!=1 || !File.Exists(args[0]))throw new Exception("test WAV missing");
                    var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                    SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                    using(ui=new Controller(new Options{GuideSeen=true,Motion="off",HolidayMusic=false})){
                        ui.Dock.Sample=delegate{return new System.Drawing.Point(-99000,-99000);};Host.KeySample=delegate{return false;};
                        ui.Start(false,false);Wait();ui.GoDesk("learn");Wait(100);Press("听力馆");Press("我的导入");
                        Call("ImportLesson",args[0]);Press("播放");
                        var p=ReadStudio<MediaPlayer>("localPlayer");
                        Check(p!=null && p.IsMuted,"private player muted");
                        Until(()=>p.NaturalDuration.HasTimeSpan && p.Position.TotalSeconds>0.35,"sample audio playing",8500);
                        Call("TogglePlayer");Wait(300);
                        var before=p.Position;Wait(380);
                        Check((p.Position-before).Duration().TotalMilliseconds<60,"pause keeps position");
                        p.Position=TimeSpan.FromSeconds(4);Call("TogglePlayer");Wait(590);
                        Check(p.Position.TotalSeconds>4,"seek and resume");Shot("playing");
                        Call("RateLesson");Press("1.5×");Wait(100);
                        Check(Math.Abs(p.SpeedRatio-1.5)<0.01,"media playback speed");
                        Press("停止");Check(ReadStudio<MediaPlayer>("localPlayer")==null,"file player closed");
                    }
                    log.WriteLine("PASS "+total+" assertions");return 0;
                }catch(Exception e){log.WriteLine(e);return 1;}
            }
        }
    }
    internal static class ImportProof {
        [STAThread]static int Main(string[] args){return InPlaceProof.MediaImport(args);}
    }
}
