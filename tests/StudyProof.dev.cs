// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
// Local-only synthetic fixtures. Does not acquire a microphone or play audio.
using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Security;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using U=YiShi.StudioUI;

namespace YiShi {
    internal sealed partial class Studio {
        void LearningShot(string name){
            StudioProof.Save("study-"+name,Proof,W,H);
            if(Live || Recording || playing!=null)throw new Exception("Unexpected audio");
        }
        internal void VerifyLearning(){
            tab=2;ChooseFirst();DrawPage();LearningShot("home");
            if(lessons.Count!=96 || lessons.Count(l=>l.Choices==null)!=40 ||
                lessons.Where(l=>l.Choices!=null).GroupBy(l=>l.Set).Count(g=>g.Count()==8)!=7 ||
                lessons.Where(l=>l.Choices==null).GroupBy(l=>l.Set).Count(g=>g.Count()==4)!=10)
                throw new Exception("Course counts");
            if(lessons.Any(l=>!l.Full.ToLowerInvariant().Contains(l.Answer.ToLowerInvariant()) ||
                l.Full.Length>180 || (l.Choices!=null && l.Choices.Distinct().Count()!=3)))
                throw new Exception("Invalid lesson");
            Console.WriteLine("PASS 40 bilingual dialogue lines and 56 multiple-choice lessons");
            Click(Proof,"查词");StudioProof.Layout(Proof,W,H);
            Find<TextBox>(modal).Single().Text="reserve";
            Click(modal,"查词");
            SpinUntil(()=>card!=null);
            if(card.meaning!="预订" || !card.example.Contains("reserve"))throw new Exception("Dictionary lookup");
            LearningShot("lookup");
            Click(Proof,"收藏词汇");
            if(new StudyLibrary().Entries.Count!=1)throw new Exception("Word storage");
            StudioProof.Layout(Proof,W,H);Click(Proof,"情景对话");LearningShot("dialogue");
            OpenLesson(lessons[0]);StudioProof.Layout(Proof,W,H);Click(Proof,"收藏语录");
            if(new StudyLibrary().Entries.Count!=2)throw new Exception("Sentence storage");
            StudioProof.Layout(Proof,W,H);Click(Proof,"考试练习");
            LearningShot("quiz");
            var question=lessons.First(l=>l.Choices!=null);
            string choice=question.Choices.First(c=>c!=question.Answer);
            Click(Proof,(char)('A'+Array.IndexOf(question.Choices,choice))+"     "+choice);
            if(attempts[question]!=choice)throw new Exception("Exam choice");
            LearningShot("answer");
            Click(Proof,"查词与跟读");LearningShot("usage");
            if(Sentence!=question.Full || studyUse!=question.Use)throw new Exception("Lesson handoff");
            Click(Proof,"收藏夹");LearningShot("book");
            Find<TextBox>(Proof).Single().Text="reserve";StudioProof.Layout(Proof,W,H);
            Click(Proof,"移除");if(new StudyLibrary().Entries.Count!=1)throw new Exception("Removal");
            Console.WriteLine("PASS local lookup, question feedback, lesson handoff, favorites, search and removal");
            if(HasCore){
                TestWord(new SpokenLine{From="en",To="zh",Side=3,heard="Read carefully.",translated="请仔细阅读。"},"carefully");
                LearningShot("wordnet");
                Console.WriteLine("PASS WordNet example and translation, phonemes present="+!String.IsNullOrWhiteSpace(card.pron));
            }else if(tutor.ProbeId!=0)throw new Exception("Started unavailable engine");
            ChangeStudy(StudySection.Coach);LearningShot("coach");
            if(coach!=null || pendingTurn!=null)throw new Exception("Auto enabled");
            var listener=new TcpListener(IPAddress.Loopback,0);
            listener.Start();
            try{
                string endpoint="http://127.0.0.1:"+((IPEndPoint)listener.LocalEndpoint).Port+"/v1/chat/completions";
                Find<TextBox>(Proof).First().Text=endpoint;
                Find<TextBox>(Proof).Last().Text="local-stub";
                Find<PasswordBox>(Proof).Single().Password="synthetic-test-only";
                Click(Proof,"启用本次练习");LearningShot("ready");
                if(coach==null || coach.Sent!=0 || listener.Pending())throw new Exception("Implicit request");
                CoachTranscript("I watched a film.");
                if(listener.Pending() || coach.Sent!=0 || coachText!="I watched a film.")throw new Exception("Unexpected automatic transmission");
                var server=Task.Run(delegate{return StudyProof.Serve(listener);});
                StudioProof.Layout(Proof,W,H);Click(Proof,"确认发送本轮");
                SpinUntil(()=>pendingTurn==null);
                if(!server.Wait(5000) || !server.Result || coach.Sent!=1 || coachPrompt!="What was the film about?")
                    throw new Exception("Loopback reply "+coachNotice);
                LearningShot("answer-ai");
                Click(Proof,"停用并清除");
                if(coach!=null || coachText!="" || coachPrompt!="" || coachLast!="")throw new Exception("Secret cleanup");
            }finally{listener.Stop();}
            Console.WriteLine("PASS explicit activation, typed speech review, one loopback request, local session cleanup");
        }
    }
    internal static class StudyProof {
        internal static bool Serve(TcpListener listener){
            using(var client=listener.AcceptTcpClient())
            using(var stream=client.GetStream())
            using(var reader=new StreamReader(stream,Encoding.UTF8)){
                stream.ReadTimeout=6000;
                string line;int size=0;bool auth=false;
                while(!String.IsNullOrEmpty(line=reader.ReadLine())){
                    if(line.StartsWith("Content-Length:",StringComparison.OrdinalIgnoreCase))size=int.Parse(line.Split(':')[1].Trim());
                    if(line=="Authorization: Bearer synthetic-test-only")auth=true;
                    if(line.ToLowerInvariant().Contains("100-continue")){
                        var info=Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n");
                        stream.Write(info,0,info.Length);
                    }
                }
                if(size<=0 || size>800 || !auth)return false;
                char[] chars=new char[size];int n=reader.ReadBlock(chars,0,size);
                string body=new string(chars);
                const string payload="{\"choices\":[{\"message\":{\"content\":\"What was the film about?\"}}]}";
                var reply=Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nConnection: close\r\nContent-Length: "+payload.Length+"\r\n\r\n"+payload);
                stream.Write(reply,0,reply.Length);
                return n==size && body.Contains("\"max_tokens\":64") && body.Contains("I watched a film.") &&
                    !body.Contains("synthetic") && !body.Contains("reserve") && !body.Contains("audio");
            }
        }
        static void Limits(){
            using(var key=new SecureString()){
                foreach(string address in new[]{"http://example.invalid/v1/chat/completions","file:///local/chat/completions",
                    "https://example.invalid/v1/chat/completions?token=secret","https://me@example.invalid/chat/completions"}){
                    try{using(new StudyCoach(address,"model",key,3))throw new Exception("Bad endpoint allowed");}
                    catch(ArgumentException){}
                }
                const string host="http://127.0.0.1:11434/v1/chat/completions";
                using(var session=new StudyCoach(host,"model",key,3)){
                    if(session.Remaining!=3 || !session.Reserve() || !session.Reserve() || !session.Reserve() || session.Reserve())throw new Exception("Session limit");
                    try{session.Body("test",new string('a',121));throw new Exception("Oversize message allowed");}
                    catch(ArgumentException){}
                }
                using(var session=new StudyCoach(host,"model",key,6)){
                    if(session.Remaining!=4)throw new Exception("Daily count");
                    for(int i=0;i<4;i++)if(!session.Reserve())throw new Exception("Reservation");
                    if(session.Reserve())throw new Exception("Daily overflow");
                }
                try{StudyCoach.ReadResponse(new MemoryStream(new byte[32769]));throw new Exception("Oversize response allowed");}
                catch(InvalidDataException){}
            }
            Console.WriteLine("PASS per-session and daily caps, text limits, oversized response, endpoint checks");
        }
        [STAThread]static int Main(string[] args){
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            Directory.CreateDirectory("tests");
            StudyLibrary.TestFolder=Path.GetFullPath(Path.Combine("tests","isolated-"+Guid.NewGuid().ToString("N")));
            var ui=new Studio(new Options{Source="en",Target="zh",ToolsTheme=args.Contains("--dark")?"dark":"light"});
            try{ui.VerifyLearning();Limits();return 0;}
            finally{ui.Close();}
        }
    }
}
