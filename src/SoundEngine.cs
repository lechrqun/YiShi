// SPDX-License-Identifier: GPL-3.0-only
// Copyright (C) 2026 YiShi contributors
using System;
using System.IO;

namespace YiShi {
    internal sealed class SpokenLine {
        public string heard{get;set;}
        public string translated{get;set;}
        public bool partial{get;set;}
        public bool candidate{get;set;}
        public bool uncertainNumber{get;set;}
        public int startMs{get;set;}
        public int endMs{get;set;}
        internal string From,To;
        internal int Side;
        internal bool ExactTime;
        internal long At,Until;
        internal bool Stale;
        internal SpokenLine Group;
    }
    internal partial class Reply {
        public SpokenLine[] lines{get;set;}
        public bool speaking{get;set;}
        public int cursorMs{get;set;}
        public string audio{get;set;}
        public int rate{get;set;}
        public bool castLoaded{get;set;}
        public bool hearingEnhanced{get;set;}
        public string castDevice{get;set;}
        public string heard{get;set;}
        public int matched{get;set;}
        public int count{get;set;}
        public string[] missed{get;set;}
        public string[] extra{get;set;}
        public string lemma{get;set;}
        public string pron{get;set;}
        public string meaning{get;set;}
        public string note{get;set;}
        public string definition{get;set;}
        public string example{get;set;}
        public string exampleTo{get;set;}
        public bool original{get;set;}
    }
    internal sealed class Wave {
        internal byte[] Pcm;internal int Rate;
        internal Wave(byte[] data,int rate){Pcm=data;Rate=rate;}
        internal const string Policy="supertonic-3-3cadd1ee";
        internal static bool Extra(string lang){return lang!="en" && !Language.Chinese(lang);}
        internal static string ModelPath(string relative){
            return ResourceStore.VoiceFile(relative);
        }
        internal static bool Supports(string lang){
            if(Language.Find(lang)==null || Array.Exists(ResourceStore.SpeechFor(lang),id=>!ResourceStore.Has(id)))return false;
            if(Extra(lang))return File.Exists(ModelPath(@"poly\LICENSE")) && File.Exists(ModelPath(@"poly\onnx\vector_estimator.onnx"));
            return File.Exists(ModelPath((lang=="en"?"tts":"mandarin")+@"\onnx\model_quantized.onnx"));
        }
    }
    internal sealed partial class LocalEngine {
        internal void ReadyForVoice(){Call(new{cmd="hear_warm"},null);}
        internal bool ReadyForVoice(string a,string b,bool dual,bool enhanced=false){
            return Call(new{cmd="hear_warm",src=a,dst=b,prepare=true,dual=dual,enhanced=enhanced},null,enhanced?120000:30000,true).hearingEnhanced;
        }
        internal Reply Listen(byte[] pcm,int side,string a,string b,bool reset,bool flush,bool movie=false,bool preview=true,bool file=false,bool express=false){
            var reply=Call(new{cmd="listen",bytes=pcm.Length,channel=side,src=a,dst=b,reset=reset,end=flush,movie=movie,preview=preview,file=file,express=express},pcm,file?180000:30000);
            foreach(var r in reply.lines){r.From=a;r.To=b;r.Side=side;}
            return reply;
        }
        internal Reply Practice(string text,byte[] pcm,string code){
            return Call(new{cmd="practice",src=code,text=text,bytes=pcm.Length},pcm);
        }
        internal Reply Learn(string word,string context,string from,string to){
            return Call(new{cmd="word",text=word,context=context,src=from,dst=to},null);
        }
        bool castLoaded;
        internal void PrepareVoice(string lang,int actor,bool cast,string agreement=""){
            if(Wave.Extra(lang) && agreement!=Wave.Policy)return;
            if(cast){Character(null,lang,actor,1.0,true);return;}
            Call(new{cmd="say_ready",src=lang,speaker=actor,practiceVoice=false,policy=agreement},null,60000);
        }
#if DEV
        internal static Action<string,int,bool,bool> SpeechTrace;
#endif
        internal Wave Say(string text,string lang,int speaker,double speed,string agreement="",bool practiceVoice=false,bool basicOnly=false,bool lesson=false){
            // Standard Mandarin never silently drops down to the generic model.
            // Only explicit fast voices (Quick Read and calls) use basicOnly.
            if(Language.Chinese(lang)&&!basicOnly)practiceVoice=true;
#if DEV
            if(SpeechTrace!=null)SpeechTrace(lang,speaker,practiceVoice,basicOnly);
#endif
            if(practiceVoice && !ManualVoice.CharacterLanguage(lang))throw new InvalidOperationException("该语种没有人物音色");
            if(Wave.Extra(lang) && agreement!=Wave.Policy)throw new InvalidOperationException("请先查看额外语音模型许可");
            var response=practiceVoice?Character(text,lang,speaker,speed,false,lesson):
                Call(new{cmd="say",src=lang,text=text,speaker=speaker,speed=speed,policy=agreement,basicOnly=basicOnly},null);
            return new Wave(Convert.FromBase64String(response.audio),response.rate);
        }
    }
}
