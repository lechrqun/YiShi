// SPDX-License-Identifier: GPL-3.0-only
#if DEV
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Threading;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Globalization;
using System.Collections.Generic;
namespace YiShi{
    internal static class FormatReviewW{
        [STAThread] public static int Main(string[] args){
            if(!File.Exists("isolated.flag")||!File.Exists("preview.tag")||args.Length!=1)return 2;
            var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            CoreSound.OfflineDemo=true;
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            Locations.PointTo(AppDomain.CurrentDomain.BaseDirectory,args[0]);
            StudioUI.Configure("light");Directory.CreateDirectory("views");
            int errors=0;
            foreach(string file in Directory.GetFiles("samples")){
                try{
                    string path=Path.GetFullPath(file);long bytes=0;long played=0;int hz=0,ch=0;
                    long loud=0;
                    FilmFile.Decode(path,CancellationToken.None,buf=>{bytes+=buf.Length;loud+=buf.Count(x=>x!=0);});
                    FilmFile.Decode(path,CancellationToken.None,buf=>played+=buf.Length,1000,(s,c)=>{hz=s;ch=c;});
                    double duration=bytes/32000.0;
                    double seek=played/(double)(2*hz*ch);
                    if(loud<20000||Math.Abs(5.8-duration)>.28||Math.Abs(4.8-seek)>.37)throw new Exception("duration "+duration+" seek="+seek+" rate="+hz);
                    Console.WriteLine("PASS {0} {1:n3}s + seek {2:n3}s @ {3}x{4}",Path.GetFileName(path),duration,seek,hz,ch);
                }catch(Exception ex){errors++;Console.WriteLine("FAIL "+file+" "+ex.GetBaseException().Message);}
            }
            var opt=new Options{ToolsTheme="light",HearFrom="en",HearTo="zh",GuideSeen=true,HearDual=true};
            var ui=new Studio(opt);ui.ShowExportW();
            SetupFlow.FixtureBase=Path.GetFullPath("install-preview");
            ExistingTrial.TestCandidates=new string[0];
            ResourceChoice.NetworkOnly=true;
            var wizard=new SetupWindow(3);wizard.ShotSetupW();wizard.Close();
            var finish=new SetupComplete(@"D:\一式\一式",@"D:\一式\一式资源\1.0.0",10,false,false,true,"",false,"");
            ReviewW.Shot("finish",(FrameworkElement)finish.Content,569,506);finish.Close();
            foreach(var lang in Language.All){
                I18n.Start(lang.Code);
                var count=I18n.Count;
                if(lang.Code!="zh" && (count<200 || new[]{"继续上次","返回上一页","恢复原声","保留虚拟麦克风"}.Any(s=>I18n.T(s)==s&&lang.Code!="zt"))){Console.WriteLine("FAIL locale "+lang.Code);errors++;}
                var panel=new PaletteFace(opt);ReviewW.Layout(panel,766,590);
                Console.WriteLine("locale "+lang.Code+" "+count);
            }
            I18n.Start("zh");Console.WriteLine("failures="+errors);return errors;
        }
    }
    internal sealed partial class SetupWindow{
        internal void ShotSetupW(){
            // Only setting display text for offline documentation. Never call Go().
            appDir.Text=@"D:\一式\一式";assetDir.Text=@"D:\一式\一式资源\1.0.0";
            ReviewW.Shot("installer",(FrameworkElement)Content,706,742);
        }
    }
    internal sealed partial class Studio{
        internal void ShowExportW(){
            tab=0;mode=2;mediaFile=Path.GetFullPath("samples"+Path.DirectorySeparatorChar+"ticket.mp4");
            subtitles=SubtitleFiles.Read(Path.GetFullPath("demo.srt"));
            fileState="已载入 2 条";DrawPage();ShotW("movie");
            ShareSubtitles();ShotW("exportpanel");HideChoices();Close();
        }
    }
}
#endif
