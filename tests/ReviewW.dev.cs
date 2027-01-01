// SPDX-License-Identifier: GPL-3.0-only
#if DEV
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Automation;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
namespace YiShi {
    internal static class ReviewW {
        internal static IEnumerable<T> Children<T>(DependencyObject v) where T:DependencyObject{
            if(v is T)yield return (T)v;
            for(int n=0;n<VisualTreeHelper.GetChildrenCount(v);n++)
                foreach(var child in Children<T>(VisualTreeHelper.GetChild(v,n)))yield return child;
        }
        internal static void Layout(FrameworkElement element,int w,int h){
            element.Measure(new Size(w,h));element.Arrange(new Rect(0,0,w,h));element.UpdateLayout();
        }
        internal static void Shot(string key,FrameworkElement el,int w,int h){
            Layout(el,w,h);
            var img=new RenderTargetBitmap(2*w,2*h,192,192,PixelFormats.Pbgra32);
            img.Render(el);
            var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(img));
            using(var f=File.Create(Path.Combine("views",key+".png")))enc.Save(f);
        }
        internal static void Check(bool ok,string name){
            if(!ok)throw new InvalidOperationException(name);
            Console.WriteLine("PASS "+name);
        }
        [STAThread]public static int Main(string[] args){
            if(!File.Exists("isolated.flag") || !File.Exists("preview.tag")||args.Length<2||!Locations.Same(Environment.CurrentDirectory,AppDomain.CurrentDomain.BaseDirectory))return 2;
            try{
                CoreSound.OfflineDemo=true;
                string res=args[0],name=args[1];
                Locations.PointTo(AppDomain.CurrentDomain.BaseDirectory,res);
                if(name!="views"){
                    string[] allowed={"MixedProofV","ScreenProofW","CallRouteU","CallMicV","ReturnV","CastCatalogS","CallPreviewU","CallSoundU","ActorRecoveryV","ExtraWarmV","VoiceProofJ","GuardN","LayoutQ","NaturalQ","StudioChecksP","ScreenT","OverlayQ","AppInputProof","ComputeProof","VoiceProof","PanelChecks","CallSoundU","LocalWireN","BackendProof","CastProof","PortsP","FiveProof","DialogueProof","ListenLibraryProof","UpdateProof","IntegrityProof","PrivacyProof","StudyProof","ImportProof","MovieProof","OnlineProof","FileReviewW","FullReviewW","SetupReviewW","ScreenAuditW","OverlayW"};
                    if(!allowed.Contains(name))return 2;
                    var type=typeof(ReviewW).Assembly.GetType("YiShi."+name);
                    var method=type.GetMethod("Main",System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static);
                    object r=method.Invoke(null,method.GetParameters().Length==0?null:new object[]{args.Skip(2).ToArray()});
                    return r==null?0:(int)r;
                }
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                Directory.CreateDirectory("views");
                var opt=new Options{GuideSeen=true,ToolsTheme="light",HearFrom="en",HearTo="zh"};
                var studio=new Studio(opt);
                studio.VerifyNavigation();
                var face=new PaletteFace(opt);
                foreach(string p in new[]{"","writing","look","faces","src"}){
                    face.Page=p;face.InvalidateVisual();Shot(p==""?"screen":p,face,766,590);
                }
                face.Dispatch("find");face.Find("影视");face.Dispatch("jump.film");face.RestoreToolSearch();
                Check(face.Finding&&face.Query=="影视","palette search query restored");
                return 0;
            }catch(Exception ex){Console.WriteLine(ex.GetBaseException().Message);Console.WriteLine(ex.GetBaseException().StackTrace);return 1;}
        }
    }
    internal sealed partial class Studio {
        void ShotW(string name){ReviewW.Shot(name,root,W,700);}
        void PressW(string name){
            ReviewW.Layout(root,W,700);
            var btn=ReviewW.Children<Button>(root).FirstOrDefault(b=>b.IsEnabled&&AutomationProperties.GetName(b)==name);
            if(btn==null)throw new Exception("Missing "+name);
            btn.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        internal void VerifyNavigation(){
            Action<bool,string> check=ReviewW.Check;
            tab=2;ChooseFirst();DrawPage();ShotW("reader");
            PressW("听力馆");ShotW("listening");
            var prior=selectedTrack;
            check(prior!=null&&prior.Beats.Count>2,"open listening room");
            beatIndex=2;var beat=prior.Beats[2];
            LoadStudy(new SpokenLine{Side=3,heard=beat.Primary,translated=beat.Secondary,From=prior.Language,To=prior.Other});
            readingTrack=prior;listeningPart=beat.Voice;studySource=prior.Title;ChangeStudy(StudySection.Reader);
            ShotW("sentence");PressW("输入一句");ShotW("write");PressW("返回");
            check(!showEntry&&section==StudySection.Reader&&readingTrack==prior,"entry -> exact sentence");
            PressW("返回");
            check(section==StudySection.ListeningRoom&&selectedTrack==prior&&beatIndex==2,"sentence -> original listening lesson and beat 3");
            ShotW("returned");OpenListening(1);ShotW("stories");OpenListening(2);ShotW("examListen");
            EscapeStudio();check(shelf==1&&section==StudySection.ListeningRoom,"Esc -> previous listening category");
            GoBack();check(shelf==0&&selectedTrack==prior&&beatIndex==2,"restore selected track and index");
            PressW("情景对话");ShotW("dialogue");OpenLesson(lessons.First(x=>x.Choices==null));ShotW("exercise");PressW("返回");
            check(section==StudySection.Dialogues,"read -> dialogue");
            PressW("考试练习");ShotW("exam");OpenLesson(lessons.First(x=>x.Choices!=null));GoBack();
            check(section==StudySection.Exams,"read -> exam");
            PressW("收藏夹");ShotW("favorites");PressW("AI 口语");ShotW("coach");GoBack();
            check(section==StudySection.Favorites&&coach==null,"coach -> favorites without keeping credentials");
            PressW("影视字幕");ShotW("film");PressW("画面字幕");ShotW("area");PressW("本地预译");ShotW("file");
            var clip=System.IO.Path.GetFullPath("demo.wav");
            if(File.Exists(clip)){
                LoadFilm(clip,null);ShotW("player");
                check(mediaFile==clip&&subtitles!=null&&subtitles.Count==2,"media opens matching local SRT");
                var kept=subtitles;
                PressW("返回");check(mode==2&&mediaFile==""&&parkedFilm!=null,"player -> local file chooser");
                PressW("继续上次");check(mode==2&&subtitles==kept&&mediaFile==clip,"resume keeps unsaved bilingual rows");
                PressW("通话翻译");PressW("返回");
                check(tab==0&&mode==2&&subtitles==kept,"call -> original film with subtitles");
                PressW("返回");check(tab==0&&mode==2&&mediaFile=="","resumed player back -> local chooser");
            }
            PressW("返回");check(tab==0&&mode==1,"file -> subtitle region");
            PressW("通话翻译");ShotW("call");PressW("声音设置");PressW("返回");
            check(tab==1&&!moreSound,"collapse sound settings first");
            PressW("模拟通话");ShotW("simulate");EscapeStudio();
            check(tab==1&&!HasDialog&&rehearsal==null,"Esc dismisses call simulation without changing tab");
            PressW("记录与录音");ShotW("journal");GoBack();
            check(!HasDialog&&tab==1,"return from recording options");
            ProofCaption(new SpokenLine{Side=0,heard="Can you hear me?",translated="你能听到我的声音吗？",From="en",To="zh"});
            ProofCaption(new SpokenLine{Side=1,heard="元旦快乐！",translated="Happy New Year!",From="zh",To="en"});
            ShotW("examplecall");PressW("返回");
            check(tab==0&&mode==1,"call -> previous film mode");
            GoBack();check(tab==0&&mode==0,"region -> computer audio");
            GoBack();check(tab==2&&section==StudySection.Favorites,"film -> previous study tab");
            for(int i=0;i<40;i++)ChangeStudy(i%2==0?StudySection.Exams:StudySection.Dialogues);
            check(visits.Count==32,"history bounded to 32 views");
            int n=visits.Count;DrawPage();DrawPage();check(n==visits.Count,"redraw never adds history");
            while(visits.Count>0)GoBack();
            check(!Live&&!Recording&&route==null&&!LessonActive,"nothing resumed recording or playback");
            Close();
        }
    }
}
#endif