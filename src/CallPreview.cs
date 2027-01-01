// SPDX-License-Identifier: GPL-3.0-only
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using U=YiShi.StudioUI;

namespace YiShi {
    internal sealed partial class Studio {
        Rehearsal rehearsal;
        void EndCallPreview(){
            var old=rehearsal;rehearsal=null;
            if(old!=null)old.Dispose();
        }
        bool CanRehearse {get{return !closed && tab==1 && !Live && !Recording &&
            route==null && sending==null && !choosingInput && appLease==null;}}
        void OpenCallPreview(){
            if(!CanRehearse){Notice("请先停止听译和译声发送，再模拟通话",true);return;}
            HideChoices();StopSpeech();
            if(from==to || (YiShi.Language.Chinese(from)&&YiShi.Language.Chinese(to))){
                Notice("请选择两种不同的通话语言",true);return;
            }
            rehearsal=new Rehearsal(this);
            Dialog(rehearsal.Build(),HideChoices,480);
        }
        // No session, journal, application routing or live queue. Only the local
        // recognizer and the normal outgoing voice renderer are used here.
        sealed class Rehearsal:IDisposable {
            readonly Studio host;
            readonly string mine,theirs;
            readonly UniformGrid choices=new UniformGrid();
            readonly TextBlock heard=U.Raw("",14,U.Main),result=U.Raw("",15,U.Main,true);
            readonly TextBlock note=U.T("",12.5,U.Soft);
            readonly Button listen,mic,apply,reset;
            int voice;
            bool example,usable,completed;
            CancellationTokenSource job;
            Capture capture;
            DispatcherTimer timer;
            bool Active {get{return host.rehearsal==this && host.CanRehearse && host.from==theirs && host.to==mine;}}
            internal Rehearsal(Studio owner){
                host=owner;mine=host.to;theirs=host.from;voice=host.OutgoingVoice(theirs);
                listen=U.Btn("试听示例",Play,"primary",null,36);
                mic=U.Btn("试说一句",Record,"active",null,36);
                apply=U.Btn("用这个音色",Apply,"",null,36);
                reset=U.Btn("换回示例",Example,"ghost",null,26,12);
            }
            static string ExampleFor(string code){
                switch(code){
                    case "zh":return "能听清我的声音吗？";
                    case "zt":return "能聽清我的聲音嗎？";
                    case "ja":return "こんにちは。私の声ははっきり聞こえますか？";
                    case "ko":return "안녕하세요. 제 목소리가 잘 들리나요?";
                    case "fr":return "Bonjour, vous m’entendez bien ?";
                    case "de":return "Hallo, können Sie mich gut hören?";
                    case "es":return "Hola, ¿me oyes bien?";
                    case "it":return "Ciao, mi senti bene?";
                    case "pt":return "Olá, consegue me ouvir bem?";
                    case "ru":return "Здравствуйте, вы меня хорошо слышите?";
                    case "uk":return "Добрий день, ви мене добре чуєте?";
                    case "nl":return "Hallo, kun je me goed horen?";
                    case "tr":return "Merhaba, sesimi net duyabiliyor musunuz?";
                    case "pl":return "Dzień dobry, czy dobrze mnie słychać?";
                    default:return "Can you hear my voice clearly?";
                }
            }
            static UIElement Transcript(TextBlock body,string title,string color){
                var scroller=U.Scroll(body);scroller.MaxHeight=68;
                return U.B(U.Stack(U.Line(title,12,color,true),U.Gap(5),scroller),U.Input,11,11);
            }
            internal UIElement Build(){
                var title=U.Row(new UIElement[]{U.Line("模拟通话",18,U.Main,true),U.Btn("",host.HideChoices,"ghost","close",32)},0,32);
                var heading=U.Row(new UIElement[]{U.Line("对方听到的音色   ·   "+RateName(host.opt.VoiceSpeed),13,U.Main,true),reset},0,92);
                var body=U.Stack(title,U.T("只在本机试听，不接入通话，不保存。试说时才会打开麦克风，最长 8 秒。",12.6,U.Soft),
                    U.Gap(13),Transcript(heard,"我说   ·   "+YiShi.Language.Label(mine),U.Soft),U.Gap(7),
                    Transcript(result,"对方听到   ·   "+YiShi.Language.Label(theirs),U.Accent),U.Gap(10),
                    heading,U.Gap(3),choices,U.Gap(8),note,U.Gap(10),
                    U.Row(new UIElement[]{listen,null,mic,null,apply},0,8,0,8,0));
                note.MinHeight=34;
                Example();DrawVoices();return body;
            }
            void DrawVoices(){
                choices.Children.Clear();
                var ids=VoiceList(theirs);choices.Columns=ids.Length==8?4:ids.Length==6?3:2;
                foreach(int n in ids){
                    int id=n;
                    var b=U.Btn(VoiceName(theirs,id),delegate{
                        if(!Active || capture!=null || job!=null)return;
                        voice=id;completed=false;DrawVoices();Refresh();
                        if(!usable)Example();
                        CheckVoice();
                    },voice==id?"active":"",null,31,12.5);
                    b.Margin=new Thickness(2.5);choices.Children.Add(b);
                }
            }
            void Tell(string text,bool warning=false){
                note.Foreground=Ink.B(warning?U.Warn:U.Soft);note.Text=text;
            }
            void Example(){
                if(job!=null||capture!=null)return;
                example=usable=true;completed=false;
                heard.Text=ExampleFor(mine);result.Text=ExampleFor(theirs);
                Tell("可先听示例，再试说一句。这里不测试通话软件能否收到译声。");
                Refresh();
            }
            void Refresh(){
                bool recording=capture!=null,busy=job!=null,idle=!recording&&!busy;
                listen.Content=I18n.T(busy?"停止试听":example?"试听示例":"试听译文");
                mic.Content=I18n.T(recording?"说完了":"试说一句");
                listen.IsEnabled=!recording && (busy||usable);
                mic.IsEnabled=!busy;apply.IsEnabled=idle&&completed;choices.IsEnabled=idle;
                reset.Visibility=example?Visibility.Hidden:Visibility.Visible;reset.IsEnabled=idle;
            }
            bool CheckVoice(){
                bool actor=CharacterIndex(theirs,voice)>=0;
                if(actor && !ResourceStore.Has("voice-zh-plus")){
                    Tell("请到资源管理下载人物包，也可以改选快速合成。",true);return false;
                }
                if(!Wave.Supports(theirs)){
                    Tell("请在资源管理中补全"+YiShi.Language.Label(theirs)+"朗读包。",true);return false;
                }
                if(Wave.Extra(theirs) && host.opt.VoiceAgreement!=Wave.Policy){
                    host.ModelTerms(theirs,host.OpenCallPreview);return false;
                }
                Tell("已选"+VoiceName(theirs,voice)+"，试听满意后可用于通话。");return true;
            }
            void Apply(){
                if(!Active || capture!=null || job!=null || !completed)return;
                host.HideChoices();
                host.SetOutgoing(theirs,voice);
                host.Notice("已选择"+VoiceName(theirs,voice)+"。未开启通话或发送。");
            }
            void Play(){
                if(job!=null){CancelJob();Tell("已停止试听");return;}
                if(!Active || !usable || capture!=null || !CheckVoice())return;
                Preview(null);
            }
            void CancelJob(){
                var old=job;job=null;
                if(old!=null)old.Cancel();
                completed=false;Refresh();
            }
            public void Dispose(){
                CancelJob();EndCapture();heard.Text=result.Text="";
            }

