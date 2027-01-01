// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Linq;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Threading;
namespace YiShi {
    internal sealed partial class Studio {
        static IEnumerable<T> DescQ<T>(DependencyObject parent) where T:FrameworkElement {
            for(int i=0;i<VisualTreeHelper.GetChildrenCount(parent);i++){
                var v=VisualTreeHelper.GetChild(parent,i);if(v is T)yield return v as T;
                foreach(var n in DescQ<T>(v))yield return n;
            }
        }
        internal void CheckQ(string theme){
            tab=2;opt.StudyFrom="en";opt.StudyTo="zh";
            foreach(int index in new[]{-1,0,2,1}){
                if(index<0)section=StudySection.Dialogues;
                else{section=StudySection.ListeningRoom;shelf=index;
                    SelectLesson(listeningShelf.First(x=>x.Set==ListeningTrack.Sections[index]));
                    secondaryVoice=true;hideText=false;}
                DrawPage();
                var name=index<0?"scenes":ListeningTrack.Sections[index];
                double lastH=0,lastW=0;
                foreach(int w in new[]{528,548,810}){
                    int h=w==528?566:w==548?919:1080;
                    for(int i=0;i<3;i++)StudioProof.Layout(view,w,h);
                    var list=DescQ<ScrollViewer>(view).Single(v=>v.Name==(index<0?"SceneTranscript":"LessonTranscript"));
                    var button=index<0?dialogueStart:lessonPlay;
                    var y=list.TranslatePoint(new Point(0,list.ActualHeight),view).Y;
                    Console.WriteLine(theme+" "+name+" "+w+"x"+h+" list="+list.ActualHeight+" extra="+Math.Round(list.ScrollableHeight)+" outside="+Math.Round(page.ScrollableHeight)+" button="+Math.Round(button.ActualWidth)+" bottom="+Math.Round(y));
                    if(w==548||w==810&&index==0)StudioProof.Save(name+"-"+theme+"-"+w,view,w,h);
                    if(w==528&&index==0)StudioProof.Save("compact-"+theme,view,w,h);
                    if(y>h-25||list.ActualHeight<70||page.ScrollableHeight>2&&h>600||list.ActualHeight<=lastH||w>548&&button.ActualWidth<=lastW)throw new Exception("resize");
                    if(w>528&&index<0&&list.ScrollableHeight>1)throw new Exception("4 scenes overflow");
                    if(index>=0&&(!DescQ<Button>(view).Any(b=>Convert.ToString(b.Content).Contains(StudyCast.Name(selectedTrack.Cast.Voice(opt,false,false))))))throw new Exception("voice control");
                    lastH=list.ActualHeight;lastW=button.ActualWidth;
                }
            }
            foreach(bool devices in new[]{false,true}){
                moreSound=devices;ProofPage(1);
                for(int i=0;i<3;i++)StudioProof.Layout(view,528,566);
                double low=tileScroll[1].TranslatePoint(new Point(0,tileScroll[1].ActualHeight),page).Y;
                Console.WriteLine("call compact options="+devices+" h="+tileScroll[1].ActualHeight+" bottom="+low+" extent="+page.ExtentHeight);
                if(tileScroll[1].ActualHeight<80||low>page.ExtentHeight+2)throw new Exception("unreachable call transcript");
            }
            moreSound=false;ProofPage(1);StudioProof.Save("call-fit-"+theme,view,548,919);
            if(tileScroll[1].ActualHeight<150)throw new Exception("call rows not growing");
            Console.WriteLine("PASS call height="+tileScroll[1].ActualHeight);
        }
    }
    internal static class LayoutQ {
        [STAThread]public static int Main(){
            try{
                if(!File.Exists("preview.tag"))return 2;
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                Directory.CreateDirectory("tests");
                foreach(string theme in new[]{"light","dark"}){
                    var opt=new Options{Source="en",Target="zh",StudyFrom="en",StudyTo="zh",GuideSeen=true,StudioDetached=false,Motion="off",ToolsTheme=theme};
                    using(var ctrl=new Controller(opt)){
                        var ui=new Studio(opt);ui.Host=ctrl.Menu;ui.CheckQ(theme);ui.Host=null;ui.Close();
                    }
                }
                Console.WriteLine("PASS resize and cast UI");return 0;
            }catch(Exception ex){Console.WriteLine(ex);return 1;}
        }
    }
}
