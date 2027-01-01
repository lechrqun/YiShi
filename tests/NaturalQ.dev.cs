// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
namespace YiShi {
    internal sealed partial class DeskPanel {
        internal void CheckQuickQ(){
            Wave audio=null;VoiceSink=w=>audio=w;
            opt.MandarinReading=0;Listen("你好，我买了十一点四十分去约克的票。还能改乘早一点的车吗？","zh");
            VoiceProofJ.Pump(()=>quickTask==null);
            if(audio==null||audio.Rate!=24000||NaturalQ.Last!=0)throw new Exception("quick lead "+Status);
            VoiceProofJ.Write("quick-xiaohe",audio);
            Console.WriteLine("PASS quick 小禾");
            audio=null;
            opt.MandarinReading=1;Listen("到站以后请给我打个电话。","zh");
            VoiceProofJ.Pump(()=>quickTask==null);
            if(audio==null||audio.Rate!=24000||NaturalQ.Last!=1)throw new Exception("quick "+Status);
            VoiceProofJ.Write("quick-q",audio);
            Console.WriteLine("PASS quick 阿川");
            Leave();
        }
    }
    internal sealed partial class Studio {
        internal void CheckSceneQ(){
            if(OutgoingVoice("zh")!=ManualVoice.Role(opt,false))throw new Exception("outgoing default");
            opt.CallMandarin=4;
            if(OutgoingVoice("zh")==4)throw new Exception("implicit fast");
            opt.CallFastMandarinChosen=true;
            if(OutgoingVoice("zh")!=4)throw new Exception("explicit fast");
            Console.WriteLine("PASS default character and explicit fast call toggle");
            tab=2;section=StudySection.Reader;listeningPart=1;
            Wave output=null;
            PlaybackProbe=(target,sound,t)=>{output=sound;};
            Say("检票口","zh");VoiceProofJ.Pump(()=>playing==null);
            if(output==null||NaturalQ.Last!=ManualVoice.Role(opt,true))throw new Exception("word speaker");
            Console.WriteLine("PASS B role preserved for word reading");
        }
    }
    internal static class NaturalQ {
        internal static int Last;
        static void Prove(bool b,string reason){if(!b)throw new Exception(reason);}
        [STAThread]public static int Main(string[] args){
            try{
                if(!File.Exists("preview.tag")||args.Length!=1||!Directory.Exists(args[0]))throw new Exception("isolated");
                Locations.PointTo(AppDomain.CurrentDomain.BaseDirectory,args[0]);
                var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                Prove(ResourceStore.Has("voice-zh-plus")&&Wave.Supports("zh"),"installed voice");
                var opt=new Options{GuideSeen=true,Motion="off",HolidayMusic=false};
                var tracks=ListeningTrack.Read();
                int calls=0,spoken=0;bool generic=false;
                LocalEngine.SpeechTrace=(lang,actor,cast,basic)=>{
                    if(Language.Chinese(lang)){calls++;Last=actor;if(!cast||basic)generic=true;}
                };
                foreach(int val in new[]{0,1,2,3,4,5}){
                    opt.MandarinReading=val;
                    foreach(var entry in tracks)using(var check=new LessonStream(entry,true,0,"",opt)){
                        for(int i=0;i<entry.Beats.Count;i++){
                            int v=check.Speaker(i);
                            Prove(v==entry.Cast.Voices[entry.Beats[i].Voice]-48&&StudyCast.ValidActor(v),"scripted role cast");
                        }
                    }
                }
                Console.WriteLine("PASS "+tracks.Count+" tracks, old and new settings");
                opt.MandarinReading=0;
                var track=tracks.First(item=>item.Set=="长对话");
                foreach(string lang in new[]{"zh","zt"}){
                    var intro=track.Beats[0].Secondary;
                    Prove(ManualVoice.ReadingParts(intro,lang,StudyCast.Mature).SequenceEqual(new[]{intro}),"keep same turn");
                    Prove(ManualVoice.ReadingParts(intro,lang,1).SequenceEqual(ManualVoice.Parts(intro,lang,false)),"other voice unchanged");
                    Prove(ManualVoice.Parts(intro,lang,true).Length>=2,"live segmentation unchanged");
                    var joined=String.Concat(Enumerable.Repeat(intro+"明天见。",11));
                    var split=ManualVoice.ReadingParts(joined,lang,0);
                    Prove(String.Concat(split)==joined&&split.All(k=>k.Length<=32),"complete long reading");
                    Prove(ManualVoice.ReadingParts("您好，明天见。\n好，明天见。",lang,0).Length==2,"respect line breaks");
                    foreach(var item in tracks)foreach(var beat in item.Beats){
                        if(String.IsNullOrEmpty(beat.Secondary))continue;
                        var pieces=ManualVoice.ReadingParts(beat.Secondary,lang,0);
                        Prove(pieces!=null&&pieces.All(x=>x.Length<=32),"lesson length");
                    }
                }
                Console.WriteLine("PASS one turn, original text, line breaks, other roles, live and lesson boundaries");
                var watch=Stopwatch.StartNew();
                using(var engine=new LocalEngine())using(var clip=new MemoryStream())using(var full=new MemoryStream()){
                    using(var player=new LessonStream(track,true,0,"",opt)){
                        for(int i=0;i<track.Beats.Count;i++){
                            int was=calls;
                            var w=player.Render(engine,i,CancellationToken.None);
                            Prove(w.Rate==24000&&w.Pcm.Length>12000&&Studio.Peak(w.Pcm)>100&&Last==player.Speaker(i)&&!generic&&calls>was,"role "+i);
                            Prove(calls==was+1,"speaker reset "+i);
                            if(i<4)clip.Write(w.Pcm,0,w.Pcm.Length);
                            full.Write(w.Pcm,0,w.Pcm.Length);
                            VoiceProofJ.Write("turn-"+(i+1),w);
                            Console.WriteLine("PASS turn "+(i+1)+" "+StudyCast.Name(Last)+" "+(w.Pcm.Length/48)+" ms");
                            spoken++;
                        }
                    }
                    VoiceProofJ.Write("dialogue-t",new Wave(clip.ToArray(),24000));
                    VoiceProofJ.Write("all-t",new Wave(full.ToArray(),24000));
                    foreach(int k in new[]{7,13,14,17,21,22}.Concat(Enumerable.Range(1,tracks.Count-1)).Distinct()){
                        var piece=tracks[k];using(var demo=new LessonStream(piece,true,0,"",opt)){
                            using(var two=new MemoryStream()){
                                int end=piece.Beats.FindIndex(t=>t.Voice==1);
                                for(int turn=0;turn<=Math.Max(0,end);turn++){
                                    int speaker=piece.Beats[turn].Voice;
                                    var sample=demo.Render(engine,turn,CancellationToken.None);
                                    Prove(Studio.Peak(sample.Pcm)>100&&Last==demo.Speaker(turn)&&sample.Pcm.Length>12000,"script sample");
                                    two.Write(sample.Pcm,0,sample.Pcm.Length);
                                    Console.WriteLine("PASS "+piece.Title+" · "+piece.Cast.Role(speaker==1)+" · "+StudyCast.Name(Last));
                                }
                                VoiceProofJ.Write("roles-"+k,new Wave(two.ToArray(),24000));
                            }
                        }
                    }
                    Console.WriteLine("PASS all 24 listening tracks rendered through all speaking parts");
                    var scenes=File.ReadAllLines("lessons.tsv").Where(s=>s.StartsWith("D\t")).Select(s=>s.Split('\t')[3]).ToArray();
                    Prove(scenes.Length==40,"ten scenes");
                    for(int k=0;k<scenes.Length;k++){
                        int id=opt.CastAt(k)[k%2]-'0';
                        var sample=engine.Say(scenes[k],"zh",id,opt.VoiceSpeed,"",true);
                        Prove(Studio.Peak(sample.Pcm)>100&&Last==id&&sample.Rate==24000,"short scene "+k);
                    }
                    Console.WriteLine("PASS 40 short Mandarin takes");
                    foreach(string category in new[]{"考试听力","故事"}){
                        var part=tracks.First(item=>item.Set==category);
                        using(var another=new LessonStream(part,true,0,"",opt)){
                            var w=another.Render(engine,0,CancellationToken.None);
                            Prove(Studio.Peak(w.Pcm)>100&&Last==another.Speaker(0),"category");
                            Console.WriteLine("PASS "+category);
                        }
                    }
                    int identical=0;
                    for(int k=track.Beats.Count-1;k>=0;k--){
                        using(var replay=new LessonStream(track,true,k,"",opt)){
                            var sample=replay.Render(engine,k,CancellationToken.None);
                            Prove(Last==replay.Speaker(k)&&!generic&&sample.Rate==24000,"replay cast");
                            VoiceProofJ.Write("replay-"+(k+1),sample);
                            if(File.ReadAllBytes("turn-"+(k+1)+".wav").SequenceEqual(
                               File.ReadAllBytes("replay-"+(k+1)+".wav")))identical++;
                        }
                    }
                    Console.WriteLine("PASS reverse order, exact replay "+identical+"/"+track.Beats.Count);
                    var input=new ListeningTrack{Set="我的导入",Language="zt"};
                    input.Beats.Add(new StudyBeat{Voice=1,Primary="我們明天一起去圖書館好嗎？"});
                    ManualVoice.SetRole(opt,true,3);
                    using(var example=new LessonStream(input,false,0,"",opt)){
                        Prove(example.Speaker(0)==3&&Studio.Peak(example.Render(engine,0,CancellationToken.None).Pcm)>100&&Last==3,"import");
                        Console.WriteLine("PASS imported Traditional Chinese B 林叔");
                    }
                    ManualVoice.SetRole(opt,false,2);
                    track.Cast.Select(opt,false,false,2);
                    using(var clip2=new LessonStream(track,true,0,"",opt)){
                        Prove(Studio.Peak(clip2.Render(engine,0,CancellationToken.None).Pcm)>100&&Last==2,"晴晴");
                        int n=0;bool failed=false;
                        var hook=LocalEngine.SpeechTrace;
                        LocalEngine.SpeechTrace=(l,v,c,b)=>{n++;throw new OutOfMemoryException("fixture");};
                        try{clip2.Render(engine,0,CancellationToken.None);}catch(OutOfMemoryException){failed=true;}
                        finally{LocalEngine.SpeechTrace=hook;}
                        Prove(n==1&&failed,"no fallback");Console.WriteLine("PASS 晴晴 and failed synthesis never substitutes basic audio");
                    }
                }
                using(var ui=new Controller(opt)){new DeskPanel(ui,"quick").CheckQuickQ();}
                var studio=new Studio(opt);studio.CheckSceneQ();studio.Close();
                Prove(!generic,"basic voice was used");
                Console.WriteLine("PASS "+spoken+" conversation lines, "+calls+" character segments, zero generic audio, "+watch.ElapsedMilliseconds+" ms total");
                return 0;
            }catch(Exception e){Console.WriteLine(e);return 1;}
            finally{LocalEngine.SpeechTrace=null;LocalEngine.ReleaseCharacters();}
        }
    }
}