            sealed class Capture {
                // 8 seconds, mono, 16 kHz PCM16. A delayed UI tick cannot extend the buffer.
                readonly byte[] data=new byte[8*16000*2];
                int used,level;
                bool closed;
                IDisposable tap;
                Timer cutoff;
                internal void Start(IDisposable input){
                    tap=input;
                    // Stop the device even if the UI is busy. Never touch a later session.
                    cutoff=new Timer(_=>Stop(),null,8000,Timeout.Infinite);
                }
                void Stop(){
                    lock(data)closed=true;
                    var old=Interlocked.Exchange(ref tap,null);
                    if(old!=null)old.Dispose();
                }
                internal void Push(byte[] packet){
                    try{
                        lock(data){
                            if(closed)return;
                            int n=Math.Min(packet.Length,data.Length-used);
                            if(n<=0)return;
                            Buffer.BlockCopy(packet,0,data,used,n);used+=n;level=Math.Max(level,Peak(packet));
                        }
                    }finally{Array.Clear(packet,0,packet.Length);}
                }
                internal int Meter {get{lock(data){int n=level;level=0;return n;}}}
                internal byte[] Finish(bool keep){
                    if(cutoff!=null)cutoff.Dispose();
                    Stop();
                    lock(data){
                        byte[] copy=keep?new byte[used]:null;
                        if(keep)Buffer.BlockCopy(data,0,copy,0,used);
                        Array.Clear(data,0,data.Length);return copy;
                    }
                }
            }
            byte[] EndCapture(bool keep=false){
                var c=capture;capture=null;
                if(timer!=null){timer.Stop();timer=null;}
                return c==null?null:c.Finish(keep);
            }
            void Record(){
                if(capture!=null){Finish();return;}
                if(!Active || job!=null || !CheckVoice())return;
                if(!ResourceStore.Has("listen") || !ResourceStore.Pair(mine,theirs).All(ResourceStore.Has)){
                    Tell("试说需要语音识别和这两种语言的翻译包，请先到资源管理补全。",true);return;
                }
                completed=usable=example=false;heard.Text="…";result.Text="—";
                var c=capture=new Capture();
                Action<string> fail=reason=>{
                    if(capture!=c)return;
                    EndCapture();heard.Text="—";Refresh();Tell(reason,true);
                };
                Refresh();Tell("正在打开麦克风…");
                try{
                    var watch=System.Diagnostics.Stopwatch.StartNew();
                    timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(100)};
                    timer.Tick+=delegate{
                        if(capture!=c)return;
                        if(!Active){EndCapture();return;}
                        int left=8-(int)watch.Elapsed.TotalSeconds;
                        if(left<=0){Finish();return;}
                        Tell("请说一句"+YiShi.Language.Label(mine)+"   ·   剩余 "+left+" 秒   ·   输入电平 "+Math.Round(c.Meter*100.0/32768)+"%");
                    };
#if DEV
                    if(host.FakeInput!=null)c.Start(host.FakeInput(c.Push,fail));
                    else
#endif
                    {
                        string requested=host.inputs[host.micPort].Id;
                        var port=CoreSound.LocalPort(CoreSound.Ports(true),requested,CoreSound.Resolve("",true),CoreSound.Resolve("@communications",true));
                        if(port==null || CoreSound.VirtualOutput(port) || CoreSound.Follows(port.Id)){
                            fail("请在「我的麦克风」选择耳机或电脑的实体麦克风。");return;
                        }
                        c.Start(new AudioTap(port.Id,true,c.Push,delegate{},reason=>host.Post(()=>fail(reason))));
                    }
                    if(capture==c)timer.Start();
                }catch{fail("无法打开麦克风，请检查连接和麦克风权限。");}
            }
            void Finish(){
                byte[] pcm=EndCapture(true);
                if(pcm==null)return;
                int peak=Peak(pcm);
                if(!Active || peak<42 || pcm.Length<3200){
                    heard.Text="—";Refresh();
                    Tell(peak<42?MicResult(peak,pcm.Length>0):"试说时间太短，请重试。",true);
                    Array.Clear(pcm,0,pcm.Length);return;
                }
                Preview(pcm);
            }
            SpokenLine[] Recognize(byte[] data,CancellationToken token){
                try{
                    token.ThrowIfCancellationRequested();
#if DEV
                    if(host.FakeListen!=null)return host.FakeListen(data,mine,theirs);
#endif
                    using(var engine=new LocalEngine())
                    using(token.Register(()=>Task.Run(()=>engine.Dispose()))){
                        token.ThrowIfCancellationRequested();
                        return engine.Listen(data,1,mine,theirs,true,true,false,false,false,true).lines;
                    }
                }finally{Array.Clear(data,0,data.Length);}
            }
            Wave Render(LocalEngine engine,string text,int selected,double speed,string policy,CancellationToken token){
#if DEV
                if(host.FakeVoice!=null)return host.FakeVoice(text,theirs,selected,speed);
#endif
                var batch=OutgoingBatch(engine,text,theirs,selected,speed,policy,token);
                var wave=batch.Complete();
                // Complete returns the original part for a single sentence, a copy otherwise.
                if(batch.Count>1)for(int i=0;i<batch.Count;i++)VoiceHead.Erase(batch.At(i));
                return wave;
            }
            void Output(string portId,Wave wave,CancellationToken token){
                token.ThrowIfCancellationRequested();
#if DEV
                if(host.FakeOutput!=null){host.FakeOutput(wave,token);return;}
#endif
                var speaker=CoreSound.Speaker(portId);
                if(CoreSound.Follows(speaker.Id) || CoreSound.VirtualOutput(speaker))throw new System.IO.IOException();
                token.ThrowIfCancellationRequested();
                CoreSound.Play(speaker.Id,wave.Pcm,wave.Rate,token);
            }
            async void Preview(byte[] pcm){
                var source=job=new CancellationTokenSource();var token=source.Token;
                completed=false;Refresh();
                string stage="识别";
                int selected=voice;string name=VoiceName(theirs,selected);
                string output=host.outputs[host.voicePort].Id,policy=host.opt.VoiceAgreement;
                double speed=host.opt.VoiceSpeed;
                try{
                    string[] texts={result.Text};
                    if(pcm!=null){
                        Tell("正在识别并翻译…");
                        var reply=await Task.Run(()=>Recognize(pcm,token));
                        if(!Active || job!=source)return;
                        var lines=reply.Where(x=>!x.partial&&!String.IsNullOrWhiteSpace(x.heard)).ToArray();
                        if(lines.Length==0){
                            heard.Text="—";Tell("没有识别出完整发言，请检查输入语言和麦克风。",true);return;
                        }
                        heard.Text=String.Join(" ",lines.Select(x=>x.heard));
                        if(lines.Any(x=>x.uncertainNumber)){
                            result.Text=I18n.T("数字没听清，请逐位重说");
                            Tell("识别结果不一致，实际通话中这句也不会发送。",true);return;
                        }
                        if(!lines.All(x=>CablePair.Sendable(x,mine,theirs))){
                            result.Text=I18n.T("保留原文");Tell("没有可靠的译文，实际通话中也不会发送。请重新说一句。",true);return;
                        }
                        texts=lines.Select(x=>x.translated).ToArray();
                        usable=true;result.Text=String.Join(" ",texts);
                    }
                    stage="合成";
                    using(var voiceEngine=new LocalEngine{TalkSender=true})
                    using(token.Register(()=>Task.Run(()=>voiceEngine.Dispose()))){
                        foreach(string text in texts){
                            stage="合成";Tell("正在合成 · "+name+"。首次使用人物音色可能需要几秒。");
                            var wave=await Task.Run(()=>Render(voiceEngine,text,selected,speed,policy,token));
                            try{
                                if(!Active || job!=source)return;
                                if(wave==null || wave.Pcm==null || Peak(wave.Pcm)<28)throw new InvalidOperationException();
                                stage="播放";Tell("正在本机播放 · "+name);
                                await Task.Run(()=>Output(output,wave,token));
                                if(!Active || job!=source)return;
                            }finally{VoiceHead.Erase(wave);}
                        }
                    }
                    completed=true;Tell("已在本机播放 · "+name+"。确认音色后，仍需单独开启通话翻译。");
                }catch(Exception error){
                    if(!Active || job!=source || token.IsCancellationRequested)return;
                    string issue=stage=="播放"?"本机播放失败，请到声音设置选择可用的耳机或扬声器。":
                        stage=="识别"?"识别或翻译失败，请检查语音识别包、翻译包和可用内存。":
                        error.GetBaseException() is OutOfMemoryException?"合成所需的内存或显存不足，请释放内存或改选快速合成。":
                        "合成失败 · "+name+"。请检查语音包，或换个音色再试。";
                    Tell(issue,true);
                }finally{
                    if(job==source){job=null;Refresh();}
                    source.Dispose();
                }
            }
        }
#if DEV
        Func<Action<byte[]>,Action<string>,IDisposable> FakeInput;
        Func<byte[],string,string,SpokenLine[]> FakeListen;
        Func<string,string,int,double,Wave> FakeVoice;
        Action<Wave,CancellationToken> FakeOutput;
#endif
    }
}
