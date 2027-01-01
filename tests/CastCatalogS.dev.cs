// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Threading;
namespace YiShi {
    internal sealed partial class Studio {
        internal void CatalogS(){
            Action<bool,string> ensure=(ok,why)=>{if(!ok)throw new Exception(why);};
            tab=2;
            var lines=lessons.Where(IsDialogue).OrderBy(o=>o.SceneIndex).ToArray();
            ensure(lines.Length==40,"lessons");
            int total=0;
            foreach(var code in YiShi.Language.All.Select(x=>x.Code)){
                foreach(var lesson in lines){
                    int n=lesson.SceneIndex;
                    var plan=StudyCast.Scene(n);
                    ensure(plan!=null&&plan.Title==lesson.Set,"scene index "+n);
                    int who=SceneVoice(lesson,code,false);
                    ensure(who==SceneVoice(lines[n/4*4+(n+2)%4],code,false)
                        &&who!=SceneVoice(lines[n^1],code,false)&&who!=SceneVoice(lesson,code,true),"role "+code+" "+n);
                    if(!YiShi.Language.Chinese(code))ensure(who==0||who==1,"lightweight");
                    ensure(!String.IsNullOrEmpty(StudyPhrases.Sentence(lesson,code)),"line");
                    total++;
                }
            }
            Console.WriteLine("PASS short scenes "+(lines.Length/4)+" · "+total+" language lines");
            foreach(var plan in StudyCast.Short)
                Console.WriteLine(plan.Title+"   "+plan.A+" · "+StudyCast.Name(plan.Voices[0]-'0')+"   "+plan.B+" · "+StudyCast.Name(plan.Voices[1]-'0'));
            var tracks=listeningShelf.Where(t=>!t.Imported).ToList();
            ensure(tracks.Count==24&&tracks.Select(t=>t.Cast).Distinct().Count()==24,"catalog assets");
            int counted=0;
            foreach(var t in tracks){
                var plan=t.Cast;
                ensure(plan!=null && plan.Title==t.Title,"title "+t.Title);
                ensure(!t.Beats.Any(b=>b.Voice==1)==String.IsNullOrEmpty(plan.B),"missing role "+t.Title);
                foreach(bool other in new[]{false,true}){
                    foreach(int variant in new[]{-1,0,2}){
                        opt.EnglishReading=variant;
                        string pair=plan.Pair(opt,!other);
                        ensure(plan.Valid(pair,!other),"distinct voices "+t.Title);
                        using(var stream=new LessonStream(t,other,0,"",opt)){
                            for(int n=0;n<t.Beats.Count;n++){
                                int side=t.Beats[n].Voice;
                                int expected=pair[side]-'0';
                                bool cast=other||expected>=2;
                                ensure(stream.IsCharacter(n)==cast&&stream.Speaker(n)==(!other&&cast?expected-2:expected),"render "+t.Title);
                                ensure(!String.IsNullOrEmpty(plan.Role(side==1)),"empty role");
                                counted++;
                            }
                        }
                    }
                }
                opt.EnglishReading=-1;
                Console.WriteLine(t.Title+"  "+plan.A+" · "+StudyCast.Name(plan.Voices[0]-'0')+
                    (plan.B==""?"":"   "+plan.B+" · "+StudyCast.Name(plan.Voices[1]-'0'))+"  "+t.Beats.Count);
            }
            Console.WriteLine("PASS "+counted+" routing checks · "+tracks.Sum(t=>t.Beats.Count)+" spoken lines");
            ensure(tracks[0].Cast.Voices=="61"&&tracks[7].Cast.B=="妮娜"&&tracks[7].Cast.Voices[1]=='0',"mother and applicant");
            ensure(tracks[21].Cast.B=="女孩"&&tracks[21].Cast.Voices=="30","story girl");
            ensure(tracks[22].Cast.B=="哥哥"&&tracks[22].Cast.Voices=="61","story brother");
            var first=tracks[0].Cast;int old=opt.MandarinReading;
            first.Select(opt,false,false,1);ensure(first.Pair(opt,false)=="16","swap");
            ensure(tracks[1].Cast.Pair(opt,false)==tracks[1].Cast.Voices&&opt.MandarinReading==old,"isolated change");
            first.Select(opt,false,true,8);ensure(first.Pair(opt,true)=="81","English mixed mode");
            ensure(opt.Save()&&first.Pair(Options.Load(),false)=="16","reopen");
            first.Select(opt,false,false,-1);first.Select(opt,false,true,-1);
            ensure(first.Pair(opt,false)=="61"&&first.Pair(opt,true)=="01","reset");
            opt.LessonVoices["zh/"+first.Title]="66";ensure(first.Pair(opt,false)=="61","invalid settings");
            opt.LessonVoices.Clear();
            var own=new ListeningTrack{Title=first.Title,Set="我的导入",Language="zh"};
            own.Beats.Add(new StudyBeat{Primary="你好",Voice=0});
            using(var stream=new LessonStream(own,false,0,"",opt))ensure(own.Cast==null&&stream.Speaker(0)==old,"honor import");
            Console.WriteLine("PASS swap, restore, saved preference, import and language isolation");
            foreach(var idx in new[]{0,7,17,21}){
                var track=tracks[idx];shelf=Array.IndexOf(ListeningTrack.Sections,track.Set);
                section=StudySection.ListeningRoom;SelectLesson(track);secondaryVoice=true;hideText=false;
                DrawPage();StudioProof.Save("roles-"+idx,view,548,919);
                ensure(DescQ<TextBlock>(view).Any(b=>b.Text==track.Cast.B),"speaker label "+idx);
                for(int i=0;i<track.Cast.Voices.Length;i++){
                    var line=track.Beats.First(b=>b.Voice==i);
                    LoadStudy(new SpokenLine{Side=3,heard=line.Secondary,translated=line.Primary,From="zh",To="en"});
                    readingTrack=track;listeningPart=line.Voice;studySource=track.Title;ChangeStudy(StudySection.Reader);
                    ensure(ReadingCast==track.Cast&&ReadingCast.Voice(opt,i==1,false)==track.Cast.Voices[i]-'0',"reader "+i);
                    string oldA=A,oldB=B;ChangePracticePair(oldB,oldA);
                    ensure(ReadingCast==track.Cast&&listeningPart==i&&A==oldB,"reader language swap");
                    ChangePracticePair(oldA,oldB);
                    ensure(ReadingCast==track.Cast&&listeningPart==i&&A==oldA,"reader language restore");
                }
            }
            section=StudySection.ListeningRoom;shelf=1;SelectLesson(tracks[17]);secondaryVoice=true;hideText=true;
            DrawPage();StudioProof.Layout(view,528,566);
            ensure(!DescQ<TextBlock>(view).Any(b=>b.Text=="学生"||b.Text=="讲师"),"blind");
            OpenMandarin(7);StudioProof.Save("scene-zh",view,548,919);
            Console.WriteLine("PASS speaker labels, word reader, blind quiz and scene controls");
        }
    }
    internal static class CastCatalogS {
        [STAThread]public static int Main(){
            try{
                if(!File.Exists("preview.tag"))return 3;
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                Directory.CreateDirectory("tests");
                var opt=new Options{Source="en",Target="zh",StudyFrom="en",StudyTo="zh",GuideSeen=true,StudioDetached=false,Motion="off",ToolsTheme="light"};
                using(var ctrl=new Controller(opt)){
                    var ui=new Studio(opt);ui.Host=ctrl.Menu;ui.CatalogS();ui.Host=null;ui.Close();
                }
                return 0;
            }catch(Exception e){Console.WriteLine(e);return 1;}
        }
    }
}
