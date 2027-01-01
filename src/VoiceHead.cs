// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Threading;
using System.Threading.Tasks;

namespace YiShi {
    // One private, short-lived synthesis job. This object has no playback method,
    // device identifier, file cache, or reference to a connection.
    internal sealed class VoiceHead {
        internal readonly string Unit,Language,Policy;
        internal readonly int Voice,Epoch,Capture,Start;
        internal readonly double Speed;
        readonly DateTime created=DateTime.UtcNow;
        readonly Task<Wave> wave;
        int state;
        internal VoiceHead(string unit,string language,string policy,int voice,int epoch,int capture,int start,
                           double speed,Func<Wave> render){
            Unit=unit;Language=language;Policy=policy;Voice=voice;Epoch=epoch;Capture=capture;Start=start;Speed=speed;
            wave=Task.Run<Wave>(()=>{
                try{
                    if(Volatile.Read(ref state)==2)return null;
                    return render();
                }catch{return null;}
            });
        }
        internal bool Match(string unit,string language,string policy,int voice,int epoch,int capture,int start,double speed){
            return Volatile.Read(ref state)==0 && Unit==unit && Language==language && Policy==policy && Voice==voice &&
                   Epoch==epoch && Capture==capture && Start==start && Speed==speed &&
                   (DateTime.UtcNow-created).TotalSeconds<8;
        }
        internal bool Busy {get{return !wave.IsCompleted;}}
        internal void Forget(){
            if(Interlocked.CompareExchange(ref state,2,0)!=0)return;
            wave.ContinueWith(t=>Erase(t.Result),CancellationToken.None,TaskContinuationOptions.ExecuteSynchronously,TaskScheduler.Default);
        }
        internal Wave Take(CancellationToken token){
            if(Interlocked.CompareExchange(ref state,1,0)!=0)return null;
            try{wave.Wait(token);}
            catch{wave.ContinueWith(t=>Erase(t.Result),TaskScheduler.Default);throw;}
            if(token.IsCancellationRequested){Erase(wave.Result);token.ThrowIfCancellationRequested();}
            return wave.Result;
        }
        internal static void Erase(Wave value){
            if(value!=null && value.Pcm!=null)Array.Clear(value.Pcm,0,value.Pcm.Length);
        }
    }

    internal sealed partial class Studio {
        VoiceHead head;
        void DropHead(){
            var old=head;head=null;if(old!=null)old.Forget();
        }
        // Keep a short take intact. For longer extra-language calls, start
        // with a complete sentence only, preserving all text and numbers.
        internal static string[] DispatchParts(string text,string language,int actor){
            if(actor>=0 || !Wave.Extra(language))return ManualVoice.Parts(text,language,true);
            if(String.IsNullOrWhiteSpace(text)||text.Length>480)return null;
            bool east=language=="ja" || language=="ko";
            int min=east?5:12;
            if(text.Length>(east?18:60)){
                for(int i=min-1;i<text.Length-min;i++){
                    char c=text[i];
                    if("。！？!?".IndexOf(c)<0 && !(c=='.' && Char.IsWhiteSpace(text[i+1])))continue;
                    if(c=='.' && (Char.IsDigit(text[i-1]) || !Char.IsLetter(text[i-1]) ||
                       !Char.IsLetter(text[i-2]) || !Char.IsLetter(text[i-3]) || !Char.IsLetter(text[i-4])))continue;
                    int end=i+1;
                    while(end<text.Length && "。！？!?…".IndexOf(text[end])>=0)end++;
                    var first=text.Substring(0,end);var rest=text.Substring(end);
                    if(rest.Trim().Length>=min && HasSpeech(first) && HasSpeech(rest))return new[]{first,rest};
                }
            }
            return new[]{text};
        }
        static bool HasSpeech(string text){
            foreach(char c in text)if(Char.IsLetterOrDigit(c))return true;
            return false;
        }
        internal static bool AllowDraft(string lang,string policy,bool tight){
            return !Wave.Extra(lang) || (policy==Wave.Policy && !tight);
        }
        static Wave HeadAudio(LocalEngine owner,string part,string language,int voice,int actor,double speed,string policy){
            return owner.Say(part,language,actor<0?voice%2:actor,speed,policy,actor>=0,actor<0);
        }
        // Keep consonants and the model's own intonation. Only remove leading
        // near-digital silence; leave a 14 ms guard before the first signal.
        internal static Wave LeadIn(Wave wave){
            if(wave==null || wave.Pcm==null || wave.Rate<4000)return wave;
            int end=Math.Min(wave.Pcm.Length/2,wave.Rate/8),guard=wave.Rate*14/1000;
            int first=0;
            while(first<end && Math.Abs((int)BitConverter.ToInt16(wave.Pcm,first*2))<22)first++;
            if(first>=end || first<=guard)return wave;
            int skip=2*(first-guard);
            byte[] data=new byte[wave.Pcm.Length-skip];
            Buffer.BlockCopy(wave.Pcm,skip,data,0,data.Length);
            VoiceHead.Erase(wave);
            return new Wave(data,wave.Rate);
        }
        LocalEngine TalkEngine(){
            return senderVoice??(senderVoice=new LocalEngine{TalkSender=true});
        }
        void DraftVoice(SpokenLine item){
            if(!item.partial || !Live || route==null || closed || tab!=1 || sending!=null ||
               outgoing.Count!=0 || item.Stale || !CablePair.SuitableText(item,to,from))return;
            string lang=from;int voice=OutgoingVoice(lang),actor=CharacterIndex(lang,voice);
            if(!AllowDraft(lang,opt.VoiceAgreement,Wave.Extra(lang) && LocalEngine.MemoryTight()) ||
               (actor>=0 && !ResourceStore.Has("voice-zh-plus")))return;
            var units=DispatchParts(item.translated,lang,actor);
            if(units==null || units.Length==0)return;
            string unit=units[0];
            // Before the high-quality pass, only a complete opening sentence
            // followed by a second clause is worth preparing.
            if(!item.candidate && (units.Length<2 || "。？！.!?".IndexOf(unit[unit.Length-1])<0 || LocalEngine.MemoryTight()))return;
            string policy=opt.VoiceAgreement;double speed=opt.VoiceSpeed;
            if(head!=null){
                if(head.Match(unit,lang,policy,voice,routeEpoch,captureEpoch,item.startMs,speed))return;
                if(head.Busy && !item.candidate)return;
                DropHead();
            }
            var owner=TalkEngine();
#if DEV
            if(TimingProbe!=null)TimingProbe("stage");
#endif
            head=new VoiceHead(unit,lang,policy,voice,routeEpoch,captureEpoch,item.startMs,speed,
                ()=>HeadAudio(owner,unit,lang,voice,actor,speed,policy));
        }
        VoiceHead FindHead(PendingSpeech message,string lang,int voice,double speed,string policy){
            if(head==null)return null;
            var units=DispatchParts(message.Text,lang,CharacterIndex(lang,voice));
            if(units==null || units.Length==0 || !head.Match(units[0],lang,policy,voice,routeEpoch,captureEpoch,message.Start,speed)){
                DropHead();return null;
            }
            var found=head;head=null;return found;
        }
    }
}
