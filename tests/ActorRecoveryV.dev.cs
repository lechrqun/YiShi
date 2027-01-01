// SPDX-License-Identifier: GPL-3.0-only
#if DEV
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
namespace YiShi {
    internal static class ActorRecoveryV {
        public static int Main(){
            try{LocalEngine.ActorProofV();return 0;}
            catch(Exception ex){Console.Error.WriteLine(ex);return 1;}
        }
    }
    internal sealed partial class LocalEngine {
        static void VerifyActorV(bool ok,string message){
            if(!ok)throw new Exception(message);
            Console.WriteLine("PASS "+message);
        }
        static void FailActorV<T>(Action action) where T:Exception{
            try{action();}catch(T){return;}
            throw new Exception("Expected "+typeof(T).Name);
        }
        internal static void ActorProofV(){
            const string gpu="{\"ok\":true,\"castDevice\":\"test gpu\",\"castLoaded\":true}";
            const string cpu="{\"ok\":true,\"castDevice\":\"CPU\",\"castLoaded\":true}";
            const string gpuError="{\"ok\":false,\"error\":\"CastGpuError\"}";
            const string badTake="{\"ok\":false,\"error\":\"CastUtteranceError\",\"castDevice\":\"test gpu\",\"castLoaded\":true}";
            var replies=new Queue<string>();
            var modes=new List<string>();
            ulong available=4096,commit=6144;
            actorMemoryProbe=()=>new Capacity{total=16384UL<<20,available=available<<20,freePage=commit<<20};
            actorReplyProbe=(mode,header)=>{
                if(!header.Contains("\"speaker\":2") || !header.Contains("\"practiceVoice\":true"))
                    throw new Exception("Unexpected voice request");
                modes.Add(mode);return replies.Dequeue();
            };
            try{
                using(var speaker=new LocalEngine{TalkSender=true}){
                    Action say=()=>speaker.Character("Hello.","en",2,1,false);
                    replies.Enqueue(gpu);
                    speaker.PrepareVoice("en",2,true);
                    var original=model;
                    VerifyActorV(modes[0]=="auto" && model.castLoaded && activeSender.Target==speaker,"sender warm GPU");
                    replies.Enqueue(badTake);
                    FailActorV<CastUtteranceFailure>(say);
                    VerifyActorV(modes.Count==2 && model==original && !gpuBlocked && model.castLoaded,"bad take preserves worker without CPU retry");
                    replies.Enqueue(gpu);say();
                    VerifyActorV(modes.Count==3 && model==original && DeviceLabel.Contains("test gpu"),"next phrase uses same actor worker");
                    foreach(string error in new[]{"ValueError","OSError","FileNotFoundError","RuntimeError"}){
                        replies.Enqueue("{\"ok\":false,\"error\":\""+error+"\"}");
                        FailActorV<IOException>(say);
                        VerifyActorV(!gpuBlocked && model==null,error+" not classified as GPU loss");
                    }
                    replies.Enqueue("{\"ok\":false,\"error\":\"MemoryError\"}");
                    FailActorV<OutOfMemoryException>(say);
                    VerifyActorV(!gpuBlocked && model==null,"memory protection");
                    replies.Enqueue(gpuError);replies.Enqueue(cpu);say();
                    var fallback=model;
                    VerifyActorV(modes[modes.Count-2]=="auto" && modes[modes.Count-1]=="cpu" && gpuBlocked &&
                        gpuRetryAt-Stopwatch.GetTimestamp()<=30L*Stopwatch.Frequency,"GPU failure retries same actor once within RAM budget");
                    replies.Enqueue(cpu);say();
                    VerifyActorV(fallback==model && gpuBlocked,"hot CPU reuse during backoff");
                    gpuRetryAt=Stopwatch.GetTimestamp()-1;
                    available=900;
                    replies.Enqueue(cpu);say();
                    VerifyActorV(model==fallback && !gpuBlocked,"no new model under memory pressure");
                    available=4096;
                    replies.Enqueue(gpu);say();
                    VerifyActorV(model!=fallback && modes[modes.Count-1]=="auto" && DeviceLabel.Contains("test gpu"),"safe recovery without restarting app");
                    SetProcessor(true);replies.Enqueue(cpu);say();
                    VerifyActorV(modes[modes.Count-1]=="cpu" && DeviceLabel=="CPU","forced CPU respected");
                    SetProcessor(false);available=1550;
                    replies.Enqueue(gpuError);FailActorV<CastGpuFailure>(say);
                    VerifyActorV(modes[modes.Count-1]=="gpu-call" && gpuBlocked && model==null,"GPU only failure never loads CPU below RAM floor");
                    int n=modes.Count;FailActorV<OutOfMemoryException>(say);
                    VerifyActorV(n==modes.Count && model==null,"backoff respects memory gate");
                    gpuRetryAt=0;
                    replies.Enqueue(gpu);say();
                    VerifyActorV(modes[modes.Count-1]=="gpu-call" && model.castLoaded,"GPU call warmup resumes");
                    VerifyActorV(replies.Count==0,"all synthetic replies consumed, no device or model invoked");
                }
            }finally{
                ReleaseCharacters();gpuRetryAt=0;actorReplyProbe=null;actorMemoryProbe=null;
            }
        }
    }
}
#endif
