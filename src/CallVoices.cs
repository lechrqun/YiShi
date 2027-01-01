// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using U=YiShi.StudioUI;
namespace YiShi {
    internal sealed partial class Studio {
        // Preserve the numeric values saved by earlier versions. English and
        // Mandarin are independent of each other and of the local reader.
        int OutgoingVoice(string language){
            if(YiShi.Language.Chinese(language))return opt.CallMandarin<0||(!opt.CallFastMandarinChosen&&opt.CallMandarin>=4)
                ?ManualVoice.Role(opt,false):opt.CallMandarin;
            int selected=language=="en"?opt.CallVoice:opt.CallOther;
            if(selected<0)return opt.HearVoice;
            return selected>=2 && !ManualVoice.CharacterLanguage(language)?opt.HearVoice:selected;
        }
        internal static int CharacterIndex(string language,int voice){
            if(YiShi.Language.Chinese(language))return voice<4?voice:-1;
            return voice<2?-1:voice-2;
        }
        static string VoiceName(string language,int voice){
            int actor=CharacterIndex(language,voice);
            return actor<0?(voice%2==0?"快速女声":"快速男声"):ManualVoice.Actors[actor];
        }
        void SetOutgoing(string language,int voice){
            DropHead();
            if(YiShi.Language.Chinese(language)){opt.CallMandarin=voice;opt.CallFastMandarinChosen=voice>=4;}
            else if(language=="en")opt.CallVoice=voice;
            else opt.CallOther=voice;
            Save();DrawPage();
            if(sending==null)WarmOutgoing();
            Notice("对方听到的音色 · "+VoiceName(language,voice)+(sending==null?"":" · 下一句生效"));
        }
        internal static int[] VoiceList(string lang){
            if(YiShi.Language.Chinese(lang))return new[]{0,1,2,3,4,5};
            return Enumerable.Range(0,lang=="en"?8:ManualVoice.CharacterLanguage(lang)?6:2).ToArray();
        }
        void ChooseOutgoing(){
            string lang=from;
            int voice=OutgoingVoice(lang);
            var ids=VoiceList(lang);
            bool plus=ResourceStore.Has("voice-zh-plus");
            string[] tones={"轻柔女声","清爽男声","明快女声","沉稳男声","活力男声","阳光男声"};
            var choices=ids.Select(id=>{
                int c=CharacterIndex(lang,id);
                if(c<0)return I18n.T("快速合成")+"    ·    "+I18n.T(id%2==0?"女声":"男声");
                return I18n.T(ManualVoice.Actors[c])+"    ·    "+I18n.T(tones[c])+"    ·    "+I18n.T(plus?"人物音色":"下载人物包");
            }).ToArray();
            Choose("对方听到的音色 · "+YiShi.Language.Label(lang),choices,Array.IndexOf(ids,voice),i=>{
                if(CharacterIndex(lang,ids[i])>=0 && !plus){
                    if(Live){Notice("请先停止听译，再到资源管理下载中文自由朗读人物包",true);return;}
                    NeedPacks("voice-zh-plus");return;
                }
                SetOutgoing(lang,ids[i]);
            });
        }
        Button OutgoingControl(){
            var b=U.Select(I18n.T("译声")+" · "+I18n.T(VoiceName(from,OutgoingVoice(from))),ChooseOutgoing);
            b.Height=42;
            b.ToolTip="对方听到的音色 · "+YiShi.Language.Label(from)+" · 快速合成延迟低，人物音色需要更多时间。下一句生效。";
            return b;
        }
        internal static string CallVoiceError(Exception error,string name,bool character){
            var failure=error.GetBaseException();
            bool capacity=failure is OutOfMemoryException;
            Diagnostics.Mark(capacity?LogKind.人物音色内存不足:LogKind.通话音色生成未完成);
            string action=character?"。可选快速合成":"。请检查语音包";
            if(capacity)return name+"内存或显存不足"+action;
            if(failure is TimeoutException)return name+"合成超时"+action;
            if(failure is System.IO.FileNotFoundException || failure is System.IO.InvalidDataException)
                return name+"资源不完整，请在资源管理中检查";
            return name+"未能生成"+action;
        }
        LocalEngine senderVoice;
        void WarmOutgoing(){
            if(route==null || closed || sending!=null)return;
#if DEV
            if(RouteProbe!=null)return;
#endif
            string language=from,policy=opt.VoiceAgreement;int voice=OutgoingVoice(language);
            if(Wave.Extra(language) && (policy!=Wave.Policy || LocalEngine.MemoryTight()))return;
            int actor=CharacterIndex(language,voice);
            if(actor>=0 && !ResourceStore.Has("voice-zh-plus"))return;
            var engine=TalkEngine();
            int epoch=routeEpoch;
            Task.Run(delegate{
                try{
                    engine.PrepareVoice(language,actor<0?voice%2:actor,actor>=0,policy);
                    Diagnostics.Mark(LogKind.通话音色已就绪);
                }catch(OperationCanceledException){}
                catch(Exception e){
                    Post(delegate{
                        if(route!=null && epoch==routeEpoch && sending==null && from==language &&
                            senderVoice==engine && OutgoingVoice(language)==voice)
                            Notice(CallVoiceError(e,VoiceName(language,voice),actor>=0),true);
                    });
                }
            });
        }
        internal static SpeechBatch OutgoingBatch(LocalEngine engine,string text,string language,int voice,double speed,string policy,CancellationToken token,VoiceHead prepared=null){
            int actor=CharacterIndex(language,voice);
            if(actor>=0 && !ResourceStore.Has("voice-zh-plus"))throw new InvalidOperationException("未安装人物包");
            var parts=DispatchParts(text,language,actor);
            if(parts==null)throw new ArgumentException("没有可发送文字");
            return new SpeechBatch(parts.Length,i=>{
                Wave sound=i==0 && prepared!=null?prepared.Take(token):null;
                token.ThrowIfCancellationRequested();
                if(sound==null)sound=HeadAudio(engine,parts[i],language,voice,actor,speed,policy);
                if(i==0)sound=LeadIn(sound);
                try{return ManualVoice.Tail(sound,i==parts.Length-1?90:50);}
                finally{VoiceHead.Erase(sound);}
            },token);
        }
    }
}
